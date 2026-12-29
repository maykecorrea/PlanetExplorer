using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class VoidSpecterSummonRulesTests
    {
        private static CombatUnitState CreateVoidHeroUnit(string unitId = "hero_void_test", int rank = 1, bool ascended = false)
        {
            SkillTreeSystem.EnsureInitialized();
            var unit = new CombatUnitState
            {
                UnitId = unitId,
                Name = "Kael",
                IsPlayerTeam = true,
                Level = 18,
                ActiveJob = JobType.Colonist,
                ArcanaClassId = "sucateiro",
                BaseLineageId = ClonePathCatalog.PathVazioId,
                BaseMaxHp = 800,
                CurrentHp = 800,
                BaseMaxMp = 320,
                CurrentMp = 320,
                BaseAtk = 32,
                BaseMag = 54,
                BaseDef = 24,
                BaseSpeed = 16,
                Position = new TileCoord(0, 0)
            };
            unit.SetSkillRank(ClonePathCatalog.VazToqueEntropia, 1);
            if (rank > 0)
            {
                unit.SetSkillRank(ClonePathCatalog.VazInvocarEspectro, rank);
                SkillHotbarBindings.BindNewlyLearnedSkill(unit, ClonePathCatalog.VazInvocarEspectro);
            }
            if (ascended)
                unit.SetSkillTranscended(ClonePathCatalog.VazInvocarEspectro, true);
            return unit;
        }

        private static WorldGrid3D CreateFlatWalkableGrid(int halfExtent = 8)
        {
            var grid = new WorldGrid3D(1337, PlanetBiome.Temperate);
            for (int z = -halfExtent; z <= halfExtent; z++)
            {
                for (int x = -halfExtent; x <= halfExtent; x++)
                {
                    var cell = grid.GetTile(x, z);
                    cell.Ground = GroundType.Grass;
                    cell.Height = 1;
                    cell.Structure = null;
                }
            }
            return grid;
        }

        [Test]
        public void VoidSpecterSummonRules_ConstantsAndPureHelpers_MatchCanonicalSpec()
        {
            Assert.AreEqual(12.0f, VoidSpecterSummonRules.DefaultDurationSeconds, 0.0001f);
            Assert.AreEqual(15.0f, VoidSpecterSummonRules.AscendedDurationSeconds, 0.0001f);
            Assert.AreEqual(3, VoidSpecterSummonRules.MaxSimultaneousSpecters);
            Assert.AreEqual(0.28f, VoidSpecterSummonRules.InitialAttackDelaySeconds, 0.0001f);
            Assert.AreEqual(1.15f, VoidSpecterSummonRules.PowerCastIntervalSeconds, 0.0001f);
            Assert.AreEqual(16.0f, VoidSpecterSummonRules.SearchRadiusMeters, 0.0001f);
            Assert.AreEqual(6.5f, VoidSpecterSummonRules.PreferredCastRangeMeters, 0.0001f);
            Assert.AreEqual(2.6f, VoidSpecterSummonRules.MinStandOffRangeMeters, 0.0001f);
            Assert.AreEqual(8.4f, VoidSpecterSummonRules.ChaseSpeedMetersPerSecond, 0.0001f);
            Assert.AreEqual(6.4f, VoidSpecterSummonRules.FollowSpeedMetersPerSecond, 0.0001f);
            Assert.AreEqual(2.15f, VoidSpecterSummonRules.FollowOrbitRadiusMeters, 0.0001f);
            Assert.AreEqual(26.0f, VoidSpecterSummonRules.BoltProjectileSpeedMetersPerSecond, 0.0001f);
            Assert.AreEqual(2.1f, VoidSpecterSummonRules.BoltSplashRadiusMeters, 0.0001f);
            Assert.AreEqual(0.58f, VoidSpecterSummonRules.BaseBoltPowerFactor, 0.0001f);
            Assert.AreEqual(1.24f, VoidSpecterSummonRules.OverchargeMultiplier, 0.0001f);
            Assert.AreEqual(1.32f, VoidSpecterSummonRules.AscendedOverchargeMultiplier, 0.0001f);
            Assert.AreEqual(3, VoidSpecterSummonRules.TacticalTurnDuration);

            // IsVoidSpecterSkill
            Assert.IsTrue(VoidSpecterSummonRules.IsVoidSpecterSkill(ClonePathCatalog.VazInvocarEspectro));
            Assert.IsTrue(VoidSpecterSummonRules.IsVoidSpecterSkill("vaz_invocar_espectro"));
            Assert.IsTrue(VoidSpecterSummonRules.IsVoidSpecterSkill("  VAZ_INVOCAR_ESPECTRO  "));
            Assert.IsFalse(VoidSpecterSummonRules.IsVoidSpecterSkill(null));
            Assert.IsFalse(VoidSpecterSummonRules.IsVoidSpecterSkill(""));
            Assert.IsFalse(VoidSpecterSummonRules.IsVoidSpecterSkill("   "));
            Assert.IsFalse(VoidSpecterSummonRules.IsVoidSpecterSkill(ClonePathCatalog.VazToqueEntropia));
            Assert.IsFalse(VoidSpecterSummonRules.IsVoidSpecterSkill(ClonePathCatalog.VazColapsoApocalipse));
            Assert.IsFalse(VoidSpecterSummonRules.IsVoidSpecterSkill("inv_valkyrie_cryo"));

            // ResolveDurationSeconds & ResolveDurationForUnit
            Assert.AreEqual(12.0f, VoidSpecterSummonRules.ResolveDurationSeconds(false), 0.0001f);
            Assert.AreEqual(15.0f, VoidSpecterSummonRules.ResolveDurationSeconds(true), 0.0001f);
            Assert.AreEqual(8.5f, VoidSpecterSummonRules.ResolveDurationSeconds(false, 8.5f), 0.0001f);
            Assert.AreEqual(20.0f, VoidSpecterSummonRules.ResolveDurationSeconds(true, 20.0f), 0.0001f);
            Assert.AreEqual(15.0f, VoidSpecterSummonRules.ResolveDurationSeconds(true, 0f), 0.0001f);

            Assert.AreEqual(12.0f, VoidSpecterSummonRules.ResolveDurationForUnit(null), 0.0001f);
            var normalHero = CreateVoidHeroUnit("h_norm", rank: 3, ascended: false);
            var ascendedHero = CreateVoidHeroUnit("h_asc", rank: 5, ascended: true);
            Assert.AreEqual(12.0f, VoidSpecterSummonRules.ResolveDurationForUnit(normalHero), 0.0001f);
            Assert.AreEqual(15.0f, VoidSpecterSummonRules.ResolveDurationForUnit(ascendedHero), 0.0001f);

            // ComputeEffectivePowerMultiplier
            Assert.AreEqual(1.42f, VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(null, 1.42f), 0.0001f);
            Assert.AreEqual(1.0f, VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(null, 0.4f), 0.0001f);

            var rank1Hero = CreateVoidHeroUnit("h_r1", rank: 1, ascended: false);
            var rank5Hero = CreateVoidHeroUnit("h_r5", rank: 5, ascended: false);
            Assert.AreEqual(1.42f, VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(rank1Hero, 1.42f), 0.0001f);

            float expectedRank5 = 1.42f * SkillTreeSystem.GetRankPowerMultiplier(5);
            Assert.AreEqual(expectedRank5, VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(rank5Hero, 1.42f), 0.0001f);

            float expectedAscended = expectedRank5 * SkillAscensionConstants.LegendaryPowerMultiplier;
            Assert.AreEqual(expectedAscended, VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(ascendedHero, 1.42f), 0.001f);

            // IsOverchargeShot (every 3rd positive shot)
            Assert.IsFalse(VoidSpecterSummonRules.IsOverchargeShot(-3));
            Assert.IsFalse(VoidSpecterSummonRules.IsOverchargeShot(0));
            Assert.IsFalse(VoidSpecterSummonRules.IsOverchargeShot(1));
            Assert.IsFalse(VoidSpecterSummonRules.IsOverchargeShot(2));
            Assert.IsTrue(VoidSpecterSummonRules.IsOverchargeShot(3));
            Assert.IsFalse(VoidSpecterSummonRules.IsOverchargeShot(4));
            Assert.IsFalse(VoidSpecterSummonRules.IsOverchargeShot(5));
            Assert.IsTrue(VoidSpecterSummonRules.IsOverchargeShot(6));
            Assert.IsTrue(VoidSpecterSummonRules.IsOverchargeShot(9));
            Assert.IsTrue(VoidSpecterSummonRules.IsOverchargeShot(12));

            // ComputeBoltPowerMultiplier
            float normalBaseBolt = 1.42f * 0.58f;
            Assert.AreEqual(normalBaseBolt, VoidSpecterSummonRules.ComputeBoltPowerMultiplier(1.42f, 1, false), 0.0001f);
            Assert.AreEqual(normalBaseBolt, VoidSpecterSummonRules.ComputeBoltPowerMultiplier(1.42f, 2, false), 0.0001f);
            Assert.AreEqual(normalBaseBolt * 1.24f, VoidSpecterSummonRules.ComputeBoltPowerMultiplier(1.42f, 3, false), 0.0001f);
            Assert.AreEqual(normalBaseBolt, VoidSpecterSummonRules.ComputeBoltPowerMultiplier(1.42f, 4, true), 0.0001f);
            Assert.AreEqual(normalBaseBolt * 1.32f, VoidSpecterSummonRules.ComputeBoltPowerMultiplier(1.42f, 6, true), 0.0001f);
        }

        [Test]
        public void VoidSpecterRosterSim_Deterministic12sSimulation_LocksMovesMidRangeFiresBoltsAndExpiresAtZero()
        {
            var sim = new VoidSpecterRosterSim();
            int id = sim.Spawn(0f, 0f, VoidSpecterSummonRules.DefaultDurationSeconds, 1.42f, false, out int evicted);
            Assert.Greater(id, 0);
            Assert.AreEqual(0, evicted);
            Assert.AreEqual(1, sim.Count);

            var targets = new List<VoidSpecterTargetCandidate>
            {
                new VoidSpecterTargetCandidate(101, 14.0f, 0.0f, bodyRadius: 0.5f, isBoss: false)
            };

            var fireCommands = new List<VoidSpecterFireCommand>();
            var expiredIds = new List<int>();
            var allFired = new List<VoidSpecterFireCommand>();
            int overchargeCount = 0;

            const float dt = 0.1f;
            for (int step = 1; step <= 120; step++)
            {
                float elapsed = step * dt;
                sim.Step(dt, 0f, 0f, elapsed, targets, fireCommands, expiredIds);

                for (int i = 0; i < fireCommands.Count; i++)
                {
                    var cmd = fireCommands[i];
                    allFired.Add(cmd);
                    if (cmd.IsOvercharge) overchargeCount++;
                    Assert.AreEqual(id, cmd.SpecterId);
                    Assert.AreEqual(101, cmd.TargetId);
                    Assert.AreEqual(allFired.Count, cmd.ShotNumber);
                    Assert.AreEqual(VoidSpecterSummonRules.IsOverchargeShot(cmd.ShotNumber), cmd.IsOvercharge);
                    Assert.AreEqual(
                        VoidSpecterSummonRules.ComputeBoltPowerMultiplier(1.42f, cmd.ShotNumber, false),
                        cmd.BoltPowerMultiplier,
                        0.0001f);
                }

                if (step < 120)
                {
                    Assert.AreEqual(1, sim.Count, $"Espectro deveria continuar vivo no passo {step} ({elapsed:0.0}s).");
                    Assert.AreEqual(0, expiredIds.Count, $"Não deveria expirar antes de 12s (passo {step}).");
                    Assert.IsTrue(sim.TryGetSpecter(id, out var st));
                    Assert.IsTrue(st.HasTarget, $"Espectro deveria manter trava no alvo em {elapsed:0.0}s.");

                    if (step >= 15)
                    {
                        float distToTarget = Vec2XZ.Distance(st.PosX, st.PosZ, 14.0f, 0.0f);
                        float expectedPreferred = VoidSpecterSummonRules.PreferredCastRangeMeters + 0.5f;
                        Assert.AreEqual(expectedPreferred, distToTarget, 0.15f,
                            $"Espectro deveria estabilizar na média distância ({expectedPreferred}m).");
                    }
                }
                else
                {
                    Assert.AreEqual(0, sim.Count, "Espectro de 12s deve expirar ao atingir 0s.");
                    Assert.AreEqual(0f, sim.MaxRemainingSeconds, 0.0001f);
                    Assert.AreEqual(1, expiredIds.Count);
                    Assert.AreEqual(id, expiredIds[0]);
                }
            }

            Assert.GreaterOrEqual(allFired.Count, 9, $"Esperado >= 9 disparos em 12s, obteve {allFired.Count}.");
            Assert.GreaterOrEqual(overchargeCount, 3, $"Esperado >= 3 disparos sobrecarregados em 12s, obteve {overchargeCount}.");
        }

        [Test]
        public void VoidSpecterRosterSim_FollowsHeroWithoutTargets_BacksOffWhenTooClose_EvictsAtCap3_AndSupports15sAscended()
        {
            // 1. Segue o herói quando não há inimigos dentro de 16m
            var followSim = new VoidSpecterRosterSim();
            int followId = followSim.Spawn(0f, 0f, 12f, 1.42f, false, out _);
            var farTargets = new List<VoidSpecterTargetCandidate>
            {
                new VoidSpecterTargetCandidate(99, 55f, 55f, bodyRadius: 0.5f)
            };
            var fires = new List<VoidSpecterFireCommand>();
            var expired = new List<int>();
            const float dt = 0.1f;

            for (int step = 1; step <= 45; step++)
            {
                followSim.Step(dt, 18.0f, 6.0f, step * dt, farTargets, fires, expired);
                Assert.AreEqual(0, fires.Count, "Alvo a > 16m não pode ser alvejado.");
            }
            Assert.IsTrue(followSim.TryGetSpecter(followId, out var followState));
            Assert.IsFalse(followState.HasTarget);
            float distFromHero = Vec2XZ.Distance(followState.PosX, followState.PosZ, 18.0f, 6.0f);
            Assert.LessOrEqual(distFromHero, VoidSpecterSummonRules.FollowOrbitRadiusMeters + 0.35f,
                "Sem alvos próximos, o espectro deve acompanhar e orbitar o herói.");

            // 2. Recua respeitando MinStandOffRangeMeters se estiver colado no alvo
            var backoffSim = new VoidSpecterRosterSim();
            int backId = backoffSim.Spawn(0f, 0f, 12f, 1.42f, false, out _);
            var closeTargets = new List<VoidSpecterTargetCandidate>
            {
                new VoidSpecterTargetCandidate(10, 0.4f, 0f, bodyRadius: 0.5f)
            };
            for (int step = 1; step <= 10; step++)
                backoffSim.Step(dt, -4.0f, 0f, step * dt, closeTargets, fires, expired);
            Assert.IsTrue(backoffSim.TryGetSpecter(backId, out var backState));
            float backedDist = Vec2XZ.Distance(backState.PosX, backState.PosZ, 0.4f, 0f);
            Assert.GreaterOrEqual(backedDist, VoidSpecterSummonRules.MinStandOffRangeMeters + 0.4f,
                "Espectro colado ao inimigo deve recuar para manter distância mínima de conjuração.");

            // 3. Evicção FIFO no limite de 3 espectros simultâneos
            var capSim = new VoidSpecterRosterSim();
            int id1 = capSim.Spawn(0f, 0f, 12f, 1.42f, false, out int ev1);
            int id2 = capSim.Spawn(1f, 0f, 12f, 1.42f, false, out int ev2);
            int id3 = capSim.Spawn(2f, 0f, 12f, 1.42f, false, out int ev3);
            Assert.AreEqual(0, ev1);
            Assert.AreEqual(0, ev2);
            Assert.AreEqual(0, ev3);
            Assert.AreEqual(3, capSim.Count);

            int id4 = capSim.Spawn(3f, 0f, 12f, 1.42f, false, out int ev4);
            Assert.AreEqual(id1, ev4, "4ª invocação deve evictar exatamente o espectro mais antigo.");
            Assert.AreEqual(3, capSim.Count);
            Assert.IsFalse(capSim.TryGetSpecter(id1, out _));
            Assert.IsTrue(capSim.TryGetSpecter(id2, out _));
            Assert.IsTrue(capSim.TryGetSpecter(id3, out _));
            Assert.IsTrue(capSim.TryGetSpecter(id4, out _));

            // 4. Duração Ascendida (15s) + Overcharge Ascendido (1.32x)
            var ascSim = new VoidSpecterRosterSim();
            int ascId = ascSim.Spawn(0f, 0f, -1f, 2.0f, true, out _);
            var ascTargets = new List<VoidSpecterTargetCandidate>
            {
                new VoidSpecterTargetCandidate(77, 6.5f, 0f, bodyRadius: 0.5f)
            };
            int ascShots = 0;
            int ascOvercharges = 0;
            bool ascExpired = false;
            for (int step = 1; step <= 151; step++)
            {
                ascSim.Step(dt, 0f, 0f, step * dt, ascTargets, fires, expired);
                if (expired.Contains(ascId))
                    ascExpired = true;
                for (int i = 0; i < fires.Count; i++)
                {
                    ascShots++;
                    if (fires[i].IsOvercharge)
                    {
                        ascOvercharges++;
                        Assert.AreEqual(2.0f * 0.58f * 1.32f, fires[i].BoltPowerMultiplier, 0.0001f);
                    }
                }
                if (step == 148)
                    Assert.AreEqual(1, ascSim.Count, "Espectro ascendido deve seguir ativo aos 14.8s.");
            }
            Assert.AreEqual(0, ascSim.Count, "Espectro ascendido deve expirar após 15s.");
            Assert.IsTrue(ascExpired, "ID do espectro ascendido deve ser emitido em outExpiredIds ao expirar.");
            Assert.GreaterOrEqual(ascShots, 12);
            Assert.GreaterOrEqual(ascOvercharges, 4);
        }

        [Test]
        public void ClonePathCatalog_VazInvocarEspectro_IsSupportSummon_WithoutAmbiguousTokens()
        {
            ClonePathCatalog.EnsureInitialized();
            Assert.IsTrue(ClonePathCatalog.TryGetSkill(ClonePathCatalog.VazInvocarEspectro, out var spec));
            Assert.IsNotNull(spec);

            Assert.IsTrue(spec.IsPureSupport, "VazInvocarEspectro deve ter IsPureSupport == true.");
            Assert.IsFalse(spec.IsSupportHeal, "VazInvocarEspectro deve ter IsSupportHeal == false.");
            Assert.AreEqual(ElementType.Dark, spec.Element);
            Assert.AreEqual(StatusEffectType.Poison, spec.InflictsStatus);
            Assert.AreEqual(16, spec.MpCost);
            Assert.AreEqual(18f, spec.CooldownSeconds, 0.001f);
            Assert.AreEqual(1.42f, spec.PowerMultiplier, 0.001f);

            string jobDesc = JobCatalog.GetSkill(ClonePathCatalog.VazInvocarEspectro)?.Description ?? "";
            string tooltipPt = SkillPlayerTooltipText.Describe(ClonePathCatalog.VazInvocarEspectro, "", GameLanguage.BR);
            string tagPt = SkillPlayerTooltipText.CloneExclusiveTag(ClonePathCatalog.VazInvocarEspectro, "", portuguese: true, language: GameLanguage.BR);

            string[] forbiddenTokens = { "corte", "ataca", "devastand", "inimigo" };
            string[] textsToCheck = { spec.DescriptionPt, jobDesc, tooltipPt, tagPt };

            for (int t = 0; t < textsToCheck.Length; t++)
            {
                string txt = textsToCheck[t] ?? "";
                Assert.IsFalse(string.IsNullOrWhiteSpace(txt));
                string lower = txt.ToLowerInvariant();
                for (int f = 0; f < forbiddenTokens.Length; f++)
                {
                    Assert.IsFalse(
                        lower.Contains(forbiddenTokens[f]),
                        $"Texto '{txt}' não pode conter token ambíguo '{forbiddenTokens[f]}'.");
                }
            }

            Assert.IsTrue(
                spec.DescriptionPt.ToLowerInvariant().Contains("invoca"),
                "Descrição PT deve manter verbo de invocação ('invoca').");

            ClassSkillBarAndCooldownSystem.ClassifyHealOrBuff(
                spec.SkillId, spec.DescriptionPt, spec.InflictsStatus, out bool isHeal, out bool isBuff);
            Assert.IsFalse(isHeal);
            Assert.IsTrue(isBuff);
        }

        [Test]
        public void RealTimeTacticalCombatEngine_CastVazInvocarEspectro_NeverPoisonsCaster_DamagesAndPoisonsEnemyOverTime()
        {
            var heroUnit = CreateVoidHeroUnit("hero_rt", rank: 1, ascended: false);
            var slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(heroUnit);
            ClassSkillBarSlotData specterSlot = null;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && slots[i].HasSkill &&
                    VoidSpecterSummonRules.IsVoidSpecterSkill(slots[i].SkillId))
                {
                    specterSlot = slots[i];
                    break;
                }
            }
            Assert.IsNotNull(specterSlot, "VazInvocarEspectro deve aparecer na barra da Raiz do Vazio.");
            Assert.IsTrue(specterSlot.IsUnlocked);
            Assert.IsFalse(specterSlot.IsHeal);
            Assert.IsTrue(specterSlot.IsSelfOrPartyBuff);

            var engine = new RealTimeTacticalCombatEngine(new Random(2026));
            var hero = new FFXICombatant
            {
                UnitId = "hero_rt",
                Name = "Kael",
                IsPlayerTeam = true,
                Role = TrustAiRole.PlayerControlled,
                PositionX = 0f,
                PositionZ = 0f
            };
            hero.SyncFromCombatUnit(heroUnit);
            hero.MaxHp = 50000;
            hero.CurrentHp = 50000;
            hero.MaxMp = 600;
            hero.CurrentMp = 600;

            var enemy = new FFXICombatant
            {
                UnitId = "mob_rt",
                Name = "Sentinel Abissal",
                IsPlayerTeam = false,
                Role = TrustAiRole.MonsterEnemy,
                Level = 20,
                MaxHp = 25000,
                CurrentHp = 25000,
                Defense = 400,
                PositionX = 6.5f,
                PositionZ = 0f,
                MonsterSenses = MonsterSenseFlags.None
            };

            engine.AddCombatant(hero);
            engine.AddCombatant(enemy);

            bool ok = engine.ExecuteClassBarSkill(hero.UnitId, enemy.UnitId, specterSlot, out string castMsg);
            Assert.IsTrue(ok, $"Cast deveria ter sucesso: {castMsg}");
            Assert.IsFalse(hero.HasStatus(StatusEffectType.Poison), "Conjurador NUNCA pode receber Poison ao invocar o espectro.");
            Assert.AreEqual(1, engine.ActiveVoidSpecterCount, "Engine deve registrar 1 espectro ativo.");

            var initSnap = engine.GetActiveVoidSpectersSnapshot();
            Assert.AreEqual(1, initSnap.Count);
            Assert.AreEqual(ClonePathCatalog.VazInvocarEspectro, initSnap[0].SkillId);
            Assert.IsTrue(
                engine.PendingVoidSpecterEvents.Exists(e => e.Kind == RealTimeSpecterEventKind.Spawned),
                "Evento Spawned deve ser emitido na invocação.");

            int enemyHpBefore = enemy.CurrentHp;
            const float dt = 0.1f;
            for (int step = 0; step < 60; step++)
                engine.Tick(dt);

            Assert.IsFalse(hero.HasStatus(StatusEffectType.Poison), "Conjurador não deve receber Poison durante ticks do espectro.");
            Assert.Less(enemy.CurrentHp, enemyHpBefore, "Espectro deve causar dano real no inimigo ao longo de vários segundos.");
            Assert.IsTrue(enemy.HasStatus(StatusEffectType.Poison), "Espectro deve aplicar Poison no inimigo.");

            int boltsFired = 0;
            bool sawOvercharge = false;
            for (int i = 0; i < engine.PendingVoidSpecterEvents.Count; i++)
            {
                var ev = engine.PendingVoidSpecterEvents[i];
                if (ev.Kind == RealTimeSpecterEventKind.BoltFired)
                {
                    boltsFired++;
                    if (ev.IsOvercharge) sawOvercharge = true;
                }
            }
            Assert.GreaterOrEqual(boltsFired, 4, $"Esperado >= 4 disparos em 6s, obteve {boltsFired}.");
            Assert.IsTrue(sawOvercharge, "Esperado ao menos 1 disparo sobrecarregado (3º tiro) em 6s.");

            Assert.IsTrue(
                engine.PendingDamagePopupEvents.Exists(p =>
                    p.TargetUnitId == enemy.UnitId &&
                    p.Element == ElementType.Dark &&
                    p.SkillId == ClonePathCatalog.VazInvocarEspectro &&
                    p.Amount > 0),
                "Popup de dano Dark do espectro deve ser emitido para o inimigo.");

            // Continua até expirar após 12s
            for (int step = 0; step < 65; step++)
                engine.Tick(dt);

            Assert.AreEqual(0, engine.ActiveVoidSpecterCount, "Espectro deve expirar após 12s na arena em tempo real.");
            Assert.IsTrue(
                engine.PendingVoidSpecterEvents.Exists(e => e.Kind == RealTimeSpecterEventKind.Expired),
                "Evento Expired deve ser emitido ao término da duração.");

            // Mesmo sem inimigos vivos, conjurar o espectro deve funcionar sem envenenar o herói e limpar ao encerrar combate
            enemy.CurrentHp = 0;
            enemy.IsDowned = true;
            hero.SkillCooldowns.Clear();
            hero.GlobalCooldownRemaining = 0f;
            bool emptyCast = engine.ExecuteClassBarSkill(hero.UnitId, null, specterSlot, out string emptyMsg);
            Assert.IsTrue(emptyCast, $"Cast sem inimigos vivos deveria invocar o espectro: {emptyMsg}");
            Assert.IsFalse(hero.HasStatus(StatusEffectType.Poison));
            Assert.AreEqual(1, engine.ActiveVoidSpecterCount);
            engine.EndCombat();
            Assert.AreEqual(0, engine.ActiveVoidSpecterCount);
        }

        [Test]
        public void TacticalCombatEngine_CastVazInvocarEspectroOnEmptyTile_SummonsBlastsEnemyAndTicksAcrossTurns()
        {
            var grid = CreateFlatWalkableGrid(8);
            var combat = new TacticalCombatEngine(grid, new Random(77));

            var hero = CreateVoidHeroUnit("tac_hero", rank: 1, ascended: false);
            hero.Position = new TileCoord(0, 0);
            hero.CurrentMp = 200;

            var enemy = new CombatUnitState
            {
                UnitId = "tac_enemy",
                Name = "Horror Abissal",
                IsPlayerTeam = false,
                Level = 15,
                BaseMaxHp = 1800,
                CurrentHp = 1800,
                BaseDef = 12,
                Position = new TileCoord(4, 0)
            };

            combat.StartEncounter(new[] { hero, enemy });
            hero.ChargeTime = 100f;

            var emptyTile = new TileCoord(2, 0);
            Assert.IsNull(combat.GetUnitAt(emptyTile), "O tile de invocação deve estar vazio.");

            var reports = combat.ExecuteSkill(hero, ClonePathCatalog.VazInvocarEspectro, emptyTile, out string reason);
            Assert.IsNotNull(reports);
            Assert.GreaterOrEqual(reports.Count, 1, $"Conjuração em tile vazio deveria suceder: {reason}");
            Assert.IsTrue(reports[0].Hit, "Relatório inicial do espectro deve marcar Hit == true.");
            Assert.AreEqual(enemy.UnitId, reports[0].TargetId);
            Assert.AreEqual(ElementType.Dark, reports[0].Element);
            Assert.Greater(reports[0].FinalAmount, 0);
            Assert.IsFalse(hero.HasStatus(StatusEffectType.Poison), "Conjurador tático não pode receber Poison.");
            Assert.IsTrue(enemy.HasStatus(StatusEffectType.Poison), "Disparo inicial do espectro deve aplicar Poison no inimigo.");
            Assert.AreEqual(1, combat.ActiveVoidSpecterCount);

            var snap0 = combat.GetActiveVoidSpectersSnapshot();
            Assert.AreEqual(1, snap0.Count);
            Assert.AreEqual(emptyTile, snap0[0].Position);
            Assert.AreEqual(VoidSpecterSummonRules.TacticalTurnDuration, snap0[0].TurnsRemaining);
            Assert.AreEqual(1, snap0[0].ShotCount);

            int hpAfterOpen = enemy.CurrentHp;
            Assert.Less(hpAfterOpen, 1800);

            // Turno 1 subsequente
            var turn1 = combat.AdvanceTurn(isPlayerTeam: true);
            Assert.AreEqual(1, turn1.Count);
            Assert.IsTrue(turn1[0].Hit);
            Assert.Greater(turn1[0].FinalAmount, 0);
            Assert.Less(enemy.CurrentHp, hpAfterOpen);
            Assert.AreEqual(1, combat.ActiveVoidSpecterCount);
            var snap1 = combat.GetActiveVoidSpectersSnapshot();
            Assert.AreEqual(2, snap1[0].TurnsRemaining);
            Assert.AreEqual(2, snap1[0].ShotCount);

            // Turno 2 subsequente (3º disparo = sobrecarga)
            int hpBeforeTurn2 = enemy.CurrentHp;
            var turn2 = combat.AdvanceTurn(isPlayerTeam: true);
            Assert.AreEqual(1, turn2.Count);
            Assert.IsTrue(turn2[0].Hit);
            Assert.IsTrue(turn2[0].IsCritical, "3º disparo do espectro tático (sobrecarga) deve ser crítico.");
            Assert.Less(enemy.CurrentHp, hpBeforeTurn2);
            Assert.AreEqual(1, combat.ActiveVoidSpecterCount);
            var snap2 = combat.GetActiveVoidSpectersSnapshot();
            Assert.AreEqual(1, snap2[0].TurnsRemaining);
            Assert.AreEqual(3, snap2[0].ShotCount);

            // Turno 3 subsequente -> dispara e expira ao zerar turnos
            int hpBeforeTurn3 = enemy.CurrentHp;
            var turn3 = combat.AdvanceTurn(isPlayerTeam: true);
            Assert.AreEqual(1, turn3.Count);
            Assert.IsTrue(turn3[0].Hit);
            Assert.Less(enemy.CurrentHp, hpBeforeTurn3);
            Assert.AreEqual(0, combat.ActiveVoidSpecterCount, "Espectro tático deve expirar após 3 turnos.");

            // Tile vazio sem inimigo dentro do alcance do espectro (5 tiles) ainda invoca com sucesso e limpa ao EndEncounter
            enemy.Position = new TileCoord(8, 8);
            hero.SkillCooldowns.Clear();
            hero.ChargeTime = 100f;
            var soloReports = combat.ExecuteSkill(hero, ClonePathCatalog.VazInvocarEspectro, new TileCoord(1, 0), out string soloReason);
            Assert.GreaterOrEqual(soloReports.Count, 1, soloReason);
            Assert.AreEqual(1, combat.ActiveVoidSpecterCount);
            combat.EndEncounter();
            Assert.AreEqual(0, combat.ActiveVoidSpecterCount);
        }

        [Test]
        public void LocalizationCatalog_SevenLanguages_NeverFallBackToEmptyTranslations()
        {
            GameLanguage[] languages =
            {
                GameLanguage.EN,
                GameLanguage.BR,
                GameLanguage.PT,
                GameLanguage.FR,
                GameLanguage.AL,
                GameLanguage.CH,
                GameLanguage.AR
            };

            string[] probeTexts =
            {
                "Invocar Espectro do Vazio",
                "ESPECTRO",
                "Espectro do Vazio invocado por 12s!",
                "ESPECTROS",
                "Espectro do Vazio invocado por 15s!",
                "ESPECTRO 12.0s",
                "ESPECTROS x2  9.5s"
            };

            var forbiddenWordRegex = new Regex(@"\b(?:Empty|vide|Leer)\b", RegexOptions.IgnoreCase);

            for (int l = 0; l < languages.Length; l++)
            {
                GameLanguage lang = languages[l];
                for (int i = 0; i < probeTexts.Length; i++)
                {
                    string src = probeTexts[i];
                    string translated = LocalizationCatalog.TranslateText(src, lang);

                    Assert.IsFalse(string.IsNullOrWhiteSpace(translated), $"Tradução vazia para '{src}' em {lang}.");
                    Assert.IsFalse(forbiddenWordRegex.IsMatch(translated),
                        $"Fallback proibido ('Empty'/'vide'/'Leer') para '{src}' em {lang}: '{translated}'.");
                    Assert.IsFalse(translated.Contains("فارغ"),
                        $"Fallback árabe proibido ('فارغ') para '{src}' em {lang}: '{translated}'.");
                    Assert.IsFalse(translated.Contains("do 空") || string.Equals(translated.Trim(), "空", StringComparison.Ordinal),
                        $"Fallback chinês proibido ('空') para '{src}' em {lang}: '{translated}'.");

                    if (translated.Contains("空"))
                    {
                        Assert.IsTrue(translated.Contains("虚空"),
                            $"Caractere '空' só é permitido dentro de '虚空' (Void) para '{src}' em {lang}: '{translated}'.");
                    }

                    if (lang != GameLanguage.BR && lang != GameLanguage.PT)
                    {
                        Assert.AreNotEqual(src, translated,
                            $"Texto '{src}' não deveria ficar sem tradução em {lang}.");
                    }
                }
            }

            Assert.AreEqual("SPECTER", LocalizationCatalog.TranslateText("ESPECTRO", GameLanguage.EN));
            Assert.AreEqual("ESPECTRO", LocalizationCatalog.TranslateText("ESPECTRO", GameLanguage.BR));
            Assert.AreEqual("ESPECTRO", LocalizationCatalog.TranslateText("ESPECTRO", GameLanguage.PT));
            Assert.AreEqual("SPECTRE", LocalizationCatalog.TranslateText("ESPECTRO", GameLanguage.FR));
            Assert.AreEqual("SPEKTRUM", LocalizationCatalog.TranslateText("ESPECTRO", GameLanguage.AL));
            Assert.AreEqual("幽灵", LocalizationCatalog.TranslateText("ESPECTRO", GameLanguage.CH));
            Assert.AreEqual("طيف", LocalizationCatalog.TranslateText("ESPECTRO", GameLanguage.AR));
        }
    }
}
