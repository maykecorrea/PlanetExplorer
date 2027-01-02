using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.CoracaoAnu
{
    public enum CoracaoAnuZoneId
    {
        Zone10a_SalaoFraturado = 0,
        Zone10b_CamarasTresVisoes = 1,
        Zone10c_DilemaLivreArbitrio = 2,
        Zone10d_TronoConvergencia = 3
    }

    public enum CoracaoAnuAssetCategory
    {
        Architecture = 0,
        Bridge = 1,
        Crystal = 2,
        Interactive = 3,
        Npc = 4,
        Prop = 5
    }

    public enum CoracaoAnuInteractKind
    {
        None = 0,
        Checkpoint = 1,
        AssembleTenHeroes = 2,
        VisionPastChamber = 3,
        VisionPresentChamber = 4,
        VisionFutureChamber = 5,
        FreeWillDilemma = 6,
        TreasureChest = 7,
        SuperChest = 8,
        ButterflyMonumentAltar = 9,
        MothershipExtractionPad = 10
    }

    public sealed class CoracaoAnuAssetSlotSpec
    {
        public string SlotId;
        public CoracaoAnuAssetCategory Category;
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
        public CoracaoAnuInteractKind InteractKind = CoracaoAnuInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.8f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != CoracaoAnuInteractKind.None;
    }

    public sealed class CoracaoAnuEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public CoracaoAnuZoneId Zone;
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
    /// Planta analitica 100% C# puro (zero UnityEngine) do <b>Capitulo X - Coracao Estilhacado de ANU</b> (2000m x 2000m):
    /// Nucleo Monumental da Borboleta Cosmica de 3 Asas (<see cref="OpenWorldTopologyKind.ThreeWingCosmicButterflyCore"/>)
    /// preservado em +/-480m e cercado pelo Anel do Terraco Astral Externo (R = 460..920m), 4 calcadas astrais (N/S/L/O ate +/-980m)
    /// e borda luminosa perimetral (R = 940..1000m):
    /// - 10a Salao Fraturado dos 10 Herois ao Sul (DefaultSpawn = (0, -390), cp_anu_01_hall);
    /// - Bastiao da Guarnicao Orbital (SO) e Canion da Noite Eterna (SE);
    /// - Asa Esquerda Dourada do Passado (Oeste/NO (-330, 40)), Espinha do Presente Vivo (Centro (0, 0)),
    ///   e Asa Direita Cristalina-Ciana do Futuro (Leste/NE (330, 40));
    /// - 10c Limiar do Livre-Arbitrio (npc_livre_arbitrio) e checkpoint cp_anu_02_throne;
    /// - 10d Trono da Convergencia de Malakor ao Norte (ArenaCenter = (0, 360), ArenaRadius = 62m) + 3 Monumentos + nucleo_primordial.
    /// Todos os FallbackResourcePath reutilizam exclusivamente assets reais ja existentes em Game/Assets/Resources/.
    /// </summary>
    public static class CoracaoAnuWorldData
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.ThreeWingCosmicButterflyCore;
        public const float HalfExtentMeters = 1000f;
        public const float OuterRingInnerRadius = 460f;
        public const float OuterRingOuterRadius = 920f;
        public const float OuterRingElevationY = -1.0f;
        public const float OuterCausewayHalfWidth = 34f;
        public const float OuterCausewayEndExtent = 980f;
        public const float OuterPerimeterRimInnerRadius = 940f;
        public const float OuterPerimeterRimOuterRadius = 1000f;
        public const float DefaultSpawnX = 0f;
        public const float DefaultSpawnZ = -390f;
        public const float ArenaCenterX = 0f;
        public const float ArenaCenterZ = 360f;
        public const float ArenaRadius = 62f;
        public const string DropInModelsRoot = "Models/CoracaoAnu";

        // 5 Checkpoints oficiais (preserva os 2 IDs canonicos + 3 novos para Fast-Travel [M])
        public const string Checkpoint04Garrison = "cp_anu_04_garrison";
        public const string Checkpoint05Canyon = "cp_anu_05_canyon";
        public const string Checkpoint06PastWing = "cp_anu_06_past_wing";
        public const float Checkpoint02X = -30f;
        public const float Checkpoint02Z = 198f;

        public static string GetZoneDisplayName(CoracaoAnuZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case CoracaoAnuZoneId.Zone10a_SalaoFraturado:
                    return english ? "10a · Fractured Hall of the Ten" : "10a · Salao Fraturado dos Dez";
                case CoracaoAnuZoneId.Zone10b_CamarasTresVisoes:
                    return english ? "10b · Three Wings of the Butterfly" : "10b · Tres Asas da Borboleta";
                case CoracaoAnuZoneId.Zone10c_DilemaLivreArbitrio:
                    return english ? "10c · Threshold of Free Will" : "10c · Limiar do Livre-Arbitrio";
                case CoracaoAnuZoneId.Zone10d_TronoConvergencia:
                    return english ? "10d · Throne of Convergence" : "10d · Trono da Convergencia";
                default:
                    return english ? "Heart of ANU" : "Coracao de ANU";
            }
        }

        public static CoracaoAnuZoneId ClassifyZone(float x, float z)
        {
            if (z <= -220f) return CoracaoAnuZoneId.Zone10a_SalaoFraturado;
            if (z <= 145f) return CoracaoAnuZoneId.Zone10b_CamarasTresVisoes;
            if (z <= 265f) return CoracaoAnuZoneId.Zone10c_DilemaLivreArbitrio;
            return CoracaoAnuZoneId.Zone10d_TronoConvergencia;
        }

        public static IReadOnlyList<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new[]
            {
                new PlanetaryHabitatDef
                {
                    Id = "anu_salao_fraturado",
                    NamePt = "Salao Fraturado dos Dez",
                    NameEn = "Fractured Hall of the Ten",
                    SubtitlePt = "Encontro sagrado dos 10 herois unidos antes da batalha final",
                    SubtitleEn = "Sacred gathering of the 10 united heroes before the finale",
                    CenterX = 0f, CenterZ = -350f, RadiusX = 125f, RadiusZ = 105f, PrimaryElevationY = 0f,
                    MinLevel = 94, MaxLevel = 94, EnvironmentEffect = HabitatEnvironmentEffect.AnuLivingAura,
                    FogTintRgb = new HabitatRgb(0.18f, 0.14f, 0.24f),
                    GroundTintRgb = new HabitatRgb(0.84f, 0.76f, 0.62f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.88f, 0.44f),
                    NativeSpeciesIds = new[] { "anu_omega_sentinel" },
                    ExplorerXpReward = 550, ExplorerDustReward = 45, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "anu_bastiao_guarnicao",
                    NamePt = "Bastiao da Guarnicao Orbital",
                    NameEn = "Orbital Garrison Bastion",
                    SubtitlePt = "Fortaleza dourada a sudoeste que ancora o escudo da frota",
                    SubtitleEn = "Golden southwest fortress anchoring the fleet shield",
                    CenterX = -300f, CenterZ = -240f, RadiusX = 105f, RadiusZ = 105f, PrimaryElevationY = 1.6f,
                    MinLevel = 94, MaxLevel = 96, EnvironmentEffect = HabitatEnvironmentEffect.SolarHeatPolarity,
                    FogTintRgb = new HabitatRgb(0.24f, 0.18f, 0.14f),
                    GroundTintRgb = new HabitatRgb(0.76f, 0.64f, 0.44f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.80f, 0.36f),
                    NativeSpeciesIds = new[] { "anu_omega_sentinel", "eclipse_hollow_knight" },
                    ExplorerXpReward = 700, ExplorerDustReward = 60, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "anu_canion_noite",
                    NamePt = "Canion da Noite Eterna",
                    NameEn = "Canyon of Eternal Night",
                    SubtitlePt = "Fenda cristalina a sudeste onde ecoam as sombras de ANU",
                    SubtitleEn = "Southeast crystalline rift echoing ANU's lingering shadows",
                    CenterX = 300f, CenterZ = -240f, RadiusX = 105f, RadiusZ = 105f, PrimaryElevationY = 1.6f,
                    MinLevel = 94, MaxLevel = 96, EnvironmentEffect = HabitatEnvironmentEffect.UmbralChillPolarity,
                    FogTintRgb = new HabitatRgb(0.10f, 0.12f, 0.24f),
                    GroundTintRgb = new HabitatRgb(0.32f, 0.36f, 0.56f),
                    LightTintRgb = new HabitatRgb(0.62f, 0.52f, 1.00f),
                    NativeSpeciesIds = new[] { "anu_fractured_titan", "eclipse_hollow_knight" },
                    ExplorerXpReward = 700, ExplorerDustReward = 60, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "anu_asa_passado",
                    NamePt = "Asa Dourada do Passado",
                    NameEn = "Golden Wing of the Past",
                    SubtitlePt = "Curva monumental ocidental onde os loops mortais se partem",
                    SubtitleEn = "Monumental western wing curve where mortal loops shatter",
                    CenterX = -330f, CenterZ = 40f, RadiusX = 135f, RadiusZ = 165f, PrimaryElevationY = 3.2f,
                    MinLevel = 96, MaxLevel = 98, EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                    FogTintRgb = new HabitatRgb(0.24f, 0.19f, 0.16f),
                    GroundTintRgb = new HabitatRgb(0.88f, 0.72f, 0.40f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.84f, 0.38f),
                    NativeSpeciesIds = new[] { "anu_omega_sentinel", "eclipse_hollow_knight" },
                    ExplorerXpReward = 800, ExplorerDustReward = 70, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "anu_espinha_presente",
                    NamePt = "Espinha do Presente Vivo",
                    NameEn = "Spine of the Living Present",
                    SubtitlePt = "Ponte elevada central unindo as memorias e o livre-arbitrio",
                    SubtitleEn = "Elevated central bridge uniting memory and free will",
                    CenterX = 0f, CenterZ = 20f, RadiusX = 95f, RadiusZ = 135f, PrimaryElevationY = 2.4f,
                    MinLevel = 95, MaxLevel = 97, EnvironmentEffect = HabitatEnvironmentEffect.PenumbraHarmony,
                    FogTintRgb = new HabitatRgb(0.18f, 0.13f, 0.28f),
                    GroundTintRgb = new HabitatRgb(0.66f, 0.56f, 0.78f),
                    LightTintRgb = new HabitatRgb(0.86f, 0.52f, 1.00f),
                    NativeSpeciesIds = new[] { "anu_fractured_titan", "anu_omega_sentinel" },
                    ExplorerXpReward = 800, ExplorerDustReward = 70, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "anu_asa_futuro",
                    NamePt = "Asa Cristalina do Futuro",
                    NameEn = "Crystal Wing of the Future",
                    SubtitlePt = "Curva ciana oriental onde o destino deixa de ser sentenca fixa",
                    SubtitleEn = "Eastern cyan wing curve where fate ceases to be fixed",
                    CenterX = 330f, CenterZ = 40f, RadiusX = 135f, RadiusZ = 165f, PrimaryElevationY = 3.2f,
                    MinLevel = 96, MaxLevel = 98, EnvironmentEffect = HabitatEnvironmentEffect.MirageRefraction,
                    FogTintRgb = new HabitatRgb(0.08f, 0.20f, 0.28f),
                    GroundTintRgb = new HabitatRgb(0.36f, 0.72f, 0.88f),
                    LightTintRgb = new HabitatRgb(0.32f, 0.96f, 0.84f),
                    NativeSpeciesIds = new[] { "anu_twilight_herald" },
                    ExplorerXpReward = 850, ExplorerDustReward = 75, IsSafeSanctuary = false
                },
                new PlanetaryHabitatDef
                {
                    Id = "anu_trono_convergencia",
                    NamePt = "Trono da Convergencia",
                    NameEn = "Throne of Convergence",
                    SubtitlePt = "Apex boreal onde Malakor guarda o Nucleo Primordial",
                    SubtitleEn = "Northern apex where Malakor guards the Primordial Core",
                    CenterX = ArenaCenterX, CenterZ = ArenaCenterZ, RadiusX = 95f, RadiusZ = 95f, PrimaryElevationY = 5.6f,
                    MinLevel = 99, MaxLevel = 100, EnvironmentEffect = HabitatEnvironmentEffect.AnuLivingAura,
                    FogTintRgb = new HabitatRgb(0.22f, 0.14f, 0.18f),
                    GroundTintRgb = new HabitatRgb(0.86f, 0.74f, 0.50f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.74f, 0.32f),
                    NativeSpeciesIds = new[] { CoracaoAnuIds.MalakorBossId },
                    ExplorerXpReward = 1100, ExplorerDustReward = 110, IsSafeSanctuary = false
                }
            };
        }

        public static IReadOnlyList<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new[]
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_anu_01_hall",
                    HabitatId = "anu_salao_fraturado",
                    PosX = -72f, PosZ = -345f,
                    TitlePt = "Tabua do Juramento dos Dez",
                    TitleEn = "Tablet of the Oath of Ten",
                    LoreTextPt = "Cada um dos dez herois trouxe uma ferida transformada em chave para o Coracao de ANU.",
                    LoreTextEn = "Each of the ten heroes carried a wound forged into a key to the Heart of ANU.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_anu_02_garrison",
                    HabitatId = "anu_bastiao_guarnicao",
                    PosX = -348f, PosZ = -268f,
                    TitlePt = "Selo da Guarnicao Orbital",
                    TitleEn = "Seal of the Orbital Garrison",
                    LoreTextPt = "Mesmo sob fogo estelar, os sentinelas civis mantiveram as pontes abertas para os evacuados.",
                    LoreTextEn = "Even under starfire, civilian wardens held the bridges open for evacuees.",
                    FallbackModelPath = "Models/SpaceProps/space_mothership_checkpoint_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_anu_03_canyon",
                    HabitatId = "anu_canion_noite",
                    PosX = 348f, PosZ = -268f,
                    TitlePt = "Fragmento da Noite Eterna",
                    TitleEn = "Shard of the Eternal Night",
                    LoreTextPt = "A ausencia de luz nao era maldade: era um espelho do medo de escolher errado.",
                    LoreTextEn = "The absence of light was never malice: it was a mirror of the fear of choosing wrong.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_anu_04_past",
                    HabitatId = "anu_asa_passado",
                    PosX = -396f, PosZ = 72f,
                    TitlePt = "Cronica da Asa Dourada",
                    TitleEn = "Chronicle of the Golden Wing",
                    LoreTextPt = "Honrar o passado sem se aprisionar nele e o primeiro movimento do voo.",
                    LoreTextEn = "Honoring the past without being trapped by it is the first beat of flight.",
                    FallbackModelPath = "Models/SpaceProps/space_sanctum_crystal_pillar"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_anu_05_present",
                    HabitatId = "anu_espinha_presente",
                    PosX = -58f, PosZ = 20f,
                    TitlePt = "Epitafio da Espinha Viva",
                    TitleEn = "Epitaph of the Living Spine",
                    LoreTextPt = "Entre duas asas gigantescas, o presente e o unico solo onde alguem pode dar o proximo passo.",
                    LoreTextEn = "Between two colossal wings, the present is the only ground where anyone can step forward.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "shrine_anu_06_future",
                    HabitatId = "anu_asa_futuro",
                    PosX = 396f, PosZ = 72f,
                    TitlePt = "Oraculo da Asa Ciana",
                    TitleEn = "Oracle of the Cyan Wing",
                    LoreTextPt = "Quando o futuro perde as grades da sentenca fixa, ate as estrelas aprendem a improvisar.",
                    LoreTextEn = "When the future loses the bars of a fixed sentence, even the stars learn to improvise.",
                    FallbackModelPath = "Models/SpaceProps/space_sanctum_altar"
                }
            };
        }

        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = false;
            float bestY = -16f;

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            // 1) Sul - Salao Fraturado dos Dez (Y = 0.0m)
            if (x >= -112f && x <= 112f && z >= -445f && z <= -245f)
                TryPlate(0.0f);

            // Ponte Asa Sul-Oeste -> Bastiao da Guarnicao Orbital (Y 0.0 -> 1.6m)
            if (PointNearSegment(x, z, -102f, -290f, -245f, -240f, 26f, out float tSW))
                TryPlate(Lerp(0.0f, 1.6f, tSW));

            // 2) SO - Bastiao da Guarnicao Orbital (Y = 1.6m)
            if (InCircle(x, z, -300f, -240f, 96f))
                TryPlate(1.6f);

            // Ponte Asa Sul-Leste -> Canion da Noite Eterna (Y 0.0 -> 1.6m)
            if (PointNearSegment(x, z, 102f, -290f, 245f, -240f, 26f, out float tSE))
                TryPlate(Lerp(0.0f, 1.6f, tSE));

            // 3) SE - Canion da Noite Eterna (Y = 1.6m)
            if (InCircle(x, z, 300f, -240f, 96f))
                TryPlate(1.6f);

            // 4) Centro - Espinha do Presente Vivo (elevada, Z [-250..308])
            if (x >= -36f && x <= 36f && z >= -250f && z <= -78f)
                TryPlate(Lerp(0.0f, 2.4f, Clamp01((z + 245f) / 162f)));
            if (x >= -88f && x <= 88f && z >= -80f && z <= 80f)
                TryPlate(2.4f);
            if (x >= -36f && x <= 36f && z >= 76f && z <= 168f)
                TryPlate(Lerp(2.4f, 4.4f, Clamp01((z - 80f) / 84f)));
            // 10c Limiar do Livre-Arbitrio (Y = 4.4m)
            if (x >= -84f && x <= 84f && z >= 164f && z <= 252f)
                TryPlate(4.4f);
            // Ponte Limiar -> Trono (Y 4.4 -> 5.6m)
            if (x >= -38f && x <= 38f && z >= 248f && z <= 312f)
                TryPlate(Lerp(4.4f, 5.6f, Clamp01((z - 252f) / 56f)));

            // 5) Oeste / NO - Asa Esquerda Dourada do Passado
            if (PointNearSegment(x, z, -305f, -155f, -325f, -75f, 30f, out float tLeftLo))
                TryPlate(Lerp(1.6f, 3.2f, tLeftLo));
            if (InEllipse(x, z, -330f, 40f, 118f, 138f))
                TryPlate(3.2f);
            if (PointNearSegment(x, z, -84f, 18f, -225f, 28f, 26f, out float tLeftMid))
                TryPlate(Lerp(2.4f, 3.2f, tLeftMid));
            // Lobo superior da Asa Esquerda
            if (PointNearSegment(x, z, -332f, 150f, -336f, 210f, 36f, out float tLeftTip))
                TryPlate(Lerp(3.2f, 4.0f, tLeftTip));
            if (InCircle(x, z, -336f, 218f, 82f))
                TryPlate(4.0f);
            // Arco Dourado Superior -> Trono da Convergencia
            if (PointNearSegment(x, z, -280f, 265f, -54f, 345f, 26f, out float tLeftTop))
                TryPlate(Lerp(4.0f, 5.6f, tLeftTop));

            // 6) Leste / NE - Asa Direita Cristalina-Ciana do Futuro
            if (PointNearSegment(x, z, 305f, -155f, 325f, -75f, 30f, out float tRightLo))
                TryPlate(Lerp(1.6f, 3.2f, tRightLo));
            if (InEllipse(x, z, 330f, 40f, 118f, 138f))
                TryPlate(3.2f);
            if (PointNearSegment(x, z, 84f, 18f, 225f, 28f, 26f, out float tRightMid))
                TryPlate(Lerp(2.4f, 3.2f, tRightMid));
            // Lobo superior da Asa Direita
            if (PointNearSegment(x, z, 332f, 150f, 336f, 210f, 36f, out float tRightTip))
                TryPlate(Lerp(3.2f, 4.0f, tRightTip));
            if (InCircle(x, z, 336f, 218f, 82f))
                TryPlate(4.0f);
            // Arco Ciano Superior -> Trono da Convergencia
            if (PointNearSegment(x, z, 280f, 265f, 54f, 345f, 26f, out float tRightTop))
                TryPlate(Lerp(4.0f, 5.6f, tRightTop));

            // 7) Norte - Arena Circular do Trono da Convergencia (Y = 5.6m)
            if (InCircle(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius))
                TryPlate(5.6f);
            // Apse Norte do Trono (suporta dais @ (0,436) e assentos celestiais @ (±34,434))
            if (InEllipse(x, z, ArenaCenterX, ArenaCenterZ + 52f, 56f, 38f))
                TryPlate(5.6f);

            // 8) Anel do Terraco Astral Externo (R = 460..920m), costurado suavemente ao nucleo +/-480m
            float distSq = x * x + z * z;
            if (distSq >= OuterRingInnerRadius * OuterRingInnerRadius && distSq <= OuterRingOuterRadius * OuterRingOuterRadius)
                TryPlate(SampleOuterTerraceBaseY(x, z));

            // 9) 4 Calcadas Astrais Largas (N/S/L/O, largura 68m) estendendo-se ate +/-980m
            // Sul: Salao Fraturado (z=-440, Y=0.0m) -> z=-980m
            if (x >= -OuterCausewayHalfWidth && x <= OuterCausewayHalfWidth && z >= -OuterCausewayEndExtent && z <= -440f)
                TryPlate(0.0f);
            // Norte: Apse do Trono (z=442, Y=5.6m) -> rampa suave ate z=560 (Y=0.0m) -> z=980m
            if (x >= -OuterCausewayHalfWidth && x <= OuterCausewayHalfWidth && z >= 442f && z <= OuterCausewayEndExtent)
                TryPlate(Lerp(5.6f, 0.0f, Clamp01((z - 442f) / 118f)));
            // Oeste (Asa Dourada do Passado, eixo z=40): x=-440 (Y=3.2m) -> x=-540 (Y=0.0m) -> x=-980m
            if (z >= 40f - OuterCausewayHalfWidth && z <= 40f + OuterCausewayHalfWidth && x >= -OuterCausewayEndExtent && x <= -440f)
                TryPlate(Lerp(3.2f, 0.0f, Clamp01((-x - 440f) / 100f)));
            // Leste (Asa Cristalina do Futuro, eixo z=40): x=440 (Y=3.2m) -> x=540 (Y=0.0m) -> x=980m
            if (z >= 40f - OuterCausewayHalfWidth && z <= 40f + OuterCausewayHalfWidth && x >= 440f && x <= OuterCausewayEndExtent)
                TryPlate(Lerp(3.2f, 0.0f, Clamp01((x - 440f) / 100f)));

            walkable = found;
            return found ? bestY : SampleAbyssFloorY(x, z);
        }

        /// <summary>
        /// Elevacao base suave do Anel do Terraco Astral Externo (R = 460..920m), estritamente em [-1.85m, -0.25m]
        /// para garantir bordas abaixo de 0m, transicao caminhavel (&lt; 2.8m) a partir de todos os decks internos e
        /// compatibilidade exata delta == 0 com SampleTerrainSculptedY.
        /// </summary>
        public static float SampleOuterTerraceBaseY(float x, float z)
        {
            float dist = (float)Math.Sqrt(x * x + z * z);
            float pastSide = PlanetaryHabitatSystem.Smoothstep(90f, -90f, x);
            float futureSide = PlanetaryHabitatSystem.Smoothstep(-90f, 90f, x);

            float ringT = Clamp01((dist - OuterRingInnerRadius) / Math.Max(1f, OuterRingOuterRadius - OuterRingInnerRadius));
            float innerBlend = PlanetaryHabitatSystem.Smoothstep(OuterRingInnerRadius, 540f, dist);
            float outerEase = 1f - PlanetaryHabitatSystem.Smoothstep(880f, OuterRingOuterRadius, dist);
            float reliefEnvelope = innerBlend * outerEase;

            float wave = (float)(Math.Sin(x * 0.011) * Math.Cos(z * 0.011) * 0.42
                               + Math.Cos((x - z) * 0.019) * 0.20);
            float steppedBand = (float)Math.Cos(ringT * Math.PI * 4.0) * 0.26f;
            float polarityLift = (pastSide * 0.14f + futureSide * 0.18f) * (float)Math.Sin(ringT * Math.PI);

            float rawY = OuterRingElevationY + (wave + steppedBand + polarityLift) * reliefEnvelope;
            if (rawY < -1.85f) return -1.85f;
            return rawY > -0.25f ? -0.25f : rawY;
        }

        public static float SampleAbyssFloorY(float x, float z)
        {
            float dist = (float)Math.Sqrt(x * x + z * z);
            float wave = (float)(Math.Sin(x * 0.018) * Math.Cos(z * 0.018) * 3.0 + Math.Cos((x + z) * 0.032) * 1.4);
            float abyssY = -14.0f + wave;

            // Costura suave do abismo interno (+/-440m) ate o Anel do Terraco Astral Externo (R = 460..920m)
            float ringRise = PlanetaryHabitatSystem.Smoothstep(436f, OuterRingInnerRadius, dist);
            float ringDrop = 1f - PlanetaryHabitatSystem.Smoothstep(OuterRingOuterRadius, OuterPerimeterRimInnerRadius, dist);
            float ringMask = ringRise * ringDrop;
            float blendedY = Lerp(abyssY, SampleOuterTerraceBaseY(x, z), ringMask);

            // Prateleira da borda luminosa perimetral (R = 940..990m) acima do vazio cosmico externo
            float rimShelfRise = PlanetaryHabitatSystem.Smoothstep(OuterPerimeterRimInnerRadius - 10f, OuterPerimeterRimInnerRadius + 14f, dist);
            float rimShelfFall = 1f - PlanetaryHabitatSystem.Smoothstep(984f, OuterPerimeterRimOuterRadius + 12f, dist);
            float rimMask = rimShelfRise * rimShelfFall;
            float rimShelfY = -3.4f + (float)Math.Cos(Math.Atan2(z, x) * 12.0) * 0.35f;
            blendedY = Lerp(blendedY, rimShelfY, rimMask);

            float edgeDrop = PlanetaryHabitatSystem.Smoothstep(988f, 1080f, dist) * 14.0f;
            return blendedY - edgeDrop;
        }

        /// <summary>Altura do abismo fraturado e terraco astral externo para chunks 2000m x 2000m. Cai abaixo de 0m nas bordas externas.</summary>
        public static float SampleTerrainVisualY(float x, float z) => SampleAbyssFloorY(x, z);

        public static List<(string HeroId, string NamePt, string NameEn, string ModelPath, float X, float Z, float Yaw)> GetTenHeroesAssemblyPositions()
        {
            return new List<(string, string, string, string, float, float, float)>
            {
                ("angelica_solis", "Angelica Solis", "Angelica Solis", "Models/Characters/Legendaries/Legendary_01_AngelicaSolis", -44f, -312f, 145f),
                ("valerius_korr", "Valerius Korr", "Valerius Korr", "Models/Characters/Legendaries/Legendary_02_ValeriusKorr", -34f, -304f, 152f),
                ("dante_ferros", "Dante Ferros", "Dante Ferros", "Models/Characters/Legendaries/Legendary_03_DanteFerros", -24f, -297f, 160f),
                ("lucien_vey", "Lucien Vey", "Lucien Vey", "Models/Characters/Legendaries/Legendary_04_LucienVey", -14f, -293f, 170f),
                ("nyra_astria", "Nyra Astria", "Nyra Astria", "Models/Characters/Legendaries/Legendary_05_NyraAstria", -5f, -291f, 178f),
                ("rhea_voss", "Rhea Voss", "Rhea Voss", "Models/Characters/Legendaries/Legendary_06_RheaVoss", 5f, -291f, -178f),
                ("kieran_ashvale", "Kieran Ashvale", "Kieran Ashvale", "Models/Characters/Legendaries/Legendary_07_KieranAshvale", 14f, -293f, -170f),
                ("selene_vaelor", "Selene Vaelor", "Selene Vaelor", "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor", 24f, -297f, -160f),
                ("noxian_vaelor", "Noxian Vaelor", "Noxian Vaelor", "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor", 34f, -304f, -152f),
                ("darian_locke", "Darian Locke", "Darian Locke", "Models/Characters/Legendaries/Legendary_09_DarianLocke", 44f, -312f, -145f)
            };
        }

        public static List<CoracaoAnuAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<CoracaoAnuAssetSlotSpec>(84);

            void AddSlot(
                string id, CoracaoAnuAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                CoracaoAnuInteractKind interact = CoracaoAnuInteractKind.None,
                string refId = "", float radius = 4.8f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new CoracaoAnuAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{DropInModelsRoot}/{dropIn}",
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

            // 1. INTERAGIVEIS [F] (5 Checkpoints, 3 Visoes, Dilema Final, Altar Borboleta, Baus, Extracao)
            AddSlot("CP_01_FracturedHall", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                -24f, -374f, 20f, 2.6f, 3.0f, 2.6f, solid: true,
                CoracaoAnuInteractKind.Checkpoint, CoracaoAnuIds.Checkpoint01FracturedHall, 4.8f,
                "Checkpoint · 10a Salao Fraturado", "Checkpoint · 10a Fractured Hall");

            AddSlot("CP_04_Garrison", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                -296f, -242f, 35f, 2.6f, 3.0f, 2.6f, solid: true,
                CoracaoAnuInteractKind.Checkpoint, Checkpoint04Garrison, 4.8f,
                "Checkpoint · Bastiao da Guarnicao Orbital", "Checkpoint · Orbital Garrison Bastion");

            AddSlot("CP_05_Canyon", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                296f, -242f, -35f, 2.6f, 3.0f, 2.6f, solid: true,
                CoracaoAnuInteractKind.Checkpoint, Checkpoint05Canyon, 4.8f,
                "Checkpoint · Canion da Noite Eterna", "Checkpoint · Canyon of Eternal Night");

            AddSlot("CP_06_PastWing", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                -300f, 24f, 15f, 2.6f, 3.0f, 2.6f, solid: true,
                CoracaoAnuInteractKind.Checkpoint, Checkpoint06PastWing, 4.8f,
                "Checkpoint · Asa Dourada do Passado", "Checkpoint · Golden Wing of the Past");

            AddSlot("CP_02_ConvergenceThrone", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_checkpoint", "Prefabs/World/PD_CheckpointMonolith",
                Checkpoint02X, Checkpoint02Z, 25f, 2.6f, 3.0f, 2.6f, solid: true,
                CoracaoAnuInteractKind.Checkpoint, CoracaoAnuIds.Checkpoint02ConvergenceThrone, 4.8f,
                "Checkpoint · Trono da Convergencia", "Checkpoint · Throne of Convergence");

            AddSlot("Beacon_MothershipExtract", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_extract", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                0f, -424f, 0f, 3.4f, 4.6f, 3.4f, solid: true,
                CoracaoAnuInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar a Nave-Mae Planetaria", "Return to Planetary Mothership");

            AddSlot("Altar_AssembleTenHeroes", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_ten_heroes_altar", "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument",
                0f, -318f, 0f, 3.6f, 4.4f, 3.6f, solid: true,
                CoracaoAnuInteractKind.AssembleTenHeroes, "assemble_ten_heroes", 6.2f,
                "Reunir os 10 Herois Unidos", "Gather the 10 United Heroes");

            // 3 Camaras das Tres Visoes nas 3 asas da Borboleta
            AddSlot("Vision_Past_Chamber", CoracaoAnuAssetCategory.Crystal,
                "Crystals/crystal_vision_past", "Models/Crystals/cristal_destino_02",
                -342f, 42f, 90f, 3.2f, 5.2f, 3.2f, solid: true,
                CoracaoAnuInteractKind.VisionPastChamber, "vision_past", 5.6f,
                "Harmonizar Visao do Passado (Loops Mortais)", "Harmonize Past Vision (Mortal Loops)");

            AddSlot("Vision_Present_Chamber", CoracaoAnuAssetCategory.Crystal,
                "Crystals/crystal_vision_present", "Models/Crystals/cristal_destino_04",
                0f, 0f, 0f, 3.4f, 5.4f, 3.4f, solid: true,
                CoracaoAnuInteractKind.VisionPresentChamber, "vision_present", 5.6f,
                "Harmonizar Visao do Presente (Noite Eterna)", "Harmonize Present Vision (Eternal Night)");

            AddSlot("Vision_Future_Chamber", CoracaoAnuAssetCategory.Crystal,
                "Crystals/crystal_vision_future", "Models/Crystals/cristal_destino_06",
                342f, 42f, -90f, 3.2f, 5.2f, 3.2f, solid: true,
                CoracaoAnuInteractKind.VisionFutureChamber, "vision_future", 5.6f,
                "Harmonizar Visao do Futuro (Sentenca Fixa)", "Harmonize Future Vision (Fixed Sentence)");

            // Dilema Final do Livre-Arbitrio (10c)
            AddSlot("NPC_FreeWillAnchor", CoracaoAnuAssetCategory.Npc,
                "NPCs/npc_free_will", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                0f, 214f, 180f, 3.4f, 5.2f, 3.4f, solid: true,
                CoracaoAnuInteractKind.FreeWillDilemma, CoracaoAnuIds.FreeWillAnchorNpcId, 5.8f,
                "Decidir o Livre-Arbitrio da Galaxia · Dilema Final", "Decide Galactic Free Will · Final Dilemma");

            // Baus
            AddSlot("Chest_01_Hall", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_chest", "Models/KharDun/treasure_chest_anu",
                76f, -342f, -45f, 2.0f, 1.5f, 1.6f, solid: true,
                CoracaoAnuInteractKind.TreasureChest, "chest_anu_01_hall", 4.2f,
                "Abrir Bau do Salao Fraturado", "Open Fractured Hall Chest");
            AddSlot("Chest_02_Garrison", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_chest", "Models/KharDun/treasure_chest_anu",
                -350f, -210f, 40f, 2.0f, 1.5f, 1.6f, solid: true,
                CoracaoAnuInteractKind.TreasureChest, "chest_anu_02_garrison", 4.2f,
                "Abrir Bau do Bastiao Orbital", "Open Orbital Bastion Chest");
            AddSlot("Chest_03_Canyon", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_chest", "Models/KharDun/treasure_chest_anu",
                350f, -210f, -40f, 2.0f, 1.5f, 1.6f, solid: true,
                CoracaoAnuInteractKind.TreasureChest, "chest_anu_03_canyon", 4.2f,
                "Abrir Bau do Canion da Noite", "Open Eternal Night Canyon Chest");
            AddSlot("SuperChest_01_Sanctum", CoracaoAnuAssetCategory.Interactive,
                "Props/prop_anu_super_chest", "Models/KharDun/super_treasure_chest_anu",
                36f, 198f, -35f, 2.4f, 1.9f, 2.0f, solid: true,
                CoracaoAnuInteractKind.SuperChest, "super_chest_anu_01_sanctum", 4.4f,
                "Abrir Super Bau da Convergencia", "Open Convergence Super Chest");

            // Altar da Borboleta & Escolha dos 3 Monumentos (ativado apos derrotar Malakor)
            AddSlot("Altar_ButterflyMonument", CoracaoAnuAssetCategory.Interactive,
                "Crystals/crystal_butterfly_altar", "Models/Crystals/cristal_destino_07",
                0f, 406f, 0f, 3.0f, 4.8f, 3.0f, solid: false,
                CoracaoAnuInteractKind.ButterflyMonumentAltar, CoracaoAnuIds.NucleoPrimordialClassId, 6.0f,
                "Despertar a Borboleta Cosmica & Escolher Monumento", "Awaken Cosmic Butterfly & Pick Monument");

            // 2. ARQUITETURA MONUMENTAL DA BORBOLETA DE ANU
            AddSlot("Landmark_GoldenCitadel_North", CoracaoAnuAssetCategory.Architecture,
                "Architecture/arch_anu_citadel", "Models/AureaNexo/Buildings/building_conclave_citadel_north",
                0f, 462f, 180f, 68f, 108f, 54f, solid: false, yOverride: -6f);

            AddSlot("Landmark_Bastion_Rotunda", CoracaoAnuAssetCategory.Architecture,
                "Architecture/arch_bastion_rotunda", "Models/AureaNexo/Buildings/building_astral_lyceum_rotunda_dome",
                -355f, -295f, 45f, 28f, 24f, 28f, solid: true);
            AddSlot("Landmark_Canyon_Spire", CoracaoAnuAssetCategory.Architecture,
                "Architecture/arch_canyon_spire", "Models/AureaNexo/Buildings/building_noble_spire_house2",
                355f, -295f, -45f, 22f, 30f, 22f, solid: true);

            AddSlot("Arch_ThresholdGate", CoracaoAnuAssetCategory.Architecture,
                "Architecture/arch_threshold_gate", "Models/AureaNexo/Architecture/door_cosmic_portal_arch",
                0f, 250f, 0f, 22f, 16f, 5f, solid: false);
            AddSlot("Arch_VisionGate_West", CoracaoAnuAssetCategory.Architecture,
                "Architecture/arch_vision_gate", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                -92f, 22f, 90f, 18f, 14f, 4f, solid: false);
            AddSlot("Arch_VisionGate_East", CoracaoAnuAssetCategory.Architecture,
                "Architecture/arch_vision_gate", "Models/AureaNexo/Architecture/door_stained_glass_arch",
                92f, 22f, -90f, 18f, 14f, 4f, solid: false);

            // 10 Colunas douradas corintias cercando a Arena do Trono
            for (int i = 0; i < 10; i++)
            {
                float ang = (i / 10f) * (float)(Math.PI * 2.0);
                float px = ArenaCenterX + (float)Math.Cos(ang) * 55f;
                float pz = ArenaCenterZ + (float)Math.Sin(ang) * 55f;
                AddSlot($"Pillar_Throne_{i + 1:00}", CoracaoAnuAssetCategory.Architecture,
                    "Architecture/arch_pillar", "Models/AureaNexo/Architecture/arch_pillar_corinthian",
                    px, pz, i * 36f, 3.6f, 16f, 3.6f, solid: true);
            }

            // Obeliscos flutuantes marcando as 3 asas
            float[,] obelisks =
            {
                { -96f, -412f, 0f }, { 96f, -412f, 0f },
                { -412f, -20f, 20f }, { -378f, 265f, 35f },
                { 412f, -20f, -20f }, { 378f, 265f, -35f },
                { -68f, 226f, 15f }, { 68f, 226f, -15f }
            };
            for (int i = 0; i < obelisks.GetLength(0); i++)
            {
                AddSlot($"Obelisk_Anu_{i + 1:00}", CoracaoAnuAssetCategory.Prop,
                    "Props/prop_anu_obelisk", "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk",
                    obelisks[i, 0], obelisks[i, 1], obelisks[i, 2], 3.2f, 8.6f, 3.2f, solid: true);
            }

            // Estatuas guardias nos extremos das asas
            AddSlot("Guardian_PastTip", CoracaoAnuAssetCategory.Prop,
                "Props/prop_guardian", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                -336f, 250f, 145f, 6f, 10f, 6f, solid: true);
            AddSlot("Guardian_FutureTip", CoracaoAnuAssetCategory.Prop,
                "Props/prop_guardian", "Models/AureaNexo/Props/prop_winged_guardian_statue",
                336f, 250f, -145f, 6f, 10f, 6f, solid: true);

            return list;
        }

        public static List<CoracaoAnuEnemySpawnSpec> GetEnemySpawns()
        {
            var list = new List<CoracaoAnuEnemySpawnSpec>(28);

            void Mob(string id, string species, string pt, string en, CoracaoAnuZoneId z, int lv, float x, float pz, string fb, float h, bool mini = false, bool boss = false)
            {
                int resolvedLv = (mini || boss)
                    ? lv
                    : MapDepthLevelRules.ComputeLinearDepthLevel(x, pz, DefaultSpawnX, DefaultSpawnZ, 130f, 720f, 94, 98);
                list.Add(new CoracaoAnuEnemySpawnSpec
                {
                    SpawnId = id, SpeciesId = species, DisplayNamePt = pt, DisplayNameEn = en,
                    Zone = z, Level = resolvedLv, IsMiniBoss = mini, IsFinalBoss = boss,
                    PosX = x, PosZ = pz, PatrolRadius = boss ? 5f : 7f,
                    DropInModelPath = $"{DropInModelsRoot}/{(boss ? "Bosses/boss_arquiteto_malakor" : "Monsters/" + species)}",
                    FallbackModelPath = fb, VisualHeightMeters = h
                });
            }

            // Salao Fraturado (Lv. 94)
            Mob("anu_hall_01", "anu_omega_sentinel", "Vigia do Salao Partido", "Shattered Hall Watcher", CoracaoAnuZoneId.Zone10a_SalaoFraturado, 94, -56f, -268f, "Models/Monsters/monster_void_beetle", 2.2f);
            Mob("anu_hall_02", "anu_omega_sentinel", "Sentinela de Ouro Fraturado", "Fractured Gold Sentinel", CoracaoAnuZoneId.Zone10a_SalaoFraturado, 94, 56f, -268f, "Models/Monsters/monster_abyssal_eye", 2.2f);

            // Bastiao da Guarnicao Orbital (SO, Lv. 95-97)
            Mob("anu_garrison_01", "eclipse_hollow_knight", "Guarda Orbital Corrompido", "Corrupted Orbital Guard", CoracaoAnuZoneId.Zone10a_SalaoFraturado, 95, -248f, -252f, "Models/Monsters/monster_eclipse_hollow_knight", 2.35f);
            Mob("anu_garrison_02", "anu_omega_sentinel", "Atirador da Guarnicao", "Garrison Gunner", CoracaoAnuZoneId.Zone10a_SalaoFraturado, 96, -318f, -196f, "Models/Monsters/monster_photon_scorpion", 2.15f);
            Mob("anu_garrison_03", "anu_fractured_titan", "Sub-Chefe · Bastião Solar", "Mini-Boss · Solar Bastion", CoracaoAnuZoneId.Zone10a_SalaoFraturado, 97, -342f, -226f, "Models/Monsters/monster_iron_general", 3.1f, mini: true);

            // Canion da Noite Eterna (SE, Lv. 95-97)
            Mob("anu_canyon_01", "eclipse_hollow_knight", "Sombra do Canion", "Canyon Shadow", CoracaoAnuZoneId.Zone10a_SalaoFraturado, 95, 248f, -252f, "Models/Monsters/monster_shadow_inquisitor", 2.35f);
            Mob("anu_canyon_02", "anu_omega_sentinel", "Lobo de Obsidiana", "Obsidian Hound", CoracaoAnuZoneId.Zone10a_SalaoFraturado, 96, 318f, -196f, "Models/Monsters/monster_obsidian_hound", 2.2f);
            Mob("anu_canyon_03", "anu_fractured_titan", "Sub-Chefe · Arauto da Noite", "Mini-Boss · Night Herald", CoracaoAnuZoneId.Zone10a_SalaoFraturado, 97, 342f, -226f, "Models/Monsters/monster_rift_reaper", 3.2f, mini: true);

            // Asa Dourada do Passado (Oeste/NO, Lv. 96-98)
            Mob("anu_past_01", "anu_omega_sentinel", "Eco do Passado · Ceifador de Loop", "Past Echo · Loop Reaper", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 96, -310f, -35f, "Models/Monsters/monster_rift_reaper", 2.5f);
            Mob("anu_past_02", "eclipse_hollow_knight", "Guardiao do Passado Preso", "Bound Past Guardian", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 97, -378f, 35f, "Models/Monsters/monster_eclipse_hollow_knight", 2.4f);
            Mob("anu_past_03", "anu_omega_sentinel", "Cavaleiro do Ontem", "Knight of Yesterday", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 97, -332f, 118f, "Models/Monsters/monster_abyssal_paladin", 2.5f);
            Mob("anu_past_04", "anu_fractured_titan", "Guardiao do Lóbulo Dourado", "Golden Lobe Warden", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 98, -328f, 212f, "Models/Monsters/monster_iron_general", 2.9f);

            // Espinha do Presente Vivo (Centro, Lv. 95-97)
            Mob("anu_present_01", "anu_fractured_titan", "Eco do Presente · Arauto", "Present Echo · Herald", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 96, -42f, -40f, "Models/Monsters/monster_shadow_inquisitor", 2.4f);
            Mob("anu_present_02", "anu_omega_sentinel", "Sentinela da Estase Presente", "Present Stasis Sentinel", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 96, 42f, -40f, "Models/Monsters/monster_void_beetle", 2.25f);
            Mob("anu_present_03", "anu_omega_sentinel", "Observador do Agora", "Watcher of the Now", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 95, 0f, -155f, "Models/Monsters/monster_abyssal_eye", 2.35f);
            Mob("anu_present_04", "anu_twilight_herald", "Escudeiro da Convergencia", "Convergence Squire", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 97, 0f, 128f, "Models/Monsters/monster_abyssal_paladin", 2.55f);

            // Asa Cristalina do Futuro (Leste/NE, Lv. 96-98)
            Mob("anu_future_01", "anu_twilight_herald", "Eco do Futuro · Paladino", "Future Echo · Paladin", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 96, 310f, -35f, "Models/Monsters/monster_abyssal_paladin", 2.6f);
            Mob("anu_future_02", "anu_twilight_herald", "Olho do Futuro Imovel", "Eye of the Fixed Future", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 97, 378f, 35f, "Models/Monsters/monster_abyssal_eye", 2.4f);
            Mob("anu_future_03", "anu_twilight_herald", "Draco de Cristal", "Crystal Wyvern", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 97, 332f, 118f, "Models/Monsters/monster_crystal_wyvern", 2.8f);
            Mob("anu_future_04", "anu_fractured_titan", "Guardiao do Lóbulo Ciano", "Cyan Lobe Warden", CoracaoAnuZoneId.Zone10b_CamarasTresVisoes, 98, 328f, 212f, "Models/Monsters/monster_rift_reaper", 2.9f);

            // Pontes dos Arcos Superiores (Lv. 98)
            Mob("anu_arc_west", "anu_omega_sentinel", "Sentinela do Arco Dourado", "Golden Arc Sentinel", CoracaoAnuZoneId.Zone10c_DilemaLivreArbitrio, 98, -165f, 305f, "Models/Monsters/monster_mecha_bee", 2.3f);
            Mob("anu_arc_east", "anu_twilight_herald", "Sentinela do Arco Ciano", "Cyan Arc Sentinel", CoracaoAnuZoneId.Zone10c_DilemaLivreArbitrio, 98, 165f, 305f, "Models/Monsters/monster_mecha_bee", 2.3f);

            // Limiar 10c (Lv. 97-98)
            Mob("anu_threshold_01", "anu_fractured_titan", "Tita Fraturado de ANU", "Fractured Titan of ANU", CoracaoAnuZoneId.Zone10c_DilemaLivreArbitrio, 98, 0f, 182f, "Models/Monsters/monster_iron_general", 3.2f, mini: true);
            Mob("anu_threshold_02", "anu_twilight_herald", "Guarda do Livre-Arbitrio", "Free Will Guard", CoracaoAnuZoneId.Zone10c_DilemaLivreArbitrio, 97, 44f, 224f, "Models/Monsters/monster_shadow_inquisitor", 2.5f);
            Mob("anu_threshold_03", "anu_twilight_herald", "Guarda da Convergencia", "Convergence Guard", CoracaoAnuZoneId.Zone10c_DilemaLivreArbitrio, 97, -44f, 224f, "Models/Monsters/monster_abyssal_paladin", 2.5f);

            // Chefe Final Supremo 3-Fases (100% / 65% / 30% HP): Arquiteto Malakor
            Mob("anu_boss_malakor", CoracaoAnuIds.MalakorBossId,
                "Arquiteto Malakor - Soberano do Eter Partido",
                "Architect Malakor - Sovereign of Shattered Aether",
                CoracaoAnuZoneId.Zone10d_TronoConvergencia, 100, ArenaCenterX, ArenaCenterZ + 4f,
                "Models/Monsters/monster_anu_titan", 4.4f, boss: true);

            return list;
        }

        private static bool InCircle(float x, float z, float cx, float cz, float r)
        {
            float dx = x - cx;
            float dz = z - cz;
            return dx * dx + dz * dz <= r * r;
        }

        private static bool InEllipse(float x, float z, float cx, float cz, float rx, float rz)
        {
            float dx = (x - cx) / Math.Max(0.01f, rx);
            float dz = (z - cz) / Math.Max(0.01f, rz);
            return dx * dx + dz * dz <= 1f;
        }

        private static bool PointNearSegment(float px, float pz, float ax, float az, float bx, float bz, float halfWidth, out float t)
        {
            float vx = bx - ax;
            float vz = bz - az;
            float lenSq = vx * vx + vz * vz;
            if (lenSq < 1e-4f)
            {
                t = 0f;
                return InCircle(px, pz, ax, az, halfWidth);
            }
            t = Clamp01(((px - ax) * vx + (pz - az) * vz) / lenSq);
            float cx = ax + vx * t;
            float cz = az + vz * t;
            float dx = px - cx;
            float dz = pz - cz;
            return dx * dx + dz * dz <= halfWidth * halfWidth;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
