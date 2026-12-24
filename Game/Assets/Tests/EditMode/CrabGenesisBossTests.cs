using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// feat/boss-genese — 1º Boss (Devorador de Crosta) com o Cristal da Gênese Viva: Pinça Regenerativa (cancelar →
    /// Quebra de Postura), Raízes Sísmicas (Enraizado, duração, corte por aliado), Nódulos Vitais (cura + redução de dano,
    /// Poça Luminosa), Troca de Casca (núcleo exposto após a investida) e a skill Raízes da Gênese (comum preso, pesado/chefe lento).
    /// </summary>
    public class CrabGenesisBossTests
    {
        private const int Hp = 1000;

        private static CrabGenesisMechanics NewMech() => new CrabGenesisMechanics(Hp);

        private static void BreakLeftClaw(CrabGenesisMechanics g)
        {
            // HP leva 60% no braço blindado; a blindagem (6% do HP máx.) leva o golpe cheio
            for (int i = 0; i < 20 && g.Claws[0].State == CrabClawState.Armored; i++) g.OnDamageApplied(6, CrabHitZone.LeftClaw);
        }

        private static bool Has(List<CrabGenesisEvent> evs, CrabGenesisEventKind k)
        {
            foreach (var e in evs) if (e.Kind == k) return true;
            return false;
        }

        // ───────── 1. Pinça Regenerativa ─────────

        [Test]
        public void Claw_BreaksIntoRegeneration_WeakPointTakesDoubleDamage()
        {
            var g = NewMech();
            Assert.AreEqual(CrabGenesisTuning.ArmoredClawHpDamageFactor, g.IncomingDamageMultiplier(CrabHitZone.LeftClaw), 1e-4, "pinça blindada protege o HP");
            BreakLeftClaw(g);
            Assert.AreEqual(CrabClawState.Regenerating, g.Claws[0].State);
            Assert.IsTrue(g.Claws[0].IsWeakPoint);
            Assert.AreEqual(CrabGenesisTuning.RegenWeakPointDamageMultiplier, g.IncomingDamageMultiplier(CrabHitZone.LeftClaw), 1e-4, "ponto fraco esmeralda: ×2");
            var evs = g.DrainEvents();
            Assert.IsTrue(Has(evs, CrabGenesisEventKind.ClawBroken));
            Assert.IsTrue(Has(evs, CrabGenesisEventKind.ClawRegenStarted), "a regeneração avisa a apresentação (abre a Pausa Tática na 1ª vez)");
        }

        [Test]
        public void Claw_FocusDuringRegen_CancelsAndCausesPostureBreakStagger()
        {
            var g = NewMech();
            BreakLeftClaw(g);
            g.DrainEvents();
            Assert.IsFalse(g.IsStaggered);
            int need = (int)System.Math.Ceiling(Hp * CrabGenesisTuning.RegenCancelDamageFraction); // 3% do HP máx. focado
            g.OnDamageApplied(need - 1, CrabHitZone.LeftClaw);
            Assert.AreEqual(CrabClawState.Regenerating, g.Claws[0].State, "abaixo do limiar ainda regenera");
            g.OnDamageApplied(1, CrabHitZone.LeftClaw);
            Assert.AreEqual(CrabClawState.Severed, g.Claws[0].State, "regeneração cancelada");
            Assert.IsTrue(g.IsStaggered, "cancelar a regeneração derruba o Boss (Quebra de Postura)");
            Assert.AreEqual(CrabGenesisTuning.StaggerSeconds, g.StaggerRemaining, 1e-4);
            Assert.AreEqual(CrabGenesisTuning.StaggeredDamageTakenMultiplier, g.IncomingDamageMultiplier(CrabHitZone.Body), 1e-4, "derrubado toma +50%");
            var evs = g.DrainEvents();
            Assert.IsTrue(Has(evs, CrabGenesisEventKind.ClawRegenCancelled));
            Assert.IsTrue(Has(evs, CrabGenesisEventKind.PostureBroken));
            Assert.AreEqual(CrabHitZone.Body, g.EffectiveZone(CrabHitZone.LeftClaw), "sem pinça, o golpe vai ao corpo");
            g.Tick(CrabGenesisTuning.StaggerSeconds + 0.01f, Hp, null);
            Assert.IsFalse(g.IsStaggered);
        }

        [Test]
        public void Claw_IgnoredRegen_CompletesAsCrystalClaw()
        {
            var g = NewMech();
            float originalArmor = g.Claws[0].ArmorMax;
            BreakLeftClaw(g);
            g.Tick(CrabGenesisTuning.ClawRegenSeconds + 0.05f, Hp, null);
            Assert.AreEqual(CrabClawState.Armored, g.Claws[0].State);
            // A pinça de cristal nasce mais frágil (70% da blindagem original) e já cheia.
            Assert.AreEqual(originalArmor * CrabGenesisTuning.RegrownCrystalArmorFraction, g.Claws[0].ArmorMax, 0.01f);
            Assert.AreEqual(g.Claws[0].ArmorMax, g.Claws[0].Armor, 0.01f);
            Assert.IsTrue(Has(g.DrainEvents(), CrabGenesisEventKind.ClawRegenCompleted));
            Assert.IsFalse(g.IsStaggered);
        }

        [Test]
        public void Brain_ClawFocusCancel_EntersStaggeredMove()
        {
            var brain = new CrabBossCombatBrain(bossLevel: 6, startX: 0f, startZ: 0f);
            for (int i = 0; i < 200 && brain.Genesis.Claws[1].State == CrabClawState.Armored; i++) brain.TakeDamage(brain.MaxHp / 50, 0f, 0f, CrabHitZone.RightClaw);
            Assert.AreEqual(CrabClawState.Regenerating, brain.Genesis.Claws[1].State);
            for (int i = 0; i < 50 && !brain.Genesis.IsStaggered; i++) brain.TakeDamage(brain.MaxHp / 100, 0f, 0f, CrabHitZone.RightClaw);
            Assert.IsTrue(brain.Genesis.IsStaggered);
            Assert.AreEqual(CrabBossMoveKind.Staggered, brain.CurrentMove);
            brain.Tick(1f, 0f, 3f, 0f, 5, 6, out var outcome);
            Assert.IsNull(outcome, "derrubado não ataca");
            Assert.AreEqual(CrabBossMoveKind.Staggered, brain.CurrentMove);
            TestContext.WriteLine($"Boss Lv6 MaxHp={brain.MaxHp} Atk={brain.AttackPower} Def={brain.DefensePower}");
        }

        // ───────── 2. Raízes Sísmicas ─────────

        [Test]
        public void Roots_LineStrike_RootsInsideOnly_ForThreeSeconds()
        {
            var g = NewMech();
            g.BeginRootStrike(0f, 0f, 0f, 10f);
            Assert.AreEqual(GenesisRootShape.Line, g.RootStrike.Shape);
            Assert.IsTrue(g.IsTelegraphing, "telegraph no chão + raízes da casca em esmeralda");
            Assert.AreEqual(CrabGenesisTuning.RootTelegraphSeconds, g.RootStrike.TelegraphTotal, 1e-4);
            var rooted = g.ResolveRootStrike(new[] { ("hero", 0.5f, 8f), ("partner", 6f, 4f) });
            CollectionAssert.AreEqual(new[] { "hero" }, rooted);
            Assert.IsTrue(g.IsRooted("hero"));
            Assert.IsFalse(g.IsRooted("partner"));
            Assert.AreEqual(CrabGenesisTuning.RootedSeconds, g.RootRemaining("hero"), 1e-4);
            Assert.AreEqual("hero", g.FollowUpChargeUnitId, "quem ficou preso leva a investida de punição");
            g.Tick(CrabGenesisTuning.RootedSeconds - 0.1f, Hp, null);
            Assert.IsTrue(g.IsRooted("hero"));
            g.Tick(0.2f, Hp, null);
            Assert.IsFalse(g.IsRooted("hero"), "raízes soltam sozinhas após 3 s");
        }

        [Test]
        public void Roots_SecondStrikeIsCone_HitsInsideTheFan()
        {
            var g = NewMech();
            g.BeginRootStrike(0f, 0f, 0f, 10f);
            g.ResolveRootStrike(new (string, float, float)[0]);
            g.BeginRootStrike(0f, 0f, 0f, 10f);
            Assert.AreEqual(GenesisRootShape.Cone, g.RootStrike.Shape, "alterna linha / leque");
            Assert.IsTrue(g.RootStrike.Contains(3f, 7f), "dentro do leque de 32°");
            Assert.IsFalse(g.RootStrike.Contains(8f, 3f), "fora do ângulo");
            Assert.IsFalse(g.RootStrike.Contains(0f, CrabGenesisTuning.RootConeRadius + 1f), "fora do raio");
        }

        [Test]
        public void Roots_AllyCutsWithinReach_FreesAndCancelsPunishCharge()
        {
            var g = NewMech();
            g.BeginRootStrike(0f, 0f, 0f, 10f);
            g.ResolveRootStrike(new[] { ("hero", 0f, 6f) });
            Assert.IsFalse(g.TryCutRoots("hero", 0f, 6f + CrabGenesisTuning.RootCutReachMeters + 0.5f), "longe demais para cortar");
            Assert.IsTrue(g.IsRooted("hero"));
            Assert.IsTrue(g.TryCutRoots("hero", 1.5f, 6.5f));
            Assert.IsFalse(g.IsRooted("hero"));
            Assert.IsNull(g.FollowUpChargeUnitId, "corte antes do rugido cancela a investida de punição");
            Assert.IsTrue(Has(g.DrainEvents(), CrabGenesisEventKind.RootsCut));
        }

        [Test]
        public void Brain_RootSlam_TelegraphsThenRootsThenPunishCharge()
        {
            var brain = new CrabBossCombatBrain(bossLevel: 6, startX: 0f, startZ: 0f) { BoundsHalfExtent = 30f };
            brain.RootTargetsProvider = () => new[] { (CrabBossCombatBrain.HeroTargetId, 0f, 7f) };
            bool sawTelegraph = false, rooted = false, charged = false;
            for (int i = 0; i < 400 && !charged; i++)
            {
                brain.Tick(0.05f, 0f, 7f, 0f, 5, 6, out var o);
                if (brain.CurrentMove == CrabBossMoveKind.SeismicRootSlam && brain.Genesis.RootStrike.IsTelegraphing) sawTelegraph = true;
                if (o != null && o.Move == CrabBossMoveKind.SeismicRootSlam && brain.LastRootedUnitIds.Contains("hero"))
                {
                    rooted = true;
                    Assert.AreEqual(StatusEffectType.Immobilize, o.AppliedStatus);
                    Assert.Greater(o.DamageDealt, 0);
                }
                if (rooted && brain.CurrentMove == CrabBossMoveKind.Charge) { charged = true; Assert.AreEqual("hero", brain.ChargeTargetUnitId); }
            }
            Assert.IsTrue(sawTelegraph, "o golpe das raízes tem telegraph");
            Assert.IsTrue(rooted, "quem ficou na área foi enraizado");
            Assert.IsTrue(charged, "investida de punição no preso");
        }

        // ───────── 3. Fase 2: Nódulos Vitais ─────────

        [Test]
        public void Phase2_NodesSprout_HealBoss_AndHardenCarapace()
        {
            var g = NewMech();
            Assert.IsFalse(g.UpdatePhase(600, (x, z) => true, 0f, 0f, 14f, 0f, 0f));
            Assert.IsTrue(g.UpdatePhase(500, (x, z) => true, 0f, 0f, 14f, 3f, 3f));
            Assert.AreEqual(CrabGenesisPhase.Phase2SporeBloom, g.Phase);
            Assert.IsTrue(g.IsInnerTreeLit, "a árvore interna acende");
            Assert.AreEqual(CrabGenesisTuning.VitalNodeCount, g.AliveNodeCount);
            foreach (var n in g.Nodes) Assert.Greater(System.Math.Abs(n.X) + System.Math.Abs(n.Z), 10f, "nos cantos da arena");
            Assert.AreEqual(3 * CrabGenesisTuning.NodeDamageReductionEach, g.NodeDamageReduction, 1e-4);
            Assert.AreEqual(1f - 3 * CrabGenesisTuning.NodeDamageReductionEach, g.IncomingDamageMultiplier(CrabHitZone.Body), 1e-4);

            int healed = 0;
            for (int i = 0; i < 20; i++) g.Tick(0.5f, 400 + healed, h => healed += h);
            Assert.Greater(healed, 0, "nódulos curam o Boss");
            int capped = 0;
            g.Tick(5f, 500, h => capped += h);
            Assert.AreEqual(0, capped, "a cura nunca passa de 50% (não desfaz a fase)");
        }

        [Test]
        public void Phase2_NodePullsToWalkableGround()
        {
            var g = NewMech();
            g.UpdatePhase(500, (x, z) => System.Math.Abs(x) < 6f && System.Math.Abs(z) < 6f, 0f, 0f, 14f, 0f, 0f);
            Assert.Greater(g.Nodes.Count, 0);
            foreach (var n in g.Nodes) Assert.IsTrue(System.Math.Abs(n.X) < 6f && System.Math.Abs(n.Z) < 6f, "puxado até chão andável");
        }

        [Test]
        public void Phase2_DestroyedNode_LeavesHealingPool()
        {
            var g = NewMech();
            g.UpdatePhase(500, (x, z) => true, 0f, 0f, 14f, 0f, 0f);
            var n = g.Nodes[0];
            int dealt = g.DamageNode(0, n.MaxHp + 50);
            Assert.AreEqual(n.MaxHp, dealt, "não passa do HP do nódulo");
            Assert.IsFalse(n.IsAlive);
            Assert.AreEqual(2, g.AliveNodeCount);
            Assert.AreEqual(2 * CrabGenesisTuning.NodeDamageReductionEach, g.NodeDamageReduction, 1e-4, "menos um nódulo = menos blindagem");
            Assert.AreEqual(1, g.Pools.Count, "nódulo destruído deixa a Poça Luminosa");
            float carry = 0f;
            int heal = 0;
            for (int i = 0; i < 10; i++) heal += g.PoolHealFor(n.X + 1f, n.Z, 200, 0.1f, ref carry);
            Assert.AreEqual(3, heal, "1,5% do HP máx./s da unidade (200 HP × 1 s)");
            float c2 = 0f;
            Assert.AreEqual(0, g.PoolHealFor(n.X + CrabGenesisTuning.PoolRadius + 1f, n.Z, 200, 1f, ref c2), "fora da poça não cura");
            g.Tick(CrabGenesisTuning.PoolSeconds + 0.1f, 500, null);
            Assert.AreEqual(0, g.Pools.Count, "a poça seca");
        }

        // ───────── 4. 25%: Troca de Casca ─────────

        [Test]
        public void Phase3_ShellMolt_SlowerHeavier_CoreExposedAfterCharge()
        {
            var g = NewMech();
            g.UpdatePhase(500, (x, z) => true, 0f, 0f, 14f, 0f, 0f);
            Assert.IsTrue(g.UpdatePhase(250, (x, z) => true, 0f, 0f, 14f, 0f, 0f));
            Assert.AreEqual(CrabGenesisPhase.Phase3ShellMolt, g.Phase);
            Assert.AreEqual(CrabGenesisTuning.MoltAttackDurationScale, g.AttackDurationScale, 1e-4, "golpes mais lentos");
            Assert.AreEqual(CrabGenesisTuning.MoltAttackDamageScale, g.AttackDamageScale, 1e-4, "e mais pesados");
            foreach (var n in g.Nodes) g.DamageNode(n.Index, n.MaxHp);
            g.OnChargeFinished();
            Assert.IsTrue(g.IsCoreExposed);
            Assert.AreEqual(CrabGenesisTuning.CoreExposedDamageMultiplier, g.IncomingDamageMultiplier(CrabHitZone.Body), 1e-4, "janela de finalização");
            g.Tick(CrabGenesisTuning.CoreExposedSeconds + 0.05f, 250, null);
            Assert.IsFalse(g.IsCoreExposed, "a janela fecha");
        }

        [Test]
        public void Phase1_ChargeDoesNotExposeCore()
        {
            var g = NewMech();
            g.OnChargeFinished();
            Assert.IsFalse(g.IsCoreExposed);
        }

        [Test]
        public void Brain_Phase3_ChargeEndsInCoreExposedMove()
        {
            var brain = new CrabBossCombatBrain(bossLevel: 6, startX: 0f, startZ: 0f) { BoundsHalfExtent = 40f };
            brain.TakeDamage((int)(brain.MaxHp * 0.76f), 0f, 0f);
            Assert.AreEqual(CrabGenesisPhase.Phase3ShellMolt, brain.Genesis.Phase);
            foreach (var n in brain.Genesis.Nodes) brain.DamageVitalNode(n.Index, n.MaxHp, out _);
            bool exposed = false;
            for (int i = 0; i < 1200 && !exposed; i++)
            {
                brain.Tick(0.05f, 0f, 14f, 0f, 5, 6, out _);
                if (brain.CurrentMove == CrabBossMoveKind.CoreExposed) exposed = true;
            }
            Assert.IsTrue(exposed, "a investida da fase 3 termina com o núcleo exposto");
            Assert.IsTrue(brain.Genesis.IsCoreExposed);
        }

        // ───────── 5. Skill Raízes da Gênese ─────────

        [Test]
        public void Skill_RootsCommon_SlowsHeavyAndBoss()
        {
            GenesisRootsSkill.ResolveRootEffect(GenesisRootsSkill.Classify(false, MonsterCombatRank.Soldier), out var sc, out float tc);
            Assert.AreEqual(StatusEffectType.Immobilize, sc);
            Assert.AreEqual(GenesisRootsSkill.CommonRootSeconds, tc, 1e-4);
            GenesisRootsSkill.ResolveRootEffect(GenesisRootsSkill.Classify(false, MonsterCombatRank.General), out var sh, out float th);
            Assert.AreEqual(StatusEffectType.Slow, sh, "pesado fica lento, não preso");
            Assert.AreEqual(GenesisRootsSkill.HeavySlowSeconds, th, 1e-4);
            GenesisRootsSkill.ResolveRootEffect(GenesisRootsSkill.Classify(true, MonsterCombatRank.UniqueBoss), out var sb, out float tb);
            Assert.AreEqual(StatusEffectType.Slow, sb, "chefe fica lento, nunca preso");
            Assert.AreEqual(GenesisRootsSkill.BossSlowSeconds, tb, 1e-4);

            var common = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(common, sc, tc);
            Assert.IsFalse(MapStatusRules.CanMove(common), "comum preso no lugar");
            Assert.AreEqual(0f, MapStatusRules.MoveSpeedMultiplier(common), 1e-4);
            var heavy = new List<ActiveStatusEffect>();
            MapStatusRules.ApplyOrRefresh(heavy, sh, th);
            Assert.IsTrue(MapStatusRules.CanMove(heavy));
            Assert.Less(MapStatusRules.MoveSpeedMultiplier(heavy), 1f, "pesado lento");
        }

        [Test]
        public void Skill_BossSlow_HalvesBossMovement()
        {
            var a = new CrabBossCombatBrain(bossLevel: 6, startX: 0f, startZ: 0f) { BoundsHalfExtent = 60f };
            var b = new CrabBossCombatBrain(bossLevel: 6, startX: 0f, startZ: 0f) { BoundsHalfExtent = 60f };
            b.ApplyExternalSlow(GenesisRootsSkill.BossSlowSeconds);
            for (int i = 0; i < 5; i++) { a.Tick(0.1f, 0f, 40f, 0f, 5, 6, out _); b.Tick(0.1f, 0f, 40f, 0f, 5, 6, out _); }
            Assert.Greater(a.PosZ, 0.1f);
            Assert.AreEqual(a.PosZ * GenesisRootsSkill.SlowMoveMultiplier, b.PosZ, 0.05f, "chefe Lento anda na metade");
            b.Tick(GenesisRootsSkill.BossSlowSeconds, 0f, 0f, 0f, 5, 6, out _);
            Assert.AreEqual(0f, b.ExternalSlowRemaining, 1e-4);
        }

        [Test]
        public void Skill_WaveGeometry_ConeInFront()
        {
            Assert.IsTrue(GenesisRootsSkill.IsInWave(0f, 0f, 0f, 1f, 0f, 6f));
            Assert.IsTrue(GenesisRootsSkill.IsInWave(0f, 0f, 0f, 1f, 2.5f, 6f), "dentro de 28°");
            Assert.IsFalse(GenesisRootsSkill.IsInWave(0f, 0f, 0f, 1f, 6f, 2f), "fora do ângulo");
            Assert.IsFalse(GenesisRootsSkill.IsInWave(0f, 0f, 0f, 1f, 0f, -3f), "atrás do Portador");
            Assert.IsFalse(GenesisRootsSkill.IsInWave(0f, 0f, 0f, 1f, 0f, GenesisRootsSkill.RangeMeters + 1f), "fora do alcance");
            Assert.IsTrue(GenesisRootsSkill.IsInWave(0f, 0f, 0f, 1f, 0f, GenesisRootsSkill.RangeMeters + 1f, 2f), "corpo grande entra pela borda");
        }

        [Test]
        public void Skill_GrantedOnceWithRelicItem_CostAndCooldownBalanced()
        {
            var hero = new CombatUnitState { UnitId = "hero", Name = "Kael", CurrentMp = 40 };
            var inv = new InventorySystem();
            Assert.IsFalse(GenesisRootsSkill.IsUnlocked(hero));
            Assert.IsFalse(GenesisRootsSkill.CanCast(hero, 0f, out _), "bloqueada antes do Boss");
            Assert.IsTrue(GenesisRootsSkill.GrantFromBossDefeat(hero, inv));
            Assert.IsFalse(GenesisRootsSkill.GrantFromBossDefeat(hero, inv), "não duplica");
            Assert.IsTrue(GenesisRootsSkill.IsUnlocked(hero));
            Assert.AreEqual(1, inv.GetCount(GenesisRootsSkill.RelicItemId));
            Assert.IsNotNull(ItemCatalog.Get(GenesisRootsSkill.RelicItemId), "relíquia no catálogo");
            Assert.IsTrue(GenesisRootsSkill.CanCast(hero, 0f, out _));
            Assert.IsFalse(GenesisRootsSkill.CanCast(hero, 5f, out _), "em recarga");
            hero.CurrentMp = GenesisRootsSkill.MpCost - 1;
            Assert.IsFalse(GenesisRootsSkill.CanCast(hero, 0f, out _), "sem MP");
            // entre Lâmina do Destino (8 MP/5 s) e Quebra do Casulo (16 MP/20 s, 1,58×): controle com dano moderado
            Assert.That(GenesisRootsSkill.MpCost, Is.InRange(10, 16));
            Assert.That(GenesisRootsSkill.CooldownSeconds, Is.InRange(12f, 20f));
            Assert.Less(GenesisRootsSkill.PowerMultiplier, 1.58f);
            var slot = GenesisRootsSkill.BuildSlot(hero);
            Assert.AreEqual(GenesisRootsSkill.SkillId, slot.SkillId);
            Assert.IsTrue(slot.Description.Contains("Kael"), "[Portador] vira o nome do herói");
            Assert.IsTrue(GenesisRootsSkill.RelicDescriptionPt.Contains("Vael-Mora") && GenesisRootsSkill.RelicDescriptionEn.Contains("Vael-Mora"), "gancho narrativo");
        }

        [Test]
        public void AllNewBossMoves_HaveAnimationClips()
        {
            foreach (var m in new[] { CrabBossMoveKind.SeismicRootSlam, CrabBossMoveKind.Staggered, CrabBossMoveKind.PhaseShift, CrabBossMoveKind.CoreExposed })
                Assert.IsFalse(string.IsNullOrEmpty(CrabBossCombatBrain.GetAnimationClipName(m)), m.ToString());
        }

        // ───────── 6. Correções de Stun, Fila de Skill, Recursos e Retorno do Especial ─────────

        [Test]
        public void FixRules_ShouldApplyBossStun_RespectsDodgeImmunityGearAndPostStunDR()
        {
            Assert.IsFalse(CrabBossCombatFixRules.ShouldApplyBossStun(partyHitLanded: false, heroAlive: true, hasDebuffImmunity: false, gearBlocked: false, postStunImmunityRemaining: 0f), "esquiva/safe-area bloqueia stun");
            Assert.IsFalse(CrabBossCombatFixRules.ShouldApplyBossStun(partyHitLanded: true, heroAlive: false, hasDebuffImmunity: false, gearBlocked: false, postStunImmunityRemaining: 0f), "herói morto não recebe stun");
            Assert.IsFalse(CrabBossCombatFixRules.ShouldApplyBossStun(partyHitLanded: true, heroAlive: true, hasDebuffImmunity: true, gearBlocked: false, postStunImmunityRemaining: 0f), "imunidade a debuff bloqueia stun");
            Assert.IsFalse(CrabBossCombatFixRules.ShouldApplyBossStun(partyHitLanded: true, heroAlive: true, hasDebuffImmunity: false, gearBlocked: true, postStunImmunityRemaining: 0f), "resistência de equipamento bloqueia stun");
            Assert.IsFalse(CrabBossCombatFixRules.ShouldApplyBossStun(partyHitLanded: true, heroAlive: true, hasDebuffImmunity: false, gearBlocked: false, postStunImmunityRemaining: 2.5f), "DR pós-stun bloqueia permastun");
            Assert.IsTrue(CrabBossCombatFixRules.ShouldApplyBossStun(partyHitLanded: true, heroAlive: true, hasDebuffImmunity: false, gearBlocked: false, postStunImmunityRemaining: 0f), "acerto limpo sem imunidade aplica stun");
        }

        [Test]
        public void FixRules_ComputeRealtimeHeroStunSeconds_CapsAtMax()
        {
            Assert.AreEqual(0f, CrabBossCombatFixRules.ComputeRealtimeHeroStunSeconds(0f), 1e-4);
            Assert.AreEqual(0f, CrabBossCombatFixRules.ComputeRealtimeHeroStunSeconds(-1f), 1e-4);
            Assert.AreEqual(0.8f, CrabBossCombatFixRules.ComputeRealtimeHeroStunSeconds(0.8f), 1e-4);
            Assert.AreEqual(CrabBossCombatFixRules.MaxRealtimeHeroStunSeconds, CrabBossCombatFixRules.ComputeRealtimeHeroStunSeconds(2.5f), 1e-4);
        }

        [Test]
        public void FixRules_ShouldDropQueuedSkillForCooldown_WaitsDuringGlobalCooldownOnly()
        {
            Assert.IsFalse(CrabBossCombatFixRules.ShouldDropQueuedSkillForCooldown(ownSkillCooldownRemaining: 0f, effectiveCooldownRemaining: 0.9f), "GCD não deve descartar skill enfileirada");
            Assert.IsTrue(CrabBossCombatFixRules.ShouldDropQueuedSkillForCooldown(ownSkillCooldownRemaining: 3.2f, effectiveCooldownRemaining: 3.2f), "cooldown próprio descarta fila");
        }

        [Test]
        public void FixRules_CanCommitSkillResources_BlocksVanishedOrObstructedTarget()
        {
            Assert.IsTrue(CrabBossCombatFixRules.CanCommitSkillResources(requiresTarget: false, targetAlive: false, targetTargetable: false, hasClearLos: false));
            Assert.IsFalse(CrabBossCombatFixRules.CanCommitSkillResources(requiresTarget: true, targetAlive: true, targetTargetable: false, hasClearLos: true), "boss sumido não cobra MP/CD");
            Assert.IsFalse(CrabBossCombatFixRules.CanCommitSkillResources(requiresTarget: true, targetAlive: true, targetTargetable: true, hasClearLos: false), "LOS bloqueado não cobra MP/CD");
            Assert.IsFalse(CrabBossCombatFixRules.CanCommitSkillResources(requiresTarget: true, targetAlive: false, targetTargetable: true, hasClearLos: true), "alvo morto não cobra MP/CD");
            Assert.IsTrue(CrabBossCombatFixRules.CanCommitSkillResources(requiresTarget: true, targetAlive: true, targetTargetable: true, hasClearLos: true));
        }

        [Test]
        public void FixRules_ShouldDisplayWeakPointEmerald_OnlyWhenRegeneratingAliveAndVisible()
        {
            Assert.IsTrue(CrabBossCombatFixRules.ShouldDisplayWeakPointEmerald(clawIsWeakPoint: true, bossDead: false, bossVanished: false));
            Assert.IsFalse(CrabBossCombatFixRules.ShouldDisplayWeakPointEmerald(clawIsWeakPoint: false, bossDead: false, bossVanished: false));
            Assert.IsFalse(CrabBossCombatFixRules.ShouldDisplayWeakPointEmerald(clawIsWeakPoint: true, bossDead: true, bossVanished: false));
            Assert.IsFalse(CrabBossCombatFixRules.ShouldDisplayWeakPointEmerald(clawIsWeakPoint: true, bossDead: false, bossVanished: true));
        }

        [Test]
        public void Brain_StaggerWhileVanishedInSpecial_StillCountsDownAndReturnsBoss()
        {
            var brain = new CrabBossCombatBrain(bossLevel: 6, startX: 0f, startZ: 0f) { BoundsHalfExtent = 40f };
            // Força quebra de pinça e stagger ANTES de entrar no Especial para validar que TriggerSpecialLightOrb recusa.
            for (int i = 0; i < 200 && !brain.Genesis.IsStaggered; i++) brain.TakeDamage(brain.MaxHp / 50, 0f, 0f, CrabHitZone.LeftClaw);
            Assert.IsTrue(brain.Genesis.IsStaggered);
            brain.TriggerSpecialLightOrb(8f, 8f);
            Assert.IsFalse(brain.IsVanishedInSpecial, "derrubado não pode iniciar o Especial sumido");

            // Agora espera o stagger passar, dispara o Especial, e garante que mesmo se Genesis entrar em stagger o countdown termina e retorna o Boss.
            brain.Genesis.Tick(CrabGenesisTuning.StaggerSeconds + 0.1f, brain.CurrentHp, null);
            Assert.IsFalse(brain.Genesis.IsStaggered);
            brain.TriggerSpecialLightOrb(10f, 10f);
            Assert.IsTrue(brain.IsVanishedInSpecial);

            // Dano direto na pinça durante o vanish é ignorado, mas simulamos stagger via Genesis.OnDamageApplied caso um DoT/estado cruzasse o frame.
            for (int i = 0; i < 200 && !brain.Genesis.IsStaggered; i++)
                brain.Genesis.OnDamageApplied(brain.MaxHp / 50, CrabHitZone.RightClaw);
            Assert.IsTrue(brain.Genesis.IsStaggered, "pré-condição: Boss entrou em stagger enquanto estava sumido");
            int safety = 0;
            while (brain.IsVanishedInSpecial && safety++ < 100)
                brain.Tick(0.05f, 0f, 0f, 0f, 5, 6, out _);
            Assert.IsFalse(brain.IsVanishedInSpecial, "countdown do Bolão de Luz deve sempre trazer o Boss de volta mesmo em stagger");
            Assert.AreEqual(10f, brain.PosX, 0.01f);
            Assert.AreEqual(10f, brain.PosZ, 0.01f);
        }
    }
}
