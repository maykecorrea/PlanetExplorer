using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Quatérnion unitário 3D puro no domínio Core (zero dependência de UnityEngine, zero gimbal lock em voo 6-DOF).
    /// </summary>
    [Serializable]
    public struct CosmicQuat
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public CosmicQuat(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public static CosmicQuat Identity => new CosmicQuat(0f, 0f, 0f, 1f);

        public CosmicQuat Normalized
        {
            get
            {
                float mag = (float)Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
                if (mag < 0.000001f) return Identity;
                float inv = 1f / mag;
                return new CosmicQuat(X * inv, Y * inv, Z * inv, W * inv);
            }
        }

        public static CosmicQuat FromAxisAngle(CosmicVec3 axis, float angleRad)
        {
            CosmicVec3 n = axis.Normalized;
            if (n.SqrMagnitude < 0.00001f) return Identity;
            float half = angleRad * 0.5f;
            float s = (float)Math.Sin(half);
            float c = (float)Math.Cos(half);
            return new CosmicQuat(n.X * s, n.Y * s, n.Z * s, c).Normalized;
        }

        public static CosmicQuat Multiply(CosmicQuat a, CosmicQuat b)
        {
            return new CosmicQuat(
                a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
                a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
        }

        public CosmicVec3 Rotate(CosmicVec3 v)
        {
            // v' = v + 2 * cross(q.xyz, cross(q.xyz, v) + q.w * v)
            float tx = 2f * (Y * v.Z - Z * v.Y);
            float ty = 2f * (Z * v.X - X * v.Z);
            float tz = 2f * (X * v.Y - Y * v.X);

            return new CosmicVec3(
                v.X + W * tx + (Y * tz - Z * ty),
                v.Y + W * ty + (Z * tx - X * tz),
                v.Z + W * tz + (X * ty - Y * tx));
        }

        public CosmicVec3 Forward => Rotate(new CosmicVec3(0f, 0f, 1f)).Normalized;
        public CosmicVec3 Right => Rotate(new CosmicVec3(1f, 0f, 0f)).Normalized;
        public CosmicVec3 Up => Rotate(new CosmicVec3(0f, 1f, 0f)).Normalized;

        public static CosmicQuat LookRotation(CosmicVec3 forward, CosmicVec3 upHint)
        {
            CosmicVec3 f = forward.Normalized;
            if (f.SqrMagnitude < 0.00001f) return Identity;
            CosmicVec3 u = upHint.Normalized;
            if (u.SqrMagnitude < 0.00001f) u = new CosmicVec3(0f, 1f, 0f);

            CosmicVec3 r = Cross(u, f).Normalized;
            if (r.SqrMagnitude < 0.00001f)
            {
                u = Math.Abs(f.Y) > 0.9f ? new CosmicVec3(0f, 0f, 1f) : new CosmicVec3(0f, 1f, 0f);
                r = Cross(u, f).Normalized;
            }
            u = Cross(f, r).Normalized;

            float m00 = r.X, m01 = u.X, m02 = f.X;
            float m10 = r.Y, m11 = u.Y, m12 = f.Y;
            float m20 = r.Z, m21 = u.Z, m22 = f.Z;

            float trace = m00 + m11 + m22;
            CosmicQuat q;
            if (trace > 0f)
            {
                float s = (float)Math.Sqrt(trace + 1f) * 2f;
                q = new CosmicQuat((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s);
            }
            else if (m00 > m11 && m00 > m22)
            {
                float s = (float)Math.Sqrt(1f + m00 - m11 - m22) * 2f;
                q = new CosmicQuat(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s);
            }
            else if (m11 > m22)
            {
                float s = (float)Math.Sqrt(1f + m11 - m00 - m22) * 2f;
                q = new CosmicQuat((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s);
            }
            else
            {
                float s = (float)Math.Sqrt(1f + m22 - m00 - m11) * 2f;
                q = new CosmicQuat((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s);
            }
            return q.Normalized;
        }

        public static CosmicQuat Slerp(CosmicQuat a, CosmicQuat b, float t)
        {
            if (t <= 0f) return a.Normalized;
            if (t >= 1f) return b.Normalized;

            float dot = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
            if (dot < 0f)
            {
                b = new CosmicQuat(-b.X, -b.Y, -b.Z, -b.W);
                dot = -dot;
            }
            if (dot > 0.9995f)
            {
                return new CosmicQuat(
                    a.X + (b.X - a.X) * t,
                    a.Y + (b.Y - a.Y) * t,
                    a.Z + (b.Z - a.Z) * t,
                    a.W + (b.W - a.W) * t).Normalized;
            }

            float theta0 = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, dot)));
            float sin0 = (float)Math.Sin(theta0);
            float w1 = (float)Math.Sin((1f - t) * theta0) / sin0;
            float w2 = (float)Math.Sin(t * theta0) / sin0;
            return new CosmicQuat(
                a.X * w1 + b.X * w2,
                a.Y * w1 + b.Y * w2,
                a.Z * w1 + b.Z * w2,
                a.W * w1 + b.W * w2).Normalized;
        }

        public static CosmicVec3 Cross(CosmicVec3 a, CosmicVec3 b)
        {
            return new CosmicVec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        public static float Dot(CosmicVec3 a, CosmicVec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }

    [Serializable]
    public struct SpaceFlightControlInput
    {
        public float ThrottleForward; // -1..+1 (S / W)
        public float StrafeRight;     // -1..+1 (A / D)
        public float StrafeUp;        // -1..+1 (Ctrl / Space)
        public float Pitch;           // -1..+1 (Nariz baixo / cima)
        public float Yaw;             // -1..+1 (Esquerda / Direita)
        public float Roll;            // -1..+1 (Q / E)
        public bool Afterburner;      // Shift
        public bool Brake;            // X (freio inercial ativo)
    }

    public enum CelestialGravityClass
    {
        LowMassDwarf = 0,
        Terrestrial = 1,
        SuperEarth = 2,
        IceGiant = 3,
        GasGiant = 4,
        TitanicGasGiant = 5,
        SolarStar = 6,
        BlackHoleSingularity = 7
    }

    [Serializable]
    public sealed class CelestialBodyPhysicsState
    {
        public string BodyId;
        public string Name;
        public bool IsStar;
        public int VisualPlanetIndex;       // 1..11 (para casar com Models/Planets/planet_1..11)
        public CelestialGravityClass GravityClass = CelestialGravityClass.Terrestrial;
        public float MassEarthUnits = 1.0f;         // Massa real em Massas Terrestres (M⊕) — quanto mais pesado, maior gravidade e campo magnético!
        public float SurfaceGravityG = 1.0f;        // Gravidade superficial em múltiplos de g (9.81 m/s²)
        public float MagneticFieldGauss = 0.95f;    // Intensidade do campo magnético dipolar na superfície/coroa (em Gauss)
        public float MagnetosphereRadius = 74f;     // Raio da magnetosfera ativa (proporcional à massa e ao dínamo interno)
        public float MagneticDipoleTiltDeg = 11.5f; // Inclinação do eixo magnético em relação ao eixo de rotação
        public float SurfaceRadius;         // Raio físico do corpo
        public float AtmosphereRadius;      // Limite do escudo repulsor / zona de calor
        public float DockingOrbitRadius;    // Raio de acoplagem / início de pouso [F]
        public float GravityWellRadius;     // Esfera de Influência gravitacional (SOI)
        public float GravitationalParameter;// mu = G * M (em m³/s²)

        // Parâmetros orbitais Keplerianos em torno do Sol Central
        public float SemiMajorAxis;
        public float Eccentricity;
        public float InclinationDeg;
        public float OrbitalAngleRad;
        public float AngularSpeedRadPerSec; // 3ª Lei de Kepler: omega ~ a^(-3/2)

        // Elementos orbitais Keplerianos completos (3D exato) e métricas físicas reais
        public float LongitudeOfAscendingNodeDeg;
        public float ArgumentOfPeriapsisDeg;
        public float MeanAnomalyRad;
        public double MeanAnomalyRadDouble;
        public float EccentricAnomalyRad;
        public float TrueAnomalyRad;
        public float OrbitalPeriodSeconds;
        public float RealOrbitPeriodDays;
        public float RealOrbitalVelocityKmPerSec;

        // Propriedades astrofísicas e rotacionais reais (obliquidade, rotação sidereal/retrógrada e nuvens diferenciais)
        public float BulkDensityGPerCm3 = 5.514f;
        public float RealRadiusEarthUnits = 1.0f;
        public float EscapeVelocityKmPerSec = 11.186f;
        public float HillSphereRadiusKm;
        public float AxialTiltDeg;
        public float RotationPeriodHours = 23.9345f;
        public float SpinDegPerSec = 9.0f;
        public float CloudDifferentialMultiplier = 1.22f;
        public float CloudSpinDegPerSec = 10.98f;
        public bool IsRetrograde;

        public CosmicVec3 Position;
        public CosmicVec3 Velocity;
    }

    [Serializable]
    public sealed class BlackHolePhysicsBody
    {
        public string BodyId;
        public string Name;
        public int VisualThemeIndex;        // 0=Gargantua Gold, 1=Malakor Crimson-Violet, 2=Quasar Cyan-Indigo, 3=Omega Supermassive
        public float MassSolarUnits;        // Massa em Massas Solares (M☉)
        public float EventHorizonRadius;    // Raio de Schwarzschild (núcleo negro absoluto)
        public float PhotonSphereRadius;    // Esfera de fótons (anel de Einstein)
        public float AccretionInnerRadius;  // Raio interno ISCO do disco de acreção
        public float AccretionOuterRadius;  // Raio externo do disco de acreção
        public float NoEscapeCaptureRadius; // Zona sem retorno para motores convencionais/turbo — FUGA APENAS COM DOBRA ESPACIAL [TAB]!
        public float GravityWellRadius;     // Raio externo do poço gravitacional
        public float MagneticFieldRadius;   // Raio da magnetosfera relativística extrema
        public float PeakMagneticFieldGauss;// Campo magnético extremo (850 kG .. 2.2 MG)
        public float GravitationalParameter;// mu extremo
        public float PolarJetLength;        // Comprimento dos jatos relativísticos polares
        public CosmicVec3 SpinAxis;         // Eixo de rotação Kerr
        public CosmicVec3 Position;
        public CosmicVec3 Velocity;
        public float HorizonCrushCooldown;
    }

    public struct BlackHoleHorizonCrushEvent
    {
        public BlackHolePhysicsBody BlackHole;
        public CosmicVec3 EjectPosition;
        public CosmicVec3 EjectVelocity;
        public float TidalDamageRatio;
    }

    [Serializable]
    public sealed class AsteroidPhysicsBody
    {
        public int AsteroidId;
        public float Radius;
        public float Mass;
        public float OrbitRadius;
        public float OrbitAngleRad;
        public float OrbitAngularSpeed;
        public float OrbitYOffset;
        public CosmicVec3 Position;
        public CosmicVec3 Velocity;
    }

    public enum SpaceCometArchetype
    {
        SolarFire = 0,
        CryoIon = 1,
        VoidAstral = 2
    }

    [Serializable]
    public sealed class SpaceCometPhysicsBody
    {
        public int CometId;
        public string Name;
        public SpaceCometArchetype Archetype;
        public float Radius;
        public float Mass;
        public float Speed;
        public bool IsLocalSectorRoamer;
        public CosmicVec3 Position;
        public CosmicVec3 PreviousPosition;
        public CosmicVec3 Velocity;
        public CosmicVec3 SpinAxis;
        public float SpinSpeedDegPerSec;
        public float OrbitSemiMajor;
        public float OrbitSemiMinor;
        public float OrbitEccentricity;
        public float OrbitInclinationRad;
        public float OrbitYawRad;
        public float OrbitPhaseRad;
        public double OrbitPhaseRadDouble;
        public float OrbitAngularSpeed;
        public float ImpactCooldown;
        public bool JustRespawned;
    }

    public struct SpaceCometCollisionEvent
    {
        public SpaceCometPhysicsBody Comet;
        public CosmicVec3 ContactWorldPos;
        public CosmicVec3 ImpactNormal;
        public float RelativeImpactSpeed;
    }

    [Serializable]
    public sealed class SpaceShipPhysicsState
    {
        public CosmicVec3 Position = new CosmicVec3(62f, 4f, -14f);
        public CosmicVec3 Velocity = CosmicVec3.Zero;
        public CosmicQuat Orientation = CosmicQuat.Identity;

        // Velocidade angular no referencial local da nave (rad/s): X=Pitch, Y=Yaw, Z=Roll
        public CosmicVec3 LocalAngularVelocity = CosmicVec3.Zero;

        // Parâmetros físicos (2ª Lei de Newton: F = m * a) — aceleração progressiva e velocidade máxima espacial elevada
        public float Mass = 12f;
        public float MainThrustForce = 468f;      // ~39.0 m/s² (arranque firme sem tranco, sobe suave até 240 m/s)
        public float RetroThrustForce = 360f;     // ~30.0 m/s²
        public float StrafeThrustForce = 340f;    // ~28.3 m/s²
        public float AfterburnerMultiplier = 1.65f;
        public float BrakeDecelForce = 680f;

        public float PitchAccelRad = 7.8f;
        public float YawAccelRad = 7.8f;
        public float RollAccelRad = 8.4f;
        public float MaxAngularSpeedRad = 3.40f;
        public float TurnSensitivityScale = 1.0f; // escala de agilidade ligada à configuração "Sensibilidade da Nave"

        // Limites de segurança relativística do motor iônico
        public float MaxNormalSpeed = 240f;
        public float MaxBoostSpeed = 420f;
        public float MaxWarpSpeed = 1850f;

        // Controle fino de Propulsão & Velocidade (Modal de Controle de Propulsão Next-Gen)
        public float SpeedLimiterRatio = 1.0f;    // 0.15..1.50 (escala teto de velocidade iônica e empuxo)
        public float CruiseThrottleRatio = 0.0f;  // 0.00..1.00 (piloto automático de cruzeiro frontal contínuo)
        public SpacePropulsionProfile PropulsionProfile = SpacePropulsionProfile.Cruise;

        // Modos de voo
        public bool FlightAssistEnabled = true;   // true = amortecimento RCS suave; false = Newtoniano Puro (zero atrito no vácuo!)
        public float FlightAssistLinearDamp = 2.9f;
        public float FlightAssistAngularDamp = 8.5f;
        public float PureNewtonAngularDamp = 0.65f;

        // Energia de pós-combustão (0..1) — dura ~10s para atingir e sustentar o top speed em turbo
        public float BoostEnergy = 1.0f;
        public float BoostDrainPerSec = 0.10f;
        public float BoostRegenPerSec = 0.18f;

        // Combustível de Dobra (FINITO — limita a duração da aceleração infinita do Buraco de Minhoca!)
        public float WarpFuel = 100f;
        public float MaxWarpFuel = 100f;
        public float WarpFuelBurnBasePerSec = 5.5f;
        public float WarpFuelBurnSpeedScale = 1.65f;
        public float WarpFuelPassiveRegenPerSec = 4.2f;
        public float WarpFuelMinToEngage = 4.0f;
        public float CurrentWarpFuelBurnPerSec;
        public float CurrentWarpFuelRegenPerSec;
        public float WarpSpeedPeakReached;

        // Modificadores ativos sincronizados de MotherShipEngineControlSystem.ComputeFlightModifiers
        public float EngineThrustMultiplier = 1.0f;
        public float EngineBoostMultiplier = 1.0f;
        public float EngineWarpSpeedMultiplier = 1.0f;
        public float EngineWarpFuelBurnMultiplier = 1.0f;
        public float EngineWarpFuelRegenMultiplier = 1.0f;
        public float EngineMaxWarpFuelBonus = 0.0f;

        // Piloto de Dobra Quântica (Planeta Base / Alvo ou Dobra Direcional Livre) & Sincronia Orbital
        public bool WarpActive;
        public SpaceWarpMode WarpMode = SpaceWarpMode.None;
        public string WarpTargetBodyId = "";
        public CosmicVec3 WarpHeadingWorld = new CosmicVec3(0f, 0f, 1f);
        public float WarpElapsedSeconds;
        public float WarpEngageGraceTimer;
        public float WarpTurnBendX;
        public float WarpTurnBendY;
        public bool OrbitMatchActive;
        public string OrbitMatchBodyId = "";

        // Leituras instantâneas do último passo físico
        public CosmicVec3 LastTotalAcceleration;
        public CosmicVec3 LastGravityAcceleration;
        public CosmicVec3 LastMagneticAcceleration;
        public float CurrentMagneticFieldGauss;
        public string ActiveBlackHoleTrapId = "";
        public float LastCollisionImpulse;
        public float CurrentThrottleNormalized;
        public float TotalDistanceFlown;
    }

    public enum SpaceWarpMode
    {
        None = 0,
        ToPlanet = 1,
        Directional = 2,
        ToBlackHoleRim = 3
    }

    public enum SpacePropulsionProfile
    {
        Docking = 0,
        Tactical = 1,
        Cruise = 2,
        Overdrive = 3
    }

    [Serializable]
    public struct SpaceFlightTelemetry
    {
        public float SpeedMetersPerSec;
        public float GForce;
        public float GravityPullMetersPerSec2;
        public float MagneticFieldGauss;
        public float MagneticFieldNormalized01;
        public bool IsInStrongMagneticField;
        public bool IsInSolarMagneticStorm;
        public float DominantBodyMassEarthUnits;
        public CelestialGravityClass DominantGravityClass;
        public string DominantBodyId;
        public string DominantBodyName;
        public float DistanceToDominantBody;
        /// <summary>Altitude (m) acima da superfície do corpo dominante (horizonte de eventos para buracos negros). Use nos rótulos do HUD.</summary>
        public float AltitudeAboveDominantBody;
        public float RelativeSpeedToDominantBody;
        public float CircularOrbitalVelocity;
        public float EscapeVelocity;
        public bool IsInDockingOrbit;
        public bool IsInAtmosphereWarning;
        public bool IsInSolarHeatZone;
        public bool IsNearBlackHole;
        public bool IsTrappedInBlackHole;
        public bool IsWarpEscapeRequired;
        public float BlackHoleCaptureIntensity01;
        public string NearestBlackHoleId;
        public string NearestBlackHoleName;
        public float NearestBlackHoleDistance;
        public bool FlightAssistOn;
        public bool WarpActive;
        public SpaceWarpMode WarpMode;
        public float WarpElapsedSeconds;
        public bool IsDirectionalWarp;
        public bool OrbitMatchActive;
        public float BoostEnergy01;
        public float WarpFuel;
        public float MaxWarpFuel;
        public float WarpFuel01;
        public float WarpFuelBurnPerSec;
        public float WarpFuelRegenPerSec;
        public bool IsWarpFuelLow;
        public bool IsWarpFuelDepleted;
        public float SpeedLimiterRatio;
        public float CruiseThrottleRatio;
        public float EffectiveMaxNormalSpeed;
        public float EffectiveMaxBoostSpeed;
        public float SpeedOfLimit01;
        public SpacePropulsionProfile PropulsionProfile;
        public string TargetPlanetId;
        public string TargetPlanetName;
        public float DistanceToTargetPlanet;
        public float NearestCometDistance;
        public string NearestCometName;
        public bool IsCometProximityDanger;
    }

    /// <summary>
    /// Simulação física 3D completa do Mapa Espacial de Planet Discover (100% pura em Core):
    /// - 1ª e 2ª Leis de Newton (inércia real 6-DOF, F = m·a, modo Assistido vs. Newtoniano Puro sem atrito)
    /// - Lei da Gravitação Universal (F = G·M/r²) do Sol Central e de todos os 26 planetas com massas, poços gravitacionais e magnetosferas variados (quanto mais pesado o planeta, maior o campo magnético!)
    /// - Sol Central (Sol Hélios-ANU) com poço gravitacional solar intenso e magnetosfera gigantesca (2.400 G)
    /// - 4 Buracos Negros AAA (Singularidades de Kerr) com gravidade e campo magnético extremos (850 kG – 2,2 MG): dentro da zona de captura, fuga IMPOSSÍVEL com motores normais/turbo — somente Dobra Espacial [TAB]!
    /// - Escala cósmica gigantesca (+1500% = 16× distância entre planetas, > 22 km de diâmetro estelar!)
    /// - Escudo Repulsor Atmosférico/Solar + Cinturão de Asteroides + Cometas Cósmicos de Pedra Preta (-25% Escudo/Casco)
    /// - Salto de Buraco de Minhoca com velocidade crescente ao infinito limitada pelo Combustível de Dobra finito.
    /// </summary>
    public sealed class SpaceFlightPhysicsWorld
    {
        public const string CentralSunId = "sun_helios_anu";
        public const float EarthGravityG = 9.81f;
        public const float SunGravitationalParam = 14000f;
        /// <summary>Escala visual/física do Sol (t689u): raio 64 m -> 1008 m; o poço próximo escala com S² para manter a mesma aceleração relativa.</summary>
        public const float SunScale = PlanetRadiusScale * 0.1875f; // raio do Sol = 12x o fator dos planetas (64 m -> 1008 m)
        public const float SunCloseGravityWellParam = 245000f * SunScale * SunScale;
        public const float SunMagneticFieldGauss = 2400f;
        public const float SunMagnetosphereRadius = 2600f * CosmicSystemGrowth;
        public const float MaxPhysicsSubStep = 0.02f;
        /// <summary>Aumento de +1500% (16×) no espaçamento orbital para um mapa cósmico verdadeiramente gigantesco.</summary>
        /// <summary>
        /// t689u: layout calibrado para o voo de cruzeiro (85 m/s, sem dobra): vizinhos mais próximos a >= 10 s (superfície a superfície),
        /// média de ~25 s e o planeta mais distante de Terra Nova a <= 2 min. Órbita = a_original * Boost + InnerOffset.
        /// Planetas 84x maiores (raio 7-13,5 m -> 588-1134 m) sem sobreposição.
        /// </summary>
        public const float CosmicOrbitDistanceBoost = 0.9f;
        public const float CosmicOrbitInnerOffset = 2500f;
        public const float CosmicSystemGrowth = 1.5f;
        public const float CosmicDistanceScaleMultiplier = 16.0f * CosmicOrbitDistanceBoost;
        public const float CosmicSystemPerimeterRadius = 22000f * CosmicSystemGrowth;
        public const float PlanetRadiusScale = 84.0f;
        /// <summary>Escala global da força magnética sobre a nave (harmonização: campos fortes não brigam com o piloto).</summary>
        public const float MagneticForceScale = 1.0f;
        /// <summary>Altitude (m) do escudo repulsor e da órbita de acoplagem acima da superfície (fixas: a nave não escala).</summary>
        public const float PlanetAtmosphereAltitude = 110f;
        public const float PlanetDockAltitude = 350f;
        /// <summary>Escala temporal orbital unificada (3ª Lei de Kepler): órbitas visivelmente vivas sem colidir os mundos calibrados durante a sessão.</summary>
        public const float PlanetOrbitalMotionScale = PlanetOrbitalPhysicsCatalog.DefaultOrbitalMotionScale;
        private static readonly float[] CosmicPlanetStartAngles =
        {
            0.3500f, 2.7028f, 3.4150f, 3.9471f, 5.2002f, 6.0170f, 0.7400f, 2.3511f, 3.2800f, 4.2900f, 1.3539f,
            1.9382f, 4.7500f, 0.1400f, 0.4900f, 3.9100f, 1.8563f, 0.7842f, 2.7154f, 4.6749f, 2.2751f, 1.9311f, 5.1513f, 5.6723f, 0.0297f, 1.0841f
        };
        public const string PlanetaryMothershipHubId = "hub_planetary_mothership";
        public const string PlanetaryMothershipShipId = "ship_anu_ark_planetary";
        public const string PlanetaryMothershipModelResource = "Models/Ships/Armada/ship_anu_ark_planetary";
        /// <summary>Raio da superficie do casco da Nave-Mae Planetaria (m).</summary>
        public const float PlanetaryMothershipSurfaceRadius = 180.0f;
        /// <summary>Raio de colisao solida nao-letal da Nave-Mae Planetaria (SurfaceRadius 180m + ShipHullRadius 7m = 187m).</summary>
        public const float PlanetaryMothershipCollisionRadius = PlanetaryMothershipSurfaceRadius + SpacePlanetKeepOutRules.ShipHullRadius;
        private const float CosmicHubSemiMajor = 7600f;
        private const float CosmicHubStartAngle = 5.60f;
        private const float PlanetaryMothershipSemiMajor = 2650f;
        private const float PlanetaryMothershipStartAngle = 4.65f;

        public SpaceShipPhysicsState Ship { get; } = new SpaceShipPhysicsState();
        public List<CelestialBodyPhysicsState> Bodies { get; } = new List<CelestialBodyPhysicsState>();
        /// <summary>Cidades Orbitais / Hubs Galácticos (Áurea-Nexo e Nave-Mãe Planetária) navegáveis e acopláveis sem alterar a contagem canônica de 27 Bodies.</summary>
        public List<CelestialBodyPhysicsState> OrbitalHubs { get; } = new List<CelestialBodyPhysicsState>();
        public List<BlackHolePhysicsBody> BlackHoles { get; } = new List<BlackHolePhysicsBody>();
        public List<AsteroidPhysicsBody> Asteroids { get; } = new List<AsteroidPhysicsBody>();
        public List<SpaceCometPhysicsBody> Comets { get; } = new List<SpaceCometPhysicsBody>();
        public CelestialBodyPhysicsState SecretAetherPlanetBody { get; private set; }
        public bool IsSecretAetherPlanetUnlocked { get; private set; }
        public SpaceFlightTelemetry Telemetry { get; private set; }
        public string SelectedTargetBodyId { get; private set; } = PlanetConquestManager.RecommendedFirstBasePlanetId;
        public float SimulationClockSeconds { get; private set; }

        public event Action<CelestialBodyPhysicsState> OnEnteredDockingOrbit;
        public event Action<float> OnCollisionImpact;
        public event Action<SpaceCometCollisionEvent> OnCometCollision;
        public event Action<BlackHoleHorizonCrushEvent> OnBlackHoleHorizonCrush;
        public event Action<CelestialBodyPhysicsState> OnWarpArrived;
        public event Action OnWarpFuelDepleted;
        /// <summary>Disparado quando a Dobra Espacial é encerrada/materializada com a nave dentro do volume de um planeta ou estrela (morte instantânea!).</summary>
        public event Action<CelestialBodyPhysicsState> OnWarpMaterializedInsidePlanet;

        private string _lastDockedBodyId = "";
        private float _collisionImpactEventCooldown;
        private Random _cometSectorRng;

        public SpaceFlightPhysicsWorld(StarGalaxySystem galaxy = null, int asteroidSeed = 7742)
        {
            BuildSolarSystem(galaxy ?? new StarGalaxySystem(asteroidSeed), asteroidSeed);
            SpawnShipNearPlanet(PlanetConquestManager.RecommendedFirstBasePlanetId);
            UpdateTelemetry(0f);
        }

        private void BuildSolarSystem(StarGalaxySystem galaxy, int seed)
        {
            Bodies.Clear();
            BlackHoles.Clear();
            Asteroids.Clear();
            Comets.Clear();

            // 1. Sol Central Gigante (Centro de Massa do Sistema Estelar 16× — Magnetosfera & Gravidade Estelar Massivas!)
            var sunProfile = PlanetOrbitalPhysicsCatalog.GetProfile(
                CentralSunId,
                "Sol Hélios-ANU",
                CelestialGravityClass.SolarStar,
                PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                SunMagneticFieldGauss,
                0);
            float sunSpinDegPerSec = PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(609.12f);
            float sunCloudMult = Math.Max(1.05f, sunProfile.CloudDifferentialMultiplier);
            Bodies.Add(new CelestialBodyPhysicsState
            {
                BodyId = CentralSunId,
                Name = "Sol Hélios-ANU",
                IsStar = true,
                VisualPlanetIndex = 0,
                GravityClass = CelestialGravityClass.SolarStar,
                MassEarthUnits = PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                SurfaceGravityG = 27.9f,
                MagneticFieldGauss = SunMagneticFieldGauss,
                MagnetosphereRadius = SunMagnetosphereRadius,
                MagneticDipoleTiltDeg = 7.25f,
                SurfaceRadius = 64f * SunScale,
                AtmosphereRadius = 86f * SunScale,
                DockingOrbitRadius = 0f,
                GravityWellRadius = 16000f * CosmicSystemGrowth,
                GravitationalParameter = SunGravitationalParam,
                SemiMajorAxis = 0f,
                Eccentricity = 0f,
                InclinationDeg = 0f,
                OrbitalAngleRad = 0f,
                AngularSpeedRadPerSec = 0f,
                MeanAnomalyRad = 0f,
                MeanAnomalyRadDouble = 0.0,
                BulkDensityGPerCm3 = 1.408f,
                RealRadiusEarthUnits = 109.2f,
                EscapeVelocityKmPerSec = sunProfile.EscapeVelocityKmPerSec > 0f ? sunProfile.EscapeVelocityKmPerSec : 617.7f,
                AxialTiltDeg = 7.25f,
                RotationPeriodHours = 609.12f,
                SpinDegPerSec = sunSpinDegPerSec,
                CloudDifferentialMultiplier = sunCloudMult,
                CloudSpinDegPerSec = PlanetOrbitalPhysicsCatalog.ComputeCloudSpinDegPerSec(sunSpinDegPerSec, sunCloudMult),
                IsRetrograde = false,
                Position = CosmicVec3.Zero,
                Velocity = CosmicVec3.Zero
            });

            // 2. Planetas da Campanha (distâncias ampliadas em +1500% = 16× + gravidades e campos magnéticos variados por massa!)
            int count = galaxy?.Planets != null ? galaxy.Planets.Count : 0;
            for (int i = 0; i < count; i++)
            {
                var p = galaxy.Planets[i];
                if (p == null || string.Equals(p.PlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                float semiMajor = (58f + i * 26f) * CosmicDistanceScaleMultiplier + CosmicOrbitInnerOffset;
                float ecc = 0.02f + (i % 4) * 0.025f;
                float incDeg = ((i % 2 == 0) ? 1f : -1f) * (2.5f + (i % 5) * 2.4f);
                float initialAngle = i < CosmicPlanetStartAngles.Length ? CosmicPlanetStartAngles[i] : (i * 1.18f) + 0.35f;

                float surfaceR = p.Rarity == PlanetRarity.Legendary ? 9.5f
                               : p.Rarity == PlanetRarity.Rare ? 8.2f
                               : 7.0f;

                var body = new CelestialBodyPhysicsState
                {
                    BodyId = p.PlanetId,
                    Name = p.Name,
                    IsStar = false,
                    VisualPlanetIndex = i + 1,
                    SurfaceRadius = surfaceR,
                    AtmosphereRadius = surfaceR + 3.2f,
                    DockingOrbitRadius = surfaceR + 18.0f,
                    SemiMajorAxis = semiMajor,
                    Eccentricity = ecc,
                    InclinationDeg = incDeg
                };
                ApplyPlanetaryGravityAndMagnetosphereProfile(body, p.Rarity, i);
                body.AngularSpeedRadPerSec = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                    SunGravitationalParam,
                    semiMajor,
                    body.MassEarthUnits,
                    PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                    PlanetOrbitalMotionScale);
                double nu0 = PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(
                    (double)initialAngle - ((double)body.LongitudeOfAscendingNodeDeg + (double)body.ArgumentOfPeriapsisDeg) * (Math.PI / 180.0));
                SetBodyMeanAnomaly(body, PlanetOrbitalPhysicsCatalog.TrueToMeanAnomaly(nu0, body.Eccentricity));
                ApplyCosmicPlanetScale(body);
                EvaluateKeplerPositionAndVelocity(body);
                Bodies.Add(body);
            }

            // 2b. Planetas Extras do Cosmos (15 mundos variados de anões leves até gigantes gasosos como Júpiter Titã 318 M⊕!)
            var extraPlanets = new (string Id, string Name, int VisualIdx, float Radius, float MassEarth, float SurfaceG, float MagGauss, CelestialGravityClass GClass)[]
            {
                ("cosmos_planet_12", "Vespera Prime",      12, 7.6f,   1.25f, 1.08f,   1.20f, CelestialGravityClass.Terrestrial),
                ("cosmos_planet_13", "Kaelor Abissal",     13, 8.4f,  26.00f, 3.15f,  31.00f, CelestialGravityClass.IceGiant),
                ("cosmos_planet_14", "Orbe de Obsidiana",  14, 7.2f,   6.80f, 2.25f,   8.90f, CelestialGravityClass.SuperEarth),
                ("cosmos_planet_15", "Zefíria IV",         15, 8.0f,   5.80f, 2.12f,   7.40f, CelestialGravityClass.SuperEarth),
                ("cosmos_planet_16", "Cinturão de Ágata",  16, 7.5f,   0.45f, 0.48f,   0.22f, CelestialGravityClass.LowMassDwarf),
                ("cosmos_planet_17", "Nébula Draconis",    17, 9.2f,  96.00f, 4.25f,  78.00f, CelestialGravityClass.GasGiant),
                ("cosmos_planet_18", "Tálassa Gelada",     18, 8.6f,  18.50f, 2.85f,  22.00f, CelestialGravityClass.IceGiant),
                ("cosmos_planet_19", "Forja de Éter",      19, 7.8f,   7.50f, 2.35f,  10.40f, CelestialGravityClass.SuperEarth),
                ("cosmos_planet_20", "Santuário de Jade",  20, 8.3f,   1.90f, 1.35f,   2.10f, CelestialGravityClass.Terrestrial),
                ("cosmos_planet_21", "Escarpa Carmesim",   21, 7.4f,   0.68f, 0.68f,   0.42f, CelestialGravityClass.LowMassDwarf),
                ("cosmos_planet_22", "Aurelia Nova",       22, 8.8f,  32.00f, 3.40f,  38.50f, CelestialGravityClass.IceGiant),
                ("cosmos_planet_23", "Bastião de Quartzo", 23, 7.9f,   4.20f, 1.82f,   4.90f, CelestialGravityClass.SuperEarth),
                ("cosmos_planet_24", "Horizonte Cinza",    24, 9.0f, 118.00f, 4.55f,  92.00f, CelestialGravityClass.GasGiant),
                ("cosmos_planet_25", "Trono das Estrelas", 25, 9.6f, 154.00f, 4.95f, 118.00f, CelestialGravityClass.GasGiant),
                ("cosmos_planet_jupiter", "Júpiter Titã",  26, 13.5f, 318.00f, 5.85f, 185.00f, CelestialGravityClass.TitanicGasGiant)
            };
            var cosmosRng = new Random(seed ^ 0x3C7E9);
            for (int j = 0; j < extraPlanets.Length; j++)
            {
                var ep = extraPlanets[j];
                // Espalha em todas as direções do cosmos gigante (órbitas intermediárias e exteriores, +Y e -Y 3D)
                float semiMajor = (95f + j * 42f + (float)(cosmosRng.NextDouble() * 18.0)) * CosmicDistanceScaleMultiplier + CosmicOrbitInnerOffset;
                float ecc = 0.03f + (j % 4) * 0.02f;
                float incDeg = ((j % 2 == 0) ? 1f : -1f) * (5f + (j % 6) * 3.0f);
                float rawAngle = (float)(cosmosRng.NextDouble() * Math.PI * 2.0);
                int angleIdx = 11 + j;
                float initialAngle = angleIdx < CosmicPlanetStartAngles.Length ? CosmicPlanetStartAngles[angleIdx] : rawAngle;
                var profile = PlanetOrbitalPhysicsCatalog.GetProfile(
                    ep.Id,
                    ep.Name,
                    ep.GClass,
                    ep.MassEarth,
                    ep.MagGauss,
                    angleIdx);

                var body = new CelestialBodyPhysicsState
                {
                    BodyId = ep.Id,
                    Name = ep.Name,
                    IsStar = false,
                    VisualPlanetIndex = ep.VisualIdx,
                    SurfaceRadius = ep.Radius,
                    AtmosphereRadius = ep.Radius + 3.5f,
                    DockingOrbitRadius = ep.Radius + 19.0f,
                    SemiMajorAxis = semiMajor,
                    Eccentricity = ecc,
                    InclinationDeg = incDeg
                };
                AssignBodyMassGravityAndMagnetosphere(
                    body,
                    profile.MassEarthUnits,
                    profile.RealSurfaceGravityG,
                    profile.MagneticFieldGauss,
                    profile.GravityClass,
                    profile.MagneticDipoleTiltDeg);
                ApplyOrbitalAndPhysicalProfile(body, profile);
                body.AngularSpeedRadPerSec = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                    SunGravitationalParam,
                    semiMajor,
                    body.MassEarthUnits,
                    PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                    PlanetOrbitalMotionScale);
                double nu0 = PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(
                    (double)initialAngle - ((double)body.LongitudeOfAscendingNodeDeg + (double)body.ArgumentOfPeriapsisDeg) * (Math.PI / 180.0));
                SetBodyMeanAnomaly(body, PlanetOrbitalPhysicsCatalog.TrueToMeanAnomaly(nu0, body.Eccentricity));
                ApplyCosmicPlanetScale(body);
                EvaluateKeplerPositionAndVelocity(body);
                Bodies.Add(body);
            }

            // 3. Cinturão de Asteroides Físicos (ancorado além do apoastro do planeta mais externo)
            // Agrupado deterministicamente em 6 bolsões densos + 12 rochas conectoras para evitar espalhamento uniforme vazio,
            // mantendo exatamente 84 asteroides, folga orbital segura (>= outerPlanetR + 3500m) e 3ª Lei de Kepler exata.
            var rng = new Random(seed ^ 0x5A3F1);
            const int asteroidCount = 84;
            const int clusterCount = 6;
            const int clusteredPerPocket = 12; // 6 * 12 = 72 em bolsões densos + 12 rochas de transição ao longo do anel
            float outerPlanetR = 0f;
            for (int bi = 0; bi < Bodies.Count; bi++)
            {
                var bp = Bodies[bi];
                outerPlanetR = Math.Max(outerPlanetR, bp.Position.Magnitude);
                if (!bp.IsStar && bp.SemiMajorAxis > 0f)
                    outerPlanetR = Math.Max(outerPlanetR, bp.SemiMajorAxis * (1f + bp.Eccentricity));
            }
            float beltInnerR = outerPlanetR + 3500f;
            float beltWidthR = 2500f;
            float beltMaxY = 96.0f * CosmicSystemGrowth;

            var clusterRadii = new float[clusterCount];
            var clusterAngles = new float[clusterCount];
            var clusterY = new float[clusterCount];
            float sectorStep = (float)(Math.PI * 2.0 / clusterCount);
            for (int c = 0; c < clusterCount; c++)
            {
                clusterRadii[c] = beltInnerR + 340f + (float)rng.NextDouble() * (beltWidthR - 680f);
                clusterAngles[c] = c * sectorStep + (float)((rng.NextDouble() * 2.0 - 1.0) * 0.28);
                clusterY[c] = (float)((rng.NextDouble() * 2.0 - 1.0) * 52.0) * CosmicSystemGrowth;
            }

            for (int i = 0; i < asteroidCount; i++)
            {
                float r;
                float ang;
                float yOff;
                if (i < clusterCount * clusteredPerPocket)
                {
                    int c = i % clusterCount;
                    // Distribuição concentrada (média de 2 uniformes) criando núcleos densos naturais sem colisão inicial exata
                    float radialJitter = (float)(rng.NextDouble() + rng.NextDouble() - 1.0) * 420f;
                    float angleJitter = (float)(rng.NextDouble() + rng.NextDouble() - 1.0) * 0.088f;
                    float yJitter = (float)(rng.NextDouble() + rng.NextDouble() - 1.0) * 42.0f * CosmicSystemGrowth;
                    r = Math.Max(beltInnerR, Math.Min(beltInnerR + beltWidthR, clusterRadii[c] + radialJitter));
                    ang = clusterAngles[c] + angleJitter;
                    yOff = Math.Max(-beltMaxY, Math.Min(beltMaxY, clusterY[c] + yJitter));
                }
                else
                {
                    int shepherdIdx = i - clusterCount * clusteredPerPocket;
                    r = beltInnerR + (float)rng.NextDouble() * beltWidthR;
                    ang = ((shepherdIdx + 0.5f) / (asteroidCount - clusterCount * clusteredPerPocket)) * (float)(Math.PI * 2.0)
                        + (float)((rng.NextDouble() * 2.0 - 1.0) * 0.18);
                    yOff = (float)((rng.NextDouble() * 2.0 - 1.0) * 96.0) * CosmicSystemGrowth;
                }

                float rad = (1.6f + (float)rng.NextDouble() * 3.4f) * 4f; // t689u: rochas 4x maiores p/ o cinturão ficar denso no mapa 5x
                float omega = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                    SunGravitationalParam,
                    r,
                    0f,
                    PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                    PlanetOrbitalMotionScale);
                var ast = new AsteroidPhysicsBody
                {
                    AsteroidId = i + 1,
                    Radius = rad,
                    Mass = rad * rad * rad * 1.8f,
                    OrbitRadius = r,
                    OrbitAngleRad = ang,
                    OrbitAngularSpeed = omega,
                    OrbitYOffset = yOff
                };
                UpdateAsteroidKinematics(ast);
                Asteroids.Add(ast);
            }

            // 4. Cometas Cósmicos de Pedra Preta Vulcânica (24 cometas voando pelo universo 16×)
            BuildCosmicCometsPhysics(seed);

            // 5. Buracos Negros AAA (4 Singularidades Cósmicas com Gravidade & Campo Magnético Extremos — Fuga apenas via Dobra [TAB]!)
            BuildCosmicBlackHoles();

            // 6. Planeta Confederado Galáctico (Áurea-Nexo — Capital Ecumenópole em escala planetária real, sem alterar Bodies.Count == 27)
            OrbitalHubs.Clear();
            float aureaSemiMajor = CosmicHubSemiMajor; // posição calibrada (>= 300 m além de qualquer anel de acoplagem)
            float confBaseR = PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetBaseRadius; // 10.4f -> 873.6 m (Super-Terra Ecumenópole!)
            var aureaProfile = PlanetOrbitalPhysicsCatalog.GetProfile(
                PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId,
                PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetNamePt,
                CelestialGravityClass.SuperEarth,
                2.85f,
                3.40f,
                27);
            var aureaHub = new CelestialBodyPhysicsState
            {
                BodyId = PlanetDiscover.Core.World.AureaNexoWorldData.HubBodyId,
                Name = PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetNamePt,
                IsStar = false,
                VisualPlanetIndex = 27,
                SurfaceRadius = confBaseR,
                AtmosphereRadius = confBaseR + 3.6f,
                DockingOrbitRadius = confBaseR + 19.0f,
                SemiMajorAxis = aureaSemiMajor,
                Eccentricity = 0.014f,
                InclinationDeg = 1.6f
            };
            AssignBodyMassGravityAndMagnetosphere(
                aureaHub,
                aureaProfile.MassEarthUnits,
                aureaProfile.RealSurfaceGravityG,
                aureaProfile.MagneticFieldGauss,
                aureaProfile.GravityClass,
                aureaProfile.MagneticDipoleTiltDeg);
            ApplyOrbitalAndPhysicalProfile(aureaHub, aureaProfile);
            aureaHub.AngularSpeedRadPerSec = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                SunGravitationalParam,
                aureaSemiMajor,
                aureaHub.MassEarthUnits,
                PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                PlanetOrbitalMotionScale);
            double aureaNu0 = PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(
                (double)CosmicHubStartAngle - ((double)aureaHub.LongitudeOfAscendingNodeDeg + (double)aureaHub.ArgumentOfPeriapsisDeg) * (Math.PI / 180.0));
            SetBodyMeanAnomaly(aureaHub, PlanetOrbitalPhysicsCatalog.TrueToMeanAnomaly(aureaNu0, aureaHub.Eccentricity));
            ApplyCosmicPlanetScale(aureaHub);
            EvaluateKeplerPositionAndVelocity(aureaHub);
            OrbitalHubs.Add(aureaHub);

            // Base Central Móvel Colossal: Nave-Mãe Planetária seguindo a mesma 3ª Lei de Kepler unificada
            var mothershipProfile = PlanetOrbitalPhysicsCatalog.GetProfile(
                PlanetaryMothershipHubId,
                "Nave-Mãe Planetária (Base Central)",
                CelestialGravityClass.Terrestrial,
                0.45f,
                0.65f,
                28);
            var mothershipHub = new CelestialBodyPhysicsState
            {
                BodyId = PlanetaryMothershipHubId,
                Name = "Nave-Mãe Planetária (Base Central)",
                IsStar = false,
                VisualPlanetIndex = 0,
                GravityClass = mothershipProfile.GravityClass,
                MassEarthUnits = mothershipProfile.MassEarthUnits,
                SurfaceGravityG = mothershipProfile.RealSurfaceGravityG,
                MagneticFieldGauss = mothershipProfile.MagneticFieldGauss,
                MagneticDipoleTiltDeg = mothershipProfile.MagneticDipoleTiltDeg,
                MagnetosphereRadius = 260f,
                SurfaceRadius = PlanetaryMothershipSurfaceRadius,
                AtmosphereRadius = 205.0f,
                DockingOrbitRadius = 310.0f,
                GravityWellRadius = 460.0f,
                GravitationalParameter = 140f,
                SemiMajorAxis = PlanetaryMothershipSemiMajor,
                Eccentricity = 0.035f,
                InclinationDeg = -2.2f
            };
            ApplyOrbitalAndPhysicalProfile(mothershipHub, mothershipProfile);
            mothershipHub.AngularSpeedRadPerSec = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                SunGravitationalParam,
                PlanetaryMothershipSemiMajor,
                mothershipHub.MassEarthUnits,
                PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                PlanetOrbitalMotionScale);
            double mothershipNu0 = PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(
                (double)PlanetaryMothershipStartAngle - ((double)mothershipHub.LongitudeOfAscendingNodeDeg + (double)mothershipHub.ArgumentOfPeriapsisDeg) * (Math.PI / 180.0));
            SetBodyMeanAnomaly(mothershipHub, PlanetOrbitalPhysicsCatalog.TrueToMeanAnomaly(mothershipNu0, mothershipHub.Eccentricity));
            EvaluateKeplerPositionAndVelocity(mothershipHub);
            OrbitalHubs.Add(mothershipHub);
            SecretAetherPlanetBody = null;
            IsSecretAetherPlanetUnlocked = false;
        }

        /// <summary>
        /// Registra ou remove dinamicamente o Planeta Secreto (<c>planet_secret_aether</c> — Santuário do Éter)
        /// na física orbital sem alterar a contagem canônica de 27 corpos em mundos novos bloqueados.
        /// Órbita verificada livre de colisões (&gt; 1.5 km de folga, &lt; 20 km de raio máximo).
        /// </summary>
        public CelestialBodyPhysicsState EnsureSecretPlanetAetherRegistered(bool unlocked = true)
        {
            if (!unlocked)
            {
                IsSecretAetherPlanetUnlocked = false;
                for (int i = Bodies.Count - 1; i >= 0; i--)
                {
                    if (Bodies[i] != null && string.Equals(Bodies[i].BodyId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
                        Bodies.RemoveAt(i);
                }
                SecretAetherPlanetBody = null;
                return null;
            }

            var existing = GetBody(SecretPlanetBiomeRegistry.SecretPlanetId);
            if (existing != null)
            {
                SecretAetherPlanetBody = existing;
                IsSecretAetherPlanetUnlocked = true;
                return existing;
            }

            const float secretSemiMajor = 14800f;
            const float secretBaseRadius = 9.5f;
            const float secretInitialAngle = 3.3161f;
            var secretProfile = PlanetOrbitalPhysicsCatalog.GetProfile(
                SecretPlanetBiomeRegistry.SecretPlanetId,
                SecretPlanetBiomeRegistry.SecretPlanetDisplayName,
                CelestialGravityClass.SuperEarth,
                6.40f,
                14.5f,
                29);
            var body = new CelestialBodyPhysicsState
            {
                BodyId = SecretPlanetBiomeRegistry.SecretPlanetId,
                Name = SecretPlanetBiomeRegistry.SecretPlanetDisplayName,
                IsStar = false,
                VisualPlanetIndex = 28,
                SurfaceRadius = secretBaseRadius,
                AtmosphereRadius = secretBaseRadius + 3.5f,
                DockingOrbitRadius = secretBaseRadius + 19.0f,
                SemiMajorAxis = secretSemiMajor,
                Eccentricity = 0.02f,
                InclinationDeg = 7.5f,
                MeanAnomalyRad = secretInitialAngle,
                MeanAnomalyRadDouble = secretInitialAngle,
                OrbitalAngleRad = secretInitialAngle
            };
            AssignBodyMassGravityAndMagnetosphere(
                body,
                secretProfile.MassEarthUnits,
                secretProfile.RealSurfaceGravityG,
                secretProfile.MagneticFieldGauss,
                secretProfile.GravityClass,
                secretProfile.MagneticDipoleTiltDeg);
            ApplyOrbitalAndPhysicalProfile(body, secretProfile);
            body.AngularSpeedRadPerSec = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                SunGravitationalParam,
                secretSemiMajor,
                body.MassEarthUnits,
                PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                PlanetOrbitalMotionScale);
            ApplyCosmicPlanetScale(body);
            EvaluateKeplerPositionAndVelocity(body);
            Bodies.Add(body);
            SecretAetherPlanetBody = body;
            IsSecretAetherPlanetUnlocked = true;
            return body;
        }

        public CelestialBodyPhysicsState GetBody(string bodyId)
        {
            if (string.IsNullOrWhiteSpace(bodyId)) return null;
            for (int i = 0; i < Bodies.Count; i++)
            {
                if (string.Equals(Bodies[i].BodyId, bodyId, StringComparison.OrdinalIgnoreCase))
                    return Bodies[i];
            }
            for (int i = 0; i < OrbitalHubs.Count; i++)
            {
                if (string.Equals(OrbitalHubs[i].BodyId, bodyId, StringComparison.OrdinalIgnoreCase))
                    return OrbitalHubs[i];
            }
            return null;
        }

        public BlackHolePhysicsBody GetBlackHole(string bodyId)
        {
            if (string.IsNullOrWhiteSpace(bodyId)) return null;
            for (int i = 0; i < BlackHoles.Count; i++)
            {
                if (string.Equals(BlackHoles[i].BodyId, bodyId, StringComparison.OrdinalIgnoreCase))
                    return BlackHoles[i];
            }
            return null;
        }

        public BlackHolePhysicsBody FindNearestBlackHole(CosmicVec3 pos, out float closestDist)
        {
            BlackHolePhysicsBody best = null;
            closestDist = float.MaxValue;
            for (int i = 0; i < BlackHoles.Count; i++)
            {
                var bh = BlackHoles[i];
                if (bh == null) continue;
                float d = CosmicVec3.Distance(pos, bh.Position);
                if (d < closestDist)
                {
                    closestDist = d;
                    best = bh;
                }
            }
            return best;
        }

        public void SelectTargetBody(string bodyId)
        {
            var body = GetBody(bodyId);
            if (body != null && !body.IsStar)
                SelectedTargetBodyId = body.BodyId;
        }

        public void SpawnShipNearPlanet(string planetId)
        {
            var body = GetBody(planetId) ?? (Bodies.Count > 1 ? Bodies[1] : null);
            if (body == null)
            {
                Ship.Position = new CosmicVec3(50f, 5f, 0f);
                Ship.Velocity = CosmicVec3.Zero;
                Ship.Orientation = CosmicQuat.Identity;
                return;
            }

            CosmicVec3 radialOut = body.Position.SqrMagnitude > 0.01f
                ? body.Position.Normalized
                : new CosmicVec3(1f, 0f, 0f);
            float spawnOffset = body.DockingOrbitRadius + 8f;
            Ship.Position = body.Position + radialOut * spawnOffset + new CosmicVec3(0f, 3.5f, 0f);
            // Inicia em velocidade compatível com a órbita do planeta para entrada estável
            Ship.Velocity = body.Velocity;
            Ship.LocalAngularVelocity = CosmicVec3.Zero;
            CosmicVec3 lookAt = (body.Position - Ship.Position).Normalized;
            Ship.Orientation = CosmicQuat.LookRotation(lookAt, new CosmicVec3(0f, 1f, 0f));
            Ship.WarpActive = false;
            Ship.WarpMode = SpaceWarpMode.None;
            Ship.WarpTargetBodyId = "";
            Ship.WarpElapsedSeconds = 0f;
            Ship.WarpEngageGraceTimer = 0f;
            Ship.WarpTurnBendX = 0f;
            Ship.WarpTurnBendY = 0f;
            Ship.OrbitMatchActive = false;
            SelectedTargetBodyId = body.BodyId;
            EnsureCometSpawnSafety(Ship.Position);
        }

        public void ToggleFlightAssist()
        {
            Ship.FlightAssistEnabled = !Ship.FlightAssistEnabled;
        }

        public void RefillWarpFuel(float amount = float.MaxValue)
        {
            float cap = Math.Max(1f, Ship.MaxWarpFuel);
            if (amount >= cap)
                Ship.WarpFuel = cap;
            else
                Ship.WarpFuel = Math.Max(0f, Math.Min(cap, Ship.WarpFuel + Math.Max(0f, amount)));
        }

        /// <summary>
        /// Sincroniza diretamente a configuração do Reator/Motor da Nave-Mãe com a física 3D.
        /// Preserva comportamento padrão (1.0×) quando o motor está em modo Balanced (4/4/4, Nv.1/Nv.1).
        /// </summary>
        public void ApplyEngineConfig(MotherShipEngineConfigState config, float baseMaxWarpFuel = MothershipLoadoutSystem.BaseMaxWarpFuel)
        {
            var mods = MotherShipEngineControlSystem.ComputeFlightModifiers(config);
            Ship.EngineThrustMultiplier = mods.ThrustMultiplier;
            Ship.EngineBoostMultiplier = mods.BoostMultiplier;
            Ship.EngineWarpSpeedMultiplier = mods.WarpSpeedMultiplier;
            Ship.EngineWarpFuelBurnMultiplier = mods.WarpFuelBurnMultiplier;
            Ship.EngineWarpFuelRegenMultiplier = mods.WarpFuelRegenMultiplier;
            Ship.EngineMaxWarpFuelBonus = mods.MaxWarpFuelBonus;

            float safeBase = Math.Max(40f, baseMaxWarpFuel > 1f ? baseMaxWarpFuel : MothershipLoadoutSystem.BaseMaxWarpFuel);
            float prevCap = Math.Max(1f, Ship.MaxWarpFuel);
            float targetCap = safeBase + mods.MaxWarpFuelBonus;
            Ship.MaxWarpFuel = targetCap;
            if (Ship.WarpFuel > targetCap)
                Ship.WarpFuel = targetCap;
            else if (Ship.WarpFuel >= prevCap - 0.01f)
                Ship.WarpFuel = targetCap;
        }

        public bool HasEnoughWarpFuelToEngage => Ship.WarpFuel >= Ship.WarpFuelMinToEngage;

        public float ComputeCurrentWarpFuelBurnRate()
        {
            if (!Ship.WarpActive) return 0f;
            float baseScale = Math.Max(120f, Ship.MaxWarpSpeed * Math.Max(0.5f, Ship.EngineWarpSpeedMultiplier));
            float speedRatio = Math.Max(0f, Ship.Velocity.Magnitude / baseScale);
            float rawBurn = Math.Max(0.5f, Ship.WarpFuelBurnBasePerSec + (float)Math.Log(1.0 + speedRatio * 2.5) * Ship.WarpFuelBurnSpeedScale * 2.4f);
            float engineBurn = float.IsNaN(Ship.EngineWarpFuelBurnMultiplier) || Ship.EngineWarpFuelBurnMultiplier <= 0f
                ? 1.0f
                : Math.Max(0.25f, Ship.EngineWarpFuelBurnMultiplier);
            return Math.Max(0.25f, rawBurn * engineBurn);
        }

        public bool TryEngageWarpToTarget(out string message)
        {
            if (!HasEnoughWarpFuelToEngage)
            {
                message = $"Combustível de Dobra insuficiente ({Ship.WarpFuel:0}/{Ship.MaxWarpFuel:0} · mínimo {Ship.WarpFuelMinToEngage:0}). Aguarde recarga dos coletores quânticos!";
                return false;
            }
            var target = GetBody(SelectedTargetBodyId);
            if (target == null || target.IsStar)
            {
                message = "Selecione um planeta no radar antes de acionar a Dobra Quântica.";
                return false;
            }
            float dist = CosmicVec3.Distance(Ship.Position, target.Position);
            if (dist <= target.DockingOrbitRadius * 1.25f)
            {
                message = $"Você já está na órbita de {target.Name}!";
                return false;
            }
            CosmicVec3 heading = (target.Position - Ship.Position).Normalized;
            Ship.WarpActive = true;
            Ship.WarpMode = SpaceWarpMode.ToPlanet;
            Ship.WarpTargetBodyId = target.BodyId;
            Ship.WarpHeadingWorld = heading.SqrMagnitude > 0.001f ? heading : Ship.Orientation.Forward;
            Ship.WarpElapsedSeconds = 0f;
            Ship.WarpEngageGraceTimer = 0.38f;
            Ship.WarpTurnBendX = 0f;
            Ship.WarpTurnBendY = 0f;
            Ship.WarpSpeedPeakReached = Ship.Velocity.Magnitude;
            Ship.OrbitMatchActive = false;
            Ship.OrbitMatchBodyId = "";
            message = $"Buraco de Minhoca aberto rumo a {target.Name} ({dist:0} m · Comb. {Ship.WarpFuel:0}/{Ship.MaxWarpFuel:0})!";
            return true;
        }

        /// <summary>
        /// Engaja a Dobra Quântica até a borda segura de observação de um Buraco Negro AAA
        /// (fora da Zona Sem Retorno para admirar a singularidade ou mergulhar nela por conta e risco!).
        /// </summary>
        public bool TryEngageWarpToBlackHoleRim(string blackHoleId, out string message)
        {
            if (!HasEnoughWarpFuelToEngage)
            {
                message = $"Combustível de Dobra insuficiente ({Ship.WarpFuel:0}/{Ship.MaxWarpFuel:0} · mínimo {Ship.WarpFuelMinToEngage:0}).";
                return false;
            }

            var bh = GetBlackHole(blackHoleId);
            if (bh == null)
            {
                message = "Singularidade não localizada no Radar Estelar.";
                return false;
            }

            float safeRim = bh.NoEscapeCaptureRadius + 240f;
            float dist = CosmicVec3.Distance(Ship.Position, bh.Position);
            if (dist <= safeRim * 1.08f && dist >= bh.NoEscapeCaptureRadius * 0.95f)
            {
                message = $"Nave-Mãe já está na borda de observação de {bh.Name}.";
                return false;
            }

            CosmicVec3 heading = (bh.Position - Ship.Position).Normalized;
            Ship.WarpActive = true;
            Ship.WarpMode = SpaceWarpMode.ToBlackHoleRim;
            Ship.WarpTargetBodyId = bh.BodyId;
            Ship.WarpHeadingWorld = heading.SqrMagnitude > 0.001f ? heading : Ship.Orientation.Forward;
            Ship.WarpElapsedSeconds = 0f;
            Ship.WarpEngageGraceTimer = 0.40f;
            Ship.WarpTurnBendX = 0f;
            Ship.WarpTurnBendY = 0f;
            Ship.WarpSpeedPeakReached = Ship.Velocity.Magnitude;
            Ship.OrbitMatchActive = false;
            Ship.OrbitMatchBodyId = "";
            message = $"Dobra Quântica rumo à borda de observação de {bh.Name} (PERIGO EXTREMO · {dist:0} m)!";
            return true;
        }

        /// <summary>
        /// Engaja a Dobra Quântica diretamente de volta ao Planeta Base (acionado ao pressionar [TAB] sem direcionar a nave).
        /// </summary>
        public bool TryEngageWarpToBasePlanet(out string message, string basePlanetId = null)
        {
            string resolvedId = !string.IsNullOrEmpty(basePlanetId) && GetBody(basePlanetId) != null
                ? basePlanetId
                : PlanetConquestManager.RecommendedFirstBasePlanetId;

            var baseBody = GetBody(resolvedId);
            if (baseBody == null || baseBody.IsStar)
            {
                message = "Planeta Base indisponível para Dobra Quântica.";
                return false;
            }

            SelectedTargetBodyId = baseBody.BodyId;
            if (!TryEngageWarpToTarget(out message))
                return false;

            float dist = CosmicVec3.Distance(Ship.Position, baseBody.Position);
            message = $"Buraco de Minhoca aberto rumo ao Planeta Base ({baseBody.Name} · {dist:0} m · Comb. {Ship.WarpFuel:0}/{Ship.MaxWarpFuel:0})!";
            return true;
        }

        /// <summary>
        /// Engaja a Dobra Direcional de Buraco de Minhoca na direção exata pressionada pelo jogador
        /// (ex.: segurando W / A / S / D / Espaço / Ctrl + TAB), acelerando sem teto até o piloto sair ou acabar o Combustível de Dobra.
        /// Se a nave estiver presa dentro de um Buraco Negro, garante vetor de fuga para fora do Horizonte de Eventos!
        /// </summary>
        public bool TryEngageDirectionalWarp(CosmicVec3 worldDirection, out string message)
        {
            if (!HasEnoughWarpFuelToEngage)
            {
                message = $"Combustível de Dobra insuficiente ({Ship.WarpFuel:0}/{Ship.MaxWarpFuel:0} · mínimo {Ship.WarpFuelMinToEngage:0}). Aguarde recarga dos coletores quânticos!";
                return false;
            }

            CosmicVec3 dir = worldDirection.SqrMagnitude > 0.0001f
                ? worldDirection.Normalized
                : Ship.Orientation.Forward;
            if (dir.SqrMagnitude < 0.0001f)
                dir = new CosmicVec3(0f, 0f, 1f);

            // Se preso na Zona Sem Retorno de um Buraco Negro, direciona o túnel de dobra para romper o poço gravitacional para fora!
            var nearBh = FindNearestBlackHole(Ship.Position, out float bhDist);
            bool escapingBlackHole = nearBh != null && bhDist <= nearBh.NoEscapeCaptureRadius;
            if (escapingBlackHole)
            {
                CosmicVec3 outFromBh = (Ship.Position - nearBh.Position).Normalized;
                if (outFromBh.SqrMagnitude < 0.0001f) outFromBh = new CosmicVec3(0f, 1f, 0f);
                if (CosmicQuat.Dot(dir, outFromBh) < 0.35f)
                    dir = (dir + outFromBh * 1.45f).Normalized;
            }

            Ship.WarpActive = true;
            Ship.WarpMode = SpaceWarpMode.Directional;
            Ship.WarpTargetBodyId = "";
            Ship.WarpHeadingWorld = dir;
            Ship.WarpElapsedSeconds = 0f;
            Ship.WarpEngageGraceTimer = escapingBlackHole ? 0.52f : 0.38f;
            Ship.WarpTurnBendX = 0f;
            Ship.WarpTurnBendY = 0f;
            Ship.OrbitMatchActive = false;
            Ship.OrbitMatchBodyId = "";
            Ship.LocalAngularVelocity = CosmicVec3.Zero;

            // Impulso imediato de entrada no horizonte de eventos (cresce ao infinito sem teto enquanto houver combustível!)
            float launchSpeed = Math.Max(Ship.Velocity.Magnitude, escapingBlackHole ? 340f : 180f);
            Ship.Velocity = dir * launchSpeed;
            Ship.WarpSpeedPeakReached = launchSpeed;

            message = escapingBlackHole
                ? $"DOBRA DE EMERGÊNCIA! Rompendo o poço gravitacional de {nearBh.Name}!"
                : $"Buraco de Minhoca engajado (velocidade ∞ · Comb. {Ship.WarpFuel:0}/{Ship.MaxWarpFuel:0} · [TAB] ou [X] sair)";
            return true;
        }

        private static bool IsSolidPlanetaryHub(CelestialBodyPhysicsState hub)
        {
            return hub != null
                && !string.Equals(hub.BodyId, PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Retorna true se <paramref name="worldPos"/> estiver dentro do volume sólido de qualquer planeta ou estrela.
        /// Durante a Dobra Espacial a nave atravessa planetas sem bloqueio, mas rematerializar dentro de um corpo celeste é morte instantânea.
        /// </summary>
        public bool TryFindBodyContainingPoint(CosmicVec3 worldPos, out CelestialBodyPhysicsState containingBody)
        {
            containingBody = null;
            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                if (b == null) continue;
                float lethalRadius = b.SurfaceRadius + SpacePlanetKeepOutRules.ShipHullRadius;
                if (CosmicVec3.Distance(worldPos, b.Position) <= lethalRadius)
                {
                    containingBody = b;
                    return true;
                }
            }
            for (int i = 0; i < OrbitalHubs.Count; i++)
            {
                var h = OrbitalHubs[i];
                if (!IsSolidPlanetaryHub(h)) continue;
                float lethalRadius = h.SurfaceRadius + SpacePlanetKeepOutRules.ShipHullRadius;
                if (CosmicVec3.Distance(worldPos, h.Position) <= lethalRadius)
                {
                    containingBody = h;
                    return true;
                }
            }
            return false;
        }

        public void DisengageWarp(bool checkMaterializationHazard = true)
        {
            bool wasWarpActive = Ship.WarpActive;
            bool wasDirectional = Ship.WarpMode == SpaceWarpMode.Directional;
            Ship.WarpActive = false;
            Ship.WarpMode = SpaceWarpMode.None;
            Ship.WarpTargetBodyId = "";
            Ship.WarpElapsedSeconds = 0f;
            Ship.WarpEngageGraceTimer = 0f;
            Ship.WarpTurnBendX = 0f;
            Ship.WarpTurnBendY = 0f;
            Ship.CurrentWarpFuelBurnPerSec = 0f;
            if (wasDirectional)
            {
                float exitCap = Math.Max(Ship.MaxNormalSpeed, 240f) * 1.05f;
                if (Ship.Velocity.Magnitude > exitCap)
                    Ship.Velocity = Ship.Velocity.Normalized * exitCap;
            }

            if (wasWarpActive && checkMaterializationHazard && TryFindBodyContainingPoint(Ship.Position, out var fatalBody))
            {
                _materializedFatallyThisSubstep = true;
                Ship.OrbitMatchActive = false;
                Ship.OrbitMatchBodyId = "";
                Ship.Velocity = CosmicVec3.Zero;
                Ship.LocalAngularVelocity = CosmicVec3.Zero;
                OnWarpMaterializedInsidePlanet?.Invoke(fatalBody);
            }
            else if (wasWarpActive)
            {
                PushOutsidePlanetaryMothershipIfInside();
            }
        }

        private void PushOutsidePlanetaryMothershipIfInside()
        {
            for (int i = 0; i < OrbitalHubs.Count; i++)
            {
                var h = OrbitalHubs[i];
                if (h == null || !string.Equals(h.BodyId, PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase)) continue;
                CosmicVec3 offset = Ship.Position - h.Position;
                float dist = offset.Magnitude;
                if (dist >= PlanetaryMothershipCollisionRadius) return;

                CosmicVec3 normal;
                if (dist > 0.001f)
                {
                    normal = offset * (1f / dist);
                }
                else
                {
                    CosmicVec3 back = Ship.Orientation.Forward * -1f;
                    normal = back.SqrMagnitude > 0.001f ? back.Normalized : new CosmicVec3(0f, 1f, 0f);
                }
                Ship.Position = h.Position + normal * (PlanetaryMothershipCollisionRadius + 0.05f);
                return;
            }
        }

        private bool _materializedFatallyThisSubstep;

        public bool ToggleOrbitMatch(out string message)
        {
            if (Ship.OrbitMatchActive)
            {
                Ship.OrbitMatchActive = false;
                Ship.OrbitMatchBodyId = "";
                message = "Sincronia Orbital desligada — controle manual total.";
                return true;
            }

            var dom = FindDominantPlanet(Ship.Position, out float dist);
            if (dom == null || dist > dom.GravityWellRadius)
            {
                message = "Aproxime-se da Esfera de Influência (SOI) de um planeta para sincronizar órbita.";
                return false;
            }

            DisengageWarp();
            Ship.OrbitMatchActive = true;
            Ship.OrbitMatchBodyId = dom.BodyId;
            Ship.CruiseThrottleRatio = 0f;
            message = $"Sincronia Orbital ativada ao redor de {dom.Name}!";
            return true;
        }

        public const float MinSpeedLimiterRatio = 0.15f;
        public const float MaxSpeedLimiterRatio = 1.50f;

        public void SetSpeedLimiterRatio(float ratio)
        {
            float clamped = Math.Max(MinSpeedLimiterRatio, Math.Min(MaxSpeedLimiterRatio, ratio));
            Ship.SpeedLimiterRatio = clamped;
            if (clamped <= 0.38f) Ship.PropulsionProfile = SpacePropulsionProfile.Docking;
            else if (clamped <= 0.78f) Ship.PropulsionProfile = SpacePropulsionProfile.Tactical;
            else if (clamped <= 1.14f) Ship.PropulsionProfile = SpacePropulsionProfile.Cruise;
            else Ship.PropulsionProfile = SpacePropulsionProfile.Overdrive;
            UpdateTelemetry(0f);
        }

        public void SetCruiseThrottleRatio(float ratio)
        {
            float clamped = Math.Max(0f, Math.Min(1f, ratio));
            Ship.CruiseThrottleRatio = clamped;
            if (clamped > 0.01f && Ship.OrbitMatchActive)
            {
                Ship.OrbitMatchActive = false;
                Ship.OrbitMatchBodyId = "";
            }
            UpdateTelemetry(0f);
        }

        public void ApplyPropulsionProfile(SpacePropulsionProfile profile)
        {
            Ship.PropulsionProfile = profile;
            switch (profile)
            {
                case SpacePropulsionProfile.Docking:
                    Ship.SpeedLimiterRatio = 0.25f;
                    break;
                case SpacePropulsionProfile.Tactical:
                    Ship.SpeedLimiterRatio = 0.60f;
                    break;
                case SpacePropulsionProfile.Overdrive:
                    Ship.SpeedLimiterRatio = 1.35f;
                    break;
                default:
                    Ship.SpeedLimiterRatio = 1.00f;
                    break;
            }
            UpdateTelemetry(0f);
        }

        public void TriggerEmergencyStop()
        {
            DisengageWarp();
            Ship.OrbitMatchActive = false;
            Ship.OrbitMatchBodyId = "";
            Ship.CruiseThrottleRatio = 0f;
            Ship.Velocity = CosmicVec3.Zero;
            Ship.LocalAngularVelocity = CosmicVec3.Zero;
            Ship.CurrentThrottleNormalized = 0f;
            UpdateTelemetry(0f);
        }

        /// <summary>
        /// Avança a física espacial 3D usando sub-passos simpléticos (estáveis para gravidade e órbitas).
        /// </summary>
        public void Step(SpaceFlightControlInput input, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            float remaining = Math.Min(deltaTime, 0.25f);
            Ship.LastCollisionImpulse = 0f;

            while (remaining > 0.00001f)
            {
                float dt = Math.Min(remaining, MaxPhysicsSubStep);
                StepSingleSubstep(input, dt);
                remaining -= dt;
                if (_materializedFatallyThisSubstep)
                    break;
            }
        }

        private void StepSingleSubstep(SpaceFlightControlInput input, float dt)
        {
            SimulationClockSeconds += dt;

            // 1. Atualiza órbitas Keplerianas de todos os planetas e do cinturão de asteroides (com wrap em [0, 2*pi))
            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                if (b.IsStar) continue;
                SetBodyMeanAnomaly(b, ResolveBodyMeanAnomalyDouble(b) + (double)b.AngularSpeedRadPerSec * (double)dt);
                EvaluateKeplerPositionAndVelocity(b);
            }
            for (int i = 0; i < OrbitalHubs.Count; i++)
            {
                var h = OrbitalHubs[i];
                if (h == null) continue;
                SetBodyMeanAnomaly(h, ResolveBodyMeanAnomalyDouble(h) + (double)h.AngularSpeedRadPerSec * (double)dt);
                EvaluateKeplerPositionAndVelocity(h);
            }

            for (int i = 0; i < Asteroids.Count; i++)
            {
                var ast = Asteroids[i];
                ast.OrbitAngleRad = PlanetOrbitalPhysicsCatalog.WrapAngleRad(ast.OrbitAngleRad + ast.OrbitAngularSpeed * dt);
                UpdateAsteroidKinematics(ast);
            }

            UpdateCosmicComets(dt);

            for (int i = 0; i < BlackHoles.Count; i++)
            {
                if (BlackHoles[i].HorizonCrushCooldown > 0f)
                    BlackHoles[i].HorizonCrushCooldown = Math.Max(0f, BlackHoles[i].HorizonCrushCooldown - dt);
            }

            // Avalia proximidade de Buraco Negro (Zona Sem Retorno para motores convencionais)
            var trappedBh = FindNearestBlackHole(Ship.Position, out float distToNearestBh);
            bool inBlackHoleCaptureZone = trappedBh != null && distToNearestBh <= trappedBh.NoEscapeCaptureRadius;
            Ship.ActiveBlackHoleTrapId = inBlackHoleCaptureZone ? trappedBh.BodyId : "";

            if (_collisionImpactEventCooldown > 0f)
                _collisionImpactEventCooldown = Math.Max(0f, _collisionImpactEventCooldown - dt);
            _materializedFatallyThisSubstep = false;

            if (Ship.WarpActive)
            {
                Ship.WarpElapsedSeconds += dt;
                if (Ship.WarpEngageGraceTimer > 0f)
                    Ship.WarpEngageGraceTimer = Math.Max(0f, Ship.WarpEngageGraceTimer - dt);

                // Combustível de Dobra finito: consumo cresce de forma suave conforme a velocidade dispara rumo ao infinito
                float burnRate = ComputeCurrentWarpFuelBurnRate();
                Ship.CurrentWarpFuelBurnPerSec = burnRate;
                Ship.CurrentWarpFuelRegenPerSec = 0f;
                Ship.WarpFuel = Math.Max(0f, Ship.WarpFuel - burnRate * dt);
                if (Ship.WarpFuel <= 0.0001f)
                {
                    Ship.WarpFuel = 0f;
                    DisengageWarp();
                    if (!_materializedFatallyThisSubstep)
                        OnWarpFuelDepleted?.Invoke();
                }
            }
            else
            {
                Ship.CurrentWarpFuelBurnPerSec = 0f;
                float fuelCap = Math.Max(1f, Ship.MaxWarpFuel);
                if (Ship.WarpFuel < fuelCap)
                {
                    float regenMult = 1.0f;
                    if (inBlackHoleCaptureZone)
                    {
                        // Indução eletromagnética Hawking de emergência: garante que o piloto preso no Buraco Negro
                        // recarregue o mínimo para acionar a Dobra Espacial [TAB] sem nunca travar em softlock!
                        regenMult = Ship.WarpFuel < Ship.WarpFuelMinToEngage * 2.5f ? 6.5f : 2.8f;
                    }
                    else if (Bodies.Count > 0 && Bodies[0].IsStar && CosmicVec3.Distance(Ship.Position, Bodies[0].Position) <= Bodies[0].AtmosphereRadius + 220f * SunScale * 0.25f)
                    {
                        regenMult = 3.2f;
                    }
                    else
                    {
                        var nearPlanet = FindDominantPlanet(Ship.Position, out float distP);
                        if (nearPlanet != null && distP <= nearPlanet.DockingOrbitRadius * 1.35f)
                            regenMult = 2.0f;
                    }
                    float engineRegen = float.IsNaN(Ship.EngineWarpFuelRegenMultiplier) || Ship.EngineWarpFuelRegenMultiplier <= 0f
                        ? 1.0f
                        : Math.Max(0.25f, Ship.EngineWarpFuelRegenMultiplier);
                    float regenRate = Math.Max(0f, Ship.WarpFuelPassiveRegenPerSec) * regenMult * engineRegen;
                    Ship.CurrentWarpFuelRegenPerSec = regenRate;
                    Ship.WarpFuel = Math.Min(fuelCap, Ship.WarpFuel + regenRate * dt);
                }
                else
                {
                    Ship.CurrentWarpFuelRegenPerSec = 0f;
                }
            }

            // Controle de cancelamento da Dobra:
            // - Em Dobra Direcional, segurar W/A/D/Espaço/Ctrl MANTÉM e direciona o túnel de dobra! Apenas [X] ou [S] prolongado (ou [TAB]) sai.
            // - Em Dobra guiada para Planeta / Borda de Singularidade, respeita a janela de graça inicial; depois, comando manual intencional cancela.
            bool manualLinearInput = Math.Abs(input.ThrottleForward) > 0.08f
                                  || Math.Abs(input.StrafeRight) > 0.08f
                                  || Math.Abs(input.StrafeUp) > 0.08f
                                  || input.Brake;
            if (Ship.WarpActive)
            {
                if (Ship.WarpMode == SpaceWarpMode.Directional)
                {
                    bool reverseBrake = Ship.WarpElapsedSeconds > 0.50f
                                     && input.ThrottleForward < -0.55f
                                     && CosmicQuat.Dot(Ship.WarpHeadingWorld, Ship.Orientation.Forward) > 0.35f;
                    if ((input.Brake && Ship.WarpEngageGraceTimer <= 0f) || reverseBrake)
                        DisengageWarp();
                }
                else if (manualLinearInput && Ship.WarpEngageGraceTimer <= 0f)
                {
                    DisengageWarp();
                }
            }

            if (_materializedFatallyThisSubstep)
            {
                UpdateTelemetry(dt);
                return;
            }
            if ((manualLinearInput || inBlackHoleCaptureZone) && Ship.OrbitMatchActive)
                Ship.OrbitMatchActive = false;

            // 2. Gravitação Universal de Newton (Sol + 26 Planetas com massas variadas + Buracos Negros)
            CosmicVec3 gravityAccel = ComputeTotalGravityAcceleration(Ship.Position);
            Ship.LastGravityAcceleration = gravityAccel;

            // 2b. Campo Magnético Cósmico Real (Planetas proporcionais à massa + Sol massivo + Buracos Negros extremos)
            ComputeTotalMagneticField(Ship.Position, out CosmicVec3 bFieldWorld, out float totalGauss, out _, out _);
            Ship.CurrentMagneticFieldGauss = totalGauss;
            CosmicVec3 magneticAccel = ComputeMagneticAcceleration(Ship.Position, Ship.Velocity, bFieldWorld, totalGauss, trappedBh, distToNearestBh, inBlackHoleCaptureZone);
            Ship.LastMagneticAcceleration = magneticAccel;

            CosmicVec3 thrustAccel = CosmicVec3.Zero;

            if (Ship.WarpActive)
            {
                thrustAccel = StepWarpGuidance(input, dt);
                if (_materializedFatallyThisSubstep)
                {
                    UpdateTelemetry(dt);
                    return;
                }
                // Durante Dobra Quântica, a bolha de Alcubierre/Buraco de Minhoca rasga o poço gravitacional e o campo magnético!
                gravityAccel = gravityAccel * 0.04f;
                magneticAccel = CosmicVec3.Zero;
            }
            else
            {
                // 3. Dinâmica Rotacional 3D (Pitch / Yaw / Roll sem gimbal lock) + micro-turbulência magnética extrema
                StepAttitudeDynamics(input, dt);
                if (totalGauss > 250f)
                {
                    float magShake = Math.Min(1.0f, (float)Math.Log10(totalGauss / 200.0) * 0.35f);
                    // Tremor magnético reduzido a ~30% (antes balançava o nariz da nave contra o comando do piloto).
                    float w1 = (float)Math.Sin(SimulationClockSeconds * 11.3f) * magShake * 0.14f * dt;
                    float w2 = (float)Math.Cos(SimulationClockSeconds * 8.7f) * magShake * 0.12f * dt;
                    Ship.LocalAngularVelocity = new CosmicVec3(
                        Ship.LocalAngularVelocity.X + w1,
                        Ship.LocalAngularVelocity.Y + w2,
                        Ship.LocalAngularVelocity.Z + (w1 - w2) * 0.8f);
                }

                if (Ship.OrbitMatchActive)
                {
                    thrustAccel = StepOrbitMatchGuidance(gravityAccel, dt);
                }
                else
                {
                    // Se o piloto acionar freio [X] ou ré [S], desliga imediatamente o Piloto Automático de Cruzeiro
                    if (input.Brake || input.ThrottleForward < -0.15f)
                        Ship.CruiseThrottleRatio = 0f;

                    float limiter = Math.Max(MinSpeedLimiterRatio, Math.Min(MaxSpeedLimiterRatio, Ship.SpeedLimiterRatio));
                    float effForward = Math.Abs(input.ThrottleForward) > 0.05f ? input.ThrottleForward : Ship.CruiseThrottleRatio;
                    bool hasActiveLinearThrust = manualLinearInput || Ship.CruiseThrottleRatio > 0.01f;

                    // 4. Propulsores 6-DOF (2ª Lei de Newton: a = F / m)
                    bool usingBoost = input.Afterburner && Ship.BoostEnergy > 0.02f &&
                                      (effForward > 0.05f || Math.Abs(input.StrafeRight) > 0.05f || Math.Abs(input.StrafeUp) > 0.05f);
                    if (usingBoost)
                        Ship.BoostEnergy = Math.Max(0f, Ship.BoostEnergy - Ship.BoostDrainPerSec * dt);
                    else
                        Ship.BoostEnergy = Math.Min(1f, Ship.BoostEnergy + Ship.BoostRegenPerSec * dt);

                    float engineThrust = float.IsNaN(Ship.EngineThrustMultiplier) || Ship.EngineThrustMultiplier <= 0f ? 1.0f : Math.Max(0.4f, Ship.EngineThrustMultiplier);
                    float engineBoost = float.IsNaN(Ship.EngineBoostMultiplier) || Ship.EngineBoostMultiplier <= 0f ? 1.0f : Math.Max(0.5f, Ship.EngineBoostMultiplier);
                    float boostMult = usingBoost ? Ship.AfterburnerMultiplier * engineBoost : 1.0f;
                    float thrustScale = (0.55f + 0.45f * limiter) * engineThrust;
                    float activeCap = Math.Max(1f, (usingBoost ? Ship.MaxBoostSpeed * engineBoost : Ship.MaxNormalSpeed * engineThrust) * limiter);
                    float fwdSpeed = Math.Max(0f, CosmicQuat.Dot(Ship.Velocity, Ship.Orientation.Forward));
                    float speedFrac = Math.Max(0f, Math.Min(1f, fwdSpeed / activeCap));
                    // Rampa progressiva: arranque suave sem tranco, perdendo empurrão aos poucos ao se aproximar do top speed
                    float accelCurve = 1.0f - 0.58f * (float)Math.Pow(speedFrac, 1.35);
                    float fwdForce = effForward >= 0f
                        ? effForward * Ship.MainThrustForce * boostMult * thrustScale * accelCurve
                        : effForward * Ship.RetroThrustForce * engineThrust;
                    float rightForce = input.StrafeRight * Ship.StrafeThrustForce * engineThrust * (usingBoost ? 1.35f : 1f);
                    float upForce = input.StrafeUp * Ship.StrafeThrustForce * engineThrust * (usingBoost ? 1.35f : 1f);

                    CosmicVec3 forceWorld =
                        Ship.Orientation.Forward * fwdForce +
                        Ship.Orientation.Right * rightForce +
                        Ship.Orientation.Up * upForce;

                    thrustAccel = forceWorld * (1f / Math.Max(0.1f, Ship.Mass));
                    Ship.CurrentThrottleNormalized = Math.Min(1.4f, Math.Max(0f, Math.Abs(effForward) * (usingBoost ? 1.35f : 1f)));

                    // Freio inercial ativo [X]
                    if (input.Brake && Ship.Velocity.SqrMagnitude > 0.01f)
                    {
                        float brakeAccel = Ship.BrakeDecelForce / Math.Max(0.1f, Ship.Mass);
                        float speed = Ship.Velocity.Magnitude;
                        float stepBrake = Math.Min(speed / dt, brakeAccel);
                        thrustAccel = thrustAccel - Ship.Velocity.Normalized * stepBrake;
                    }
                    // Amortecimento RCS suave somente quando Flight Assist está LIGADO (em Newtoniano Puro = 0 atrito!)
                    else if (Ship.FlightAssistEnabled)
                    {
                        CosmicVec3 refVel = GetReferenceFrameVelocity(Ship.Position);
                        CosmicVec3 relVel = Ship.Velocity - refVel;
                        if (!hasActiveLinearThrust)
                        {
                            // Contra-empuxo suave para estacionar na órbita (não anula captura de Buraco Negro!)
                            float dampScale = inBlackHoleCaptureZone ? 0.18f : 1.0f;
                            thrustAccel = thrustAccel - relVel * (Ship.FlightAssistLinearDamp * dampScale);
                        }
                        else
                        {
                            // Amortecimento lateral suave para curvas responsivas mantendo sensação de peso
                            CosmicVec3 desiredDir = thrustAccel.SqrMagnitude > 0.001f ? thrustAccel.Normalized : Ship.Orientation.Forward;
                            float along = CosmicQuat.Dot(relVel, desiredDir);
                            CosmicVec3 lateral = relVel - desiredDir * along;
                            thrustAccel = thrustAccel - lateral * (Ship.FlightAssistLinearDamp * 0.85f);
                        }
                    }
                }
            }

            // 5. Integração Simplética (Euler semi-implícito)
            CosmicVec3 totalAccel = thrustAccel + gravityAccel + magneticAccel;
            Ship.LastTotalAcceleration = totalAccel;
            Ship.Velocity = Ship.Velocity + totalAccel * dt;

            // Trava relativística da Zona Sem Retorno de Buracos Negros:
            // Sem Dobra Espacial [TAB], NENHUM motor convencional/turbo/sobrecarga consegue manter velocidade radial de fuga!
            if (!Ship.WarpActive && inBlackHoleCaptureZone && trappedBh != null)
            {
                CosmicVec3 outFromBh = Ship.Position - trappedBh.Position;
                float rDist = outFromBh.Magnitude;
                if (rDist > 0.01f)
                {
                    CosmicVec3 outDir = outFromBh * (1f / rDist);
                    float depth01 = Math.Max(0f, Math.Min(1f, 1f - (rDist - trappedBh.EventHorizonRadius) / Math.Max(1f, trappedBh.NoEscapeCaptureRadius - trappedBh.EventHorizonRadius)));
                    float radialVelOut = CosmicQuat.Dot(Ship.Velocity, outDir);
                    // Quanto mais fundo no poço, maior a velocidade mínima de queda inevitável rumo à singularidade
                    float minInfallSpeed = 14f + depth01 * 92f;
                    if (radialVelOut > -minInfallSpeed)
                    {
                        float pullCorrection = Math.Min(radialVelOut + minInfallSpeed, (165f + depth01 * 280f) * dt);
                        Ship.Velocity = Ship.Velocity - outDir * pullCorrection;
                    }
                }
            }

            // Motor convencional tem teto iônico ajustável pelo Limitador; em Dobra de Buraco de Minhoca NÃO EXISTE teto (cresce ao infinito)!
            float curSpeed = Ship.Velocity.Magnitude;
            if (Ship.WarpActive)
            {
                if (curSpeed > Ship.WarpSpeedPeakReached)
                    Ship.WarpSpeedPeakReached = curSpeed;
            }
            else
            {
                float limiter = Math.Max(MinSpeedLimiterRatio, Math.Min(MaxSpeedLimiterRatio, Ship.SpeedLimiterRatio));
                float engineThrust = float.IsNaN(Ship.EngineThrustMultiplier) || Ship.EngineThrustMultiplier <= 0f ? 1.0f : Math.Max(0.4f, Ship.EngineThrustMultiplier);
                float engineBoost = float.IsNaN(Ship.EngineBoostMultiplier) || Ship.EngineBoostMultiplier <= 0f ? 1.0f : Math.Max(0.5f, Ship.EngineBoostMultiplier);
                float maxNorm = Ship.MaxNormalSpeed * engineThrust * limiter;
                float maxBoost = Ship.MaxBoostSpeed * engineBoost * limiter;
                float speedLimit = input.Afterburner && Ship.BoostEnergy > 0.02f ? maxBoost : maxNorm;
                if (inBlackHoleCaptureZone)
                    speedLimit = Math.Max(speedLimit, 210f); // Permite queda relativística acelerada dentro do poço negro
                if (Ship.CruiseThrottleRatio > 0.01f && Math.Abs(input.ThrottleForward) <= 0.05f && !input.Afterburner && !inBlackHoleCaptureZone)
                    speedLimit = Math.Min(speedLimit, maxNorm * Math.Max(0.10f, Ship.CruiseThrottleRatio));
                if (curSpeed > speedLimit)
                    Ship.Velocity = Ship.Velocity.Normalized * speedLimit;
            }

            CosmicVec3 prevShipPos = Ship.Position;
            CosmicVec3 deltaPos = Ship.Velocity * dt;
            Ship.Position = Ship.Position + deltaPos;
            Ship.TotalDistanceFlown += deltaPos.Magnitude;

            // 6. Colisões físicas: Escudo Repulsor Planetário/Solar + Horizonte de Buracos Negros + Asteroides + Cometas (-25%)
            ResolveCelestialRepulsorCollisions(prevShipPos);
            ResolveBlackHoleHorizonCollisions();
            ResolveAsteroidCollisions();
            ResolveCometCollisions(prevShipPos);

            // 7. Telemetria & Gatilhos de Entrada em Órbita
            UpdateTelemetry(dt);
        }

        private void StepAttitudeDynamics(SpaceFlightControlInput input, float dt)
        {
            float turnScale = SpaceShipSteeringRules.TurnAgilityMultiplier(Ship.TurnSensitivityScale);
            float pitchAcc = input.Pitch * Ship.PitchAccelRad * turnScale;
            float yawAcc = input.Yaw * Ship.YawAccelRad * turnScale;
            float rollAcc = input.Roll * Ship.RollAccelRad;
            float maxAng = Ship.MaxAngularSpeedRad * turnScale;

            float damp = Ship.FlightAssistEnabled ? Ship.FlightAssistAngularDamp : Ship.PureNewtonAngularDamp;

            Ship.LocalAngularVelocity = new CosmicVec3(
                StepAxisAngular(Ship.LocalAngularVelocity.X, pitchAcc, damp, maxAng, dt),
                StepAxisAngular(Ship.LocalAngularVelocity.Y, yawAcc, damp, maxAng, dt),
                StepAxisAngular(Ship.LocalAngularVelocity.Z, rollAcc, damp, Ship.MaxAngularSpeedRad, dt));

            // Integra quatérnion de orientação em eixos locais da nave (Pitch=X, Yaw=Y, Roll=Z)
            var dqPitch = CosmicQuat.FromAxisAngle(new CosmicVec3(1f, 0f, 0f), Ship.LocalAngularVelocity.X * dt);
            var dqYaw = CosmicQuat.FromAxisAngle(new CosmicVec3(0f, 1f, 0f), Ship.LocalAngularVelocity.Y * dt);
            var dqRoll = CosmicQuat.FromAxisAngle(new CosmicVec3(0f, 0f, 1f), Ship.LocalAngularVelocity.Z * dt);

            Ship.Orientation = CosmicQuat.Multiply(Ship.Orientation, CosmicQuat.Multiply(dqYaw, CosmicQuat.Multiply(dqPitch, dqRoll))).Normalized;
        }

        private static float StepAxisAngular(float current, float accel, float damp, float maxRad, float dt)
        {
            float next = current + accel * dt;
            if (Math.Abs(accel) < 0.01f)
                next -= next * Math.Min(1f, damp * dt);
            else
                next -= next * Math.Min(1f, damp * 0.25f * dt);

            if (next > maxRad) next = maxRad;
            if (next < -maxRad) next = -maxRad;
            return next;
        }

        private CosmicVec3 StepWarpGuidance(SpaceFlightControlInput input, float dt)
        {
            if (Ship.WarpMode == SpaceWarpMode.Directional)
                return StepDirectionalWormholeGuidance(input, dt);
            if (Ship.WarpMode == SpaceWarpMode.ToBlackHoleRim)
                return StepBlackHoleRimWarpGuidance(dt);

            var target = GetBody(Ship.WarpTargetBodyId);
            if (target == null)
            {
                DisengageWarp();
                return CosmicVec3.Zero;
            }

            CosmicVec3 toTarget = target.Position - Ship.Position;
            float dist = toTarget.Magnitude;
            float minSafeArrive = SpacePlanetKeepOutRules.KeepOutRadius(target.SurfaceRadius, target.AtmosphereRadius, target.IsStar) + 28f;
            float arriveRadius = Math.Max(minSafeArrive, target.DockingOrbitRadius * 0.92f);

            if (dist <= arriveRadius)
            {
                Ship.Velocity = target.Velocity;
                Ship.LocalAngularVelocity = CosmicVec3.Zero;
                DisengageWarp();
                Ship.OrbitMatchActive = true;
                Ship.OrbitMatchBodyId = target.BodyId;
                OnWarpArrived?.Invoke(target);
                return CosmicVec3.Zero;
            }

            CosmicVec3 dir = toTarget.Normalized;
            Ship.WarpHeadingWorld = dir;

            // Curvatura orgânica do túnel do buraco de minhoca enquanto alinha para o planeta
            float bendRight = CosmicQuat.Dot(dir, Ship.Orientation.Right);
            float bendUp = CosmicQuat.Dot(dir, Ship.Orientation.Up);
            float bendLerp = 1f - (float)Math.Exp(-6.5f * dt);
            Ship.WarpTurnBendX += (Math.Max(-1f, Math.Min(1f, bendRight * 1.6f)) - Ship.WarpTurnBendX) * bendLerp;
            Ship.WarpTurnBendY += (Math.Max(-1f, Math.Min(1f, bendUp * 1.6f)) - Ship.WarpTurnBendY) * bendLerp;

            CosmicQuat desiredRot = CosmicQuat.LookRotation(dir, new CosmicVec3(0f, 1f, 0f));
            Ship.Orientation = CosmicQuat.Slerp(Ship.Orientation, desiredRot, 1f - (float)Math.Exp(-7.5f * dt));
            Ship.LocalAngularVelocity = new CosmicVec3(0f, bendRight * 1.15f, 0f);

            // Aceleração crescente ao infinito (zero limite de velocidade!) + detecção contínua de chegada orbital
            float baseScale = Math.Max(120f, Ship.MaxWarpSpeed * Math.Max(0.5f, Ship.EngineWarpSpeedMultiplier));
            float t = Ship.WarpElapsedSeconds;
            float warpAccelRate = (baseScale * 0.42f) * (1.0f + t * 0.85f + t * t * 0.22f);
            float curSpeed = Ship.Velocity.Magnitude;
            float unboundedSpeed = Math.Max(curSpeed, 180f) + warpAccelRate * dt;
            if (float.IsInfinity(unboundedSpeed) || float.IsNaN(unboundedSpeed))
                unboundedSpeed = curSpeed;

            float remainingDist = dist - arriveRadius;
            if (remainingDist <= 0f || unboundedSpeed * dt >= remainingDist)
            {
                Ship.Position = target.Position - dir * arriveRadius;
                Ship.Velocity = target.Velocity;
                Ship.LocalAngularVelocity = CosmicVec3.Zero;
                DisengageWarp();
                Ship.OrbitMatchActive = true;
                Ship.OrbitMatchBodyId = target.BodyId;
                OnWarpArrived?.Invoke(target);
                return CosmicVec3.Zero;
            }

            // Desacelera apenas nos instantes finais antes do planeta para acoplar com segurança; durante o voo cresce ao infinito
            float desiredSpeed = remainingDist < curSpeed * 0.40f
                ? Math.Max(42f, remainingDist * 3.0f)
                : unboundedSpeed;
            CosmicVec3 desiredVel = dir * desiredSpeed + target.Velocity;
            Ship.CurrentThrottleNormalized = 1.45f;
            return (desiredVel - Ship.Velocity) * (1f / Math.Max(0.0001f, dt));
        }

        private CosmicVec3 StepDirectionalWormholeGuidance(SpaceFlightControlInput input, float dt)
        {
            CosmicVec3 heading = Ship.WarpHeadingWorld.SqrMagnitude > 0.0001f
                ? Ship.WarpHeadingWorld.Normalized
                : Ship.Orientation.Forward;

            // Permite curvar suavemente a trajetória do Buraco de Minhoca com mouse / A / D / Espaço / Ctrl / Setas!
            float yawCmd = Math.Max(-1f, Math.Min(1f, input.Yaw * 1.10f + input.StrafeRight * 0.72f));
            float pitchCmd = Math.Max(-1f, Math.Min(1f, input.Pitch * 1.10f - input.StrafeUp * 0.72f));

            if (Math.Abs(yawCmd) > 0.01f || Math.Abs(pitchCmd) > 0.01f)
            {
                CosmicVec3 shipUp = Ship.Orientation.Up;
                CosmicVec3 shipRight = Ship.Orientation.Right;
                var qYaw = CosmicQuat.FromAxisAngle(shipUp, yawCmd * 0.92f * dt);
                var qPitch = CosmicQuat.FromAxisAngle(shipRight, pitchCmd * 0.92f * dt);
                heading = CosmicQuat.Multiply(qYaw, qPitch).Rotate(heading).Normalized;
            }

            // Durante a Dobra Direcional, a nave rasga o espaço-tempo e pode atravessar planetas e estrelas livremente
            // sem bloqueio nem desvio forçado — porém, rematerializar dentro de um planeta ao sair da Dobra é morte instantânea!

            Ship.WarpHeadingWorld = heading;

            // Suaviza o fator de dobra visual do túnel 3D conforme o piloto curva dentro do buraco de minhoca
            float bendLerp = 1f - (float)Math.Exp(-6.5f * dt);
            Ship.WarpTurnBendX += (yawCmd - Ship.WarpTurnBendX) * bendLerp;
            Ship.WarpTurnBendY += (-pitchCmd - Ship.WarpTurnBendY) * bendLerp;

            CosmicQuat desiredRot = CosmicQuat.LookRotation(heading, Ship.Orientation.Up);
            Ship.Orientation = CosmicQuat.Slerp(Ship.Orientation, desiredRot, 1f - (float)Math.Exp(-9.5f * dt));
            Ship.LocalAngularVelocity = new CosmicVec3(pitchCmd * 0.9f, yawCmd * 1.35f, input.Roll * 1.1f);

            // Velocidade da Dobra CRESCENTE AO INFINITO (zero teto de velocidade; limitada apenas pelo Combustível de Dobra!)
            float baseScale = Math.Max(120f, Ship.MaxWarpSpeed * Math.Max(0.5f, Ship.EngineWarpSpeedMultiplier));
            float t = Ship.WarpElapsedSeconds;
            float forwardSurge = input.ThrottleForward > 0.08f ? 1.25f : 1.0f;
            float warpAccelRate = (baseScale * 0.42f) * (1.0f + t * 0.85f + t * t * 0.22f) * forwardSurge;
            float curSpeed = Ship.Velocity.Magnitude;
            float nextSpeed = Math.Max(curSpeed, 180f) + warpAccelRate * dt;
            if (float.IsInfinity(nextSpeed) || float.IsNaN(nextSpeed))
                nextSpeed = curSpeed;

            CosmicVec3 desiredVel = heading * nextSpeed;
            Ship.CurrentThrottleNormalized = 1.45f;
            return (desiredVel - Ship.Velocity) * (1f / Math.Max(0.0001f, dt));
        }

        private CosmicVec3 StepOrbitMatchGuidance(CosmicVec3 gravityAccel, float dt)
        {
            var body = GetBody(Ship.OrbitMatchBodyId);
            if (body == null)
            {
                Ship.OrbitMatchActive = false;
                return CosmicVec3.Zero;
            }

            CosmicVec3 radial = Ship.Position - body.Position;
            float dist = radial.Magnitude;
            float desiredDist = SpacePlanetKeepOutRules.SafeOrbitDistance(body.SurfaceRadius, body.AtmosphereRadius, body.DockingOrbitRadius, body.IsStar, marginAboveKeepOut: 24f);
            CosmicVec3 rDir = dist > 0.001f ? radial.Normalized : new CosmicVec3(1f, 0f, 0f);

            // Direção tangencial suave para orbitar o planeta continuamente
            CosmicVec3 tangent = CosmicQuat.Cross(new CosmicVec3(0f, 1f, 0f), rDir).Normalized;
            if (tangent.SqrMagnitude < 0.001f) tangent = new CosmicVec3(0f, 0f, 1f);

            float vOrb = (float)Math.Sqrt(body.GravitationalParameter / Math.Max(1f, desiredDist));
            float radialError = desiredDist - dist;
            CosmicVec3 desiredVel = body.Velocity + tangent * (vOrb * 0.65f) + rDir * (radialError * 1.4f);

            Ship.CurrentThrottleNormalized = 0.35f;
            return (desiredVel - Ship.Velocity) * 3.5f - gravityAccel * 0.45f;
        }

        public CosmicVec3 ComputeTotalGravityAcceleration(CosmicVec3 worldPos)
        {
            CosmicVec3 total = CosmicVec3.Zero;
            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                CosmicVec3 toBody = b.Position - worldPos;
                float distSq = toBody.SqrMagnitude;
                if (distSq < 0.01f) continue;

                float dist = (float)Math.Sqrt(distSq);
                if (!b.IsStar && dist > b.GravityWellRadius) continue;

                if (b.IsStar)
                {
                    // Poço gravitacional solar intenso próximo à coroa (em ~91m puxa ~24-28 m/s²),
                    // decaindo suavemente em grandes distâncias para preservar navegação fluida no sistema 16×
                    float softenSq = (b.SurfaceRadius * 0.55f) * (b.SurfaceRadius * 0.55f);
                    float denom = (float)Math.Pow(distSq + softenSq, 1.5);
                    float closeT = SunCloseWellT(b.SurfaceRadius, dist);
                    float effMu = (b.GravitationalParameter * 0.35f) + SunCloseGravityWellParam * closeT * closeT;
                    total = total + toBody * (effMu / Math.Max(0.001f, denom));
                }
                else
                {
                    // Suavização Plummer proporcional ao raio do planeta + variação autêntica por massa (M⊕)
                    float softenSq = (b.SurfaceRadius * 0.65f) * (b.SurfaceRadius * 0.65f);
                    float denom = (float)Math.Pow(distSq + softenSq, 1.5);
                    float factor = b.GravitationalParameter / Math.Max(0.001f, denom);
                    // t689u: poço grande -> esmaece suavemente nos últimos 30% (sem degrau de gravidade na borda)
                    float edgeT = Math.Min(1f, (1f - dist / b.GravityWellRadius) / 0.3f);
                    factor *= edgeT * edgeT * (3f - 2f * edgeT);
                    total = total + toBody * factor;
                }
            }

            // Poços gravitacionais extremos dos Buracos Negros (Singularidades)
            for (int i = 0; i < BlackHoles.Count; i++)
            {
                var bh = BlackHoles[i];
                if (bh == null) continue;
                CosmicVec3 toBh = bh.Position - worldPos;
                float distSq = toBh.SqrMagnitude;
                if (distSq < 0.01f) continue;

                float dist = (float)Math.Sqrt(distSq);
                if (dist > bh.GravityWellRadius) continue;

                float wellT = 1f - (dist / Math.Max(1f, bh.GravityWellRadius));
                float softenSq = (bh.EventHorizonRadius * 0.55f) * (bh.EventHorizonRadius * 0.55f);
                float denom = (float)Math.Pow(distSq + softenSq, 1.5);
                float newtonPull = (bh.GravitationalParameter / Math.Max(0.001f, denom)) * dist;

                // Dentro da Zona Sem Retorno, aceleração relativística supera qualquer motor convencional/turbo!
                float captureSurge = 0f;
                if (dist <= bh.NoEscapeCaptureRadius)
                {
                    float capT = 1f - (dist - bh.EventHorizonRadius) / Math.Max(1f, bh.NoEscapeCaptureRadius - bh.EventHorizonRadius);
                    capT = Math.Max(0f, Math.Min(1f, capT));
                    captureSurge = 148f + capT * capT * 310f;
                }
                else
                {
                    // Rampa tangível na zona de aproximação externa (aviso físico antes de cair na armadilha)
                    captureSurge = wellT * wellT * 48f;
                }

                float accelMag = Math.Min(520f, newtonPull + captureSurge);
                total = total + toBodyDir(toBh, dist) * accelMag;
            }
            return total;
        }

        private static CosmicVec3 toBodyDir(CosmicVec3 vec, float mag)
        {
            return mag > 0.0001f ? vec * (1f / mag) : CosmicVec3.Zero;
        }

        private CosmicVec3 GetReferenceFrameVelocity(CosmicVec3 worldPos)
        {
            var dom = FindDominantPlanet(worldPos, out float dist);
            if (dom != null && dist <= dom.GravityWellRadius)
                return dom.Velocity;
            return CosmicVec3.Zero;
        }

        private void ResolveCelestialRepulsorCollisions(CosmicVec3 prevShipPos)
        {
            // Durante a Dobra Espacial, a nave atravessa planetas e estrelas livremente sem bloqueio nem repulsão.
            // A colisão fatal ocorre somente se o piloto encerrar a Dobra e rematerializar dentro de um planeta!
            if (Ship.WarpActive) return;

            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                // Colisão sólida contínua fora da Dobra: segmento prev -> atual vs esfera de exclusão.
                float keepOut = SpacePlanetKeepOutRules.KeepOutRadius(b.SurfaceRadius, b.AtmosphereRadius, b.IsStar);
                CosmicVec3 kp = Ship.Position;
                CosmicVec3 kv = Ship.Velocity;
                if (SpacePlanetKeepOutRules.ResolveSegment(b.Position, keepOut, prevShipPos, ref kp, ref kv, b.Velocity, out float impact))
                {
                    Ship.Position = kp;
                    Ship.Velocity = kv;
                    if (impact > Ship.LastCollisionImpulse) Ship.LastCollisionImpulse = impact;
                    if (SpaceShieldFieldVisualRules.ShouldEmitRepulsorCollisionImpact(impact, _collisionImpactEventCooldown, isAsteroid: false))
                    {
                        _collisionImpactEventCooldown = SpaceShieldFieldVisualRules.RepulsorEventCooldownSeconds;
                        OnCollisionImpact?.Invoke(impact);
                    }
                }
            }
            for (int i = 0; i < OrbitalHubs.Count; i++)
            {
                var h = OrbitalHubs[i];
                if (IsSolidPlanetaryHub(h))
                {
                    float keepOut = SpacePlanetKeepOutRules.KeepOutRadius(h.SurfaceRadius, h.AtmosphereRadius, isStar: false);
                    CosmicVec3 kp = Ship.Position;
                    CosmicVec3 kv = Ship.Velocity;
                    if (SpacePlanetKeepOutRules.ResolveSegment(h.Position, keepOut, prevShipPos, ref kp, ref kv, h.Velocity, out float impact))
                    {
                        Ship.Position = kp;
                        Ship.Velocity = kv;
                        if (impact > Ship.LastCollisionImpulse) Ship.LastCollisionImpulse = impact;
                        if (SpaceShieldFieldVisualRules.ShouldEmitRepulsorCollisionImpact(impact, _collisionImpactEventCooldown, isAsteroid: false))
                        {
                            _collisionImpactEventCooldown = SpaceShieldFieldVisualRules.RepulsorEventCooldownSeconds;
                            OnCollisionImpact?.Invoke(impact);
                        }
                    }
                    continue;
                }

                // Nave-Mãe Planetária: casco sólido não-letal (não mata na rematerialização de Dobra).
                // Fora da Dobra, rebate com restituição 0.45 e desliza tangencialmente ao longo da esfera de 187 m.
                if (h != null && string.Equals(h.BodyId, PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase))
                {
                    CosmicVec3 kp = Ship.Position;
                    CosmicVec3 kv = Ship.Velocity;
                    if (SpacePlanetKeepOutRules.ResolveSegment(h.Position, PlanetaryMothershipCollisionRadius, prevShipPos, ref kp, ref kv, h.Velocity, out float impact))
                    {
                        Ship.Position = kp;
                        Ship.Velocity = kv;
                        if (impact > Ship.LastCollisionImpulse) Ship.LastCollisionImpulse = impact;
                        if (SpaceShieldFieldVisualRules.ShouldEmitRepulsorCollisionImpact(impact, _collisionImpactEventCooldown, isAsteroid: false))
                        {
                            _collisionImpactEventCooldown = SpaceShieldFieldVisualRules.RepulsorEventCooldownSeconds;
                            OnCollisionImpact?.Invoke(impact);
                        }
                    }
                }
            }
        }


        private void ResolveAsteroidCollisions()
        {
            if (Ship.WarpActive) return;
            const float shipRadius = 1.6f;
            for (int i = 0; i < Asteroids.Count; i++)
            {
                var ast = Asteroids[i];
                CosmicVec3 diff = Ship.Position - ast.Position;
                float minDist = shipRadius + ast.Radius;
                if (diff.SqrMagnitude >= minDist * minDist) continue;

                float dist = diff.Magnitude;
                CosmicVec3 normal = dist > 0.001f ? diff.Normalized : new CosmicVec3(0f, 1f, 0f);
                Ship.Position = ast.Position + normal * minDist;

                CosmicVec3 relVel = Ship.Velocity - ast.Velocity;
                float vn = CosmicQuat.Dot(relVel, normal);
                if (vn < 0f)
                {
                    // Colisão elástica 3D com razão de massas real (conservação de momento)
                    float restitution = 0.62f;
                    float invMassSum = (1f / Ship.Mass) + (1f / Math.Max(1f, ast.Mass));
                    float j = -(1f + restitution) * vn / invMassSum;
                    float deltaV = j / Ship.Mass;
                    Ship.Velocity = Ship.Velocity + normal * deltaV;

                    float imp = Math.Abs(deltaV);
                    if (imp > Ship.LastCollisionImpulse)
                        Ship.LastCollisionImpulse = imp;
                    if (SpaceShieldFieldVisualRules.ShouldEmitRepulsorCollisionImpact(imp, _collisionImpactEventCooldown, isAsteroid: true))
                    {
                        _collisionImpactEventCooldown = SpaceShieldFieldVisualRules.RepulsorEventCooldownSeconds;
                        OnCollisionImpact?.Invoke(imp);
                    }
                }
            }
        }

        private void ResolveCometCollisions(CosmicVec3 prevShipPos)
        {
            // Durante a Dobra de Buraco de Minhoca, a bolha de dobra curva o espaço-tempo ao redor de detritos
            if (Ship.WarpActive) return;

            const float shipCometCollisionRadius = 3.2f;
            CosmicVec3 shipDelta = Ship.Position - prevShipPos;

            for (int i = 0; i < Comets.Count; i++)
            {
                var comet = Comets[i];
                if (comet == null || comet.ImpactCooldown > 0f) continue;

                float hitRadius = shipCometCollisionRadius + Math.Max(1.0f, comet.Radius);

                // Detecção contínua por segmento relativo (impede tunelamento mesmo para cometas a 140+ m/s!)
                CosmicVec3 cometDelta = comet.Position - comet.PreviousPosition;
                CosmicVec3 relStart = prevShipPos - comet.PreviousPosition;
                CosmicVec3 relMove = shipDelta - cometDelta;
                float moveLenSq = relMove.SqrMagnitude;
                float t = 1f;
                if (moveLenSq > 0.00001f)
                {
                    t = -CosmicQuat.Dot(relStart, relMove) / moveLenSq;
                    if (t < 0f) t = 0f;
                    else if (t > 1f) t = 1f;
                }

                CosmicVec3 closestRel = relStart + relMove * t;
                float distSq = closestRel.SqrMagnitude;
                if (distSq > hitRadius * hitRadius) continue;

                float dist = (float)Math.Sqrt(distSq);
                CosmicVec3 cometAtImpact = comet.PreviousPosition + cometDelta * t;
                CosmicVec3 normal = dist > 0.001f
                    ? closestRel * (1f / dist)
                    : (relMove.SqrMagnitude > 0.001f ? (relMove * -1f).Normalized : new CosmicVec3(0f, 1f, 0f));

                // Separa fisicamente a nave do núcleo rochoso do cometa e aplica cooldown anti-instakill
                comet.ImpactCooldown = 1.65f;
                Ship.Position = comet.Position + normal * (hitRadius + 1.25f);

                // Impulso elástico dramático ponderado por massa (cometa pesado empurra a nave com impacto real)
                CosmicVec3 relVel = Ship.Velocity - comet.Velocity;
                float vn = CosmicQuat.Dot(relVel, normal);
                float relImpactSpeed = Math.Max(18f, Math.Max(-vn, relVel.Magnitude));
                float restitution = 0.72f;
                float invMassSum = (1f / Math.Max(1f, Ship.Mass)) + (1f / Math.Max(10f, comet.Mass));
                float effectiveApproach = vn < -4f ? vn : -18f;
                float j = -(1f + restitution) * effectiveApproach / invMassSum;
                float deltaV = Math.Min(95f, Math.Max(22f, j / Math.Max(1f, Ship.Mass)));
                Ship.Velocity = Ship.Velocity + normal * deltaV;

                if (deltaV > Ship.LastCollisionImpulse)
                    Ship.LastCollisionImpulse = deltaV;

                CosmicVec3 contactPos = cometAtImpact + normal * Math.Max(1.0f, comet.Radius);
                OnCometCollision?.Invoke(new SpaceCometCollisionEvent
                {
                    Comet = comet,
                    ContactWorldPos = contactPos,
                    ImpactNormal = normal,
                    RelativeImpactSpeed = relImpactSpeed
                });
            }
        }

        /// <summary>
        /// Corpo dominante = o de MENOR ALTITUDE (distância à superfície), não o de centro mais próximo (t731u: com raios 588..1134 m
        /// o critério por centro escolhia o planeta pequeno mesmo com a nave colada no grande). <paramref name="closestDist"/> segue
        /// sendo a distância ao CENTRO do corpo escolhido (usada por acoplagem, poço gravitacional e órbita).
        /// </summary>
        private CelestialBodyPhysicsState FindDominantPlanet(CosmicVec3 pos, out float closestDist)
        {
            CelestialBodyPhysicsState best = null;
            closestDist = float.MaxValue;
            float bestAlt = float.MaxValue;
            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                if (b.IsStar) continue;
                float d = CosmicVec3.Distance(pos, b.Position);
                float alt = d - b.SurfaceRadius;
                if (alt < bestAlt)
                {
                    bestAlt = alt;
                    closestDist = d;
                    best = b;
                }
            }
            for (int i = 0; i < OrbitalHubs.Count; i++)
            {
                var h = OrbitalHubs[i];
                if (h == null) continue;
                float d = CosmicVec3.Distance(pos, h.Position);
                float alt = d - h.SurfaceRadius;
                if (alt < bestAlt)
                {
                    bestAlt = alt;
                    closestDist = d;
                    best = h;
                }
            }
            return best;
        }

        private void UpdateTelemetry(float dt)
        {
            var domPlanet = FindDominantPlanet(Ship.Position, out float distPlanet);
            var sun = Bodies.Count > 0 ? Bodies[0] : null;
            float distSun = sun != null ? CosmicVec3.Distance(Ship.Position, sun.Position) : 999f;
            var nearBh = FindNearestBlackHole(Ship.Position, out float distBh);

            bool nearBlackHole = nearBh != null && distBh <= nearBh.GravityWellRadius;
            bool trappedInBh = nearBh != null && distBh <= nearBh.NoEscapeCaptureRadius;
            float bhCapture01 = 0f;
            if (nearBlackHole)
            {
                if (trappedInBh)
                {
                    float innerT = 1f - (distBh - nearBh.EventHorizonRadius) / Math.Max(1f, nearBh.NoEscapeCaptureRadius - nearBh.EventHorizonRadius);
                    bhCapture01 = 0.55f + Math.Max(0f, Math.Min(1f, innerT)) * 0.45f;
                }
                else
                {
                    float outerT = 1f - (distBh - nearBh.NoEscapeCaptureRadius) / Math.Max(1f, nearBh.GravityWellRadius - nearBh.NoEscapeCaptureRadius);
                    bhCapture01 = Math.Max(0f, Math.Min(1f, outerT)) * 0.55f;
                }
            }

            var dom = (domPlanet != null && distPlanet <= domPlanet.GravityWellRadius) ? domPlanet : sun;
            float domDist = dom == domPlanet ? distPlanet : distSun;
            CosmicVec3 domVel = dom != null ? dom.Velocity : CosmicVec3.Zero;
            string domId = dom != null ? dom.BodyId : "";
            string domName = dom != null ? dom.Name : "Espaço Profundo";
            float domSurfaceR = dom != null ? dom.SurfaceRadius : 0f;
            float domMassEarth = dom != null ? dom.MassEarthUnits : 0f;
            CelestialGravityClass domClass = dom != null ? dom.GravityClass : CelestialGravityClass.Terrestrial;
            float mu = dom != null ? dom.GravitationalParameter : SunGravitationalParam;

            // Se dentro do poço gravitacional de um Buraco Negro, a singularidade assume o domínio total da telemetria!
            if (nearBlackHole)
            {
                domId = nearBh.BodyId;
                domName = nearBh.Name;
                domDist = distBh;
                domSurfaceR = nearBh.EventHorizonRadius;
                domVel = nearBh.Velocity;
                domMassEarth = nearBh.MassSolarUnits * 333000f;
                domClass = CelestialGravityClass.BlackHoleSingularity;
                mu = nearBh.GravitationalParameter;
            }
            else if (dom == sun && distSun < sun.SurfaceRadius * 2.2f)
            {
                float closeT = SunCloseWellT(sun.SurfaceRadius, distSun);
                mu = SunGravitationalParam + SunCloseGravityWellParam * closeT * closeT;
            }

            float relSpeed = (Ship.Velocity - domVel).Magnitude;
            float safeR = Math.Max(1f, domDist);
            float vOrb = (float)Math.Sqrt(mu / safeR);
            float vEsc = (float)Math.Sqrt(2f * mu / safeR);

            // Campo Magnético ao vivo no ponto da nave (em Gauss) + normalização logarítmica para HUD/FX
            ComputeTotalMagneticField(Ship.Position, out _, out float totalGauss, out float solarGauss, out float bhGauss);
            Ship.CurrentMagneticFieldGauss = totalGauss;
            float magNorm01 = totalGauss <= 0.05f
                ? 0f
                : Math.Max(0f, Math.Min(1f, (float)(Math.Log10(1.0 + totalGauss * 2.0) / 5.4)));
            bool strongMag = totalGauss >= 6.0f;
            bool solarMagStorm = solarGauss >= 45.0f;

            // Força G sentida pela tripulação = |aceleração própria (empuxo)| / 9.81
            CosmicVec3 properAccel = Ship.LastTotalAcceleration - Ship.LastGravityAcceleration;
            float gForce = properAccel.Magnitude / EarthGravityG;

            bool inDockOrbit = !nearBlackHole && domPlanet != null && distPlanet <= domPlanet.DockingOrbitRadius;
            bool inAtmoWarn = !nearBlackHole && domPlanet != null && distPlanet <= domPlanet.AtmosphereRadius + 60f;
            bool inSolarHeat = sun != null && distSun <= sun.AtmosphereRadius + 14f * SunScale;

            if (inDockOrbit && domPlanet != null)
            {
                if (!string.Equals(_lastDockedBodyId, domPlanet.BodyId, StringComparison.OrdinalIgnoreCase))
                {
                    _lastDockedBodyId = domPlanet.BodyId;
                    OnEnteredDockingOrbit?.Invoke(domPlanet);
                }
            }
            else
            {
                _lastDockedBodyId = "";
            }

            var target = GetBody(SelectedTargetBodyId);
            float targetDist = target != null ? CosmicVec3.Distance(Ship.Position, target.Position) : 0f;
            float maxWarpFuel = Math.Max(1f, Ship.MaxWarpFuel);
            float warpFuel01 = Math.Max(0f, Math.Min(1f, Ship.WarpFuel / maxWarpFuel));

            // Radar de proximidade de Cometas Cósmicos (alerta rota de colisão quando <= 145m e aproximando > 10 m/s)
            float nearestCometDist = float.MaxValue;
            string nearestCometName = "";
            bool cometProximityDanger = false;
            if (!Ship.WarpActive)
            {
                for (int i = 0; i < Comets.Count; i++)
                {
                    var cm = Comets[i];
                    if (cm == null) continue;
                    CosmicVec3 toShip = Ship.Position - cm.Position;
                    float d = toShip.Magnitude;
                    float surfaceDist = Math.Max(0f, d - cm.Radius);
                    if (surfaceDist < nearestCometDist)
                    {
                        nearestCometDist = surfaceDist;
                        nearestCometName = cm.Name ?? "Cometa";
                    }
                    if (surfaceDist <= 145f && d > 0.01f)
                    {
                        CosmicVec3 dirToShip = toShip * (1f / d);
                        float closingSpeed = CosmicQuat.Dot(cm.Velocity - Ship.Velocity, dirToShip);
                        if (closingSpeed > 10f)
                            cometProximityDanger = true;
                    }
                }
            }

            float limiter = Math.Max(MinSpeedLimiterRatio, Math.Min(MaxSpeedLimiterRatio, Ship.SpeedLimiterRatio));
            float effMaxNormal = Math.Max(1f, Ship.MaxNormalSpeed * limiter);
            float effMaxBoost = Math.Max(effMaxNormal, Ship.MaxBoostSpeed * limiter);
            float curSpeedVal = Ship.Velocity.Magnitude;
            float speedOfLimit01 = Ship.WarpActive
                ? 1f
                : Math.Max(0f, Math.Min(1f, curSpeedVal / effMaxNormal));

            Telemetry = new SpaceFlightTelemetry
            {
                SpeedMetersPerSec = curSpeedVal,
                GForce = gForce,
                GravityPullMetersPerSec2 = Ship.LastGravityAcceleration.Magnitude,
                MagneticFieldGauss = totalGauss,
                MagneticFieldNormalized01 = magNorm01,
                IsInStrongMagneticField = strongMag || bhGauss > 25f,
                IsInSolarMagneticStorm = solarMagStorm,
                DominantBodyMassEarthUnits = domMassEarth,
                DominantGravityClass = domClass,
                DominantBodyId = domId,
                DominantBodyName = domName,
                DistanceToDominantBody = domDist,
                AltitudeAboveDominantBody = Math.Max(0f, domDist - domSurfaceR),
                RelativeSpeedToDominantBody = relSpeed,
                CircularOrbitalVelocity = vOrb,
                EscapeVelocity = vEsc,
                IsInDockingOrbit = inDockOrbit,
                IsInAtmosphereWarning = inAtmoWarn,
                IsInSolarHeatZone = inSolarHeat,
                IsNearBlackHole = nearBlackHole,
                IsTrappedInBlackHole = trappedInBh,
                IsWarpEscapeRequired = trappedInBh && !Ship.WarpActive,
                BlackHoleCaptureIntensity01 = bhCapture01,
                NearestBlackHoleId = nearBh != null ? nearBh.BodyId : "",
                NearestBlackHoleName = nearBh != null ? nearBh.Name : "",
                NearestBlackHoleDistance = nearBh != null ? distBh : 99999f,
                FlightAssistOn = Ship.FlightAssistEnabled,
                WarpActive = Ship.WarpActive,
                WarpMode = Ship.WarpMode,
                WarpElapsedSeconds = Ship.WarpElapsedSeconds,
                IsDirectionalWarp = Ship.WarpActive && Ship.WarpMode == SpaceWarpMode.Directional,
                OrbitMatchActive = Ship.OrbitMatchActive,
                BoostEnergy01 = Ship.BoostEnergy,
                WarpFuel = Ship.WarpFuel,
                MaxWarpFuel = maxWarpFuel,
                WarpFuel01 = warpFuel01,
                WarpFuelBurnPerSec = Ship.CurrentWarpFuelBurnPerSec,
                WarpFuelRegenPerSec = Ship.CurrentWarpFuelRegenPerSec,
                IsWarpFuelLow = warpFuel01 <= 0.25f,
                IsWarpFuelDepleted = Ship.WarpFuel < Ship.WarpFuelMinToEngage,
                SpeedLimiterRatio = limiter,
                CruiseThrottleRatio = Ship.CruiseThrottleRatio,
                EffectiveMaxNormalSpeed = effMaxNormal,
                EffectiveMaxBoostSpeed = effMaxBoost,
                SpeedOfLimit01 = speedOfLimit01,
                PropulsionProfile = Ship.PropulsionProfile,
                TargetPlanetId = target != null ? target.BodyId : "",
                TargetPlanetName = target != null ? target.Name : "Nenhum",
                DistanceToTargetPlanet = targetDist,
                NearestCometDistance = nearestCometDist < float.MaxValue * 0.5f ? nearestCometDist : 99999f,
                NearestCometName = nearestCometName,
                IsCometProximityDanger = cometProximityDanger
            };
        }

        private void BuildCosmicCometsPhysics(int seed)
        {
            _cometSectorRng = new Random(seed ^ 0x6C9D2);
            string[] cometNames =
            {
                "Halley-Obsidiana", "Cinder-IX", "Krakatoa Astral", "Vespera Ígnea",
                "Cryo-Borealis", "Nyx-07", "Pyros-Delta", "Sombra de Ônix",
                "Aether-Gelo", "Draconis-4", "Ignis-Vortex", "Ébano-Prime",
                "Rastro de Cobalto", "Fenda-Vazio", "Escória Solar", "Caldera-3",
                "Orbe-Ártico", "Bólido de Basalto", "Eclipse-Zero", "Vórtice-Magma",
                "Crio-Cometa VII", "Lança de Obsidiana", "Nébula-Ruptura", "Chama-Abissal"
            };

            CosmicVec3 initialAnchor = Bodies.Count > 1 ? Bodies[1].Position : new CosmicVec3(928f, 0f, 0f);

            // 10 Grandes Cometas Elípticos cruzando todo o Sistema Estelar 16×
            for (int i = 0; i < 10; i++)
            {
                var arch = (SpaceCometArchetype)(i % 3);
                float semiMajor = (1450f + i * 740f + (float)(_cometSectorRng.NextDouble() * 340.0)) * CosmicSystemGrowth;
                float ecc = 0.36f + (float)(_cometSectorRng.NextDouble() * 0.28);
                float semiMinor = semiMajor * (float)Math.Sqrt(Math.Max(0.12f, 1f - ecc * ecc));
                float incRad = (float)((((i % 2 == 0) ? 1.0 : -1.0) * (7.0 + _cometSectorRng.NextDouble() * 19.0)) * Math.PI / 180.0);
                float yawRad = (float)(_cometSectorRng.NextDouble() * Math.PI * 2.0);
                double phaseRadD = PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(_cometSectorRng.NextDouble() * Math.PI * 2.0);
                float phaseRad = PlanetOrbitalPhysicsCatalog.WrapAngleRad((float)phaseRadD);
                float radius = 4.6f + (float)(_cometSectorRng.NextDouble() * 3.6);
                float omega = PlanetOrbitalPhysicsCatalog.ComputeUnifiedAngularSpeedRadPerSec(
                    SunGravitationalParam,
                    semiMajor,
                    0f,
                    PlanetOrbitalPhysicsCatalog.SunMassEarthUnits,
                    PlanetOrbitalMotionScale);
                float targetSpeed = omega * semiMajor;

                var comet = new SpaceCometPhysicsBody
                {
                    CometId = i + 1,
                    Name = cometNames[i],
                    Archetype = arch,
                    Radius = radius,
                    Mass = radius * radius * radius * 4.5f,
                    Speed = targetSpeed,
                    IsLocalSectorRoamer = false,
                    OrbitSemiMajor = semiMajor,
                    OrbitSemiMinor = semiMinor,
                    OrbitEccentricity = ecc,
                    OrbitInclinationRad = incRad,
                    OrbitYawRad = yawRad,
                    OrbitPhaseRad = phaseRad,
                    OrbitPhaseRadDouble = phaseRadD,
                    OrbitAngularSpeed = omega,
                    SpinAxis = RandomUnitVec3(_cometSectorRng),
                    SpinSpeedDegPerSec = 24f + (float)(_cometSectorRng.NextDouble() * 48.0),
                    ImpactCooldown = 0f,
                    JustRespawned = false
                };
                EvaluateCometEllipticalKinematics(comet);
                // Garante distância segura inicial de Terra Nova no frame 0
                if (CosmicVec3.Distance(comet.Position, initialAnchor) < 340f)
                {
                    SetCometOrbitPhase(comet, ResolveCometOrbitPhaseDouble(comet) + 0.85);
                    EvaluateCometEllipticalKinematics(comet);
                }
                comet.PreviousPosition = comet.Position;
                Comets.Add(comet);
            }

            // 14 Cometas Errantes de Setor Local (4 em rotas panorâmicas seguras perto de Terra Nova + 10 distribuídos no setor, reciclando > 3200m)
            for (int j = 0; j < 14; j++)
            {
                int idx = 10 + j;
                var arch = (SpaceCometArchetype)(idx % 3);
                float radius = 3.4f + (float)(_cometSectorRng.NextDouble() * 3.4);
                float speed = 68f + (float)(_cometSectorRng.NextDouble() * 70.0);

                var comet = new SpaceCometPhysicsBody
                {
                    CometId = idx + 1,
                    Name = cometNames[idx % cometNames.Length],
                    Archetype = arch,
                    Radius = radius,
                    Mass = radius * radius * radius * 4.2f,
                    Speed = speed,
                    IsLocalSectorRoamer = true,
                    SpinAxis = RandomUnitVec3(_cometSectorRng),
                    SpinSpeedDegPerSec = 28f + (float)(_cometSectorRng.NextDouble() * 54.0),
                    ImpactCooldown = 0f,
                    JustRespawned = false
                };

                bool nearScenic = j < 4;
                RespawnLocalSectorComet(
                    comet,
                    initialAnchor,
                    minSpawnDist: nearScenic ? 540f : 1120f,
                    maxSpawnDist: nearScenic ? 1020f : 2480f,
                    minMissDist: nearScenic ? 240f : 180f,
                    maxMissDist: nearScenic ? 520f : 780f);
                comet.JustRespawned = false;
                Comets.Add(comet);
            }
        }

        private void EnsureCometSpawnSafety(CosmicVec3 shipPos)
        {
            if (_cometSectorRng == null)
                _cometSectorRng = new Random(7742 ^ 0x6C9D2);

            for (int i = 0; i < Comets.Count; i++)
            {
                var comet = Comets[i];
                if (comet == null) continue;
                float dist = CosmicVec3.Distance(comet.Position, shipPos);
                if (dist < 220f)
                {
                    if (comet.IsLocalSectorRoamer)
                    {
                        RespawnLocalSectorComet(comet, shipPos, minSpawnDist: 620f, maxSpawnDist: 1650f, minMissDist: 220f, maxMissDist: 640f);
                    }
                    else
                    {
                        SetCometOrbitPhase(comet, ResolveCometOrbitPhaseDouble(comet) + 0.65);
                        EvaluateCometEllipticalKinematics(comet);
                        comet.PreviousPosition = comet.Position;
                        comet.JustRespawned = true;
                    }
                }
            }
        }

        private void RespawnLocalSectorComet(
            SpaceCometPhysicsBody comet,
            CosmicVec3 anchorPos,
            float minSpawnDist,
            float maxSpawnDist,
            float minMissDist,
            float maxMissDist)
        {
            if (_cometSectorRng == null)
                _cometSectorRng = new Random(7742 ^ 0x6C9D2);

            float safeMinSpawn = Math.Max(480f, minSpawnDist);
            float safeMaxSpawn = Math.Max(safeMinSpawn + 120f, maxSpawnDist);
            CosmicVec3 spawnDir = RandomUnitVec3(_cometSectorRng);
            float spawnDist = safeMinSpawn + (float)_cometSectorRng.NextDouble() * (safeMaxSpawn - safeMinSpawn);
            CosmicVec3 spawnPos = anchorPos + spawnDir * spawnDist;

            // Constrói um vetor perpendicular à linha de chegada para que o cometa cruze o céu a uma distância cênica/perigosa
            CosmicVec3 upRef = Math.Abs(spawnDir.Y) < 0.85f ? new CosmicVec3(0f, 1f, 0f) : new CosmicVec3(1f, 0f, 0f);
            CosmicVec3 orthoA = CosmicQuat.Cross(spawnDir, upRef).Normalized;
            CosmicVec3 orthoB = CosmicQuat.Cross(spawnDir, orthoA).Normalized;
            float ringAngle = (float)(_cometSectorRng.NextDouble() * Math.PI * 2.0);
            CosmicVec3 perp = (orthoA * (float)Math.Cos(ringAngle) + orthoB * (float)Math.Sin(ringAngle)).Normalized;
            float missDist = minMissDist + (float)_cometSectorRng.NextDouble() * Math.Max(20f, maxMissDist - minMissDist);

            CosmicVec3 aimPoint = anchorPos + perp * missDist;
            CosmicVec3 travelDir = (aimPoint - spawnPos).Normalized;
            if (travelDir.SqrMagnitude < 0.001f)
                travelDir = (spawnDir * -1f).Normalized;

            comet.Position = spawnPos;
            comet.PreviousPosition = spawnPos;
            comet.Velocity = travelDir * Math.Max(45f, comet.Speed);
            comet.JustRespawned = true;
        }

        private void UpdateCosmicComets(float dt)
        {
            for (int i = 0; i < Comets.Count; i++)
            {
                var comet = Comets[i];
                if (comet == null) continue;

                comet.PreviousPosition = comet.Position;
                if (comet.ImpactCooldown > 0f)
                    comet.ImpactCooldown = Math.Max(0f, comet.ImpactCooldown - dt);

                if (comet.IsLocalSectorRoamer)
                {
                    comet.Position = comet.Position + comet.Velocity * dt;

                    // Recicla suavemente o cometa no setor do jogador quando ele se afasta > 3200m (nunca nasce < 480m)
                    float distFromShip = CosmicVec3.Distance(comet.Position, Ship.Position);
                    if (distFromShip > 3200f)
                    {
                        RespawnLocalSectorComet(comet, Ship.Position, minSpawnDist: 1100f, maxSpawnDist: 2200f, minMissDist: 140f, maxMissDist: 750f);
                    }
                }
                else
                {
                    SetCometOrbitPhase(comet, ResolveCometOrbitPhaseDouble(comet) + (double)comet.OrbitAngularSpeed * (double)dt);
                    EvaluateCometEllipticalKinematics(comet);
                }
            }
        }

        private static void EvaluateCometEllipticalKinematics(SpaceCometPhysicsBody comet)
        {
            if (comet == null) return;
            double a = Math.Max(200.0, comet.OrbitSemiMajor);
            double e = Math.Max(0.0, Math.Min(0.95, comet.OrbitEccentricity));
            double b = a * Math.Sqrt(Math.Max(0.0, 1.0 - e * e));
            double meanAnomaly = ResolveCometOrbitPhaseDouble(comet);
            SetCometOrbitPhase(comet, meanAnomaly);
            double eccAnom = PlanetOrbitalPhysicsCatalog.SolveEccentricAnomaly(meanAnomaly, e);

            double cosE = Math.Cos(eccAnom);
            double sinE = Math.Sin(eccAnom);
            double cosInc = Math.Cos(comet.OrbitInclinationRad);
            double sinInc = Math.Sin(comet.OrbitInclinationRad);
            double cosYaw = Math.Cos(comet.OrbitYawRad);
            double sinYaw = Math.Sin(comet.OrbitYawRad);

            // Foco exato no Sol: c = a * e (1.0f, corrigido do antigo 0.65f)
            double lx = a * (cosE - e);
            double lz = b * sinE;
            double ix = lx;
            double iy = lz * sinInc;
            double iz = lz * cosInc;

            comet.Position = new CosmicVec3(
                (float)(ix * cosYaw - iz * sinYaw),
                (float)iy,
                (float)(ix * sinYaw + iz * cosYaw));

            // Derivada exata pela Equacao de Kepler: dE/dt = n / (1 - e * cos(E))
            double denom = Math.Max(1e-6, 1.0 - e * cosE);
            double dEdt = comet.OrbitAngularSpeed / denom;
            double dlx = -a * sinE * dEdt;
            double dlz = b * cosE * dEdt;
            double dix = dlx;
            double diy = dlz * sinInc;
            double diz = dlz * cosInc;

            comet.Velocity = new CosmicVec3(
                (float)(dix * cosYaw - diz * sinYaw),
                (float)diy,
                (float)(dix * sinYaw + diz * cosYaw));
            comet.Speed = comet.Velocity.Magnitude;
        }

        private static CosmicVec3 RandomUnitVec3(Random rng)
        {
            double u = rng.NextDouble() * 2.0 - 1.0;
            double theta = rng.NextDouble() * Math.PI * 2.0;
            double s = Math.Sqrt(Math.Max(0.0, 1.0 - u * u));
            return new CosmicVec3(
                (float)(s * Math.Cos(theta)),
                (float)u,
                (float)(s * Math.Sin(theta)));
        }

        private static void SetBodyMeanAnomaly(CelestialBodyPhysicsState body, double meanAnomalyRad)
        {
            double wrapped = PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(meanAnomalyRad);
            body.MeanAnomalyRadDouble = wrapped;
            body.MeanAnomalyRad = PlanetOrbitalPhysicsCatalog.WrapAngleRad((float)wrapped);
            body.OrbitalAngleRad = body.MeanAnomalyRad;
        }

        private static double ResolveBodyMeanAnomalyDouble(CelestialBodyPhysicsState body)
        {
            double d = body.MeanAnomalyRadDouble;
            if (!double.IsNaN(d) && !double.IsInfinity(d)
                && PlanetOrbitalPhysicsCatalog.WrapAngleRad((float)d) == body.MeanAnomalyRad)
            {
                return PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(d);
            }
            return PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(body.MeanAnomalyRad);
        }

        private static void SetCometOrbitPhase(SpaceCometPhysicsBody comet, double phaseRad)
        {
            double wrapped = PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(phaseRad);
            comet.OrbitPhaseRadDouble = wrapped;
            comet.OrbitPhaseRad = PlanetOrbitalPhysicsCatalog.WrapAngleRad((float)wrapped);
        }

        private static double ResolveCometOrbitPhaseDouble(SpaceCometPhysicsBody comet)
        {
            double d = comet.OrbitPhaseRadDouble;
            if (!double.IsNaN(d) && !double.IsInfinity(d)
                && PlanetOrbitalPhysicsCatalog.WrapAngleRad((float)d) == comet.OrbitPhaseRad)
            {
                return PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(d);
            }
            return PlanetOrbitalPhysicsCatalog.WrapAngleRadDouble(comet.OrbitPhaseRad);
        }

        public static void EvaluateKeplerPositionAndVelocity(CelestialBodyPhysicsState body)
        {
            if (body == null || body.IsStar || body.SemiMajorAxis <= 0.01f)
            {
                if (body != null)
                {
                    body.Position = CosmicVec3.Zero;
                    body.Velocity = CosmicVec3.Zero;
                    body.EccentricAnomalyRad = 0f;
                    body.TrueAnomalyRad = 0f;
                    body.OrbitalPeriodSeconds = 0f;
                    body.RealOrbitalVelocityKmPerSec = 0f;
                }
                return;
            }

            double meanMotion = body.AngularSpeedRadPerSec;
            SetBodyMeanAnomaly(body, ResolveBodyMeanAnomalyDouble(body));

            PlanetOrbitalPhysicsCatalog.EvaluateKeplerOrbit3D(
                body.SemiMajorAxis,
                body.Eccentricity,
                body.InclinationDeg,
                body.LongitudeOfAscendingNodeDeg,
                body.ArgumentOfPeriapsisDeg,
                body.MeanAnomalyRad,
                (float)meanMotion,
                out CosmicVec3 pos,
                out CosmicVec3 vel,
                out float eccAnomRad,
                out float trueAnomRad,
                out float orbitalRadius);

            body.Position = pos;
            body.Velocity = vel;
            body.EccentricAnomalyRad = eccAnomRad;
            body.TrueAnomalyRad = trueAnomRad;
            body.OrbitalPeriodSeconds = meanMotion > 1e-9
                ? (float)((Math.PI * 2.0) / meanMotion)
                : 0f;
            body.RealOrbitalVelocityKmPerSec = (float)PlanetOrbitalPhysicsCatalog.ComputeRealOrbitalVelocityKmPerSec(
                body.SemiMajorAxis,
                orbitalRadius,
                body.MassEarthUnits,
                PlanetOrbitalPhysicsCatalog.SunMassEarthUnits);
        }

        private static void UpdateAsteroidKinematics(AsteroidPhysicsBody ast)
        {
            float c = (float)Math.Cos(ast.OrbitAngleRad);
            float s = (float)Math.Sin(ast.OrbitAngleRad);
            ast.Position = new CosmicVec3(c * ast.OrbitRadius, ast.OrbitYOffset, s * ast.OrbitRadius);
            ast.Velocity = new CosmicVec3(-s * ast.OrbitRadius * ast.OrbitAngularSpeed, 0f, c * ast.OrbitRadius * ast.OrbitAngularSpeed);
        }

        // ==================== GRAVIDADE VARIADA POR PLANETA, MAGNETOSFERAS & BURACOS NEGROS ====================

        private static void ApplyPlanetaryGravityAndMagnetosphereProfile(CelestialBodyPhysicsState body, PlanetRarity rarity, int index)
        {
            if (body == null) return;

            // Fallback determinístico variado por raridade e índice (mantém compatibilidade caso um ID novo não esteja no catálogo)
            float fallbackMassEarth = rarity == PlanetRarity.Legendary
                ? 24.0f + (index % 4) * 18.0f
                : (rarity == PlanetRarity.Rare
                    ? 3.8f + (index % 4) * 2.1f
                    : 0.65f + (index % 5) * 0.45f);
            float fallbackMagGauss = (float)(0.42 * Math.Pow(fallbackMassEarth, 1.08));
            var fallbackClass = fallbackMassEarth >= 80f ? CelestialGravityClass.GasGiant
                              : fallbackMassEarth >= 15f ? CelestialGravityClass.IceGiant
                              : fallbackMassEarth >= 3.2f ? CelestialGravityClass.SuperEarth
                              : fallbackMassEarth >= 0.9f ? CelestialGravityClass.Terrestrial
                              : CelestialGravityClass.LowMassDwarf;

            // Catálogo oficial cobre todos os 11 mundos da campanha (incluindo "aetherion" corrigido e planet_anu_core explícito)
            var profile = PlanetOrbitalPhysicsCatalog.GetProfile(
                body.BodyId,
                body.Name,
                fallbackClass,
                fallbackMassEarth,
                fallbackMagGauss,
                index);

            AssignBodyMassGravityAndMagnetosphere(
                body,
                profile.MassEarthUnits,
                profile.RealSurfaceGravityG,
                profile.MagneticFieldGauss,
                profile.GravityClass,
                profile.MagneticDipoleTiltDeg);
            ApplyOrbitalAndPhysicalProfile(body, profile);
        }

        private static void ApplyOrbitalAndPhysicalProfile(CelestialBodyPhysicsState body, PlanetRealPhysicalProfile profile)
        {
            if (body == null) return;
            body.BulkDensityGPerCm3 = profile.BulkDensityGPerCm3 > 0f ? profile.BulkDensityGPerCm3 : 5.514f;
            body.RealRadiusEarthUnits = profile.RealRadiusEarthUnits > 0f ? profile.RealRadiusEarthUnits : 1.0f;
            body.EscapeVelocityKmPerSec = profile.EscapeVelocityKmPerSec > 0f ? profile.EscapeVelocityKmPerSec : 11.186f;
            body.AxialTiltDeg = profile.AxialTiltDeg;
            body.RotationPeriodHours = Math.Abs(profile.RotationPeriodHours) > 0.01f ? profile.RotationPeriodHours : 23.9345f;
            body.IsRetrograde = profile.IsRetrograde || body.RotationPeriodHours < 0f;
            body.SpinDegPerSec = PlanetOrbitalPhysicsCatalog.ComputeSpinDegPerSec(body.RotationPeriodHours);
            body.CloudDifferentialMultiplier = Math.Max(1.05f, profile.CloudDifferentialMultiplier);
            body.CloudSpinDegPerSec = PlanetOrbitalPhysicsCatalog.ComputeCloudSpinDegPerSec(body.SpinDegPerSec, body.CloudDifferentialMultiplier);
            body.LongitudeOfAscendingNodeDeg = profile.LongitudeOfAscendingNodeDeg;
            body.ArgumentOfPeriapsisDeg = profile.ArgumentOfPeriapsisDeg;
            if (!body.IsStar && body.SemiMajorAxis > 0.01f)
            {
                body.HillSphereRadiusKm = PlanetOrbitalPhysicsCatalog.ComputeHillSphereRadiusKm(
                    body.SemiMajorAxis,
                    body.Eccentricity,
                    body.MassEarthUnits,
                    PlanetOrbitalPhysicsCatalog.SunMassEarthUnits);
                body.RealOrbitPeriodDays = (float)PlanetOrbitalPhysicsCatalog.ComputeRealOrbitPeriodDays(
                    body.SemiMajorAxis,
                    body.MassEarthUnits,
                    PlanetOrbitalPhysicsCatalog.SunMassEarthUnits);
            }
        }

        /// <summary>
        /// t689u: escala o planeta (raio x PlanetRadiusScale). Altitudes de escudo/acoplagem são fixas (a nave não escala),
        /// a gravidade na órbita de acoplagem mantém a aceleração original (limitada a 6 m/s²) e o poço vale 2x a órbita de acoplagem.
        /// </summary>
        private static void ApplyCosmicPlanetScale(CelestialBodyPhysicsState body)
        {
            float baseDock = Math.Max(1f, body.DockingOrbitRadius);
            float gDock = Math.Min(6f, body.GravitationalParameter / (baseDock * baseDock));
            float magRatio = body.GravityWellRadius > 1f ? body.MagnetosphereRadius / body.GravityWellRadius : 0.85f;

            float r = body.SurfaceRadius * PlanetRadiusScale;
            body.SurfaceRadius = r;
            body.AtmosphereRadius = r + PlanetAtmosphereAltitude;
            body.DockingOrbitRadius = r + PlanetDockAltitude;
            body.GravitationalParameter = gDock * body.DockingOrbitRadius * body.DockingOrbitRadius;

            body.GravityWellRadius = body.DockingOrbitRadius * 2f;
            body.MagnetosphereRadius = body.GravityWellRadius * Math.Max(0.4f, Math.Min(1f, magRatio));
        }

        /// <summary>Fator 0..1 do poço gravitacional solar próximo (t689u: relativo ao raio do Sol, termina antes do 1º planeta).</summary>
        private static float SunCloseWellT(float sunRadius, float dist)
        {
            float inner = 1.34f * sunRadius; // = AtmosphereRadius do Sol
            float span = 0.56f * sunRadius;
            return Math.Max(0f, Math.Min(1f, 1f - (dist - inner) / span));
        }

        private static void AssignBodyMassGravityAndMagnetosphere(
            CelestialBodyPhysicsState body,
            float massEarth,
            float surfaceG,
            float magGauss,
            CelestialGravityClass gClass,
            float dipoleTiltDeg)
        {
            body.MassEarthUnits = Math.Max(0.15f, massEarth);
            body.SurfaceGravityG = Math.Max(0.20f, surfaceG);
            body.MagneticFieldGauss = Math.Max(0.05f, magGauss);
            body.GravityClass = gClass;
            body.MagneticDipoleTiltDeg = dipoleTiltDeg;

            // mu físico proporcional à gravidade superficial e raio (mantém variação real entre anões, terrestres e gigantes gasosos!)
            float effR = body.SurfaceRadius + 4.5f;
            body.GravitationalParameter = body.SurfaceGravityG * EarthGravityG * effR * effR;

            // Esfera de Influência (SOI) e Raio da Magnetosfera crescem fortemente com a massa (igual ao universo real: Júpiter >> Terra >> Marte)
            float logMass = (float)Math.Log10(1.0 + body.MassEarthUnits * 2.6);
            body.GravityWellRadius = body.SurfaceRadius + 44f + logMass * 145f + (float)Math.Pow(body.MassEarthUnits, 0.42) * 18f;
            body.MagnetosphereRadius = body.SurfaceRadius + 24f + logMass * 126f + (float)Math.Pow(body.MagneticFieldGauss, 0.48) * 17f;
        }

        private void BuildCosmicBlackHoles()
        {
            // t689u: buracos negros ficam além do apoastro do planeta mais externo (marcos cósmicos fora do sistema calibrado)
            float outerR = 0f;
            for (int bi = 0; bi < Bodies.Count; bi++)
            {
                var bp = Bodies[bi];
                outerR = Math.Max(outerR, bp.Position.Magnitude);
                if (!bp.IsStar && bp.SemiMajorAxis > 0f)
                    outerR = Math.Max(outerR, bp.SemiMajorAxis * (1f + bp.Eccentricity));
            }
            // 4 Singularidades de Kerr posicionadas fora da eclíptica planetária para nunca engolirem planetas
            // e servirem como marcos cósmicos AAA com campo magnético extremo (fuga APENAS com Dobra Espacial [TAB]!)
            // Raios estritamente monotônicos com MassSolarUnits: 14.5 < 19.0 < 28.0 < 64.0
            var specs = new (string Id, string Name, int Theme, float MassSol, float EventR, float CaptureR, float WellR, float MagR, float PeakGauss, float JetLen, CosmicVec3 Pos, CosmicVec3 Spin)[]
            {
                (
                    "bh_gargantua_prime", "Gargantua-ANU (Singularidade)", 0,
                    14.5f, 30f, 420f, 1080f, 920f, 850000f, 520f,
                    new CosmicVec3(2150f, 760f, -1520f),
                    new CosmicVec3(0.22f, 0.94f, 0.25f).Normalized
                ),
                (
                    "bh_abismo_malakor", "Abismo de Malakor", 1,
                    28.0f, 46f, 580f, 1480f, 1260f, 1450000f, 720f,
                    new CosmicVec3(-4100f, -940f, 2750f),
                    new CosmicVec3(-0.34f, 0.89f, -0.29f).Normalized
                ),
                (
                    "bh_olho_do_vazio", "Olho do Vazio (Quasar)", 2,
                    19.0f, 35f, 470f, 1210f, 1030f, 1100000f, 880f,
                    new CosmicVec3(5200f, 1180f, 4850f),
                    new CosmicVec3(0.45f, 0.82f, -0.35f).Normalized
                ),
                (
                    "bh_horizonte_omega", "Horizonte Ômega", 3,
                    64.0f, 56f, 680f, 1750f, 1520f, 2200000f, 1060f,
                    new CosmicVec3(-7600f, 1520f, -6900f),
                    new CosmicVec3(-0.18f, 0.96f, 0.21f).Normalized
                )
            };

            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                BlackHoles.Add(new BlackHolePhysicsBody
                {
                    BodyId = s.Id,
                    Name = s.Name,
                    VisualThemeIndex = s.Theme,
                    MassSolarUnits = s.MassSol,
                    EventHorizonRadius = s.EventR,
                    PhotonSphereRadius = s.EventR * 1.55f,
                    AccretionInnerRadius = s.EventR * 1.65f,
                    AccretionOuterRadius = s.EventR * 5.25f,
                    NoEscapeCaptureRadius = s.CaptureR,
                    GravityWellRadius = s.WellR,
                    MagneticFieldRadius = s.MagR,
                    PeakMagneticFieldGauss = s.PeakGauss,
                    GravitationalParameter = s.MassSol * 420000f,
                    PolarJetLength = s.JetLen,
                    SpinAxis = s.Spin,
                    Position = s.Pos.Normalized * (outerR + 4500f + i * 2200f),
                    Velocity = CosmicVec3.Zero,
                    HorizonCrushCooldown = 0f
                });
            }
        }

        private CosmicVec3 StepBlackHoleRimWarpGuidance(float dt)
        {
            var bh = GetBlackHole(Ship.WarpTargetBodyId);
            if (bh == null)
            {
                DisengageWarp();
                return CosmicVec3.Zero;
            }

            CosmicVec3 toBh = bh.Position - Ship.Position;
            float dist = toBh.Magnitude;
            float safeRimRadius = bh.NoEscapeCaptureRadius + 240f;

            if (dist <= safeRimRadius)
            {
                CosmicVec3 outDir = dist > 0.01f ? (Ship.Position - bh.Position) * (1f / dist) : new CosmicVec3(0f, 0f, -1f);
                Ship.Position = bh.Position + outDir * safeRimRadius;
                Ship.Velocity = CosmicVec3.Zero;
                Ship.LocalAngularVelocity = CosmicVec3.Zero;
                Ship.Orientation = CosmicQuat.LookRotation((bh.Position - Ship.Position).Normalized, new CosmicVec3(0f, 1f, 0f));
                DisengageWarp();
                return CosmicVec3.Zero;
            }

            CosmicVec3 dir = toBh * (1f / Math.Max(0.001f, dist));
            Ship.WarpHeadingWorld = dir;

            float bendRight = CosmicQuat.Dot(dir, Ship.Orientation.Right);
            float bendUp = CosmicQuat.Dot(dir, Ship.Orientation.Up);
            float bendLerp = 1f - (float)Math.Exp(-6.5f * dt);
            Ship.WarpTurnBendX += (Math.Max(-1f, Math.Min(1f, bendRight * 1.6f)) - Ship.WarpTurnBendX) * bendLerp;
            Ship.WarpTurnBendY += (Math.Max(-1f, Math.Min(1f, bendUp * 1.6f)) - Ship.WarpTurnBendY) * bendLerp;

            CosmicQuat desiredRot = CosmicQuat.LookRotation(dir, new CosmicVec3(0f, 1f, 0f));
            Ship.Orientation = CosmicQuat.Slerp(Ship.Orientation, desiredRot, 1f - (float)Math.Exp(-7.5f * dt));

            float baseScale = Math.Max(120f, Ship.MaxWarpSpeed);
            float t = Ship.WarpElapsedSeconds;
            float warpAccelRate = (baseScale * 0.44f) * (1.0f + t * 0.85f + t * t * 0.22f);
            float curSpeed = Ship.Velocity.Magnitude;
            float unboundedSpeed = Math.Max(curSpeed, 200f) + warpAccelRate * dt;
            float remainingDist = dist - safeRimRadius;
            if (remainingDist <= 0f || unboundedSpeed * dt >= remainingDist)
            {
                Ship.Position = bh.Position - dir * safeRimRadius;
                Ship.Velocity = CosmicVec3.Zero;
                Ship.LocalAngularVelocity = CosmicVec3.Zero;
                Ship.Orientation = CosmicQuat.LookRotation(dir, new CosmicVec3(0f, 1f, 0f));
                DisengageWarp();
                return CosmicVec3.Zero;
            }

            float desiredSpeed = remainingDist < curSpeed * 0.40f
                ? Math.Max(48f, remainingDist * 3.0f)
                : unboundedSpeed;
            CosmicVec3 desiredVel = dir * desiredSpeed;
            Ship.CurrentThrottleNormalized = 1.45f;
            return (desiredVel - Ship.Velocity) * (1f / Math.Max(0.0001f, dt));
        }

        /// <summary>
        /// Calcula o campo magnético cósmico total (em Gauss) e o vetor dipolar B no ponto 3D:
        /// - Cada planeta irradia um dipolo magnético proporcional à sua massa e dínamo interno (decaindo com 1/r³ realista);
        /// - O Sol Central (Sol Hélios-ANU) irradia um campo magnético colossal de 2.400 G ao longo da heliosfera interna;
        /// - Cada Buraco Negro gera um campo magnético relativístico extremo (850 kG – 2,2 MG).
        /// </summary>
        public void ComputeTotalMagneticField(
            CosmicVec3 worldPos,
            out CosmicVec3 bFieldWorld,
            out float totalGauss,
            out float solarGauss,
            out float blackHoleGauss)
        {
            bFieldWorld = CosmicVec3.Zero;
            totalGauss = 0f;
            solarGauss = 0f;
            blackHoleGauss = 0f;

            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                if (b == null || b.MagneticFieldGauss <= 0.001f || b.MagnetosphereRadius <= 0.1f) continue;

                CosmicVec3 rel = worldPos - b.Position;
                float dist = rel.Magnitude;
                if (dist > b.MagnetosphereRadius || dist < 0.05f) continue;

                // Lei física do dipolo magnético: B(r) ~ B0 * (R / r)^3 com queda suave na magnetopausa
                float refR = b.IsStar ? b.AtmosphereRadius : (b.SurfaceRadius + 2.5f);
                float ratio = refR / Math.Max(refR * 0.85f, dist);
                float edgeFade = 1f - (dist / b.MagnetosphereRadius);
                float gauss = b.MagneticFieldGauss * (ratio * ratio * (b.IsStar ? (0.45f + 0.55f * ratio) : ratio)) * (0.25f + 0.75f * edgeFade);
                if (gauss < 0.001f) continue;

                // Vetor dipolar B(r) = 3(m·r̂)r̂ - m
                float tiltRad = b.MagneticDipoleTiltDeg * (float)(Math.PI / 180.0);
                CosmicVec3 dipoleAxis = new CosmicVec3((float)Math.Sin(tiltRad), (float)Math.Cos(tiltRad), 0f);
                CosmicVec3 rHat = rel * (1f / dist);
                float mDotR = CosmicQuat.Dot(dipoleAxis, rHat);
                CosmicVec3 bDir = (rHat * (3f * mDotR) - dipoleAxis).Normalized;

                bFieldWorld = bFieldWorld + bDir * gauss;
                totalGauss += gauss;
                if (b.IsStar) solarGauss += gauss;
            }

            for (int i = 0; i < BlackHoles.Count; i++)
            {
                var bh = BlackHoles[i];
                if (bh == null) continue;
                CosmicVec3 rel = worldPos - bh.Position;
                float dist = rel.Magnitude;
                if (dist > bh.MagneticFieldRadius || dist < 0.05f) continue;

                float norm = Math.Max(0f, Math.Min(1f, 1f - (dist - bh.EventHorizonRadius) / Math.Max(1f, bh.MagneticFieldRadius - bh.EventHorizonRadius)));
                float gauss = bh.PeakMagneticFieldGauss * (norm * norm * norm * 0.92f + norm * 0.08f);

                CosmicVec3 rHat = rel * (1f / dist);
                CosmicVec3 spin = bh.SpinAxis.SqrMagnitude > 0.01f ? bh.SpinAxis.Normalized : new CosmicVec3(0f, 1f, 0f);
                // Campo magnético helicoidal de Kerr (combina dipolo axial + toroide do disco de acreção)
                CosmicVec3 toroidal = CosmicQuat.Cross(spin, rHat);
                CosmicVec3 bDir = (spin * 0.65f + toroidal * 0.75f).Normalized;

                bFieldWorld = bFieldWorld + bDir * gauss;
                totalGauss += gauss;
                blackHoleGauss += gauss;
            }
        }

        private CosmicVec3 ComputeMagneticAcceleration(
            CosmicVec3 shipPos,
            CosmicVec3 shipVel,
            CosmicVec3 bFieldWorld,
            float totalGauss,
            BlackHolePhysicsBody nearestBh,
            float distToNearestBh,
            bool inBlackHoleCaptureZone)
        {
            if (totalGauss < 0.5f) return CosmicVec3.Zero;

            // 1. Força de Lorentz real (a_L ∝ v × B): estritamente perpendicular à velocidade (conserva energia cinética no vácuo!)
            CosmicVec3 bDir = bFieldWorld.SqrMagnitude > 0.0001f ? bFieldWorld.Normalized : new CosmicVec3(0f, 1f, 0f);
            float logMag = (float)Math.Log10(1.0 + totalGauss);
            // Harmonizado: antes até 0,42 (empurrão lateral forte que brigava com o piloto, ex. 208 G da tempestade solar).
            // Agora no máximo 0,11 e ~0,06 perto de 200 G: deriva sutil e legível, nunca tira o controle.
            float lorentzCoeff = Math.Min(0.11f, logMag * 0.024f) * MagneticForceScale;
            CosmicVec3 lorentz = CosmicQuat.Cross(shipVel, bDir) * lorentzCoeff;
            float lMag = lorentz.Magnitude;
            if (lMag > 7f)
                lorentz = lorentz * (7f / lMag);

            // 2. Arrasto espiral de frame-dragging eletromagnético dentro da magnetosfera extrema de Buracos Negros
            CosmicVec3 bhVortex = CosmicVec3.Zero;
            if (nearestBh != null && distToNearestBh <= nearestBh.MagneticFieldRadius && distToNearestBh > 0.1f)
            {
                float magT = 1f - (distToNearestBh / Math.Max(1f, nearestBh.MagneticFieldRadius));
                CosmicVec3 rOut = (shipPos - nearestBh.Position) * (1f / distToNearestBh);
                CosmicVec3 spin = nearestBh.SpinAxis.SqrMagnitude > 0.01f ? nearestBh.SpinAxis.Normalized : new CosmicVec3(0f, 1f, 0f);
                CosmicVec3 swirl = CosmicQuat.Cross(spin, rOut);
                if (swirl.SqrMagnitude > 0.001f)
                    swirl = swirl.Normalized;
                float swirlStrength = inBlackHoleCaptureZone ? (28f + magT * 52f) : (magT * magT * 18f);
                bhVortex = swirl * swirlStrength;
            }

            return lorentz + bhVortex;
        }

        private void ResolveBlackHoleHorizonCollisions()
        {
            if (Ship.WarpActive) return;

            for (int i = 0; i < BlackHoles.Count; i++)
            {
                var bh = BlackHoles[i];
                if (bh == null) continue;

                CosmicVec3 diff = Ship.Position - bh.Position;
                float dist = diff.Magnitude;
                float horizonLimit = bh.EventHorizonRadius + 6.5f;
                if (dist >= horizonLimit) continue;

                CosmicVec3 normal = dist > 0.001f ? diff * (1f / dist) : new CosmicVec3(0f, 1f, 0f);
                // Rebote relativístico de emergência (radiação Hawking) — lança a nave para a borda do disco de acreção,
                // ainda sob captura até o piloto usar Dobra Espacial [TAB], aplicando forte dano de maré sem softlock!
                CosmicVec3 ejectPos = bh.Position + normal * (bh.AccretionOuterRadius * 1.12f);
                CosmicVec3 tangent = CosmicQuat.Cross(bh.SpinAxis, normal);
                if (tangent.SqrMagnitude < 0.001f) tangent = new CosmicVec3(1f, 0f, 0f);
                else tangent = tangent.Normalized;

                CosmicVec3 ejectVel = normal * 42f + tangent * 68f;
                Ship.Position = ejectPos;
                Ship.Velocity = ejectVel;
                Ship.LastCollisionImpulse = Math.Max(Ship.LastCollisionImpulse, 85f);

                if (bh.HorizonCrushCooldown <= 0f)
                {
                    bh.HorizonCrushCooldown = 2.25f;
                    OnBlackHoleHorizonCrush?.Invoke(new BlackHoleHorizonCrushEvent
                    {
                        BlackHole = bh,
                        EjectPosition = ejectPos,
                        EjectVelocity = ejectVel,
                        TidalDamageRatio = 0.35f
                    });
                }
            }
        }
    }
}
