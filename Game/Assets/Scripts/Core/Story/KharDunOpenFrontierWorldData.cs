using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Marco 3D deterministico da fronteira aberta 2000m x 2000m de Khar-Dun.
    /// Reutiliza exclusivamente modelos ja existentes em Game/Assets/Resources/.
    /// </summary>
    [Serializable]
    public sealed class KharDunFrontierLandmarkDef
    {
        public string Id;
        public string HabitatId;
        public string ResourcePath;
        public float PosX;
        public float PosZ;
        public float YawDegrees;
        public float TargetHeightMeters;
        public float EmbedMeters;
    }

    /// <summary>
    /// Ancora deterministica de spawn externo na faixa 500m..1000m da fronteira 2000m x 2000m de Khar-Dun.
    /// </summary>
    [Serializable]
    public sealed class KharDunFrontierSpawnAnchorDef
    {
        public string Id;
        public string RegionNamePt;
        public string RegionNameEn;
        public float PosX;
        public float PosZ;
        public float PatrolRadiusMeters;
        public int SuggestedMinLevel;
        public int SuggestedMaxLevel;
    }

    /// <summary>
    /// Dados puros em C# (zero UnityEngine) da fronteira aberta desertica 2000m x 2000m de Khar-Dun,
    /// envolvendo o Cenario A preservado (0..230m x 0..141m).
    /// </summary>
    public static class KharDunOpenFrontierWorldData
    {
        public const OpenWorldTopologyKind Topology = OpenWorldTopologyKind.DesertCanyonAndDuneSea;

        public const float SpanMeters = 2000f;
        public const float MinX = -880f;
        public const float MaxX = 1120f;
        public const float MinZ = -930f;
        public const float MaxZ = 1070f;

        /// <summary>Centro geometrico da malha 2000m x 2000m (cobre -880..1120 x -930..1070).</summary>
        public const float OriginOffsetX = 120f;
        public const float OriginOffsetZ = 70f;

        /// <summary>Retangulo protegido do Cenario A original (230.4m x 140.8m com margem de 4m).</summary>
        public const float InnerCoreMinX = -4f;
        public const float InnerCoreMaxX = 234f;
        public const float InnerCoreMinZ = -4f;
        public const float InnerCoreMaxZ = 145f;

        private const int NoiseSeed = 1107;

        public static bool IsInsideCoreCenarioA(float x, float z, float pad = 0f)
        {
            return x >= InnerCoreMinX - pad
                && x <= InnerCoreMaxX + pad
                && z >= InnerCoreMinZ - pad
                && z <= InnerCoreMaxZ + pad;
        }

        public static bool IsInsideFrontierBounds(float x, float z)
        {
            return x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
        }

        /// <summary>
        /// Distancia retangular fora da caixa protegida do Cenario A (0 dentro do nucleo).
        /// </summary>
        public static float DistanceOutsideCore(float x, float z)
        {
            float dx = 0f;
            if (x < InnerCoreMinX) dx = InnerCoreMinX - x;
            else if (x > InnerCoreMaxX) dx = x - InnerCoreMaxX;

            float dz = 0f;
            if (z < InnerCoreMinZ) dz = InnerCoreMinZ - z;
            else if (z > InnerCoreMaxZ) dz = z - InnerCoreMaxZ;

            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Os 7 habitats oficiais do Deserto Ferroso de Khar-Dun (nucleo seguro + 6 regioes externas).
        /// </summary>
        public static IReadOnlyList<PlanetaryHabitatDef> GetPlanetaryHabitats()
        {
            return s_habitats;
        }

        /// <summary>
        /// Os 6 santuarios de lore posicionados nos habitats externos.
        /// Todos os caminhos FallbackModelPath foram verificados em disco em Game/Assets/Resources/.
        /// </summary>
        public static IReadOnlyList<HabitatLoreShrineDef> GetLoreShrines()
        {
            return s_shrines;
        }

        /// <summary>
        /// Marcos 3D leves (sem MeshCollider pesado) para povoar os 6 habitats externos.
        /// Todos os ResourcePath existem em Game/Assets/Resources/.
        /// </summary>
        public static IReadOnlyList<KharDunFrontierLandmarkDef> GetFrontierLandmarks()
        {
            return s_landmarks;
        }

        /// <summary>
        /// 4 ancoras externas de spawn na faixa 500m..1000m (Norte, Leste, Sul, Oeste) para futuros monstros.
        /// Todas ficam bem dentro de MinX..MaxX / MinZ..MaxZ e fora dos 7 habitats internos.
        /// </summary>
        public static IReadOnlyList<KharDunFrontierSpawnAnchorDef> GetOuterMonsterAnchors()
        {
            return s_outerMonsterAnchors;
        }

        /// <summary>
        /// Altura deterministica da fronteira externa 2000m x 2000m.
        /// Faz transicao suave a partir da borda do Cenario A, estende dunas e cristas continuas
        /// entre 500m..1000m (zero paredao em +/-500m) e desce aberta nas bordas extremas.
        /// </summary>
        public static float SampleFrontierTerrainY(float x, float z)
        {
            float dCore = DistanceOutsideCore(x, z);

            // Relevo macro das dunas e canions ferrosos
            float macro = PlanetaryHabitatSystem.SampleFbm2D(x * 0.0042f, z * 0.0042f, NoiseSeed, 4) - 0.5f;
            float ridgeNoise = 1f - Math.Abs(PlanetaryHabitatSystem.SampleFbm2D(x * 0.0085f + 7.1f, z * 0.0085f - 3.4f, NoiseSeed + 19, 3) * 2f - 1f);
            float detail = PlanetaryHabitatSystem.SampleFbm2D(x * 0.028f - 4.2f, z * 0.028f + 9.7f, NoiseSeed + 53, 2) - 0.5f;

            // Base suavemente elevada fora do core
            float h = 1.6f + macro * 6.5f + detail * 0.85f;

            // Norte: Mar de Dunas Ferrosas (ondas longas orientadas pelo vento SO-NE)
            float northWeight = WeightEllipse(x, z, 115f, 360f, 250f, 165f);
            if (northWeight > 0.001f)
            {
                float windU = x * 0.78f + z * 0.62f;
                float windV = -x * 0.62f + z * 0.78f;
                float duneWave = (float)Math.Sin(windU * 0.065f + PlanetaryHabitatSystem.SampleValueNoise2D(windV * 0.015f, windU * 0.008f, 41) * 3.1f);
                float duneH = 2.6f + (duneWave * 0.5f + 0.5f) * 5.8f + macro * 2.5f;
                h = PlanetaryHabitatSystem.Lerp(h, duneH, northWeight * 0.88f);
            }

            // Oeste: Oasis Subterraneo de Sal (bacia deprimida plana com bordas em terraco)
            float westWeight = WeightEllipse(x, z, -210f, 70f, 155f, 180f);
            if (westWeight > 0.001f)
            {
                float basinFloor = -2.1f + detail * 0.45f;
                float rimT = PlanetaryHabitatSystem.Smoothstep(0.35f, 0.95f, westWeight);
                h = PlanetaryHabitatSystem.Lerp(h, basinFloor, rimT * 0.92f);
            }

            // Sul: Cemiterio de Megalitos Anu (planicie ceremonial escalonada com suaves elevacoes)
            float southWeight = WeightEllipse(x, z, 115f, -245f, 240f, 160f);
            if (southWeight > 0.001f)
            {
                float terrace = 2.2f + (float)Math.Floor((macro + 0.5f) * 3.0f) * 0.9f + detail * 0.5f;
                h = PlanetaryHabitatSystem.Lerp(h, terrace, southWeight * 0.75f);
            }

            // Leste: Fissuras Geotermicas (elevacoes de basalto cortadas por sulcos quentes)
            float eastWeight = WeightEllipse(x, z, 440f, 70f, 160f, 190f);
            if (eastWeight > 0.001f)
            {
                float crack = PlanetaryHabitatSystem.Smoothstep(0.68f, 0.94f, ridgeNoise);
                float thermalH = 3.8f + ridgeNoise * 4.8f - crack * 5.6f + detail * 0.6f;
                h = PlanetaryHabitatSystem.Lerp(h, thermalH, eastWeight * 0.86f);
            }

            // NO: Canion dos Escaravelhos (mesas escalonadas e corredores naturais)
            float nwWeight = WeightEllipse(x, z, -195f, 355f, 155f, 155f);
            if (nwWeight > 0.001f)
            {
                float canyon = 4.6f + ridgeNoise * 7.2f + detail * 0.8f;
                h = PlanetaryHabitatSystem.Lerp(h, canyon, nwWeight * 0.85f);
            }

            // SO: Mirante da Tempestade de Areia (plato panoramico elevado)
            float swWeight = WeightEllipse(x, z, -195f, -230f, 155f, 155f);
            if (swWeight > 0.001f)
            {
                float mesa = 7.4f + macro * 3.8f + ridgeNoise * 2.6f;
                h = PlanetaryHabitatSystem.Lerp(h, mesa, swWeight * 0.85f);
            }

            // Mistura suave na costura ao redor do Cenario A para zero degrau brusco
            float coreBlend = PlanetaryHabitatSystem.Smoothstep(0f, 48f, dCore);
            h = PlanetaryHabitatSystem.Lerp(1.05f, h, coreBlend);

            // Micro-estrato e ondulacao suave fora do nucleo (quebra planos largos sem criar paredoes)
            float strata = (float)Math.Sin((x * 0.031f - z * 0.023f) + macro * 4.2f) * 0.24f * coreBlend;
            h += strata;

            // Expansao externa 500m..1000m a partir do centro: dunas longas e cristas suaves (zero paredao em +/-500m)
            float outerDx = x - OriginOffsetX;
            float outerDz = z - OriginOffsetZ;
            float outerRadius = (float)Math.Sqrt(outerDx * outerDx + outerDz * outerDz);
            float outerBlend = PlanetaryHabitatSystem.Smoothstep(450f, 660f, outerRadius);
            if (outerBlend > 0.001f)
            {
                float windU = outerDx * 0.78f + outerDz * 0.62f;
                float windV = -outerDx * 0.62f + outerDz * 0.78f;
                float outerWarp = PlanetaryHabitatSystem.SampleFbm2D(windV * 0.0028f + 3.1f, windU * 0.0022f - 1.9f, NoiseSeed + 271, 3);
                float outerDunes = (float)Math.Sin(windU * 0.022f + outerWarp * 3.4f) * 0.5f + 0.5f;
                float outerRidgeMacro = 1f - Math.Abs(PlanetaryHabitatSystem.SampleFbm2D(x * 0.0032f - 5.7f, z * 0.0032f + 2.3f, NoiseSeed + 293, 3) * 2f - 1f);
                float outerRidgeSmooth = PlanetaryHabitatSystem.Smoothstep(0.25f, 0.92f, outerRidgeMacro);
                float outerRelief = outerDunes * 5.2f + outerRidgeSmooth * 4.4f - 1.2f;
                h += outerRelief * outerBlend;
            }

            // Abaixa levemente sob o nucleo preservado para nunca haver z-fighting caso algum chunk toque a borda
            if (IsInsideCoreCenarioA(x, z, 0f))
            {
                h = -1.8f;
            }

            // Horizonte aberto AAA nas bordas extremas (desce suavemente ate o mar de areia distante, sem paredao)
            float edgeDist = Math.Min(Math.Min(x - MinX, MaxX - x), Math.Min(z - MinZ, MaxZ - z));
            if (edgeDist < 110f)
            {
                float edgeT = PlanetaryHabitatSystem.Smoothstep(0f, 110f, edgeDist);
                h = PlanetaryHabitatSystem.Lerp(-2.6f, h, edgeT);
            }

            return h;
        }

        /// <summary>
        /// Pesos normalizados (soma = 1.0) das 4 camadas do shader PD_OpenWorldFrontierTerrain:
        /// R = areia/deserto, G = terra rachada vermelha, B = cascalho/arenito, A = rocha basáltica triplanar.
        /// Usa domain-warping suave entre todos os 7 habitats para eliminar qualquer transição brusca ou repetição monótona.
        /// </summary>
        public static void SampleFrontierSplatWeights(
            float x,
            float z,
            out float wSand,
            out float wCrackedRed,
            out float wGravel,
            out float wBasalt)
        {
            float warpX = (PlanetaryHabitatSystem.SampleFbm2D(x * 0.0075f, z * 0.0075f, NoiseSeed + 131, 3) - 0.5f) * 72f;
            float warpZ = (PlanetaryHabitatSystem.SampleFbm2D(x * 0.0075f + 11.4f, z * 0.0075f - 6.8f, NoiseSeed + 149, 3) - 0.5f) * 72f;
            float wx = x + warpX;
            float wz = z + warpZ;

            float macroPatch = PlanetaryHabitatSystem.SampleFbm2D(wx * 0.011f, wz * 0.011f, NoiseSeed + 167, 3);
            float microPatch = PlanetaryHabitatSystem.SampleFbm2D(x * 0.029f, z * 0.029f, NoiseSeed + 191, 2);
            float ridgeNoise = 1f - Math.Abs(PlanetaryHabitatSystem.SampleFbm2D(wx * 0.009f + 4.3f, wz * 0.009f - 2.7f, NoiseSeed + 211, 3) * 2f - 1f);

            // Base desértica equilibrada (impede grandes manchas uniformes de terra rachada)
            float sand = 0.42f + 0.24f * (1f - macroPatch);
            float cracked = 0.24f + 0.20f * macroPatch;
            float gravel = 0.24f + 0.18f * microPatch;
            float basalt = 0.10f + 0.16f * PlanetaryHabitatSystem.Smoothstep(0.55f, 0.90f, ridgeNoise);

            // Pesos espaciais contínuos de cada um dos 6 habitats externos
            float northDunes = WeightEllipse(wx, wz, 115f, 360f, 265f, 180f);
            float westOasis = WeightEllipse(wx, wz, -210f, 70f, 165f, 190f);
            float southMega = WeightEllipse(wx, wz, 115f, -245f, 255f, 175f);
            float eastTherm = WeightEllipse(wx, wz, 440f, 70f, 175f, 200f);
            float nwCanyon = WeightEllipse(wx, wz, -195f, 355f, 168f, 168f);
            float swOverlook = WeightEllipse(wx, wz, -195f, -230f, 168f, 168f);

            // Mar de Dunas Ferrosas (Norte): areia ondulada + hematita sutil
            sand += northDunes * 0.95f;
            cracked += northDunes * 0.28f * macroPatch;

            // Oásis Subterrâneo de Sal (Oeste): cascalho/sal claro + areia fina
            gravel += westOasis * 0.72f;
            sand += westOasis * 0.56f;
            cracked *= PlanetaryHabitatSystem.Lerp(1f, 0.35f, westOasis);

            // Cemitério de Megalitos Anu (Sul): arenito/cascalho + rocha antiga
            gravel += southMega * 0.68f;
            basalt += southMega * 0.40f;
            sand += southMega * 0.24f;

            // Fissuras Geotérmicas (Leste): basalto escuro + terra queimada
            basalt += eastTherm * 1.15f;
            cracked += eastTherm * 0.48f;
            sand *= PlanetaryHabitatSystem.Lerp(1f, 0.28f, eastTherm);

            // Cânion dos Escaravelhos (NO): terra rachada vermelha + arenito + paredões
            cracked += nwCanyon * 0.78f;
            gravel += nwCanyon * 0.46f;
            basalt += nwCanyon * 0.38f;

            // Mirante da Tempestade (SO): areia alta varrida pelo vento + cascalho
            sand += swOverlook * 0.64f;
            gravel += swOverlook * 0.52f;
            basalt += swOverlook * 0.20f;

            // Transição suave na borda do Cenário A (areia + cascalho quente compatível com Zona A)
            float dCore = DistanceOutsideCore(x, z);
            float coreT = 1f - PlanetaryHabitatSystem.Smoothstep(0f, 54f, dCore);
            if (coreT > 0.001f)
            {
                sand = PlanetaryHabitatSystem.Lerp(sand, 0.56f, coreT * 0.65f);
                gravel = PlanetaryHabitatSystem.Lerp(gravel, 0.28f, coreT * 0.65f);
                cracked = PlanetaryHabitatSystem.Lerp(cracked, 0.12f, coreT * 0.65f);
                basalt = PlanetaryHabitatSystem.Lerp(basalt, 0.04f, coreT * 0.65f);
            }

            // Variação leve por altitude (topos expõem cascalho/rocha; fundos acumulam areia)
            float h = SampleFrontierTerrainY(x, z);
            float highMask = PlanetaryHabitatSystem.Smoothstep(3.2f, 8.8f, h);
            float lowMask = 1f - PlanetaryHabitatSystem.Smoothstep(-2.0f, 1.5f, h);
            basalt += highMask * 0.22f;
            gravel += highMask * 0.14f;
            sand += lowMask * 0.20f;

            sand = Math.Max(0f, sand);
            cracked = Math.Max(0f, cracked);
            gravel = Math.Max(0f, gravel);
            basalt = Math.Max(0f, basalt);

            float sum = sand + cracked + gravel + basalt;
            if (sum <= 0.0001f)
            {
                wSand = 1f; wCrackedRed = 0f; wGravel = 0f; wBasalt = 0f;
                return;
            }
            float inv = 1f / sum;
            wSand = sand * inv;
            wCrackedRed = cracked * inv;
            wGravel = gravel * inv;
            wBasalt = basalt * inv;
        }

        /// <summary>
        /// Cor de vertice com blending suave multi-habitat (zero corte seco entre os 7 habitats).
        /// </summary>
        public static HabitatRgb SampleGroundTint(float x, float z)
        {
            float warpX = (PlanetaryHabitatSystem.SampleFbm2D(x * 0.008f, z * 0.008f, NoiseSeed + 83, 2) - 0.5f) * 58f;
            float warpZ = (PlanetaryHabitatSystem.SampleFbm2D(x * 0.008f + 9.2f, z * 0.008f - 4.7f, NoiseSeed + 89, 2) - 0.5f) * 58f;
            float wx = x + warpX;
            float wz = z + warpZ;

            float sumW = 0.22f;
            float sumR = 0.62f * sumW;
            float sumG = 0.46f * sumW;
            float sumB = 0.32f * sumW;

            for (int i = 0; i < s_habitats.Length; i++)
            {
                var hab = s_habitats[i];
                if (hab == null) continue;
                float rx = Math.Max(40f, hab.RadiusX * 1.18f);
                float rz = Math.Max(40f, hab.RadiusZ * 1.18f);
                float hw = WeightEllipse(wx, wz, hab.CenterX, hab.CenterZ, rx, rz);
                if (hw <= 0.001f) continue;

                // Eleva suavemente para transições orgânicas sem perder identidade de cada habitat
                float w = hw * hw * 1.85f + hw * 0.35f;
                sumR += hab.GroundTintRgb.R * w;
                sumG += hab.GroundTintRgb.G * w;
                sumB += hab.GroundTintRgb.B * w;
                sumW += w;
            }

            float invW = 1f / sumW;
            float grain = (PlanetaryHabitatSystem.SampleFbm2D(x * 0.024f, z * 0.024f, NoiseSeed + 91, 3) - 0.5f) * 0.16f;
            float r = ClampColor(sumR * invW + grain);
            float g = ClampColor(sumG * invW + grain * 0.86f);
            float b = ClampColor(sumB * invW + grain * 0.68f);
            return new HabitatRgb(r, g, b);
        }

        private static float WeightEllipse(float x, float z, float cx, float cz, float rx, float rz)
        {
            float nx = (x - cx) / rx;
            float nz = (z - cz) / rz;
            float d = (float)Math.Sqrt(nx * nx + nz * nz);
            return 1f - PlanetaryHabitatSystem.Smoothstep(0.15f, 1.0f, d);
        }

        private static float ClampColor(float v) => v < 0.04f ? 0.04f : (v > 0.96f ? 0.96f : v);

        private static readonly PlanetaryHabitatDef[] s_habitats =
        {
            new PlanetaryHabitatDef
            {
                Id = "khardun_cratera_nave",
                NamePt = "Cratera da Nave",
                NameEn = "Crash Crater",
                SubtitlePt = "Acampamento seguro ao redor dos destrocos da expedicao",
                SubtitleEn = "Safe camp around the expedition wreckage",
                CenterX = 115f, CenterZ = 70f, RadiusX = 128f, RadiusZ = 82f, PrimaryElevationY = 1.2f,
                MinLevel = 1, MaxLevel = 7,
                EnvironmentEffect = HabitatEnvironmentEffect.None,
                FogTintRgb = new HabitatRgb(0.76f, 0.64f, 0.50f),
                GroundTintRgb = new HabitatRgb(0.68f, 0.52f, 0.36f),
                LightTintRgb = new HabitatRgb(1.00f, 0.90f, 0.76f),
                NativeSpeciesIds = new[] { "khardun_scout_weak", "monster_besouro_cristal" },
                ExplorerXpReward = 0, ExplorerDustReward = 0,
                IsSafeSanctuary = true
            },
            new PlanetaryHabitatDef
            {
                Id = "khardun_mar_dunas_ferrosas",
                NamePt = "Mar de Dunas Ferrosas",
                NameEn = "Sea of Iron Dunes",
                SubtitlePt = "Cristas rubras varridas por ventos carregados de hematita",
                SubtitleEn = "Red crests swept by hematite-laden winds",
                CenterX = 115f, CenterZ = 360f, RadiusX = 250f, RadiusZ = 160f, PrimaryElevationY = 3.5f,
                MinLevel = 3, MaxLevel = 8,
                EnvironmentEffect = HabitatEnvironmentEffect.SandstormGust,
                FogTintRgb = new HabitatRgb(0.84f, 0.58f, 0.38f),
                GroundTintRgb = new HabitatRgb(0.74f, 0.41f, 0.24f),
                LightTintRgb = new HabitatRgb(1.00f, 0.82f, 0.64f),
                NativeSpeciesIds = new[] { "monster_escorpiao_cristal", "monster_besta_crosta" },
                ExplorerXpReward = 140, ExplorerDustReward = 35,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "khardun_oasis_sal",
                NamePt = "Oasis Subterraneo de Sal",
                NameEn = "Subterranean Salt Oasis",
                SubtitlePt = "Bacia cristalina protegida por palmeiras e nevoa mineral",
                SubtitleEn = "Crystalline basin sheltered by palms and mineral mist",
                CenterX = -210f, CenterZ = 70f, RadiusX = 145f, RadiusZ = 175f, PrimaryElevationY = -1.8f,
                MinLevel = 4, MaxLevel = 9,
                EnvironmentEffect = HabitatEnvironmentEffect.BioNectarSanctuary,
                FogTintRgb = new HabitatRgb(0.62f, 0.78f, 0.76f),
                GroundTintRgb = new HabitatRgb(0.78f, 0.77f, 0.70f),
                LightTintRgb = new HabitatRgb(0.88f, 0.96f, 0.95f),
                NativeSpeciesIds = new[] { "monster_sapo_automato", "monster_garca_mecanica" },
                ExplorerXpReward = 160, ExplorerDustReward = 45,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "khardun_cemiterio_megalitos",
                NamePt = "Cemiterio de Megalitos Anu",
                NameEn = "Anu Megalith Graveyard",
                SubtitlePt = "Obeliscos partidos que ainda reverberam ecos do passado",
                SubtitleEn = "Shattered obelisks still resonating with echoes of the past",
                CenterX = 115f, CenterZ = -245f, RadiusX = 240f, RadiusZ = 155f, PrimaryElevationY = 2.4f,
                MinLevel = 5, MaxLevel = 10,
                EnvironmentEffect = HabitatEnvironmentEffect.ChronoEchoField,
                FogTintRgb = new HabitatRgb(0.66f, 0.62f, 0.72f),
                GroundTintRgb = new HabitatRgb(0.56f, 0.49f, 0.45f),
                LightTintRgb = new HabitatRgb(0.92f, 0.86f, 0.98f),
                NativeSpeciesIds = new[] { "monster_cavaleiro_espectral", "monster_olho_cosmico" },
                ExplorerXpReward = 180, ExplorerDustReward = 55,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "khardun_fissuras_geotermicas",
                NamePt = "Fissuras Geotermicas",
                NameEn = "Geothermal Fissures",
                SubtitlePt = "Fendas basalticas com correntes termicas ascendentes",
                SubtitleEn = "Basalt rifts venting rising thermal updrafts",
                CenterX = 440f, CenterZ = 70f, RadiusX = 155f, RadiusZ = 185f, PrimaryElevationY = 4.2f,
                MinLevel = 6, MaxLevel = 11,
                EnvironmentEffect = HabitatEnvironmentEffect.GeothermalUpdraft,
                FogTintRgb = new HabitatRgb(0.76f, 0.50f, 0.40f),
                GroundTintRgb = new HabitatRgb(0.42f, 0.34f, 0.30f),
                LightTintRgb = new HabitatRgb(1.00f, 0.76f, 0.56f),
                NativeSpeciesIds = new[] { "monster_devorador_crosta", "monster_juggernaut_blindado" },
                ExplorerXpReward = 200, ExplorerDustReward = 65,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "khardun_canion_escaravelhos",
                NamePt = "Canion dos Escaravelhos",
                NameEn = "Scarab Canyon",
                SubtitlePt = "Desfiladeiros vermelhos dominados por enxames blindados",
                SubtitleEn = "Red gorges dominated by armored swarms",
                CenterX = -195f, CenterZ = 355f, RadiusX = 150f, RadiusZ = 150f, PrimaryElevationY = 5.4f,
                MinLevel = 7, MaxLevel = 12,
                EnvironmentEffect = HabitatEnvironmentEffect.SandstormGust,
                FogTintRgb = new HabitatRgb(0.80f, 0.55f, 0.36f),
                GroundTintRgb = new HabitatRgb(0.64f, 0.37f, 0.25f),
                LightTintRgb = new HabitatRgb(1.00f, 0.80f, 0.58f),
                NativeSpeciesIds = new[] { "monster_escaravelho_general", "monster_besouro_cristal" },
                ExplorerXpReward = 220, ExplorerDustReward = 70,
                IsSafeSanctuary = false
            },
            new PlanetaryHabitatDef
            {
                Id = "khardun_mirante_tempestade",
                NamePt = "Mirante da Tempestade de Areia",
                NameEn = "Sandstorm Overlook",
                SubtitlePt = "Plataforma alta onde miragens revelam rotas esquecidas",
                SubtitleEn = "High ridge where mirages reveal forgotten trails",
                CenterX = -195f, CenterZ = -230f, RadiusX = 150f, RadiusZ = 150f, PrimaryElevationY = 7.8f,
                MinLevel = 6, MaxLevel = 11,
                EnvironmentEffect = HabitatEnvironmentEffect.MirageRefraction,
                FogTintRgb = new HabitatRgb(0.82f, 0.72f, 0.56f),
                GroundTintRgb = new HabitatRgb(0.72f, 0.58f, 0.41f),
                LightTintRgb = new HabitatRgb(1.00f, 0.92f, 0.74f),
                NativeSpeciesIds = new[] { "monster_vespa_mecanica", "monster_dragaozinho_cristal" },
                ExplorerXpReward = 190, ExplorerDustReward = 60,
                IsSafeSanctuary = false
            }
        };

        private static readonly HabitatLoreShrineDef[] s_shrines =
        {
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_kd_dunas_caravana",
                HabitatId = "khardun_mar_dunas_ferrosas",
                PosX = 118f, PosZ = 342f,
                TitlePt = "Caixa-Preta da Caravana Norte",
                TitleEn = "North Caravan Black Box",
                LoreTextPt = "Os batedores tentaram cruzar o mar de hematita antes da tempestade. Suas placas magneticas apontam para um santuario soterrado a oeste.",
                LoreTextEn = "Scouts tried to cross the hematite sea before the storm hit. Their magnetic plates point toward a buried sanctuary to the west.",
                FallbackModelPath = "Models/EnvironmentKit/Phase1/kd_crashed_scout_pod"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_kd_oasis_sal",
                HabitatId = "khardun_oasis_sal",
                PosX = -204f, PosZ = 66f,
                TitlePt = "Bacia do Pacto Salino",
                TitleEn = "Salt Pact Basin",
                LoreTextPt = "Antes do deserto devorar Khar-Dun, os mineradores purificavam agua nesta depressao cristalina com ressonancia Anu.",
                LoreTextEn = "Before the desert swallowed Khar-Dun, miners purified water in this crystalline basin through Anu resonance.",
                FallbackModelPath = "Models/EnvironmentKit/Phase1/int_ritual_altar_dais"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_kd_megalitos_anu",
                HabitatId = "khardun_cemiterio_megalitos",
                PosX = 112f, PosZ = -238f,
                TitlePt = "Estela do Cemiterio de Megalitos",
                TitleEn = "Megalith Graveyard Stele",
                LoreTextPt = "Cada coluna tombada guardava uma frequencia de navegacao estelar. Quando o primeiro selo caiu, todas emudeceram juntas.",
                LoreTextEn = "Each fallen column preserved a star-navigation frequency. When the first seal broke, all of them fell silent together.",
                FallbackModelPath = "Models/EnvironmentKit/Phase1/kd_obelisk_xulazar"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_kd_fissuras_forja",
                HabitatId = "khardun_fissuras_geotermicas",
                PosX = 428f, PosZ = 78f,
                TitlePt = "Pedestal das Fissuras Vivas",
                TitleEn = "Living Fissure Pedestal",
                LoreTextPt = "O calor que escapa das fendas orientais alimentava antigas turbinas subterraneas sem precisar de combustivel.",
                LoreTextEn = "Heat rising from the eastern fissures once powered subterranean turbines without burning a drop of fuel.",
                FallbackModelPath = "Models/EnvironmentKit/Phase1/kd_crystal_anu_prism"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_kd_canion_escaravelhos",
                HabitatId = "khardun_canion_escaravelhos",
                PosX = -188f, PosZ = 348f,
                TitlePt = "Altar do Enxame Blindado",
                TitleEn = "Altar of the Armored Swarm",
                LoreTextPt = "Os escaravelhos nao atacam os glifos esculpidos no canion. Eles defendem um corredor que precede a chegada humana.",
                LoreTextEn = "The scarabs never strike the carved canyon glyphs. They guard a corridor older than human arrival.",
                FallbackModelPath = "Models/EnvironmentKit/Phase1/eg_rock_celestial_monolith"
            },
            new HabitatLoreShrineDef
            {
                ShrineId = "shrine_kd_mirante_tempestade",
                HabitatId = "khardun_mirante_tempestade",
                PosX = -190f, PosZ = -224f,
                TitlePt = "Farol do Mirante",
                TitleEn = "Overlook Beacon",
                LoreTextPt = "Daqui se avistavam simultaneamente a Cratera, o Oasis e os Megalitos. A lente refratora ainda capta estrelas em pleno dia.",
                LoreTextEn = "From here the Crater, Oasis, and Megaliths could all be seen at once. The refracting lens still catches stars in broad daylight.",
                FallbackModelPath = "Models/EnvironmentKit/Phase1/kd_sanctuary_braziers"
            }
        };

        private static readonly KharDunFrontierLandmarkDef[] s_landmarks =
        {
            // Mar de Dunas Ferrosas (Norte) - 17 landmarks PBR
            L("kd_dune_cliff_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01", -18f, 438f, 65f, 18.0f, 1.8f),
            L("kd_dune_cliff_02", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_02", 248f, 444f, 210f, 19.5f, 2.0f),
            L("kd_dune_mesa_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_rock_spire_mesa", 116f, 476f, 18f, 22.0f, 2.0f),
            L("kd_dune_mountainside_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_cliff_mountainside", 296f, 392f, 254f, 21.0f, 2.2f),
            L("kd_dune_wreck_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_colony_ship_wreck", 48f, 336f, 32f, 11.5f, 0.8f),
            L("kd_dune_wreck_rock_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_layered_rock_01", 24f, 348f, 84f, 6.8f, 0.8f),
            L("kd_dune_wreck_bldr_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02", 68f, 316f, 140f, 4.2f, 0.5f),
            L("kd_dune_wreck_shrub_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_desert_shrub_thorn", 62f, 358f, 220f, 2.6f, 0.15f),
            L("kd_dune_pod_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_crashed_scout_pod", 194f, 368f, 148f, 5.8f, 0.45f),
            L("kd_dune_camp_tent_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/clt_explorer_camp_tent", 176f, 318f, 205f, 4.4f, 0.15f),
            L("kd_dune_waystone_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/clt_waystone_signpost", 134f, 294f, 16f, 3.8f, 0.18f),
            L("kd_dune_pod_rock_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_05", 212f, 348f, 42f, 4.6f, 0.55f),
            L("kd_dune_mesa_02", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_rock_spire_mesa", -42f, 316f, 112f, 14.5f, 1.4f),
            L("kd_dune_layer_02", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_layered_rock_02", 158f, 412f, 305f, 7.5f, 0.9f),
            L("kd_dune_bldr_02", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02", 88f, 408f, 92f, 4.4f, 0.5f),
            L("kd_dune_shrub_02", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_desert_shrub_thorn", 98f, 292f, 64f, 2.4f, 0.15f),
            L("kd_dune_grass_01", "khardun_mar_dunas_ferrosas", "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft", 150f, 346f, 188f, 1.6f, 0.08f),

            // Oasis Subterraneo de Sal (Oeste) - 17 landmarks PBR
            L("kd_oasis_arch_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/mv_rock_sandstone_arch", -168f, 70f, 92f, 13.5f, 0.9f),
            L("kd_oasis_cliff_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01", -314f, 118f, 110f, 17.5f, 1.8f),
            L("kd_oasis_cliff_02", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_cliff_mountainside", -318f, 24f, 72f, 18.5f, 2.0f),
            L("kd_oasis_layer_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_layered_rock_01", -272f, 168f, 142f, 8.2f, 0.9f),
            L("kd_oasis_tree_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_old_gnarled_tree", -184f, 108f, 24f, 10.5f, 0.45f),
            L("kd_oasis_tree_02", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_old_gnarled_tree", -244f, 104f, 138f, 9.8f, 0.45f),
            L("kd_oasis_tree_03", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_old_gnarled_tree", -228f, 26f, 246f, 11.2f, 0.5f),
            L("kd_oasis_tree_04", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_old_gnarled_tree", -166f, 28f, 318f, 9.2f, 0.4f),
            L("kd_oasis_mossy_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_boulder_mossy", -182f, 50f, 194f, 3.8f, 0.45f),
            L("kd_oasis_mossy_02", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_boulder_mossy", -232f, 76f, 56f, 4.2f, 0.5f),
            L("kd_oasis_mossy_03", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_boulder_mossy", -202f, 128f, 280f, 3.6f, 0.4f),
            L("kd_oasis_bldr_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_05", -258f, 62f, 15f, 5.0f, 0.55f),
            L("kd_oasis_crys_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_crystal_iridescent", -224f, 52f, 42f, 4.8f, 0.35f),
            L("kd_oasis_crys_02", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_crystal_iridescent", -190f, 88f, 212f, 3.8f, 0.3f),
            L("kd_oasis_gazania_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_flower_gazania", -208f, 92f, 80f, 1.8f, 0.1f),
            L("kd_oasis_lotus_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_flower_ember_lotus", -188f, 64f, 160f, 2.0f, 0.1f),
            L("kd_oasis_mushroom_01", "khardun_oasis_sal", "Models/EnvironmentKit/Phase1/kd_mushroom_cluster", -236f, 44f, 302f, 2.2f, 0.12f),

            // Cemiterio de Megalitos Anu (Sul) - 17 landmarks PBR
            L("kd_mega_arch_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/mv_rock_sandstone_arch", 114f, -182f, 4f, 15.0f, 0.9f),
            L("kd_mega_arch_02", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/mv_rock_sandstone_arch", 114f, -296f, 182f, 16.5f, 1.0f),
            L("kd_mega_monolith_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/eg_rock_celestial_monolith", 114f, -338f, 0f, 20.0f, 1.4f),
            L("kd_mega_altar_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/int_ritual_altar_dais", 112f, -264f, 180f, 4.6f, 0.35f),
            L("kd_mega_obelisk_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_obelisk_xulazar", 72f, -214f, 18f, 13.5f, 0.65f),
            L("kd_mega_obelisk_02", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_obelisk_xulazar", 158f, -216f, 194f, 14.0f, 0.65f),
            L("kd_mega_obelisk_03", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_obelisk_xulazar", 66f, -278f, 332f, 12.0f, 0.6f),
            L("kd_mega_obelisk_04", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_obelisk_xulazar", 164f, -276f, 28f, 12.5f, 0.6f),
            L("kd_mega_brazier_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_sanctuary_braziers", 92f, -220f, 0f, 3.8f, 0.18f),
            L("kd_mega_brazier_02", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_sanctuary_braziers", 136f, -220f, 180f, 3.8f, 0.18f),
            L("kd_mega_waystone_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/clt_waystone_signpost", 96f, -158f, 168f, 3.9f, 0.2f),
            L("kd_mega_cliff_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_02", 18f, -326f, 46f, 17.0f, 1.8f),
            L("kd_mega_cliff_02", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01", 226f, -322f, 216f, 18.0f, 1.8f),
            L("kd_mega_layer_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_layered_rock_01", 32f, -238f, 82f, 8.0f, 0.9f),
            L("kd_mega_layer_02", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_layered_rock_02", 204f, -234f, 264f, 8.4f, 0.9f),
            L("kd_mega_bldr_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02", 146f, -172f, 120f, 4.6f, 0.55f),
            L("kd_mega_grass_01", "khardun_cemiterio_megalitos", "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft", 84f, -252f, 52f, 1.7f, 0.08f),

            // Fissuras Geotermicas (Leste) - 17 landmarks PBR
            L("kd_therm_basalt_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_basalt_column_wall", 382f, 34f, 34f, 14.5f, 1.3f),
            L("kd_therm_basalt_02", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_basalt_column_wall", 476f, 128f, 162f, 16.0f, 1.4f),
            L("kd_therm_basalt_03", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_basalt_column_wall", 396f, 152f, 78f, 13.5f, 1.2f),
            L("kd_therm_basalt_04", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_basalt_column_wall", 492f, 16f, 228f, 15.0f, 1.3f),
            L("kd_therm_magma_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_magma_cascade_fall", 506f, 76f, 268f, 16.5f, 1.4f),
            L("kd_therm_cliff_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01", 548f, 122f, 250f, 19.5f, 2.0f),
            L("kd_therm_cliff_02", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_02", 544f, 24f, 286f, 18.5f, 1.9f),
            L("kd_therm_mountainside_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_cliff_mountainside", 436f, 204f, 194f, 18.0f, 2.0f),
            L("kd_therm_crys_amber_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_crystal_amber", 456f, 38f, 205f, 6.2f, 0.45f),
            L("kd_therm_crys_amber_02", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_crystal_amber", 414f, 114f, 64f, 5.6f, 0.4f),
            L("kd_therm_crys_violet_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_crystal_violet", 468f, 92f, 132f, 5.8f, 0.4f),
            L("kd_therm_crys_violet_02", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_crystal_violet", 364f, 96f, 310f, 5.2f, 0.35f),
            L("kd_therm_layer_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_layered_rock_01", 356f, 56f, 14f, 7.8f, 0.85f),
            L("kd_therm_layer_02", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_layered_rock_02", 484f, -22f, 198f, 8.2f, 0.9f),
            L("kd_therm_bldr_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_05", 402f, 54f, 88f, 4.6f, 0.55f),
            L("kd_therm_bldr_02", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02", 458f, 154f, 242f, 4.8f, 0.55f),
            L("kd_therm_lotus_01", "khardun_fissuras_geotermicas", "Models/EnvironmentKit/Phase1/kd_flower_ember_lotus", 444f, 62f, 45f, 2.4f, 0.12f),

            // Canion dos Escaravelhos (NO) - 17 landmarks PBR
            L("kd_canyon_cliff_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01", -272f, 408f, 48f, 21.0f, 2.2f),
            L("kd_canyon_cliff_02", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_02", -118f, 412f, 162f, 19.5f, 2.0f),
            L("kd_canyon_mountainside_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_cliff_mountainside", -296f, 326f, 92f, 18.5f, 2.0f),
            L("kd_canyon_mesa_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_rock_spire_mesa", -198f, 444f, 14f, 23.0f, 2.2f),
            L("kd_canyon_mesa_02", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_rock_spire_mesa", -136f, 294f, 132f, 16.5f, 1.6f),
            L("kd_canyon_layer_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_layered_rock_01", -244f, 304f, 118f, 8.4f, 0.9f),
            L("kd_canyon_layer_02", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_layered_rock_02", -142f, 356f, 242f, 7.8f, 0.85f),
            L("kd_canyon_basalt_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_basalt_column_wall", -254f, 356f, 64f, 12.5f, 1.1f),
            L("kd_canyon_deadtree_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_dead_tree_trunk", -158f, 328f, 210f, 5.6f, 0.3f),
            L("kd_canyon_deadtree_02", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_dead_tree_trunk", -222f, 378f, 34f, 5.0f, 0.3f),
            L("kd_canyon_shrub_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_desert_shrub_thorn", -168f, 372f, 86f, 2.6f, 0.15f),
            L("kd_canyon_shrub_02", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_desert_shrub_thorn", -216f, 324f, 272f, 2.4f, 0.15f),
            L("kd_canyon_grass_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft", -176f, 308f, 150f, 1.7f, 0.08f),
            L("kd_canyon_bldr_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02", -208f, 286f, 44f, 4.8f, 0.55f),
            L("kd_canyon_bldr_02", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_05", -122f, 338f, 196f, 4.4f, 0.5f),
            L("kd_canyon_bldr_03", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02", -232f, 412f, 318f, 5.2f, 0.6f),
            L("kd_canyon_waystone_01", "khardun_canion_escaravelhos", "Models/EnvironmentKit/Phase1/clt_waystone_signpost", -154f, 272f, 38f, 3.8f, 0.18f),

            // Mirante da Tempestade de Areia (SO) - 17 landmarks PBR
            L("kd_storm_arch_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/mv_rock_sandstone_arch", -162f, -252f, 138f, 14.5f, 0.9f),
            L("kd_storm_cliff_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_canyon_cliff_01", -278f, -284f, 42f, 19.0f, 2.0f),
            L("kd_storm_cliff_02", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_cliff_mountainside", -294f, -196f, 86f, 18.0f, 1.9f),
            L("kd_storm_mesa_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_rock_spire_mesa", -198f, -326f, 16f, 21.0f, 2.0f),
            L("kd_storm_crys_prism_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_crystal_anu_prism", -216f, -196f, 64f, 6.8f, 0.45f),
            L("kd_storm_crys_irid_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_crystal_iridescent", -164f, -194f, 286f, 5.4f, 0.35f),
            L("kd_storm_crys_irid_02", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_crystal_iridescent", -232f, -242f, 118f, 4.6f, 0.3f),
            L("kd_storm_brazier_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_sanctuary_braziers", -178f, -210f, 32f, 3.8f, 0.18f),
            L("kd_storm_brazier_02", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_sanctuary_braziers", -208f, -212f, 212f, 3.8f, 0.18f),
            L("kd_storm_tent_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/clt_explorer_camp_tent", -142f, -214f, 242f, 4.4f, 0.15f),
            L("kd_storm_waystone_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/clt_waystone_signpost", -148f, -172f, 218f, 3.8f, 0.18f),
            L("kd_storm_layer_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_layered_rock_01", -248f, -264f, 24f, 7.8f, 0.85f),
            L("kd_storm_layer_02", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_layered_rock_02", -134f, -278f, 194f, 7.4f, 0.85f),
            L("kd_storm_bldr_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_05", -238f, -218f, 15f, 4.8f, 0.55f),
            L("kd_storm_bldr_02", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_boulder_namaq_02", -174f, -284f, 148f, 4.4f, 0.5f),
            L("kd_storm_grass_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_grass_dry_tuft", -198f, -178f, 72f, 1.6f, 0.08f),
            L("kd_storm_shrub_01", "khardun_mirante_tempestade", "Models/EnvironmentKit/Phase1/kd_desert_shrub_thorn", -228f, -172f, 248f, 2.5f, 0.15f)
        };

        private static readonly KharDunFrontierSpawnAnchorDef[] s_outerMonsterAnchors =
        {
            new KharDunFrontierSpawnAnchorDef
            {
                Id = "kd_outer_anchor_north",
                RegionNamePt = "Mar de Dunas Exteriores (Norte)",
                RegionNameEn = "Outer Iron Dunes (North)",
                PosX = 120f,
                PosZ = 790f,
                PatrolRadiusMeters = 85f,
                SuggestedMinLevel = 8,
                SuggestedMaxLevel = 13
            },
            new KharDunFrontierSpawnAnchorDef
            {
                Id = "kd_outer_anchor_east",
                RegionNamePt = "Terras Basalticas Orientais (Leste)",
                RegionNameEn = "Eastern Basalt Wastes (East)",
                PosX = 840f,
                PosZ = 70f,
                PatrolRadiusMeters = 85f,
                SuggestedMinLevel = 9,
                SuggestedMaxLevel = 14
            },
            new KharDunFrontierSpawnAnchorDef
            {
                Id = "kd_outer_anchor_south",
                RegionNamePt = "Planicie de Megalitos Exteriores (Sul)",
                RegionNameEn = "Outer Megalith Expanse (South)",
                PosX = 120f,
                PosZ = -650f,
                PatrolRadiusMeters = 85f,
                SuggestedMinLevel = 9,
                SuggestedMaxLevel = 14
            },
            new KharDunFrontierSpawnAnchorDef
            {
                Id = "kd_outer_anchor_west",
                RegionNamePt = "Planicies Salinas Ocidentais (Oeste)",
                RegionNameEn = "Western Salt Flats (West)",
                PosX = -600f,
                PosZ = 70f,
                PatrolRadiusMeters = 85f,
                SuggestedMinLevel = 8,
                SuggestedMaxLevel = 13
            }
        };

        private static KharDunFrontierLandmarkDef L(string id, string habitatId, string path, float x, float z, float yaw, float targetH, float embed)
        {
            return new KharDunFrontierLandmarkDef
            {
                Id = id,
                HabitatId = habitatId,
                ResourcePath = path,
                PosX = x,
                PosZ = z,
                YawDegrees = yaw,
                TargetHeightMeters = targetH,
                EmbedMeters = embed
            };
        }
    }
}
