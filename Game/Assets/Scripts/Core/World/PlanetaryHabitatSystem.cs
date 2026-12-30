using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Topologias macroscópicas para mundos abertos de 2000m x 2000m.
    /// Define a assinatura espacial única de cada planeta e capítulo.
    /// </summary>
    public enum OpenWorldTopologyKind
    {
        ConcentricFrontierWilds = 0,
        DesertCanyonAndDuneSea = 1,
        ShatteredEmeraldArchipelago = 2,
        DescendingVolcanicSpiralCaldera = 3,
        ConcentricOrbitalGyroscopeRings = 4,
        MirroredGlassKaleidoscopeOasis = 5,
        TwoTierWetlandDeltaAndCanopy = 6,
        CurvedZeroGDerelictGraveyard = 7,
        YinYangEclipseHemispheres = 8,
        ParallelArmadaConvoyReefs = 9,
        ThreeWingCosmicButterflyCore = 10,
        RebornCoastalHarborCapital = 11
    }

    /// <summary>
    /// Efeito ambiental ativo em um habitat planetário aberto.
    /// </summary>
    public enum HabitatEnvironmentEffect
    {
        None = 0,
        GeothermalUpdraft = 1,
        AcidSporeMist = 2,
        BioNectarSanctuary = 3,
        ChronoEchoField = 4,
        MirageRefraction = 5,
        ZeroGLowGravity = 6,
        SolarHeatPolarity = 7,
        UmbralChillPolarity = 8,
        PenumbraHarmony = 9,
        IonicStormSquall = 10,
        SandstormGust = 11,
        AnuLivingAura = 12
    }

    /// <summary>
    /// Cor RGB linear/sRGB pura em C# (sem dependência de UnityEngine).
    /// </summary>
    [Serializable]
    public readonly struct HabitatRgb
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;

        public HabitatRgb(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public static HabitatRgb Lerp(HabitatRgb a, HabitatRgb b, float t)
        {
            float k = PlanetaryHabitatSystem.Clamp01(t);
            return new HabitatRgb(
                a.R + (b.R - a.R) * k,
                a.G + (b.G - a.G) * k,
                a.B + (b.B - a.B) * k);
        }
    }

    /// <summary>
    /// Definição declarativa e pura de um habitat planetário em um mundo aberto 2000m x 2000m.
    /// </summary>
    [Serializable]
    public sealed class PlanetaryHabitatDef
    {
        public string Id;
        public string NamePt;
        public string NameEn;
        public string SubtitlePt;
        public string SubtitleEn;
        public float CenterX;
        public float CenterZ;
        public float RadiusX;
        public float RadiusZ;
        public float PrimaryElevationY;
        public int MinLevel;
        public int MaxLevel;
        public HabitatEnvironmentEffect EnvironmentEffect;
        public HabitatRgb FogTintRgb;
        public HabitatRgb GroundTintRgb;
        public HabitatRgb LightTintRgb;
        public string[] NativeSpeciesIds;
        public int ExplorerXpReward;
        public int ExplorerDustReward;
        public bool IsSafeSanctuary;

        public string GetName(bool english)
        {
            return english && !string.IsNullOrEmpty(NameEn) ? NameEn : (NamePt ?? Id ?? string.Empty);
        }

        public string GetSubtitle(bool english)
        {
            return english && !string.IsNullOrEmpty(SubtitleEn) ? SubtitleEn : (SubtitlePt ?? string.Empty);
        }
    }

    /// <summary>
    /// Marco narrativo (santuário de lore) posicionado em um habitat de mundo aberto.
    /// Reutiliza exclusivamente modelos 3D já existentes em Game/Assets/Resources/.
    /// </summary>
    [Serializable]
    public sealed class HabitatLoreShrineDef
    {
        public string ShrineId;
        public string HabitatId;
        public float PosX;
        public float PosZ;
        public string TitlePt;
        public string TitleEn;
        public string LoreTextPt;
        public string LoreTextEn;
        public string FallbackModelPath;

        public string GetTitle(bool english)
        {
            return english && !string.IsNullOrEmpty(TitleEn) ? TitleEn : (TitlePt ?? ShrineId ?? string.Empty);
        }

        public string GetLoreText(bool english)
        {
            return english && !string.IsNullOrEmpty(LoreTextEn) ? LoreTextEn : (LoreTextPt ?? string.Empty);
        }
    }

    /// <summary>
    /// Estado serializável de descoberta de habitats e leitura de santuários de lore.
    /// </summary>
    [Serializable]
    public sealed class HabitatDiscoveryProgress
    {
        public List<string> DiscoveredHabitatIds = new List<string>();
        public List<string> ReadShrineIds = new List<string>();
        public List<string> DiscoveredSurfaceHabitatKeys = new List<string>();

        public void EnsureInitialized()
        {
            if (DiscoveredHabitatIds == null) DiscoveredHabitatIds = new List<string>();
            if (ReadShrineIds == null) ReadShrineIds = new List<string>();
            if (DiscoveredSurfaceHabitatKeys == null) DiscoveredSurfaceHabitatKeys = new List<string>();
        }

        public static string BuildSurfaceHabitatKey(string planetKey, string habitatKindName)
        {
            return $"{(planetKey ?? string.Empty).Trim().ToLowerInvariant()}:{(habitatKindName ?? string.Empty).Trim()}";
        }

        public bool HasDiscovered(string habitatId)
        {
            if (string.IsNullOrEmpty(habitatId) || DiscoveredHabitatIds == null) return false;
            for (int i = 0; i < DiscoveredHabitatIds.Count; i++)
            {
                if (string.Equals(DiscoveredHabitatIds[i], habitatId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public bool HasReadShrine(string shrineId)
        {
            if (string.IsNullOrEmpty(shrineId) || ReadShrineIds == null) return false;
            for (int i = 0; i < ReadShrineIds.Count; i++)
            {
                if (string.Equals(ReadShrineIds[i], shrineId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public bool HasDiscoveredSurfaceHabitat(string planetKey, string habitatKindName)
        {
            if (DiscoveredSurfaceHabitatKeys == null) return false;
            string key = BuildSurfaceHabitatKey(planetKey, habitatKindName);
            if (string.IsNullOrWhiteSpace(habitatKindName)) return false;
            for (int i = 0; i < DiscoveredSurfaceHabitatKeys.Count; i++)
            {
                if (string.Equals(DiscoveredSurfaceHabitatKeys[i], key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Registra a descoberta de um habitat. Retorna <c>true</c> somente na primeira descoberta.
        /// </summary>
        public bool TryDiscoverHabitat(string habitatId, out bool isFirst)
        {
            isFirst = false;
            if (string.IsNullOrWhiteSpace(habitatId)) return false;
            if (DiscoveredHabitatIds == null) DiscoveredHabitatIds = new List<string>();
            if (HasDiscovered(habitatId)) return false;
            DiscoveredHabitatIds.Add(habitatId);
            isFirst = true;
            return true;
        }

        /// <summary>
        /// Registra a leitura de um santuário de lore. Retorna <c>true</c> somente na primeira leitura.
        /// </summary>
        public bool TryMarkShrineRead(string shrineId, out bool isFirst)
        {
            isFirst = false;
            if (string.IsNullOrWhiteSpace(shrineId)) return false;
            if (ReadShrineIds == null) ReadShrineIds = new List<string>();
            if (HasReadShrine(shrineId)) return false;
            ReadShrineIds.Add(shrineId);
            isFirst = true;
            return true;
        }

        /// <summary>
        /// Registra a descoberta de um habitat de superfície. Retorna <c>true</c> somente na primeira descoberta.
        /// </summary>
        public bool TryDiscoverSurfaceHabitat(string planetKey, string habitatKindName, out bool isFirst)
        {
            isFirst = false;
            if (string.IsNullOrWhiteSpace(habitatKindName)) return false;
            EnsureInitialized();
            string key = BuildSurfaceHabitatKey(planetKey, habitatKindName);
            if (HasDiscoveredSurfaceHabitat(planetKey, habitatKindName)) return false;
            DiscoveredSurfaceHabitatKeys.Add(key);
            isFirst = true;
            return true;
        }

        public void Clear()
        {
            if (DiscoveredHabitatIds != null) DiscoveredHabitatIds.Clear();
            else DiscoveredHabitatIds = new List<string>();

            if (ReadShrineIds != null) ReadShrineIds.Clear();
            else ReadShrineIds = new List<string>();

            if (DiscoveredSurfaceHabitatKeys != null) DiscoveredSurfaceHabitatKeys.Clear();
            else DiscoveredSurfaceHabitatKeys = new List<string>();
        }

        public HabitatDiscoveryProgress Clone()
        {
            var copy = new HabitatDiscoveryProgress
            {
                DiscoveredHabitatIds = DiscoveredHabitatIds != null
                    ? new List<string>(DiscoveredHabitatIds)
                    : new List<string>(),
                ReadShrineIds = ReadShrineIds != null
                    ? new List<string>(ReadShrineIds)
                    : new List<string>(),
                DiscoveredSurfaceHabitatKeys = DiscoveredSurfaceHabitatKeys != null
                    ? new List<string>(DiscoveredSurfaceHabitatKeys)
                    : new List<string>()
            };
            copy.EnsureInitialized();
            return copy;
        }
    }

    /// <summary>
    /// Núcleo matemático e de regras puras para os mundos abertos de 2000m x 2000m e seus habitats.
    /// Zero dependências de UnityEngine.
    /// </summary>
    public static class PlanetaryHabitatSystem
    {
        public const float OpenWorldHalfExtentMeters = 1000f;
        public const float OpenWorldSpanMeters = 2000f;
        public const float OpenWorldCornerDiagonalMeters = 1414.21f;

        private const float TwoPi = 6.2831853071795864f;
        private const float Pi = 3.1415926535897932f;

        public static float Clamp01(float x)
        {
            return x < 0f ? 0f : (x > 1f ? 1f : x);
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        public static float Smoothstep(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Math.Abs(denom) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        private static float Hash2(int ix, int iz, int seed)
        {
            unchecked
            {
                uint h = (uint)(ix * 374761393 + iz * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777216f;
            }
        }

        public static float SampleValueNoise2D(float x, float z, int seed = 0)
        {
            int x0 = (int)Math.Floor(x);
            int z0 = (int)Math.Floor(z);
            float fx = x - x0;
            float fz = z - z0;
            fx = fx * fx * (3f - 2f * fx);
            fz = fz * fz * (3f - 2f * fz);

            float n00 = Hash2(x0, z0, seed);
            float n10 = Hash2(x0 + 1, z0, seed);
            float n01 = Hash2(x0, z0 + 1, seed);
            float n11 = Hash2(x0 + 1, z0 + 1, seed);

            float nx0 = Lerp(n00, n10, fx);
            float nx1 = Lerp(n01, n11, fx);
            return Lerp(nx0, nx1, fz);
        }

        public static float SampleFbm2D(float x, float z, int seed = 0, int octaves = 4)
        {
            if (octaves < 1) octaves = 1;
            float sum = 0f;
            float norm = 0f;
            float amp = 0.5f;
            float freq = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * SampleValueNoise2D(x * freq, z * freq, seed + i * 31);
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        public static float DistanceToSegment(float px, float pz, float ax, float az, float bx, float bz)
        {
            float abx = bx - ax;
            float abz = bz - az;
            float lenSq = abx * abx + abz * abz;
            if (lenSq < 1e-8f)
            {
                float dpx = px - ax;
                float dpz = pz - az;
                return (float)Math.Sqrt(dpx * dpx + dpz * dpz);
            }
            float t = Clamp01(((px - ax) * abx + (pz - az) * abz) / lenSq);
            float projX = ax + abx * t;
            float projZ = az + abz * t;
            float dx = px - projX;
            float dz = pz - projZ;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static float DistanceToArc(float px, float pz, float cx, float cz, float radius, float startAngleRad, float endAngleRad)
        {
            float r = radius < 0f ? 0f : radius;
            float dx = px - cx;
            float dz = pz - cz;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            float angle = (float)Math.Atan2(dz, dx);

            if (IsAngleInArc(angle, startAngleRad, endAngleRad))
                return Math.Abs(dist - r);

            float sx = cx + (float)Math.Cos(startAngleRad) * r;
            float sz = cz + (float)Math.Sin(startAngleRad) * r;
            float ex = cx + (float)Math.Cos(endAngleRad) * r;
            float ez = cz + (float)Math.Sin(endAngleRad) * r;

            float dsx = px - sx;
            float dsz = pz - sz;
            float dex = px - ex;
            float dez = pz - ez;
            float ds = dsx * dsx + dsz * dsz;
            float de = dex * dex + dez * dez;
            return (float)Math.Sqrt(ds < de ? ds : de);
        }

        public static bool InRotatedRect(float px, float pz, float cx, float cz, float halfW, float halfH, float angleRad)
        {
            float dx = px - cx;
            float dz = pz - cz;
            float c = (float)Math.Cos(-angleRad);
            float s = (float)Math.Sin(-angleRad);
            float lx = dx * c - dz * s;
            float lz = dx * s + dz * c;
            return Math.Abs(lx) <= halfW && Math.Abs(lz) <= halfH;
        }

        public static bool InEllipse(float px, float pz, float cx, float cz, float rx, float rz)
        {
            if (rx <= 1e-6f || rz <= 1e-6f) return false;
            float nx = (px - cx) / rx;
            float nz = (pz - cz) / rz;
            return nx * nx + nz * nz <= 1f;
        }

        public static bool InAnnulusSector(float px, float pz, float cx, float cz, float innerR, float outerR, float startAngleRad, float endAngleRad)
        {
            if (outerR < innerR) return false;
            float dx = px - cx;
            float dz = pz - cz;
            float distSq = dx * dx + dz * dz;
            float minR = innerR < 0f ? 0f : innerR;
            if (distSq < minR * minR || distSq > outerR * outerR) return false;
            float angle = (float)Math.Atan2(dz, dx);
            return IsAngleInArc(angle, startAngleRad, endAngleRad);
        }

        /// <summary>
        /// Determina o habitat primário para a coordenada mundial (x, z).
        /// Quando o ponto está dentro de múltiplos habitats sobrepostos, prioriza a menor área (mais específico),
        /// desempatando pela menor distância elíptica normalizada. Fora de todas as elipses, retorna o mais próximo.
        /// </summary>
        public static PlanetaryHabitatDef EvaluatePrimaryHabitat(float x, float z, IReadOnlyList<PlanetaryHabitatDef> habitats)
        {
            if (habitats == null || habitats.Count == 0) return null;

            PlanetaryHabitatDef bestInside = null;
            float bestInsideArea = float.MaxValue;
            float bestInsideD2 = float.MaxValue;

            PlanetaryHabitatDef bestNearest = null;
            float bestNearestD2 = float.MaxValue;

            for (int i = 0; i < habitats.Count; i++)
            {
                var h = habitats[i];
                if (h == null) continue;
                float rx = h.RadiusX > 1e-4f ? h.RadiusX : 1f;
                float rz = h.RadiusZ > 1e-4f ? h.RadiusZ : 1f;
                float nx = (x - h.CenterX) / rx;
                float nz = (z - h.CenterZ) / rz;
                float d2 = nx * nx + nz * nz;

                if (d2 <= 1f)
                {
                    float area = rx * rz;
                    if (area < bestInsideArea - 1e-2f || (Math.Abs(area - bestInsideArea) <= 1e-2f && d2 < bestInsideD2))
                    {
                        bestInside = h;
                        bestInsideArea = area;
                        bestInsideD2 = d2;
                    }
                }

                if (d2 < bestNearestD2)
                {
                    bestNearest = h;
                    bestNearestD2 = d2;
                }
            }

            return bestInside ?? bestNearest;
        }

        public static float GetMoveSpeedMultiplier(HabitatEnvironmentEffect effect)
        {
            switch (effect)
            {
                case HabitatEnvironmentEffect.GeothermalUpdraft:
                case HabitatEnvironmentEffect.ZeroGLowGravity:
                case HabitatEnvironmentEffect.AnuLivingAura:
                    return 1.18f;
                default:
                    return 1.0f;
            }
        }

        public static bool IsAcidMitigated(HabitatEnvironmentEffect effect)
        {
            return effect == HabitatEnvironmentEffect.BioNectarSanctuary;
        }

        public static string GetPolarityBonusLabel(HabitatEnvironmentEffect effect, bool english = false)
        {
            switch (effect)
            {
                case HabitatEnvironmentEffect.GeothermalUpdraft:
                    return english ? "Updraft +18% Speed" : "Corrente Termica +18% Velocidade";
                case HabitatEnvironmentEffect.BioNectarSanctuary:
                    return english ? "Bio-Nectar Acid Shield" : "Bio-Nectar Protecao Acida";
                case HabitatEnvironmentEffect.ZeroGLowGravity:
                    return english ? "Low Gravity +18% Speed" : "Baixa Gravidade +18% Velocidade";
                case HabitatEnvironmentEffect.SolarHeatPolarity:
                    return english ? "Solar Heat Polarity" : "Polaridade Solar Ardente";
                case HabitatEnvironmentEffect.UmbralChillPolarity:
                    return english ? "Umbral Chill Polarity" : "Polaridade Umbral Gelida";
                case HabitatEnvironmentEffect.PenumbraHarmony:
                    return english ? "Penumbra Harmony" : "Harmonia da Penumbra";
                case HabitatEnvironmentEffect.ChronoEchoField:
                    return english ? "Chrono Echo Field" : "Campo de Eco Temporal";
                case HabitatEnvironmentEffect.MirageRefraction:
                    return english ? "Mirage Refraction" : "Refracao de Miragem";
                case HabitatEnvironmentEffect.IonicStormSquall:
                    return english ? "Ionic Storm" : "Tempestade Ionica";
                case HabitatEnvironmentEffect.SandstormGust:
                    return english ? "Sandstorm Gust" : "Rajada de Areia";
                case HabitatEnvironmentEffect.AcidSporeMist:
                    return english ? "Acid Spore Mist" : "Nevoa de Esporos Acidos";
                case HabitatEnvironmentEffect.AnuLivingAura:
                    return english ? "Anu Living Aura +18% Speed" : "Aura Viva Anu +18% Velocidade";
                default:
                    return string.Empty;
            }
        }

        private static bool IsAngleInArc(float angleRad, float startAngleRad, float endAngleRad)
        {
            float span = endAngleRad - startAngleRad;
            if (Math.Abs(span) >= TwoPi - 1e-5f) return true;

            if (span >= 0f)
            {
                float rel = NormalizeAngle2Pi(angleRad - startAngleRad);
                return rel <= span + 1e-5f;
            }
            else
            {
                float rel = NormalizeAngle2Pi(angleRad - endAngleRad);
                return rel <= (-span) + 1e-5f;
            }
        }

        private static float NormalizeAngle2Pi(float angleRad)
        {
            float a = angleRad % TwoPi;
            if (a < 0f) a += TwoPi;
            return a;
        }
    }
}
