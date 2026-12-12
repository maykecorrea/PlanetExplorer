using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Combate automático do herói contra Boss grande e monstros comuns (t533u).</summary>
    public class AutoCombatRulesTests
    {
        private const float MeleeReach = 2.4f; // SlotRangeMeters do golpe básico (superfície)
        private const float Boss = AutoCombatRules.BossBodyRadiusMeters;

        [Test]
        public void Reach_IsMeasuredToBodySurface_NotToTheBossPivot()
        {
            var boss = Vector2.zero;
            // 4,5 m do pivô = 2,3 m da superfície do Colosso: dentro do alcance corpo a corpo
            Assert.IsTrue(AutoCombatRules.InReach(new Vector2(4.5f, 0f), boss, Boss, MeleeReach, false));
            // 5 m do pivô = 2,8 m da superfície: fora
            Assert.IsFalse(AutoCombatRules.InReach(new Vector2(5.0f, 0f), boss, Boss, MeleeReach, false));
            // encostado/dentro do corpo conta como alcance (distância 0)
            Assert.IsTrue(AutoCombatRules.InReach(new Vector2(1.0f, 0f), boss, Boss, MeleeReach, false));
            Assert.AreEqual(0f, AutoCombatRules.SurfaceDistance(new Vector2(1f, 0f), boss, Boss), 1e-4f);
        }

        [Test]
        public void Reach_HasHysteresis_NoPingPongAtTheEdge()
        {
            var boss = Vector2.zero;
            var hero = new Vector2(2.2f + 2.4f + 0.3f, 0f); // 0,3 m além do alcance
            Assert.IsFalse(AutoCombatRules.InReach(hero, boss, Boss, MeleeReach, false));
            Assert.IsTrue(AutoCombatRules.InReach(hero, boss, Boss, MeleeReach, true), "quem já estava no alcance tolera a folga");
            var far = new Vector2(2.2f + 2.4f + AutoCombatRules.ReachHysteresisMeters + 0.1f, 0f);
            Assert.IsFalse(AutoCombatRules.InReach(far, boss, Boss, MeleeReach, true));
        }

        [TestCase(1.0f)]
        [TestCase(2.4f)]
        [TestCase(7.2f)]
        public void Standoff_IsAlwaysInsideReach(float reach)
        {
            float s = AutoCombatRules.StandoffSurface(reach);
            Assert.Greater(s, 0f);
            Assert.Less(s, reach);
            Assert.LessOrEqual(s + 0.2f, reach + 1e-4f);
        }

        [Test]
        public void Decide_BossVanished_HoldsTarget_InsteadOfChasingThePivot()
        {
            Assert.AreEqual(AutoCombatAction.Hold, AutoCombatRules.Decide(targetable: false, heroRooted: false, inReach: false));
            Assert.AreEqual(AutoCombatAction.Hold, AutoCombatRules.Decide(targetable: false, heroRooted: false, inReach: true));
        }

        [Test]
        public void Decide_RootedOutOfReachHolds_RootedInReachStrikes_FreeApproaches()
        {
            Assert.AreEqual(AutoCombatAction.Hold, AutoCombatRules.Decide(true, heroRooted: true, inReach: false));
            Assert.AreEqual(AutoCombatAction.Strike, AutoCombatRules.Decide(true, heroRooted: true, inReach: true));
            Assert.AreEqual(AutoCombatAction.Approach, AutoCombatRules.Decide(true, heroRooted: false, inReach: false));
            Assert.AreEqual(AutoCombatAction.Strike, AutoCombatRules.Decide(true, heroRooted: false, inReach: true));
        }

        [Test]
        public void BasicStrike_NeverDropsBossOrVitalNode_EvenThoughTheirStateIsIdle()
        {
            // causa raiz: Boss/Nódulo ficam Idle no controlador => antes, 1 golpe e o alvo era solto
            Assert.IsFalse(AutoCombatRules.ShouldDropTargetAfterBasic(chained: false, targetIsBoss: true, targetIsGenesisNode: false, targetIdle: true));
            Assert.IsFalse(AutoCombatRules.ShouldDropTargetAfterBasic(false, false, true, true));
        }

        [Test]
        public void BasicStrike_PlainIdleMonster_StillTakesJustOneSwingOnSimpleClick()
        {
            Assert.IsTrue(AutoCombatRules.ShouldDropTargetAfterBasic(false, false, false, true));
            Assert.IsFalse(AutoCombatRules.ShouldDropTargetAfterBasic(true, false, false, true), "segurando/buffer encadeia");
            Assert.IsFalse(AutoCombatRules.ShouldDropTargetAfterBasic(false, false, false, false), "já agressivo mantém");
        }

        [Test]
        public void TargetScore_PrefersBossOverNode_AndEngagedOverIdle()
        {
            float boss = AutoCombatRules.TargetScore(3f, true, false, true);
            float node = AutoCombatRules.TargetScore(3f, false, true, false);
            Assert.Less(boss, node);
            Assert.Less(AutoCombatRules.TargetScore(4f, false, false, true), AutoCombatRules.TargetScore(4f, false, false, false));
            // um Nódulo bem mais perto ainda ganha de um Boss longe (retarget sensato)
            Assert.Less(AutoCombatRules.TargetScore(0.5f, false, true, false), AutoCombatRules.TargetScore(6f, true, false, true));
        }

        // ----- alvo fora do navmesh / centro do Boss em célula bloqueada -----

        private static readonly Vector2 BossCenter = new Vector2(20f, 20f);

        private static bool WalkableExceptBossFootprintAndEastWall(Vector2 p)
        {
            // célula do Boss e arredores (raio 3,4 m, mais que o corpo) bloqueados; parede a leste (x > 24) bloqueada
            if (Vector2.Distance(p, BossCenter) < 3.4f) return false;
            if (p.x > 24f) return false;
            return true;
        }

        [Test]
        public void ApproachPoint_BossCenterBlocked_StillFindsStandablePointInsideReach()
        {
            var hero = new Vector2(32f, 20f); // do lado bloqueado (leste)
            bool ok = AutoCombatRules.TryPickApproachPoint(BossCenter, Boss, MeleeReach, hero, WalkableExceptBossFootprintAndEastWall, 0, out var p);
            Assert.IsTrue(ok);
            Assert.IsTrue(WalkableExceptBossFootprintAndEastWall(p));
            Assert.IsTrue(AutoCombatRules.InReach(p, BossCenter, Boss, MeleeReach, false), "o ponto escolhido já está no alcance de superfície");
        }

        [Test]
        public void OldBehaviour_StoppingAtNearestWalkableCellWithBossScaledStop_WasOutOfReach()
        {
            // documenta a causa raiz 2: destino = célula andável mais próxima (4 m do pivô, lado do herói) e a parada
            // range*0,85 = 3,9 m era contada DALI => herói parava a ~7,9 m do pivô, longe dos 4,6 m de alcance.
            var nearestWalkable = new Vector2(BossCenter.x - 3.6f, BossCenter.y);
            var heroStop = nearestWalkable + Vector2.left * 3.9f;
            Assert.IsFalse(AutoCombatRules.InReach(heroStop, BossCenter, Boss, MeleeReach, false));
        }

        [Test]
        public void ApproachPoint_AllBlocked_ReturnsFalse_AndRotateSkipsCandidates()
        {
            Assert.IsFalse(AutoCombatRules.TryPickApproachPoint(BossCenter, Boss, MeleeReach, new Vector2(30f, 20f), p => false, 0, out _));
            var first = AutoCombatRules.ApproachCandidates(BossCenter, Boss, MeleeReach, new Vector2(30f, 20f), 0);
            var rotated = AutoCombatRules.ApproachCandidates(BossCenter, Boss, MeleeReach, new Vector2(30f, 20f), 1);
            Assert.AreEqual(first.Count, rotated.Count);
            Assert.AreEqual(first[1], rotated[0]);
        }

        [Test]
        public void ApproachCandidates_AreOrderedFromHeroSide_AndAllWithinReach()
        {
            var hero = new Vector2(30f, 20f);
            var list = AutoCombatRules.ApproachCandidates(BossCenter, Boss, MeleeReach, hero, 0);
            Assert.GreaterOrEqual(list.Count, 13);
            Assert.Greater(list[0].x, BossCenter.x, "primeiro candidato do lado do herói");
            foreach (var c in list)
                Assert.IsTrue(AutoCombatRules.InReach(c, BossCenter, Boss, MeleeReach, false), $"candidato {c} fora do alcance");
        }

        // ----- simulação: herói vs Boss grande que anda, dá investida e "some" no Especial -----

        [Test]
        public void Simulation_HeroVsMovingBoss_KeepsHittingContinuously_AndHoldsDuringVanish()
        {
            const float dt = 0.05f, heroSpeed = 5.2f, hitInterval = 0.55f;
            Vector2 hero = new Vector2(8f, 8f);
            Vector2 boss = new Vector2(20f, 20f);
            Vector2 goal = hero;
            bool hasGoal = false, inReach = false;
            float hitCd = 0f, lastHitAt = 0f, maxGap = 0f, repathAt = 0f, bossAngle = 0f;
            int hits = 0, strikeApproachFlips = 0, skip = 0;
            AutoCombatAction prev = AutoCombatAction.Approach;
            Vector2 lastPathBoss = new Vector2(float.MaxValue, 0f);
            Vector2 heroAtVanish = Vector2.zero; bool vanishSeen = false; float vanishDrift = 0f;

            for (int step = 0; step < 1200; step++) // 60 s
            {
                float t = step * dt;
                // Boss: órbita lenta; Especial: some entre 20 s e 22,85 s (24 m para longe) e volta
                bool vanished = t >= 20f && t < 22.85f;
                bossAngle += dt * 0.35f;
                Vector2 bossPos = vanished ? boss + new Vector2(24f, 0f)
                                           : new Vector2(20f + Mathf.Cos(bossAngle) * 3f, 20f + Mathf.Sin(bossAngle) * 3f);
                boss = vanished ? boss : bossPos; // pivô "real" volta de onde saiu

                bool wasInReach = inReach;
                inReach = AutoCombatRules.InReach(hero, bossPos, Boss, MeleeReach, inReach);
                var act = AutoCombatRules.Decide(!vanished, false, inReach);
                if (act != prev && (act == AutoCombatAction.Strike || act == AutoCombatAction.Approach) &&
                    (prev == AutoCombatAction.Strike || prev == AutoCombatAction.Approach)) strikeApproachFlips++;
                if (act != AutoCombatAction.Hold) prev = act;

                hitCd -= dt;
                if (act == AutoCombatAction.Hold)
                {
                    hasGoal = false;
                    if (!vanishSeen) { vanishSeen = true; heroAtVanish = hero; }
                    vanishDrift = Mathf.Max(vanishDrift, Vector2.Distance(hero, heroAtVanish));
                    continue;
                }
                if (act == AutoCombatAction.Strike)
                {
                    hasGoal = false;
                    if (hitCd <= 0f)
                    {
                        hitCd = hitInterval; hits++;
                        if (hits > 1) maxGap = Mathf.Max(maxGap, t - lastHitAt);
                        lastHitAt = t;
                    }
                    continue;
                }
                // Approach (mesma política do TickAutoApproach: repath só se o alvo mexeu >1 m ou acabou o caminho)
                bool targetMoved = Vector2.Distance(bossPos, lastPathBoss) > 1f;
                if (!hasGoal || targetMoved || t >= repathAt)
                {
                    repathAt = t + 0.35f;
                    if (AutoCombatRules.TryPickApproachPoint(bossPos, Boss, MeleeReach, hero, WalkableExceptBossFootprintAndEastWall, skip, out goal))
                    { hasGoal = true; lastPathBoss = bossPos; }
                }
                if (hasGoal)
                {
                    Vector2 d = goal - hero;
                    float m = Mathf.Min(heroSpeed * dt, d.magnitude);
                    if (d.sqrMagnitude > 1e-6f) hero += d.normalized * m;
                    if (Vector2.Distance(hero, goal) < 0.3f) hasGoal = false;
                }
            }

            Assert.GreaterOrEqual(hits, 60, "hits contínuos durante a luta inteira");
            // fora a corrida inicial e o Especial (2,85 s sumido + volta), nunca passa muito tempo sem bater
            Assert.LessOrEqual(maxGap, 6.0f, $"maior vão sem golpe {maxGap:0.00}s");
            Assert.LessOrEqual(strikeApproachFlips, 12, "sem ida-e-volta Strike<->Approach na borda do alcance");
            Assert.IsTrue(vanishSeen, "o Especial aconteceu na simulação");
            Assert.AreEqual(0f, vanishDrift, 1e-4f, "parado durante o sumiço do Boss");
        }

        [Test]
        public void Simulation_VanishHold_DoesNotChaseHiddenPivot()
        {
            // Boss sumido a 24 m: Decide devolve Hold mesmo fora do alcance; o herói não recebe destino
            var hero = new Vector2(8f, 8f);
            var hiddenPivot = new Vector2(44f, 20f);
            bool inReach = AutoCombatRules.InReach(hero, hiddenPivot, Boss, MeleeReach, false);
            Assert.IsFalse(inReach);
            Assert.AreEqual(AutoCombatAction.Hold, AutoCombatRules.Decide(false, false, inReach));
        }

        [Test]
        public void WorldClickIntent_EmptyGroundNeverMoves_AndBothLeftAndRightClickAttackEnemy()
        {
            // Chão vazio (sem inimigo sob o cursor): nunca inicia movimento por clique (esquerdo nem direito)
            Assert.AreEqual(WorldPointerClickIntent.None, AutoCombatRules.ResolveWorldClickIntent(leftClick: true, rightClick: false, hoveredEnemyTargetable: false));
            Assert.AreEqual(WorldPointerClickIntent.None, AutoCombatRules.ResolveWorldClickIntent(leftClick: false, rightClick: true, hoveredEnemyTargetable: false));
            Assert.AreEqual(WorldPointerClickIntent.None, AutoCombatRules.ResolveWorldClickIntent(leftClick: true, rightClick: true, hoveredEnemyTargetable: false));

            // Em cima de inimigo vivo/alvejável: tanto esquerdo quanto direito atacam imediatamente
            Assert.AreEqual(WorldPointerClickIntent.AttackEnemy, AutoCombatRules.ResolveWorldClickIntent(leftClick: true, rightClick: false, hoveredEnemyTargetable: true));
            Assert.AreEqual(WorldPointerClickIntent.AttackEnemyAutoChain, AutoCombatRules.ResolveWorldClickIntent(leftClick: false, rightClick: true, hoveredEnemyTargetable: true));
            Assert.AreEqual(WorldPointerClickIntent.None, AutoCombatRules.ResolveWorldClickIntent(leftClick: false, rightClick: false, hoveredEnemyTargetable: true));
        }
    }
}
