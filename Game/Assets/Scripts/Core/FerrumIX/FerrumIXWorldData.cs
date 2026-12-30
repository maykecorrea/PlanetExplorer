using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.FerrumIX
{
    public enum FerrumIXZoneId
    {
        Zone03a_PlataformaOxidada = 0,
        Zone03b_CupulasCivis = 1,
        Zone03c_MalhaDePressao = 2,
        Zone03d_NucleoDaRefinaria = 3
    }

    public enum FerrumIXAssetCategory
    {
        Structure = 0,
        Bridge = 1,
        Dome = 2,
        Machinery = 3,
        Interactive = 4,
        Npc = 5,
        Prop = 6,
        Vfx = 7
    }

    public enum FerrumIXInteractKind
    {
        None = 0,
        Checkpoint = 1,
        DanteCompanion = 2,
        DoctorNedaDilemma = 3,
        ManometerAlpha = 4,
        ManometerBeta = 5,
        ManometerGamma = 6,
        RefineryBlastGate = 7,
        MedicStation = 8,
        TreasureChest = 9,
        SuperChest = 10,
        KineticCrystalAltar = 11,
        MothershipExtractionPad = 12
    }

    public sealed class FerrumIXAssetSlotSpec
    {
        public string SlotId;
        public FerrumIXAssetCategory Category;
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
        public FerrumIXInteractKind InteractKind = FerrumIXInteractKind.None;
        public string InteractRefId = "";
        public float InteractRadiusMeters = 4.2f;
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsInteractable => InteractKind != FerrumIXInteractKind.None;
    }

    public sealed class FerrumIXEnemySpawnSpec
    {
        public string SpawnId;
        public string SpeciesId;
        public string DisplayNamePt;
        public string DisplayNameEn;
        public FerrumIXZoneId Zone;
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
    /// Planta analítica 100% C# puro (zero UnityEngine) da <b>3ª Fase — Ferrum-IX (2000m × 2000m)</b>:
    /// topologia <b>Caldeira Vulcânica em Espiral Descendente</b> (<see cref="OpenWorldTopologyKind.DescendingVolcanicSpiralCaldera"/>),
    /// preservando integralmente o núcleo interno (<c>±480m</c>) do NO (<c>(-360, 340)</c>, <c>Y = +24m</c>) até a Arena SE do General Kargos (<c>(290, -240)</c>, <c>Y = 0m</c>),
    /// cercado por um Anel da Caldeira Externa caminhável (<c>R = 455..920m</c>) conectado por 4 rampas/viadutos cardeais.
    /// </summary>
    public static class FerrumIXWorldData
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.DescendingVolcanicSpiralCaldera;
        public const float HalfExtentMeters = 1000f; // -1000m .. +1000m (2000m × 2000m)

        // Anel da Caldeira Externa caminhável (fronteira basáltica 2000x2000m preservando todo o núcleo ±480m)
        public const float OuterRingInnerRadius = 455f;
        public const float OuterRingOuterRadius = 920f;
        public const float OuterRingBaseElevationY = 3.0f;

        public const float DefaultSpawnX = -360f;
        public const float DefaultSpawnZ = 340f;
        public const float ArenaCenterX = 290f;
        public const float ArenaCenterZ = -240f;
        public const float ArenaRadius = 56f;

        // Antecâmara da Refinaria e Portão Blindado (entrada única para a Caldeira de Kargos)
        public const float AntechamberCenterX = 175f;
        public const float AntechamberCenterZ = -310f;
        public const float AntechamberY = 3.0f;
        public const float BlastGateX = 228f;
        public const float BlastGateZ = -276f;

        // 2 Checkpoints adicionais para Fast-Travel [M] (preservando os 3 IDs originais em FerrumIXIds)
        public const string Checkpoint04AshDesertId = "cp_ferrum_04_ash_desert";
        public const string Checkpoint05PressureGridId = "cp_ferrum_05_pressure_grid";

        private static readonly float[] BlastGateNormal = Normalize2(ArenaCenterX - AntechamberCenterX, ArenaCenterZ - AntechamberCenterZ);

        // Segmentos de estrada espiral e viadutos (ax, az, ay, bx, bz, by, halfWidth)
        private static readonly float[][] RoadSegments =
        {
            // H1 NO -> H2 N (Deserto de Cinzas)
            new[] { -332f, 344f, 24f,  -152f, 372f, 22f,  30f },
            new[] { -152f, 372f, 22f,    20f, 380f, 20f,  30f },
            // H2 N -> H3 NE (Malha de Pressão)
            new[] {   92f, 368f, 20f,   206f, 326f, 19f,  30f },
            new[] {  206f, 326f, 19f,   300f, 260f, 18f,  30f },
            // H1 NO -> H4 O-C (Descida Oeste dos Aquedutos)
            new[] { -346f, 294f, 24f,  -254f, 166f, 19f,  28f },
            new[] { -254f, 166f, 19f,  -160f,  40f, 14f,  28f },
            // H3 NE -> H4 O-C (Grande Viaduto Transversal de Ferro Líquido)
            new[] {  226f, 224f, 18f,    30f, 130f, 16f,  26f },
            new[] {   30f, 130f, 16f,  -160f,  40f, 14f,  26f },
            // H4 O-C -> H5 SO (Cúpula Sul)
            new[] { -208f, -20f, 14f,  -268f,-154f, 13f,  28f },
            new[] { -268f,-154f, 13f,  -320f,-280f, 12f,  28f },
            // H5 SO -> H6 Sul (Fossas Abissais de Escavação)
            new[] { -244f,-298f, 12f,   -92f,-344f,  9f,  28f },
            new[] {  -92f,-344f,  9f,    60f,-360f,  6f,  28f },
            // H4 O-C -> H6 Sul (Viaduto Interno da Caldeira)
            new[] {  -98f, -18f, 14f,   -18f,-192f, 10f,  24f },
            new[] {  -18f,-192f, 10f,    60f,-360f,  6f,  24f },
            // H3 NE -> Antecâmara SE (Descida Leste da Espiral — converge fora do Portão Blindado!)
            new[] {  302f, 174f, 18f,   292f,  28f, 12f,  24f },
            new[] {  292f,  28f, 12f,   224f,-148f,  7f,  24f },
            new[] {  224f,-148f,  7f,   175f,-310f,  3f,  24f },
            // H6 Sul -> Antecâmara SE
            new[] {  112f,-340f,  6f,   175f,-310f,  3f,  30f },
            // Antecâmara SE -> Arena Kargos SE (Rampa do Portão Blindado)
            new[] {  175f,-310f,  3f,   258f,-258f,  0f,  26f },
            new[] {  258f,-258f,  0f,   290f,-240f,  0f,  28f }
        };

        // 4 rampas/viadutos cardeais conectando o núcleo interno ao Anel da Caldeira Externa (R = 455..920m)
        // Formato: (ax, az, ay, bx, bz, byOrNaN, halfWidth) — NaN resolve dinamicamente via SampleOuterRingHeight(bx, bz)
        private static readonly float[][] OuterCausewaySegments =
        {
            // Norte (+Z): H2 Deserto de Cinzas -> Anel Externo
            new[] {    0f,  454f, 20.0f,    0f,  574f, float.NaN, 20f },
            // Leste (+X): Espiral Leste -> Viaduto sobre lava -> Anel Externo
            new[] {  292f,   28f, 12.0f,  440f,    0f, 8.0f,      20f },
            new[] {  440f,    0f,  8.0f,  560f,    0f, float.NaN, 20f },
            // Sul (-Z): H6 Fossas de Escavação (25m a leste da AcidPit_South) -> Anel Externo
            new[] {   60f, -434f,  6.0f,   60f, -564f, float.NaN, 20f },
            // Oeste (-X): H4 Aquedutos -> Anel Externo
            new[] { -266f,   40f, 14.0f, -420f,   40f, 9.0f,      20f },
            new[] { -420f,   40f,  9.0f, -560f,   40f, float.NaN, 20f }
        };

        public static string GetZoneDisplayName(FerrumIXZoneId zone, bool english = false)
        {
            switch (zone)
            {
                case FerrumIXZoneId.Zone03a_PlataformaOxidada:
                    return english ? "03a · Smoke Platform & Ash Desert" : "03a · Plataforma da Fumaça & Cinzas";
                case FerrumIXZoneId.Zone03b_CupulasCivis:
                    return english ? "03b · South Dome & Iron Aqueducts" : "03b · Cúpula Sul & Aquedutos";
                case FerrumIXZoneId.Zone03c_MalhaDePressao:
                    return english ? "03c · Steam Pressure Grid" : "03c · Torres de Vapor (Malha de Pressão)";
                case FerrumIXZoneId.Zone03d_NucleoDaRefinaria:
                    return english ? "03d · Excavation Pits & Kargos Caldera" : "03d · Fossas & Caldeira de Kargos";
                default:
                    return "Ferrum-IX";
            }
        }

        public static FerrumIXZoneId ClassifyZone(float x, float z)
        {
            if ((x < 140f && z > 210f) || (x < -190f && z > 150f))
                return FerrumIXZoneId.Zone03a_PlataformaOxidada;
            if (x >= 140f && z > 10f)
                return FerrumIXZoneId.Zone03c_MalhaDePressao;
            if (x < -40f && z <= 210f)
                return FerrumIXZoneId.Zone03b_CupulasCivis;
            return FerrumIXZoneId.Zone03d_NucleoDaRefinaria;
        }

        /// <summary>
        /// Verifica se um passo cruza o Portão Blindado da Refinaria na rampa Antecâmara -> Arena SE.
        /// </summary>
        public static bool IsCrossingBlastGate(float curX, float curZ, float nextX, float nextZ)
        {
            float nx = BlastGateNormal[0];
            float nz = BlastGateNormal[1];
            float curD = (curX - BlastGateX) * nx + (curZ - BlastGateZ) * nz;
            float nextD = (nextX - BlastGateX) * nx + (nextZ - BlastGateZ) * nz;
            float cross = Math.Abs((nextX - BlastGateX) * (-nz) + (nextZ - BlastGateZ) * nx);
            return cross <= 34f && curD <= 1.5f && nextD > -1.0f;
        }

        public static bool IsMoltenLavaChannel(float x, float z)
        {
            // Fosso circular de magma ao redor da Caldeira de Kargos SE
            float dxA = x - ArenaCenterX;
            float dzA = z - ArenaCenterZ;
            float distA = (float)Math.Sqrt(dxA * dxA + dzA * dzA);
            if (distA > ArenaRadius + 2f && distA < ArenaRadius + 46f) return true;

            // Rio principal de ferro líquido cortando o coração da caldeira (sob o viaduto transversal e descida leste)
            float dMain1 = PlanetaryHabitatSystem.DistanceToSegment(x, z, -260f, 215f, 185f, 65f);
            if (dMain1 < 28f) return true;

            float dMain2 = PlanetaryHabitatSystem.DistanceToSegment(x, z, 185f, 65f, 390f, -60f);
            if (dMain2 < 26f) return true;

            // Garganta de lava sul separando os Aquedutos das Fossas e Cúpula
            float dSouthGorge = PlanetaryHabitatSystem.DistanceToSegment(x, z, -120f, -150f, 210f, -195f);
            if (dSouthGorge < 32f) return true;

            return false;
        }

        public static bool IsAcidTrench(float x, float z)
        {
            // Trincheiras ácidas flanqueando a Cúpula Sul SO
            float dNorth = PlanetaryHabitatSystem.DistanceToSegment(x, z, -445f, -185f, -205f, -165f);
            if (dNorth < 18f) return true;

            float dSouth = PlanetaryHabitatSystem.DistanceToSegment(x, z, -445f, -370f, -185f, -395f);
            if (dSouth < 18f) return true;

            // Fossa ácida na escavação sul
            if (PlanetaryHabitatSystem.InEllipse(x, z, -40f, -430f, 75f, 22f)) return true;

            return false;
        }

        /// <summary>
        /// Retorna <c>true</c> quando (x, z) cai em uma das 8 plataformas elevadas ou estradas espirais internas originais.
        /// </summary>
        public static bool IsOnInnerDeckOrRoad(float x, float z)
        {
            return TrySampleInnerDeckOrRoadY(x, z, out _);
        }

        /// <summary>
        /// Retorna <c>true</c> quando (x, z) cai sobre uma das 4 rampas/viadutos cardeais de acesso ao Anel Externo.
        /// </summary>
        public static bool IsOnOuterCauseway(float x, float z, float extraMarginMeters = 0f)
        {
            float margin = Math.Max(0f, extraMarginMeters);
            for (int i = 0; i < OuterCausewaySegments.Length; i++)
            {
                var s = OuterCausewaySegments[i];
                float endY = float.IsNaN(s[5]) ? SampleOuterRingHeight(s[3], s[4]) : s[5];
                if (TrySampleSegment(x, z, s[0], s[1], s[2], s[3], s[4], endY, s[6] + margin, out _))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Retorna <c>true</c> quando (x, z) está no Anel da Caldeira Externa basáltico (R = 455..920m),
        /// fora de canais de lava e trincheiras ácidas.
        /// </summary>
        public static bool IsOnOuterCalderaRing(float x, float z)
        {
            float radial = (float)Math.Sqrt(x * x + z * z);
            if (radial < OuterRingInnerRadius || radial > OuterRingOuterRadius)
                return false;
            return !IsMoltenLavaChannel(x, z) && !IsAcidTrench(x, z);
        }

        /// <summary>
        /// Altura suave e ondulada do Anel da Caldeira Externa (faixa garantida [0.0m, 6.0m]),
        /// ficando sempre abaixo dos decks internos e rampas cardeais (zero clipping).
        /// </summary>
        public static float SampleOuterRingHeight(float x, float z)
        {
            float macro = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0032f, z * 0.0032f, seed: 307, octaves: 3);
            float detail = PlanetaryHabitatSystem.SampleFbm2D(x * 0.011f, z * 0.011f, seed: 311, octaves: 2);
            return OuterRingBaseElevationY + (macro - 0.5f) * 4.5f + (detail - 0.5f) * 1.5f;
        }

        /// <summary>
        /// Retorna os 6 segmentos (ax, az, ay, bx, bz, by, halfWidth) das 4 rampas/viadutos cardeais com Y final já resolvido.
        /// </summary>
        public static float[][] GetOuterCausewaySegments()
        {
            var resolved = new float[OuterCausewaySegments.Length][];
            for (int i = 0; i < OuterCausewaySegments.Length; i++)
            {
                var s = OuterCausewaySegments[i];
                float endY = float.IsNaN(s[5]) ? SampleOuterRingHeight(s[3], s[4]) : s[5];
                resolved[i] = new[] { s[0], s[1], s[2], s[3], s[4], endY, s[6] };
            }
            return resolved;
        }

        private static bool TrySampleInnerDeckOrRoadY(float x, float z, out float bestY)
        {
            bool found = false;
            float accY = -12f;

            void TryPlate(float y)
            {
                if (!found || y > accY)
                {
                    accY = y;
                    found = true;
                }
            }

            // 1. Plataforma da Fumaça / Pouso NO (-360, 340), Y = +24m
            if (PlanetaryHabitatSystem.InEllipse(x, z, -360f, 340f, 74f, 74f))
                TryPlate(24f);

            // 2. Deserto de Cinzas Magnéticas Norte (20, 380), Y = +20m
            if (PlanetaryHabitatSystem.InEllipse(x, z, 20f, 380f, 128f, 78f))
                TryPlate(20f);

            // 3. Torres de Vapor da Malha de Pressão NE (300, 260), Y = +18m
            if (PlanetaryHabitatSystem.InEllipse(x, z, 300f, 260f, 94f, 94f))
                TryPlate(18f);

            // 4. Aquedutos de Ferro Líquido Oeste-Centro (-160, 40), Y = +14m
            if (PlanetaryHabitatSystem.InEllipse(x, z, -160f, 40f, 110f, 84f))
                TryPlate(14f);

            // 5. Cúpula Sul & Dra. Neda SO (-320, -280), Y = +12m
            if (PlanetaryHabitatSystem.InEllipse(x, z, -320f, -280f, 92f, 92f))
                TryPlate(12f);

            // 6. Fossas Abissais de Escavação Sul (60, -360), Y = +6m
            if (PlanetaryHabitatSystem.InEllipse(x, z, 60f, -360f, 114f, 78f))
                TryPlate(6f);

            // 6b. Antecâmara da Refinaria SE (175, -310), Y = +3m
            if (PlanetaryHabitatSystem.InEllipse(x, z, AntechamberCenterX, AntechamberCenterZ, 48f, 44f))
                TryPlate(AntechamberY);

            // 7. Arena da Caldeira de Magma de Kargos SE (290, -240), R = 56m, Y = 0m
            if (PlanetaryHabitatSystem.InEllipse(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius, ArenaRadius))
                TryPlate(0f);

            // Estradas espirais e viadutos contínuos sobre os rios de lava
            for (int i = 0; i < RoadSegments.Length; i++)
            {
                var s = RoadSegments[i];
                if (TrySampleSegment(x, z, s[0], s[1], s[2], s[3], s[4], s[5], s[6], out float segY))
                    TryPlate(segY);
            }

            bestY = accY;
            return found;
        }

        private static float ApplyDeckClearanceClamps(float x, float z, float y)
        {
            if (PlanetaryHabitatSystem.InEllipse(x, z, ArenaCenterX, ArenaCenterZ, ArenaRadius + 24f, ArenaRadius + 24f))
                y = Math.Min(y, -4.5f);
            if (PlanetaryHabitatSystem.InEllipse(x, z, 60f, -360f, 128f, 92f))
                y = Math.Min(y, 2.0f);
            return y;
        }

        private static float Smoothstep01(float edge0, float edge1, float value)
        {
            float span = edge1 - edge0;
            if (Math.Abs(span) < 1e-6f) return value >= edge1 ? 1f : 0f;
            float t = Clamp01((value - edge0) / span);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Amostra a altura caminhável oficial <c>Y</c> em qualquer coordenada do mundo 2000m × 2000m.
        /// Todas as 7 áreas/habitats internas permanecem intactas e conectadas via 4 rampas cardeais ao Anel da Caldeira Externa (R = 455..920m).
        /// </summary>
        public static float SampleWalkableFloorY(float x, float z, out bool walkable)
        {
            bool found = TrySampleInnerDeckOrRoadY(x, z, out float bestY);

            void TryPlate(float y)
            {
                if (!found || y > bestY)
                {
                    bestY = y;
                    found = true;
                }
            }

            // 4 rampas/viadutos cardeais conectando o núcleo interno ao Anel da Caldeira Externa
            for (int i = 0; i < OuterCausewaySegments.Length; i++)
            {
                var s = OuterCausewaySegments[i];
                float endY = float.IsNaN(s[5]) ? SampleOuterRingHeight(s[3], s[4]) : s[5];
                if (TrySampleSegment(x, z, s[0], s[1], s[2], s[3], s[4], endY, s[6], out float segY))
                    TryPlate(segY);
            }

            // Anel da Caldeira Externa basáltico (R = 455..920m, fora de lava e trincheiras ácidas)
            if (IsOnOuterCalderaRing(x, z))
            {
                float ringY = ApplyDeckClearanceClamps(x, z, SampleOuterRingHeight(x, z));
                TryPlate(ringY);
            }

            walkable = found;
            return found ? bestY : SampleTerrainVisualY(x, z);
        }

        /// <summary>
        /// Altura visual do relevo vulcânico fora das plataformas.
        /// Preserva a caldeira interna, transiciona suavemente para o Anel da Caldeira Externa (R = 455..920m)
        /// e abre em declive suave além de 920m..985m para o Horizonte Sem Fim (zero paredão!).
        /// </summary>
        public static float SampleTerrainVisualY(float x, float z)
        {
            if (IsMoltenLavaChannel(x, z)) return -9.2f;
            if (IsAcidTrench(x, z)) return -5.6f;

            // Inclinação macro da caldeira interna preservada na faixa ±500m (+16m NO -> -6m SE)
            float innerNx = Math.Max(-1f, Math.Min(1f, x / 500f));
            float innerNz = Math.Max(-1f, Math.Min(1f, z / 500f));
            float calderaSlope = (-innerNx + innerNz) * 7.5f + 4.0f;

            float fbm = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0085f, z * 0.0085f, seed: 303, octaves: 4);
            float ridge = (fbm - 0.5f) * 14f;
            float innerY = calderaSlope + ridge;

            // Anel da Caldeira Externa basáltico plano-ondulado (R = 455..920m)
            float radial = (float)Math.Sqrt(x * x + z * z);
            float outerY = SampleOuterRingHeight(x, z);
            float ringBlend = Smoothstep01(415f, OuterRingInnerRadius, radial);
            float y = ringBlend >= 1f ? outerY : Lerp(innerY, outerY, ringBlend);

            // Depressão aberta suave nas bordas 920..985m+ para o Horizonte Sem Fim (zero paredão!)
            float edgeDist = Math.Max(0f, Math.Max(Math.Abs(x), Math.Abs(z)) - OuterRingOuterRadius);
            float radialBeyond = Math.Max(0f, radial - OuterRingOuterRadius);
            float openDrop = Math.Min(radialBeyond, 65f) * 0.22f
                           + Math.Max(0f, radialBeyond - 65f) * 0.08f
                           + edgeDist * 0.14f;
            y -= openDrop;

            // Mantém a malha abaixo dos pisos caminháveis mais próximos para evitar clipping
            y = ApplyDeckClearanceClamps(x, z, y);

            // Rebaixo garantido nas extremidades além de ±985m
            if (Math.Abs(x) >= 985f || Math.Abs(z) >= 985f)
                y = Math.Min(y, -8.5f - openDrop * 0.20f);

            return y;
        }

        public static List<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return new List<PlanetaryHabitatDef>
            {
                new PlanetaryHabitatDef
                {
                    Id = "ferrum_hab_smoke_platform",
                    NamePt = "Plataforma da Fumaça",
                    NameEn = "Smoke Landing Platform",
                    SubtitlePt = "Base de pouso industrial · NO",
                    SubtitleEn = "Industrial landing deck · NW",
                    CenterX = -360f, CenterZ = 340f, RadiusX = 95f, RadiusZ = 95f,
                    PrimaryElevationY = 24f, MinLevel = 22, MaxLevel = 24,
                    EnvironmentEffect = HabitatEnvironmentEffect.GeothermalUpdraft,
                    FogTintRgb = new HabitatRgb(0.32f, 0.17f, 0.10f),
                    GroundTintRgb = new HabitatRgb(0.40f, 0.28f, 0.20f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.72f, 0.44f),
                    NativeSpeciesIds = new[] { FerrumIXIds.SlagHoundSpeciesId },
                    ExplorerXpReward = 220, ExplorerDustReward = 25, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "ferrum_hab_magnetic_ash_desert",
                    NamePt = "Deserto de Cinzas Magnéticas",
                    NameEn = "Magnetic Ash Desert",
                    SubtitlePt = "Dunas metálicas e tempestades · Norte",
                    SubtitleEn = "Metallic dunes & ash squalls · North",
                    CenterX = 20f, CenterZ = 380f, RadiusX = 148f, RadiusZ = 96f,
                    PrimaryElevationY = 20f, MinLevel = 24, MaxLevel = 26,
                    EnvironmentEffect = HabitatEnvironmentEffect.SandstormGust,
                    FogTintRgb = new HabitatRgb(0.28f, 0.20f, 0.14f),
                    GroundTintRgb = new HabitatRgb(0.34f, 0.26f, 0.22f),
                    LightTintRgb = new HabitatRgb(0.95f, 0.68f, 0.42f),
                    NativeSpeciesIds = new[] { FerrumIXIds.SlagHoundSpeciesId, FerrumIXIds.SmogDroneSpeciesId },
                    ExplorerXpReward = 320, ExplorerDustReward = 35
                },
                new PlanetaryHabitatDef
                {
                    Id = "ferrum_hab_pressure_grid_towers",
                    NamePt = "Torres de Vapor da Malha de Pressão",
                    NameEn = "Pressure Grid Steam Towers",
                    SubtitlePt = "3 Manômetros Alfa, Beta e Gama · NE",
                    SubtitleEn = "3 Manometers Alpha, Beta & Gamma · NE",
                    CenterX = 300f, CenterZ = 260f, RadiusX = 116f, RadiusZ = 112f,
                    PrimaryElevationY = 18f, MinLevel = 26, MaxLevel = 29,
                    EnvironmentEffect = HabitatEnvironmentEffect.IonicStormSquall,
                    FogTintRgb = new HabitatRgb(0.34f, 0.22f, 0.12f),
                    GroundTintRgb = new HabitatRgb(0.46f, 0.30f, 0.20f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.62f, 0.30f),
                    NativeSpeciesIds = new[] { FerrumIXIds.SmogDroneSpeciesId, FerrumIXIds.RailTrooperSpeciesId },
                    ExplorerXpReward = 400, ExplorerDustReward = 45
                },
                new PlanetaryHabitatDef
                {
                    Id = "ferrum_hab_iron_aqueducts",
                    NamePt = "Aquedutos de Ferro Líquido",
                    NameEn = "Molten Iron Aqueducts",
                    SubtitlePt = "Viadutos suspensos sobre magma · Oeste-Centro",
                    SubtitleEn = "Viaducts suspended over magma · West-Center",
                    CenterX = -160f, CenterZ = 40f, RadiusX = 130f, RadiusZ = 104f,
                    PrimaryElevationY = 14f, MinLevel = 26, MaxLevel = 29,
                    EnvironmentEffect = HabitatEnvironmentEffect.GeothermalUpdraft,
                    FogTintRgb = new HabitatRgb(0.38f, 0.16f, 0.08f),
                    GroundTintRgb = new HabitatRgb(0.42f, 0.20f, 0.12f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.52f, 0.20f),
                    NativeSpeciesIds = new[] { FerrumIXIds.SlagHoundSpeciesId, FerrumIXIds.RailTrooperSpeciesId },
                    ExplorerXpReward = 380, ExplorerDustReward = 42
                },
                new PlanetaryHabitatDef
                {
                    Id = "ferrum_hab_south_civic_dome",
                    NamePt = "Cúpula Sul",
                    NameEn = "South Civic Dome",
                    SubtitlePt = "Abrigo de Dra. Neda & 400 Operários · SO",
                    SubtitleEn = "Dr. Neda's Shelter & 400 Workers · SW",
                    CenterX = -320f, CenterZ = -280f, RadiusX = 114f, RadiusZ = 114f,
                    PrimaryElevationY = 12f, MinLevel = 25, MaxLevel = 28,
                    EnvironmentEffect = HabitatEnvironmentEffect.None,
                    FogTintRgb = new HabitatRgb(0.14f, 0.22f, 0.26f),
                    GroundTintRgb = new HabitatRgb(0.28f, 0.34f, 0.38f),
                    LightTintRgb = new HabitatRgb(0.48f, 0.88f, 1.00f),
                    NativeSpeciesIds = new[] { FerrumIXIds.SmogDroneSpeciesId },
                    ExplorerXpReward = 360, ExplorerDustReward = 40, IsSafeSanctuary = true
                },
                new PlanetaryHabitatDef
                {
                    Id = "ferrum_hab_excavation_pits",
                    NamePt = "Fossas Abissais de Escavação",
                    NameEn = "Abyssal Excavation Pits",
                    SubtitlePt = "Trincheiras ácidas e antecâmara · Sul",
                    SubtitleEn = "Acid trenches & antechamber · South",
                    CenterX = 60f, CenterZ = -360f, RadiusX = 132f, RadiusZ = 96f,
                    PrimaryElevationY = 6f, MinLevel = 29, MaxLevel = 32,
                    EnvironmentEffect = HabitatEnvironmentEffect.AcidSporeMist,
                    FogTintRgb = new HabitatRgb(0.22f, 0.24f, 0.10f),
                    GroundTintRgb = new HabitatRgb(0.26f, 0.30f, 0.18f),
                    LightTintRgb = new HabitatRgb(0.76f, 0.88f, 0.32f),
                    NativeSpeciesIds = new[] { FerrumIXIds.RailTrooperSpeciesId, FerrumIXIds.SiegeWalkerSpeciesId },
                    ExplorerXpReward = 420, ExplorerDustReward = 50
                },
                new PlanetaryHabitatDef
                {
                    Id = "ferrum_hab_kargos_caldera",
                    NamePt = "Caldeira de Magma de Kargos",
                    NameEn = "Kargos Magma Caldera",
                    SubtitlePt = "Arena do General Blindado · SE",
                    SubtitleEn = "Armored General's Arena · SE",
                    CenterX = ArenaCenterX, CenterZ = ArenaCenterZ, RadiusX = 76f, RadiusZ = 76f,
                    PrimaryElevationY = 0f, MinLevel = 33, MaxLevel = 34,
                    EnvironmentEffect = HabitatEnvironmentEffect.SolarHeatPolarity,
                    FogTintRgb = new HabitatRgb(0.42f, 0.12f, 0.06f),
                    GroundTintRgb = new HabitatRgb(0.32f, 0.12f, 0.08f),
                    LightTintRgb = new HabitatRgb(1.00f, 0.42f, 0.12f),
                    NativeSpeciesIds = new[] { FerrumIXIds.IronGeneralBossId },
                    ExplorerXpReward = 550, ExplorerDustReward = 75
                }
            };
        }

        public static List<HabitatLoreShrineDef> GetLoreShrines()
        {
            return new List<HabitatLoreShrineDef>
            {
                new HabitatLoreShrineDef
                {
                    ShrineId = "ferrum_shrine_01_smoke",
                    HabitatId = "ferrum_hab_smoke_platform",
                    PosX = -324f, PosZ = 312f,
                    TitlePt = "Placa de Embarque da Fundição 9",
                    TitleEn = "Foundry 9 Boarding Plaque",
                    LoreTextPt = "Quando os fornos pararam de obedecer ao relógio orbital, o céu virou ferrugem viva.",
                    LoreTextEn = "When the furnaces stopped obeying the orbital clock, the sky turned into living rust.",
                    FallbackModelPath = "Models/KharDun/floor_inscription_tablet"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "ferrum_shrine_02_ash",
                    HabitatId = "ferrum_hab_magnetic_ash_desert",
                    PosX = 34f, PosZ = 408f,
                    TitlePt = "Marco das Cinzas Polarizadas",
                    TitleEn = "Polarized Ash Marker",
                    LoreTextPt = "Os grãos de escória aqui alinham-se sempre para o coração térmico no sudeste.",
                    LoreTextEn = "Every slag grain here aligns toward the thermal heart in the southeast.",
                    FallbackModelPath = "Models/KharDun/prop_crystal_pedestal"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "ferrum_shrine_03_pressure",
                    HabitatId = "ferrum_hab_pressure_grid_towers",
                    PosX = 286f, PosZ = 314f,
                    TitlePt = "Registro da Malha Hidráulica",
                    TitleEn = "Hydraulic Grid Record",
                    LoreTextPt = "Três válvulas dividem o peso da caldeira: equalizá-las salva a Cúpula Sul do colapso.",
                    LoreTextEn = "Three valves share the boiler load: equalizing them spares the South Dome from collapse.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "ferrum_shrine_04_aqueduct",
                    HabitatId = "ferrum_hab_iron_aqueducts",
                    PosX = -132f, PosZ = 76f,
                    TitlePt = "Estela do Aqueduto Carmesim",
                    TitleEn = "Crimson Aqueduct Stele",
                    LoreTextPt = "Duzentas toneladas de ferro fundido cruzam estas pontes por minuto rumo à cidadela.",
                    LoreTextEn = "Two hundred tons of molten iron cross these spans every minute toward the citadel.",
                    FallbackModelPath = "Models/AureaNexo/Props/prop_crystal_lantern_cage"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "ferrum_shrine_05_dome",
                    HabitatId = "ferrum_hab_south_civic_dome",
                    PosX = -280f, PosZ = -262f,
                    TitlePt = "Voto dos 400 Operários",
                    TitleEn = "Vow of the 400 Workers",
                    LoreTextPt = "A Dra. Neda redirecionou o escudo térmico inteiro para manter crianças longe do enxofre.",
                    LoreTextEn = "Dr. Neda rerouted the entire thermal shield to keep children clear of the sulfur mist.",
                    FallbackModelPath = "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk"
                },
                new HabitatLoreShrineDef
                {
                    ShrineId = "ferrum_shrine_06_pits",
                    HabitatId = "ferrum_hab_excavation_pits",
                    PosX = 86f, PosZ = -388f,
                    TitlePt = "Diário de Escavação · Nível Abissal",
                    TitleEn = "Excavation Log · Abyssal Tier",
                    LoreTextPt = "Abaixo da sexta trincheira, o Cristal Cinético já vibrava no compasso do General Kargos.",
                    LoreTextEn = "Beneath the sixth trench, the Kinetic Crystal already pulsed to General Kargos' stride.",
                    FallbackModelPath = "Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument"
                }
            };
        }

        public static List<FerrumIXAssetSlotSpec> GetWorldAssetSlots()
        {
            var list = new List<FerrumIXAssetSlotSpec>(112);

            void AddSlot(
                string id, FerrumIXAssetCategory cat, string dropIn, string fallback,
                float x, float z, float yaw, float sx, float sy, float sz,
                bool solid = false,
                FerrumIXInteractKind interact = FerrumIXInteractKind.None,
                string refId = "", float radius = 4.5f,
                string namePt = "", string nameEn = "", float yOverride = float.NaN)
            {
                float y = float.IsNaN(yOverride) ? SampleWalkableFloorY(x, z, out _) : yOverride;
                list.Add(new FerrumIXAssetSlotSpec
                {
                    SlotId = id,
                    Category = cat,
                    DropInResourcePath = $"{FerrumIXIds.DropInModelsRoot}/{dropIn}",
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
            // 1. INTERAGÍVEIS [F] OFICIAIS (todos com visual 3D real < 24m!)
            // =========================================================================
            // 5 Checkpoints Monólitos Cósmicos (preserva os 3 IDs originais + 2 novos para Fast-Travel [M])
            AddSlot("CP_01_Platform", FerrumIXAssetCategory.Interactive,
                "Interactives/checkpoint_ferrum_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -382f, 314f, 30f, 2.6f, 3.0f, 2.6f, solid: true,
                FerrumIXInteractKind.Checkpoint, FerrumIXIds.Checkpoint01Platform, 4.4f,
                "Ativar Checkpoint · Plataforma da Fumaça", "Activate Checkpoint · Smoke Platform");

            AddSlot("CP_04_AshDesert", FerrumIXAssetCategory.Interactive,
                "Interactives/checkpoint_ferrum_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -60f, 370f, 15f, 2.6f, 3.0f, 2.6f, solid: true,
                FerrumIXInteractKind.Checkpoint, Checkpoint04AshDesertId, 4.4f,
                "Ativar Checkpoint · Deserto de Cinzas", "Activate Checkpoint · Ash Desert");

            AddSlot("CP_05_PressureGrid", FerrumIXAssetCategory.Interactive,
                "Interactives/checkpoint_ferrum_monolith", "Prefabs/World/PD_CheckpointMonolith",
                246f, 232f, -45f, 2.6f, 3.0f, 2.6f, solid: true,
                FerrumIXInteractKind.Checkpoint, Checkpoint05PressureGridId, 4.4f,
                "Ativar Checkpoint · Malha de Pressão", "Activate Checkpoint · Pressure Grid");

            AddSlot("CP_02_SouthDome", FerrumIXAssetCategory.Interactive,
                "Interactives/checkpoint_ferrum_monolith", "Prefabs/World/PD_CheckpointMonolith",
                -284f, -298f, 45f, 2.6f, 3.0f, 2.6f, solid: true,
                FerrumIXInteractKind.Checkpoint, FerrumIXIds.Checkpoint02SouthDome, 4.4f,
                "Ativar Checkpoint · Cúpula Sul", "Activate Checkpoint · South Dome");

            AddSlot("CP_03_Refinery", FerrumIXAssetCategory.Interactive,
                "Interactives/checkpoint_ferrum_monolith", "Prefabs/World/PD_CheckpointMonolith",
                156f, -328f, 35f, 2.6f, 3.0f, 2.6f, solid: true,
                FerrumIXInteractKind.Checkpoint, FerrumIXIds.Checkpoint03Refinery, 4.4f,
                "Ativar Checkpoint · Antecâmara da Refinaria", "Activate Checkpoint · Refinery Antechamber");

            // Farol de Extração para a Nave-Mãe (NO Plataforma da Fumaça)
            AddSlot("Beacon_MothershipExtract", FerrumIXAssetCategory.Interactive,
                "Interactives/beacon_ferrum_orbital_extraction", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon",
                -392f, 368f, -135f, 3.4f, 4.6f, 3.4f, solid: true,
                FerrumIXInteractKind.MothershipExtractionPad, "extract_mothership", 5.2f,
                "Retornar à Nave-Mãe Planetária", "Return to Planetary Mothership");

            // Herói Lendário: Dante Ferros (Plataforma da Fumaça NO)
            AddSlot("NPC_DanteFerros", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_dante_ferros", "Models/Characters/Legendaries/Legendary_03_DanteFerros",
                -332f, 326f, -135f, 1.0f, 1.85f, 1.0f, solid: false,
                FerrumIXInteractKind.DanteCompanion, FerrumIXIds.DanteHeroKey, 4.6f,
                "Conversar com Dante Ferros (Engenheiro Balístico)", "Talk to Dante Ferros (Ballistic Engineer)");

            // NPC Âncora: Doutora Neda (Cúpula Sul SO — Dilema Moral)
            AddSlot("NPC_DoctorNeda", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_dra_neda", "Models/Characters/Classes/Class_01_BioAlquimista",
                -320f, -262f, 125f, 1.0f, 1.78f, 1.0f, solid: false,
                FerrumIXInteractKind.DoctorNedaDilemma, FerrumIXIds.DoctorNedaNpcId, 5.0f,
                "Falar com Dra. Neda · Dilema da Cúpula Sul", "Speak with Dr. Neda · South Dome Dilemma");

            // Estação Médica da Cúpula Sul
            AddSlot("Station_SouthDomeMedic", FerrumIXAssetCategory.Interactive,
                "Interactives/station_ferrum_medical_pod", "Models/Hangar/Props/hangar_tactical_desk",
                -352f, -280f, 90f, 3.6f, 2.4f, 2.4f, solid: true,
                FerrumIXInteractKind.MedicStation, "medic_south_dome", 4.5f,
                "Posto Médico da Cúpula Sul (Restaurar 100% HP/MP)", "South Dome Medical Pod (Restore 100% HP/MP)");

            // 3 Estações de Manômetro do Puzzle "A Malha de Pressão" (NE)
            AddSlot("Puzzle_Manometer_Alpha", FerrumIXAssetCategory.Interactive,
                "Interactives/mach_ferrum_manometer_console", "Models/Hangar/Props/hangar_forge_console",
                252f, 290f, -45f, 2.8f, 2.9f, 2.4f, solid: true,
                FerrumIXInteractKind.ManometerAlpha, "manometer_alpha", 4.6f,
                "Equalizar Manômetro Alfa (Pinos Condutores de Dante)", "Equalize Manometer Alpha (Dante's Conductor Pins)");

            AddSlot("Puzzle_Manometer_Beta", FerrumIXAssetCategory.Interactive,
                "Interactives/mach_ferrum_manometer_console", "Models/Hangar/Props/hangar_forge_console",
                348f, 286f, -110f, 2.8f, 2.9f, 2.4f, solid: true,
                FerrumIXInteractKind.ManometerBeta, "manometer_beta", 4.6f,
                "Equalizar Manômetro Beta (Trava de Força de Korr)", "Equalize Manometer Beta (Korr's Hydraulic Lock)");

            AddSlot("Puzzle_Manometer_Gamma", FerrumIXAssetCategory.Interactive,
                "Interactives/mach_ferrum_manometer_console", "Models/Hangar/Props/hangar_forge_console",
                324f, 210f, -165f, 2.8f, 2.9f, 2.4f, solid: true,
                FerrumIXInteractKind.ManometerGamma, "manometer_gamma", 4.6f,
                "Equalizar Manômetro Gama (Selo Criogênico do Anel)", "Equalize Manometer Gamma (Ring Cryo-Seal)");

            // Portão Blindado da Refinaria (na rampa Antecâmara -> Caldeira de Kargos SE)
            float gateYaw = (float)(Math.Atan2(ArenaCenterX - AntechamberCenterX, ArenaCenterZ - AntechamberCenterZ) * 180.0 / Math.PI);
            AddSlot("Gate_RefineryBlastDoor", FerrumIXAssetCategory.Interactive,
                "Architecture/arch_ferrum_refinery_blast_gate", "Models/Hangar/Props/hangar_blast_door",
                BlastGateX, BlastGateZ, gateYaw, 14.0f, 10.5f, 4.0f, solid: true,
                FerrumIXInteractKind.RefineryBlastGate, "gate_refinery", 7.8f,
                "Destravar Portão Blindado da Refinaria", "Unlock Refinery Blast Gate");

            // Pedestal do Fragmento 3/7 — Cristal Cinético (Arena SE de Kargos)
            AddSlot("Altar_KineticCrystal03", FerrumIXAssetCategory.Interactive,
                "Crystals/cristal_destino_03", "Models/Crystals/cristal_destino_03",
                322f, -214f, -135f, 2.4f, 4.2f, 2.4f, solid: false,
                FerrumIXInteractKind.KineticCrystalAltar, FerrumIXIds.DestinyCrystalItemId, 5.2f,
                "Recolher Fragmento 3/7 — Cristal Cinético", "Claim Fragment 3/7 — Kinetic Crystal");

            // 4 Baús de Tesouro (IDs originais preservados!)
            AddSlot("Chest_01_Platform", FerrumIXAssetCategory.Interactive,
                "Interactives/chest_ferrum_supply", "Models/KharDun/treasure_chest_anu",
                -318f, 368f, -135f, 2.0f, 1.5f, 1.6f, solid: true,
                FerrumIXInteractKind.TreasureChest, FerrumIXIds.Chest01Platform, 3.8f,
                "Abrir Baú da Plataforma da Fumaça", "Open Smoke Platform Chest");

            AddSlot("Chest_02_SouthDome", FerrumIXAssetCategory.Interactive,
                "Interactives/chest_ferrum_supply", "Models/KharDun/treasure_chest_anu",
                -364f, -242f, 130f, 2.0f, 1.5f, 1.6f, solid: true,
                FerrumIXInteractKind.TreasureChest, FerrumIXIds.Chest02SouthDome, 3.8f,
                "Abrir Baú de Suprimentos da Cúpula Sul", "Open South Dome Supply Chest");

            AddSlot("Chest_03_PressureGrid", FerrumIXAssetCategory.Interactive,
                "Interactives/chest_ferrum_supply", "Models/KharDun/treasure_chest_anu",
                362f, 244f, -65f, 2.0f, 1.5f, 1.6f, solid: true,
                FerrumIXInteractKind.TreasureChest, FerrumIXIds.Chest03PressureGrid, 3.8f,
                "Abrir Baú da Malha de Pressão", "Open Pressure Grid Chest");

            AddSlot("SuperChest_04_Refinery", FerrumIXAssetCategory.Interactive,
                "Interactives/super_chest_ferrum_vault", "Models/KharDun/super_treasure_chest_anu",
                194f, -334f, 45f, 2.4f, 1.9f, 2.0f, solid: true,
                FerrumIXInteractKind.SuperChest, FerrumIXIds.SuperChest04Refinery, 4.2f,
                "Abrir Super Baú do Cofre da Refinaria", "Open Refinery Vault Super Chest");

            // =========================================================================
            // 2. ARQUITETURA MONUMENTAL EM ESPIRAL (Torres, Cidadela SE, Cúpula Sul)
            // =========================================================================
            AddSlot("Tower_Foundry_NW", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_foundry_tower", "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                -220f, 250f, 35f, 38f, 72f, 38f, solid: false, yOverride: -6f);
            AddSlot("Tower_Foundry_N", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_foundry_tower", "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                120f, 200f, -20f, 40f, 78f, 40f, solid: false, yOverride: -6f);
            AddSlot("Tower_Foundry_E", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_foundry_tower", "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                368f, 60f, -45f, 42f, 82f, 42f, solid: false, yOverride: -6f);
            AddSlot("Tower_Foundry_SW", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_foundry_tower", "Models/AureaNexo/Buildings/building_hydro_aether_forge",
                -140f, -180f, 25f, 42f, 76f, 42f, solid: false, yOverride: -6f);
            AddSlot("Tower_RefineryCore_SE", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_refinery_citadel", "Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                391f, -179f, -121f, 58f, 108f, 58f, solid: false, yOverride: -4f);

            // Cúpula Civil da Cúpula Sul (SO)
            AddSlot("Dome_SouthCivic_Shell", FerrumIXAssetCategory.Dome,
                "Architecture/arch_ferrum_civic_dome", "Models/AureaNexo/Buildings/building_astral_lyceum_rotunda_dome",
                -320f, -280f, 0f, 26f, 18f, 26f, solid: false, yOverride: 12f);

            // Abrigos & Operários na Cúpula Sul
            AddSlot("Shelter_SouthDome_A", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_worker_shelter", "Models/KharDun/camp_shelter_khardun",
                -348f, -314f, 40f, 7.5f, 4.5f, 6.0f, solid: true);
            AddSlot("Shelter_SouthDome_B", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_worker_shelter", "Models/KharDun/camp_shelter_khardun",
                -294f, -242f, -135f, 7.5f, 4.5f, 6.0f, solid: true);
            AddSlot("NPC_Worker_01", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_operario", "Models/KharDun/npc_koor_miner_a",
                -336f, -300f, 55f, 0.95f, 1.72f, 0.95f);
            AddSlot("NPC_Worker_02", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_operario", "Models/KharDun/npc_koor_scavenger_b",
                -302f, -264f, -140f, 0.95f, 1.72f, 0.95f);
            AddSlot("NPC_Worker_03", FerrumIXAssetCategory.Npc,
                "NPCs/npc_ferrum_operario", "Models/KharDun/npc_koor_miner_a",
                -330f, -248f, 170f, 0.95f, 1.72f, 0.95f);

            // Guindastes Pórticos Industriais
            AddSlot("Crane_Platform_NE", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_gantry_crane", "Models/Hangar/Props/hangar_gantry_crane",
                -314f, 344f, -90f, 14f, 16f, 10f, solid: true);
            AddSlot("Crane_Platform_SW", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_gantry_crane", "Models/Hangar/Props/hangar_gantry_crane",
                -404f, 336f, 90f, 14f, 16f, 10f, solid: true);
            AddSlot("Crane_Aqueduct_Hub", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_gantry_crane", "Models/Hangar/Props/hangar_gantry_crane",
                -204f, 74f, 45f, 14f, 16f, 10f, solid: true);
            AddSlot("Crane_PressureGrid_Center", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_gantry_crane", "Models/Hangar/Props/hangar_gantry_crane",
                300f, 260f, -35f, 14f, 16f, 10f, solid: true);

            // Fornalhas / Cadinhos de Metal Líquido
            AddSlot("Crucible_Aqueduct_W", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_slag_crucible", "Models/Hangar/Props/hangar_ship_forge",
                -222f, 12f, 35f, 9f, 8f, 9f, solid: true);
            AddSlot("Crucible_Aqueduct_E", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_slag_crucible", "Models/Hangar/Props/hangar_ship_forge",
                -102f, 58f, -35f, 9f, 8f, 9f, solid: true);
            AddSlot("Crucible_Arena_NW", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_slag_crucible", "Models/Hangar/Props/hangar_ship_forge",
                235f, -203f, 125f, 10f, 9f, 10f, solid: true, yOverride: -6.0f);
            AddSlot("Crucible_Arena_SW", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_slag_crucible", "Models/Hangar/Props/hangar_ship_forge",
                297f, -306f, -35f, 10f, 9f, 10f, solid: true, yOverride: -6.0f);

            // Braços Robóticos de Solda & Dutos
            AddSlot("RobotArm_Grid_01", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_welding_arm", "Models/Hangar/Props/hangar_robot_arms",
                268f, 286f, 40f, 5f, 6.5f, 5f, solid: true);
            AddSlot("RobotArm_Grid_02", FerrumIXAssetCategory.Machinery,
                "Machinery/mach_ferrum_welding_arm", "Models/Hangar/Props/hangar_robot_arms",
                336f, 224f, -110f, 5f, 6.5f, 5f, solid: true);
            AddSlot("PipeWall_Grid_N", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_acid_pipe_wall", "Models/AureaNexo/Architecture/arch_duct_pipes_wall",
                302f, 336f, 0f, 16f, 9f, 4f, solid: true);
            AddSlot("PipeWall_Dome_AcidN", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_acid_pipe_wall", "Models/AureaNexo/Architecture/arch_duct_outfall_wall",
                -310f, -196f, 180f, 14f, 8f, 4f, solid: false, yOverride: 4f);
            AddSlot("PipeWall_Dome_AcidS", FerrumIXAssetCategory.Structure,
                "Architecture/arch_ferrum_acid_pipe_wall", "Models/AureaNexo/Architecture/arch_duct_outfall_wall",
                -310f, -366f, 0f, 14f, 8f, 4f, solid: false, yOverride: 4f);

            // Arcos Metálicos ao longo dos viadutos espirais
            AddSlot("BridgeArch_Aqueduct_E", FerrumIXAssetCategory.Bridge,
                "Architecture/arch_ferrum_riveted_bridge_arch", "Models/KharDun/prop_mine_support_arch",
                125f, 176f, 65f, 18f, 12f, 4f);
            AddSlot("BridgeArch_Aqueduct_W", FerrumIXAssetCategory.Bridge,
                "Architecture/arch_ferrum_riveted_bridge_arch", "Models/KharDun/prop_mine_support_arch",
                -60f, 86f, 65f, 18f, 12f, 4f);
            AddSlot("BridgeArch_InnerCaldera", FerrumIXAssetCategory.Bridge,
                "Architecture/arch_ferrum_riveted_bridge_arch", "Models/KharDun/prop_mine_support_arch",
                -18f, -192f, -24f, 18f, 12f, 4f);
            AddSlot("BridgeArch_RefineryGate", FerrumIXAssetCategory.Bridge,
                "Architecture/arch_ferrum_riveted_bridge_arch", "Models/KharDun/prop_mine_support_arch",
                206f, -290f, gateYaw, 18f, 12f, 4f);

            // Caixotes industriais
            float[,] crateCoords =
            {
                { -378f, 356f, 15f }, { -332f, 362f, -25f }, { -22f, 368f, 60f }, { 74f, 392f, -40f },
                { -188f, 24f, 10f }, { -126f, 52f, -55f }, { 270f, 246f, 80f }, { 334f, 272f, 15f },
                { 42f, -342f, 25f }, { 98f, -376f, -35f }
            };
            for (int i = 0; i < crateCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_CargoCrate_{i + 1:00}", FerrumIXAssetCategory.Prop,
                    "Props/prop_ferrum_ballistic_crate", "Models/Hangar/Props/hangar_cargo_crate",
                    crateCoords[i, 0], crateCoords[i, 1], crateCoords[i, 2], 3.0f, 2.2f, 3.0f, solid: true);
            }

            // Geradores / Tanques de Enxofre
            float[,] powerCoords =
            {
                { -348f, 376f, 35f }, { -340f, -264f, 70f }, { 286f, 224f, -20f }, { 150f, -294f, 45f }
            };
            for (int i = 0; i < powerCoords.GetLength(0); i++)
            {
                AddSlot($"Prop_PowerCart_{i + 1:00}", FerrumIXAssetCategory.Prop,
                    "Props/prop_ferrum_sulfur_tank", "Models/Hangar/Props/hangar_power_cart",
                    powerCoords[i, 0], powerCoords[i, 1], powerCoords[i, 2], 3.2f, 2.6f, 2.4f, solid: true);
            }

            // Penhascos Basálticos Vulcânicos nas bordas da caldeira
            float[,] cliffCoords =
            {
                { -448f, 410f, 12f }, { 420f, 340f, -30f }, { -430f, -80f, 90f },
                { 420f, -120f, -85f }, { -180f, -435f, 40f }, { 385f, -365f, -45f }
            };
            for (int i = 0; i < cliffCoords.GetLength(0); i++)
            {
                AddSlot($"Rock_BasaltCliff_{i + 1:00}", FerrumIXAssetCategory.Prop,
                    "Props/prop_ferrum_slag_cliff", "Models/KharDun/prop_basalt_columns",
                    cliffCoords[i, 0], cliffCoords[i, 1], cliffCoords[i, 2], 24f, 30f, 24f, solid: false, yOverride: -5f);
            }

            return list;
        }

        /// <summary>
        /// 26 spawns oficiais escalando pelos 7 habitats (Lv. 22 NO → Lv. 34 Caldeira de Kargos SE).
        /// </summary>
        public static List<FerrumIXEnemySpawnSpec> GetEnemySpawns()
        {
            const string hound = "Models/Monsters/monster_slag_hound";
            const string drone = "Models/Props/collector_concept_02_hover_drone";
            const string trooper = "Models/Characters/Classes/Class_07_LancadorOrbital";
            string droneDrop = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_smog_drone";
            string trooperDrop = $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_rail_trooper";

            return new List<FerrumIXEnemySpawnSpec>
            {
                // H1: Plataforma da Fumaça NO (saída leste/sul, longe do spawn seguro) — Lv. 22-23
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_01", SpeciesId = FerrumIXIds.SlagHoundSpeciesId, DisplayNamePt = "Cão de Escória da Plataforma", DisplayNameEn = "Platform Slag Hound", Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 22, PosX = -308f, PosZ = 342f, PatrolRadius = 7f, DropInModelPath = hound, FallbackModelPath = hound, VisualHeightMeters = 1.65f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_02", SpeciesId = FerrumIXIds.SmogDroneSpeciesId, DisplayNamePt = "Drone de Fumaça Ácida", DisplayNameEn = "Acid Smog Drone", Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 23, PosX = -326f, PosZ = 278f, PatrolRadius = 7f, DropInModelPath = droneDrop, FallbackModelPath = drone, VisualHeightMeters = 1.85f },

                // H2: Deserto de Cinzas Magnéticas N — Lv. 24-26
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_03", SpeciesId = FerrumIXIds.SlagHoundSpeciesId, DisplayNamePt = "Cão de Escória das Cinzas", DisplayNameEn = "Ash Desert Slag Hound", Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 24, PosX = -152f, PosZ = 372f, PatrolRadius = 8f, DropInModelPath = hound, FallbackModelPath = hound, VisualHeightMeters = 1.70f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_04", SpeciesId = FerrumIXIds.SmogDroneSpeciesId, DisplayNamePt = "Drone Magnético", DisplayNameEn = "Magnetic Ash Drone", Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 24, PosX = -32f, PosZ = 398f, PatrolRadius = 8f, DropInModelPath = droneDrop, FallbackModelPath = drone, VisualHeightMeters = 1.85f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_05", SpeciesId = FerrumIXIds.SlagHoundSpeciesId, DisplayNamePt = "Matilha de Escória Alfa", DisplayNameEn = "Alpha Slag Hound", Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 25, PosX = 28f, PosZ = 360f, PatrolRadius = 9f, DropInModelPath = hound, FallbackModelPath = hound, VisualHeightMeters = 1.75f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_06", SpeciesId = FerrumIXIds.RailTrooperSpeciesId, DisplayNamePt = "Patrulheiro das Cinzas", DisplayNameEn = "Ash Rail Patrol", Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 25, PosX = 86f, PosZ = 382f, PatrolRadius = 8f, DropInModelPath = trooperDrop, FallbackModelPath = trooper, VisualHeightMeters = 2.0f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_07", SpeciesId = FerrumIXIds.SmogDroneSpeciesId, DisplayNamePt = "Drone de Vapor Quente", DisplayNameEn = "Steam Ash Drone", Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 26, PosX = 186f, PosZ = 334f, PatrolRadius = 8f, DropInModelPath = droneDrop, FallbackModelPath = drone, VisualHeightMeters = 1.88f },

                // H3: Torres de Vapor da Malha de Pressão NE — Lv. 26-29
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_08", SpeciesId = FerrumIXIds.RailTrooperSpeciesId, DisplayNamePt = "Soldado Balístico da Ordem", DisplayNameEn = "Order Rail Trooper", Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 26, PosX = 268f, PosZ = 278f, PatrolRadius = 8f, DropInModelPath = trooperDrop, FallbackModelPath = trooper, VisualHeightMeters = 2.0f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_09", SpeciesId = FerrumIXIds.SlagHoundSpeciesId, DisplayNamePt = "Cão da Caldeira NE", DisplayNameEn = "NE Boiler Slag Hound", Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 27, PosX = 326f, PosZ = 298f, PatrolRadius = 7f, DropInModelPath = hound, FallbackModelPath = hound, VisualHeightMeters = 1.78f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_10", SpeciesId = FerrumIXIds.SmogDroneSpeciesId, DisplayNamePt = "Drone de Alta Pressão", DisplayNameEn = "High-Pressure Smog Drone", Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 28, PosX = 344f, PosZ = 248f, PatrolRadius = 8f, DropInModelPath = droneDrop, FallbackModelPath = drone, VisualHeightMeters = 1.95f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_11", SpeciesId = FerrumIXIds.RailTrooperSpeciesId, DisplayNamePt = "Atirador Balístico Elite", DisplayNameEn = "Elite Rail Trooper", Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 29, PosX = 304f, PosZ = 186f, PatrolRadius = 8f, DropInModelPath = trooperDrop, FallbackModelPath = trooper, VisualHeightMeters = 2.05f },

                // H4: Aquedutos de Ferro Líquido Oeste-Centro — Lv. 26-29
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_12", SpeciesId = FerrumIXIds.SlagHoundSpeciesId, DisplayNamePt = "Cão da Descida Oeste", DisplayNameEn = "West Ridge Slag Hound", Zone = FerrumIXZoneId.Zone03a_PlataformaOxidada, Level = 26, PosX = -254f, PosZ = 166f, PatrolRadius = 8f, DropInModelPath = hound, FallbackModelPath = hound, VisualHeightMeters = 1.75f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_13", SpeciesId = FerrumIXIds.SmogDroneSpeciesId, DisplayNamePt = "Drone do Aqueduto", DisplayNameEn = "Aqueduct Smog Drone", Zone = FerrumIXZoneId.Zone03b_CupulasCivis, Level = 27, PosX = -176f, PosZ = 68f, PatrolRadius = 8f, DropInModelPath = droneDrop, FallbackModelPath = drone, VisualHeightMeters = 1.90f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_14", SpeciesId = FerrumIXIds.RailTrooperSpeciesId, DisplayNamePt = "Sentinela do Viaduto", DisplayNameEn = "Viaduct Rail Sentry", Zone = FerrumIXZoneId.Zone03b_CupulasCivis, Level = 28, PosX = -112f, PosZ = 24f, PatrolRadius = 8f, DropInModelPath = trooperDrop, FallbackModelPath = trooper, VisualHeightMeters = 2.0f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_15", SpeciesId = FerrumIXIds.SlagHoundSpeciesId, DisplayNamePt = "Cão da Ponte de Ferro", DisplayNameEn = "Iron Bridge Slag Hound", Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 28, PosX = 30f, PosZ = 130f, PatrolRadius = 8f, DropInModelPath = hound, FallbackModelPath = hound, VisualHeightMeters = 1.80f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_16", SpeciesId = FerrumIXIds.RailTrooperSpeciesId, DisplayNamePt = "Vigilante da Espiral Leste", DisplayNameEn = "East Spiral Enforcer", Zone = FerrumIXZoneId.Zone03c_MalhaDePressao, Level = 29, PosX = 292f, PosZ = 28f, PatrolRadius = 8f, DropInModelPath = trooperDrop, FallbackModelPath = trooper, VisualHeightMeters = 2.05f },

                // H5: Acesso à Cúpula Sul SO (mantém interior da Cúpula Sul seguro para Dra. Neda) — Lv. 27-28
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_17", SpeciesId = FerrumIXIds.SmogDroneSpeciesId, DisplayNamePt = "Drone Tóxico da Cúpula", DisplayNameEn = "Dome Periphery Smog Drone", Zone = FerrumIXZoneId.Zone03b_CupulasCivis, Level = 27, PosX = -268f, PosZ = -154f, PatrolRadius = 8f, DropInModelPath = droneDrop, FallbackModelPath = drone, VisualHeightMeters = 1.90f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_18", SpeciesId = FerrumIXIds.SlagHoundSpeciesId, DisplayNamePt = "Cão das Trincheiras Ácidas", DisplayNameEn = "Acid Trench Slag Hound", Zone = FerrumIXZoneId.Zone03b_CupulasCivis, Level = 28, PosX = -212f, PosZ = -308f, PatrolRadius = 7f, DropInModelPath = hound, FallbackModelPath = hound, VisualHeightMeters = 1.80f },

                // H6: Fossas Abissais de Escavação Sul — Lv. 29-32
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_19", SpeciesId = FerrumIXIds.RailTrooperSpeciesId, DisplayNamePt = "Guarda das Fossas", DisplayNameEn = "Excavation Pit Guard", Zone = FerrumIXZoneId.Zone03b_CupulasCivis, Level = 29, PosX = -92f, PosZ = -344f, PatrolRadius = 8f, DropInModelPath = trooperDrop, FallbackModelPath = trooper, VisualHeightMeters = 2.05f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_20", SpeciesId = FerrumIXIds.SmogDroneSpeciesId, DisplayNamePt = "Drone do Abismo Sul", DisplayNameEn = "South Abyss Drone", Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 30, PosX = -18f, PosZ = -192f, PatrolRadius = 7f, DropInModelPath = droneDrop, FallbackModelPath = drone, VisualHeightMeters = 1.95f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_21", SpeciesId = FerrumIXIds.SlagHoundSpeciesId, DisplayNamePt = "Cão de Fundição Sul", DisplayNameEn = "South Foundry Slag Hound", Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 30, PosX = 24f, PosZ = -376f, PatrolRadius = 8f, DropInModelPath = hound, FallbackModelPath = hound, VisualHeightMeters = 1.85f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_22", SpeciesId = FerrumIXIds.RailTrooperSpeciesId, DisplayNamePt = "Atirador das Trincheiras", DisplayNameEn = "Trench Rail Marksman", Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 31, PosX = 88f, PosZ = -346f, PatrolRadius = 8f, DropInModelPath = trooperDrop, FallbackModelPath = trooper, VisualHeightMeters = 2.08f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_23", SpeciesId = FerrumIXIds.RailTrooperSpeciesId, DisplayNamePt = "Guarda Balístico da Refinaria", DisplayNameEn = "Refinery Rail Guard", Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 31, PosX = 224f, PosZ = -148f, PatrolRadius = 7f, DropInModelPath = trooperDrop, FallbackModelPath = trooper, VisualHeightMeters = 2.08f },
                new FerrumIXEnemySpawnSpec { SpawnId = "ferrum_mob_24", SpeciesId = FerrumIXIds.SmogDroneSpeciesId, DisplayNamePt = "Drone de Escolta do Núcleo", DisplayNameEn = "Core Escort Drone", Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 32, PosX = 148f, PosZ = -302f, PatrolRadius = 6f, DropInModelPath = droneDrop, FallbackModelPath = drone, VisualHeightMeters = 1.98f },

                // Mini-Boss da Antecâmara SE: Andarilho de Cerco de Ferrum-IX (Lv. 32)
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_miniboss_siege_walker", SpeciesId = FerrumIXIds.SiegeWalkerSpeciesId,
                    DisplayNamePt = "Andarilho de Cerco de Ferrum-IX", DisplayNameEn = "Ferrum-IX Siege Walker",
                    Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 32,
                    IsMiniBoss = true,
                    PosX = 186f, PosZ = -304f, PatrolRadius = 5f,
                    DropInModelPath = $"{FerrumIXIds.DropInModelsRoot}/Bosses/boss_ferrum_siege_walker",
                    FallbackModelPath = "Models/Monsters/monster_mechanical_dragon", VisualHeightMeters = 3.6f
                },
                // Chefe Final da 3ª Fase: General Blindado Kargos (Lv. 34 — Arena SE!)
                new FerrumIXEnemySpawnSpec
                {
                    SpawnId = "ferrum_boss_kargos", SpeciesId = FerrumIXIds.IronGeneralBossId,
                    DisplayNamePt = "General Blindado Kargos", DisplayNameEn = "Armored General Kargos",
                    Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria, Level = 34,
                    IsFinalBoss = true,
                    PosX = 298f, PosZ = -234f, PatrolRadius = 4f,
                    DropInModelPath = "Models/Monsters/monster_iron_general",
                    FallbackModelPath = "Models/Monsters/monster_iron_general", VisualHeightMeters = 3.55f
                }
            };
        }

        private static bool TrySampleSegment(
            float px, float pz,
            float ax, float az, float ay,
            float bx, float bz, float by,
            float halfWidth, out float y)
        {
            y = 0f;
            float abx = bx - ax;
            float abz = bz - az;
            float lenSq = abx * abx + abz * abz;
            if (lenSq < 1e-6f) return false;
            float tRaw = ((px - ax) * abx + (pz - az) * abz) / lenSq;
            if (tRaw < -0.04f || tRaw > 1.04f) return false;
            float t = Clamp01(tRaw);
            float projX = ax + abx * t;
            float projZ = az + abz * t;
            float dx = px - projX;
            float dz = pz - projZ;
            if (dx * dx + dz * dz > halfWidth * halfWidth) return false;
            y = Lerp(ay, by, t);
            return true;
        }

        private static float[] Normalize2(float x, float z)
        {
            float len = (float)Math.Sqrt(x * x + z * z);
            return len > 1e-6f ? new[] { x / len, z / len } : new[] { 1f, 0f };
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
