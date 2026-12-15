using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Skills de área no mundo 3D: a resolução de acerto pega TODOS os inimigos válidos dentro da forma/raio (em metros)
    /// e nenhum fora; o catálogo inteiro é auditado (texto "em área/cruz/cone/todos os inimigos" nunca vira alvo único).
    /// </summary>
    public class SkillAoeHitResolutionTests
    {
        private const float T = SkillDeliveryRules.TileMeters;

        private static IEnumerable<ArcanaSkillEntry> AllCatalogSkills()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            foreach (var c in AetherChroniclesCatalog.AllClasses) foreach (var s in c.ActiveSkills) yield return s;
            foreach (var l in AetherChroniclesCatalog.AllLegendaries) foreach (var s in l.UniqueSkills) yield return s;
            var pc = AetherChroniclesCatalog.ProtagonistClass;
            if (pc != null) foreach (var s in pc.ActiveSkills) yield return s;
            var sc = AetherChroniclesCatalog.SpecialCosmicMageClass;
            if (sc != null) foreach (var s in sc.ActiveSkills) yield return s;
        }

        private static SkillDeliverySpec SpecOf(ArcanaSkillEntry s)
            => SkillDeliveryRules.ForSlot(new ClassSkillBarSlotData { HasSkill = true, SkillId = s.Id, Description = s.Mechanics ?? "", RangeMax = Math.Max(1, s.RangeMax) });

        private static SkillDeliverySpec SpecOf(string id)
        {
            foreach (var s in AllCatalogSkills()) if (s.Id == id) return SpecOf(s);
            throw new AssertionException("skill não encontrada no catálogo: " + id);
        }

        // ===== Área: vários dentro do raio, nenhum fora (todas as skills de área do catálogo) =====
        [Test]
        public void EveryAreaSkill_HitsAllEnemiesInsideRadius_AndNoneOutside()
        {
            int checkedSkills = 0;
            var seen = new HashSet<string>();
            foreach (var s in AllCatalogSkills())
            {
                if (!seen.Add(s.Id)) continue;
                var d = SpecOf(s);
                if (d.Type != SkillDeliveryType.AreaAtTarget && d.Type != SkillDeliveryType.AreaAroundSelf && d.Type != SkillDeliveryType.GroundTarget) continue;
                Assert.Greater(d.RadiusMeters, 0.5f, s.Id + ": área sem raio");
                float r = d.RadiusMeters;
                var center = new Vector3(10f, 0f, -4f);
                var pos = new List<Vector3>
                {
                    center + new Vector3(0.4f * r, 0f, 0f),
                    center + new Vector3(0f, 0f, -0.8f * r),
                    center + new Vector3(-0.6f * r, 0f, 0.6f * r),   // ~0,85 r na diagonal
                    center + new Vector3(r + 0.6f, 0f, 0f),          // fora
                    center + new Vector3(0f, 0f, r + 3f),            // fora
                };
                var hits = new List<int>();
                SkillDeliveryRules.ResolveAreaHits(center, r, pos, null, null, hits);
                Assert.AreEqual(3, hits.Count, s.Id + ": deveria acertar os 3 dentro do raio");
                Assert.IsTrue(hits.Contains(0) && hits.Contains(1) && hits.Contains(2), s.Id + ": acertou os errados");
                Assert.IsFalse(hits.Contains(3) || hits.Contains(4), s.Id + ": acertou inimigo fora do raio");
                checkedSkills++;
            }
            Assert.Greater(checkedSkills, 30, "catálogo deveria ter dezenas de skills de área");
        }

        [Test]
        public void CrossSkill_RadiusIsOneAndHalfTilesInMeters()
        {
            var d = SpecOf("arc_fire"); // "em cruz"
            Assert.AreEqual(SkillDeliveryType.AreaAtTarget, d.Type);
            Assert.AreEqual(1.5f * T, d.RadiusMeters, 0.001f);
        }

        // ===== Global: "todos os inimigos / pelo mapa / toda a arena" =====
        [Test]
        public void GlobalSkills_AreAreaAroundSelf_AndReachFarEnemies()
        {
            string[] ids = { "tec_siphon_dance", "tec_slow_waltz", "tec_weaken_step", "tec_cycle_reset", "nuc_big_bang" };
            foreach (var id in ids)
            {
                var d = SpecOf(id);
                Assert.AreEqual(SkillDeliveryType.AreaAroundSelf, d.Type, id);
                Assert.Greater(d.RadiusMeters, 30f, id);
                var pos = new List<Vector3> { new Vector3(3f, 0f, 0f), new Vector3(-20f, 0f, 5f), new Vector3(0f, 0f, 27f), new Vector3(0f, 0f, 90f) };
                var hits = new List<int>();
                SkillDeliveryRules.ResolveAreaHits(Vector3.zero, d.RadiusMeters, pos, null, null, hits);
                Assert.AreEqual(3, hits.Count, id + ": os 3 próximos levam, o de 90 m não");
                Assert.IsFalse(hits.Contains(3), id);
                Assert.LessOrEqual(d.VisualRadiusMeters, 12f, id + ": anel de telegraph limitado");
            }
        }

        // ===== Texto do registro nunca vira alvo único =====
        [Test]
        public void CatalogText_AreaKeywords_NeverResolveAsSingleTarget()
        {
            string[] areaWords = { "em cruz", "em diamante", "em área", "em leque", "cone ", "em linha", "todos os inimigos", "toda a arena", "ao redor", "adjacentes", "360" };
            // Suportes/curas/buffs ("aliados", "grupo", "restaura", "concede"...) usam o caminho de suporte, não o de acerto em inimigos.
            string[] supportWords = { "aliado", "grupo", "restaura", "cura ", "revive", "concede", "invoca" };
            var bad = new List<string>();
            var seen = new HashSet<string>();
            foreach (var s in AllCatalogSkills())
            {
                if (!seen.Add(s.Id)) continue;
                string t = (s.Mechanics ?? "").ToLowerInvariant();
                bool isArea = false;
                foreach (var w in areaWords) if (t.Contains(w)) { isArea = true; break; }
                if (!isArea) continue;
                bool support = false;
                foreach (var w in supportWords) if (t.Contains(w)) { support = true; break; }
                var d = SpecOf(s);
                bool single = d.Type == SkillDeliveryType.Single || d.Type == SkillDeliveryType.Dash;
                if (single && !support) bad.Add(s.Id + " (" + d.Type + ")");
            }
            Assert.AreEqual(0, bad.Count, "skills de área classificadas como alvo único: " + string.Join(", ", bad));
        }

        [Test]
        public void MultiEnemyUltimate_Petrify_IsAreaAtTarget()
        {
            var d = SpecOf("psi_petrify");
            Assert.AreEqual(SkillDeliveryType.AreaAtTarget, d.Type);
            Assert.Greater(d.RadiusMeters, 2f);
        }

        [Test]
        public void RailgunPiercingShot_IsLine_HitsEveryoneAlongTheLine()
        {
            var d = SpecOf("leg_mus_head");
            Assert.AreEqual(SkillDeliveryType.LineBeam, d.Type);
            var pos = new List<Vector3> { new Vector3(0f, 0f, 3f), new Vector3(0.3f, 0f, 8f), new Vector3(0f, 0f, 13f), new Vector3(4f, 0f, 6f), new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, d.RangeMeters + 4f) };
            var hits = new List<int>();
            SkillDeliveryRules.ResolveLineHits(Vector3.zero, Vector3.forward, d.RangeMeters, d.HalfWidthMeters, pos, null, null, hits);
            Assert.AreEqual(3, hits.Count, "3 inimigos na linha");
            Assert.IsTrue(hits.Contains(0) && hits.Contains(1) && hits.Contains(2));
        }

        [Test]
        public void ConeSkill_HitsAllInsideArcAndRange_NoneBehindOrBeyond()
        {
            var d = SpecOf("leg_rei_solar_breath");
            Assert.AreEqual(SkillDeliveryType.Cone, d.Type);
            var pos = new List<Vector3>
            {
                new Vector3(0f, 0f, 2f), new Vector3(1.5f, 0f, 2.5f), new Vector3(-1.5f, 0f, 2.5f), // dentro
                new Vector3(0f, 0f, -2f),                                                           // atrás
                new Vector3(0f, 0f, d.RangeMeters + 3f),                                            // além do alcance
                new Vector3(6f, 0f, 0.5f)                                                           // lateral fora do arco
            };
            var hits = new List<int>();
            SkillDeliveryRules.ResolveConeHits(Vector3.zero, Vector3.forward, d.RangeMeters, d.ConeCosHalfAngle, pos, null, null, hits);
            Assert.AreEqual(3, hits.Count);
            Assert.IsTrue(hits.Contains(0) && hits.Contains(1) && hits.Contains(2));
        }

        // ===== Ricochete: o 2º, 3º... alvos pegam o dano, só dentro do raio de salto =====
        [Test]
        public void ChainSkill_JumpsToNearestUnhitTargets_UpToMax()
        {
            int n = SkillHitRules.ParseChainTargets(SpecDescription("hol_prism_beam"));
            Assert.AreEqual(3, n);
            var pos = new List<Vector3> { new Vector3(0f, 0f, 5f), new Vector3(2f, 0f, 5f), new Vector3(4f, 0f, 5f), new Vector3(6f, 0f, 5f), new Vector3(40f, 0f, 5f) };
            var order = new List<int>();
            SkillHitRules.ResolveChain(0, n, SkillHitRules.ChainJumpRadiusMeters, pos, null, order);
            Assert.AreEqual(3, order.Count);
            Assert.AreEqual(0, order[0]); Assert.AreEqual(1, order[1]); Assert.AreEqual(2, order[2]);
            // o inimigo a 40 m nunca entra na cadeia
            var order2 = new List<int>();
            SkillHitRules.ResolveChain(3, 6, SkillHitRules.ChainJumpRadiusMeters, pos, null, order2);
            Assert.IsFalse(order2.Contains(4));
        }

        private static string SpecDescription(string id)
        {
            foreach (var s in AllCatalogSkills()) if (s.Id == id) return s.Mechanics;
            return "";
        }

        // ===== Dobra da Realidade: explosão de pós-imagem em área (raio em metros no spec) =====
        [Test]
        public void RealityFold_BlinkKeepsAfterimageExplosionRadius()
        {
            ClonePathCatalog.EnsureInitialized();
            Assert.IsTrue(ClonePathCatalog.TryGetSkill(ClonePathCatalog.EteDobraRealidade, out var cs));
            var d = SkillDeliveryRules.ForSlot(new ClassSkillBarSlotData { HasSkill = true, SkillId = cs.SkillId, Description = cs.DescriptionPt ?? "", RangeMax = Math.Max(1, cs.RangeMax) });
            Assert.AreEqual(SkillDeliveryType.BlinkStrike, d.Type);
            Assert.AreEqual(2f * T, d.RadiusMeters, 0.001f);
        }

        // ===== Companheiro: Corte Solar em cruz acerta todos em volta do alvo =====
        [Test]
        public void PartnerSolarCleave_IsCrossArea_AndHitsGroupAroundTarget()
        {
            var d = SpecOf("leg_orl_solar_cleave");
            Assert.AreEqual(SkillDeliveryType.AreaAtTarget, d.Type);
            Assert.AreEqual(1.5f * T, d.RadiusMeters, 0.001f);
            var target = new Vector3(5f, 0f, 5f);
            var pos = new List<Vector3> { target, target + new Vector3(1.5f, 0f, 0f), target + new Vector3(0f, 0f, -2.0f), target + new Vector3(3.5f, 0f, 0f) };
            var hits = new List<int>();
            SkillDeliveryRules.ResolveAreaHits(target, d.RadiusMeters, pos, null, null, hits);
            Assert.AreEqual(3, hits.Count);
            Assert.IsFalse(hits.Contains(3));
        }
    }
}
