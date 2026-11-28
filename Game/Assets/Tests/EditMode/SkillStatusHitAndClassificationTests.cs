using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Rodada 2 das skills: ticks/multi-golpe somam exatamente a fórmula, contagens/ricochete lidos do registro,
    /// status em tempo real (CODEX §4.3, turno = 4 s), classificação cura/suporte e tabela de flipbooks.
    /// </summary>
    public class SkillStatusHitAndClassificationTests
    {
        private static ArcanaSkillEntry Registry(string id)
        {
            AetherChroniclesCatalog.EnsureInitialized();
            foreach (var c in AetherChroniclesCatalog.AllClasses)
                foreach (var s in c.ActiveSkills)
                    if (s.Id == id) return s;
            foreach (var l in AetherChroniclesCatalog.AllLegendaries)
                foreach (var s in l.UniqueSkills)
                    if (s.Id == id) return s;
            Assert.Fail("skill fora do registro: " + id);
            return null;
        }

        // ===== Soma das partes = fórmula =====
        [Test]
        public void SplitTotal_PartsSumExactlyToTotal_AndDifferByAtMostOne()
        {
            foreach (int total in new[] { 0, 1, 2, 7, 100, 999, 12345 })
                foreach (int parts in new[] { 1, 3, 4, 5, 6 })
                {
                    var p = SkillHitRules.SplitTotal(total, parts);
                    Assert.AreEqual(parts, p.Length);
                    Assert.AreEqual(total, p.Sum(), $"total {total} em {parts}");
                    Assert.LessOrEqual(p.Max() - p.Min(), 1);
                    Assert.AreEqual(p.Max(), p[parts - 1], "o resto fica no último golpe/tick");
                }
        }

        [Test]
        public void ChannelTicks_SumEqualsSingleFormulaValue()
        {
            // mesmo valor que um golpe único daria (fórmula documentada), repartido nos 5 ticks do feixe contínuo
            int single = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(12, 10, 48, 22, false, 1.1f, 1.6f);
            var ticks = SkillHitRules.SplitTotal(single, 5);
            Assert.AreEqual(single, ticks.Sum());
            Assert.IsTrue(SkillHitRules.IsChanneled(Registry("ati_armor_pierce").Mechanics));
        }

        // ===== Contagens e ricochete do texto do registro =====
        [Test]
        public void HitCounts_ParsedFromRegistryText()
        {
            Assert.AreEqual(3, SkillHitRules.ParseExactHitCount(Registry("leg_cld_cross").Mechanics));        // "Três cortes"
            Assert.AreEqual(4, SkillHitRules.ParseExactHitCount(Registry("saq_phantom_heist").Mechanics));    // "4 golpes fantasmas"
            Assert.AreEqual(3, SkillHitRules.ParseExactHitCount(Registry("leg_orl_trinity_blade").Mechanics)); // "3 golpes devastadores"
            Assert.AreEqual(6, SkillHitRules.ParseExactHitCount(Registry("leg_cld_meteorain").Mechanics));    // "6 cometas"
            Assert.AreEqual(4, SkillHitRules.ParseExactHitCount(Registry("leg_bal_barrage").Mechanics));      // "4 disparos"
            Assert.AreEqual(3, SkillHitRules.ParseExactHitCount("Weapon Skill assinatura (1000 TP): 3 cortes estelares velozes"));
            Assert.AreEqual(1, SkillHitRules.ParseExactHitCount("Golpe simples no alvo."));
        }

        [Test]
        public void HitCountRanges_AreNotExactCounts()
        {
            string rep = Registry("mon_rep").Mechanics;      // "(3 a 9 impactos)"
            string asura = Registry("leg_gem_asura").Mechanics; // "3 a 6 impactos"
            Assert.IsTrue(SkillHitRules.HasHitCountRange(rep));
            Assert.IsTrue(SkillHitRules.HasHitCountRange(asura));
            Assert.AreEqual(1, SkillHitRules.ParseExactHitCount(rep)); // a faixa é resolvida pelo nível (HitCountForRank)
            Assert.AreEqual(1, SkillHitRules.ParseExactHitCount(asura));
        }

        [Test]
        public void Chain_ParsedFromRegistry_AndResolvesNearestUnhitWithinRadius()
        {
            Assert.AreEqual(3, SkillHitRules.ParseChainTargets(Registry("hol_prism_beam").Mechanics)); // "ricocheteia em até 3 alvos"
            Assert.AreEqual(1, SkillHitRules.ParseChainTargets("Disparo simples.")); // sem ricochete = só o alvo (o chamador usa chain > 1)

            float r = SkillHitRules.ChainJumpRadiusMeters;
            var pos = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(r * 0.9f, 0f, 0f),
                new Vector3(r * 1.8f, 0f, 0f),
                new Vector3(r * 2.7f, 0f, 0f),   // 4º alvo: além do limite de 3
                new Vector3(0f, 0f, r * 5f),     // longe demais
            };
            var order = new List<int>();
            SkillHitRules.ResolveChain(0, 3, r, pos, null, order);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, order);

            // linha bloqueada no grid entre 1 e 2: a corrente para no 2º alvo
            SkillHitRules.ResolveChain(0, 3, r, pos, (a, b) => !(a.x > 0.1f && b.x > a.x), order);
            CollectionAssert.AreEqual(new[] { 0, 1 }, order);
        }

        [Test]
        public void DoubleDamage_VsSlowOrStop_ReadFromRegistry()
        {
            Assert.IsTrue(SkillHitRules.DoublesVsSlowOrStop(Registry("ora_temporal_collapse").Mechanics));
            Assert.IsFalse(SkillHitRules.DoublesVsSlowOrStop(Registry("leg_cld_meteorain").Mechanics));
        }

        // ===== Status (CODEX §4.3; turno/tick = 4 s) =====
        [Test]
        public void Regen_Heals10PercentMaxHpPerTick_ThenExpires()
        {
            var list = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(list, StatusEffectType.Regen, 2f * MapStatusRules.StatusTickSeconds);
            var r1 = MapStatusRules.Tick(list, MapStatusRules.StatusTickSeconds, 200);
            Assert.AreEqual(20, r1.Heal);
            var r2 = MapStatusRules.Tick(list, MapStatusRules.StatusTickSeconds, 200);
            Assert.AreEqual(20, r2.Heal);
            Assert.IsFalse(MapStatusRules.Has(list, StatusEffectType.Regen));
        }

        [Test]
        public void Poison_Deals12_5PercentPerTick_AccumulatesSmallFrames()
        {
            var list = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(list, StatusEffectType.Poison, 20f);
            int dmg = 0;
            for (int i = 0; i < 40; i++) dmg += MapStatusRules.Tick(list, 0.1f, 160).Damage; // 4 s (1 turno) em frames de 0,1 s
            Assert.AreEqual(20, dmg);
        }

        [Test]
        public void Haste_And_Slow_ActionSpeed_SlowWins()
        {
            var list = new List<ActiveStatusEffect>();
            Assert.AreEqual(1f, MapStatusRules.ActionSpeedMultiplier(list));
            MapStatusRules.ApplyOrRefresh(list, StatusEffectType.Haste, 6f);
            Assert.AreEqual(1.5f, MapStatusRules.ActionSpeedMultiplier(list), 1e-4f);
            MapStatusRules.ApplyOrRefresh(list, StatusEffectType.Slow, 6f);
            Assert.AreEqual(0.5f, MapStatusRules.ActionSpeedMultiplier(list), 1e-4f);
            Assert.AreEqual(0.5f, MapStatusRules.MoveSpeedMultiplier(list), 1e-4f);
        }

        [Test]
        public void Protect_CutsPhysical33Percent_ShellOnlyMagic()
        {
            var list = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(list, StatusEffectType.Protect, 6f);
            Assert.AreEqual(0.67f, MapStatusRules.IncomingDamageMultiplier(list, true), 1e-4f);
            Assert.AreEqual(1f, MapStatusRules.IncomingDamageMultiplier(list, false), 1e-4f);
        }

        [Test]
        public void Doom_ThreeTurns_DoesNotRestart_ThenKnockout()
        {
            Assert.AreEqual(12f, MapStatusRules.ResolveDurationSeconds("qualquer", StatusEffectType.Doom), 1e-4f); // 3 turnos × 4 s
            var list = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(list, StatusEffectType.Doom, 12f);
            Assert.IsFalse(MapStatusRules.Tick(list, 6f, 100).DoomKnockout);
            MapStatusRules.ApplyOrRefresh(list, StatusEffectType.Doom, 12f); // reaplicar não reinicia
            Assert.IsTrue(MapStatusRules.Tick(list, 6f, 100).DoomKnockout);
        }

        [Test]
        public void CrowdControl_Rules()
        {
            var sleep = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(sleep, StatusEffectType.Sleep, 6f);
            Assert.IsFalse(MapStatusRules.CanAct(sleep));
            Assert.IsTrue(MapStatusRules.BreakOnPhysicalHit(sleep));
            Assert.IsTrue(MapStatusRules.CanAct(sleep));

            var stop = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(stop, StatusEffectType.Stop, 4f);
            Assert.IsFalse(MapStatusRules.CanMove(stop));
            Assert.IsFalse(MapStatusRules.CanAct(stop));
            Assert.AreEqual(0f, MapStatusRules.MoveSpeedMultiplier(stop));

            var imm = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(imm, StatusEffectType.Immobilize, 4f);
            Assert.IsFalse(MapStatusRules.CanMove(imm));
            Assert.IsTrue(MapStatusRules.CanAct(imm));

            var dis = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(dis, StatusEffectType.Disable, 4f);
            Assert.IsTrue(MapStatusRules.CanMove(dis));
            Assert.IsFalse(MapStatusRules.CanAct(dis));
        }

        [Test]
        public void UnsupportedStatuses_AreNotAppliedOnMap()
        {
            Assert.IsTrue(MapStatusRules.IsSupportedOnMap(StatusEffectType.Haste));
            Assert.IsTrue(MapStatusRules.IsSupportedOnMap(StatusEffectType.Poison));
            Assert.IsTrue(MapStatusRules.IsSupportedOnMap(StatusEffectType.Burn));
            Assert.IsTrue(MapStatusRules.IsSupportedOnMap(StatusEffectType.Reraise));
            Assert.IsFalse(MapStatusRules.IsSupportedOnMap(StatusEffectType.Toad));     // fora por decisão
            Assert.IsFalse(MapStatusRules.IsSupportedOnMap(StatusEffectType.Atheist));  // sem regra de mapa
        }

        // ===== Classificação cura/suporte (Core) =====
        [TestCase("alq_panacea_nova")]
        [TestCase("sin_vital_pulse")]
        public void Classification_HealSkills(string id)
        {
            var s = Registry(id);
            ClassSkillBarAndCooldownSystem.ClassifyHealOrBuff(s.Id, s.Mechanics, s.InflictsStatus, out bool heal, out bool buff);
            Assert.IsTrue(heal, id);
            Assert.IsFalse(buff, id);
        }

        [TestCase("lum_regen")]
        [TestCase("lum_protect")]
        [TestCase("lum_shell")]
        [TestCase("lum_purify")]
        [TestCase("cro_haste")]
        [TestCase("emi_inspire")]
        public void Classification_AllySupportSkills(string id)
        {
            var s = Registry(id);
            ClassSkillBarAndCooldownSystem.ClassifyHealOrBuff(s.Id, s.Mechanics, s.InflictsStatus, out bool heal, out bool buff);
            Assert.IsFalse(heal, id);
            Assert.IsTrue(buff, id);
        }

        [Test]
        public void Classification_OffensiveSkillStaysOffensive()
        {
            var s = Registry("ati_recoil_vault");
            ClassSkillBarAndCooldownSystem.ClassifyHealOrBuff(s.Id, s.Mechanics, s.InflictsStatus, out bool heal, out bool buff);
            Assert.IsFalse(heal);
            Assert.IsFalse(buff);
        }

        // ===== Flipbooks data-driven =====
        [Test]
        public void Flipbooks_TableIsValid_FrameCountsPerEffect()
        {
            var keys = new HashSet<string>();
            foreach (var d in SkillVfxFlipbooks.All)
            {
                Assert.IsTrue(SkillVfxFlipbooks.IsValid(d), d.Key);
                Assert.IsTrue(keys.Add(d.Key), "chave repetida " + d.Key);
                Assert.IsTrue(d.ResourcePath.StartsWith(SkillVfxFlipbooks.Folder));
            }
            var burst = SkillVfxFlipbooks.Get("skill_impact_burst");
            Assert.AreEqual(burst.Frames - 1, SkillVfxFlipbooks.FrameAt(burst, 10f)); // uma vez: trava no último
            Assert.AreEqual(5, burst.Columns);
            Assert.AreEqual(5, burst.Rows);
            Assert.AreEqual(25, burst.Frames);
            Assert.AreEqual(204, burst.CellWidth); // 1024/5 (4 px sobram na folha; a grade UV é 5×5)
            var core = SkillVfxFlipbooks.Get("skill_projectile_core");
            Assert.AreEqual(1, SkillVfxFlipbooks.FrameAt(core, (core.Frames + 1) / core.Fps + 0.001f)); // loop: volta ao início
            Assert.AreEqual(16, core.Frames);
            Assert.AreEqual(1024, core.SheetWidth);

            var trail = SkillVfxFlipbooks.Get("skill_projectile_trail");
            Assert.AreEqual(1, trail.Columns);
            Assert.AreEqual(1, trail.Rows);
            Assert.AreEqual(1, trail.Frames);
            Assert.AreEqual(1376, trail.SheetWidth);
            Assert.AreEqual(768, trail.SheetHeight);
            Assert.AreEqual(16f / 9f, trail.SheetWidth / (float)trail.SheetHeight, 0.02f); // 16:9 (não 4:1)

            var flash = SkillVfxFlipbooks.Get("skill_cast_flash");
            Assert.AreEqual(4, flash.Columns);
            Assert.AreEqual(2, flash.Rows);
            Assert.AreEqual(8, flash.Frames);
            Assert.AreEqual(344, flash.CellWidth);
            Assert.AreEqual(384, flash.CellHeight);
            Assert.AreEqual(1376, flash.SheetWidth);
            Assert.AreEqual(768, flash.SheetHeight);
            Assert.AreEqual(16f / 9f, flash.SheetWidth / (float)flash.SheetHeight, 0.02f); // 16:9 (não 2:1)

            var shock = SkillVfxFlipbooks.Get("skill_impact_shockwave");
            Assert.AreEqual(4, shock.Columns);
            Assert.AreEqual(16, shock.Frames);
            Assert.AreEqual(1024, shock.SheetWidth);
            var rune = SkillVfxFlipbooks.Get("skill_ground_rune_loop");
            Assert.AreEqual(16, rune.Frames);
            Assert.AreEqual(1024, rune.SheetWidth);
            var chain = SkillVfxFlipbooks.Get("skill_chain_lightning");
            Assert.AreEqual(1, chain.Columns);
            Assert.AreEqual(8, chain.Rows);
            Assert.AreEqual(8, chain.Frames);
            Assert.AreEqual(1024, chain.CellWidth);
            Assert.AreEqual(128, chain.CellHeight);
            var beam = SkillVfxFlipbooks.Get("skill_channel_beam");
            Assert.AreEqual(8, beam.Rows);
            Assert.AreEqual(1024, beam.SheetWidth);
            var sparks = SkillVfxFlipbooks.Get("skill_hit_sparks");
            Assert.AreEqual(16, sparks.Frames);
            Assert.AreEqual(1024, sparks.SheetWidth);
        }
    }
}
