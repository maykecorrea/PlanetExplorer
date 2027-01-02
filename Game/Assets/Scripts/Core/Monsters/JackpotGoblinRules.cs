using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Monsters
{
    public enum JackpotGoblinPhase
    {
        Emerging = 0,
        IdleWaiting = 1,
        Fleeing = 2,
        Escaping = 3,
        Dead = 4,
        Escaped = 5
    }

    public enum JackpotTimerDisplayMode
    {
        Waiting = 0,
        Countdown = 1,
        Urgent = 2,
        Escaping = 3,
        Ended = 4
    }

    public sealed class JackpotLootBundle
    {
        public int SobAmount;
        public readonly List<RolledDropResult> Items = new List<RolledDropResult>();
    }

    /// <summary>
    /// Regras puras (sem Unity) do Monstro Jackpot ("Coletor Dourado" — inspirado no Treasure Goblin de Diablo III/IV):
    /// - Aparece aleatoriamente em mapas jogáveis (chance baixa + cooldown global mínimo entre aparições);
    /// - Estritamente proibido no modo Batalha de Esquadrões / base Terra Nova e na nave (ponte, hangar, voo espacial);
    /// - Sai de um portal dourado, fica parado (agachado, sem fugir por proximidade) até o jogador bater nele;
    /// - Nunca ataca: só começa a correr e inicia o timer de 60s após o primeiro golpe, desviando de paredes e obstáculos;
    /// - Solta loot proporcional ao dano enquanto apanha; se morrer antes do fim, dropa Jackpot massivo;
    ///   se o tempo acabar, abre portal dourado e escapa.
    /// </summary>
    public static class JackpotGoblinRules
    {
        public const string AssetId = "monster_jackpot_goblin";
        public const string ModelResourcePath = "Models/Monsters/monster_jackpot_goblin";
        public const string TexturePrefix = "Textures/Monsters/monster_jackpot_goblin";
        public const string SpeciesId = "jackpot_treasure_runner";
        public const string DisplayNamePt = "Coletor Dourado";
        public const string DisplayNameEn = "Gilded Collector";

        public const float DurationSeconds = 60.0f;
        public const float IdleUntouchedTimeoutSeconds = 180.0f;
        public const float UrgentWarningSeconds = 10.0f;
        public const float MinSpawnCooldownSeconds = 3600.0f;
        public const float InitialGraceAfterSceneLoadSeconds = 180.0f;
        public const float SpawnCheckIntervalSeconds = 60.0f;
        public const float SpawnChancePerCheck = 0.002f;
        public const int SectorLevelBonus = 3;

        /// <summary>0 m = nunca foge por proximidade; só começa a correr quando leva dano do jogador.</summary>
        public const float AlertProximityRadiusMeters = 0f;
        public const float FleeSpeedMetersPerSecond = 6.1f;
        public const float TargetHeightMeters = 1.65f;
        public const float CollisionRadiusMeters = 0.68f;
        public const float MaxStepUpMeters = 0.55f;
        public const float PortalJumpSeconds = 0.78f;
        public const float HitLootStepFraction = 0.10f; // a cada 10% de HP perdido, solta loot parcial

        /// <summary>O Coletor Dourado só foge ao receber dano, nunca apenas por aproximação do herói.</summary>
        public static bool ShouldStartFleeOnProximity(float distanceMeters) => false;

        /// <summary>O cronômetro de 60 s da fuga só corre depois que o jogador acertou o Coletor Dourado.</summary>
        public static bool ShouldTickEscapeCountdown(JackpotGoblinPhase phase) => phase == JackpotGoblinPhase.Fleeing;

        public static float ComputeIdleWaitRemainingSeconds(float idleWaitElapsedSeconds)
        {
            return Math.Max(0f, IdleUntouchedTimeoutSeconds - Math.Max(0f, idleWaitElapsedSeconds));
        }

        public static JackpotTimerDisplayMode ResolveTimerDisplayMode(
            JackpotGoblinPhase phase,
            float fleeRemainingSeconds)
        {
            switch (phase)
            {
                case JackpotGoblinPhase.Fleeing:
                    return fleeRemainingSeconds <= UrgentWarningSeconds
                        ? JackpotTimerDisplayMode.Urgent
                        : JackpotTimerDisplayMode.Countdown;
                case JackpotGoblinPhase.Escaping:
                    return JackpotTimerDisplayMode.Escaping;
                case JackpotGoblinPhase.Dead:
                case JackpotGoblinPhase.Escaped:
                    return JackpotTimerDisplayMode.Ended;
                case JackpotGoblinPhase.Emerging:
                case JackpotGoblinPhase.IdleWaiting:
                default:
                    return JackpotTimerDisplayMode.Waiting;
            }
        }

        public static float ResolveActiveClockSeconds(
            JackpotGoblinPhase phase,
            float fleeRemainingSeconds,
            float idleWaitRemainingSeconds)
        {
            switch (phase)
            {
                case JackpotGoblinPhase.Fleeing:
                    return Math.Max(0f, fleeRemainingSeconds);
                case JackpotGoblinPhase.Emerging:
                case JackpotGoblinPhase.IdleWaiting:
                    return Math.Max(0f, idleWaitRemainingSeconds);
                default:
                    return 0f;
            }
        }

        public static string FormatTimerPillText(
            JackpotGoblinPhase phase,
            float fleeRemainingSeconds,
            float idleWaitRemainingSeconds,
            bool isEnglish)
        {
            switch (ResolveTimerDisplayMode(phase, fleeRemainingSeconds))
            {
                case JackpotTimerDisplayMode.Countdown:
                case JackpotTimerDisplayMode.Urgent:
                    return FormatCountdown(fleeRemainingSeconds);
                case JackpotTimerDisplayMode.Waiting:
                    string waitClock = FormatCountdown(idleWaitRemainingSeconds);
                    return isEnglish ? $"WAIT {waitClock}" : $"ESPERA {waitClock}";
                case JackpotTimerDisplayMode.Escaping:
                    return "PORTAL";
                default:
                    return "00:00";
            }
        }

        public static string FormatStatusText(
            JackpotGoblinPhase phase,
            float fleeRemainingSeconds,
            float idleWaitRemainingSeconds,
            bool isEnglish)
        {
            switch (ResolveTimerDisplayMode(phase, fleeRemainingSeconds))
            {
                case JackpotTimerDisplayMode.Urgent:
                    return isEnglish
                        ? "Opening escape portal soon!"
                        : "Abrindo portal de fuga em breve!";
                case JackpotTimerDisplayMode.Countdown:
                    return isEnglish
                        ? "Chasing! Defeat before 00:00 for Jackpot!"
                        : "Em fuga! Derrote antes de 00:00 para o Jackpot!";
                case JackpotTimerDisplayMode.Escaping:
                    return isEnglish
                        ? "Escaping through the golden portal!"
                        : "Fugindo pelo portal dourado!";
                case JackpotTimerDisplayMode.Waiting:
                    if (idleWaitRemainingSeconds <= UrgentWarningSeconds)
                    {
                        return isEnglish
                            ? "Vanishing soon — hit to start 60s!"
                            : "Vai sumir — acerte p/ iniciar 60s!";
                    }
                    return isEnglish
                        ? "Waiting — hit to start the 60s chase!"
                        : "Aguardando — acerte p/ iniciar (60s)!";
                default:
                    return string.Empty;
            }
        }

        private static readonly HashSet<string> AllowedPlayableScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Scene_KharDun_CenarioA",
            "Scene_KharDun_CenarioB",
            "Scene_KharDun_CenarioC",
            "Scene_VaelMora",
            "Scene_SelvaVyr",
            "Scene_FerrumIX",
            "Scene_NoZero",
            "Scene_MiragemDeVidro",
            "Scene_FendaDestrocos",
            "Scene_EclipsePerpetuo",
            "Scene_MarDeNevoa",
            "Scene_CoracaoAnu",
            "Scene_DreamWorld"
        };

        private static readonly HashSet<string> ForbiddenScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PlanetDiscover",
            "Scene_MotherShip_Base",
            "Scene_Hangar_360",
            "Scene_AureaNexo",
            "SampleScene"
        };

        private static readonly Dictionary<string, int> DefaultSectorMonsterLevels =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "Scene_KharDun_CenarioA", 4 },
                { "Scene_KharDun_CenarioB", 11 },
                { "Scene_KharDun_CenarioC", 11 },
                { "Scene_VaelMora", 21 },
                { "Scene_FerrumIX", 28 },
                { "Scene_NoZero", 37 },
                { "Scene_MiragemDeVidro", 56 },
                { "Scene_SelvaVyr", 71 },
                { "Scene_FendaDestrocos", 79 },
                { "Scene_EclipsePerpetuo", 85 },
                { "Scene_MarDeNevoa", 89 },
                { "Scene_CoracaoAnu", 97 }
            };

        /// <summary>
        /// Verifica se a cena e o estado atual permitem o surgimento do Monstro Jackpot.
        /// Proibido em: modo Batalha de Esquadrões / Terra Nova, nave-mãe, hangar, voo espacial e menus.
        /// </summary>
        public static bool IsSceneAllowed(
            string sceneName,
            bool isSquadBattleActive,
            bool isTerraNovaActive,
            bool isSpaceFlightOrShipMode)
        {
            if (isSquadBattleActive || isTerraNovaActive || isSpaceFlightOrShipMode)
                return false;
            if (string.IsNullOrWhiteSpace(sceneName))
                return false;
            if (ForbiddenScenes.Contains(sceneName))
                return false;
            return AllowedPlayableScenes.Contains(sceneName);
        }

        public static bool CanAttemptRandomSpawn(float elapsedSinceLastSpawnSeconds, bool alreadyActiveInScene, bool isBlockedByUiOrCutscene)
        {
            if (alreadyActiveInScene || isBlockedByUiOrCutscene)
                return false;
            return elapsedSinceLastSpawnSeconds >= MinSpawnCooldownSeconds;
        }

        public static bool RollSpawnChance(double uniform01)
        {
            return uniform01 >= 0.0 && uniform01 < (double)(decimal)SpawnChancePerCheck;
        }

        public static int GetDefaultSectorMonsterLevel(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                return 1;
            return DefaultSectorMonsterLevels.TryGetValue(sceneName, out int level) ? level : 1;
        }

        /// <summary>
        /// Resolve o nível base dos monstros do setor atual usando a mediana dos níveis próximos (> 0),
        /// evitando distorção por um único chefe. Sem vizinhos válidos: Scene_DreamWorld usa o nível do herói,
        /// cenas conhecidas usam a média do catálogo e cenas desconhecidas caem para o nível do herói.
        /// </summary>
        public static int ResolveSectorMonsterLevel(
            string sceneName,
            IReadOnlyList<int> nearbyMonsterLevels,
            int fallbackHeroLevel)
        {
            if (nearbyMonsterLevels != null && nearbyMonsterLevels.Count > 0)
            {
                var valid = new List<int>(nearbyMonsterLevels.Count);
                for (int i = 0; i < nearbyMonsterLevels.Count; i++)
                {
                    int lv = nearbyMonsterLevels[i];
                    if (lv > 0)
                        valid.Add(lv);
                }

                if (valid.Count > 0)
                {
                    valid.Sort();
                    int mid = valid.Count / 2;
                    if ((valid.Count & 1) == 1)
                        return valid[mid];
                    return (int)(((long)valid[mid - 1] + valid[mid] + 1L) / 2L);
                }
            }

            if (string.Equals(sceneName, "Scene_DreamWorld", StringComparison.OrdinalIgnoreCase))
                return Math.Max(1, fallbackHeroLevel);

            if (!string.IsNullOrWhiteSpace(sceneName) &&
                DefaultSectorMonsterLevels.TryGetValue(sceneName, out int defaultLevel))
                return defaultLevel;

            return Math.Max(1, fallbackHeroLevel);
        }

        /// <summary>Coletor Dourado nasce sempre +3 níveis acima dos monstros do setor.</summary>
        public static int ComputeGoblinLevelForSector(int sectorMonsterLevel)
        {
            return Math.Max(1, sectorMonsterLevel) + SectorLevelBonus;
        }

        /// <summary>Defesa escalada real do Coletor Dourado (substitui o valor fixo antigo de 4).</summary>
        public static int ComputeDefenseForLevel(int goblinLevel)
        {
            return Math.Max(6, 4 + Math.Max(1, goblinLevel) * 2);
        }

        public static int ComputeMaxHpForLevel(int goblinLevel)
        {
            int lv = Math.Max(1, goblinLevel);
            int highTierBonus = lv > 15 ? (lv - 15) * 45 : 0;
            int baseHp = Math.Max(220, 180 + lv * 42 + highTierBonus);
            return Math.Max(1, (int)Math.Round(baseHp * PlanetDiscover.Core.Combat.ProgressionBalanceCurve.MonsterHpScaleMultiplier));
        }

        /// <summary>
        /// Quantos marcos de loot parcial (a cada 10% de HP perdido) foram cruzados entre hpBefore e hpAfter.
        /// Nunca excede 9 marcos parciais (o 10º é a morte, que dispara o Jackpot final).
        /// </summary>
        public static int CountCrossedHitLootMilestones(float maxHp, float hpBefore, float hpAfter)
        {
            if (maxHp <= 0.01f) return 0;
            float beforeLost = Math.Clamp((maxHp - hpBefore) / maxHp, 0f, 0.999f);
            float afterLost = Math.Clamp((maxHp - Math.Max(0f, hpAfter)) / maxHp, 0f, 0.999f);
            int beforeBucket = Math.Min(9, (int)Math.Floor(beforeLost / HitLootStepFraction));
            int afterBucket = Math.Min(9, (int)Math.Floor(afterLost / HitLootStepFraction));
            return Math.Max(0, afterBucket - beforeBucket);
        }

        /// <summary>Loot solto no chão enquanto o jogador bate no Coletor Dourado (proporcional ao dano).</summary>
        public static JackpotLootBundle ComputeIncrementalHitLoot(int mapLevel, int milestoneIndex, int seed)
        {
            int lv = Math.Max(1, mapLevel);
            var rng = new Random(unchecked(seed * 48611 + milestoneIndex * 9973 + lv * 313));
            var bundle = new JackpotLootBundle
            {
                SobAmount = Math.Max(25, 22 + lv * 10 + rng.Next(8, 26))
            };

            string[] ores = { "ore_iron", "ore_crystal", "ore_meteor" };
            string oreId = lv >= 8 && rng.NextDouble() < 0.35
                ? ores[2]
                : (rng.NextDouble() < 0.55 ? ores[1] : ores[0]);
            bundle.Items.Add(new RolledDropResult
            {
                ItemId = oreId,
                Quantity = rng.Next(1, 3),
                RarityTier = (EquipmentRarityTier)(oreId == "ore_meteor" ? 3 : (oreId == "ore_crystal" ? 2 : 1))
            });

            if (milestoneIndex % 2 == 0 || rng.NextDouble() < 0.55)
            {
                string potId = rng.NextDouble() < 0.35 ? "pot_heal_high" : (rng.NextDouble() < 0.65 ? "pot_heal" : "pot_mana");
                bundle.Items.Add(new RolledDropResult
                {
                    ItemId = potId,
                    Quantity = 1,
                    RarityTier = (EquipmentRarityTier)(potId == "pot_heal_high" ? 2 : 1)
                });
            }

            return bundle;
        }

        /// <summary>Explosão de Jackpot ao derrotar o Coletor Dourado antes do minuto acabar.</summary>
        public static JackpotLootBundle ComputeJackpotKillLoot(int mapLevel, int seed)
        {
            int lv = Math.Max(1, mapLevel);
            var rng = new Random(unchecked(seed * 73856093 + lv * 19349663));
            var bundle = new JackpotLootBundle
            {
                SobAmount = Math.Max(450, 320 + lv * 95 + rng.Next(60, 180))
            };

            // Minerais fartos
            bundle.Items.Add(new RolledDropResult { ItemId = "ore_crystal", Quantity = rng.Next(3, 6), RarityTier = (EquipmentRarityTier)2 });
            bundle.Items.Add(new RolledDropResult { ItemId = "ore_iron", Quantity = rng.Next(3, 6), RarityTier = (EquipmentRarityTier)1 });
            bundle.Items.Add(new RolledDropResult { ItemId = "ore_meteor", Quantity = rng.Next(2, 4), RarityTier = (EquipmentRarityTier)3 });

            // Poções valiosas
            string[] rarePots = { "pot_heal_high", "pot_mana_rare", "pot_fury_t1", "pot_panacea", "pot_vital_regen", "pot_supreme_anu" };
            bundle.Items.Add(new RolledDropResult { ItemId = "pot_heal_high", Quantity = rng.Next(2, 4), RarityTier = (EquipmentRarityTier)2 });
            bundle.Items.Add(new RolledDropResult { ItemId = rarePots[rng.Next(rarePots.Length)], Quantity = rng.Next(1, 3), RarityTier = (EquipmentRarityTier)3 });
            bundle.Items.Add(new RolledDropResult { ItemId = "pot_ct", Quantity = rng.Next(1, 3), RarityTier = (EquipmentRarityTier)2 });

            // Itens/equipamentos de destaque (Jackpot) escalando de T1/T2 até T6 nos planetas de nível alto (Lv 85–100)
            string[] gearPool;
            EquipmentRarityTier gearRarity;
            if (lv >= 85)
            {
                gearPool = new[] { "eq_t6_md_soberano", "eq_t6_hv_deus_muralha", "eq_t6_lt_luz_zero", "ring_prot_t6", "ring_dex_t6", "pot_supreme_anu" };
                gearRarity = EquipmentRarityTier.Unique;
            }
            else if (lv >= 75)
            {
                gearPool = new[] { "eq_t5_md_infinito", "eq_t5_hv_leviata", "eq_t5_lt_taquion", "ring_prot_t5", "ring_dex_t5", "pot_supreme_anu" };
                gearRarity = EquipmentRarityTier.UltraLegendary;
            }
            else if (lv >= 55)
            {
                gearPool = new[] { "eq_t4_md_constelacao", "eq_t4_hv_tita_solar", "eq_t4_lt_eclipse", "ring_prot_t4", "ring_dex_t4", "pot_supreme_anu" };
                gearRarity = EquipmentRarityTier.Legendary;
            }
            else if (lv >= 35)
            {
                gearPool = new[] { "eq_t3_md_arconte", "eq_t3_hv_fortaleza", "eq_t3_lt_lamina_luz", "ring_prot_t3", "ring_dex_t3", "pot_phoenix_serum" };
                gearRarity = EquipmentRarityTier.Epic;
            }
            else if (lv >= 6)
            {
                gearPool = new[] { "eq_t2_md_vanguarda", "ring_prot_t2", "ring_dex_t2", "eq_t2_hv_colosso", "pot_phoenix_serum" };
                gearRarity = EquipmentRarityTier.Epic;
            }
            else
            {
                gearPool = new[] { "eq_t1_md_explorador", "eq_t2_md_vanguarda", "ring_prot_t2", "ring_dex_t2", "item_medkit" };
                gearRarity = EquipmentRarityTier.Epic;
            }
            string gear1 = gearPool[rng.Next(gearPool.Length)];
            string gear2 = gearPool[rng.Next(gearPool.Length)];
            bundle.Items.Add(new RolledDropResult { ItemId = gear1, Quantity = 1, RarityTier = gearRarity });
            if (gear2 != gear1)
                bundle.Items.Add(new RolledDropResult { ItemId = gear2, Quantity = 1, RarityTier = gearRarity });

            return bundle;
        }

        private static readonly float[] FleeCandidateAnglesDeg =
        {
            0f, 25f, -25f, 52f, -52f, 85f, -85f, 118f, -118f, 150f, -150f, 180f
        };

        /// <summary>
        /// Fuga inteligente: escolhe a melhor direção andável para fugir do herói, evitando paredes e becos sem saída,
        /// com preferência suave pela direção anterior para evitar zigue-zague errático.
        /// </summary>
        public static (float dx, float dz) ChooseBestFleeDirection(
            float selfX,
            float selfZ,
            float heroX,
            float heroZ,
            float prevDirX,
            float prevDirZ,
            Func<float, float, bool> isWalkable)
        {
            float awayX = selfX - heroX;
            float awayZ = selfZ - heroZ;
            float len = (float)Math.Sqrt(awayX * awayX + awayZ * awayZ);
            if (len < 0.001f)
            {
                awayX = 1f;
                awayZ = 0f;
            }
            else
            {
                awayX /= len;
                awayZ /= len;
            }

            if (isWalkable == null)
                return (awayX, awayZ);

            float bestScore = float.NegativeInfinity;
            float bestX = awayX;
            float bestZ = awayZ;

            for (int i = 0; i < FleeCandidateAnglesDeg.Length; i++)
            {
                float rad = FleeCandidateAnglesDeg[i] * ((float)Math.PI / 180f);
                float cos = (float)Math.Cos(rad);
                float sin = (float)Math.Sin(rad);
                float cx = awayX * cos - awayZ * sin;
                float cz = awayX * sin + awayZ * cos;

                bool step0 = isWalkable(selfX + cx * 0.85f, selfZ + cz * 0.85f);
                if (!step0) continue;
                bool step1 = isWalkable(selfX + cx * 1.8f, selfZ + cz * 1.8f);
                if (!step1) continue;
                bool step2 = isWalkable(selfX + cx * 3.2f, selfZ + cz * 3.2f);
                bool step3 = isWalkable(selfX + cx * 4.6f, selfZ + cz * 4.6f);

                // Pontuação: quanto mais longe do herói + caminho livre à frente + continuidade suave
                float awayDot = cx * awayX + cz * awayZ;
                float prevDot = cx * prevDirX + cz * prevDirZ;
                float score = awayDot * 2.2f + (step2 ? 1.4f : 0f) + (step3 ? 0.9f : 0f) + prevDot * 0.45f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestX = cx;
                    bestZ = cz;
                }
            }

            return (bestX, bestZ);
        }

        public static string FormatCountdown(float remainingSeconds)
        {
            int sec = Math.Max(0, (int)Math.Ceiling(remainingSeconds));
            int m = sec / 60;
            int s = sec % 60;
            return $"{m:00}:{s:00}";
        }
    }
}
