using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode 100% Core puro (zero dependencias graficas externas; executaveis via run_core_editmode.py)
    /// cobrindo as correcoes de combate em solo, habilidades, arvore, passivas, monstros, quests e sonho (PR B).
    /// </summary>
    public sealed class GroundCombatSkillsAndQuestsTests
    {
        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static PlanetaryMonsterSpeciesDef BuildSyntheticWardSpecies(
            string id,
            float aggroRange,
            float attackRange,
            float wardRange,
            int wardSlotIndex)
        {
            var skills = new List<PlanetaryMonsterSkillDef>(3);
            for (int i = 0; i < 3; i++)
            {
                if (i == wardSlotIndex)
                {
                    skills.Add(new PlanetaryMonsterSkillDef
                    {
                        SkillId = $"{id}_ward",
                        NamePt = "Bastião",
                        NameEn = "Bastion",
                        DeliveryKind = PlanetaryMonsterSkillDelivery.WardBastion,
                        AnimState = PlanetaryMonsterAnimState.Defend,
                        GrantsWardPct = 0.30f,
                        RangeMeters = wardRange,
                        CooldownSec = 12f
                    });
                }
                else
                {
                    skills.Add(new PlanetaryMonsterSkillDef
                    {
                        SkillId = $"{id}_atk_{i}",
                        NamePt = "Golpe",
                        NameEn = "Strike",
                        DeliveryKind = PlanetaryMonsterSkillDelivery.ConeBreath,
                        AnimState = PlanetaryMonsterAnimState.CastMagic,
                        GrantsWardPct = 0f,
                        RangeMeters = attackRange,
                        CooldownSec = 8f,
                        IsUltimate = (i == 2)
                    });
                }
            }

            return new PlanetaryMonsterSpeciesDef
            {
                SpeciesId = id,
                AggroRangeMeters = aggroRange,
                PreferredCombatRangeMeters = Math.Max(4f, attackRange - 1f),
                Skills = skills
            };
        }

        // 1. PlanetaryMonsterCatalog / PlanetaryMonsterMovementRules / StrategicMiniBossRules

        [Test]
        public void PlanetaryMonsters_WardBastion_IsRangeExemptAndSkippedAtHighHp()
        {
            var species = BuildSyntheticWardSpecies("test_pm_ward", aggroRange: 26f, attackRange: 6f, wardRange: 0f, wardSlotIndex: 1);

            // Fora do alcance ofensivo (18m > 6m), mas dentro de AggroRange (26m) e HP baixo (50% <= 72%): usa WardBastion.
            int lowHpIdx = PlanetaryMonsterMovementRules.SelectNextReadySkill(
                species,
                new[] { 0f, 0f, 0f },
                distToHero: 18f,
                anyOtherMonsterTelegraphing: false,
                hpPct: 0.50f);
            Assert.AreEqual(1, lowHpIdx, "WardBastion deve ser isento de RangeMeters dentro do AggroRange quando HP <= 72%.");

            // HP alto (90% > 72%) e somente WardBastion pronto: deve pular e retornar -1.
            int highHpOnlyWard = PlanetaryMonsterMovementRules.SelectNextReadySkill(
                species,
                new[] { 5f, 0f, 5f },
                distToHero: 18f,
                anyOtherMonsterTelegraphing: false,
                hpPct: 0.90f);
            Assert.AreEqual(-1, highHpOnlyWard, "WardBastion não deve ser desperdiçado quando HP > 72%.");

            // HP alto (90%) com skill ofensiva pronta em alcance: prefere a ofensiva em vez do WardBastion.
            int highHpWithAtk = PlanetaryMonsterMovementRules.SelectNextReadySkill(
                species,
                new[] { 0f, 0f, 5f },
                distToHero: 4f,
                anyOtherMonsterTelegraphing: false,
                hpPct: 0.90f);
            Assert.AreEqual(0, highHpWithAtk, "Com HP alto, skill ofensiva pronta deve ser escolhida em vez de WardBastion.");
        }

        [Test]
        public void StrategicMiniBoss_WardBastion_IsRangeExemptAndSkippedAtHighWard()
        {
            var species = BuildSyntheticWardSpecies("test_smb_ward", aggroRange: 30f, attackRange: 8f, wardRange: 0f, wardSlotIndex: 1);

            // Escudo baixo (10% < 45%) e alvo longe (50m > 8m): WardBastion continua elegivel (isento de alcance).
            int lowWardIdx = StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                species,
                new[] { 0f, 0f, 0f },
                distToTargetMeters: 50f,
                currentWard: 100f,
                maxWard: 1000f,
                anotherMiniBossTelegraphing: false);
            Assert.AreEqual(1, lowWardIdx, "Mini-boss deve poder ativar WardBastion mesmo longe quando escudo < 45%.");

            // Escudo alto (95% >= 90%) e somente WardBastion pronto: deve retornar -1.
            int highWardOnlyWard = StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                species,
                new[] { 5f, 0f, 5f },
                distToTargetMeters: 5f,
                currentWard: 950f,
                maxWard: 1000f,
                anotherMiniBossTelegraphing: false);
            Assert.AreEqual(-1, highWardOnlyWard, "Mini-boss não deve desperdiçar WardBastion quando escudo >= 90%.");

            // Escudo alto (95%) com skill 0 pronta em alcance: escolhe skill 0 em vez de WardBastion.
            int highWardWithAtk = StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                species,
                new[] { 0f, 0f, 5f },
                distToTargetMeters: 5f,
                currentWard: 950f,
                maxWard: 1000f,
                anotherMiniBossTelegraphing: false);
            Assert.AreEqual(0, highWardWithAtk, "Com escudo >= 90%, mini-boss deve pular WardBastion e usar ataque pronto.");
        }

        [Test]
        public void PlanetaryMonsters_NoZeroSpawns_Have32DistinctAnglesWithoutWraparound()
        {
            int expectedCount = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.NoZero);
            Assert.AreEqual(32, expectedCount, "NoZero deve possuir exatamente 32 spawns no catalogo.");

            var spawns = PlanetaryMonsterMovementRules.GenerateInitialMapSpawns(
                PlanetaryMonsterMapId.NoZero,
                seed: 20261230,
                keepOuts: new List<PlanetaryKeepOutZone>(),
                heroStartX: 0f,
                heroStartZ: 0f,
                sampleFloor: (float x, float z, out bool walkable) =>
                {
                    walkable = true;
                    return 0f;
                },
                isGateBlocked: null);

            Assert.AreEqual(expectedCount, spawns.Count);

            var uniqueAngles = new HashSet<int>();
            var uniquePositions = new HashSet<string>();
            int quadrants = 0;

            for (int i = 0; i < spawns.Count; i++)
            {
                var s = spawns[i];
                double angle = Math.Atan2(s.Z, s.X);
                if (angle < 0.0) angle += Math.PI * 2.0;
                // Quantiza em buckets de 1 grau para garantir distribuicao angular distinta (sem wraparound /19f).
                int degBucket = (int)Math.Floor(angle * (180.0 / Math.PI));
                uniqueAngles.Add(degBucket);

                string posKey = $"{Math.Round(s.X, 1)}:{Math.Round(s.Z, 1)}";
                Assert.IsTrue(uniquePositions.Add(posKey), $"Posição duplicada encontrada em NoZero spawn #{i}: {posKey}");

                if (s.X >= 0f && s.Z >= 0f) quadrants |= 1;
                else if (s.X < 0f && s.Z >= 0f) quadrants |= 2;
                else if (s.X < 0f && s.Z < 0f) quadrants |= 4;
                else quadrants |= 8;
            }

            Assert.AreEqual(0xF, quadrants, "Spawns de NoZero devem cobrir todos os 4 quadrantes.");
            Assert.GreaterOrEqual(uniqueAngles.Count, 24, $"Esperados ao menos 24 ângulos distintos entre 32 spawns de NoZero, obtidos {uniqueAngles.Count}.");
        }

        [Test]
        public void PlanetaryMonsterCatalog_OrchidHydraS2_AndAcousticPolypS3_HaveRangeAtLeastPreferredRange()
        {
            var hydra = PlanetaryMonsterCatalog.GetSpecies("pm_hidra_orquidea");
            Assert.IsNotNull(hydra, "Especie pm_hidra_orquidea deve existir no catalogo.");
            Assert.GreaterOrEqual(hydra.Skills.Count, 2);
            var hydraS2 = hydra.Skills[1];
            Assert.GreaterOrEqual(
                hydraS2.RangeMeters,
                hydra.PreferredCombatRangeMeters,
                $"pm_hidra_orquidea_s2 ({hydraS2.SkillId}) range {hydraS2.RangeMeters} deve ser >= prefR {hydra.PreferredCombatRangeMeters}.");

            var polyp = PlanetaryMonsterCatalog.GetSpecies("pm_polipo_acustico");
            Assert.IsNotNull(polyp, "Especie pm_polipo_acustico deve existir no catalogo.");
            Assert.GreaterOrEqual(polyp.Skills.Count, 3);
            var polypS3 = polyp.Skills[2];
            Assert.GreaterOrEqual(
                polypS3.RangeMeters,
                polyp.PreferredCombatRangeMeters,
                $"pm_polipo_acustico_s3 ({polypS3.SkillId}) range {polypS3.RangeMeters} deve ser >= prefR {polyp.PreferredCombatRangeMeters}.");
        }

        // 2. JackpotGoblinRules

        [Test]
        public void JackpotGoblinRules_Level90GearPool_IncludesTier3PlusAndValidCatalogItems()
        {
            int t3PlusItems = 0;
            int t6GearHits = 0;

            for (int seed = 0; seed < 40; seed++)
            {
                var bundle = JackpotGoblinRules.ComputeJackpotKillLoot(mapLevel: 90, seed: seed);
                Assert.IsNotNull(bundle);
                Assert.Greater(bundle.SobAmount, 0);

                for (int i = 0; i < bundle.Items.Count; i++)
                {
                    var drop = bundle.Items[i];
                    Assert.IsNotNull(ItemCatalog.Get(drop.ItemId), $"ItemId invalido no Jackpot Lv.90: {drop.ItemId}");
                    if ((int)drop.RarityTier >= 3)
                        t3PlusItems++;
                    if ((int)drop.RarityTier >= (int)EquipmentRarityTier.Unique && (drop.ItemId.Contains("_t6") || drop.ItemId.StartsWith("eq_t6_")))
                        t6GearHits++;
                }
            }

            Assert.Greater(t3PlusItems, 0, "Jackpot Lv.90 deve dropar itens T3+.");
            Assert.Greater(t6GearHits, 0, "Jackpot Lv.90 deve incluir equipamentos T6 (Unique) do pool de nivel alto.");

            // Confere tambem faixas intermediarias >= T3 (Lv.40 -> T3, Lv.60 -> T4, Lv.80 -> T5).
            int[] highLevels = { 40, 60, 80 };
            int[] expectedMinTiers = { 3, 4, 5 };
            for (int k = 0; k < highLevels.Length; k++)
            {
                bool foundTier = false;
                for (int seed = 0; seed < 25; seed++)
                {
                    var b = JackpotGoblinRules.ComputeJackpotKillLoot(highLevels[k], seed);
                    for (int i = 0; i < b.Items.Count; i++)
                    {
                        if ((int)b.Items[i].RarityTier >= expectedMinTiers[k])
                            foundTier = true;
                    }
                }
                Assert.IsTrue(foundTier, $"Jackpot Lv.{highLevels[k]} deve incluir itens de tier >= T{expectedMinTiers[k]}.");
            }
        }

        // 3. ClassSkillBarAndCooldownSystem & SkillTreeSystem

        [Test]
        public void ClassSkillBar_PreservesPreDiscountMpCostTierForCastTime()
        {
            // inv_titan_solar (invocador_cosmico): reqLv=15, base Mp=26 (heavy tier: 1.10s).
            // Com desconto de Ascensao (-15%), Mp cai para 22 (< 26), mas o BaseCastSeconds deve permanecer no tier pesado (1.10s).
            var baseUnit = new CombatUnitState
            {
                UnitId = "hero_cast_base",
                ActiveJob = JobType.VoidChronomancer,
                ArcanaClassId = "invocador_cosmico",
                Level = 50,
                Intelligence = 20
            };
            baseUnit.SetSkillRank("inv_titan_solar", 1);

            var ascUnit = new CombatUnitState
            {
                UnitId = "hero_cast_asc",
                ActiveJob = JobType.VoidChronomancer,
                ArcanaClassId = "invocador_cosmico",
                Level = 50,
                Intelligence = 20
            };
            ascUnit.SetSkillRank("inv_titan_solar", 1);
            ascUnit.SetSkillTranscended("inv_titan_solar", true);

            var baseSkills = ClassSkillBarAndCooldownSystem.ResolveUnlockedSkills(baseUnit);
            var ascSkills = ClassSkillBarAndCooldownSystem.ResolveUnlockedSkills(ascUnit);

            var baseSlot = baseSkills.Find(s => string.Equals(s.SkillId, "inv_titan_solar", StringComparison.OrdinalIgnoreCase));
            var ascSlot = ascSkills.Find(s => string.Equals(s.SkillId, "inv_titan_solar", StringComparison.OrdinalIgnoreCase));

            Assert.IsNotNull(baseSlot, "inv_titan_solar deve aparecer para invocador_cosmico.");
            Assert.IsNotNull(ascSlot, "inv_titan_solar ascendida deve aparecer para invocador_cosmico.");
            Assert.Less(ascSlot.MpCost, baseSlot.MpCost, "Ascensao deve reduzir o MpCost exibido/cobrado.");
            Assert.AreEqual(
                baseSlot.BaseCastSeconds,
                ascSlot.BaseCastSeconds,
                0.001f,
                $"Desconto de MP ({baseSlot.MpCost}->{ascSlot.MpCost}) nao pode derrubar BaseCastSeconds ({baseSlot.BaseCastSeconds}->{ascSlot.BaseCastSeconds}).");

            var preDiscountSpec = SkillCastRules.ResolveSpec("inv_titan_solar", 15, 26, "areaattarget");
            Assert.AreEqual(preDiscountSpec.BaseCastSeconds, ascSlot.BaseCastSeconds, 0.001f);
        }

        [Test]
        public void ClassSkillBar_HybridOffensiveSkills_AreNotPureHeal()
        {
            string[] hybridOffensiveIds =
            {
                "emi_provoke_fury",
                "ter_zero_g_crystal_bloom",
                "lum_sol_retrogrado",
                "inv_phoenix",
                "ron_masamune",
                "nuc_stellar_pulse",
                "leg_pal_seraph_ascension",
                "leg_pal_nova",
                "leg_gem_prism_harmony",
                "saq_mirage_feint",
                "anu_passo_dimensional",
                "anu_espiral_borboleta"
            };

            for (int i = 0; i < hybridOffensiveIds.Length; i++)
            {
                string id = hybridOffensiveIds[i];
                AetherChroniclesCatalog.TryFindSkillEntry(id, out var sk);
                string mech = sk != null ? sk.Mechanics : "";
                StatusEffectType st = sk != null ? sk.InflictsStatus : StatusEffectType.None;
                Assert.IsFalse(
                    ClassSkillBarAndCooldownSystem.IsPureHeal(id, mech, st),
                    $"Skill hibrida/ofensiva '{id}' nao pode ser classificada como IsPureHeal.");
                ClassSkillBarAndCooldownSystem.ClassifyHealOrBuff(id, mech, st, out bool isHeal, out _);
                Assert.IsFalse(
                    isHeal,
                    $"ClassifyHealOrBuff nao pode marcar '{id}' como cura pura.");
            }

            // Caso sintetico ofensivo + cura
            Assert.IsFalse(ClassSkillBarAndCooldownSystem.IsPureHeal(
                "test_hybrid_drain",
                "Restaura 15% HP e causa 180% de dano ao inimigo.",
                StatusEffectType.None));

            // Curas puras genuinas continuam reconhecidas
            Assert.IsTrue(ClassSkillBarAndCooldownSystem.IsPureHeal(
                "test_pure_heal",
                "Cura 35% do HP de um aliado.",
                StatusEffectType.None));
            Assert.IsTrue(ClassSkillBarAndCooldownSystem.IsPureHeal(
                "alq_nanosoro",
                "Dispara cápsula curativa que restaura HP até 4 tiles de distância.",
                StatusEffectType.None));
        }

        [Test]
        public void SkillTreeSystem_GetNodesForUnit_ExcludesOtherArcanaAndLegendaryLeakage()
        {
            var paladin = new CombatUnitState
            {
                UnitId = "test_plain_paladin",
                ActiveJob = JobType.StarPaladin,
                SecondaryJob = JobType.StarPaladin,
                ArcanaClassId = "",
                BaseLineageId = "",
                Level = 50
            };

            var nodes = SkillTreeSystem.GetNodesForUnit(paladin);
            Assert.Greater(nodes.Count, 0);

            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                Assert.IsTrue(
                    string.IsNullOrEmpty(n.ArcanaClassId),
                    $"SkillTreeSystem.GetNodesForUnit vazou no de ArcanaClassId='{n.ArcanaClassId}' ({n.SkillId}) para StarPaladin sem classe arcana.");
                Assert.IsTrue(
                    string.IsNullOrEmpty(n.LegendaryId),
                    $"SkillTreeSystem.GetNodesForUnit vazou no de LegendaryId='{n.LegendaryId}' ({n.SkillId}) para StarPaladin sem lenda.");
            }

            var oracle = new CombatUnitState
            {
                UnitId = "test_oracle",
                ActiveJob = JobType.VoidChronomancer,
                SecondaryJob = JobType.VoidChronomancer,
                ArcanaClassId = "oraculo_quantico",
                BaseLineageId = "",
                Level = 50
            };

            var oracleNodes = SkillTreeSystem.GetNodesForUnit(oracle);
            Assert.Greater(oracleNodes.Count, 0);
            for (int i = 0; i < oracleNodes.Count; i++)
            {
                var n = oracleNodes[i];
                if (!string.IsNullOrEmpty(n.ArcanaClassId))
                {
                    Assert.IsTrue(
                        string.Equals("oraculo_quantico", n.ArcanaClassId, StringComparison.OrdinalIgnoreCase),
                        $"Vazou no de outra ArcanaClassId='{n.ArcanaClassId}' ({n.SkillId}) para oraculo_quantico.");
                }
                Assert.IsTrue(
                    string.IsNullOrEmpty(n.LegendaryId),
                    $"Vazou no de LegendaryId='{n.LegendaryId}' ({n.SkillId}) para unidade nao-lendaria.");
            }
        }

        // 4. AetherChroniclesCatalog

        [Test]
        public void AetherChroniclesCatalog_PassiveStatDeltas_AreReadOnlyAndIdempotentAcrossReloads()
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero_passive_idem",
                ActiveJob = JobType.StarPaladin,
                ArcanaClassId = "nucleo_primordial",
                Level = 40,
                BonusFlatAtk = 10,
                BonusFlatMag = 7,
                BonusFlatDef = 4,
                BonusJump = 1
            };

            AetherChroniclesCatalog.ComputePassiveStatDeltas(unit, out int dAtk, out int dMag, out int dDef, out int dJump);
            Assert.Greater(dAtk, 0);
            Assert.Greater(dMag, 0);
            Assert.Greater(dDef, 0);
            Assert.Greater(dJump, 0);

            // ComputePassiveStatDeltas nao muta a unidade
            Assert.AreEqual(10, unit.BonusFlatAtk);
            Assert.AreEqual(7, unit.BonusFlatMag);
            Assert.AreEqual(4, unit.BonusFlatDef);
            Assert.AreEqual(1, unit.BonusJump);

            // Primeira aplicacao soma exatamente os deltas calculados
            AetherChroniclesCatalog.ApplyArcanaClassPassives(unit, unit.ArcanaClassId, unit.Level);
            int atkAfter1 = unit.BonusFlatAtk;
            int magAfter1 = unit.BonusFlatMag;
            int defAfter1 = unit.BonusFlatDef;
            int jumpAfter1 = unit.BonusJump;

            Assert.AreEqual(10 + dAtk, atkAfter1);
            Assert.AreEqual(7 + dMag, magAfter1);
            Assert.AreEqual(4 + dDef, defAfter1);
            Assert.AreEqual(1 + dJump, jumpAfter1);

            // Repeticoes em memoria sao 100% idempotentes
            for (int i = 0; i < 5; i++)
                AetherChroniclesCatalog.ApplyArcanaClassPassives(unit, unit.ArcanaClassId, unit.Level);

            Assert.AreEqual(atkAfter1, unit.BonusFlatAtk);
            Assert.AreEqual(magAfter1, unit.BonusFlatMag);
            Assert.AreEqual(defAfter1, unit.BonusFlatDef);
            Assert.AreEqual(jumpAfter1, unit.BonusJump);

            // Simula save/reload JSON real (campos serializados AppliedArcanaPassive* sobreviveram)
            var jsonOpts = new JsonSerializerOptions { IncludeFields = true };
            string json = JsonSerializer.Serialize(unit, jsonOpts);
            var reloaded = JsonSerializer.Deserialize<CombatUnitState>(json, jsonOpts);
            Assert.IsNotNull(reloaded);

            for (int r = 0; r < 3; r++)
            {
                AetherChroniclesCatalog.ApplyArcanaClassPassives(reloaded, reloaded.ArcanaClassId, reloaded.Level);
                string nextJson = JsonSerializer.Serialize(reloaded, jsonOpts);
                reloaded = JsonSerializer.Deserialize<CombatUnitState>(nextJson, jsonOpts);
            }

            Assert.AreEqual(atkAfter1, reloaded.BonusFlatAtk, "BonusFlatAtk nao pode empilhar entre reloads.");
            Assert.AreEqual(magAfter1, reloaded.BonusFlatMag, "BonusFlatMag nao pode empilhar entre reloads.");
            Assert.AreEqual(defAfter1, reloaded.BonusFlatDef, "BonusFlatDef nao pode empilhar entre reloads.");
            Assert.AreEqual(jumpAfter1, reloaded.BonusJump, "BonusJump nao pode empilhar entre reloads.");

            // Remocao restaura exatamente o baseline externo
            AetherChroniclesCatalog.RemoveArcanaClassPassives(reloaded);
            Assert.AreEqual(10, reloaded.BonusFlatAtk);
            Assert.AreEqual(7, reloaded.BonusFlatMag);
            Assert.AreEqual(4, reloaded.BonusFlatDef);
            Assert.AreEqual(1, reloaded.BonusJump);
        }

        // 5. WeaponBasicAttackDynamics

        [Test]
        public void WeaponBasicAttackDynamics_SevenPreviouslyMissingClasses_ResolveThematicArchetypes()
        {
            var expected = new (string classId, WeaponKind kind, bool isRanged)[]
            {
                ("atirador_fotons", WeaponKind.Bow, true),
                ("arcanista_plasma", WeaponKind.Staff, true),
                ("cronomante_estelar", WeaponKind.Staff, true),
                ("oraculo_quantico", WeaponKind.Spellbook, true),
                ("invocador_cosmico", WeaponKind.Staff, true),
                ("arconte_eter", WeaponKind.AntimatterOrb, true),
                ("sintetizador", WeaponKind.Staff, true)
            };

            for (int i = 0; i < expected.Length; i++)
            {
                var (classId, expectedKind, expectedRanged) = expected[i];
                var unit = new CombatUnitState
                {
                    UnitId = $"test_wpn_{classId}",
                    ArcanaClassId = classId,
                    EquippedWeaponId = ""
                };

                WeaponKind inferred = WeaponBasicAttackDynamics.ResolveWeaponKindFromModelPathOrClass(null, classId);
                Assert.AreEqual(expectedKind, inferred, $"Classe '{classId}' deve inferir {expectedKind}.");

                var profile = WeaponBasicAttackDynamics.ResolveForUnit(unit, fallbackWeaponResourcePath: null);
                Assert.IsNotNull(profile);
                Assert.AreEqual(expectedKind, profile.WeaponKind, $"ResolveForUnit('{classId}') deve resolver {expectedKind}.");
                Assert.AreNotEqual(WeaponKind.Sword, profile.WeaponKind, $"Classe '{classId}' nao pode cair em Sword padrao desarmada.");
                Assert.AreEqual(expectedRanged, profile.IsRanged, $"Classe '{classId}' deve ter IsRanged={expectedRanged}.");
            }
        }

        // 6. HudQuestTrackerModel (contrato fonte) & PlayerJourneyProgressState (Core direto)

        [Test]
        public void PlayerJourneyAndHudQuestTracker_CoverCosmicAct07To10TravelPrompts_AndSuppressDwarfForgeWhenKorrAbandoned()
        {
            // Teste Core direto: KorrCityAbandoned suprime a missao da Forja do Anao
            var abandoned = new PlayerJourneyProgressState { Chapter02Completed = true };
            abandoned.EnsureDwarfForgeMissionStartedAfterChapter02(korrCityAbandoned: true);
            Assert.AreEqual(DwarfForgeMissionStage.Completed, abandoned.DwarfForgeMission);
            Assert.IsFalse(abandoned.IsDwarfForgeMissionActive);

            var viaCrystalAbandoned = new PlayerJourneyProgressState { Chapter02Completed = true };
            viaCrystalAbandoned.OnPlanet2DestinyCrystalObtained(korrCityAbandoned: true);
            Assert.AreEqual(DwarfForgeMissionStage.Completed, viaCrystalAbandoned.DwarfForgeMission);
            Assert.IsFalse(viaCrystalAbandoned.IsDwarfForgeMissionActive);

            var spared = new PlayerJourneyProgressState { Chapter02Completed = true };
            spared.EnsureDwarfForgeMissionStartedAfterChapter02(korrCityAbandoned: false);
            Assert.AreEqual(DwarfForgeMissionStage.TalkToDwarfOnShip, spared.DwarfForgeMission);
            Assert.IsTrue(spared.IsDwarfForgeMissionActive);

            // Teste Core direto: progressao pendente Atos Cosmicos VII..X
            var j = new PlayerJourneyProgressState { Chapter06Completed = true };
            Assert.IsTrue(j.IsCosmicAct07Pending);
            j.CosmicAct07Completed = true;
            Assert.IsFalse(j.IsCosmicAct07Pending);

            j.Chapter07Completed = true;
            Assert.IsTrue(j.IsCosmicAct08Pending);
            j.CosmicAct08Completed = true;
            Assert.IsFalse(j.IsCosmicAct08Pending);

            j.Chapter08Completed = true;
            Assert.IsTrue(j.IsCosmicAct09Pending);
            j.CosmicAct09Completed = true;
            Assert.IsFalse(j.IsCosmicAct09Pending);

            j.Chapter09Completed = true;
            Assert.IsTrue(j.IsCosmicAct10Pending);
            j.CosmicAct10Completed = true;
            Assert.IsFalse(j.IsCosmicAct10Pending);

            // Contrato de fonte do tracker (sem referencia compilada a namespaces graficos)
            string assetsRoot = ResolveGameAssetsRoot();
            string trackerPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "HudQuestTrackerModel.cs");
            Assert.IsTrue(File.Exists(trackerPath), $"Arquivo nao encontrado: {trackerPath}");
            string src = File.ReadAllText(trackerPath);

            StringAssert.Contains("CosmicAct07Completed", src);
            StringAssert.Contains("travel_to_planet7_fenda", src);
            StringAssert.Contains("CosmicAct08Completed", src);
            StringAssert.Contains("travel_to_planet8_eclipse", src);
            StringAssert.Contains("CosmicAct09Completed", src);
            StringAssert.Contains("travel_to_planet9_mar_nevoa", src);
            StringAssert.Contains("CosmicAct10Completed", src);
            StringAssert.Contains("travel_to_planet10_coracao_anu", src);
            StringAssert.Contains("KorrCityAbandoned", src);
            StringAssert.Contains("EnsureDwarfForgeMissionStartedAfterChapter02(korrAbandoned)", src);
        }

        // 7. SquadGrid supercover diagonal wall corner-cutting

        [Test]
        public void SquadGrid_HasLineOfWalk_BlocksSupercoverDiagonalCornerCutting()
        {
            var grid = new SquadGrid(12, 12);
            grid.SetTerrainBlocked(4, 5, true);
            grid.SetTerrainBlocked(5, 4, true);

            Vec2 a = grid.TileCenter(4, 4);
            Vec2 b = grid.TileCenter(5, 5);
            Assert.IsFalse(grid.HasLineOfWalk(a, b), "Diagonal atraves de duas paredes em quina deve ser bloqueada.");
            Assert.IsFalse(grid.HasLineOfWalk(b, a), "Diagonal reversa atraves da mesma quina deve ser bloqueada.");

            // Mesmo com apenas UMA parede ortogonal bloqueada no canto, o raio diagonal tangente nao deve cortar quina.
            var singleCorner = new SquadGrid(12, 12);
            singleCorner.SetTerrainBlocked(4, 5, true);
            Assert.IsFalse(
                singleCorner.HasLineOfWalk(singleCorner.TileCenter(4, 4), singleCorner.TileCenter(5, 5)),
                "Diagonal tangente a uma parede ortogonal nao pode cortar quina.");

            // Sem obstaculos, a linha diagonal livre permanece valida.
            var open = new SquadGrid(12, 12);
            Assert.IsTrue(open.HasLineOfWalk(open.TileCenter(4, 4), open.TileCenter(5, 5)));
            Assert.IsTrue(open.HasLineOfWalk(open.TileCenter(2, 2), open.TileCenter(8, 8)));
        }

        // 8. DreamWorldRules ApplyLucidExtension

        [Test]
        public void DreamWorldRules_ApplyLucidExtension_NeverExceedsMaxSleepSeconds()
        {
            float sleepTotal = 45f;
            float extended = 0f;
            float rem = DreamWorldRules.ApplyLucidExtension(DreamTier.Lucido, 40f, ref sleepTotal, ref extended);
            Assert.AreEqual(DreamWorldRules.MaxSleepSeconds, rem, 0.001f);
            Assert.AreEqual(DreamWorldRules.MaxSleepSeconds, sleepTotal, 0.001f);
            Assert.LessOrEqual(sleepTotal, DreamWorldRules.MaxSleepSeconds);
            Assert.AreEqual(20f, extended, 0.001f);

            // Extensoes repetidas nunca empurram SleepTotal ou remaining acima de MaxSleepSeconds.
            for (int i = 0; i < 5; i++)
            {
                rem = DreamWorldRules.ApplyLucidExtension(DreamTier.Lucido, rem, ref sleepTotal, ref extended);
                Assert.LessOrEqual(rem, DreamWorldRules.MaxSleepSeconds);
                Assert.LessOrEqual(sleepTotal, DreamWorldRules.MaxSleepSeconds);
            }

            // Quando remaining sobe dentro do teto, sleepTotal acompanha para a barra nao pular para tras.
            float lowTotal = 30f;
            float lowExt = 0f;
            float lowRem = DreamWorldRules.ApplyLucidExtension(DreamTier.Lucido, 25f, ref lowTotal, ref lowExt);
            Assert.AreEqual(55f, lowRem, 0.001f);
            Assert.AreEqual(55f, lowTotal, 0.001f);
            Assert.LessOrEqual(lowTotal, DreamWorldRules.MaxSleepSeconds);

            // Fora de Lucido (Errante / Pesadelo), nada muda.
            float errTotal = 40f;
            float errExt = 0f;
            float errRem = DreamWorldRules.ApplyLucidExtension(DreamTier.Errante, 20f, ref errTotal, ref errExt);
            Assert.AreEqual(20f, errRem, 0.001f);
            Assert.AreEqual(40f, errTotal, 0.001f);
            Assert.AreEqual(0f, errExt, 0.001f);

            float pesTotal = 40f;
            float pesExt = 0f;
            float pesRem = DreamWorldRules.ApplyLucidExtension(DreamTier.Pesadelo, 20f, ref pesTotal, ref pesExt);
            Assert.AreEqual(20f, pesRem, 0.001f);
            Assert.AreEqual(40f, pesTotal, 0.001f);
            Assert.AreEqual(0f, pesExt, 0.001f);

            // Sobrecarga 3-args tambem respeita o teto.
            float ext3 = 0f;
            float rem3 = DreamWorldRules.ApplyLucidExtension(DreamTier.Lucido, 52f, ref ext3);
            Assert.AreEqual(DreamWorldRules.MaxSleepSeconds, rem3, 0.001f);
            Assert.AreEqual(8f, ext3, 0.001f);
        }
    }
}
