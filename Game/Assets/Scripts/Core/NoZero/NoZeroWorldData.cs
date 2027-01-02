using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.NoZero
{
    public enum NoZeroZoneId
    {
        Zone04a_PracaOnzeMinutos = 0,
        Zone04b_AvenidaDosReflexos = 1,
        Zone04c_BastilhaServidores = 2,
        Zone04d_TorreMetronomo = 3
    }

    public enum NoZeroAssetCategory
    {
        Structure = 0,
        Bridge = 1,
        Monolith = 2,
        Tech = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum NoZeroInteractKind
    {
        None = 0,
        Checkpoint = 1,
        RheaCompanion = 2,
        SolenneDilemma = 3,
        FrequencyTowerLow = 4,
        FrequencyTowerMid = 5,
        FrequencyTowerHigh = 6,
        MetronomePhaseGate = 7,
        HarmonicHealStation = 8,
        TreasureChest = 9,
        SuperChest = 10,
        PastCrystalAltar = 11,
        MothershipExtractionPad = 12
    }

    public sealed class NoZeroAssetSlotSpec
    {
        public string SlotId;
        public NoZeroAssetCategory Category;
        public string DropInResourcePath;
        public string FallbackResourcePath;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float YawDegrees;
        public float Scale = 1f;
        public float ExpectedSizeX = 4f;
        public float ExpectedSizeY = 4f;
        public float ExpectedSizeZ = 4f;
        public bool SolidCollider;
        public bool AutoFitHeight = true;
        public NoZeroInteractKind InteractKind = NoZeroInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.2f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != NoZeroInteractKind.None;
    }

    public sealed class NoZeroEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public NoZeroZoneId Zone;
        public int Level;
        public bool IsMiniBoss;
        public bool IsFinalBoss;
        public bool IsHordeReinforcement;
        public float PosX;
        public float PosZ;
        public float PatrolRadius;
        public string DropInModelPath;
        public string FallbackModelPath;
        public float VisualHeightMeters;
    }

    /// <summary>
    /// Planta analítica 100% C# puro (zero UnityEngine) da <b>4ª Fase — Nó-Zero (2000m × 2000m)</b>:
    /// topologia <b>4 Anéis Giroscópicos Concêntricos Flutuantes</b> (<see cref="OpenWorldTopologyKind.ConcentricOrbitalGyroscopeRings"/>):
    /// - <b>Anel de Patrulha Orbital Externo (4º Anel)</b> (<c>R = 620..820m</c>, <c>Y = -2m</c>): 360° caminhável ligado ao Anel Externo por 4 Pontes Cardeais (N/S/L/O);
    /// - <b>Anel Externo</b> (<c>R = 388..446m</c>, <c>Y = 0m</c>): 360° caminhável (Doca de Memória SO, Distrito do Loop 11:00 NO, Jardins de Hologramas SE, Arquivo de Servidores NE);
    /// - <b>Anel Médio</b> (<c>R = 214..266m</c>, <c>Y = +10m</c>): 360° caminhável ligado ao Externo por 4 Rampas Crono (N/S/L/O) (Avenida do Metrônomo Oeste &amp; Câmara de Solenne Leste);
    /// - <b>Disco Central do Santuário</b> (<c>R = 0..72m</c>, <c>Y = +22m</c>): Arena de Sentinela do Ontem (<c>R = 56m</c>) ligada ao Médio por 4 Pontes Douradas de Dados (N/S/L/O).
    /// </summary>
    public static class NoZeroWorldData
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.ConcentricOrbitalGyroscopeRings;
        public const float HalfExtentMeters = 1000f; // -1000m .. +1000m (2000m × 2000m)

        // Geometria canônica dos 4 anéis giroscópicos concêntricos (anéis internos R<=446m 100% preservados)
        public const float PatrolRingInnerRadius = 620f;
        public const float PatrolRingOuterRadius = 820f;
        public const float PatrolRingY = -2f;
        public const float PatrolBridgeHalfWidth = 20f;

        public const float OuterRingInnerRadius = 388f;
        public const float OuterRingOuterRadius = 446f;
        public const float OuterRingY = 0f;

        public const float MiddleRingInnerRadius = 214f;
        public const float MiddleRingOuterRadius = 266f;
        public const float MiddleRingY = 10f;

        public const float CentralDiscRadius = 72f;
        public const float CentralDiscY = 22f;

        public const float RampHalfWidth = 20f;
        public const float BridgeHalfWidth = 18f;

        public const float DefaultSpawnX = -300f;
        public const float DefaultSpawnZ = -295f;
        public const float ArenaCenterX = 0f;
        public const float ArenaCenterZ = 0f;
        public const float ArenaRadius = 56f;

        // 2 Checkpoints adicionais para Fast-Travel [M] (preservando os 3 IDs originais em NoZeroIds)
        public const string Checkpoint04LoopDistrictId = "cp_nozero_04_loop_district";
        public const string Checkpoint05ServerArchiveId = "cp_nozero_05_server_archive";

        public static string GetZoneDisplayName(NoZeroZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case NoZeroZoneId.Zone04a_PracaOnzeMinutos:
                    return english ? "04a · Memory Dock & 11:00 Loop" : "04a · Doca de Memória & Loop 11:00";
                case NoZeroZoneId.Zone04b_AvenidaDosReflexos:
                    return english ? "04b · Metronome Ave & Solenne" : "04b · Avenida do Metrônomo & Solenne";
                case NoZeroZoneId.Zone04c_BastilhaServidores:
                    return english ? "04c · Server Archive & Holograms" : "04c · Arquivo de Servidores & Hologramas";
                case NoZeroZoneId.Zone04d_TorreMetronomo:
                    return english ? "04d · Central Clockmaker Sanctuary" : "04d · Santuário Relojoeiro Central";
                default:
                    return "Nó-Zero";
            }
        }

        public static NoZeroZoneId ClassifyZone(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            if (r <= 145f) return NoZeroZoneId.Zone04d_TorreMetronomo;
            if (r <= 325f) return NoZeroZoneId.Zone04b_AvenidaDosReflexos;
            return x <= 0f ? NoZeroZoneId.Zone04a_PracaOnzeMinutos : NoZeroZoneId.Zone04c_BastilhaServidores;
        }

        /// <summary>
        /// Verifica se um passo cruza o perímetro da Barreira de Fase ao redor do Santuário Relojoeiro Central.
        /// </summary>
        public static bool IsCrossingPhaseBarrier(float curX, float curZ, float nextX, float nextZ)
        {
            float curR = (float)Math.Sqrt(curX * curX + curZ * curZ);
            float nextR = (float)Math.Sqrt(nextX * nextX + nextZ * nextZ);
            return curR >= 71.5f && nextR < 74.5f;
        }

        public static bool IsTemporalRiftVoid(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            // Fosso abissal entre o Disco Central e o Anel Médio
            if (r > CentralDiscRadius + 3f && r < MiddleRingInnerRadius - 3f) return true;
            // Fosso abissal entre o Anel Médio e o Anel Externo
            if (r > MiddleRingOuterRadius + 3f && r < OuterRingInnerRadius - 3f) return true;
            // Fosso abissal entre o Anel Externo e o 4º Anel de Patrulha Orbital
            if (r > OuterRingOuterRadius + 3f && r < PatrolRingInnerRadius - 3f) return true;
            // Abismo exterior aberto
            if (r > PatrolRingOuterRadius + 6f) return true;
            return false;
        }

        public static bool IsOpticFiberTrench(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            // Anéis luminosos de fibra óptica flanqueando os decks
            if (Math.Abs(r - (OuterRingInnerRadius - 2f)) < 6f) return true;
            if (Math.Abs(r - (MiddleRingInnerRadius - 2f)) < 6f) return true;
            if (Math.Abs(r - (CentralDiscRadius + 4f)) < 5f) return true;
            if (Math.Abs(r - (PatrolRingInnerRadius - 2f)) < 6f) return true;
            if (Math.Abs(r - (PatrolRingOuterRadius + 4f)) < 6f) return true;
            return false;
        }

        /// <summary>
        /// Amostra a altura caminhável oficial <c>Y</c> dos 4 anéis concêntricos, 4 pontes de patrulha, 4 rampas crono e 4 pontes douradas.
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -18f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            float r = (float)Math.Sqrt(x * x + z * z);

            // 1. 4º Anel de Patrulha Orbital Externo 360° (R = 620..820m, Y = -2m)
            if (r >= PatrolRingInnerRadius && r <= PatrolRingOuterRadius)
                TryPlate(PatrolRingY);

            // 2. Anel Externo 360° (R = 388..446m, Y = 0m)
            if (r >= OuterRingInnerRadius && r <= OuterRingOuterRadius)
                TryPlate(OuterRingY);

            // 3. Anel Médio 360° (R = 214..266m, Y = +10m)
            if (r >= MiddleRingInnerRadius && r <= MiddleRingOuterRadius)
                TryPlate(MiddleRingY);

            // 4. Disco Central do Santuário (R = 0..72m, Y = +22m)
            if (r <= CentralDiscRadius)
                TryPlate(CentralDiscY);

            // 5. Quatro Pontes Cardeais de Patrulha (Anel Externo R=446m -> 4º Anel R=620m, N/S/L/O, Y = 0m -> -2m)
            if (TrySampleCardinalSpan(x, z, PatrolRingInnerRadius + 6f, OuterRingOuterRadius - 6f, PatrolRingY, OuterRingY, PatrolBridgeHalfWidth, out float py))
                TryPlate(py);

            // 6. Quatro Rampas Crono (Anel Externo -> Anel Médio, N/S/L/O, Y = 0m -> +10m)
            if (TrySampleCardinalSpan(x, z, OuterRingInnerRadius + 6f, MiddleRingOuterRadius - 6f, OuterRingY, MiddleRingY, RampHalfWidth, out float ry))
                TryPlate(ry);

            // 7. Quatro Pontes Douradas de Dados (Anel Médio -> Disco Central, N/S/L/O, Y = +10m -> +22m)
            if (TrySampleCardinalSpan(x, z, MiddleRingInnerRadius + 6f, CentralDiscRadius - 4f, MiddleRingY, CentralDiscY, BridgeHalfWidth, out float by))
                TryPlate(by);

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        /// <summary>
        /// Altura visual do abismo crono sob os 4 anéis flutuantes.
        /// Mantém o abismo abaixo de -18m fora de R=470m com queda acentuada de borda entre 900..985m (sem paredão!).
        /// </summary>
        public static float SampleTerrainVisualY(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            float fbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.008f, z * 0.008f, seed: 404, octaves: 4);
            float ripples = (fbm - 0.5f) * 6.0f + (float)(Math.Sin(r * 0.032) * 1.4);

            // Abismo profundo sob os 4 anéis flutuantes (R <= 900m) + queda de borda 900..985m
            float midAbyssSlope = Math.Max(0f, Math.Min(r, 900f) - 440f) * 0.012f;
            float borderT = Clamp01((r - 900f) / 85f);
            float borderDrop = borderT * borderT * (3f - 2f * borderT) * 28f + Math.Max(0f, r - 985f) * 0.08f;
            float outerDrop = midAbyssSlope + borderDrop;
            float baseDepth = -14.5f - outerDrop;
            float y = baseDepth + ripples;

            if (r >= 470f)
                y = Math.Min(y, -18.5f - midAbyssSlope * 0.45f - borderDrop * 0.65f);

            return y;
        }

        public static List<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new List<PlanetaryHabitatDef>
            {
                new PlanetaryHabitatDef
                {
                    Id = "nozero_hab_memory_dock",
                    NamePt = "Doca de Memória",
                    NameEn = "Memory Dock",
                    SubtitlePt = "Ancoradouro temporal seguro · SO",
                    SubtitleEn = "Safe temporal landing dock · SW",
                    CenterX = -300f, CenterZ = -295f, RadiusX = 118f, RadiusZ = 118f,
                    PrimaryElevationY = OuterRingY, MinLevel = 30, MaxLevel = 31,
                    EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                    FogTintRgb = new HabitatRgb(0.03f, 0.08f, 0.16f),
                    GroundTintRgb = new HabitatRgb(0.12f, 0.20f, 0.32f),
                    LightTintRgb = new HabitatRgb(0.32f, 0.80f, 1.00f),
                    NativeSpeciesIds = new[] { NoZeroIds.CrystalCrabSpeciesId },
                    ExplorerXpReward = 260, ExplorerDustReward = 30, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "nozero_hab_loop_1100_district",
                    NamePt = "Distrito do Loop 11:00",
                    NameEn = "11:00 Loop Residential District",
                    SubtitlePt = "Avenida congelada no último minuto · NO",
                    SubtitleEn = "District frozen at the final minute · NW",
                    CenterX = -300f, CenterZ = 295f, RadiusX = 122f, RadiusZ = 122f,
                    PrimaryElevationY = OuterRingY, MinLevel = 30, MaxLevel = 31,
                    EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                    FogTintRgb = new HabitatRgb(0.08f, 0.04f, 0.16f),
                    GroundTintRgb = new HabitatRgb(0.18f, 0.12f, 0.28f),
                    LightTintRgb = new HabitatRgb(0.76f, 0.38f, 1.00f),
                    NativeSpeciesIds = new[] { NoZeroIds.CrystalCrabSpeciesId, NoZeroIds.LoopWraithSpeciesId },
                    ExplorerXpReward = 340, ExplorerDustReward = 40
                },
                new PlanetaryHabitatDef
                {
                    Id = "nozero_hab_hologram_gardens",
                    NamePt = "Jardins de Hologramas Quebrados",
                    NameEn = "Shattered Hologram Gardens",
                    SubtitlePt = "Refrações e estátuas de luz · SE",
                    SubtitleEn = "Refractions & light statues · SE",
                    CenterX = 300f, CenterZ = -295f, RadiusX = 122f, RadiusZ = 122f,
                    PrimaryElevationY = OuterRingY, MinLevel = 30, MaxLevel = 31,
                    EnvironmentEffect = HabitatEnvironmentEffect.MirageRefraction,
                    FogTintRgb = new HabitatRgb(0.16f, 0.04f, 0.14f),
                    GroundTintRgb = new HabitatRgb(0.28f, 0.10f, 0.26f),
                    LightTintRgb = new HabitatRgb(0.98f, 0.28f, 0.78f),
                    NativeSpeciesIds = new[] { NoZeroIds.CrystalCrabSpeciesId, NoZeroIds.LoopWraithSpeciesId },
                    ExplorerXpReward = 380, ExplorerDustReward = 45
                },
                new PlanetaryHabitatDef
                {
                    Id = "nozero_hab_server_archive",
                    NamePt = "Arquivo Submerso de Servidores",
                    NameEn = "Submerged Server Archive",
                    SubtitlePt = "Bastilha quântica do Paladino · NE",
                    SubtitleEn = "Quantum bastion of the Paladin · NE",
                    CenterX = 300f, CenterZ = 295f, RadiusX = 126f, RadiusZ = 126f,
                    PrimaryElevationY = OuterRingY, MinLevel = 30, MaxLevel = 42,
                    EnvironmentEffect = HabitatEnvironmentEffect.IonicStormSquall,
                    FogTintRgb = new HabitatRgb(0.02f, 0.14f, 0.20f),
                    GroundTintRgb = new HabitatRgb(0.06f, 0.24f, 0.32f),
                    LightTintRgb = new HabitatRgb(0.10f, 0.96f, 0.96f),
                    NativeSpeciesIds = new[] { NoZeroIds.LoopWraithSpeciesId, NoZeroIds.AbyssalPaladinSpeciesId },
                    ExplorerXpReward = 460, ExplorerDustReward = 55
                },
                new PlanetaryHabitatDef
                {
                    Id = "nozero_hab_metronome_avenue",
                    NamePt = "Avenida do Metrônomo",
                    NameEn = "Metronome Avenue",
                    SubtitlePt = "Anel médio oeste e ressonadores · Oeste",
                    SubtitleEn = "Middle ring west & resonators · West",
                    CenterX = -240f, CenterZ = 0f, RadiusX = 108f, RadiusZ = 148f,
                    PrimaryElevationY = MiddleRingY, MinLevel = 36, MaxLevel = 38,
                    EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                    FogTintRgb = new HabitatRgb(0.04f, 0.09f, 0.20f),
                    GroundTintRgb = new HabitatRgb(0.12f, 0.20f, 0.36f),
                    LightTintRgb = new HabitatRgb(0.34f, 0.72f, 1.00f),
                    NativeSpeciesIds = new[] { NoZeroIds.CrystalCrabSpeciesId, NoZeroIds.LoopWraithSpeciesId },
                    ExplorerXpReward = 420, ExplorerDustReward = 50
                },
                new PlanetaryHabitatDef
                {
                    Id = "nozero_hab_solenne_chamber",
                    NamePt = "Câmara da Violinista Solenne",
                    NameEn = "Violinist Solenne's Chamber",
                    SubtitlePt = "Santuário harmônico · Anel Médio Leste",
                    SubtitleEn = "Harmonic sanctuary · Middle Ring East",
                    CenterX = 240f, CenterZ = 0f, RadiusX = 108f, RadiusZ = 148f,
                    PrimaryElevationY = MiddleRingY, MinLevel = 36, MaxLevel = 38,
                    EnvironmentEffect = HabitatEnvironmentEffect.PenumbraHarmony,
                    FogTintRgb = new HabitatRgb(0.16f, 0.09f, 0.08f),
                    GroundTintRgb = new HabitatRgb(0.28f, 0.20f, 0.18f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.70f, 0.44f),
                    NativeSpeciesIds = new[] { NoZeroIds.LoopWraithSpeciesId },
                    ExplorerXpReward = 440, ExplorerDustReward = 52, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "nozero_hab_central_sanctuary",
                    NamePt = "Santuário Relojoeiro Central",
                    NameEn = "Central Clockmaker Sanctuary",
                    SubtitlePt = "Disco da Sentinela do Ontem · Centro",
                    SubtitleEn = "Sentinel of Yesterday's Disc · Center",
                    CenterX = 0f, CenterZ = 0f, RadiusX = 96f, RadiusZ = 96f,
                    PrimaryElevationY = CentralDiscY, MinLevel = 41, MaxLevel = 44,
                    EnvironmentEffect = HabitatEnvironmentEffect.ZeroGLowGravity,
                    FogTintRgb = new HabitatRgb(0.14f, 0.08f, 0.04f),
                    GroundTintRgb = new HabitatRgb(0.28f, 0.20f, 0.12f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.78f, 0.32f),
                    NativeSpeciesIds = new[] { NoZeroIds.PrismArchitectBossId },
                    ExplorerXpReward = 620, ExplorerDustReward = 85
                }
            };
        }

        public static List<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new List<HabitatLoreShrineDef>
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "nozero_shrine_01_dock",
                    HabitatId = "nozero_hab_memory_dock",
                    PosX = -270f, PosZ = -322f,
                    TitlePt = "Estela de Chegada · 10:49",
                    TitleEn = "Arrival Stele · 10:49",
                    LoreTextPt = "Onze minutos antes do apagão, toda memória ancorada nesta doca começou a se repetir.",
                    LoreTextEn = "Eleven minutes before the blackout, every memory moored here began to loop.",
                    FallbackModelPath = "Models/AureaNexo/Props/prop_crystal_lantern_cage"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "nozero_shrine_02_loop1100",
                    HabitatId = "nozero_hab_loop_1100_district",
                    PosX = -272f, PosZ = 324f,
                    TitlePt = "Relógio Imóvel do Distrito",
                    TitleEn = "District Frozen Clock",
                    LoreTextPt = "Os ponteiros marcavam 11:00 quando os moradores aceitaram esquecer o amanhã.",
                    LoreTextEn = "The hands struck 11:00 when the residents agreed to forget tomorrow.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "nozero_shrine_03_gardens",
                    HabitatId = "nozero_hab_hologram_gardens",
                    PosX = 324f, PosZ = -268f,
                    TitlePt = "Prisma dos Jardins Quebrados",
                    TitleEn = "Broken Gardens Prism",
                    LoreTextPt = "Cada holograma partido guarda o eco de uma conversa que nunca teve despedida.",
                    LoreTextEn = "Every cracked hologram keeps the echo of a conversation without a goodbye.",
                    FallbackModelPath = "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "nozero_shrine_04_servers",
                    HabitatId = "nozero_hab_server_archive",
                    PosX = 268f, PosZ = 322f,
                    TitlePt = "Terminal do Arquivo Submerso",
                    TitleEn = "Submerged Archive Terminal",
                    LoreTextPt = "Três bilhões de instantes foram compactados aqui para manter o metrônomo estável.",
                    LoreTextEn = "Three billion instants were compressed here to hold the metronome steady.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "nozero_shrine_05_metronome",
                    HabitatId = "nozero_hab_metronome_avenue",
                    PosX = -238f, PosZ = 44f,
                    TitlePt = "Diapasão da Avenida Média",
                    TitleEn = "Middle Avenue Tuning Fork",
                    LoreTextPt = "Grave, Médio e Agudo: a sinfonia completa abre uma brecha limpa na barreira.",
                    LoreTextEn = "Low, Mid, and High: the complete symphony cuts a clean breach through the barrier.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "nozero_shrine_06_solenne",
                    HabitatId = "nozero_hab_solenne_chamber",
                    PosX = 240f, PosZ = 52f,
                    TitlePt = "Partitura de Solenne",
                    TitleEn = "Solenne's Score",
                    LoreTextPt = "Uma única nota fora de compasso basta para libertar o Disco Central do silêncio.",
                    LoreTextEn = "A single off-beat note is enough to free the Central Disc from silence.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                }
            };
        }

        public static List<NoZeroAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<NoZeroAssetSlotSpec>(120);

            void AddSlot(
                string id, NoZeroAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                NoZeroInteractKind interact = NoZeroInteractKind.None,
                string refId = "", float radius = 4.5f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new NoZeroAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{NoZeroIds.DropInModelsRoot}/{dropIn}",
                    FallbackResourcePath = fallback,
                    PosX = x,
                    PosY = y,
                    PosZ = z,
                    YawDegrees = yaw,
                    ExpectedSizeX = sx,
                    ExpectedSizeY = sy,
                    ExpectedSizeZ = sz,
                    SolidCollider = solid,
                    InteractKind = interact,
                    InteractRefId = refId,
                    InteractRadiusMeters = radius,
                    DisplayNamePt = namePt,
                    DisplayNameEn = nameEn
                });
            }

            // =========================================================================
            // 1. INTERAGÍVEIS [F] OFICIAIS (100% visual 3D real < 24m)
            // =========================================================================
            // 5 Checkpoints Monólitos (preserva os 3 IDs originais + 2 novos para Fast-Travel [M])
            AddSlot("CP_01_Plaza11Min", NoZeroAssetCategory.Interactive,
                "Props/checkpoint_nozero_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -318f, -278f, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                NoZeroInteractKind.Checkpoint, NoZeroIds.Checkpoint01Plaza, 4.4f,
                "Ativar Checkpoint · Doca de Memória", "Activate Checkpoint · Memory Dock");

            AddSlot("CP_04_LoopDistrict", NoZeroAssetCategory.Interactive,
                "Props/checkpoint_nozero_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -296f, 296f, 135f, 2.6f, 3.0f, 2.6f, solid: true,
                NoZeroInteractKind.Checkpoint, Checkpoint04LoopDistrictId, 4.4f,
                "Ativar Checkpoint · Distrito do Loop 11:00", "Activate Checkpoint · 11:00 Loop District");

            AddSlot("CP_05_ServerArchive", NoZeroAssetCategory.Interactive,
                "Props/checkpoint_nozero_monolith", "Prefabs/World/PD_CheckpointMonolith",
                286f, 304f, -135f, 2.6f, 3.0f, 2.6f, solid: true,
                NoZeroInteractKind.Checkpoint, Checkpoint05ServerArchiveId, 4.4f,
                "Ativar Checkpoint · Arquivo de Servidores", "Activate Checkpoint · Server Archive");

            AddSlot("CP_02_MirrorAvenue", NoZeroAssetCategory.Interactive,
                "Props/checkpoint_nozero_monolith", "Prefabs/World/PD_CheckpointMonolith",
                238f, -28f, -90f, 2.6f, 3.0f, 2.6f, solid: true,
                NoZeroInteractKind.Checkpoint, NoZeroIds.Checkpoint02Avenue, 4.4f,
                "Ativar Checkpoint · Câmara de Solenne", "Activate Checkpoint · Solenne's Chamber");

            AddSlot("CP_03_MetronomeTower", NoZeroAssetCategory.Interactive,
                "Props/checkpoint_nozero_monolith", "Prefabs/World/PD_CheckpointMonolith",
                0f, -238f, 0f, 2.6f, 3.0f, 2.6f, solid: true,
                NoZeroInteractKind.Checkpoint, NoZeroIds.Checkpoint03Metronome, 4.4f,
                "Ativar Checkpoint · Santuário Sul", "Activate Checkpoint · South Sanctuary Gate");

            // Pad de Extração para a Nave-Mãe (Doca de Memória SO)
            AddSlot("Beacon_MothershipExtract", NoZeroAssetCategory.Interactive,
                "Tech/beacon_nozero_extraction_pad", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                -314f, -310f, 45f, 3.4f, 4.6f, 3.4f, solid: true,
                NoZeroInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar à Nave-Mãe Planetária", "Return to Planetary Mothership");

            // Herói Lendário: Rhea Voss (Doca de Memória SO)
            AddSlot("NPC_RheaVoss", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_rhea_voss", "Models/Characters/Legendaries/Legendary_06_RheaVoss",
                -284f, -288f, -135f, 1.0f, 1.85f, 1.0f, solid: false,
                NoZeroInteractKind.RheaCompanion, NoZeroIds.RheaHeroKey, 4.6f,
                "Conversar com Rhea Voss (Quebradora de Sistemas)", "Talk to Rhea Voss (System Breaker)");

            // NPC Âncora: Violinista Solenne (Câmara de Solenne — Anel Médio Leste)
            AddSlot("NPC_ViolinistSolenne", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_solenne_violinist", "Models/Characters/Classes/Class_17_TecelaNeon",
                240f, 6f, -90f, 1.0f, 1.78f, 1.0f, solid: false,
                NoZeroInteractKind.SolenneDilemma, NoZeroIds.SolenneNpcId, 5.0f,
                "Falar com Violinista Solenne · Dilema do Metrônomo", "Speak with Violinist Solenne · Metronome Dilemma");

            // Estação Harmônica de Cura (Câmara de Solenne — Anel Médio Leste)
            AddSlot("Station_HarmonicHeal", NoZeroAssetCategory.Interactive,
                "Tech/station_nozero_harmonic_heal", "Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk",
                250f, 18f, -90f, 3.4f, 2.4f, 2.4f, solid: true,
                NoZeroInteractKind.HarmonicHealStation, "harmonic_heal_avenue", 4.5f,
                "Estação Harmônica de Cura (Restaurar 100% HP/MP)", "Harmonic Healing Station (Restore 100% HP/MP)");

            // 3 Torres de Frequência da Sinfonia dos Três Tempos
            AddSlot("Puzzle_FreqTower_Low", NoZeroAssetCategory.Interactive,
                "Tech/tower_nozero_freq_low", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                292f, -310f, -45f, 3.0f, 5.2f, 3.0f, solid: true,
                NoZeroInteractKind.FrequencyTowerLow, "freq_low", 4.8f,
                "Sintonizar Torre de Frequência Grave (1/3)", "Tune Low Frequency Tower (1/3)");

            AddSlot("Puzzle_FreqTower_Mid", NoZeroAssetCategory.Interactive,
                "Tech/tower_nozero_freq_mid", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                -240f, 0f, 90f, 3.0f, 5.2f, 3.0f, solid: true,
                NoZeroInteractKind.FrequencyTowerMid, "freq_mid", 4.8f,
                "Sintonizar Torre de Frequência Média (2/3)", "Tune Mid Frequency Tower (2/3)");

            AddSlot("Puzzle_FreqTower_High", NoZeroAssetCategory.Interactive,
                "Tech/tower_nozero_freq_high", "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar",
                312f, 276f, -135f, 3.0f, 5.2f, 3.0f, solid: true,
                NoZeroInteractKind.FrequencyTowerHigh, "freq_high", 4.8f,
                "Sintonizar Torre de Frequência Aguda (3/3)", "Tune High Frequency Tower (3/3)");

            // Barreira de Fase do Metrônomo (entrada Sul do Disco Central do Santuário)
            AddSlot("Gate_MetronomePhaseBarrier", NoZeroAssetCategory.Interactive,
                "Architecture/gate_nozero_metronome_phase", "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                0f, -80f, 0f, 14.0f, 10.5f, 4.0f, solid: true,
                NoZeroInteractKind.MetronomePhaseGate, "gate_metronome_phase", 8.2f,
                "Romper Barreira de Fase do Metrônomo", "Breach Metronome Phase Barrier");

            // Altar do Fragmento 4/7 — Cristal do Passado (Disco Central)
            AddSlot("Altar_PastCrystal04", NoZeroAssetCategory.Interactive,
                "Props/altar_nozero_crystal_04", "Models/Crystals/cristal_destino_04",
                0f, 38f, 0f, 2.4f, 4.2f, 2.4f, solid: false,
                NoZeroInteractKind.PastCrystalAltar, NoZeroIds.DestinyCrystalItemId, 5.2f,
                "Recolher Fragmento 4/7 — Cristal do Passado", "Claim Fragment 4/7 — Crystal of the Past");

            // 4 Baús de Tesouro (IDs originais preservados!)
            AddSlot("Chest_01_Plaza", NoZeroAssetCategory.Interactive,
                "Props/chest_nozero_quantum_cache", "Models/Props/treasure_chest_anu",
                -320f, 282f, 56.98f, 2.0f, 1.5f, 1.6f, solid: true,
                NoZeroInteractKind.TreasureChest, NoZeroIds.Chest01Plaza, 3.8f,
                "Abrir Baú Quântico · Distrito do Loop 11:00", "Open Quantum Cache · 11:00 Loop District");

            AddSlot("Chest_02_Avenue", NoZeroAssetCategory.Interactive,
                "Props/chest_nozero_quantum_cache", "Models/Props/treasure_chest_anu",
                318f, -296f, -45f, 2.0f, 1.5f, 1.6f, solid: true,
                NoZeroInteractKind.TreasureChest, NoZeroIds.Chest02Avenue, 3.8f,
                "Abrir Baú Prismático · Jardins de Hologramas", "Open Prismatic Chest · Hologram Gardens");

            AddSlot("Chest_03_Servers", NoZeroAssetCategory.Interactive,
                "Props/chest_nozero_quantum_cache", "Models/Props/treasure_chest_anu",
                326f, 268f, -43.92f, 2.0f, 1.5f, 1.6f, solid: true,
                NoZeroInteractKind.TreasureChest, NoZeroIds.Chest03Servers, 3.8f,
                "Abrir Baú de Dados · Arquivo de Servidores", "Open Data Vault Chest · Server Archive");

            AddSlot("SuperChest_04_Metronome", NoZeroAssetCategory.Interactive,
                "Props/super_chest_nozero_metronome_vault", "Models/Props/super_treasure_chest_anu",
                26f, -242f, -81.25f, 2.4f, 1.9f, 2.0f, solid: true,
                NoZeroInteractKind.SuperChest, NoZeroIds.SuperChest04Metronome, 4.2f,
                "Abrir Super Baú · Cofre do Metrônomo", "Open Metronome Vault Super Chest");

            // =========================================================================
            // 2. ARQUITETURA MONUMENTAL DOS 3 ANÉIS GIROSCÓPICOS
            // =========================================================================
            // Relógio-Obelisco 11:00 (Distrito NO)
            AddSlot("Monument_ClockObelisk_1100", NoZeroAssetCategory.Monolith,
                "Architecture/monument_nozero_clock_11_00", "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument",
                -306f, 306f, 135f, 8.5f, 13.5f, 8.5f, solid: true);

            // Cidadela Colossal ao Norte (vista icônica do Disco Central!)
            AddSlot("Citadel_MetronomeSpire_North", NoZeroAssetCategory.Structure,
                "Architecture/spire_nozero_metronome_citadel",
                "Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                0f, 470f, 180f, 58f, 110f, 58f, solid: false, yOverride: -8f);

            // Rotunda de Vitral na borda Leste (Câmara de Solenne)
            AddSlot("Rotunda_MirrorHall_East", NoZeroAssetCategory.Structure,
                "Architecture/rotunda_nozero_mirror_hall",
                "Models/AureaNexo/Macro/building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome",
                292f, 0f, -90f, 38f, 34f, 38f, solid: false, yOverride: 10f);

            // Catedral de Servidores no Arquivo NE
            AddSlot("Hall_ServerBastion_NE", NoZeroAssetCategory.Structure,
                "Architecture/bastion_nozero_server_cathedral",
                "Models/AureaNexo/Macro/building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof",
                336f, 336f, -135f, 40f, 34f, 36f, solid: false, yOverride: -2f);

            // 4 Agulhas de Obsidiana nos vazios entre o Anel Médio e o Externo
            AddSlot("Spire_Obsidian_SW", NoZeroAssetCategory.Structure,
                "Architecture/tower_nozero_obsidian_needle", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                -225f, -225f, 45f, 26f, 70f, 26f, solid: false, yOverride: -14f);
            AddSlot("Spire_Obsidian_SE", NoZeroAssetCategory.Structure,
                "Architecture/tower_nozero_obsidian_needle", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                225f, -225f, -45f, 26f, 74f, 26f, solid: false, yOverride: -14f);
            AddSlot("Spire_Obsidian_NW", NoZeroAssetCategory.Structure,
                "Architecture/tower_nozero_obsidian_needle", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                -225f, 225f, 135f, 28f, 78f, 28f, solid: false, yOverride: -14f);
            AddSlot("Spire_Obsidian_NE", NoZeroAssetCategory.Structure,
                "Architecture/tower_nozero_obsidian_needle", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                225f, 225f, -135f, 28f, 80f, 28f, solid: false, yOverride: -14f);

            // 8 Obeliscos Flutuantes marcando os 4 quadrantes dos anéis
            float[] obeliskAngles = { 22f, 68f, 112f, 158f, 202f, 248f, 292f, 338f };
            for (int i = 0; i < obeliskAngles.Length; i++)
            {
                double rad = obeliskAngles[i] * Math.PI / 180.0;
                float ox = (float)Math.Cos(rad) * 332f;
                float oz = (float)Math.Sin(rad) * 332f;
                AddSlot($"Obelisk_ChronoPylon_{i + 1:00}", NoZeroAssetCategory.Monolith,
                    "Architecture/obelisk_nozero_chrono_pylon",
                    "Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire",
                    ox, oz, obeliskAngles[i], 8.0f, 24f, 8.0f, solid: false, yOverride: -10f);
            }

            // Arcos das 4 Rampas Crono (N/S/L/O) e 4 Pontes Douradas
            AddSlot("BridgeArch_Ramp_N", NoZeroAssetCategory.Bridge, "Architecture/arch_nozero_bridge_span", "Models/AureaNexo/Architecture/arch_bridge_vault_gate", 0f, 326f, 0f, 22f, 12f, 4.2f);
            AddSlot("BridgeArch_Ramp_S", NoZeroAssetCategory.Bridge, "Architecture/arch_nozero_bridge_span", "Models/AureaNexo/Architecture/arch_bridge_vault_gate", 0f, -326f, 0f, 22f, 12f, 4.2f);
            AddSlot("BridgeArch_Ramp_E", NoZeroAssetCategory.Bridge, "Architecture/arch_nozero_bridge_span", "Models/AureaNexo/Architecture/arch_bridge_vault_gate", 326f, 0f, 90f, 22f, 12f, 4.2f);
            AddSlot("BridgeArch_Ramp_W", NoZeroAssetCategory.Bridge, "Architecture/arch_nozero_bridge_span", "Models/AureaNexo/Architecture/arch_bridge_vault_gate", -326f, 0f, 90f, 22f, 12f, 4.2f);

            AddSlot("BridgeArch_Gold_N", NoZeroAssetCategory.Bridge, "Architecture/arch_nozero_reflection_portal", "Models/VaelMora/portao_de_luz_arco", 0f, 142f, 0f, 20f, 12f, 4.0f);
            AddSlot("BridgeArch_Gold_S", NoZeroAssetCategory.Bridge, "Architecture/arch_nozero_reflection_portal", "Models/VaelMora/portao_de_luz_arco", 0f, -142f, 0f, 20f, 12f, 4.0f);
            AddSlot("BridgeArch_Gold_E", NoZeroAssetCategory.Bridge, "Architecture/arch_nozero_reflection_portal", "Models/VaelMora/portao_de_luz_arco", 142f, 0f, 90f, 20f, 12f, 4.0f);
            AddSlot("BridgeArch_Gold_W", NoZeroAssetCategory.Bridge, "Architecture/arch_nozero_reflection_portal", "Models/VaelMora/portao_de_luz_arco", -142f, 0f, 90f, 20f, 12f, 4.0f);

            // Esferas Armilares Quânticas
            AddSlot("Core_TemporalGyro_Center", NoZeroAssetCategory.Tech,
                "Tech/core_nozero_temporal_gyro", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                300f, 298f, 0f, 6.2f, 7.6f, 6.2f, solid: true);
            AddSlot("Core_TemporalGyro_West", NoZeroAssetCategory.Tech,
                "Tech/core_nozero_temporal_gyro", "Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere",
                -240f, -34f, 45f, 5.4f, 6.6f, 5.4f, solid: true);

            // Esculturas de Vidro nos Jardins de Hologramas SE
            AddSlot("GlassSculpture_Gardens_01", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_glass_sculpture_a", "Models/VaelMora/arvore_vidro_a",
                274f, -312f, 20f, 5.5f, 8.2f, 5.5f, solid: true);
            AddSlot("GlassSculpture_Gardens_02", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_glass_sculpture_b", "Models/VaelMora/arvore_vidro_b",
                326f, -278f, -35f, 5.5f, 8.2f, 5.5f, solid: true);
            AddSlot("Fountain_FrozenChronos", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_chrono_fountain", "Models/AureaNexo/Props/prop_district_crystal_fountain",
                240f, -14f, 0f, 7.2f, 4.8f, 7.2f, solid: true);

            // Racks de Servidores no Arquivo NE
            float[,] serverRackCoords =
            {
                { 282f, 322f, 45f }, { 322f, 282f, -45f }, { 268f, 290f, 90f }, { 290f, 268f, 0f }
            };
            for (int i = 0; i < serverRackCoords.GetLength(0); i++)
            {
                AddSlot($"ServerRack_Quantum_{i + 1:00}", NoZeroAssetCategory.Tech,
                    "Tech/server_nozero_quantum_rack", "Models/Hangar/Props/hangar_forge_console",
                    serverRackCoords[i, 0], serverRackCoords[i, 1], serverRackCoords[i, 2], 3.4f, 4.2f, 2.8f, solid: true);
            }

            // Nichos & Estátuas Sentinelas no Disco Central do Santuário
            float[,] arenaNicheAngles = { { -46f, -46f, 45f }, { 46f, -46f, -45f }, { -46f, 46f, 135f }, { 46f, 46f, -135f } };
            for (int i = 0; i < arenaNicheAngles.GetLength(0); i++)
            {
                AddSlot($"ArenaNiche_Pendulum_{i + 1:00}", NoZeroAssetCategory.Structure,
                    "Architecture/arch_nozero_pendulum_niche", "Models/VaelMora/arena_nicho_arco",
                    arenaNicheAngles[i, 0], arenaNicheAngles[i, 1], arenaNicheAngles[i, 2], 7.5f, 10.5f, 5.0f, solid: true);
            }
            AddSlot("Statue_SentinelGuard_W", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_sentinel_statue", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                -22f, -64f, 15f, 4.2f, 7.6f, 4.2f, solid: true);
            AddSlot("Statue_SentinelGuard_E", NoZeroAssetCategory.Prop,
                "Props/prop_nozero_sentinel_statue", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                22f, -64f, -15f, 4.2f, 7.6f, 4.2f, solid: true);

            // Cidadãos congelados no loop
            AddSlot("NPC_LoopCitizen_01", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_loop_citizen_a", "Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar",
                226f, 16f, -110f, 0.95f, 1.75f, 0.95f);
            AddSlot("NPC_LoopCitizen_02", NoZeroAssetCategory.Npc,
                "NPCs/npc_nozero_loop_citizen_b", "Models/AureaNexo/NPCs/npc_elven_noble_diplomat",
                -304f, -274f, 35f, 0.95f, 1.75f, 0.95f);

            // Shuttle congelado na Doca de Memória SO
            AddSlot("Vehicle_FrozenTransitShuttle", NoZeroAssetCategory.Prop,
                "Props/vehicle_nozero_frozen_shuttle", "Models/AureaNexo/Vehicles/vehicle_imperial_transit_shuttle",
                -328f, -296f, 45f, 6.2f, 3.8f, 9.5f, solid: true);

            // Lanternas neon nos eixos cardeais do Anel Médio
            float[,] lanternCoords =
            {
                { -22f, -252f, 0f }, { 22f, -252f, 0f },
                { -22f, 252f, 0f }, { 22f, 252f, 0f },
                { -252f, -22f, 90f }, { -252f, 22f, 90f },
                { 252f, -22f, 90f }, { 252f, 22f, 90f }
            };
            for (int i = 0; i < lanternCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_NeonLantern_{i + 1:00}", NoZeroAssetCategory.Prop,
                    "Props/prop_nozero_neon_lantern", "Models/AureaNexo/Props/prop_crystal_lantern_cage",
                    lanternCoords[i, 0], lanternCoords[i, 1], lanternCoords[i, 2], 1.8f, 4.6f, 1.8f, solid: true);
            }

            return list;
        }

        /// <summary>
        /// 26 spawns oficiais escalando radialmente ao redor de (0,0) (R=420..140m → Lv. 30..41; Mini-Boss Lv. 42; Boss Lv. 44).
        /// </summary>
        public static List<NoZeroEnemySpawnSpec> GetEnemySpawns()
        {
            const string crab = "Models/Monsters/monster_void_beetle";
            const string wraith = "Models/Monsters/monster_rift_reaper";
            string crabDrop = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab";
            string wraithDrop = $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith";

            var spawns = new List<NoZeroEnemySpawnSpec>
            {
                // Anel Externo — arredores da Doca de Memória SO (Lv. 30 radial)
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_01", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal da Doca", DisplayNameEn = "Dock Crystal Crab", Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, PosX = -182f, PosZ = -376f, PatrolRadius = 7f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.65f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_02", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro do Cais Oeste", DisplayNameEn = "West Quay Loop Wraith", Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, PosX = -384f, PosZ = -170f, PatrolRadius = 8f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.05f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_03", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal da Rampa Sul", DisplayNameEn = "South Ramp Crystal Crab", Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, PosX = -65f, PosZ = -414f, PatrolRadius = 8f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.72f },

                // Anel Externo — Distrito do Loop 11:00 NO (Lv. 30 radial)
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_04", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal do Relógio", DisplayNameEn = "Clockwork Crystal Crab", Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, PosX = -416f, PosZ = 0f, PatrolRadius = 8f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.75f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_05", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro de Loop 11:00", DisplayNameEn = "11:00 Loop Wraith", Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, PosX = -380f, PosZ = 172f, PatrolRadius = 8f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.10f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_06", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal Residencial", DisplayNameEn = "District Crystal Crab", Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, PosX = -270f, PosZ = 318f, PatrolRadius = 8f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.78f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_07", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro da Rampa Norte", DisplayNameEn = "North Ramp Wraith", Zone = NoZeroZoneId.Zone04a_PracaOnzeMinutos, PosX = -132f, PosZ = 398f, PatrolRadius = 8f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.12f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_08", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal Setentrional", DisplayNameEn = "Northern Ring Crab", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 88f, PosZ = 408f, PatrolRadius = 8f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.80f },

                // Anel Externo — Jardins de Hologramas Quebrados SE (Lv. 30 radial)
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_09", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro dos Hologramas", DisplayNameEn = "Hologram Garden Wraith", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 112f, PosZ = -402f, PatrolRadius = 8f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.10f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_10", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal Prismático", DisplayNameEn = "Prismatic Garden Crab", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 270f, PosZ = -322f, PatrolRadius = 8f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.80f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_11", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro de Refração", DisplayNameEn = "Refraction Loop Wraith", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 368f, PosZ = -194f, PatrolRadius = 8f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.15f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_12", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal da Rampa Leste", DisplayNameEn = "East Ramp Crystal Crab", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 414f, PosZ = -40f, PatrolRadius = 8f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.82f },

                // Anel Externo — Arquivo Submerso de Servidores NE (Lv. 30 radial + Mini-Boss Lv. 42)
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_13", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro de Fibra Óptica", DisplayNameEn = "Optic Fiber Wraith", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 398f, PosZ = 128f, PatrolRadius = 8f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.15f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_14", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal de Dados", DisplayNameEn = "Data Vault Crystal Crab", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 258f, PosZ = 330f, PatrolRadius = 8f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.85f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_15", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro dos Servidores Elite", DisplayNameEn = "Elite Server Wraith", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 342f, PosZ = 242f, PatrolRadius = 8f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.20f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_16", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo Blindado NE", DisplayNameEn = "Armored Archive Crab", Zone = NoZeroZoneId.Zone04c_BastilhaServidores, PosX = 198f, PosZ = 368f, PatrolRadius = 7f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.88f },

                // Mini-Boss no Arquivo Submerso de Servidores NE: Paladino Abissal Alado (Lv. 42)
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_miniboss_abyssal_paladin", SpeciesId = NoZeroIds.AbyssalPaladinSpeciesId,
                    DisplayNamePt = "Paladino Abissal Alado", DisplayNameEn = "Winged Abyssal Paladin",
                    Zone = NoZeroZoneId.Zone04c_BastilhaServidores, Level = 42,
                    IsMiniBoss = true,
                    PosX = 290f, PosZ = 290f, PatrolRadius = 6f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Bosses/miniboss_nozero_abyssal_paladin",
                    FallbackModelPath = "Models/Monsters/monster_abyssal_paladin", VisualHeightMeters = 3.25f
                },

                // Anel Médio — Avenida do Metrônomo (360°, Lv. 37 radial; Arauto Lv. 41 radial)
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_17", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal do Metrônomo", DisplayNameEn = "Metronome Crystal Crab", Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, PosX = -168f, PosZ = -170f, PatrolRadius = 7f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.85f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_18", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro do Anel Médio", DisplayNameEn = "Middle Ring Wraith", Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, PosX = -238f, PosZ = -26f, PatrolRadius = 7f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.18f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_19", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal Harmônico", DisplayNameEn = "Harmonic Ring Crab", Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, PosX = -224f, PosZ = 82f, PatrolRadius = 7f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.88f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_20", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro Dissonante", DisplayNameEn = "Dissonant Ring Wraith", Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, PosX = -168f, PosZ = 170f, PatrolRadius = 7f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.20f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_21", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo-Cristal Septentrional", DisplayNameEn = "North Arc Crystal Crab", Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, PosX = 0f, PosZ = 240f, PatrolRadius = 7f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.90f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_22", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Espectro do Arco Nordeste", DisplayNameEn = "NE Arc Loop Wraith", Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, PosX = 168f, PosZ = 170f, PatrolRadius = 7f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.22f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_23", SpeciesId = NoZeroIds.CrystalCrabSpeciesId, DisplayNamePt = "Caranguejo do Arco Sudeste", DisplayNameEn = "SE Arc Crystal Crab", Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos, PosX = 168f, PosZ = -170f, PatrolRadius = 7f, DropInModelPath = crabDrop, FallbackModelPath = crab, VisualHeightMeters = 1.90f },
                new NoZeroEnemySpawnSpec { SpawnId = "nozero_mob_24", SpeciesId = NoZeroIds.LoopWraithSpeciesId, DisplayNamePt = "Arauto da Barreira de Fase", DisplayNameEn = "Phase Barrier Herald", Zone = NoZeroZoneId.Zone04d_TorreMetronomo, PosX = 0f, PosZ = -142f, PatrolRadius = 6f, DropInModelPath = wraithDrop, FallbackModelPath = wraith, VisualHeightMeters = 2.25f },

                // Chefe Final da 4ª Fase: Sentinela do Ontem (Lv. 44 — Disco Central!)
                new NoZeroEnemySpawnSpec
                {
                    SpawnId = "nozero_boss_sentinel", SpeciesId = NoZeroIds.PrismArchitectBossId,
                    DisplayNamePt = "Sentinela do Ontem · Prismática de Nó-Zero", DisplayNameEn = "Sentinel of Yesterday · Node-Zero Prism",
                    Zone = NoZeroZoneId.Zone04d_TorreMetronomo, Level = 44,
                    IsFinalBoss = true,
                    PosX = 0f, PosZ = 14f, PatrolRadius = 5f,
                    DropInModelPath = $"{NoZeroIds.DropInModelsRoot}/Bosses/boss_nozero_sentinel_of_yesterday",
                    FallbackModelPath = "Models/Monsters/monster_anu_titan", VisualHeightMeters = 3.85f
                }
            };

            for (int i = 0; i < spawns.Count; i++)
            {
                var spawn = spawns[i];
                if (!spawn.IsMiniBoss && !spawn.IsFinalBoss)
                    spawn.Level = MapDepthLevelRules.ComputeRadialDepthLevel(spawn.PosX, spawn.PosZ, 0f, 0f, 420f, 140f, 30, 41);
            }

            return spawns;
        }

        private static bool TrySampleCardinalSpan(
            float px, float pz,
            float rOuter, float rInner,
            float yOuter, float yInner,
            float halfWidth, out float y)
        {
            y = 0f;
            float span = rOuter - rInner;
            if (Math.Abs(span) < 1e-5f) return false;

            float ax = Math.Abs(px);
            float az = Math.Abs(pz);

            // Eixos Norte / Sul (Z)
            if (ax <= halfWidth && az >= rInner && az <= rOuter)
            {
                float t = Clamp01((rOuter - az) / span);
                y = Lerp(yOuter, yInner, t);
                return true;
            }

            // Eixos Leste / Oeste (X)
            if (az <= halfWidth && ax >= rInner && ax <= rOuter)
            {
                float t = Clamp01((rOuter - ax) / span);
                y = Lerp(yOuter, yInner, t);
                return true;
            }

            return false;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
