using System;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.World
{
    /// <summary>Preset climático por cenário para nuvens 3D, sombra de nuvem no chão e chuva sutil aleatória.</summary>
    public enum ScenarioWeatherPreset
    {
        IndoorOrSpace = 0,
        KharDunSurface = 1,
        KharDunCavern = 2,
        VaelMoraSurface = 3,
        DreamWorld = 4,
        PlanetSurfaceLush = 5,
        PlanetSurfaceArid = 6,
        PlanetSurfaceVolcanic = 7,
        PlanetSurfaceFrozen = 8
    }

    /// <summary>Fase da máquina de estados do sistema de chuva sutil aleatória.</summary>
    public enum WeatherRainPhase
    {
        Clear = 0,
        CloudBuilding = 1,
        SubtleRain = 2,
        Clearing = 3
    }

    /// <summary>Afinidade do elemento em ambiente molhado.</summary>
    public enum WetElementalAffinity
    {
        None = 0,
        Boosted = 1,
        Dampened = 2
    }

    /// <summary>Layout normalizado (0..1) de um aglomerado de nuvens cúmulos 3D sobre o tile repetível do céu.</summary>
    public struct CloudClusterLayout
    {
        public float U;
        public float V;
        public float RadiusNorm;
        public float AltitudeOffset;
        public float ScaleX;
        public float ScaleY;
        public float ScaleZ;
        public float YawDeg;
        public int ArchetypeIndex;
        public float Density;
    }

    /// <summary>Resultado do modificador elemental de ambiente molhado (chuva / poças / água).</summary>
    public struct WetElementalModifierResult
    {
        public float DamageMultiplier;
        public WetElementalAffinity Affinity;
        public string ShortTagPt;
        public string ShortTagEn;
        public bool IsModified => Affinity != WetElementalAffinity.None;

        public static readonly WetElementalModifierResult Neutral = new WetElementalModifierResult
        {
            DamageMultiplier = 1.0f,
            Affinity = WetElementalAffinity.None,
            ShortTagPt = "",
            ShortTagEn = ""
        };
    }

    /// <summary>
    /// Snapshot global leve (puro em Core) sincronizado pelo controlador atmosférico da cena ativa
    /// e consultado por todos os controladores de combate (Khar-Dûn, Vael-Mora, Mundo dos Sonhos e Arena 360°).
    /// </summary>
    public static class WorldWeatherCombatContext
    {
        public static ScenarioWeatherPreset ActivePreset { get; private set; } = ScenarioWeatherPreset.IndoorOrSpace;
        public static WeatherRainPhase RainPhase { get; private set; } = WeatherRainPhase.Clear;
        public static float RainIntensity01 { get; private set; }
        public static float CloudCoverage01 { get; private set; }
        public static float CloudShadowAtHero01 { get; private set; }
        public static float RainWetness01 { get; private set; }
        public static float LocalWaterWetness01 { get; private set; }

        /// <summary>Umidade efetiva do ambiente (0..1): máximo entre chuva/solo úmido e contato direto com água/poças.</summary>
        public static float EffectiveWetness01 => Math.Max(RainWetness01, LocalWaterWetness01);

        /// <summary>True quando está chovendo ativamente na cena externa.</summary>
        public static bool IsRaining => RainIntensity01 >= 0.08f;

        /// <summary>True quando o ambiente está molhado o suficiente para amplificar Raios/Água/Gelo e enfraquecer Fogo.</summary>
        public static bool IsEnvironmentWet => EffectiveWetness01 >= 0.22f;

        public static void Update(
            ScenarioWeatherPreset preset,
            WeatherRainPhase phase,
            float rainIntensity01,
            float cloudCoverage01,
            float cloudShadowAtHero01,
            float rainWetness01,
            float localWaterWetness01)
        {
            ActivePreset = preset;
            RainPhase = phase;
            RainIntensity01 = Clamp01(rainIntensity01);
            CloudCoverage01 = Clamp01(cloudCoverage01);
            CloudShadowAtHero01 = Clamp01(cloudShadowAtHero01);
            RainWetness01 = Clamp01(rainWetness01);
            LocalWaterWetness01 = Clamp01(localWaterWetness01);
        }

        public static void SetLocalWaterWetnessOnly(float localWaterWetness01)
        {
            LocalWaterWetness01 = Clamp01(localWaterWetness01);
        }

        public static void Reset()
        {
            ActivePreset = ScenarioWeatherPreset.IndoorOrSpace;
            RainPhase = WeatherRainPhase.Clear;
            RainIntensity01 = 0f;
            CloudCoverage01 = 0f;
            CloudShadowAtHero01 = 0f;
            RainWetness01 = 0f;
            LocalWaterWetness01 = 0f;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Máquina de estados determinística/aleatória de nuvens em deriva, chuva sutil intermitente
    /// e retenção de umidade no solo por cenário/bioma.
    /// </summary>
    public sealed class DynamicRainWeatherState
    {
        public ScenarioWeatherPreset Preset { get; private set; }
        public WeatherRainPhase Phase { get; private set; } = WeatherRainPhase.Clear;
        public float PhaseTimerSeconds { get; private set; }
        public float PhaseDurationSeconds { get; private set; }
        public float RainIntensity01 { get; private set; }
        public float PeakRainIntensity01 { get; private set; } = 0.72f;
        public float CloudCoverage01 { get; private set; } = 0.44f;
        public float BaseCloudCoverage01 { get; private set; } = 0.44f;
        public float RainWetness01 { get; private set; }
        public float LocalWaterWetness01 { get; private set; }
        public float WindVelX { get; private set; } = 4.2f;
        public float WindVelZ { get; private set; } = 2.4f;
        public float WindOffsetX { get; private set; }
        public float WindOffsetZ { get; private set; }

        public float EffectiveWetness01 => Math.Max(RainWetness01, LocalWaterWetness01);
        public bool IsRaining => RainIntensity01 >= 0.08f;
        public bool IsEnvironmentWet => EffectiveWetness01 >= 0.22f;

        private readonly Random _rng;
        private float _clearMinSec;
        private float _clearMaxSec;
        private float _rainMinSec;
        private float _rainMaxSec;
        private float _rainPeakMin;
        private float _rainPeakMax;
        private float _rainChance;

        public DynamicRainWeatherState(ScenarioWeatherPreset preset, int seed = 0)
        {
            _rng = seed != 0 ? new Random(seed) : new Random(Environment.TickCount ^ (int)preset * 7919);
            ConfigurePreset(preset);
        }

        public void ConfigurePreset(ScenarioWeatherPreset preset)
        {
            Preset = preset;
            switch (preset)
            {
                case ScenarioWeatherPreset.VaelMoraSurface:
                    BaseCloudCoverage01 = 0.48f;
                    WindVelX = 4.6f; WindVelZ = 2.6f;
                    _clearMinSec = 36f; _clearMaxSec = 88f;
                    _rainMinSec = 26f; _rainMaxSec = 60f;
                    _rainPeakMin = 0.58f; _rainPeakMax = 0.88f;
                    _rainChance = 0.82f;
                    break;

                case ScenarioWeatherPreset.KharDunSurface:
                    BaseCloudCoverage01 = 0.42f;
                    WindVelX = 5.0f; WindVelZ = 2.1f;
                    _clearMinSec = 48f; _clearMaxSec = 110f;
                    _rainMinSec = 22f; _rainMaxSec = 50f;
                    _rainPeakMin = 0.48f; _rainPeakMax = 0.76f;
                    _rainChance = 0.68f;
                    break;

                case ScenarioWeatherPreset.DreamWorld:
                    BaseCloudCoverage01 = 0.46f;
                    WindVelX = 3.4f; WindVelZ = 2.8f;
                    _clearMinSec = 42f; _clearMaxSec = 95f;
                    _rainMinSec = 22f; _rainMaxSec = 48f;
                    _rainPeakMin = 0.50f; _rainPeakMax = 0.78f;
                    _rainChance = 0.74f;
                    break;

                case ScenarioWeatherPreset.PlanetSurfaceLush:
                    BaseCloudCoverage01 = 0.48f;
                    WindVelX = 4.4f; WindVelZ = 2.5f;
                    _clearMinSec = 35f; _clearMaxSec = 85f;
                    _rainMinSec = 25f; _rainMaxSec = 58f;
                    _rainPeakMin = 0.56f; _rainPeakMax = 0.88f;
                    _rainChance = 0.84f;
                    break;

                case ScenarioWeatherPreset.PlanetSurfaceFrozen:
                    BaseCloudCoverage01 = 0.52f;
                    WindVelX = 5.4f; WindVelZ = 3.0f;
                    _clearMinSec = 40f; _clearMaxSec = 92f;
                    _rainMinSec = 24f; _rainMaxSec = 54f;
                    _rainPeakMin = 0.50f; _rainPeakMax = 0.78f;
                    _rainChance = 0.72f;
                    break;

                case ScenarioWeatherPreset.PlanetSurfaceArid:
                case ScenarioWeatherPreset.PlanetSurfaceVolcanic:
                    BaseCloudCoverage01 = 0.36f;
                    WindVelX = 5.2f; WindVelZ = 1.9f;
                    _clearMinSec = 60f; _clearMaxSec = 135f;
                    _rainMinSec = 18f; _rainMaxSec = 40f;
                    _rainPeakMin = 0.42f; _rainPeakMax = 0.68f;
                    _rainChance = 0.52f;
                    break;

                default: // IndoorOrSpace / KharDunCavern
                    BaseCloudCoverage01 = 0f;
                    WindVelX = 0f; WindVelZ = 0f;
                    _clearMinSec = 9999f; _clearMaxSec = 9999f;
                    _rainMinSec = 0f; _rainMaxSec = 0f;
                    _rainPeakMin = 0f; _rainPeakMax = 0f;
                    _rainChance = 0f;
                    break;
            }

            Phase = WeatherRainPhase.Clear;
            PhaseTimerSeconds = 0f;
            // Primeiro intervalo mais curto (20–48s) para o jogador perceber o sistema vivo sem precisar esperar minutos!
            PhaseDurationSeconds = _rainChance > 0f ? NextRange(_clearMinSec * 0.45f, _clearMaxSec * 0.55f) : 9999f;
            RainIntensity01 = 0f;
            CloudCoverage01 = BaseCloudCoverage01;
            RainWetness01 = 0f;
            LocalWaterWetness01 = 0f;
        }

        /// <summary>Força uma fase específica (útil para testes unitários, QA ou eventos de clima).</summary>
        public void ForceRainPhase(WeatherRainPhase phase, float durationSeconds = 30f, float peakIntensity01 = 0.75f)
        {
            Phase = phase;
            PhaseTimerSeconds = 0f;
            PhaseDurationSeconds = Math.Max(0.5f, durationSeconds);
            PeakRainIntensity01 = Clamp01(peakIntensity01);
            if (phase == WeatherRainPhase.SubtleRain)
            {
                RainIntensity01 = PeakRainIntensity01;
                CloudCoverage01 = Clamp01(BaseCloudCoverage01 + 0.32f);
                RainWetness01 = Math.Max(RainWetness01, 0.72f);
            }
            else if (phase == WeatherRainPhase.Clear)
            {
                RainIntensity01 = 0f;
                CloudCoverage01 = BaseCloudCoverage01;
            }
        }

        /// <summary>Avança nuvens, ciclo aleatório de chuva sutil e umidade do ambiente em <paramref name="dt"/> segundos.</summary>
        public void Tick(float dt, bool outdoorSkyActive, bool standingInWater)
        {
            if (dt <= 0f) return;

            // Contato com água/poça/rio/abismo molha imediatamente e seca em ~6 s ao sair
            float targetLocalWet = standingInWater ? 1.0f : 0.0f;
            float localRate = standingInWater ? 3.5f : 0.16f;
            LocalWaterWetness01 = MoveTowards(LocalWaterWetness01, targetLocalWet, localRate * dt);

            if (!outdoorSkyActive || _rainChance <= 0.001f)
            {
                RainIntensity01 = MoveTowards(RainIntensity01, 0f, 0.65f * dt);
                RainWetness01 = MoveTowards(RainWetness01, 0f, 0.10f * dt);
                return;
            }

            // Deriva contínua das nuvens 3D + sombra no chão (sempre em sincronia!)
            float windBoost = 1f + RainIntensity01 * 0.45f;
            WindOffsetX += WindVelX * windBoost * dt;
            WindOffsetZ += WindVelZ * windBoost * dt;

            PhaseTimerSeconds += dt;
            float phaseProgress = PhaseDurationSeconds > 0.001f ? Clamp01(PhaseTimerSeconds / PhaseDurationSeconds) : 1f;

            switch (Phase)
            {
                case WeatherRainPhase.Clear:
                    RainIntensity01 = MoveTowards(RainIntensity01, 0f, 0.35f * dt);
                    CloudCoverage01 = MoveTowards(CloudCoverage01, BaseCloudCoverage01, 0.06f * dt);
                    if (PhaseTimerSeconds >= PhaseDurationSeconds)
                    {
                        if (_rng.NextDouble() <= _rainChance)
                        {
                            Phase = WeatherRainPhase.CloudBuilding;
                            PhaseTimerSeconds = 0f;
                            PhaseDurationSeconds = NextRange(7.5f, 13.5f);
                            PeakRainIntensity01 = NextRange(_rainPeakMin, _rainPeakMax);
                        }
                        else
                        {
                            PhaseTimerSeconds = 0f;
                            PhaseDurationSeconds = NextRange(_clearMinSec, _clearMaxSec);
                        }
                    }
                    break;

                case WeatherRainPhase.CloudBuilding:
                {
                    float targetCov = Clamp01(BaseCloudCoverage01 + 0.30f);
                    CloudCoverage01 = MoveTowards(CloudCoverage01, targetCov, 0.055f * dt);
                    // Garoa bem suave começa nos últimos 35% da formação das nuvens
                    float preDrizzle = phaseProgress > 0.65f ? ((phaseProgress - 0.65f) / 0.35f) * PeakRainIntensity01 * 0.35f : 0f;
                    RainIntensity01 = MoveTowards(RainIntensity01, preDrizzle, 0.25f * dt);
                    if (PhaseTimerSeconds >= PhaseDurationSeconds)
                    {
                        Phase = WeatherRainPhase.SubtleRain;
                        PhaseTimerSeconds = 0f;
                        PhaseDurationSeconds = NextRange(_rainMinSec, _rainMaxSec);
                    }
                    break;
                }

                case WeatherRainPhase.SubtleRain:
                {
                    float targetCov = Clamp01(BaseCloudCoverage01 + 0.34f);
                    CloudCoverage01 = MoveTowards(CloudCoverage01, targetCov, 0.08f * dt);
                    // Oscilação orgânica sutil da chuva (respiração natural sem ficar constante/robótica)
                    float wave = 0.88f + 0.12f * (float)Math.Sin(PhaseTimerSeconds * 0.42f);
                    RainIntensity01 = MoveTowards(RainIntensity01, PeakRainIntensity01 * wave, 0.28f * dt);
                    if (PhaseTimerSeconds >= PhaseDurationSeconds)
                    {
                        Phase = WeatherRainPhase.Clearing;
                        PhaseTimerSeconds = 0f;
                        PhaseDurationSeconds = NextRange(8.0f, 14.0f);
                    }
                    break;
                }

                case WeatherRainPhase.Clearing:
                {
                    CloudCoverage01 = MoveTowards(CloudCoverage01, BaseCloudCoverage01, 0.05f * dt);
                    float targetRain = (1f - phaseProgress) * PeakRainIntensity01 * 0.55f;
                    RainIntensity01 = MoveTowards(RainIntensity01, targetRain, 0.22f * dt);
                    if (PhaseTimerSeconds >= PhaseDurationSeconds)
                    {
                        Phase = WeatherRainPhase.Clear;
                        PhaseTimerSeconds = 0f;
                        PhaseDurationSeconds = NextRange(_clearMinSec, _clearMaxSec);
                        RainIntensity01 = 0f;
                    }
                    break;
                }
            }

            // Umidade acumulada pela chuva: molha em ~10–14s e permanece úmida por ~18–22s após parar de chover
            if (RainIntensity01 > 0.06f)
            {
                float targetWet = Clamp01(0.42f + RainIntensity01 * 0.65f);
                RainWetness01 = MoveTowards(RainWetness01, targetWet, (0.07f + RainIntensity01 * 0.06f) * dt);
            }
            else
            {
                RainWetness01 = MoveTowards(RainWetness01, 0f, 0.048f * dt);
            }
        }

        private float NextRange(float min, float max)
            => min + (float)_rng.NextDouble() * Math.Max(0f, max - min);

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Matemática pura de bloqueio da luz solar por nuvens 3D:
    /// gera um conjunto harmonioso de nuvens cúmulos repetíveis sem costura e projeta o raio do sol
    /// da altitude da nuvem até o chão para alinhar 100% as nuvens no céu com as sombras móveis no solo.
    /// </summary>
    public static class CloudShadowProjectionRules
    {
        public const float DefaultTileSizeMeters = 190f;

        /// <summary>
        /// Gera um arranjo balanceado e sem costura de aglomerados de nuvens 3D (com espaçamento orgânico
        /// para criar tanto grandes manchas de sol aberto quanto blocos definidos de sombra no chão).
        /// </summary>
        public static CloudClusterLayout[] BuildTileableCloudClusters(int count = 14, int seed = 4207)
        {
            count = Math.Max(6, Math.Min(28, count));
            var rng = new Random(seed);
            var list = new CloudClusterLayout[count];

            // Distribuição jittered em grade para evitar amontoamento e deixar "ilhas de sol" bem legíveis como na referência
            int cols = (int)Math.Ceiling(Math.Sqrt(count));
            int rows = (int)Math.Ceiling(count / (float)cols);
            float cellU = 1f / cols;
            float cellV = 1f / rows;

            for (int i = 0; i < count; i++)
            {
                int cx = i % cols;
                int cy = i / cols;
                float u = (cx + 0.18f + (float)rng.NextDouble() * 0.64f) * cellU;
                float v = (cy + 0.18f + (float)rng.NextDouble() * 0.64f) * cellV;
                float radiusNorm = 0.085f + (float)rng.NextDouble() * 0.065f;
                float baseScale = 16.0f + (float)rng.NextDouble() * 14.0f;

                list[i] = new CloudClusterLayout
                {
                    U = Wrap01(u),
                    V = Wrap01(v),
                    RadiusNorm = radiusNorm,
                    AltitudeOffset = -3.0f + (float)rng.NextDouble() * 6.5f,
                    ScaleX = baseScale * (0.95f + (float)rng.NextDouble() * 0.45f),
                    ScaleY = baseScale * (0.34f + (float)rng.NextDouble() * 0.16f),
                    ScaleZ = baseScale * (0.85f + (float)rng.NextDouble() * 0.40f),
                    YawDeg = (float)(rng.NextDouble() * 360.0),
                    ArchetypeIndex = i % 3,
                    Density = 0.78f + (float)rng.NextDouble() * 0.22f
                };
            }
            return list;
        }

        /// <summary>
        /// Projeta o deslocamento horizontal (XZ) que o raio direcional do Sol percorre entre
        /// o plano das nuvens (<paramref name="cloudAltitude"/>) e o chão (<paramref name="groundY"/>).
        /// </summary>
        public static void ComputeSunShadowProjectionOffset(
            float sunDirX, float sunDirY, float sunDirZ,
            float cloudAltitude,
            float groundY,
            out float shiftX,
            out float shiftZ)
        {
            // sunDir aponta DO sol PARA o chão (sunDirY < 0). Limita inclinação extrema para evitar sombras infinitas no horizonte.
            float dy = sunDirY < -0.18f ? sunDirY : -0.18f;
            float t = (groundY - cloudAltitude) / dy; // positivo quando cloudAltitude > groundY e dy < 0
            if (t < 0f) t = 0f;
            shiftX = sunDirX * t;
            shiftZ = sunDirZ * t;
        }

        /// <summary>
        /// Avalia a intensidade de sombra de nuvem (0 = sol pleno, 1 = centro da sombra bloqueada pela nuvem)
        /// em coordenadas normalizadas do tile repetível (<paramref name="u"/>, <paramref name="v"/> em 0..1).
        /// </summary>
        public static float EvaluateTileShadowMask01(
            float u,
            float v,
            CloudClusterLayout[] clusters,
            float coverage01)
        {
            if (clusters == null || clusters.Length == 0 || coverage01 <= 0.01f)
                return 0f;

            float radiusScale = 0.72f + Clamp01(coverage01) * 0.66f;
            float accum = 0f;

            for (int i = 0; i < clusters.Length; i++)
            {
                var c = clusters[i];
                float du = ShortestWrappedDelta(u, c.U);
                float dv = ShortestWrappedDelta(v, c.V);

                // Forma ligeiramente alongada por 2 sub-lobos para sombras orgânicas de cúmulos (não círculos rígidos!)
                float r = c.RadiusNorm * radiusScale;
                float rSq = r * r;
                if (rSq <= 0.00001f) continue;

                float d1 = (du * du + dv * dv) / rSq;
                float ang = c.YawDeg * (float)(Math.PI / 180.0);
                float ox = (float)Math.Cos(ang) * r * 0.42f;
                float oz = (float)Math.Sin(ang) * r * 0.42f;
                float d2 = ((du - ox) * (du - ox) + (dv - oz) * (dv - oz)) / (rSq * 0.68f);
                float d3 = ((du + ox * 0.8f) * (du + ox * 0.8f) + (dv + oz * 0.8f) * (dv + oz * 0.8f)) / (rSq * 0.56f);

                float bestD = Math.Min(d1, Math.Min(d2, d3));
                if (bestD < 1.0f)
                {
                    float falloff = 1.0f - bestD;
                    // Curva suave com borda nítida e interior homogêneo (igual às sombras suaves da imagem de referência!)
                    float soft = SmoothStep(0.06f, 0.68f, falloff) * c.Density;
                    accum = Math.Max(accum, soft);
                }
            }

            return Clamp01(accum);
        }

        /// <summary>
        /// Avalia em mundo 3D quanto a luz solar está bloqueada por nuvens exatamente sobre <c>(worldX, groundY, worldZ)</c>.
        /// </summary>
        public static float EvaluateWorldShadowAt(
            float worldX, float worldZ,
            float windOffsetX, float windOffsetZ,
            float sunDirX, float sunDirY, float sunDirZ,
            float cloudAltitude,
            float groundY,
            float tileSizeMeters,
            float coverage01,
            CloudClusterLayout[] clusters)
        {
            if (tileSizeMeters <= 1f || clusters == null || clusters.Length == 0) return 0f;
            ComputeSunShadowProjectionOffset(sunDirX, sunDirY, sunDirZ, cloudAltitude, groundY, out float shiftX, out float shiftZ);

            // Posição no plano das nuvens que bloqueia o raio que atinge (worldX, groundY, worldZ)
            float cloudPlaneX = worldX - shiftX - windOffsetX;
            float cloudPlaneZ = worldZ - shiftZ - windOffsetZ;

            float u = Wrap01(cloudPlaneX / tileSizeMeters);
            float v = Wrap01(cloudPlaneZ / tileSizeMeters);
            return EvaluateTileShadowMask01(u, v, clusters, coverage01);
        }

        public static float Wrap01(float x)
        {
            float m = x % 1f;
            return m < 0f ? m + 1f : m;
        }

        private static float ShortestWrappedDelta(float a, float b)
        {
            float d = a - b;
            if (d > 0.5f) d -= 1f;
            else if (d < -0.5f) d += 1f;
            return d;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Clamp01((x - edge0) / Math.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Regras oficiais de dano elemental em ambientes molhados (chuva sutil, poças, rios, lagos e abismo):
    /// - Raios / Elétrico / Plasma de Choque (+28% no auge), Água (+18%) e Gelo (+16%) recebem BÔNUS de dano;
    /// - Fogo / Chama / Lava / Queimadura (−26% no auge) e Luz Solar (−10%) recebem REDUÇÃO de dano.
    /// </summary>
    public static class WetEnvironmentElementalRules
    {
        public const float MaxLightningBonus = 0.28f;
        public const float MaxWaterBonus = 0.18f;
        public const float MaxIceBonus = 0.16f;
        public const float MaxFirePenalty = 0.26f;
        public const float MaxLightPenalty = 0.10f;

        /// <summary>Avalia o multiplicador elemental do ambiente molhado atual (<see cref="WorldWeatherCombatContext"/>).</summary>
        public static WetElementalModifierResult EvaluateCurrent(ElementType element, string skillOrTag = null, float extraLocalWetness01 = 0f)
        {
            float wet = Math.Max(WorldWeatherCombatContext.EffectiveWetness01, extraLocalWetness01);
            return EvaluateDamageModifier(element, skillOrTag, wet);
        }

        /// <summary>Avalia o multiplicador elemental para uma umidade explícita <paramref name="wetness01"/> (0..1).</summary>
        public static WetElementalModifierResult EvaluateDamageModifier(
            ElementType element,
            string skillOrTag,
            float wetness01)
        {
            if (wetness01 < 0.20f)
                return WetElementalModifierResult.Neutral;

            // Escala suave: chuva leve já aplica bônus/penalidade relevante; chuva cheia ou dentro da água aplica 100% do efeito
            float factor = Clamp01((wetness01 - 0.15f) / 0.50f);
            ElementType resolved = ResolveEffectiveElement(element, skillOrTag);

            switch (resolved)
            {
                case ElementType.Lightning:
                {
                    float bonus = MaxLightningBonus * factor;
                    int pct = (int)Math.Round(bonus * 100f);
                    return new WetElementalModifierResult
                    {
                        DamageMultiplier = 1.0f + bonus,
                        Affinity = WetElementalAffinity.Boosted,
                        ShortTagPt = $"⚡ MOLHADO +{pct}%",
                        ShortTagEn = $"⚡ WET +{pct}%"
                    };
                }

                case ElementType.Water:
                {
                    float bonus = MaxWaterBonus * factor;
                    int pct = (int)Math.Round(bonus * 100f);
                    return new WetElementalModifierResult
                    {
                        DamageMultiplier = 1.0f + bonus,
                        Affinity = WetElementalAffinity.Boosted,
                        ShortTagPt = $"💧 MOLHADO +{pct}%",
                        ShortTagEn = $"💧 WET +{pct}%"
                    };
                }

                case ElementType.Ice:
                {
                    float bonus = MaxIceBonus * factor;
                    int pct = (int)Math.Round(bonus * 100f);
                    return new WetElementalModifierResult
                    {
                        DamageMultiplier = 1.0f + bonus,
                        Affinity = WetElementalAffinity.Boosted,
                        ShortTagPt = $"❄ MOLHADO +{pct}%",
                        ShortTagEn = $"❄ WET +{pct}%"
                    };
                }

                case ElementType.Fire:
                {
                    float penalty = MaxFirePenalty * factor;
                    int pct = (int)Math.Round(penalty * 100f);
                    return new WetElementalModifierResult
                    {
                        DamageMultiplier = Math.Max(0.50f, 1.0f - penalty),
                        Affinity = WetElementalAffinity.Dampened,
                        ShortTagPt = $"🔥 MOLHADO -{pct}%",
                        ShortTagEn = $"🔥 WET -{pct}%"
                    };
                }

                case ElementType.Light:
                {
                    float penalty = MaxLightPenalty * factor;
                    int pct = (int)Math.Round(penalty * 100f);
                    return new WetElementalModifierResult
                    {
                        DamageMultiplier = Math.Max(0.75f, 1.0f - penalty),
                        Affinity = WetElementalAffinity.Dampened,
                        ShortTagPt = $"☀ ÚMIDO -{pct}%",
                        ShortTagEn = $"☀ DAMP -{pct}%"
                    };
                }

                default:
                    return WetElementalModifierResult.Neutral;
            }
        }

        /// <summary>Aplica diretamente o modificador de ambiente molhado ao dano calculado (mínimo 1 de dano).</summary>
        public static int ApplyToDamage(
            int baseDamage,
            ElementType element,
            string skillOrTag,
            float wetness01,
            out WetElementalModifierResult mod)
        {
            mod = EvaluateDamageModifier(element, skillOrTag, wetness01);
            if (!mod.IsModified || baseDamage <= 0)
                return baseDamage;
            return Math.Max(1, (int)Math.Round(baseDamage * mod.DamageMultiplier));
        }

        /// <summary>Identifica também skills de raio/choque/fogo/lava/gelo/água pelo ID/tag caso cheguem como Physical.</summary>
        private static ElementType ResolveEffectiveElement(ElementType element, string skillOrTag)
        {
            if (element != ElementType.Physical)
                return element;

            if (string.IsNullOrWhiteSpace(skillOrTag))
                return ElementType.Physical;

            string low = skillOrTag.ToLowerInvariant();
            if (low.Contains("lightning") || low.Contains("thunder") || low.Contains("volt") || low.Contains("shock") || low.Contains("raio") || low.Contains("eletr") || low.Contains("tempest"))
                return ElementType.Lightning;
            if (low.Contains("fire") || low.Contains("flame") || low.Contains("lava") || low.Contains("magma") || low.Contains("burn") || low.Contains("pyro") || low.Contains("fogo") || low.Contains("chama") || low.Contains("solar_burn"))
                return ElementType.Fire;
            if (low.Contains("water") || low.Contains("aqua") || low.Contains("hydro") || low.Contains("tidal") || low.Contains("agua"))
                return ElementType.Water;
            if (low.Contains("ice") || low.Contains("frost") || low.Contains("cryo") || low.Contains("blizz") || low.Contains("gelo"))
                return ElementType.Ice;

            return ElementType.Physical;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
