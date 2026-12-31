using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Core.Security;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class M1CoreSystemsTests
    {
        [Test]
        public void F1_LevelUp_AwardsAttributePoints_SpendAttributePoint_ScalesStats_AndSyncsResistancesAndFFXI()
        {
            var unit = new CombatUnitState
            {
                UnitId = "m1_hero",
                Name = "Test Hero",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist
            };

            Assert.AreEqual(10, unit.Strength);
            Assert.AreEqual(10, unit.Intelligence);
            Assert.AreEqual(10, unit.Dexterity);
            Assert.AreEqual(10, unit.Stamina);
            Assert.AreEqual(0, unit.UnspentAttributePoints);
            Assert.AreEqual(0, unit.Resistances.Fire);
            Assert.AreEqual(0, unit.Resistances.Ice);
            Assert.AreEqual(0, unit.Resistances.Poison);
            Assert.AreEqual(0, unit.Resistances.Lightning);
            Assert.AreEqual(0, unit.Resistances.Cosmic);

            // Sem pontos disponíveis deve recusar
            Assert.IsFalse(ExperienceSystem.SpendAttributePoint(unit, CoreAttributeType.Strength, out string noPtsReason));
            Assert.IsNotEmpty(noPtsReason);

            int eventLevels = 0;
            void Handler(CombatUnitState u, int gained)
            {
                if (u == unit) eventLevels += gained;
            }
            ExperienceSystem.OnUnitLeveledUp += Handler;
            unit.AutoLevelUpEnabled = false;
            try
            {
                int twoLevelXp = ExperienceSystem.XpForNextLevel(1) + ExperienceSystem.XpForNextLevel(2);
                var (gained, _, _) = ExperienceSystem.AwardExperience(unit, twoLevelXp, 50);
                Assert.GreaterOrEqual(gained, 2);
                Assert.AreEqual(gained, eventLevels);
                Assert.AreEqual(gained * ExperienceSystem.AttributePointsPerLevel, unit.UnspentAttributePoints);
            }
            finally
            {
                ExperienceSystem.OnUnitLeveledUp -= Handler;
            }

            int atkBefore = unit.EffectiveAtk;
            int magBefore = unit.EffectiveMag;
            int mpBefore = unit.MaxMp;
            int hpBefore = unit.MaxHp;
            int defBefore = unit.EffectiveDef;
            int spdBefore = unit.EffectiveSpeed;
            float critBefore = unit.BonusCritChance;
            float carryBefore = unit.MaxCarryWeightBonus;

            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(unit, CoreAttributeType.Strength, out _));
            Assert.Greater(unit.EffectiveAtk, atkBefore);
            Assert.Greater(unit.MaxCarryWeightBonus, carryBefore);

            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(unit, CoreAttributeType.Intelligence, out _));
            Assert.Greater(unit.EffectiveMag, magBefore);
            Assert.Greater(unit.MaxMp, mpBefore);

            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(unit, CoreAttributeType.Stamina, out _));
            Assert.Greater(unit.MaxHp, hpBefore);
            Assert.Greater(unit.EffectiveDef, defBefore);

            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(unit, CoreAttributeType.Dexterity, out _));
            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(unit, CoreAttributeType.Dexterity, out _));
            Assert.Greater(unit.EffectiveSpeed, spdBefore);
            Assert.Greater(unit.BonusCritChance, critBefore);

            // Sync FFXI & Resistances
            unit.Resistances.Fire = 50;
            unit.Resistances.Poison = 80;
            var ffxi = new FFXICombatant();
            ffxi.SyncFromCombatUnit(unit);
            Assert.AreEqual(95 + 4, ffxi.Dex);
            Assert.AreEqual(90 + 2, ffxi.Vit);
            Assert.AreEqual(90 + 1, ffxi.Mnd);
            Assert.AreEqual(180 + 3, ffxi.MagicAttackBonus);
            Assert.AreEqual(50, ffxi.Resistances.GetResistance(ElementType.Fire));
            Assert.AreEqual(80, ffxi.Resistances.GetResistanceForStatus(StatusEffectType.Poison));

            // Elemental resistance mitigates FFXI magic damage
            var arena = new RealTimeTacticalCombatEngine(new System.Random(42));
            var caster = new FFXICombatant { UnitId = "c", Name = "Mage", IsPlayerTeam = false, Int = 110, MagicAttackBonus = 200, CurrentMp = 500, MaxMp = 500, PositionX = 0f, PositionZ = 0f };
            var targetNoRes = new FFXICombatant { UnitId = "t0", Name = "T0", IsPlayerTeam = true, MaxHp = 5000, CurrentHp = 5000, Int = 90, PositionX = 3f, PositionZ = 0f };
            var targetRes50 = new FFXICombatant { UnitId = "t50", Name = "T50", IsPlayerTeam = true, MaxHp = 5000, CurrentHp = 5000, Int = 90, PositionX = 3f, PositionZ = 0f, Resistances = new ElementalResistanceProfile { Fire = 50 } };
            arena.AddCombatant(caster);
            arena.AddCombatant(targetNoRes);
            arena.AddCombatant(targetRes50);

            int dmg0 = arena.CastElementalMagic("c", "t0", ElementType.Fire, 300, 20);
            int dmg50 = arena.CastElementalMagic("c", "t50", ElementType.Fire, 300, 20);
            Assert.Greater(dmg0, 0);
            Assert.Less(dmg50, dmg0);

            // TacticalCombatEngine elemental resistance + Poison DoT mitigation + PvP clone
            var tacGrid = new WorldGrid3D(101, PlanetBiome.Temperate);
            var tacEngine = new TacticalCombatEngine(tacGrid, new System.Random(7));
            var tacCaster = new CombatUnitState
            {
                UnitId = "tc", Name = "Mage", IsPlayerTeam = true, ActiveJob = JobType.BioMage,
                BaseMag = 30, Position = new TileCoord(0, 0), CurrentMp = 100
            };
            tacCaster.UnlockedSkillIds.Add("skill_flare_burst");
            var tacTarget0 = new CombatUnitState
            {
                UnitId = "tt0", Name = "E0", IsPlayerTeam = false, BaseMaxHp = 500, CurrentHp = 500,
                Position = new TileCoord(2, 0)
            };
            var tacTargetRes = new CombatUnitState
            {
                UnitId = "tt50", Name = "E50", IsPlayerTeam = false, BaseMaxHp = 500, CurrentHp = 500,
                Position = new TileCoord(-2, 0),
                Resistances = new ElementalResistanceProfile { Fire = 50, Poison = 100 }
            };
            tacEngine.StartEncounter(new[] { tacCaster, tacTarget0, tacTargetRes });
            tacCaster.ChargeTime = 100f;
            var rep0 = tacEngine.ExecuteSkill(tacCaster, "skill_flare_burst", new TileCoord(2, 0), out string r0);
            Assert.IsTrue(rep0.Count > 0, r0);
            tacCaster.SkillCooldowns.Clear();
            tacCaster.ChargeTime = 100f;
            var rep50 = tacEngine.ExecuteSkill(tacCaster, "skill_flare_burst", new TileCoord(-2, 0), out string r50);
            Assert.IsTrue(rep50.Count > 0, r50);
            Assert.Less(rep50[0].FinalAmount, rep0[0].FinalAmount);

            tacTargetRes.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 5f, TickTimer = 1.9f });
            int hpBeforePoison = tacTargetRes.CurrentHp;
            tacEngine.Tick(0.2f);
            Assert.AreEqual(hpBeforePoison, tacTargetRes.CurrentHp);

            var cloned = PvPSystem.CloneUnitForArena(unit, "pvp_1", true, false);
            Assert.AreEqual(unit.Strength, cloned.Strength);
            Assert.AreEqual(unit.Intelligence, cloned.Intelligence);
            Assert.AreEqual(unit.Dexterity, cloned.Dexterity);
            Assert.AreEqual(unit.Stamina, cloned.Stamina);
            Assert.AreEqual(unit.Resistances.Fire, cloned.Resistances.Fire);

            // Regressão Challenger 1: BarracksAndFleetSystem.CreateEqualBaseTroop mantém 100 + 20 = 120 JP após AwardExperience(10, 20)
            var troop = BarracksAndFleetSystem.CreateEqualBaseTroop(new TroopProductionOrder
            {
                OrderId = "m1_troop_order",
                Kind = TroopOriginKind.BiologicalClone,
                UnitName = "Recruta M1"
            }, 1);
            Assert.AreEqual(100, troop.JobPoints);
            ExperienceSystem.AwardExperience(troop, 10, 20);
            Assert.AreEqual(120, troop.JobPoints);
            Assert.AreEqual(120, troop.GetOrCreateJobProgress(JobType.Colonist).AvailableJp);

            // Também preserva JobPoints iniciais em unidade com JobProgress vazio
            var manualUnit = new CombatUnitState
            {
                UnitId = "m1_manual_jp",
                Name = "Manual",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                JobPoints = 100
            };
            ExperienceSystem.AwardExperience(manualUnit, 10, 20);
            Assert.AreEqual(120, manualUnit.JobPoints);

            // Unidade unseeded padrão (JobPoints = 120) preservada ao alternar Colonist -> Vanguard -> Colonist
            var unseededSwitchUnit = new CombatUnitState
            {
                UnitId = "m1_unseeded_switch",
                Name = "Unseeded Switch",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist
            };
            Assert.AreEqual(120, unseededSwitchUnit.JobPoints);
            Assert.AreEqual(0, unseededSwitchUnit.JobProgress.Count);
            Assert.IsTrue(ExperienceSystem.SwitchJob(unseededSwitchUnit, JobType.Vanguard, out _));
            Assert.AreEqual(0, unseededSwitchUnit.JobPoints);
            Assert.IsTrue(ExperienceSystem.SwitchJob(unseededSwitchUnit, JobType.Colonist, out _));
            Assert.AreEqual(120, unseededSwitchUnit.JobPoints);

            // Starter squad em GameSession: AvailableJp == TotalJpEarned (120 / 150) e lifetime do evento Dispose()
            var tempSession = new GameSession(8181);
            var starterHeroProg = tempSession.PlayerSquad[0].GetOrCreateJobProgress(JobType.Colonist);
            var starterAllyProg = tempSession.PlayerSquad[1].GetOrCreateJobProgress(JobType.BioMage);
            Assert.AreEqual(120, starterHeroProg.TotalJpEarned);
            Assert.AreEqual(120, starterHeroProg.AvailableJp);
            Assert.AreEqual(150, starterAllyProg.TotalJpEarned);
            Assert.AreEqual(150, starterAllyProg.AvailableJp);

            int disposedSessionEvents = 0;
            tempSession.OnUnitLeveledUp += (_, __) => disposedSessionEvents++;
            var tempLeader = tempSession.PlayerSquad[0];
            tempSession.Dispose();
            ExperienceSystem.AwardExperience(tempLeader, ExperienceSystem.XpForNextLevel(tempLeader.Level), 10);
            Assert.AreEqual(0, disposedSessionEvents);

            // RestoreCoreState(null, ...) preserva idempotência de BindClockEvents (HandleNewDay dispara 1x por dia)
            var clockSession = new GameSession(8282);
            try
            {
                int dayTriggers = 0;
                clockSession.OnLogAdded += msg =>
                {
                    if (msg.Contains("Energia restaurada"))
                        dayTriggers++;
                };

                for (int r = 0; r < 3; r++)
                {
                    clockSession.RestoreCoreState(
                        null,
                        clockSession.Inventory,
                        clockSession.Livestock,
                        clockSession.Upgrades,
                        clockSession.Galaxy,
                        clockSession.Trade,
                        new List<CombatUnitState>(clockSession.PlayerSquad),
                        null,
                        clockSession.Stamina);
                }

                clockSession.Stamina = 15;
                clockSession.SleepAndAdvanceDay();
                Assert.AreEqual(1, dayTriggers);
                Assert.AreEqual(100, clockSession.Stamina);

                clockSession.Clock.Hour = 23;
                clockSession.Clock.AdvanceHours(1);
                Assert.AreEqual(2, dayTriggers);
            }
            finally
            {
                clockSession.Dispose();
            }
        }

        [Test]
        public void F2_SkillTree_Prerequisites_RequiredLevel_RankUpgrade_AndWhiteMockResolver()
        {
            Assert.GreaterOrEqual(SkillTreeSystem.AllNodes.Count, 102);
            var uniqueIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var node in SkillTreeSystem.AllNodes)
                Assert.IsTrue(uniqueIds.Add(node.SkillId), $"Nó duplicado na SkillTree: {node.SkillId}");

            var whiteMockTex = Resources.Load<Texture2D>(SkillTreeSystem.DefaultWhiteMockPath);
            Assert.IsNotNull(whiteMockTex, "skill_mock_white.png deve existir em Resources/Textures/UI/Mocks/");

            var unit = new CombatUnitState
            {
                UnitId = "m1_mage",
                Name = "Tree Tester",
                IsPlayerTeam = true,
                ActiveJob = JobType.VoidChronomancer,
                SecondaryJob = JobType.BioMage,
                ArcanaClassId = "oraculo_quantico",
                Level = 1
            };
            ExperienceSystem.GrantJobPoints(unit, JobType.Colonist, 400);
            ExperienceSystem.GrantJobPoints(unit, JobType.BioMage, 500);
            ExperienceSystem.GrantJobPoints(unit, JobType.StarRanger, 400);
            ExperienceSystem.GrantJobPoints(unit, JobType.VoidChronomancer, 1000);

            var nodes = SkillTreeSystem.GetNodesForUnit(unit);
            Assert.IsNotEmpty(nodes);
            foreach (var n in nodes)
            {
                string resolvedPath = SkillTreeSystem.ResolveThumbnailResourcePath(n.SkillId);
                Assert.IsFalse(string.IsNullOrEmpty(resolvedPath));
            }
            // Fallback seguro para white mock quando o recurso não existe no predicado
            Assert.AreEqual(SkillTreeSystem.DefaultWhiteMockPath,
                SkillTreeSystem.ResolveThumbnailResourcePath("ora_chrono_dart", _ => false));

            // CanUnlockOrUpgrade e GetTooltipData são somente leitura e NÃO mutam unit.JobProgress
            var readOnlyUnit = new CombatUnitState
            {
                UnitId = "m1_ro",
                Name = "ReadOnly",
                IsPlayerTeam = true,
                ActiveJob = JobType.VoidChronomancer,
                ArcanaClassId = "oraculo_quantico",
                Level = 1,
                JobPoints = 0
            };
            Assert.AreEqual(0, readOnlyUnit.JobProgress.Count);
            SkillTreeSystem.CanUnlockOrUpgrade(readOnlyUnit, "ora_chrono_dart", GameLanguage.BR, out _);
            SkillTreeSystem.CanUnlockOrUpgrade(readOnlyUnit, "skill_basic_strike", GameLanguage.EN, out _);
            SkillTreeSystem.GetTooltipData(readOnlyUnit, "ora_chrono_dart", GameLanguage.EN);
            Assert.AreEqual(0, readOnlyUnit.JobProgress.Count, "CanUnlockOrUpgrade/GetTooltipData não devem mutar JobProgress.");

            // Pré-requisito faltando (ora_time_dilation requer ora_chrono_dart + Level 2)
            Assert.IsFalse(SkillTreeSystem.CanUnlockOrUpgrade(unit, "ora_time_dilation", GameLanguage.BR, out string lockReason));
            Assert.IsNotEmpty(lockReason);

            // Desbloqueia raiz ora_chrono_dart (Level 1, sem pré-req)
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(unit, "ora_chrono_dart", GameLanguage.BR, out _));
            Assert.AreEqual(1, SkillTreeSystem.GetRank(unit, "ora_chrono_dart"));
            Assert.IsTrue(unit.UnlockedSkillIds.Contains("ora_chrono_dart"));

            // Ainda bloqueado por RequiredLevel = 15 (curva progressiva Lv. 1 -> 5 -> 15 -> 25 -> 45 -> 68 -> 90)
            Assert.IsFalse(SkillTreeSystem.TryUnlockOrUpgrade(unit, "ora_time_dilation", GameLanguage.EN, out string lvReason));
            Assert.IsTrue(lvReason.Contains("15"));

            // Sobe para Level 15 e desbloqueia ora_time_dilation
            unit.Level = 15;
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(unit, "ora_time_dilation", GameLanguage.EN, out _));
            Assert.AreEqual(1, SkillTreeSystem.GetRank(unit, "ora_time_dilation"));

            // Aprimora até MaxRank (5) e verifica bloqueio além do máximo
            for (int r = 2; r <= 5; r++)
            {
                Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(unit, "ora_chrono_dart", GameLanguage.BR, out _));
                Assert.AreEqual(r, SkillTreeSystem.GetRank(unit, "ora_chrono_dart"));
            }
            Assert.IsFalse(SkillTreeSystem.TryUnlockOrUpgrade(unit, "ora_chrono_dart", GameLanguage.BR, out _));
            Assert.Greater(SkillTreeSystem.GetRankPowerMultiplier(5), SkillTreeSystem.GetRankPowerMultiplier(1));

            // Tooltip bilíngue e fallback para white mock quando o predicado retornar false
            var tipPt = SkillTreeSystem.GetTooltipData(unit, "ora_chrono_dart", GameLanguage.BR);
            var tipEn = SkillTreeSystem.GetTooltipData(unit, "ora_chrono_dart", GameLanguage.EN);
            var tipMock = SkillTreeSystem.GetTooltipData(unit, "ora_chrono_dart", GameLanguage.BR, _ => false);
            Assert.IsTrue(tipMock.IsUsingWhiteMock);
            Assert.AreEqual(SkillTreeSystem.DefaultWhiteMockPath, tipMock.ThumbnailResourcePath);
            Assert.AreNotEqual(tipPt.Title, tipEn.Title);

            // Rank scaling real em exploração (CastExplorationHealSkill)
            var healSession = new GameSession(2025);
            var caster = healSession.PlayerSquad[0];
            caster.CurrentHp = 10;
            caster.CurrentMp = 200;
            ExperienceSystem.GrantJobPoints(caster, JobType.Colonist, 500);
            caster.Level = Math.Max(caster.Level, 5); // Bio-Heal exige Nível 5 na árvore (SkillTreeSystem)
            Assert.IsTrue(healSession.UnlockOrUpgradeUnitSkill(caster.UnitId, "skill_first_aid").Ok); // Rank 1
            int beforeRank1 = caster.CurrentHp;
            Assert.IsTrue(healSession.CastExplorationHealSkill(caster.UnitId, caster.UnitId, "skill_first_aid").Ok);
            int healRank1 = caster.CurrentHp - beforeRank1;

            while (caster.GetSkillRank("skill_first_aid") < 5)
                Assert.IsTrue(healSession.UnlockOrUpgradeUnitSkill(caster.UnitId, "skill_first_aid").Ok);
            caster.CurrentHp = 10;
            int beforeRank5 = caster.CurrentHp;
            Assert.IsTrue(healSession.CastExplorationHealSkill(caster.UnitId, caster.UnitId, "skill_first_aid").Ok);
            int healRank5 = caster.CurrentHp - beforeRank5;
            Assert.Greater(healRank5, healRank1);
        }

        [Test]
        public void F3_GridInventory_10x8Placement_Collision_Move_WeightAndSpaceRejection_AndBackwardCompat()
        {
            Assert.AreEqual(10, InventorySystem.GridColumns);
            Assert.AreEqual(8, InventorySystem.GridRows);

            var itemMockTex = Resources.Load<Texture2D>(ItemDefinition.DefaultWhiteMockPath);
            Assert.IsNotNull(itemMockTex, "item_mock_white.png deve existir em Resources/Textures/UI/Mocks/");

            var swordDef = ItemCatalog.Get("eq_sword_iron");
            Assert.Greater(swordDef.Weight, 0f);
            Assert.AreEqual(1, swordDef.GridWidth);
            Assert.AreEqual(1, swordDef.GridHeight); // Regra oficial 10x8: arma de 1 mão = 1x1 (ItemCatalog.Add)
            Assert.GreaterOrEqual(swordDef.GemSlots, 1);
            // A espada ganhou ícone real (2ca04e7): o caminho aponta para ele e a textura existe.
            Assert.AreEqual("Textures/UI/Items/eq_sword_iron", swordDef.GetThumbnailResourcePath());
            Assert.IsNotNull(Resources.Load<Texture2D>(swordDef.GetThumbnailResourcePath()));

            var potFury = ItemCatalog.Get("pot_fury_t1");
            Assert.AreEqual("Textures/UI/Items/pot_fury_t1", potFury.GetThumbnailResourcePath()); // ícone real em Items/
            Assert.IsNotNull(Resources.Load<Texture2D>(potFury.GetThumbnailResourcePath()));

            var inv = new InventorySystem { PreferredLanguage = GameLanguage.BR };
            Assert.IsTrue(inv.TryAddItemWithReason("eq_exoarmor", 1, out var r1)); // 2x3, weight 10
            Assert.AreEqual(InventoryRejectReason.None, r1);
            Assert.IsTrue(inv.TryAddItemWithReason("pot_heal", 3, out _));        // 1x1, weight 0.6
            Assert.AreEqual(10.6f, inv.CurrentWeight, 0.01f);
            Assert.AreEqual(7, inv.UsedGridCells); // 2*3 + 1*1
            Assert.AreEqual(3, inv.GetCount("pot_heal"));

            // Colisão & bordas
            Assert.IsFalse(inv.CanPlaceAt("eq_exoarmor", 0, 0)); // ocupado
            Assert.IsFalse(inv.CanPlaceAt("eq_exoarmor", 9, 0)); // fora da largura 10
            Assert.IsFalse(inv.CanPlaceAt("eq_exoarmor", 0, 6)); // fora da altura 8
            Assert.IsTrue(inv.CanPlaceAt("eq_exoarmor", 5, 2));

            // Mover peça
            string armorPlacementId = inv.GridPlacements[0].PlacementId;
            Assert.IsFalse(inv.TryMovePlacement(armorPlacementId, 2, 0)); // colide com pot_heal em (2,0)
            Assert.IsTrue(inv.TryMovePlacement(armorPlacementId, 5, 2));
            Assert.IsTrue(inv.CanPlaceAt("eq_exoarmor", 0, 0));

            // Rejeição por peso + fala bilíngue PT/EN
            var overweightEvents = new List<(InventoryRejectReason reason, string msg)>();
            inv.OnInventoryCapacityExceeded += (reason, msg) => overweightEvents.Add((reason, msg));

            inv.MaxWeight = 12f;
            Assert.IsFalse(inv.TryAddItemWithReason("eq_exoarmor", 1, out var rWeight)); // +10 > 12
            Assert.AreEqual(InventoryRejectReason.WeightExceeded, rWeight);
            Assert.AreEqual(1, overweightEvents.Count);
            Assert.AreEqual("Não consigo carregar mais", overweightEvents[0].msg);

            inv.PreferredLanguage = GameLanguage.EN;
            Assert.IsFalse(inv.TryAddItemWithReason("eq_exoarmor", 1, out _));
            Assert.AreEqual("I can't carry any more", overweightEvents[1].msg);

            // Rejeição por espaço na grade 10x8 (40 braçadeiras 2x1 MaxStack=1 preenchem 80/80 células)
            var fullInv = new InventorySystem { MaxSlots = 120, MaxWeight = 5000f, PreferredLanguage = GameLanguage.BR };
            for (int i = 0; i < 40; i++)
            {
                Assert.IsTrue(fullInv.AddItem("eq_forearm_bracer", 1), $"Falha ao preencher slot 2x1 #{i}/40");
            }
            Assert.AreEqual(80, fullInv.UsedGridCells);
            bool overloadedSpaceFired = false;
            fullInv.OnInventoryCapacityExceeded += (r, msg) =>
            {
                if (r == InventoryRejectReason.GridFull && msg == "Não consigo carregar mais")
                    overloadedSpaceFired = true;
            };
            Assert.IsFalse(fullInv.TryAddItemWithReason("pot_heal", 1, out var rFull));
            Assert.AreEqual(InventoryRejectReason.GridFull, rFull);
            Assert.IsTrue(overloadedSpaceFired);

            // Swap de equipamento próximo ao limite de peso não falha falsamente + RemovePlacement exato
            var swapInv = new InventorySystem { MaxWeight = 10.5f };
            Assert.IsTrue(swapInv.AddItem("eq_sword_iron", 1));   // 4.5f
            Assert.IsTrue(swapInv.AddItem("eq_plasmablade", 1));  // 5.0f -> total 9.5f <= 10.5f
            var swapUnit = new CombatUnitState { UnitId = "swap_u", Name = "Swapper", IsPlayerTeam = true };
            Assert.IsTrue(EquipmentManager.EquipItem(swapUnit, "eq_sword_iron", swapInv, out _));
            Assert.IsTrue(EquipmentManager.EquipItem(swapUnit, "eq_plasmablade", swapInv, out string swapMsg), swapMsg);
            Assert.AreEqual("eq_plasmablade", swapUnit.EquippedWeaponId);
            Assert.AreEqual(1, swapInv.GetCount("eq_sword_iron"));

            var multiStackInv = new InventorySystem();
            Assert.IsTrue(multiStackInv.AddItem("pot_heal", 99));
            Assert.IsTrue(multiStackInv.AddItem("pot_heal", 15));
            string firstPlacementId = multiStackInv.GridPlacements[0].PlacementId;
            Assert.IsTrue(multiStackInv.RemovePlacement(firstPlacementId));
            Assert.AreEqual(15, multiStackInv.GetCount("pot_heal"));

            // Silo upgrade preserva MaxSlots >= 48
            var siloUpgrades = new BaseUpgradeManager();
            var siloInv = new InventorySystem { Gold = 5000 };
            siloInv.AddItem("res_metals", 50);
            siloInv.AddItem("res_organic", 50);
            siloInv.AddItem("res_minerals", 50);
            Assert.IsTrue(siloUpgrades.TryUpgrade(BaseModuleType.Silo, siloInv, null, out _));
            Assert.GreaterOrEqual(siloInv.MaxSlots, 48);

            // Round-trip JsonUtility preserva atributos, skill ranks e GridPlacements
            var session = new GameSession(9191);
            var hero = session.PlayerSquad[0];
            hero.AutoLevelUpEnabled = false;
            ExperienceSystem.AwardExperience(hero, ExperienceSystem.XpForNextLevel(hero.Level), 100);
            session.SpendHeroAttributePoint(hero.UnitId, CoreAttributeType.Strength);
            hero.Resistances.Cosmic = 35;
            session.UnlockOrUpgradeUnitSkill(hero.UnitId, "skill_first_aid");

            string tempDir = Path.Combine(Path.GetTempPath(), "pd_m1_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(tempDir);
                string json = repo.SerializeToJson(session);

                var restored = new GameSession(9191);
                repo.DeserializeFromJson(restored, json);
                Assert.AreEqual(hero.Strength, restored.PlayerSquad[0].Strength);
                Assert.AreEqual(hero.UnspentAttributePoints, restored.PlayerSquad[0].UnspentAttributePoints);
                Assert.AreEqual(35, restored.PlayerSquad[0].Resistances.Cosmic);
                Assert.AreEqual(hero.GetSkillRank("skill_first_aid"), restored.PlayerSquad[0].GetSkillRank("skill_first_aid"));
                Assert.AreEqual(session.Inventory.GridPlacements.Count, restored.Inventory.GridPlacements.Count);
                Assert.AreEqual(session.Inventory.CurrentWeight, restored.Inventory.CurrentWeight, 0.01f);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void F4_VoiceLineService_LoadsOfflineBilingualClips_AndRespectsSfxVolume()
        {
            var ptClip = Resources.Load<AudioClip>("Audio/Voices/voice_overweight_pt");
            var enClip = Resources.Load<AudioClip>("Audio/Voices/voice_overweight_en");
            Assert.IsNotNull(ptClip, "voice_overweight_pt.wav deve carregar de Resources/Audio/Voices/");
            Assert.IsNotNull(enClip, "voice_overweight_en.wav deve carregar de Resources/Audio/Voices/");
            Assert.Greater(ptClip.length, 0.1f);
            Assert.Greater(enClip.length, 0.1f);

            var ptImporter = AssetImporter.GetAtPath("Assets/Resources/Audio/Voices/voice_overweight_pt.wav") as AudioImporter;
            var enImporter = AssetImporter.GetAtPath("Assets/Resources/Audio/Voices/voice_overweight_en.wav") as AudioImporter;
            Assert.IsNotNull(ptImporter);
            Assert.IsNotNull(enImporter);
            Assert.IsTrue(ptImporter.forceToMono);
            Assert.IsTrue(enImporter.forceToMono);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, ptImporter.defaultSampleSettings.loadType);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, enImporter.defaultSampleSettings.loadType);

            float prevSfx = PlayerPrefs.GetFloat("PD_Set_SfxVol", 0.90f);
            var go = new GameObject("M1VoiceTestGo");
            try
            {
                GameSettingsManager.SetSfxVolume(0.45f);
                var voice = go.AddComponent<VoiceLineService>();

                // Mesmo em EditMode (sem Awake) e usando sobrecarga de 1 argumento, SfxVolume sincroniza com PD_Set_SfxVol
                string ptSource = null;
                bool ptOk = false;
                voice.OnVoiceLineTriggered += (lang, key, txt) => { if (lang == GameLanguage.BR && key == "voice_overweight_pt") ptSource = txt; };
                voice.PlayLocalizedOverweightLine(GameLanguage.BR);
                Assert.AreEqual("voice_overweight_pt", voice.LastPlayedResourceKey);
                Assert.AreEqual("Não consigo carregar mais", voice.LastPlayedText);
                Assert.AreEqual(ptClip, voice.LastLoadedClip);
                Assert.AreEqual(0.45f, voice.LastAppliedVolume, 0.01f);

                ptSource = null;
                voice.PlayLocalizedOverweightLine(GameLanguage.BR, GameSettingsManager.SfxVolume, (ok, src) =>
                {
                    ptOk = ok;
                    ptSource = src;
                });
                Assert.IsTrue(ptOk);
                Assert.AreEqual("Resources", ptSource);

                string enSource = null;
                bool enOk = false;
                voice.PlayLocalizedOverweightLine(GameLanguage.EN, 0.75f, (ok, src) =>
                {
                    enOk = ok;
                    enSource = src;
                });
                Assert.IsTrue(enOk);
                Assert.AreEqual("Resources", enSource);
                Assert.AreEqual("voice_overweight_en", voice.LastPlayedResourceKey);
                Assert.AreEqual("I can't carry any more", voice.LastPlayedText);
                Assert.AreEqual(enClip, voice.LastLoadedClip);
                Assert.AreEqual(0.75f, voice.LastAppliedVolume, 0.01f);

                // GameSession.OnInventoryOverloaded dispara quando o inventário da sessão excede o peso
                var overSession = new GameSession(4444);
                overSession.SetLanguage(GameLanguage.EN);
                overSession.Inventory.MaxWeight = 1f;
                string firedMsg = null;
                GameLanguage firedLang = GameLanguage.BR;
                overSession.OnInventoryOverloaded += (r, msg, l) => { firedMsg = msg; firedLang = l; };
                Assert.IsFalse(overSession.Inventory.AddItem("eq_exoarmor", 1));
                Assert.AreEqual("I can't carry any more", firedMsg);
                Assert.AreEqual(GameLanguage.EN, firedLang);
            }
            finally
            {
                GameSettingsManager.SetSfxVolume(prevSfx);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void F5_CheckpointOnlySave_RefusesOutsideDisc_SavesAtAnuSocket_AndDeathRespawnRevertsUnsavedState()
        {
            var session = new GameSession(5050);
            session.SetLanguage(GameLanguage.BR);
            Assert.AreEqual("planet_terra_verde", session.ActivePlanet.PlanetId);

            // Fora do disco (spawn 0,0 vs Socket_Checkpoint_Anu 6.5, 4.5) -> deve recusar
            Assert.IsFalse(session.TrySaveAtCheckpoint(out string errOut, out bool savedOut));
            Assert.IsFalse(savedOut);
            Assert.IsNotEmpty(errOut);

            // Caminha até Socket_Checkpoint_Anu (6.5, 4.5) e salva com Gold = 777
            session.HeroWorldX = 6.5f;
            session.HeroWorldZ = 4.5f;
            session.Inventory.Gold = 777;
            Assert.IsTrue(session.TrySaveAtCheckpoint(out string bannerPt, out bool savedAtDisc));
            Assert.IsTrue(savedAtDisc);
            Assert.IsTrue(bannerPt.Contains("PONTO DE CONTROLE SALVO"));

            session.SetLanguage(GameLanguage.EN);
            Assert.IsTrue(session.TrySaveAtCheckpoint(out string bannerEn, out bool savedEn));
            Assert.IsTrue(savedEn);
            Assert.IsTrue(bannerEn.Contains("CHECK POINT SAVED"));

            // 1. Morte em Combate Tático -> reverte estado não salvo e retorna a (6.5, 4.5)
            session.HeroWorldX = 15f;
            session.HeroWorldZ = 15f;
            session.Inventory.Gold = 9999;
            session.StartTacticalSkirmish();
            Assert.IsFalse(session.TrySaveAtCheckpoint(out _, out bool savedMidCombat));
            Assert.IsFalse(savedMidCombat);

            foreach (var u in session.PlayerSquad)
            {
                u.CurrentHp = 0;
                u.IsDowned = true;
                u.IsPermanentlyDead = true;
            }
            session.Tick(0.1f);
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.AreEqual(6.5f, session.HeroWorldX, 0.05f);
            Assert.AreEqual(4.5f, session.HeroWorldZ, 0.05f);
            Assert.AreEqual(777, session.Inventory.Gold);
            Assert.IsTrue(session.PlayerSquad[0].IsAlive);

            // 2. Morte na Arena Livre 360° -> reverte estado não salvo e sai da arena
            session.Inventory.Gold = 5555;
            Assert.IsTrue(session.StartFreeRoamArenaEncounter(1).Ok);
            foreach (var c in session.ArenaCombat.Combatants)
            {
                if (c.IsPlayerTeam)
                {
                    c.CurrentHp = 0;
                    c.IsDowned = true;
                    c.IsPermanentlyDead = true;
                }
            }
            session.Tick(0.1f);
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.IsNull(session.ArenaCombat);
            Assert.AreEqual(6.5f, session.HeroWorldX, 0.05f);
            Assert.AreEqual(4.5f, session.HeroWorldZ, 0.05f);
            Assert.AreEqual(777, session.Inventory.Gold);

            // 3. Morte na Exploração (HP <= 0) -> retorna ao checkpoint salvo e revive herói
            session.HeroWorldX = 12f;
            session.HeroWorldZ = 12f;
            session.Inventory.Gold = 4444;
            session.PlayerSquad[0].CurrentHp = 0;
            session.Tick(0.1f);
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.AreEqual(6.5f, session.HeroWorldX, 0.05f);
            Assert.AreEqual(4.5f, session.HeroWorldZ, 0.05f);
            Assert.AreEqual(777, session.Inventory.Gold);
            Assert.IsTrue(session.PlayerSquad[0].IsAlive);

            // 4. Persistência em disco CHK1: salvar, recarregar em nova GameSession, validar tamper/wrong-account, morrer e renascer no checkpoint + timezone planetário
            string tempDir = Path.Combine(Path.GetTempPath(), "pd_chk_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(tempDir);
                var diskSession = new GameSession(5051);
                diskSession.ConfigureSaveRepository(repo);
                diskSession.PlayerSquad[0].AutoLevelUpEnabled = false;
                ExperienceSystem.AwardExperience(diskSession.PlayerSquad[0], ExperienceSystem.XpForNextLevel(diskSession.PlayerSquad[0].Level), 10);
                diskSession.SpendHeroAttributePoint(diskSession.PlayerSquad[0].UnitId, CoreAttributeType.Strength);
                int expectedStr = diskSession.PlayerSquad[0].Strength;
                int expectedUnspent = diskSession.PlayerSquad[0].UnspentAttributePoints;

                diskSession.HeroWorldX = 6.5f;
                diskSession.HeroWorldZ = 4.5f;
                diskSession.Inventory.Gold = 888;
                Assert.IsTrue(diskSession.TrySaveAtCheckpoint(out _, out bool diskSaved));
                Assert.IsTrue(diskSaved);
                string chkFile = Path.Combine(tempDir, diskSession.ActiveCheckpointSlot + ".json");
                Assert.IsTrue(File.Exists(chkFile));
                string chkRaw = File.ReadAllText(chkFile);
                Assert.IsTrue(chkRaw.StartsWith("CHK1:", StringComparison.Ordinal));

                // Carrega em uma sessão BRAND-NEW do disco via LocalJsonSaveRepository.Load
                var freshSession = new GameSession(5051);
                freshSession.ConfigureSaveRepository(repo);
                Assert.IsTrue(repo.Load(freshSession, freshSession.ActiveCheckpointSlot));
                Assert.AreEqual(888, freshSession.Inventory.Gold);
                Assert.AreEqual(expectedStr, freshSession.PlayerSquad[0].Strength);
                Assert.AreEqual(expectedUnspent, freshSession.PlayerSquad[0].UnspentAttributePoints);
                Assert.AreEqual(6.5f, freshSession.HeroWorldX, 0.05f);
                Assert.AreEqual(4.5f, freshSession.HeroWorldZ, 0.05f);
                Assert.AreEqual("disc_terra_verde_anu", freshSession.CheckpointVault.LastActivatedDiscId);
                Assert.GreaterOrEqual(freshSession.CheckpointVault.MonotonicSaveVersion, 1);

                // Conta errada retorna false de forma limpa
                var wrongAccSession = new GameSession(5051) { ActiveAccountId = "WRONG_ACCOUNT" };
                wrongAccSession.Inventory.Gold = 321;
                Assert.IsFalse(repo.Load(wrongAccSession, wrongAccSession.ActiveCheckpointSlot));
                Assert.AreEqual(321, wrongAccSession.Inventory.Gold);

                // Envelope CHK1 adulterado retorna false de forma limpa
                string tamperedSlot = "tampered_chk_slot";
                File.WriteAllText(Path.Combine(tempDir, tamperedSlot + ".json"), chkRaw.Substring(0, chkRaw.Length - 4) + "0000");
                var tamperSession = new GameSession(5051);
                Assert.IsFalse(repo.Load(tamperSession, tamperedSlot));

                // Morrer na freshSession após carregar do disco ainda renasce no checkpoint hidratado
                freshSession.Inventory.Gold = 12345;
                freshSession.HeroWorldX = 20f;
                freshSession.HeroWorldZ = 20f;
                freshSession.PlayerSquad[0].CurrentHp = 0;
                freshSession.Tick(0.1f);
                Assert.AreEqual(GameModeState.FarmAndExplore, freshSession.CurrentMode);
                Assert.AreEqual(6.5f, freshSession.HeroWorldX, 0.05f);
                Assert.AreEqual(4.5f, freshSession.HeroWorldZ, 0.05f);
                Assert.AreEqual(888, freshSession.Inventory.Gold);
                Assert.IsTrue(freshSession.PlayerSquad[0].IsAlive);

                // RestoreCoreState aplica fuso horário do planeta restaurado (planet_oceania = +4h)
                var oceaniaSession = new GameSession(5052);
                oceaniaSession.ConfigureSaveRepository(repo);
                oceaniaSession.ActiveCheckpointSlot = "checkpoint_oceania";
                Assert.IsTrue(oceaniaSession.Galaxy.TravelTo(
                    "planet_oceania",
                    oceaniaSession.Upgrades.WarpDockLevel,
                    oceaniaSession.Upgrades.PlanetaryShieldLevel,
                    mainHeroLevel: 12,
                    out string travelReason), travelReason);
                oceaniaSession.HeroWorldX = 8f;
                oceaniaSession.HeroWorldZ = -6f;
                Assert.IsTrue(oceaniaSession.TrySaveAtCheckpoint(out _, out bool oceaniaSaved));
                Assert.IsTrue(oceaniaSaved);

                var reloadedOceania = new GameSession(5052);
                Assert.IsTrue(repo.Load(reloadedOceania, "checkpoint_oceania"));
                Assert.AreEqual("planet_oceania", reloadedOceania.ActivePlanet.PlanetId);
                Assert.AreEqual(4f, reloadedOceania.Clock.PlanetaryTimezoneOffsetHours, 0.01f);
                Assert.AreEqual(8f, reloadedOceania.HeroWorldX, 0.05f);
                Assert.AreEqual(-6f, reloadedOceania.HeroWorldZ, 0.05f);

                // Normalização de ActiveAccountId ("", "   ", null, "DEFAULT_ACC") entre Save e LocalJsonSaveRepository.Load
                string[] accountVariants = { "", "   ", null, "DEFAULT_ACC" };
                for (int i = 0; i < accountVariants.Length; i++)
                {
                    string slot = $"norm_acc_slot_{i}";
                    var normSaveSession = new GameSession(5053)
                    {
                        ActiveAccountId = accountVariants[i],
                        ActiveCheckpointSlot = slot,
                        HeroWorldX = 6.5f,
                        HeroWorldZ = 4.5f
                    };
                    normSaveSession.ConfigureSaveRepository(repo);
                    normSaveSession.Inventory.Gold = 640 + i;
                    Assert.IsTrue(normSaveSession.TrySaveAtCheckpoint(out _, out bool normSaved), $"Falha ao salvar com account[{i}]");
                    Assert.IsTrue(normSaved);

                    for (int j = 0; j < accountVariants.Length; j++)
                    {
                        var normLoadSession = new GameSession(5053)
                        {
                            ActiveAccountId = accountVariants[j]
                        };
                        Assert.IsTrue(
                            repo.Load(normLoadSession, slot),
                            $"Falha ao carregar slot salvo com account[{i}] usando account[{j}]");
                        Assert.AreEqual(640 + i, normLoadSession.Inventory.Gold);
                        Assert.AreEqual("disc_terra_verde_anu", normLoadSession.CheckpointVault.LastActivatedDiscId);
                        Assert.AreEqual(6.5f, normLoadSession.HeroWorldX, 0.05f);
                        Assert.AreEqual(4.5f, normLoadSession.HeroWorldZ, 0.05f);
                    }
                }

                // Envelope CHK1 com HMAC válido mas discId desconhecido -> Load retorna false e NÃO muta session
                var payloadDonor = new GameSession(5054);
                payloadDonor.Inventory.Gold = 9876;
                string repoUnknownDiscJson = repo.SerializeToJson(payloadDonor);
                string repoUnknownDiscEnv = CryptoVault.EncryptAndSignPayload(
                    $"7|disc_unknown_does_not_exist|planet_terra_verde|{repoUnknownDiscJson}",
                    "DEFAULT_ACC");
                string repoUnknownDiscSlot = "unknown_disc_chk_slot";
                repo.WriteCheckpointEnvelope(repoUnknownDiscSlot, repoUnknownDiscEnv);

                var protectedSession = new GameSession(5054)
                {
                    HeroWorldX = 6.5f,
                    HeroWorldZ = 4.5f
                };
                protectedSession.Inventory.Gold = 432;
                Assert.IsTrue(protectedSession.TrySaveAtCheckpoint(out _, out _));
                protectedSession.HeroWorldX = 11f;
                protectedSession.HeroWorldZ = -3f;
                string priorVaultDisc = protectedSession.CheckpointVault.LastActivatedDiscId;
                string priorVaultEnv = protectedSession.CheckpointVault.LastEncryptedCheckpointEnvelope;
                int priorVaultVer = protectedSession.CheckpointVault.MonotonicSaveVersion;

                Assert.IsFalse(repo.Load(protectedSession, repoUnknownDiscSlot));
                Assert.AreEqual(432, protectedSession.Inventory.Gold);
                Assert.AreEqual(11f, protectedSession.HeroWorldX, 0.01f);
                Assert.AreEqual(-3f, protectedSession.HeroWorldZ, 0.01f);
                Assert.AreEqual(priorVaultDisc, protectedSession.CheckpointVault.LastActivatedDiscId);
                Assert.AreEqual(priorVaultEnv, protectedSession.CheckpointVault.LastEncryptedCheckpointEnvelope);
                Assert.AreEqual(priorVaultVer, protectedSession.CheckpointVault.MonotonicSaveVersion);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }

            // 5. Hardening direto de CheckpointDiscSaveSystem.RestoreLoadedCheckpoint & RespawnAtLastCheckpointOnDeath
            var hardVault = new CheckpointDiscSaveSystem();
            Assert.IsTrue(hardVault.TrySaveProgressAtCheckpointDisc(
                "planet_terra_verde",
                new CosmicVec3(6.5f, 0f, 4.5f),
                "{\"gold\":500}",
                "acc_valid",
                out var validDisc,
                out string validEnv,
                out _));
            Assert.AreEqual("disc_terra_verde_anu", validDisc.DiscId);
            string priorDiscId = hardVault.LastActivatedDiscId;
            string priorEnv = hardVault.LastEncryptedCheckpointEnvelope;
            int priorVer = hardVault.MonotonicSaveVersion;

            // Rejeita envelope adulterado, whitespace, conta errada e discId desconhecido sem mutar o estado
            Assert.IsNull(hardVault.RestoreLoadedCheckpoint("acc_valid", "disc_oceania_harbor", "planet_oceania", 50L, "TAMPERED_GARBAGE_ENVELOPE"));
            Assert.IsNull(hardVault.RestoreLoadedCheckpoint("acc_valid", "disc_oceania_harbor", "planet_oceania", 10L, "   \t\n "));
            Assert.IsNull(hardVault.RestoreLoadedCheckpoint("acc_attacker", "disc_terra_verde_anu", "planet_terra_verde", 2L, validEnv));

            string unknownDiscEnv = CryptoVault.EncryptAndSignPayload("5|disc_unknown_custom|planet_oceania|{\"gold\":1}", "acc_valid");
            Assert.IsNull(hardVault.RestoreLoadedCheckpoint("acc_valid", "disc_unknown_custom", "planet_oceania", 5L, unknownDiscEnv));
            Assert.IsNull(hardVault.RestoreLoadedCheckpoint("acc_valid", "disc_oceania_harbor", "planet_oceania", 1L, validEnv)); // discId/planetId != envelope

            // Estado prévio do vault e respawn permanecem intactos
            Assert.AreEqual(priorDiscId, hardVault.LastActivatedDiscId);
            Assert.AreEqual(priorEnv, hardVault.LastEncryptedCheckpointEnvelope);
            Assert.AreEqual(priorVer, hardVault.MonotonicSaveVersion);
            Assert.IsTrue(hardVault.RespawnAtLastCheckpointOnDeath("acc_valid", "planet_terra_verde", out var intactDisc, out _, out string intactJson, out _));
            Assert.AreEqual("disc_terra_verde_anu", intactDisc.DiscId);
            Assert.AreEqual("{\"gold\":500}", intactJson);

            // MonotonicSaveVersion não sofre overflow para negativo após restauração próxima a int.MaxValue
            var maxVault = new CheckpointDiscSaveSystem();
            string nearMaxEnv = CryptoVault.EncryptAndSignPayload($"{(long)int.MaxValue + 12345L}|disc_terra_verde_anu|planet_terra_verde|{{\"gold\":99}}", "acc_valid");
            Assert.IsNotNull(maxVault.RestoreLoadedCheckpoint("acc_valid", "DISC_TERRA_VERDE_ANU", "planet_terra_verde", (long)int.MaxValue + 12345L, nearMaxEnv));
            Assert.AreEqual(int.MaxValue - 1, maxVault.MonotonicSaveVersion);
            Assert.IsTrue(maxVault.TrySaveProgressAtCheckpointDisc("planet_terra_verde", new CosmicVec3(6.5f, 0f, 4.5f), "{\"gold\":100}", "acc_valid", out _, out _, out _));
            Assert.AreEqual(int.MaxValue, maxVault.MonotonicSaveVersion);
            Assert.IsTrue(maxVault.TrySaveProgressAtCheckpointDisc("planet_terra_verde", new CosmicVec3(6.5f, 0f, 4.5f), "{\"gold\":101}", "acc_valid", out _, out _, out _));
            Assert.AreEqual(int.MaxValue, maxVault.MonotonicSaveVersion);

            // Case-insensitive DiscId match e fallback por planeta em RespawnAtLastCheckpointOnDeath
            var caseVault = new CheckpointDiscSaveSystem();
            string upperCaseEnv = CryptoVault.EncryptAndSignPayload("3|DISC_TERRA_VERDE_ANU|planet_terra_verde|{\"gold\":333}", "acc_valid");
            Assert.IsNotNull(caseVault.RestoreLoadedCheckpoint("acc_valid", "DISC_TERRA_VERDE_ANU", "planet_terra_verde", 3L, upperCaseEnv));
            Assert.IsTrue(caseVault.RespawnAtLastCheckpointOnDeath("acc_valid", "planet_terra_verde", out var caseDisc, out _, out _, out _));
            Assert.AreEqual("disc_terra_verde_anu", caseDisc.DiscId);

            var fallbackVault = new CheckpointDiscSaveSystem();
            var tempOceaniaDisc = new CheckpointDiscNode
            {
                DiscId = "disc_oceania_temp_removed",
                DiscName = "Temp Oceania Disc",
                PlanetId = "planet_oceania",
                Position3D = new CosmicVec3(40f, 0f, 40f),
                ActivationRadius = 3f
            };
            fallbackVault.Discs.Add(tempOceaniaDisc);
            Assert.IsTrue(fallbackVault.TrySaveProgressAtCheckpointDisc("planet_oceania", new CosmicVec3(40f, 0f, 40f), "{\"gold\":12}", "acc_valid", out _, out _, out _));
            fallbackVault.Discs.Remove(tempOceaniaDisc);
            Assert.IsTrue(fallbackVault.RespawnAtLastCheckpointOnDeath("acc_valid", "planet_oceania", out var oceaniaFallbackDisc, out _, out _, out _));
            Assert.AreEqual("disc_oceania_harbor", oceaniaFallbackDisc.DiscId);
        }

        [Test]
        public void F6_LocalizationCatalog_ProvidesAllBilingualKeys_AndGameSettingsManagerDelegates()
        {
            foreach (string key in LocalizationCatalog.AllGameplayKeys)
            {
                string pt = LocalizationCatalog.Get(key, GameLanguage.BR);
                string en = LocalizationCatalog.Get(key, GameLanguage.EN);
                Assert.IsNotEmpty(pt, $"Key '{key}' vazia em PT/BR");
                Assert.IsNotEmpty(en, $"Key '{key}' vazia em EN");
                Assert.AreNotEqual(key, pt, $"Key '{key}' sem tradução PT/BR");
                Assert.AreNotEqual(key, en, $"Key '{key}' sem tradução EN");
            }

            Assert.AreEqual("Não consigo carregar mais", LocalizationCatalog.GetOverweightVoiceLine(GameLanguage.BR));
            Assert.AreEqual("Não consigo carregar mais", LocalizationCatalog.GetOverweightVoiceLine(GameLanguage.PT));
            Assert.AreEqual("I can't carry any more", LocalizationCatalog.GetOverweightVoiceLine(GameLanguage.EN));
            Assert.AreEqual("PONTO DE CONTROLE SALVO", LocalizationCatalog.Get("checkpoint.saved.banner", GameLanguage.BR));
            Assert.AreEqual("CHECK POINT SAVED", LocalizationCatalog.Get("checkpoint.saved.banner", GameLanguage.EN));

            var prevLang = GameSettingsManager.CurrentLanguage;
            try
            {
                string[] settingsKeys =
                {
                    "title", "sound", "music", "sfx", "graphics", "shadows", "superhd",
                    "resolution", "high", "medium", "low", "languages", "save", "load", "close"
                };
                foreach (GameLanguage lang in Enum.GetValues(typeof(GameLanguage)))
                {
                    foreach (string sKey in settingsKeys)
                    {
                        string val = LocalizationCatalog.Get(sKey, lang);
                        Assert.IsNotEmpty(val, $"Settings key '{sKey}' vazia para {lang}");
                        Assert.AreNotEqual(sKey, val, $"Settings key '{sKey}' sem tradução para {lang}");
                    }
                }

                GameSettingsManager.SetLanguage(GameLanguage.EN);
                Assert.AreEqual("GAME SETTINGS", GameSettingsManager.T("title"));
                Assert.AreEqual("CHECK POINT SAVED", GameSettingsManager.T("checkpoint.saved.banner"));

                GameSettingsManager.SetLanguage(GameLanguage.BR);
                Assert.AreEqual("CONFIGURAÇÕES DO GAME", GameSettingsManager.T("title"));
                Assert.AreEqual("PONTO DE CONTROLE SALVO", GameSettingsManager.T("checkpoint.saved.banner"));

                GameSettingsManager.SetLanguage(GameLanguage.CH);
                Assert.AreEqual("游戏设置", GameSettingsManager.T("title"));
            }
            finally
            {
                GameSettingsManager.SetLanguage(prevLang);
            }
        }
    }
}
