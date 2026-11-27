using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// As 3 Arenas Paralelas Limpas de Combate da 1ª Fase (Khar-Dûn):
    /// - Mapa Inicial (Cenário A): 38×38m com 3 platôs táticos e rampas suaves.
    /// - Mapa do Boss (Cenário C): 42×42m com 2 terraços laterais longos + degrau norte (encontros E1..E5 e General Colosso de Pedra).
    /// - Arena GRANDE do BOSS: 60×60m com centro aberto gigante (36m livres) para correr do Bolão de Luz de 2s + 4 terraços altos para dano de altura!
    /// OBS: O Cenário B (Mapa das Torres / 4 Pilares) NÃO possui monstros e portanto NÃO possui arena de combate.
    /// </summary>
    public enum ParallelCombatArenaKind
    {
        KharDun_CenarioA = 0,
        KharDun_CenarioC = 1,
        KharDun_Boss = 2
    }

    [Serializable]
    public struct ArenaPoint3
    {
        public float X;
        public float Y;
        public float Z;

        public ArenaPoint3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    public sealed class ParallelArenaDescriptor
    {
        public ParallelCombatArenaKind Kind;
        public string SceneName;
        public string SceneAssetPath;
        public string FbxResourcePath;
        public float SizeMeters;
        public float PlayableHalfExtent;
        public int MaxPartySize;
        public string DisplayTitle;
        public string DisplaySubtitle;
    }

    [Serializable]
    public sealed class ParallelArenaReturnSnapshot
    {
        public string ReturnSceneName = "Scene_KharDun_CenarioA";
        public float ReturnHeroX;
        public float ReturnHeroY;
        public float ReturnHeroZ;
        public float ReturnHeroYawDegrees;

        public string EncounterSocketId = "";
        public string EnemySpeciesId = "khardun_scout_weak";
        public string EnemyDisplayName = "Batedor da Horda";
        public int EnemyLevel = 1;
        public int EnemyCount = 3;
        public MonsterCombatRank EnemyRank = MonsterCombatRank.Soldier;
        public ParallelCombatArenaKind ArenaKind = ParallelCombatArenaKind.KharDun_CenarioA;
        public bool IsFinalPhase1Boss;
    }

    /// <summary>
    /// Estado persistente em memória (na GameSession) do Sistema de Combate em Mundo Paralelo:
    /// mantém 100% da exploração, coordenadas do herói, inventário, XP e party intactos enquanto a luta
    /// (até 5 heróis soltando magias ao mesmo tempo!) ocorre na Arena Paralela Limpa.
    /// </summary>
    [Serializable]
    public sealed class ParallelCombatDimensionState
    {
        public bool IsInParallelCombat;
        public ParallelArenaReturnSnapshot ActiveEncounter;
        public bool HasPendingExplorationReturn;
        public bool LastBattleWon;
        public bool PendingPostBossDilemma;
        public int TotalParallelBattlesWon;

        public ParallelArenaDescriptor BeginParallelEncounter(ParallelArenaReturnSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            ActiveEncounter = snapshot;
            IsInParallelCombat = true;
            HasPendingExplorationReturn = false;
            LastBattleWon = false;
            PendingPostBossDilemma = false;
            return ParallelCombatDimensionSystem.GetDescriptor(snapshot.ArenaKind);
        }

        public ParallelArenaReturnSnapshot CompleteParallelBattle(bool playerWon)
        {
            IsInParallelCombat = false;
            LastBattleWon = playerWon;
            HasPendingExplorationReturn = ActiveEncounter != null;
            if (playerWon)
            {
                TotalParallelBattlesWon++;
                PendingPostBossDilemma = ActiveEncounter != null && ActiveEncounter.IsFinalPhase1Boss;
            }
            else
            {
                PendingPostBossDilemma = false;
            }
            return ActiveEncounter;
        }

        public ParallelArenaReturnSnapshot ConsumePendingExplorationReturn()
        {
            if (!HasPendingExplorationReturn) return null;
            HasPendingExplorationReturn = false;
            return ActiveEncounter;
        }

        public bool ConsumePendingPostBossDilemma()
        {
            if (!PendingPostBossDilemma) return false;
            PendingPostBossDilemma = false;
            return true;
        }
    }

    /// <summary>
    /// Catálogo autoritativo e matemática de elevação/posicionamento das 3 Arenas Paralelas de Combate da Fase 1.
    /// As fórmulas de relevo espelham 1:1 o script Blender `generate_khardun_parallel_arenas.py`.
    /// </summary>
    public static class ParallelCombatDimensionSystem
    {
        public const int MaxSupportedPartyHeroes = 5;

        public const string SceneArenaCenarioA = "Scene_Arena_KharDun_CenarioA";
        public const string SceneArenaCenarioC = "Scene_Arena_KharDun_CenarioC";
        public const string SceneArenaBoss = "Scene_Arena_KharDun_Boss";

        public static readonly ParallelArenaDescriptor[] Phase1Arenas =
        {
            new ParallelArenaDescriptor
            {
                Kind = ParallelCombatArenaKind.KharDun_CenarioA,
                SceneName = SceneArenaCenarioA,
                SceneAssetPath = "Assets/Scenes/" + SceneArenaCenarioA + ".unity",
                FbxResourcePath = "Models/KharDun/Arenas/arena_khardun_cenarioA",
                SizeMeters = 38.0f,
                PlayableHalfExtent = 15.2f,
                MaxPartySize = MaxSupportedPartyHeroes,
                DisplayTitle = "ARENA PARALELA · CRATERA DA NAVE",
                DisplaySubtitle = "Khar-Dûn · Cenário A (38×38m · 3 Platôs de Altura Tática)"
            },
            new ParallelArenaDescriptor
            {
                Kind = ParallelCombatArenaKind.KharDun_CenarioC,
                SceneName = SceneArenaCenarioC,
                SceneAssetPath = "Assets/Scenes/" + SceneArenaCenarioC + ".unity",
                FbxResourcePath = "Models/KharDun/Arenas/arena_khardun_cenarioC",
                SizeMeters = 42.0f,
                PlayableHalfExtent = 17.0f,
                MaxPartySize = MaxSupportedPartyHeroes,
                DisplayTitle = "ARENA PARALELA · RAÍZES DE KOOR",
                DisplaySubtitle = "Khar-Dûn · Cenário C (42×42m · Terraços Laterais & Combate de General)"
            },
            new ParallelArenaDescriptor
            {
                Kind = ParallelCombatArenaKind.KharDun_Boss,
                SceneName = SceneArenaBoss,
                SceneAssetPath = "Assets/Scenes/" + SceneArenaBoss + ".unity",
                FbxResourcePath = "Models/KharDun/Arenas/arena_khardun_boss",
                SizeMeters = 60.0f,
                PlayableHalfExtent = 25.8f,
                MaxPartySize = MaxSupportedPartyHeroes,
                DisplayTitle = "ARENA DO BOSS · COVIL DO CARANGUEJO CÓSMICO",
                DisplaySubtitle = "Arena Gigante (60×60m · Espaço Aberto para Esquivar do Bolão de Luz 2s + 4 Terraços Altos)"
            }
        };

        public static ParallelArenaDescriptor GetDescriptor(ParallelCombatArenaKind kind)
        {
            for (int i = 0; i < Phase1Arenas.Length; i++)
            {
                if (Phase1Arenas[i].Kind == kind)
                    return Phase1Arenas[i];
            }
            return Phase1Arenas[0];
        }

        /// <summary>
        /// Mapeia a cena de exploração + tipo de encontro para uma das 3 Arenas Paralelas da Fase 1.
        /// Cenário B (Mapa das Torres) não possui monstros — retorna false se consultado para combate.
        /// </summary>
        public static bool TryResolveArenaKindForExplorationScene(
            string explorationSceneName,
            bool isBossEncounter,
            out ParallelCombatArenaKind kind)
        {
            if (isBossEncounter)
            {
                kind = ParallelCombatArenaKind.KharDun_Boss;
                return true;
            }
            if (string.Equals(explorationSceneName, "Scene_KharDun_CenarioB", StringComparison.OrdinalIgnoreCase))
            {
                kind = ParallelCombatArenaKind.KharDun_CenarioA;
                return false; // O Mapa das Torres NÃO tem bixos!
            }
            if (string.Equals(explorationSceneName, "Scene_KharDun_CenarioC", StringComparison.OrdinalIgnoreCase))
            {
                kind = ParallelCombatArenaKind.KharDun_CenarioC;
                return true;
            }
            kind = ParallelCombatArenaKind.KharDun_CenarioA;
            return true;
        }

        /// <summary>
        /// Amostra a altura exata (Y em metros) dos relevos esculpidos no Blender para cada uma das 3 arenas.
        /// Sincronizado 1:1 com `generate_khardun_parallel_arenas.py`.
        /// </summary>
        public static float SampleArenaElevationMeters(ParallelCombatArenaKind kind, float x, float z)
        {
            float h = 0f;
            switch (kind)
            {
                case ParallelCombatArenaKind.KharDun_CenarioA:
                    h = Math.Max(h, PlateauHeight(x, z, -8.5f,  6.5f, 4.2f, 3.6f, 1.35f, 3.0f));
                    h = Math.Max(h, PlateauHeight(x, z,  9.0f, -6.0f, 4.5f, 3.4f, 1.80f, 3.2f));
                    h = Math.Max(h, PlateauHeight(x, z,  0.0f,  0.0f, 3.0f, 2.6f, 0.75f, 2.6f));
                    return h;

                case ParallelCombatArenaKind.KharDun_CenarioC:
                    h = Math.Max(h, PlateauHeight(x, z, -11.0f,  0.0f, 3.8f, 8.5f, 1.25f, 3.2f));
                    h = Math.Max(h, PlateauHeight(x, z,  11.0f,  2.5f, 3.8f, 7.0f, 1.85f, 3.4f));
                    h = Math.Max(h, PlateauHeight(x, z,   0.0f, 10.5f, 6.0f, 3.0f, 0.95f, 2.8f));
                    return h;

                case ParallelCombatArenaKind.KharDun_Boss:
                    h = Math.Max(h, PlateauHeight(x, z, -18.5f,  14.0f, 5.5f, 5.0f, 1.45f, 4.0f));
                    h = Math.Max(h, PlateauHeight(x, z,  18.5f,  14.0f, 5.5f, 5.0f, 2.05f, 4.2f));
                    h = Math.Max(h, PlateauHeight(x, z, -18.5f, -14.0f, 5.5f, 5.0f, 1.85f, 4.0f));
                    h = Math.Max(h, PlateauHeight(x, z,  18.5f, -14.0f, 5.5f, 5.0f, 1.35f, 4.0f));
                    h = Math.Max(h, PlateauHeight(x, z,   0.0f,  19.5f, 7.5f, 3.2f, 1.15f, 3.5f));
                    return h;

                default:
                    return 0f;
            }
        }

        /// <summary>
        /// Multiplicador tático real de dano por vantagem de altura (relevos esculpidos no Blender):
        /// - Atacar de cima (+0.50m a +2.00m): bônus de +10% até +30% de dano!
        /// - Atacar de baixo (-0.50m a -2.00m): penalidade de -8% até -20% de dano.
        /// </summary>
        public static float ComputeHeightAdvantageMultiplier(float attackerY, float defenderY)
        {
            float delta = attackerY - defenderY;
            if (Math.Abs(delta) < 0.35f) return 1.0f;
            if (delta > 0f)
            {
                float t = Math.Min(1.0f, (delta - 0.35f) / 1.45f);
                return 1.10f + 0.20f * t; // +10% .. +30%
            }
            else
            {
                float t = Math.Min(1.0f, (-delta - 0.35f) / 1.45f);
                return 0.92f - 0.12f * t; // -8% .. -20%
            }
        }

        /// <summary>
        /// Formação limpa e espaçada para até 5 Heróis (Party completa soltando magias sem colisões nem bugs!).
        /// </summary>
        public static List<ArenaPoint3> GetPartySpawnPositions(ParallelCombatArenaKind kind, int partyCount)
        {
            int count = Math.Max(1, Math.Min(MaxSupportedPartyHeroes, partyCount));
            float baseZ = kind == ParallelCombatArenaKind.KharDun_Boss ? -14.5f : -9.5f;
            float spacingX = kind == ParallelCombatArenaKind.KharDun_Boss ? 3.8f : 3.1f;

            var list = new List<ArenaPoint3>(count);
            float startX = -0.5f * (count - 1) * spacingX;
            for (int i = 0; i < count; i++)
            {
                float x = startX + i * spacingX;
                // Leve arco tático: tanque/líder à frente, magos/suportes ligeiramente recuados
                float arcOffset = (i == count / 2) ? 1.4f : -Math.Abs(i - (count - 1) * 0.5f) * 0.65f;
                float z = baseZ + arcOffset;
                float y = SampleArenaElevationMeters(kind, x, z);
                list.Add(new ArenaPoint3(x, y, z));
            }
            return list;
        }

        /// <summary>
        /// Formação de inimigos ou do BOSS na extremidade oposta da Arena Paralela.
        /// </summary>
        public static List<ArenaPoint3> GetEnemySpawnPositions(ParallelCombatArenaKind kind, int enemyCount, bool isBoss)
        {
            if (isBoss)
            {
                float bz = kind == ParallelCombatArenaKind.KharDun_Boss ? 10.5f : 7.5f;
                float by = SampleArenaElevationMeters(kind, 0f, bz);
                return new List<ArenaPoint3> { new ArenaPoint3(0f, by, bz) };
            }

            int count = Math.Max(1, Math.Min(6, enemyCount));
            float baseZ = kind == ParallelCombatArenaKind.KharDun_Boss ? 11.5f : 8.5f;
            float spacingX = 3.4f;
            float startX = -0.5f * (count - 1) * spacingX;
            var list = new List<ArenaPoint3>(count);
            for (int i = 0; i < count; i++)
            {
                float x = startX + i * spacingX;
                float z = baseZ + ((i % 2 == 0) ? 0f : 1.6f);
                float y = SampleArenaElevationMeters(kind, x, z);
                list.Add(new ArenaPoint3(x, y, z));
            }
            return list;
        }

        private static float Smoothstep(float edge0, float edge1, float x)
        {
            if (Math.Abs(edge1 - edge0) < 0.0001f) return x >= edge1 ? 1f : 0f;
            float t = Math.Max(0f, Math.Min(1f, (x - edge0) / (edge1 - edge0)));
            return t * t * (3f - 2f * t);
        }

        private static float PlateauHeight(float x, float z, float cx, float cz, float rx, float rz, float h, float rampWidth)
        {
            float dx = Math.Max(0f, Math.Abs(x - cx) - rx);
            float dz = Math.Max(0f, Math.Abs(z - cz) - rz);
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            if (dist >= rampWidth) return 0f;
            return h * (1f - Smoothstep(0f, rampWidth, dist));
        }
    }
}
