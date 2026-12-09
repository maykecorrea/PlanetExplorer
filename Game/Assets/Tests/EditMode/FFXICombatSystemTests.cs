using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Security;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class FFXICombatSystemTests
    {
        [Test]
        public void DelayAndHaste_CapsAt80Percent_AndOvercapDualWieldPenalizesTP()
        {
            var cappedProfile = new HasteProfile
            {
                EquipmentHaste = 0.40f,   // deve travar em 25%
                MagicHaste = 0.60f,       // deve travar em 43.75%
                JobAbilityHaste = 0.30f,  // deve travar em 25%
                DualWield = 0.25f,
                StoreTpBonus = 0f
            };

            var res = DelayAndHasteCalculator.Compute(480, cappedProfile, isDualWielding: true);
            Assert.AreEqual(0.25f, res.EffectiveEquipmentHaste, 0.001f);
            Assert.AreEqual(448f / 1024f, res.EffectiveMagicHaste, 0.001f);
            Assert.AreEqual(0.25f, res.EffectiveJobAbilityHaste, 0.001f);
            Assert.AreEqual(0.20f, res.ClampedDelayMultiplier, 0.001f);
            Assert.IsTrue(res.IsDualWieldOvercapped);

            // Compara DW 25% vs DW 50% (ambos travados em 0.20 de velocidade, mas DW 50% gera MENOS TP por golpe!)
            var overDwProfile = cappedProfile;
            overDwProfile.DualWield = 0.50f;
            var resOver = DelayAndHasteCalculator.Compute(480, overDwProfile, isDualWielding: true);
            Assert.AreEqual(res.FinalDelaySeconds, resOver.FinalDelaySeconds, 0.001f);
            Assert.Less(resOver.FinalTpPerHit, res.FinalTpPerHit);
        }

        [Test]
        public void Skillchain_Lv1ToLv4_AndMagicBurstWindow10s_CalculateCorrectDamage()
        {
            var scState = new ActiveSkillchainState();
            var wsFrag = WeaponSkillCatalog.Get("ws_savage_blade");   // Fragmentation
            var wsFus = WeaponSkillCatalog.Get("ws_blade_shun");      // Fusion
            var wsLight = WeaponSkillCatalog.Get("ws_void_torcleaver"); // Light

            // 1. Abre com Fragmentation
            var r1 = SkillchainAndBurstEngine.ApplyWeaponSkillHit(scState, wsFrag, 1200, false);
            Assert.IsFalse(r1.Formed);
            Assert.AreEqual(SkillchainProperty.Fragmentation, scState.OpenProperty);

            // 2. Fecha Fragmentation + Fusion -> Light (Lv. 3) + abre janela Magic Burst de 10s
            var r2 = SkillchainAndBurstEngine.ApplyWeaponSkillHit(scState, wsFus, 2000, false);
            Assert.IsTrue(r2.Formed);
            Assert.AreEqual(SkillchainProperty.Light, r2.ResultingSkillchain);
            Assert.AreEqual(3, r2.Level);
            Assert.Greater(r2.BonusDamage, 1500);
            Assert.IsTrue(scState.IsMagicBurstOpen);
            Assert.AreEqual(10f, scState.MagicBurstWindowRemaining, 0.01f);
            Assert.IsTrue(SkillchainAndBurstEngine.CanMagicBurstWithElement(scState, ElementType.Fire));
            Assert.IsFalse(SkillchainAndBurstEngine.CanMagicBurstWithElement(scState, ElementType.Ice));

            // 3. Magic Burst com MBB I (cap 40%) + MBB II (15%) supera dano mágico normal
            int normalMagic = FFXIDamageFormula.ComputeMagicalDamage(new MagicalAttackParams
            {
                BaseSpellDamage = 500, AttackerIntOrMnd = 120, DefenderIntOrMnd = 80, IntMultiplier = 1.5f,
                MagicAttackBonus = 200, MagicDefenseBonus = 100, IsMagicBurst = false
            });
            int burstMagic = FFXIDamageFormula.ComputeMagicalDamage(new MagicalAttackParams
            {
                BaseSpellDamage = 500, AttackerIntOrMnd = 120, DefenderIntOrMnd = 80, IntMultiplier = 1.5f,
                MagicAttackBonus = 200, MagicDefenseBonus = 100, IsMagicBurst = true,
                SkillchainStepCount = 2, MagicBurstBonus1 = 0.60f, MagicBurstBonus2 = 0.15f
            });
            Assert.Greater(burstMagic, normalMagic * 1.8f);

            // 4. Com Aeonic Aftermath: Light + Light -> Radiance (Lv. 4)
            var r4 = SkillchainAndBurstEngine.ApplyWeaponSkillHit(scState, wsLight, 3000, hasAeonicAftermath: true);
            Assert.IsTrue(r4.Formed);
            Assert.AreEqual(SkillchainProperty.Radiance, r4.ResultingSkillchain);
            Assert.AreEqual(4, r4.Level);
        }

        [Test]
        public void Enmity_CEAndVE_Decay60PerSec_AndTieBreakAt60k()
        {
            var table = new EnmityTable();
            table.ApplyProvoke("tank");
            Assert.AreEqual(1800f, table.GetOrCreate("tank").VolatileEnmity, 0.01f);
            Assert.AreEqual(0f, table.GetOrCreate("tank").CumulativeEnmity, 0.01f);

            // Após exatos 30s (-60 VE/s), Provoke zera completamente!
            table.Tick(30f);
            Assert.AreEqual(0f, table.GetOrCreate("tank").VolatileEnmity, 0.01f);

            // Teto global 60.000 (30k CE + 30k VE) e desempate por última ação
            table.AddEnmity("tank", 40000f, 40000f);
            Assert.AreEqual(60000f, table.GetOrCreate("tank").TotalEnmity, 0.01f);
            table.AddEnmity("dd", 40000f, 40000f);
            Assert.AreEqual("dd", table.GetTopHateUnitId()); // dd agiu por último no teto!

            // Super Jump zera ameaça do DD -> volta para o tank
            table.ResetEnmity("dd");
            Assert.AreEqual("tank", table.GetTopHateUnitId());
        }

        [Test]
        public void GearSwap_SwapsInstant_AndWeaponSwapResetsTP()
        {
            var unit = new CombatUnitState { EquippedWeaponId = "eq_sword_iron", EquippedArmorId = "eq_exoarmor" };
            var swap = new GearSwapLoadout();
            swap.GetSet(EquipsetContext.WeaponSkill).SlotItemIds[EquipmentSlot.Armor] = "eq_armor_ws";
            swap.GetSet(EquipsetContext.Precast).FastCastPercent = 95f; // cap em 80%
            swap.GetSet(EquipsetContext.Idle).SlotItemIds[EquipmentSlot.Weapon] = "eq_aetherstaff";

            int tp = 2400;
            // Trocar armadura para WS NÃO zera TP
            Assert.IsFalse(swap.SwapTo(EquipsetContext.WeaponSkill, unit, ref tp));
            Assert.AreEqual(2400, tp);

            // Fast Cast trava em 80% (10s -> 2s)
            Assert.AreEqual(2.0f, swap.ComputeEffectiveCastTime(10f), 0.01f);

            // Trocar arma principal ZERA TP para 0!
            Assert.IsTrue(swap.SwapTo(EquipsetContext.Idle, unit, ref tp));
            Assert.AreEqual(0, tp);
        }

        [Test]
        public void ClassLevel100_UnlocksSupremeDeity_AndLegendariesDoNot()
        {
            Assert.AreEqual(22, SupremeDeityCatalog.All.Count);

            var prog = new FFXIProgressionState { CharacterLevel = 99, EquippedItemLevel = 119, MainArcanaClassId = "cavaleiro_vazio", SubArcanaClassId = "vanguarda" };
            prog.SetClassLevel("vanguarda", 80);
            Assert.AreEqual(119, prog.EffectiveLevel);
            Assert.AreEqual(49, prog.GetEffectiveSubjobLevel());

            // 2100 JP -> Job Master + 50 Master Levels -> Subjob sobe de 49 para 59!
            Assert.IsTrue(prog.AddJobPoints("cavaleiro_vazio", 2100));
            Assert.IsTrue(prog.AdvanceMasterLevel("cavaleiro_vazio", 50));
            Assert.AreEqual(59, prog.GetEffectiveSubjobLevel());

            // Lv. 99 não libera Suprema Divindade; Lv. 100 libera!
            Assert.IsFalse(prog.SetClassLevel("cavaleiro_vazio", 99));
            Assert.IsTrue(prog.SetClassLevel("cavaleiro_vazio", 100));
            Assert.IsTrue(prog.TryActivateSupremeDeity("cavaleiro_vazio"));

            // Arquétipo Lendário NÃO libera Suprema Divindade
            var leg = new FFXIProgressionState { IsLegendaryArchetype = true };
            Assert.IsFalse(leg.SetClassLevel("cavaleiro_vazio", 100));
            Assert.IsFalse(leg.TryActivateSupremeDeity("cavaleiro_vazio"));
        }

        [Test]
        public void TrustAI_TankHoldsEnmity_AndDDClosesSkillchainWithMagicBurst()
        {
            var engine = new RealTimeTacticalCombatEngine(new System.Random(42));
            var hero = new FFXICombatant { UnitId = "hero", Name = "Kael", IsPlayerTeam = true, Role = TrustAiRole.PlayerControlled, Tp = 1500 };
            var tank = new FFXICombatant { UnitId = "trust_tank", Name = "Vanguarda IA", IsPlayerTeam = true, Role = TrustAiRole.Tank };
            var dd = new FFXICombatant { UnitId = "trust_dd", Name = "Ninja IA", IsPlayerTeam = true, Role = TrustAiRole.DamageDealer, Tp = 1500, PreferredWeaponSkillId = "ws_blade_shun" };
            var mage = new FFXICombatant { UnitId = "trust_mage", Name = "Aria IA", IsPlayerTeam = true, Role = TrustAiRole.MagicBurster };
            var boss = new FFXICombatant { UnitId = "boss", Name = "Arquiteto", IsPlayerTeam = false, Role = TrustAiRole.MonsterEnemy, MaxHp = 50000, CurrentHp = 50000 };

            engine.AddCombatant(hero);
            engine.AddCombatant(tank);
            engine.AddCombatant(dd);
            engine.AddCombatant(mage);
            engine.AddCombatant(boss);

            // Jogador abre com Savage Blade (Fragmentation) -> Trust DD fecha com Blade Shun (Fusion -> LIGHT!) -> Trust Mage faz Magic Burst!
            engine.ExecuteWeaponSkill("hero", "boss", "ws_savage_blade");
            engine.Tick(0.5f);
            engine.Tick(0.5f);

            Assert.AreEqual(SkillchainProperty.Light, boss.SkillchainState.LastFormedSkillchain);
            Assert.IsTrue(engine.CombatLog.Exists(l => l.Contains("SKILLCHAIN [Light")));
            Assert.IsTrue(engine.CombatLog.Exists(l => l.Contains("MAGIC BURST!")));
        }

        [Test]
        public void WeaponTiers1To5_CrystalDustCurve_AndLegendaryCrystalInheritance_Work()
        {
            // 1. Classe Arcana começa no Tier 1 (Nv 1), Lendário nasce em Tier Único
            var classWpn = WeaponTierAndCrystalLootSystem.CreateStarterWeaponForClass("cavaleiro_vazio");
            var legWpn = WeaponTierAndCrystalLootSystem.CreateStarterWeaponForClass("paladina_solar");
            Assert.AreEqual(1, classWpn.Tier);
            Assert.AreEqual(1, classWpn.Level);
            Assert.IsFalse(classWpn.IsLegendaryUniqueTier);
            Assert.IsTrue(legWpn.IsLegendaryUniqueTier);

            // 2. Curva de dificuldade em Pó de Cristal: T2 (1.0x), T3 (+150% = 2.5x), T4 (+250% = 3.5x), T5 (+500% = 6.0x)
            Assert.AreEqual(1.0f, WeaponEvolutionState.GetTierDifficultyMultiplier(2), 0.001f);
            Assert.AreEqual(2.5f, WeaponEvolutionState.GetTierDifficultyMultiplier(3), 0.001f);
            Assert.AreEqual(3.5f, WeaponEvolutionState.GetTierDifficultyMultiplier(4), 0.001f);
            Assert.AreEqual(6.0f, WeaponEvolutionState.GetTierDifficultyMultiplier(5), 0.001f);

            int dust = 50000;
            // Sobe do nível 1 até o 21 (rompe para Tier 2)
            for (int i = 0; i < 20; i++)
                Assert.IsTrue(classWpn.TryUpgradeOneLevel(ref dust, out _));
            Assert.AreEqual(21, classWpn.Level);
            Assert.AreEqual(2, classWpn.Tier);

            // Custo de romper para Tier 5 (Lv 80 -> 81) é muito maior que Tier 2 (Lv 20 -> 21)
            classWpn.Level = 80;
            int costT5 = classWpn.GetCrystalDustCostForNextLevel();
            classWpn.Level = 20;
            int costT2 = classWpn.GetCrystalDustCostForNextLevel();
            Assert.Greater(costT5, costT2 * 5);

            // 3. Recompensas de fim de batalha + Herói Lendário virando Cristal transfere Arma Única + Poder para Job Class!
            var crystal = new CrystalDropPayload
            {
                FallenUnitId = "leg_agrias",
                FallenName = "Paladina Solar",
                WasLegendaryHero = true,
                LegendaryWeaponId = "wpn_leg_paladina_solar",
                LegendaryUniqueSkillId = "skill_leg_supernova_sagrada"
            };
            crystal.RegularLootItemIds.Add("pot_heal");

            var unlockedPowers = new System.Collections.Generic.HashSet<string>();
            var ownedWeapons = new System.Collections.Generic.List<string>();

            var rewards = WeaponTierAndCrystalLootSystem.ResolveBattleRewards(
                enemyDangerLevel: 3,
                defeatedEnemiesCount: 4,
                collectedCrystals: new[] { crystal },
                collectorIsArcanaJobClass: true,
                collectorUnlockedPowers: unlockedPowers,
                collectorOwnedWeapons: ownedWeapons);

            Assert.Greater(rewards.CrystalDustEarned, 0);
            Assert.Greater(rewards.GoldEarned, 0);
            Assert.Contains("pot_heal", rewards.CollectedLootItems);
            Assert.Contains("wpn_leg_paladina_solar", ownedWeapons);
            Assert.IsTrue(unlockedPowers.Contains("skill_leg_supernova_sagrada"));
        }

        [Test]
        public void ExclusiveUISuite_AllPanels_3DStage_AndFeedback_WorkWithoutBugs()
        {
            var hostGo = new GameObject("TestExclusiveUISuite");
            try
            {
                var suite = hostGo.AddComponent<ExclusiveUISuiteController>();
                suite.Initialize(null);

                Assert.IsNotNull(suite.ThemeManager);
                Assert.IsNotNull(suite.HeroStage3D);
                Assert.IsNotNull(suite.HeroStage3D.StageTexture);
                Assert.IsNotNull(suite.Feedback);

                // Testa abertura exclusiva de todos os painéis sem sobreposição
                ExclusivePanelId[] allIds =
                {
                    ExclusivePanelId.Login,
                    ExclusivePanelId.MainMenu,
                    ExclusivePanelId.PartyAndTrusts,
                    ExclusivePanelId.ClassesAndDeities,
                    ExclusivePanelId.EquipmentAndGearSwap,
                    ExclusivePanelId.FFXICombatHUD,
                    ExclusivePanelId.CombatAdmin,
                    ExclusivePanelId.HangarFleet,
                    ExclusivePanelId.StarMapTrade,
                    ExclusivePanelId.StoryDialogue
                    // ExclusivePanelId.PvPArena: painel "ARENA PVP ONLINE" removido em 27/11/2026 (pedido do Mayke)
                };

                foreach (var id in allIds)
                {
                    suite.ThemeManager.OpenExclusive(id);
                    Assert.AreEqual(id, suite.ThemeManager.ActivePanel);
                }

                // Testa rotação do palco 3D, seletor de 34 classes/personagens 3D e toast de conquista
                suite.HeroStage3D.RotateCharacter(45f);
                Assert.AreEqual(34, suite.RegisteredClassSwitcherButtonCount);
                suite.SelectPlayable3DCharacterClass("ronin_cristal", "11. Ronin de Cristal");
                Assert.AreEqual("ronin_cristal", GameSettingsManager.GetActiveHeroProfileId());
                Assert.AreEqual("Models/Characters/Classes/Class_11_RoninCristal", GameSettingsManager.GetHeroModelResourcePath());
                GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);

                suite.Feedback.ShowToast("ARMA EVOLUIU PARA TIER 2!", CombatFeedbackStyle.AchievementToast);
                Assert.GreaterOrEqual(suite.Feedback.ActiveFeedbackCount, 1);

                suite.ThemeManager.CloseAll();
                Assert.AreEqual(ExclusivePanelId.None, suite.ThemeManager.ActivePanel);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void CosmicWorld4Layers_ShipFlight_EnemyProximityCombat_AndLegendaryPlanetaryUnlock_Work()
        {
            var hostGo = new GameObject("TestCosmicWorld4Layers");
            try
            {
                var controller = hostGo.AddComponent<CosmicWorld3DPlatformController>();
                controller.Initialize();

                var backend = controller.Backend;
                Assert.IsNotNull(backend);
                Assert.AreEqual(11, controller.LoadedPlanetModelCount);
                Assert.AreEqual(6, controller.LoadedGalaxyModelCount);
                Assert.AreEqual(4, controller.LoadedNebulaModelCount);
                Assert.IsTrue(controller.IsUniverseWebLoaded);
                Assert.AreEqual(3, controller.LoadedEnemyShipModelCount);

                // 1. Verifica troca entre as 4 Camadas Cósmicas (1º Sistema Solar -> 2º Galáxias -> 3º Nebulosas -> 4º Universo Inteiro)
                controller.SwitchLayer(CosmicMapLayer.Layer2_GalacticSystem);
                Assert.AreEqual(CosmicMapLayer.Layer2_GalacticSystem, backend.ActiveLayer);
                controller.SwitchLayer(CosmicMapLayer.Layer3_NebulaSystem);
                Assert.AreEqual(CosmicMapLayer.Layer3_NebulaSystem, backend.ActiveLayer);
                controller.SwitchLayer(CosmicMapLayer.Layer4_EntireUniverse);
                Assert.AreEqual(CosmicMapLayer.Layer4_EntireUniverse, backend.ActiveLayer);
                controller.SwitchLayer(CosmicMapLayer.Layer1_SolarSystem);
                Assert.AreEqual(CosmicMapLayer.Layer1_SolarSystem, backend.ActiveLayer);

                // 2. Antes de visitar o planeta, tentar cumprir a missão do Herói Lendário deve ser bloqueado
                Assert.IsFalse(backend.TryCompletePlanetaryMissionAndUnlockLegendary("planet_02_aetherion", out _, out _));

                // 3. Voo da nossa nave até Aetherion (planet_2) visita o planeta, descobre a Missão Escondida e libera Valerius Korr ao concluir
                var aetherion = backend.Planets.Find(p => p.PlanetId == "planet_02_aetherion");
                Assert.IsNotNull(aetherion);
                backend.FlyShipDirectlyTo(aetherion.OrbitalPosition3D);
                Assert.IsTrue(aetherion.IsPlanetVisited);
                Assert.IsTrue(aetherion.IsHiddenMissionDiscovered);

                Assert.IsTrue(backend.TryCompletePlanetaryMissionAndUnlockLegendary("planet_02_aetherion", out string unlockedHeroId, out _));
                Assert.AreEqual("leg_02_valerius_korr", unlockedHeroId);
                Assert.IsTrue(backend.UnlockedLegendaryHeroIds.Contains("leg_02_valerius_korr"));

                // 4. Voo da nossa nave se aproximando de uma Nave Inimiga 3D dispara combate automaticamente!
                var enemy = backend.EnemyShips[0];
                Assert.IsFalse(backend.IsInCombatEncounter);
                backend.FlyShipDirectlyTo(enemy.Position3D + new CosmicVec3(1.0f, 0f, 0f)); // Dentro de EngagementRadius (4.5f)
                Assert.IsTrue(backend.IsInCombatEncounter);
                Assert.AreEqual(enemy.ShipId, backend.ActiveCombatEnemyShip.ShipId);

                backend.ResolveActiveEnemyShipCombat(playerVictory: true);
                Assert.IsFalse(backend.IsInCombatEncounter);
                Assert.IsTrue(enemy.IsDefeated);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void SecurityVault_ActivationKey_AntiCheat_AndCheckpointOnlySaveAndDeathRespawn_Work()
        {
            // 1. Key de Ativação Oficial assinada com HMAC-SHA256 é aceita; Key falsificada é bloqueada
            string officialKey = ActivationKeyAuthority.GenerateOfficialActivationKey("SOVR", 2048);
            Assert.IsTrue(ActivationKeyAuthority.VerifyActivationKeyCryptographicSignature(officialKey));
            Assert.IsFalse(ActivationKeyAuthority.VerifyActivationKeyCryptographicSignature("ANU-SOVR-2048-FAKE-0000"));

            // 2. Registro de conta, Senha PBKDF2-SHA256 e Key criptografada em AES-256 + bloqueio de reuso da mesma Key
            var auth = new ActivationKeyAuthority();
            Assert.IsTrue(auth.RegisterAndActivateAccount("kael_sovereign", "StrongPass#2026", officialKey, out var acc, out _));
            Assert.IsNotNull(acc);
            Assert.IsFalse(auth.RegisterAndActivateAccount("hacker_clone", "OtherPass#123", officialKey, out _, out _));
            Assert.IsTrue(auth.AuthenticateLogin("kael_sovereign", "StrongPass#2026", officialKey, out string sessionToken, out _));
            Assert.IsNotEmpty(sessionToken);

            // 3. ObscuredInt (proteção RAM contra Cheat Engine)
            ObscuredInt safeCrystalDust = 3450;
            Assert.AreEqual(3450, safeCrystalDust.Value);
            safeCrystalDust.RandomizeCryptoKey();
            Assert.AreEqual(3450, safeCrystalDust.Value);

            // 4. Regra Rígida do Disco de Checkpoint: proibido salvar longe do Disco; permitido salvar no Disco; se morrer, volta pro último Disco!
            var chk = new CheckpointDiscSaveSystem();
            // Fora do disco (x=500, z=500) -> BLOQUEADO!
            Assert.IsFalse(chk.TrySaveProgressAtCheckpointDisc(
                "planet_01_terra_nova",
                new CosmicVec3(500f, 0f, 500f),
                "{\"crystalDust\":999}",
                acc.AccountId,
                out _,
                out _,
                out _));

            // Em cima do Disco 02 ("Vale Bioluminescente", x=28, z=16) -> CHECK POINT SAVED!
            Assert.IsTrue(chk.TrySaveProgressAtCheckpointDisc(
                "planet_01_terra_nova",
                new CosmicVec3(28.5f, 0f, 16.2f),
                "{\"crystalDust\":1250,\"level\":45}",
                acc.AccountId,
                out var savedDisc,
                out string encryptedEnv,
                out string bannerMsg));
            Assert.AreEqual("disc_02_terra_nova_wilds", savedDisc.DiscId);
            Assert.IsTrue(bannerMsg.Contains("CHECK POINT SAVED"));
            Assert.IsNotEmpty(encryptedEnv);

            // Jogador anda para longe e MORRE -> Volta exatamente para o último Disco de Checkpoint (x=28, z=16) com o estado salvo lá!
            Assert.IsTrue(chk.RespawnAtLastCheckpointOnDeath(
                acc.AccountId,
                out var respawnDisc,
                out var respawnPos,
                out string restoredJson,
                out _));
            Assert.AreEqual("disc_02_terra_nova_wilds", respawnDisc.DiscId);
            Assert.AreEqual(28f, respawnPos.X, 0.01f);
            Assert.AreEqual(16f, respawnPos.Z, 0.01f);
            Assert.AreEqual("{\"crystalDust\":1250,\"level\":45}", restoredJson);

            // 5. Auditor Anti-Cheat bloqueia Speedhack, Replay Attack e Suprema Divindade em Herói Lendário
            var auditor = new AntiCheatRuntimeAuditor();
            Assert.IsTrue(auditor.ValidatePacketSequenceAndAntiReplay(1, 100000, 100500, out _));
            Assert.IsFalse(auditor.ValidatePacketSequenceAndAntiReplay(1, 100600, 100600, out _)); // Replay bloqueado!
            Assert.IsFalse(auditor.ValidateMovementStepAntiSpeedhack(CosmicVec3.Zero, new CosmicVec3(900f, 0f, 0f), 0.1f, 5.5f, out _)); // Speedhack bloqueado!
            Assert.IsFalse(auditor.ValidateProgressionAndCurrencyBounds(99, 119, 100, isLegendaryArchetype: true, hasSupremeDeityActive: true, 100, 500, out _));
        }

        [Test]
        public void FreeRoamClosedArena_MovePoints_RangeGating_MeleePursuit_MonsterChasesRanged_AndClosedBoundary()
        {
            var arena = new RealTimeTacticalCombatEngine(new System.Random(77))
            {
                ArenaCenterX = 0f,
                ArenaCenterZ = 0f,
                ArenaRadius = 12.0f
            };

            var hero = new FFXICombatant
            {
                UnitId = "hero", Name = "Kael", IsPlayerTeam = true, Role = TrustAiRole.PlayerControlled,
                PositionX = 0f, PositionZ = 0f, MoveSpeedMetersPerSec = 5f, MaxMovePoints = 4.0f, MovePoints = 4.0f, AttackRange = 2.6f
            };
            var meleeTrust = new FFXICombatant
            {
                UnitId = "melee", Name = "Valerius", IsPlayerTeam = true, Role = TrustAiRole.DamageDealer,
                PositionX = -6f, PositionZ = 0f, MoveSpeedMetersPerSec = 5f, MaxMovePoints = 10f, MovePoints = 10f, AttackRange = 2.6f
            };
            var rangedMage = new FFXICombatant
            {
                UnitId = "mage", Name = "Rhea", IsPlayerTeam = true, Role = TrustAiRole.PlayerControlled, IsRangedArchetype = true,
                PositionX = -10f, PositionZ = 0f, AttackRange = 13.0f, MaxHp = 2000, CurrentHp = 2000
            };
            var mob = new FFXICombatant
            {
                UnitId = "mob", Name = "Besta Caçadora", IsPlayerTeam = false, Role = TrustAiRole.MonsterEnemy,
                PositionX = 6f, PositionZ = 0f, MoveSpeedMetersPerSec = 4.5f, MaxMovePoints = 20f, MovePoints = 20f, AttackRange = 2.6f, MaxHp = 20000, CurrentHp = 20000
            };

            arena.AddCombatant(hero);
            arena.AddCombatant(meleeTrust);
            arena.AddCombatant(rangedMage);
            arena.AddCombatant(mob);

            // 1. Movimentação livre 360° gasta Move Points e para ao zerar (sem kiting infinito!)
            Assert.IsTrue(arena.TryMoveCombatant("hero", 1f, 0f, 0.5f, out float moved1));
            Assert.Greater(moved1, 2.0f);
            Assert.Less(hero.MovePoints, 2.0f);
            Assert.IsTrue(arena.TryMoveCombatant("hero", 1f, 0f, 1.0f, out _));
            Assert.AreEqual(0f, hero.MovePoints, 0.01f);
            Assert.IsFalse(arena.TryMoveCombatant("hero", 1f, 0f, 0.5f, out _), "Sem Move Points não pode continuar correndo!");

            // Fronteira fechada da arena (ArenaRadius = 12m)
            hero.MovePoints = 50f;
            arena.TryMoveCombatant("hero", 1f, 0f, 10f, out _);
            Assert.LessOrEqual(Math.Sqrt(hero.PositionX * hero.PositionX + hero.PositionZ * hero.PositionZ), 12.05);

            // 2. Mago ataca de longe (16m) -> gera Top Enmity -> Monstro PERSEGUE o Mago pela arena & Melee COLA no Monstro!
            float initialMobX = mob.PositionX;
            float initialMeleeDist = RealTimeTacticalCombatEngine.Distance2D(meleeTrust, mob);
            mob.Enmity.AddEnmity("mage", 5000f, 5000f);

            for (int i = 0; i < 15; i++)
                arena.Tick(0.2f);

            Assert.Less(mob.PositionX, initialMobX - 4.0f, "Monstro deve correr atrás do Mago (Ranged) no topo da Enmity!");
            Assert.Less(RealTimeTacticalCombatEngine.Distance2D(meleeTrust, mob), initialMeleeDist - 3.0f, "Trust Melee deve colar no monstro automaticamente!");
        }

        [Test]
        public void FreeRoamArena_FFXIPhysics_SubtleBlow_SpikeFlail_Utsusemi_TrickAttack_DayWeather_Senses_DT50_AndSession()
        {
            // 1. Física de Armas (Slashing/Piercing/Blunt vs Skeleton/Bird)
            Assert.AreEqual(1.25f, FFXIEnvironmentAndPhysicsSystem.ComputePhysicalTypeMultiplier(PhysicalDamageType.Blunt, MonsterFamilyKind.Skeleton), 0.001f);
            Assert.AreEqual(0.50f, FFXIEnvironmentAndPhysicsSystem.ComputePhysicalTypeMultiplier(PhysicalDamageType.Piercing, MonsterFamilyKind.Skeleton), 0.001f);
            Assert.AreEqual(1.25f, FFXIEnvironmentAndPhysicsSystem.ComputePhysicalTypeMultiplier(PhysicalDamageType.Piercing, MonsterFamilyKind.BirdOrInsect), 0.001f);

            // 2. Roda dos 8 Dias Elementais + Clima Duplo (+35% alinhado / -25% oposto)
            Assert.AreEqual(0.35f, FFXIEnvironmentAndPhysicsSystem.ComputeDayAndWeatherBonus(ElementType.Fire, ElementalWeekday.Firesday, ArenaWeatherKind.DoubleHeat), 0.001f);
            Assert.AreEqual(-0.25f, FFXIEnvironmentAndPhysicsSystem.ComputeDayAndWeatherBonus(ElementType.Water, ElementalWeekday.Firesday, ArenaWeatherKind.DoubleHeat), 0.001f);

            // 3. Os 5 Sentidos dos Monstros (Visão não pega costas; Sneak evita Som; Sangue pega <75% HP; Água corta Cheiro)
            var behindSight = FFXIEnvironmentAndPhysicsSystem.CheckMonsterAggroDetection(
                MonsterSenseFlags.Sight, 0f, 0f, 0f, 0f, -5f, 1.0f, false, false, false);
            Assert.IsFalse(behindSight.detected, "Passar atrás das costas de monstro com Visão NÃO deve puxar aggro!");

            var bloodAggro = FFXIEnvironmentAndPhysicsSystem.CheckMonsterAggroDetection(
                MonsterSenseFlags.BloodLowHp, 0f, 0f, 0f, 0f, -7f, 0.60f, true, false, true);
            Assert.IsTrue(bloodAggro.detected && bloodAggro.senseName.Contains("Sangue"));

            var sneakSound = FFXIEnvironmentAndPhysicsSystem.CheckMonsterAggroDetection(
                MonsterSenseFlags.Sound, 0f, 0f, 0f, 3f, 0f, 1.0f, heroIsSneaking: true, false, false);
            Assert.IsFalse(sneakSound.detected, "Sneak deve evitar detecção por Som!");

            // 4. Utsusemi Blink, DT -50%, Trick Attack, Subtle Blow e Dragon Spike Flail na Arena
            var arena = new RealTimeTacticalCombatEngine(new System.Random(101));
            var tank = new FFXICombatant { UnitId = "tank", Name = "Korr", IsPlayerTeam = true, PositionX = 0f, PositionZ = 0f, MaxHp = 3000, CurrentHp = 3000 };
            var rogue = new FFXICombatant { UnitId = "rogue", Name = "Kieran", Role = TrustAiRole.DamageDealer, IsPlayerTeam = true, PositionX = 0f, PositionZ = -1.5f, SubtleBlowPercent = 75f, Tp = 1500, AttackRange = 3.5f };
            var wyrm = new FFXICombatant
            {
                UnitId = "wyrm", Name = "Wyrm Abissal", IsPlayerTeam = false, PositionX = 0f, PositionZ = 2.0f, FacingYawDeg = 180f,
                HasTailSpikeFlail = true, MonsterFamily = MonsterFamilyKind.DragonOrWyrm, MaxHp = 20000, CurrentHp = 20000, WeaponDamage = 200
            };
            arena.AddCombatant(tank);
            arena.AddCombatant(rogue);
            arena.AddCombatant(wyrm);

            // Trick Attack atrás do Tanque -> transfere 100% da Enmity do golpe para o Tanque!
            rogue.TrickAttackReady = true;
            arena.ExecuteWeaponSkill("rogue", "wyrm", "ws_savage_blade");
            Assert.AreEqual("tank", wyrm.Enmity.GetTopHateUnitId(), "Trick Attack deve transferir a Enmity da WS diretamente para o Tanque!");

            // Utsusemi absorve golpe físico sem perder HP
            arena.CastUtsusemiShadows("tank", 2);
            int tankHpBefore = tank.CurrentHp;
            wyrm.FacingYawDeg = 0f; // Vira de costas para o tanque (tanque agora está nas COSTAS do dragão -> Spike Flail!)
            wyrm.AiActionCooldown = 0f;
            arena.Tick(0.2f);
            Assert.IsTrue(arena.CombatLog.Exists(l => l.Contains("SPIKE FLAIL")), "Ficar nas costas do dragão com Top Enmity deve disparar Spike Flail!");
            Assert.AreEqual(tankHpBefore, tank.CurrentHp, "Sombra de Utsusemi deve absorver o dano físico do Spike Flail!");
            Assert.AreEqual(1, tank.UtsusemiShadows);

            // DT Set (-50% cap) reduz dano pela metade
            tank.GearSwap.SwapTo(EquipsetContext.DamageTaken, null, ref tank.Tp);
            Assert.AreEqual(0.50f, tank.GearSwap.ComputeActiveDamageTakenMultiplier(), 0.001f);

            // 5. GameSession integra Arena Livre 360° de ponta a ponta (início, WASD MovePoints, Rollback, DT Set, vitória)
            var session = new PlanetDiscover.Backend.GameSession(5050);
            Assert.IsTrue(session.StartFreeRoamArenaEncounter(2, isBossEncounter: true).Ok);
            Assert.AreEqual(PlanetDiscover.Backend.GameModeState.FreeRoamArenaCombat, session.CurrentMode);
            Assert.IsTrue(session.MoveArenaLeader(1f, 0f, 0.3f));
            Assert.IsTrue(session.SwapArenaLeaderGearSet(EquipsetContext.DamageTaken).Ok);
            Assert.IsTrue(session.CastArenaRollbackOnSelf().Ok);

            int dustBefore = session.CrystalDust;
            foreach (var c in session.ArenaCombat.Combatants)
                if (!c.IsPlayerTeam) c.CurrentHp = 0;
            session.Tick(0.1f);
            // Vitória agora tem um "beat" de celebração antes de voltar ao mapa (sem modal assinado → volta sozinho).
            Assert.IsTrue(session.IsArenaVictoryBeatActive, "Vitória deve abrir o beat de celebração.");
            for (int i = 0; i < 200 && session.CurrentMode == PlanetDiscover.Backend.GameModeState.FreeRoamArenaCombat; i++)
                session.Tick(0.1f);
            Assert.AreEqual(PlanetDiscover.Backend.GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.Greater(session.CrystalDust, dustBefore, "Vitória na Arena Livre 360° deve premiar Pó de Cristal!");
        }

        [Test]
        public void FreeRoamArena_HeightAdvantage_JumpBlocking_RangeExpansion_VerticalMeleeLock_Pincer_WaterLightning_AndCliffFallDamage()
        {
            var arena = new RealTimeTacticalCombatEngine(new System.Random(2026))
            {
                ArenaCenterX = 0f,
                ArenaCenterZ = 0f,
                ArenaRadius = 16.0f,
                TerrainMap = ArenaTerrainMap.CreateDefaultTacticalArena()
            };

            // 1. PAREDÃO > JumpHeight BLOQUEIA escalada direta; Salto Alto / Float / Rampa permitem subir (+35% custo MovePoints na subida)!
            var heavy = new FFXICombatant
            {
                UnitId = "heavy", Name = "Cavaleiro", IsPlayerTeam = true,
                PositionX = 4.2f, PositionZ = 2.5f, ElevationY = 0f,
                JumpHeight = 1.4f, MoveSpeedMetersPerSec = 5f, MaxMovePoints = 20f, MovePoints = 20f
            };
            var ninja = new FFXICombatant
            {
                UnitId = "ninja", Name = "Kieran", IsPlayerTeam = true,
                PositionX = 4.2f, PositionZ = 2.5f, ElevationY = 0f,
                JumpHeight = 3.2f, MoveSpeedMetersPerSec = 5f, MaxMovePoints = 20f, MovePoints = 20f
            };
            arena.AddCombatant(heavy);
            arena.AddCombatant(ninja);

            // Tentar subir direto no Bastião Leste (+3.0m) sem rampa: Cavaleiro (Pulo 1.4m) BLOQUEADO; Ninja (Pulo 3.2m) SOBE!
            Assert.IsFalse(arena.TryMoveCombatant("heavy", 1f, 0f, 0.25f, out _), "Paredão de +3.0m deve bloquear unidade com JumpHeight 1.4m!");
            Assert.IsTrue(arena.TryMoveCombatant("ninja", 1f, 0f, 0.25f, out _), "Ninja com JumpHeight 3.2m deve conseguir escalar +3.0m!");
            Assert.AreEqual(3.0f, ninja.ElevationY, 0.05f);

            // Com Float (Antigravidade), o Cavaleiro escala QUALQUER altura (+3.0m / paredão extremo), ganha +1m vertical e é imune a Terra (Earth)!
            heavy.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Float, RemainingSeconds = 10f });
            Assert.IsTrue(arena.TryMoveCombatant("heavy", 1f, 0f, 0.25f, out _), "Status Float deve permitir escalar qualquer altura!");
            var earthCaster = new FFXICombatant { UnitId = "earth_caster", Name = "Geomante", IsPlayerTeam = false, IsRangedArchetype = true, PositionX = 5f, PositionZ = 2.5f, ElevationY = 3.0f, CurrentMp = 200, MaxMp = 200, Int = 100 };
            arena.AddCombatant(earthCaster);
            Assert.AreEqual(0, arena.CastElementalMagic("earth_caster", "heavy", ElementType.Earth, 400, 20), "Float deve conceder imunidade total a ataques terrestres (Earth)!");
            var floatAdv = arena.EvaluateTacticalAdvantage(heavy, earthCaster);
            Assert.AreEqual(1.0f, floatAdv.HeightDelta, 0.05f, "Float deve somar +1.0m de vantagem vertical sobre alvo no mesmo piso!");
            heavy.Statuses.Clear();

            // Também no Combate Tático Clássico (Grid 3D): Float escala paredão de +8 de altura ignorando JumpHeight = 1!
            var grid = new WorldGrid3D(77, PlanetBiome.Temperate);
            grid.GetTile(0, 0).Height = 1;
            grid.GetTile(1, 0).Height = 9; // Paredão +8 impossível sem Float!
            var tac = new TacticalCombatEngine(grid, new System.Random(9));
            var tacHero = new CombatUnitState { UnitId = "th", Name = "Flutuante", IsPlayerTeam = true, Position = new TileCoord(0, 0), BaseMaxHp = 200, CurrentHp = 200 };
            tac.StartEncounter(new[] { tacHero });
            Assert.IsFalse(tac.GetReachableTiles(tacHero).Contains(new TileCoord(1, 0)), "Sem Float, paredão de +8 deve bloquear!");
            tacHero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Float, RemainingSeconds = 10f });
            Assert.IsTrue(tac.GetReachableTiles(tacHero).Contains(new TileCoord(1, 0)), "Com Float (Antigravidade), deve escalar qualquer altura (+8)!");

            // Subir pela Rampa Oeste com JumpHeight 1.4m funciona suavemente e custa +35% MovePoints vs terreno plano!
            var climber = new FFXICombatant
            {
                UnitId = "climber", Name = "Escoteiro", IsPlayerTeam = true,
                PositionX = -7.5f, PositionZ = -7.5f, ElevationY = 0f,
                JumpHeight = 1.4f, MoveSpeedMetersPerSec = 4f, MaxMovePoints = 20f, MovePoints = 20f, MoveCostPerMeter = 1f
            };
            var flatWalker = new FFXICombatant
            {
                UnitId = "flat", Name = "Plano", IsPlayerTeam = true,
                PositionX = 0f, PositionZ = -5f, ElevationY = 0f,
                JumpHeight = 1.4f, MoveSpeedMetersPerSec = 4f, MaxMovePoints = 20f, MovePoints = 20f, MoveCostPerMeter = 1f
            };
            arena.AddCombatant(climber);
            arena.AddCombatant(flatWalker);

            for (int step = 0; step < 3; step++)
            {
                Assert.IsTrue(arena.TryMoveCombatant("climber", 0f, 1f, 0.15f, out _), $"Subir pela Rampa Oeste (passo {step}) deve funcionar!");
                Assert.IsTrue(arena.TryMoveCombatant("flat", 1f, 0f, 0.15f, out _));
            }
            Assert.Greater(climber.ElevationY, 2.0f, "Escoteiro deve ter alcançado o topo do Platô Oeste (+2.4m) via Rampa!");
            float climbCost = 20f - climber.MovePoints;
            float flatCost = 20f - flatWalker.MovePoints;
            Assert.AreEqual(flatCost * 1.35f, climbCost, 0.02f, "Subir rampa deve gastar exatamente +35% Move Points vs terreno plano!");

            // 2. TERRENO ALTO EXPANDE ALCANCE REAL + DANO/ACERTO/CRÍTICO/EVASÃO vs TERRENO BAIXO!
            var sniperHigh = new FFXICombatant
            {
                UnitId = "sniper_high", Name = "Rhea Alto", IsPlayerTeam = true, IsRangedArchetype = true,
                PositionX = -7.5f, PositionZ = -2.0f, ElevationY = 2.4f, FacingYawDeg = 90f, AttackRange = 10.0f,
                Str = 100, Attack = 950, WeaponDamage = 150, Tp = 1500
            };
            var enemyLow = new FFXICombatant
            {
                UnitId = "enemy_low", Name = "Alvo Baixo", IsPlayerTeam = false,
                PositionX = 0f, PositionZ = -2.0f, ElevationY = 0f, FacingYawDeg = 90f, // De costas para Rhea (-X)!
                AttackRange = 10.0f, IsRangedArchetype = true, MaxHp = 20000, CurrentHp = 20000, Vit = 80, Defense = 700
            };
            arena.AddCombatant(sniperHigh);
            arena.AddCombatant(enemyLow);

            float highRange = arena.GetEffectiveAttackRange(sniperHigh, enemyLow);
            float lowRange = arena.GetEffectiveAttackRange(enemyLow, sniperHigh);
            Assert.AreEqual(13.0f, highRange, 0.05f, "+2.4m de altura deve expandir alcance em +3.0m!");
            Assert.Less(lowRange, 8.2f, "Atacar de baixo para cima (-2.4m) deve encurtar o alcance real!");

            var highAdv = arena.EvaluateTacticalAdvantage(sniperHigh, enemyLow);
            var lowAdv = arena.EvaluateTacticalAdvantage(enemyLow, sniperHigh);
            Assert.IsTrue(highAdv.IsHighGround);
            Assert.AreEqual(RelativeArc.Back, highAdv.AttackArc);
            Assert.Greater(highAdv.DamageMultiplier, 1.80f); // Altura (+28.8%) * Costas (+45%)
            Assert.GreaterOrEqual(highAdv.HitChanceBonus, 0.35f);
            Assert.GreaterOrEqual(highAdv.CritChanceBonus, 0.26f);

            Assert.IsTrue(lowAdv.IsLowGround);
            Assert.Less(lowAdv.DamageMultiplier, 0.78f);
            Assert.LessOrEqual(lowAdv.HitChanceBonus, -0.12f);
            Assert.AreEqual(0.12f, lowAdv.TargetEvasionBonus, 0.001f);

            // 3. BLOQUEIO VERTICAL MELEE (|DeltaY| > 1.8m impede golpe corpo-a-corpo no platô de +3.0m!)
            var meleeLow = new FFXICombatant
            {
                UnitId = "melee_low", Name = "Espadachim Baixo", IsPlayerTeam = true, IsRangedArchetype = false,
                PositionX = 4.2f, PositionZ = 2.5f, ElevationY = 0f, AttackRange = 3.0f, Tp = 1500
            };
            var cliffTarget = new FFXICombatant
            {
                UnitId = "cliff_target", Name = "Atirador Bastião", IsPlayerTeam = false,
                PositionX = 5.5f, PositionZ = 2.5f, ElevationY = 3.0f, MaxHp = 5000, CurrentHp = 5000, Tp = 800
            };
            arena.AddCombatant(meleeLow);
            arena.AddCombatant(cliffTarget);

            int cliffHpBefore = cliffTarget.CurrentHp;
            arena.ExecuteWeaponSkill("melee_low", "cliff_target", "ws_savage_blade");
            Assert.AreEqual(cliffHpBefore, cliffTarget.CurrentHp, "Melee no solo (0m) NÃO deve alcançar alvo no platô de +3.0m!");
            Assert.IsTrue(arena.CombatLog.Exists(l => l.Contains("BLOQUEIO VERTICAL")));

            // 4. PINÇA TÁTICA (2 aliados em lados opostos >= 120° dão +15% Dano e +10% Crítico!)
            var pincerA = new FFXICombatant { UnitId = "pincer_a", Name = "Aliado Norte", IsPlayerTeam = true, PositionX = 0f, PositionZ = -8.0f, ElevationY = 0f };
            var pincerB = new FFXICombatant { UnitId = "pincer_b", Name = "Aliado Sul", IsPlayerTeam = true, PositionX = 0f, PositionZ = -11.5f, ElevationY = 0f };
            var surroundedMob = new FFXICombatant { UnitId = "surrounded", Name = "Cercado", IsPlayerTeam = false, PositionX = 0f, PositionZ = -9.8f, ElevationY = 0f, FacingYawDeg = 0f };
            arena.AddCombatant(pincerA);
            arena.AddCombatant(pincerB);
            arena.AddCombatant(surroundedMob);

            var pincerAdv = arena.EvaluateTacticalAdvantage(pincerA, surroundedMob);
            Assert.IsTrue(pincerAdv.IsFlankingPincer, "Aliados em lados opostos (180°) devem ativar Pinça Tática!");
            Assert.AreEqual(1.15f, pincerAdv.DamageMultiplier, 0.01f);
            Assert.AreEqual(0.10f, pincerAdv.CritChanceBonus, 0.001f);

            // 5. POÇA D'ÁGUA: +30% Dano de Magia de RAIO e corta Cheiro (Scent)!
            var mage = new FFXICombatant { UnitId = "mage_bolt", Name = "Mago Raio", IsPlayerTeam = true, IsRangedArchetype = true, PositionX = -3f, PositionZ = 2.5f, ElevationY = 0f, CurrentMp = 500, MaxMp = 500, Int = 110 };
            var wetMob = new FFXICombatant { UnitId = "wet_mob", Name = "Alvo na Água", IsPlayerTeam = false, PositionX = 0f, PositionZ = 2.5f, ElevationY = -0.15f, InWater = true, MaxHp = 10000, CurrentHp = 10000, Int = 80 };
            var dryMob = new FFXICombatant { UnitId = "dry_mob", Name = "Alvo Seco", IsPlayerTeam = false, PositionX = -3f, PositionZ = -2.5f, ElevationY = -0.15f, InWater = false, MaxHp = 10000, CurrentHp = 10000, Int = 80 };
            arena.AddCombatant(mage);
            arena.AddCombatant(wetMob);
            arena.AddCombatant(dryMob);

            int wetDmg = arena.CastElementalMagic("mage_bolt", "wet_mob", ElementType.Lightning, 400, 30);
            int dryDmg = arena.CastElementalMagic("mage_bolt", "dry_mob", ElementType.Lightning, 400, 30);
            Assert.Greater(wetDmg, (int)(dryDmg * 1.25f), "Alvo na água deve sofrer +30% de dano de Raio!");

            // 6. EMPURRÃO & QUEDA DE PLATÔ (+3.0m -> 0m = >= 36% MaxHP Dano de Queda + -250 TP!)
            var pusher = new FFXICombatant
            {
                UnitId = "pusher", Name = "Korr no Bastião", IsPlayerTeam = true,
                PositionX = 7.2f, PositionZ = 2.5f, ElevationY = 3.0f, AttackRange = 3.0f, WeaponDamage = 100
            };
            arena.AddCombatant(pusher);
            int tpBeforeFall = cliffTarget.Tp;
            int totalFallImpact = arena.ApplyKnockbackAndFallDamage("pusher", "cliff_target", pushMeters: 3.5f);
            Assert.LessOrEqual(cliffTarget.ElevationY, 0.05f, "Alvo empurrado da borda do Bastião deve cair do platô (+3.0m -> solo/riacho)!");
            Assert.IsTrue(cliffTarget.InWater, "Arremesso para oeste do Bastião joga o inimigo direto no Riacho Energético (-0.15m)!");
            Assert.GreaterOrEqual(totalFallImpact, (int)(cliffTarget.MaxHp * 0.36f), "Queda de >= 3.0m deve causar pelo menos 36% do MaxHP em dano!");
            Assert.AreEqual(tpBeforeFall - 250, cliffTarget.Tp, "Queda de platô deve remover 250 TP do alvo!");
            Assert.IsTrue(arena.CombatLog.Exists(l => l.Contains("QUEDA DE PLATÔ")));

            // 7. Integração GameSession: Arena inicia com TerrainMap, Rhea no Platô +2.4m e Atirador no Bastião +3.0m!
            var session = new PlanetDiscover.Backend.GameSession(9988);
            Assert.IsTrue(session.StartFreeRoamArenaEncounter(3, isBossEncounter: true).Ok);
            Assert.IsNotNull(session.ArenaCombat.TerrainMap);
            var rhea = session.ArenaCombat.Get("trust_burster");
            var sniperMob = session.ArenaCombat.Get("arena_enemy_3");
            Assert.IsNotNull(rhea);
            Assert.IsNotNull(sniperMob);
            Assert.AreEqual(2.4f, rhea.ElevationY, 0.05f);
            Assert.AreEqual(3.0f, sniperMob.ElevationY, 0.05f);
        }

        [Test]
        public void CombatImpactRolls_FrontFlankBack_Critical_AndHeadshot_RespectExactRulesBoundsAndRandomDistribution()
        {
            var rng = new System.Random(20261121);

            // 1. FRENTE (90%–108%), LATERAL (112%–136% com DEX) e TRASEIRO/COSTAS (130%–165% com DEX): todos randômicos dentro das faixas!
            float frontMin = float.MaxValue, frontMax = float.MinValue, frontSum = 0f;
            float flankMin = float.MaxValue, flankMax = float.MinValue, flankSum = 0f;
            float backMin = float.MaxValue, backMax = float.MinValue, backSum = 0f;

            for (int i = 0; i < 200; i++)
            {
                var rf = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
                {
                    AttackArc = RelativeArc.Front, AttackerDex = 100, TargetVit = 80
                }, rng);
                Assert.GreaterOrEqual(rf.ArcRolledMultiplier, FFXIEnvironmentAndPhysicsSystem.FrontMinMult - 0.0001f);
                Assert.LessOrEqual(rf.ArcRolledMultiplier, FFXIEnvironmentAndPhysicsSystem.FrontMaxMult + 0.0001f);
                frontMin = Math.Min(frontMin, rf.ArcRolledMultiplier);
                frontMax = Math.Max(frontMax, rf.ArcRolledMultiplier);
                frontSum += rf.ArcRolledMultiplier;

                var rl = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
                {
                    AttackArc = RelativeArc.Flank, AttackerDex = 100, TargetVit = 80
                }, rng);
                Assert.GreaterOrEqual(rl.ArcRolledMultiplier, rl.ArcMinMultiplier - 0.0001f);
                Assert.LessOrEqual(rl.ArcRolledMultiplier, rl.ArcMaxMultiplier + 0.0001f);
                Assert.GreaterOrEqual(rl.ArcRolledMultiplier, 1.12f);
                Assert.LessOrEqual(rl.ArcRolledMultiplier, 1.36f + 0.001f);
                flankMin = Math.Min(flankMin, rl.ArcRolledMultiplier);
                flankMax = Math.Max(flankMax, rl.ArcRolledMultiplier);
                flankSum += rl.ArcRolledMultiplier;

                var rb = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
                {
                    AttackArc = RelativeArc.Back, AttackerDex = 100, TargetVit = 80
                }, rng);
                Assert.GreaterOrEqual(rb.ArcRolledMultiplier, rb.ArcMinMultiplier - 0.0001f);
                Assert.LessOrEqual(rb.ArcRolledMultiplier, rb.ArcMaxMultiplier + 0.0001f);
                Assert.GreaterOrEqual(rb.ArcRolledMultiplier, 1.30f);
                Assert.LessOrEqual(rb.ArcRolledMultiplier, 1.65f + 0.001f);
                backMin = Math.Min(backMin, rb.ArcRolledMultiplier);
                backMax = Math.Max(backMax, rb.ArcRolledMultiplier);
                backSum += rb.ArcRolledMultiplier;
            }

            // Garante variância randômica real (não estática!) e hierarquia matemática Costas > Lateral > Frente!
            Assert.Greater(frontMax - frontMin, 0.12f, "Dano de Frente deve variar aleatoriamente dentro de 90%–108%!");
            Assert.Greater(flankMax - flankMin, 0.12f, "Dano Lateral deve variar aleatoriamente dentro de 112%–136%!");
            Assert.Greater(backMax - backMin, 0.18f, "Dano Traseiro deve variar aleatoriamente dentro de 130%–165%!");
            Assert.Greater(flankSum / 200f, (frontSum / 200f) + 0.15f);
            Assert.Greater(backSum / 200f, (flankSum / 200f) + 0.18f);

            // 2. CRITICAL HIT (Chance pela regra + Multiplicador 135%–175% randômico) & HEADSHOT (Chance escalada por Altura/Ranged + 140%–185% randômico + Cap 2.60x!)
            float lowHeadChance = FFXIEnvironmentAndPhysicsSystem.ComputeHeadshotChance(RelativeArc.Front, -2.0f, isRangedOrPrecision: false, attackerDex: 60, 0f, false);
            float highHeadChance = FFXIEnvironmentAndPhysicsSystem.ComputeHeadshotChance(RelativeArc.Back, 3.0f, isRangedOrPrecision: true, attackerDex: 120, 0f, false);
            Assert.Greater(highHeadChance, lowHeadChance * 4.0f, "Terreno Alto (+3.0m) + Ranged + Costas deve elevar drasticamente a chance de Dano na Cabeça!");

            int critCount = 0, headCount = 0, comboCount = 0;
            float critMin = float.MaxValue, critMax = float.MinValue;
            float headMin = float.MaxValue, headMax = float.MinValue;

            for (int i = 0; i < 400; i++)
            {
                var r = FFXIEnvironmentAndPhysicsSystem.RollCombatImpact(new CombatImpactRollParams
                {
                    AttackArc = RelativeArc.Back,
                    HeightDelta = 2.4f,
                    IsFlankingPincer = true,
                    IsRangedOrPrecision = true,
                    AttackerDex = 115,
                    TargetVit = 75
                }, rng);

                if (r.IsCritical)
                {
                    critCount++;
                    Assert.GreaterOrEqual(r.CritRolledMultiplier, FFXIEnvironmentAndPhysicsSystem.CritMinMult - 0.0001f);
                    Assert.LessOrEqual(r.CritRolledMultiplier, FFXIEnvironmentAndPhysicsSystem.CritMaxMult + 0.0001f);
                    critMin = Math.Min(critMin, r.CritRolledMultiplier);
                    critMax = Math.Max(critMax, r.CritRolledMultiplier);
                }

                if (r.IsHeadshot)
                {
                    headCount++;
                    Assert.AreEqual(CombatHitZone.Head, r.HitZone);
                    Assert.GreaterOrEqual(r.HeadshotRolledMultiplier, FFXIEnvironmentAndPhysicsSystem.HeadshotMinMult - 0.0001f);
                    Assert.LessOrEqual(r.HeadshotRolledMultiplier, FFXIEnvironmentAndPhysicsSystem.HeadshotMaxMult + 0.0001f);
                    Assert.AreEqual(FFXIEnvironmentAndPhysicsSystem.HeadshotTpConcussion, r.HeadshotTpDrain);
                    headMin = Math.Min(headMin, r.HeadshotRolledMultiplier);
                    headMax = Math.Max(headMax, r.HeadshotRolledMultiplier);
                }

                if (r.IsCritical && r.IsHeadshot)
                {
                    comboCount++;
                    Assert.LessOrEqual(r.CombinedCritHeadMultiplier, FFXIEnvironmentAndPhysicsSystem.CombinedCritHeadCap + 0.0001f,
                        "Crítico + Cabeça juntos devem respeitar o teto de segurança 2.60x!");
                }
            }

            Assert.Greater(critCount, 120, "Chance alta de Crítico deve disparar consistentemente!");
            Assert.Greater(critMax - critMin, 0.25f, "Multiplicador de Crítico deve variar aleatoriamente entre 135% e 175%!");
            Assert.Greater(headCount, 80, "Chance de Dano na Cabeça em Terreno Alto + Ranged deve disparar consistentemente!");
            Assert.Greater(headMax - headMin, 0.25f, "Multiplicador de Dano na Cabeça deve variar aleatoriamente entre 140% e 185%!");
            Assert.Greater(comboCount, 20, "Combo Crítico + Cabeça deve ocorrer e respeitar o Hard Cap 2.60x!");

            // 3. Integração real na Arena 360°: Headshot drena -100 TP do alvo e grava BreakdownTag no LastImpactRoll!
            var arena = new RealTimeTacticalCombatEngine(new System.Random(12345));
            var sniper = new FFXICombatant
            {
                UnitId = "sniper", Name = "Atirador Alto", IsPlayerTeam = true, IsRangedArchetype = true,
                PositionX = 0f, PositionZ = -2f, ElevationY = 3.0f, AttackRange = 12f, Dex = 130, Str = 100, Attack = 900, WeaponDamage = 120
            };
            var boss = new FFXICombatant
            {
                UnitId = "boss_head", Name = "Guardião", IsPlayerTeam = false,
                PositionX = 0f, PositionZ = 2f, ElevationY = 0f, FacingYawDeg = 0f, MaxHp = 200000, CurrentHp = 200000, Tp = 1500
            };
            arena.AddCombatant(sniper);
            arena.AddCombatant(boss);

            bool sawHeadshotInArena = false;
            for (int shot = 0; shot < 30; shot++)
            {
                sniper.Tp = 1500;
                sniper.SneakAttackReady = true;
                int bossTpBefore = boss.Tp;
                arena.ExecuteWeaponSkill("sniper", "boss_head", "ws_savage_blade");
                Assert.IsNotEmpty(arena.LastImpactRoll.BreakdownTag);
                if (arena.LastImpactRoll.IsHeadshot)
                {
                    sawHeadshotInArena = true;
                    Assert.AreEqual(bossTpBefore - FFXIEnvironmentAndPhysicsSystem.HeadshotTpConcussion, boss.Tp,
                        "Acerto na Cabeça (Headshot) na Arena deve drenar -100 TP do alvo por concussão!");
                    break;
                }
            }
            Assert.IsTrue(sawHeadshotInArena, "Atirador em +3.0m pelas costas deve conseguir acertar Dano na Cabeça na Arena!");
        }

        [Test]
        public void CriticalHitKnockback_Standard15m_Monk35mPlus_CliffFall_WallSlam_AndClassicGridTiles()
        {
            // 1. Base de cálculo oficial: Padrão 1.50m vs Monk/Cibermonge 3.50m+ (escala com STR-VIT, Crítico Brutal, Cabeça e Chefe Gigante!)
            float stdBase = FFXIEnvironmentAndPhysicsSystem.ComputeCriticalKnockbackMeters(
                isMonk: false, attackerStr: 90, targetVit: 90, critRolledMultiplier: 1.45f, isHeadshot: false, isHeavyWeapon: false, isGiantBossTarget: false);
            float monkBase = FFXIEnvironmentAndPhysicsSystem.ComputeCriticalKnockbackMeters(
                isMonk: true, attackerStr: 90, targetVit: 90, critRolledMultiplier: 1.45f, isHeadshot: false, isHeavyWeapon: false, isGiantBossTarget: false);
            float monkMaxPower = FFXIEnvironmentAndPhysicsSystem.ComputeCriticalKnockbackMeters(
                isMonk: true, attackerStr: 150, targetVit: 80, critRolledMultiplier: 1.70f, isHeadshot: true, isHeavyWeapon: false, isGiantBossTarget: false);
            float monkVsDragon = FFXIEnvironmentAndPhysicsSystem.ComputeCriticalKnockbackMeters(
                isMonk: true, attackerStr: 110, targetVit: 90, critRolledMultiplier: 1.60f, isHeadshot: false, isHeavyWeapon: false, isGiantBossTarget: true);

            Assert.AreEqual(1.50f, stdBase, 0.01f, "Base de arremesso por Crítico padrão deve ser 1.50m!");
            Assert.AreEqual(3.50f, monkBase, 0.01f, "Base de arremesso por Crítico do Monk deve ser 3.50m!");
            Assert.GreaterOrEqual(monkMaxPower, 5.00f, "Monk forte com Crítico Brutal + Cabeça deve arremessar 5m+!");
            Assert.Greater(monkVsDragon, 2.50f, "Até contra Dragão gigante, Monk ainda arremessa com força (65%)!");

            // 2. Arena Livre 360°: Golpe Crítico de Monk (Cibermonge) arremessa inimigo 3.5m+ para fora do Bastião (+3.0m) -> Queda + Água!
            var arena = new RealTimeTacticalCombatEngine(new System.Random(888))
            {
                ArenaCenterX = 0f,
                ArenaCenterZ = 0f,
                ArenaRadius = 16.0f,
                TerrainMap = ArenaTerrainMap.CreateDefaultTacticalArena()
            };
            var monk = new FFXICombatant
            {
                UnitId = "monk_hero", Name = "Cibermonge", IsPlayerTeam = true,
                ArcanaClassId = "cibermonge", PhysicalWeaponType = PhysicalDamageType.Blunt,
                PositionX = 7.4f, PositionZ = 2.5f, ElevationY = 3.0f,
                AttackRange = 3.0f, Str = 120, Dex = 100, WeaponDamage = 130, Tp = 1500, SneakAttackReady = true
            };
            var sentry = new FFXICombatant
            {
                UnitId = "bastion_sentry", Name = "Sentinela Bastião", IsPlayerTeam = false,
                PositionX = 5.4f, PositionZ = 2.5f, ElevationY = 3.0f, FacingYawDeg = 270f, // De costas para o Monk (+X -> -X)!
                Vit = 80, MaxHp = 10000, CurrentHp = 10000, Tp = 600
            };
            arena.AddCombatant(monk);
            arena.AddCombatant(sentry);

            float sentryXBefore = sentry.PositionX;
            arena.ExecuteWeaponSkill("monk_hero", "bastion_sentry", "ws_savage_blade");

            Assert.IsTrue(arena.LastImpactRoll.IsCritical, "Sneak nas costas garante Crítico!");
            Assert.GreaterOrEqual(arena.LastCriticalKnockbackMeters, 3.80f, "Crítico de Cibermonge (STR 120 vs VIT 80) deve arremessar >= 3.8m!");
            Assert.Less(sentry.PositionX, sentryXBefore - 3.5f, "Alvo deve ter sido fisicamente jogado 3.5m+ para oeste!");
            Assert.LessOrEqual(sentry.ElevationY, 0.05f, "Arremesso crítico do Monk deve derrubar o alvo do Bastião (+3.0m)!");
            Assert.IsTrue(sentry.InWater, "Alvo jogado do Bastião pelo Monk caiu no Riacho Energético!");
            Assert.IsTrue(arena.CombatLog.Exists(l => l.Contains("QUEDA DE PLATÔ (CRÍTICO DE MONK)")));

            // 3. Arena Livre 360°: Crítico de Monk perto da borda da Arena (R=16m) dispara Wall Slam (Impacto na Barreira)!
            var wallMob = new FFXICombatant
            {
                UnitId = "wall_mob", Name = "Alvo na Borda", IsPlayerTeam = false,
                PositionX = 14.5f, PositionZ = 0f, ElevationY = 0f, FacingYawDeg = 90f,
                Vit = 80, MaxHp = 25000, CurrentHp = 25000
            };
            monk.PositionX = 12.5f; monk.PositionZ = 0f; monk.ElevationY = 0f; monk.Tp = 1500; monk.SneakAttackReady = true;
            arena.AddCombatant(wallMob);
            arena.ExecuteWeaponSkill("monk_hero", "wall_mob", "ws_savage_blade");
            Assert.IsTrue(arena.CombatLog.Exists(l => l.Contains("IMPACTO NA BARREIRA")), "Arremesso crítico contra a borda da Arena deve causar Wall Slam!");

            // 4. Combate Tático Clássico (Grid 3D): Crítico Padrão empurra 1 tile vs Crítico de Cibermonge empurra 2–3 tiles!
            var grid = new WorldGrid3D(91, PlanetBiome.Temperate);
            for (int x = -2; x <= 6; x++)
            {
                var c = grid.GetTile(x, 0);
                c.Ground = GroundType.Grass;
                c.Height = 1;
            }
            var tac = new TacticalCombatEngine(grid, new System.Random(12));
            var stdUnit = new CombatUnitState { UnitId = "u_std", Name = "Vanguarda", ArcanaClassId = "vanguarda", IsPlayerTeam = true, BaseAtk = 20, BaseSpeed = 16, Position = new TileCoord(0, 0) };
            var monkUnit = new CombatUnitState { UnitId = "u_monk", Name = "Cibermonge", ArcanaClassId = "cibermonge", IsPlayerTeam = true, BaseAtk = 28, BaseSpeed = 16, Position = new TileCoord(0, 0) };
            var dummyStd = new CombatUnitState { UnitId = "d_std", Name = "Boneco 1", IsPlayerTeam = false, BaseMaxHp = 5000, CurrentHp = 5000, BaseDef = 8, Position = new TileCoord(1, 0), Facing = Facing4.East };
            var dummyMonk = new CombatUnitState { UnitId = "d_monk", Name = "Boneco 2", IsPlayerTeam = false, BaseMaxHp = 5000, CurrentHp = 5000, BaseDef = 8, Position = new TileCoord(1, 0), Facing = Facing4.East };

            tac.StartEncounter(new[] { stdUnit, dummyStd });
            CombatHitReport repStdCrit = null;
            for (int i = 0; i < 20; i++)
            {
                dummyStd.Position = new TileCoord(1, 0);
                stdUnit.ChargeTime = 100f;
                stdUnit.CurrentMp = stdUnit.MaxMp;
                stdUnit.SkillCooldowns.Clear();
                var r = tac.ExecuteSkill(stdUnit, "skill_basic_strike", dummyStd.Position, out _);
                if (r.Count > 0 && r[0].IsCritical) { repStdCrit = r[0]; break; }
            }
            Assert.IsNotNull(repStdCrit, "Vanguarda atacando pelas costas deve cravar Crítico!");
            Assert.AreEqual(1, repStdCrit.KnockbackTiles, "Crítico padrão no Grid 3D deve empurrar 1 tile (~1.5m)!");
            Assert.AreEqual(2, dummyStd.Position.X);

            var tacMonk = new TacticalCombatEngine(grid, new System.Random(12));
            tacMonk.StartEncounter(new[] { monkUnit, dummyMonk });
            CombatHitReport repMonkCrit = null;
            for (int i = 0; i < 20; i++)
            {
                dummyMonk.Position = new TileCoord(1, 0);
                monkUnit.ChargeTime = 100f;
                monkUnit.CurrentMp = monkUnit.MaxMp;
                monkUnit.SkillCooldowns.Clear();
                var r = tacMonk.ExecuteSkill(monkUnit, "skill_basic_strike", dummyMonk.Position, out _);
                if (r.Count > 0 && r[0].IsCritical) { repMonkCrit = r[0]; break; }
            }
            Assert.IsNotNull(repMonkCrit, "Cibermonge atacando pelas costas deve cravar Crítico!");
            Assert.GreaterOrEqual(repMonkCrit.KnockbackTiles, 2, "Crítico de Cibermonge no Grid 3D deve empurrar 2–3 tiles (3.5m+)!");
            Assert.GreaterOrEqual(dummyMonk.Position.X, 3);
        }

        [Test]
        public void Stage01TerraNovaBaseMap_Loads3DFbx_IndexesAll60Sockets_AndAlignsWithGameSessionCoordinates()
        {
            var host = new UnityEngine.GameObject("Test_Stage01MapHost");
            try
            {
                var ctrl = host.AddComponent<PlanetDiscover.Presentation.Stage01TerraNovaMapController>();
                ctrl.SetActiveForStage01(true);

                Assert.IsTrue(ctrl.IsLoaded, "stage01_terra_nova_base_map.fbx deve carregar de Resources/Models/Environment/!");
                Assert.IsTrue(ctrl.IsActiveForCurrentPlanet);
                Assert.AreEqual(12, ctrl.BuildingSocketCount, "Deve indexar exatamente os 12 Building Sockets (Socket_*)!");
                Assert.AreEqual(48, ctrl.PropAnchorCount, "Deve indexar exatamente as 48 Âncoras de Cenário (Anchor_*)!");
                Assert.AreEqual(48, ctrl.PopulatedPropCount, "Todas as 48 Âncoras de Cenário (Árvores, Cogumelos, Flores, Pedras Laranja e Pilares) devem estar populadas com os FBX 3D!");

                Assert.IsTrue(ctrl.TryGetSocket("Socket_BaseHub_HQ", out var hq));
                Assert.IsTrue(ctrl.TryGetSocket("Socket_Hangar_Orbital", out var hangar));
                Assert.IsTrue(ctrl.TryGetSocket("Socket_PlanetaryMine", out var mine));
                Assert.IsTrue(ctrl.TryGetSocket("Socket_Checkpoint_Anu", out var checkpoint));

                // Verifica alinhamento milimétrico Blender -> FBX -> Unity com as coordenadas de GameSession.cs!
                Assert.AreEqual(15.20f, hq.position.x, 0.05f, "Socket_BaseHub_HQ X deve casar com GameSession (9.5 * 1.60 = 15.20)!");
                Assert.AreEqual(-2.40f, hq.position.z, 0.05f, "Socket_BaseHub_HQ Z deve casar com GameSession (-1.5 * 1.60 = -2.40)!");
                Assert.AreEqual(0.80f, hangar.position.x, 0.05f, "Socket_Hangar_Orbital X deve casar com GameSession (0.5 * 1.60 = 0.80)!");
                Assert.AreEqual(20.00f, hangar.position.z, 0.05f, "Socket_Hangar_Orbital Z deve casar com GameSession (12.5 * 1.60 = 20.00)!");
                Assert.AreEqual(-18.40f, mine.position.x, 0.05f, "Socket_PlanetaryMine X deve casar com GameSession (-11.5 * 1.60 = -18.40)!");
                Assert.AreEqual(16.80f, mine.position.z, 0.05f, "Socket_PlanetaryMine Z deve casar com GameSession (10.5 * 1.60 = 16.80)!");
                Assert.AreEqual(10.40f, checkpoint.position.x, 0.05f);
                Assert.AreEqual(7.20f, checkpoint.position.z, 0.05f);

                Assert.AreEqual(16, ctrl.GetPropAnchorsByPrefix("Anchor_Tree_").Count);
                Assert.AreEqual(8, ctrl.GetPropAnchorsByPrefix("Anchor_Mushroom_").Count);
                Assert.AreEqual(10, ctrl.GetPropAnchorsByPrefix("Anchor_Flower_").Count);
                Assert.AreEqual(10, ctrl.GetPropAnchorsByPrefix("Anchor_OrangeRock_").Count);
                Assert.AreEqual(4, ctrl.GetPropAnchorsByPrefix("Anchor_CrystalPillar_").Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ThreeShowcaseMonsters_3DModels_Bones_6Animations_AndCompleteBattleLogicSkills_Work()
        {
            // 1. Verifica os 3 FBXs 3D exportados do Blender 3.3.21: Malhas, Esqueleto (Ossos) e 6 Clipes Legacy!
            var expectedModels = new (string profileId, string path, int minBones)[]
            {
                ("monster_mechanical_dragon", "Models/Monsters/monster_mechanical_dragon", 15),
                ("monster_abyssal_paladin",   "Models/Monsters/monster_abyssal_paladin",   60),
                ("monster_abyssal_eye",       "Models/Monsters/monster_abyssal_eye",        7)
            };
            string[] expectedClips = { "Idle", "Walk", "Attack", "Skill", "Hit", "Death" };

            Assert.AreEqual(3, MonsterBattleCatalog.All.Count, "Catálogo de batalha deve conter os 3 monstros de teste!");
            foreach (var (profileId, path, minBones) in expectedModels)
            {
                var prof = MonsterBattleCatalog.Get(profileId);
                Assert.IsNotNull(prof, $"Perfil ausente: {profileId}");
                Assert.AreEqual(4, prof.Skills.Count, $"{profileId} deve possuir 4 habilidades exclusivas!");
                Assert.IsTrue(PlanetDiscover.Core.Monsters.MonsterCatalog.Species.ContainsKey(profileId),
                    $"{profileId} também deve estar registrado em MonsterCatalog.Species!");

                var prefab = UnityEngine.Resources.Load<UnityEngine.GameObject>(path);
                Assert.IsNotNull(prefab, $"FBX 3D não encontrado em Resources/{path}!");

                var inst = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    var smrs = inst.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true);
                    Assert.Greater(smrs.Length, 0, $"{profileId} deve possuir SkinnedMeshRenderer com Rig ativo!");
                    int maxBones = 0;
                    foreach (var s in smrs)
                        if (s.bones != null && s.bones.Length > maxBones) maxBones = s.bones.Length;
                    Assert.GreaterOrEqual(maxBones, minBones, $"{profileId} deve possuir >= {minBones} ossos (encontrado: {maxBones})!");

                    var ctrl = inst.AddComponent<PlanetDiscover.Presentation.MonsterAnimationController>();
                    ctrl.Initialize();
                    Assert.IsTrue(ctrl.HasLegacyAnimation, $"{profileId} deve ter componente Animation Legacy com clipes!");
                    var anim = inst.GetComponent<UnityEngine.Animation>() ?? inst.GetComponentInChildren<UnityEngine.Animation>();
                    foreach (var clipName in expectedClips)
                        Assert.IsNotNull(anim[clipName], $"{profileId} está sem o clipe de animação '{clipName}'!");

                    ctrl.SetMoving(true);
                    Assert.AreEqual("Walk", ctrl.CurrentClipState);
                    ctrl.TriggerAction("Skill");
                    Assert.AreEqual("Skill", ctrl.CurrentClipState);
                    ctrl.TriggerAction("Death");
                    Assert.AreEqual("Death", ctrl.CurrentClipState);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            // Texturas oficiais do Olho Abissal em Resources/Textures/Monsters/
            Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Texture2D>("Textures/Monsters/eye_whisp_albedo"));
            Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Texture2D>("Textures/Monsters/eye_whisp_normal"));
            Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Texture2D>("Textures/Monsters/eye_whisp_fire"));

            // 2. Lógica de Batalha: HIDRA MECÂNICA DE ANU (Spike Flail, Sopro Telegrafado + Burn, Vendaval Knockback, Overdrive <25% HP)
            var arena = new RealTimeTacticalCombatEngine(new System.Random(4242))
            {
                ArenaCenterX = 0f,
                ArenaCenterZ = 0f,
                ArenaRadius = 18.0f,
                TerrainMap = ArenaTerrainMap.CreateDefaultTacticalArena()
            };
            var hero = new FFXICombatant
            {
                UnitId = "hero_test", Name = "Herói", IsPlayerTeam = true,
                MaxHp = 15000, CurrentHp = 15000, MaxMp = 500, CurrentMp = 500,
                Str = 110, Dex = 100, Vit = 100, Attack = 1100, Defense = 900, WeaponDamage = 180,
                PositionX = 0f, PositionZ = 0f, FacingYawDeg = 0f, Tp = 1200
            };
            var dragon = MonsterBattleCatalog.CreateArenaCombatant("m_dragon", "monster_mechanical_dragon", 20, 0f, 3.0f, 180f);
            arena.AddCombatant(hero);
            arena.AddCombatant(dragon);

            // 2a. Sopro Termobárico Quádruplo via Telegrafia -> pausa e depois aplica Burn!
            dragon.Tp = 1200;
            dragon.Enmity.AddEnmity("hero_test", 1000f, 1000f);
            arena.Tick(0.1f);
            Assert.IsNotNull(dragon.ActiveTelegraph, "Hidra Mecânica com TP >= 600 deve iniciar Telegrafia do Sopro Termobárico!");
            Assert.AreEqual(MonsterAiState.TelegraphingSkill, dragon.AiState);
            arena.Tick(1.3f);
            Assert.IsNull(dragon.ActiveTelegraph, "Após o tempo de telegrafia, Sopro Termobárico deve ter disparado!");
            Assert.IsTrue(hero.HasStatus(StatusEffectType.Burn), "Sopro Termobárico deve infligir Burn no herói!");

            // 2b. Vendaval de Turbinas empurra fisicamente o herói 3.5m para trás!
            float heroZBeforeGust = hero.PositionZ;
            Assert.IsTrue(arena.TryExecuteMonsterSkillNow("m_dragon", "ms_dragon_wing_gust", "hero_test"));
            Assert.Less(hero.PositionZ, heroZBeforeGust - 3.0f, "Vendaval de Turbinas deve empurrar o herói >= 3m!");

            // 2c. Protocolo Sobrecarga (<25% HP) concede Haste na Hidra!
            dragon.CurrentHp = (int)(dragon.MaxHp * 0.20f);
            Assert.IsTrue(arena.TryExecuteMonsterSkillNow("m_dragon", "ms_dragon_overdrive", "hero_test"));
            Assert.IsTrue(dragon.HasStatus(StatusEffectType.Haste), "Overdrive <25% HP deve conceder Haste na Hidra!");

            // 3. Lógica de Batalha: PALADINO ABISSAL ALADO (Carapaça Frontal -28%, Poison, Stun+Knockback, Carapaça Férrea)
            var arenaP = new RealTimeTacticalCombatEngine(new System.Random(777))
            {
                ArenaCenterX = 0f, ArenaCenterZ = 0f, ArenaRadius = 18.0f
            };
            var pHero = new FFXICombatant
            {
                UnitId = "p_hero", Name = "Herói", IsPlayerTeam = true,
                MaxHp = 12000, CurrentHp = 12000, Str = 100, Dex = 100, Vit = 100, Attack = 1000, Defense = 850,
                WeaponDamage = 200, Tp = 2000, PositionX = 0f, PositionZ = 0f, FacingYawDeg = 0f
            };
            var paladinFront = MonsterBattleCatalog.CreateArenaCombatant("m_pal_f", "monster_abyssal_paladin", 20, 0f, 2.0f, 180f);
            var paladinBack  = MonsterBattleCatalog.CreateArenaCombatant("m_pal_b", "monster_abyssal_paladin", 20, 0f, 2.0f, 0f);
            arenaP.AddCombatant(pHero);
            arenaP.AddCombatant(paladinFront);
            arenaP.AddCombatant(paladinBack);

            int hpFrontBefore = paladinFront.CurrentHp;
            arenaP.ExecuteWeaponSkill("p_hero", "m_pal_f", "ws_savage_blade");
            int dmgFront = hpFrontBefore - paladinFront.CurrentHp;

            pHero.Tp = 2000;
            int hpBackBefore = paladinBack.CurrentHp;
            arenaP.ExecuteWeaponSkill("p_hero", "m_pal_b", "ws_savage_blade");
            int dmgBack = hpBackBefore - paladinBack.CurrentHp;
            Assert.Greater(dmgBack, dmgFront * 1.35f, "Carapaça Frontal (-28%) do Paladino deve fazer ataques pelas costas causarem muito mais dano que pela frente!");

            Assert.IsTrue(arenaP.TryExecuteMonsterSkillNow("m_pal_f", "ms_paladin_quad_rend", "p_hero"));
            Assert.IsTrue(pHero.HasStatus(StatusEffectType.Poison), "Corte Quádruplo Abissal deve aplicar Poison!");

            Assert.IsTrue(arenaP.TryExecuteMonsterSkillNow("m_pal_f", "ms_paladin_wing_slam", "p_hero"));
            Assert.IsTrue(pHero.HasStatus(StatusEffectType.Stun), "Arremetida Alada deve aplicar Stun!");

            paladinFront.CurrentHp = paladinFront.MaxHp / 2;
            int palHpBeforeGuard = paladinFront.CurrentHp;
            Assert.IsTrue(arenaP.TryExecuteMonsterSkillNow("m_pal_f", "ms_paladin_carapace_guard", "p_hero"));
            Assert.IsTrue(paladinFront.HasStatus(StatusEffectType.Protect), "Carapaça Férrea deve aplicar Protect!");
            Assert.IsTrue(paladinFront.HasStatus(StatusEffectType.Shell), "Carapaça Férrea deve aplicar Shell!");
            Assert.Greater(paladinFront.CurrentHp, palHpBeforeGuard, "Carapaça Férrea deve curar 10% do HP!");

            // 4. Lógica de Batalha: OLHO ABISSAL FLUTUANTE (Float permanente + Void Blink para Platô + Olhar Petrificante + Sifão de Éter)
            var arenaE = new RealTimeTacticalCombatEngine(new System.Random(3030))
            {
                ArenaCenterX = 0f, ArenaCenterZ = 0f, ArenaRadius = 18.0f,
                TerrainMap = ArenaTerrainMap.CreateDefaultTacticalArena()
            };
            var eyeHeroFacing = new FFXICombatant
            {
                UnitId = "e_hero_front", Name = "Herói Encarando", IsPlayerTeam = true,
                MaxHp = 10000, CurrentHp = 10000, MaxMp = 400, CurrentMp = 400, Tp = 900,
                PositionX = 0f, PositionZ = 0f, FacingYawDeg = 0f
            };
            var eyeHeroTurned = new FFXICombatant
            {
                UnitId = "e_hero_away", Name = "Herói Virado", IsPlayerTeam = true,
                MaxHp = 10000, CurrentHp = 10000, MaxMp = 400, CurrentMp = 400, Tp = 900,
                PositionX = 1f, PositionZ = 0f, FacingYawDeg = 180f
            };
            var eye = MonsterBattleCatalog.CreateArenaCombatant("m_eye", "monster_abyssal_eye", 20, 0f, 5.0f, 180f);
            arenaE.AddCombatant(eyeHeroFacing);
            arenaE.AddCombatant(eyeHeroTurned);
            arenaE.AddCombatant(eye);

            Assert.IsTrue(eye.HasStatus(StatusEffectType.Float), "Olho Abissal deve nascer com Float permanente!");
            Assert.AreEqual(0, arenaE.CastElementalMagic("e_hero_front", "m_eye", ElementType.Earth, 500, 30),
                "Olho Abissal com Float permanente deve ser 100% imune a magia de Terra!");

            Assert.IsTrue(arenaE.TryExecuteMonsterSkillNow("m_eye", "ms_eye_petrify_gaze", "e_hero_front"));
            Assert.IsTrue(eyeHeroFacing.HasStatus(StatusEffectType.Petrify), "Encarar o Olho de frente deve causar Petrify!");

            Assert.IsTrue(arenaE.TryExecuteMonsterSkillNow("m_eye", "ms_eye_petrify_gaze", "e_hero_away"));
            Assert.IsFalse(eyeHeroTurned.HasStatus(StatusEffectType.Petrify), "Virar de costas deve evitar Petrify!");
            Assert.IsTrue(eyeHeroTurned.HasStatus(StatusEffectType.Slow), "Virar de costas no Olhar Petrificante aplica apenas Slow!");

            int mpBefore = eyeHeroTurned.CurrentMp;
            int tpBefore = eyeHeroTurned.Tp;
            eye.CurrentHp = eye.MaxHp / 2;
            int eyeHpBefore = eye.CurrentHp;
            Assert.IsTrue(arenaE.TryExecuteMonsterSkillNow("m_eye", "ms_eye_aether_drain", "e_hero_away"));
            Assert.AreEqual(mpBefore - 45, eyeHeroTurned.CurrentMp, "Sifão de Éter deve drenar 45 MP!");
            Assert.AreEqual(tpBefore - 200, eyeHeroTurned.Tp, "Sifão de Éter deve drenar 200 TP!");
            Assert.Greater(eye.CurrentHp, eyeHpBefore, "Sifão de Éter deve curar o Olho Abissal!");

            // Void Blink automático quando Melee cola a < 3.2m -> teleporta direto para um Platô Elevado!
            eye.PositionX = 0f; eye.PositionZ = 2.0f; eye.ElevationY = 0f;
            eye.Enmity.AddEnmity("e_hero_away", 900f, 900f);
            eye.MonsterSkillCooldowns.Clear();
            // O modo padrão agora é dash visível (AllowMonsterInstantTeleport=false); aqui valida o blink instantâneo.
            bool prevTeleport = CombatLogicSettings.Active.AllowMonsterInstantTeleport;
            CombatLogicSettings.Active.AllowMonsterInstantTeleport = true;
            try { arenaE.Tick(0.1f); }
            finally { CombatLogicSettings.Active.AllowMonsterInstantTeleport = prevTeleport; }
            Assert.GreaterOrEqual(eye.ElevationY, 2.0f, "Olho Abissal deve usar Piscar Dimensional (Void Blink) para Platô Elevado quando Melee cola < 3.2m!");

            // 5. GameSession: StartFreeRoamArenaEncounter(3, true) spawna os 3 Monstros de Teste com seus perfis corretos!
            var session = new PlanetDiscover.Backend.GameSession(2026);
            Assert.IsTrue(session.StartFreeRoamArenaEncounter(3, isBossEncounter: true).Ok);
            var sDragon = session.ArenaCombat.Get("arena_boss_1");
            var sPaladin = session.ArenaCombat.Get("arena_enemy_2");
            var sEye = session.ArenaCombat.Get("arena_enemy_3");
            Assert.AreEqual("monster_mechanical_dragon", sDragon?.MonsterProfileId);
            Assert.AreEqual("monster_abyssal_paladin", sPaladin?.MonsterProfileId);
            Assert.AreEqual("monster_abyssal_eye", sEye?.MonsterProfileId);
            Assert.AreEqual(3.0f, sEye.ElevationY, 0.05f);
            Assert.IsTrue(sEye.HasStatus(StatusEffectType.Float));
        }

        [Test]
        public void WhiteboxCubeHillsArena_PartyOfUpTo5_HeightFallDamage_AndStartMenuButton_Work()
        {
            // 1. Sistema de Party (1 até 5 membros, limite estrito = 5, líder não removível!)
            var session = new PlanetDiscover.Backend.GameSession(202611);
            Assert.IsNotNull(session.Party);
            Assert.AreEqual(5, session.Party.Count, "Party inicial deve ter 5 membros (1 Líder + 4 Aliados)!");
            Assert.IsFalse(session.AddPartyMember("party_dante").Ok, "Party não pode ultrapassar o limite máximo de 5 membros!");
            Assert.IsFalse(session.RemovePartyMember("party_leader").Ok, "Não é permitido remover o Líder da Party!");

            // Remove até 3 membros e troca aliado por Cibermonge
            Assert.IsTrue(session.SetPartySizeQuick(3).Ok);
            Assert.AreEqual(3, session.Party.Count);
            Assert.IsTrue(session.AddPartyMember("party_cibermonge").Ok);
            Assert.AreEqual(4, session.Party.Count);
            Assert.IsTrue(session.AddPartyMember("party_dante").Ok);
            Assert.AreEqual(5, session.Party.Count);
            Assert.IsFalse(session.AddPartyMember("party_lucien").Ok, "6º membro deve ser bloqueado pelo cap de 5!");

            // 2. Cenário Branco com Colinas em Cubo + 3 Monstros 3D + Party exata (teste com 3 e depois com 5 membros!)
            session.SetPartySizeQuick(3);
            Assert.IsTrue(session.StartWhiteboxCombatSandbox().Ok);
            Assert.IsTrue(session.IsWhiteboxSandboxArena, "Cenário Branco deve ativar flag IsWhiteboxSandboxArena!");
            Assert.AreEqual(3, session.ArenaCombat.Combatants.FindAll(c => c.IsPlayerTeam).Count, "Deve spawnar exatamente os 3 membros atuais da Party!");
            Assert.AreEqual(3, session.ArenaCombat.Combatants.FindAll(c => !c.IsPlayerTeam).Count, "Deve spawnar os 3 Monstros 3D no Cenário Branco!");

            // Volta para 5 membros e confirma spawn de 5 aliados!
            session.SetPartySizeQuick(5);
            Assert.AreEqual(5, session.ArenaCombat.Combatants.FindAll(c => c.IsPlayerTeam).Count, "Deve spawnar exatamente os 5 membros da Party!");

            // 3. Verifica as 4 Colinas em Cubo (+1.2m, +1.8m, +3.0m, +4.5m), Piscina e Fosso no TerrainMap Whitebox!
            var map = session.ArenaCombat.TerrainMap;
            Assert.IsTrue(map.IsWhiteboxSandbox);
            Assert.AreEqual(1.2f, map.SampleElevation(0.0f, -0.5f), 0.05f, "Cubo Central deve medir +1.2m!");
            Assert.AreEqual(1.8f, map.SampleElevation(-7.0f, -2.0f), 0.05f, "Colina Cubo Oeste deve medir +1.8m!");
            Assert.AreEqual(3.0f, map.SampleElevation(7.5f, 2.5f), 0.05f, "Colina Cubo Leste deve medir +3.0m!");
            Assert.AreEqual(4.5f, map.SampleElevation(-7.5f, 6.5f), 0.05f, "Torre Cubo Alta deve medir +4.5m!");
            Assert.IsTrue(map.IsInWater(2.5f, 3.2f), "Piscina de Teste deve registrar IsInWater = true!");
            Assert.AreEqual(-1.2f, map.SampleElevation(0.0f, -9.5f), 0.05f, "Fosso Cubo Sul deve medir -1.2m!");

            // 4. Dano de Altura + Queda da Torre Cubo Alta (+4.5m -> 0m = 54% MaxHP + -250 TP)!
            Assert.IsTrue(session.TeleportArenaLeaderToPosition(-7.5f, 6.5f, "Torre +4.5m").Ok);
            var leader = session.ArenaCombat.Get(session.ArenaLeaderUnitId);
            Assert.AreEqual(4.5f, leader.ElevationY, 0.05f);

            var paladin = session.ArenaCombat.Get("arena_enemy_2");
            Assert.AreEqual("monster_abyssal_paladin", paladin.MonsterProfileId);
            // Coloca Paladino na beira da Torre Cubo (+4.5m) e empurra pra fora (queda de 4.5m!)
            paladin.PositionX = -5.4f;
            paladin.PositionZ = 6.5f;
            paladin.ElevationY = map.SampleElevation(paladin.PositionX, paladin.PositionZ);
            paladin.Tp = 600;
            int palHpBeforeFall = paladin.CurrentHp;
            leader.PositionX = -7.0f;
            leader.PositionZ = 6.5f;
            int fallTotalDmg = session.ArenaCombat.ApplyKnockbackAndFallDamage(leader.UnitId, paladin.UnitId, 3.8f);
            Assert.Greater(fallTotalDmg, 1000, "Queda da Torre Cubo +4.5m deve causar dano massivo de queda!");
            Assert.Less(paladin.ElevationY, 0.2f, "Paladino deve ter despencado da borda do Cubo para o piso branco!");
            Assert.Less(paladin.CurrentHp, palHpBeforeFall - 1000);
            Assert.AreEqual(350, paladin.Tp, "Queda de platô deve drenar 250 TP!");

            // 5. Alternar Líder Monk (3.5m+) vs Espada (1.5m) funciona ao vivo
            bool wasMonk = leader.EffectiveIsMonk;
            Assert.IsTrue(session.ToggleArenaLeaderMonkStyle().Ok);
            Assert.AreNotEqual(wasMonk, leader.EffectiveIsMonk);

            // 6. Botão na Tela Inicial (LoginAndMainMenuPanel) está registrado e pronto para entrar no Cenário Branco
            var uiGo = new UnityEngine.GameObject("TestWhiteboxLoginUI");
            try
            {
                var mgr = uiGo.AddComponent<PlanetDiscover.Presentation.UI.UIThemeAndPanelManager>();
                var login = uiGo.AddComponent<PlanetDiscover.Presentation.UI.LoginAndMainMenuPanel>();
                login.Initialize(mgr);
                bool clicked = false;
                login.OnEnterWhiteboxTestArenaClicked += () => clicked = true;
                var whiteboxBtns = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(mgr.Root)
                    .Where(b => b.text != null && b.text.Contains("CENÁRIO BRANCO")).ToList();
                Assert.GreaterOrEqual(whiteboxBtns.Count, 2, "Tela Inicial (Login) e Menu Principal devem possuir o botão para o Cenário Branco de Testes!");
                Assert.IsFalse(clicked);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(uiGo);
            }
        }
    }
}
