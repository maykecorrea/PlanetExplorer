using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Tipos de skill (registro → entrega), resolução de área/cone/linha, investida bloqueada por célula 0 e i-frames da esquiva.</summary>
    public class SkillDeliveryAndDodgeTests
    {
        private const float T = SkillDeliveryRules.TileMeters;

        // ===== Área =====
        [Test]
        public void AreaHits_OnlyEnemiesInsideRadius_BossBodyCounts()
        {
            var pos = new List<Vector3> { new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 2.3f), new Vector3(4.5f, 0f, 0f), new Vector3(0f, 0f, -4.2f) };
            var body = new List<float> { 0f, 0f, 0f, SkillDeliveryRules.BossBodyRadiusMeters };
            var hits = new List<int>();
            SkillDeliveryRules.ResolveAreaHits(Vector3.zero, 2.4f, pos, body, null, hits);
            CollectionAssert.AreEquivalent(new[] { 0, 1, 3 }, hits); // 4,5 m fora; Boss a 4,2 m com corpo 2,2 m entra
        }

        [Test]
        public void AreaHits_GridBlocksTargetBehindWall()
        {
            var pos = new List<Vector3> { new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f) };
            var hits = new List<int>();
            SkillDeliveryRules.ResolveAreaHits(Vector3.zero, 3f, pos, null, (a, b) => b.x < 0f, hits); // lado +X bloqueado
            CollectionAssert.AreEqual(new[] { 1 }, hits);
        }

        // ===== Cone =====
        [Test]
        public void ConeHits_FrontArcOnly_UsesOfficialFrontHalfAngle()
        {
            var pos = new List<Vector3>
            {
                new Vector3(0f, 0f, 3f),   // à frente
                new Vector3(2f, 0f, 2f),   // 45° (dentro de ±63°)
                new Vector3(3f, 0f, 0.5f), // ~80° (fora)
                new Vector3(0f, 0f, -2f),  // atrás
                new Vector3(0f, 0f, 6f)    // longe demais
            };
            var hits = new List<int>();
            SkillDeliveryRules.ResolveConeHits(Vector3.zero, Vector3.forward, 4.8f, SkillDeliveryRules.ConeCosHalfAngleFront, pos, null, null, hits);
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, hits);
        }

        [Test]
        public void LineHits_PierceAllInsideWidth()
        {
            var pos = new List<Vector3> { new Vector3(0f, 0f, 2f), new Vector3(0.5f, 0f, 6f), new Vector3(2f, 0f, 4f), new Vector3(0f, 0f, -1f) };
            var hits = new List<int>();
            SkillDeliveryRules.ResolveLineHits(Vector3.zero, Vector3.forward, 8f, SkillDeliveryRules.LineHalfWidthMeters, pos, null, null, hits);
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, hits);
        }

        [Test]
        public void Projectile_HitsFirstEnemyAlongSegment()
        {
            var pos = new List<Vector3> { new Vector3(0f, 0f, 5f), new Vector3(0.3f, 0f, 2f), new Vector3(3f, 0f, 1f) };
            int first = SkillDeliveryRules.FirstHitAlongSegment(Vector3.zero, new Vector3(0f, 0f, 6f), SkillDeliveryRules.ProjectileHitRadiusMeters, pos, null);
            Assert.AreEqual(1, first);
        }

        // ===== Investida / esquiva no grid 1/0 =====
        private static WalkGridNavGraph Corridor(int blockedColumn)
        {
            // 10×3 células de 1,6 m, tudo andável menos a coluna bloqueada (0)
            return new WalkGridNavGraph(10, 3, T, 0.45f, (x, y) => x != blockedColumn, (x, y) => 0);
        }

        [Test]
        public void Dash_StopsBeforeBlockedCell()
        {
            var nav = Corridor(5);
            var from = new Vector3(nav.CellCenterX(1), 0f, nav.CellCenterZ(1));
            Vector3 end = SkillDeliveryRules.ResolveLineEnd(from, Vector3.right, 8f * T, SkillDeliveryRules.GridProbeStepMeters, nav.CanMoveWorld);
            Assert.Less(end.x, 5f * T, "não pode entrar na célula 0");
            Assert.Greater(end.x, 5f * T - SkillDeliveryRules.GridProbeStepMeters - 0.01f, "vai até a borda da célula andável");
            Assert.IsTrue(nav.WorldToCell(end.x, end.z, out int gx, out int gy) && nav.IsWalkable(gx, gy));
        }

        [Test]
        public void Dash_StopsAtCliff_NoFallDamageJump()
        {
            // Degrau de 3 níveis na coluna 4 (penhasco): MaxStepDelta = 1 → bloqueia
            var nav = new WalkGridNavGraph(10, 3, T, 0.45f, (x, y) => true, (x, y) => x >= 4 ? 3 : 0);
            var from = new Vector3(nav.CellCenterX(1), 0f, nav.CellCenterZ(1));
            Vector3 end = SkillDeliveryRules.ResolveLineEnd(from, Vector3.right, 8f * T, SkillDeliveryRules.GridProbeStepMeters, nav.CanMoveWorld);
            Assert.Less(end.x, 4f * T);
        }

        [Test]
        public void Dash_FreePath_GoesFullDistance()
        {
            var nav = Corridor(-1);
            var from = new Vector3(nav.CellCenterX(1), 0f, nav.CellCenterZ(1));
            Vector3 end = SkillDeliveryRules.ResolveLineEnd(from, Vector3.right, 3f * T, SkillDeliveryRules.GridProbeStepMeters, nav.CanMoveWorld);
            Assert.AreEqual(from.x + 3f * T, end.x, 0.001f);
        }

        // ===== Esquiva =====
        [Test]
        public void Dodge_IFramesLastAboutQuarterSecond_ThenCooldown()
        {
            var d = new DodgeRollState();
            Assert.IsTrue(d.TryStart());
            Assert.IsTrue(d.IsInvulnerable);
            d.Tick(0.20f);
            Assert.IsTrue(d.IsInvulnerable, "ainda nos i-frames aos 0,20 s");
            d.Tick(0.06f);
            Assert.IsFalse(d.IsInvulnerable, "i-frames acabam em ~0,25 s");
            Assert.IsFalse(d.TryStart(), "recarga curta impede esquiva seguida");
            d.Tick(DodgeRollState.CooldownSeconds);
            Assert.IsTrue(d.TryStart());
            Assert.AreEqual(0.25f, DodgeRollState.IFrameSeconds, 0.001f);
        }

        [Test]
        public void Dodge_DistanceValidatedOnGrid()
        {
            var nav = Corridor(3);
            var from = new Vector3(nav.CellCenterX(1), 0f, nav.CellCenterZ(1));
            Vector3 end = SkillDeliveryRules.ResolveLineEnd(from, Vector3.right, DodgeRollState.DistanceMeters, SkillDeliveryRules.GridProbeStepMeters, nav.CanMoveWorld);
            Assert.Less(end.x, 3f * T);
            Assert.Less(SkillDeliveryRules.FlatDistance(from, end), DodgeRollState.DistanceMeters);
        }

        // ===== Tipo vem do registro =====
        [Test]
        public void Classify_ProtagonistSkills_FromRegistryText()
        {
            var session = new PlanetDiscover.Backend.GameSession(9001);
            // Barra livre: aprende as 8 skills do Herdeiro de ANU para elas aparecerem na barra.
            foreach (var e in PlanetDiscover.Core.Combat.ClassSkillBarAndCooldownSystem.ResolveSkillPool(session.PlayerSquad[0], null, out _, out _))
                session.PlayerSquad[0].SetSkillRank(e.Id, 1);
            var slots = session.GetActiveHeroSkillBarSlots(session.PlayerSquad[0]);
            SkillDeliverySpec Get(string id) { foreach (var s in slots) if (s.SkillId == id) return SkillDeliveryRules.ForSlot(s); return null; }

            Assert.AreEqual(SkillDeliveryType.Projectile, Get("anu_lamina_astral").Type);      // "Projeta uma onda cortante ... até 4m"
            Assert.AreEqual(SkillDeliveryType.BlinkStrike, Get("anu_passo_dimensional").Type);
            Assert.AreEqual(SkillDeliveryType.Cone, Get("anu_quebra_casulo").Type);            // "em leque frontal"
            Assert.AreEqual(SkillDeliveryType.Single, Get("anu_julgamento_anu").Type);         // "3 cortes estelares" no alvo
            var ult = Get("anu_espiral_borboleta");
            Assert.AreEqual(SkillDeliveryType.AreaAtTarget, ult.Type);                           // "em área" + JobCatalog Diamond r2
            Assert.AreEqual(2.5f * T, ult.RadiusMeters, 0.001f);
        }

        [Test]
        public void OffensiveBuffText_IsNotRoutedAsSupport_HealNeverReclassified()
        {
            Assert.IsTrue(SkillDeliveryRules.IsOffensiveDespiteBuffFlag(false, true, "Avanço relâmpago: ataca rápido e concede Aceleração (Haste)."));
            Assert.IsFalse(SkillDeliveryRules.IsOffensiveDespiteBuffFlag(false, true, "Ativa blindagem modular (-25% dano sofrido)."));
            Assert.IsFalse(SkillDeliveryRules.IsOffensiveDespiteBuffFlag(true, false, "Onda estelar que causa dano cósmico e cura aliados."));
        }

        [Test]
        public void SupportGesture_HealBuffSummon()
        {
            Assert.AreEqual(SupportGesture.Heal, SkillDeliveryRules.ClassifySupportGesture(true, "Pulso curativo", "anu_ressonancia_cristal"));
            Assert.AreEqual(SupportGesture.Buff, SkillDeliveryRules.ClassifySupportGesture(false, "Ativa a visão cristalina", "anu_terceiro_olho"));
            Assert.AreEqual(SupportGesture.Summon, SkillDeliveryRules.ClassifySupportGesture(false, "Invoca pétalas de escudo", "ron_kiyomori"));
        }
    
        [Test]
        public void GroundTarget_AimsAtSelectedTarget_CursorOnlyWithoutTarget()
        {
            // t799u: PILARES (sol_pilares_fogo) caía no cursor, longe do alvo selecionado
            Assert.AreEqual(SkillDeliveryType.GroundTarget, SkillDeliveryRules.Classify(ClonePathCatalog.SolPilaresFogo, null, 6, TargetShape.Diamond, 2).Type);
            Assert.AreEqual(GroundTargetAimSource.SelectedTarget, SkillDeliveryRules.ResolveGroundTargetAimSource(true, true));
            Assert.AreEqual(GroundTargetAimSource.SelectedTarget, SkillDeliveryRules.ResolveGroundTargetAimSource(true, false));
            Assert.AreEqual(GroundTargetAimSource.CursorGround, SkillDeliveryRules.ResolveGroundTargetAimSource(false, true));
            Assert.AreEqual(GroundTargetAimSource.CasterFacing, SkillDeliveryRules.ResolveGroundTargetAimSource(false, false));
        }
    }
}
