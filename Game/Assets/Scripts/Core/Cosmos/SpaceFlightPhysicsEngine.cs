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

    [Serializable]
    public sealed class CelestialBodyPhysicsState
    {
        public string BodyId;
        public string Name;
        public bool IsStar;
        public int VisualPlanetIndex;       // 1..11 (para casar com Models/Planets/planet_1..11)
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

        public CosmicVec3 Position;
        public CosmicVec3 Velocity;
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

        // Parâmetros físicos (2ª Lei de Newton: F = m * a)
        public float Mass = 12f;
        public float MainThrustForce = 620f;      // ~51.6 m/s²
        public float RetroThrustForce = 420f;     // ~35.0 m/s²
        public float StrafeThrustForce = 360f;    // ~30.0 m/s²
        public float AfterburnerMultiplier = 2.15f;
        public float BrakeDecelForce = 780f;

        public float PitchAccelRad = 4.6f;
        public float YawAccelRad = 4.6f;
        public float RollAccelRad = 5.6f;
        public float MaxAngularSpeedRad = 2.35f;

        // Limites de segurança relativística do motor iônico
        public float MaxNormalSpeed = 85f;
        public float MaxBoostSpeed = 175f;
        public float MaxWarpSpeed = 1850f;

        // Modos de voo
        public bool FlightAssistEnabled = true;   // true = amortecimento RCS suave; false = Newtoniano Puro (zero atrito no vácuo!)
        public float FlightAssistLinearDamp = 2.6f;
        public float FlightAssistAngularDamp = 6.2f;
        public float PureNewtonAngularDamp = 0.65f;

        // Energia de pós-combustão (0..1)
        public float BoostEnergy = 1.0f;
        public float BoostDrainPerSec = 0.24f;
        public float BoostRegenPerSec = 0.16f;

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
        public float LastCollisionImpulse;
        public float CurrentThrottleNormalized;
        public float TotalDistanceFlown;
    }

    public enum SpaceWarpMode
    {
        None = 0,
        ToPlanet = 1,
        Directional = 2
    }

    [Serializable]
    public struct SpaceFlightTelemetry
    {
        public float SpeedMetersPerSec;
        public float GForce;
        public float GravityPullMetersPerSec2;
        public string DominantBodyId;
        public string DominantBodyName;
        public float DistanceToDominantBody;
        public float RelativeSpeedToDominantBody;
        public float CircularOrbitalVelocity;
        public float EscapeVelocity;
        public bool IsInDockingOrbit;
        public bool IsInAtmosphereWarning;
        public bool IsInSolarHeatZone;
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
    /// - Lei da Gravitação Universal (F = G·M/r²) do Sol Central e de todos os 26 planetas em órbitas Keplerianas (3ª Lei)
    /// - Escala cósmica gigantesca (+1500% = 16× distância entre planetas, > 22 km de diâmetro estelar!)
    /// - Velocidade Orbital Circular, Velocidade de Escape, Força G e Sincronia Orbital (Match-Orbit)
    /// - Escudo Repulsor Atmosférico/Solar + Cinturão de Asteroides + Cometas Cósmicos de Pedra Preta com detecção contínua de impacto (-25% Escudo/Casco)
    /// - Salto de Buraco de Minhoca com velocidade crescente ao infinito (sem teto) limitada pelo Combustível de Dobra finito.
    /// </summary>
    public sealed class SpaceFlightPhysicsWorld
    {
        public const string CentralSunId = "sun_helios_anu";
        public const float EarthGravityG = 9.81f;
        public const float SunGravitationalParam = 14000f;
        public const float MaxPhysicsSubStep = 0.02f;
        /// <summary>Aumento de +1500% (16×) no espaçamento orbital para um mapa cósmico verdadeiramente gigantesco.</summary>
        public const float CosmicDistanceScaleMultiplier = 16.0f;
        public const float CosmicSystemPerimeterRadius = 22000f;

        public SpaceShipPhysicsState Ship { get; } = new SpaceShipPhysicsState();
        public List<CelestialBodyPhysicsState> Bodies { get; } = new List<CelestialBodyPhysicsState>();
        public List<AsteroidPhysicsBody> Asteroids { get; } = new List<AsteroidPhysicsBody>();
        public List<SpaceCometPhysicsBody> Comets { get; } = new List<SpaceCometPhysicsBody>();
        public SpaceFlightTelemetry Telemetry { get; private set; }
        public string SelectedTargetBodyId { get; private set; } = PlanetConquestManager.RecommendedFirstBasePlanetId;
        public float SimulationClockSeconds { get; private set; }

        public event Action<CelestialBodyPhysicsState> OnEnteredDockingOrbit;
        public event Action<float> OnCollisionImpact;
        public event Action<SpaceCometCollisionEvent> OnCometCollision;
        public event Action<CelestialBodyPhysicsState> OnWarpArrived;
        public event Action OnWarpFuelDepleted;

        private string _lastDockedBodyId = "";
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
            Asteroids.Clear();
            Comets.Clear();

            // 1. Sol Central Gigante (Centro de Massa do Sistema Estelar 16×)
            Bodies.Add(new CelestialBodyPhysicsState
            {
                BodyId = CentralSunId,
                Name = "Sol Hélios-ANU",
                IsStar = true,
                VisualPlanetIndex = 0,
                SurfaceRadius = 64f,
                AtmosphereRadius = 86f,
                DockingOrbitRadius = 0f,
                GravityWellRadius = 16000f,
                GravitationalParameter = SunGravitationalParam,
                SemiMajorAxis = 0f,
                Eccentricity = 0f,
                InclinationDeg = 0f,
                OrbitalAngleRad = 0f,
                AngularSpeedRadPerSec = 0f,
                Position = CosmicVec3.Zero,
                Velocity = CosmicVec3.Zero
            });

            // 2. Planetas da Campanha (distâncias ampliadas em +1500% = 16×: 928m até 5.088m!)
            int count = galaxy?.Planets != null ? galaxy.Planets.Count : 0;
            for (int i = 0; i < count; i++)
            {
                var p = galaxy.Planets[i];
                if (p == null) continue;

                float semiMajor = (58f + i * 26f) * CosmicDistanceScaleMultiplier;
                float ecc = 0.02f + (i % 4) * 0.025f;
                float incDeg = ((i % 2 == 0) ? 1f : -1f) * (2.5f + (i % 5) * 2.4f);
                float initialAngle = (i * 1.18f) + 0.35f;

                float keplerOmega = (float)(Math.Sqrt(SunGravitationalParam / (semiMajor * semiMajor * semiMajor)) * 0.14f);

                float surfaceR = p.Rarity == PlanetRarity.Legendary ? 9.5f
                               : p.Rarity == PlanetRarity.Rare ? 8.2f
                               : 7.0f;
                float muPlanet = surfaceR * surfaceR * 22f;

                var body = new CelestialBodyPhysicsState
                {
                    BodyId = p.PlanetId,
                    Name = p.Name,
                    IsStar = false,
                    VisualPlanetIndex = i + 1,
                    SurfaceRadius = surfaceR,
                    AtmosphereRadius = surfaceR + 3.2f,
                    DockingOrbitRadius = surfaceR + 18.0f,
                    GravityWellRadius = surfaceR + 52f,
                    GravitationalParameter = muPlanet,
                    SemiMajorAxis = semiMajor,
                    Eccentricity = ecc,
                    InclinationDeg = incDeg,
                    OrbitalAngleRad = initialAngle,
                    AngularSpeedRadPerSec = keplerOmega
                };
                EvaluateKeplerPositionAndVelocity(body);
                Bodies.Add(body);
            }

            // 2b. Planetas Extras do Cosmos (15 mundos espalhados em +1500% = 16×: 1,5 km até > 11,2 km do Sol!)
            var extraPlanets = new (string Id, string Name, int VisualIdx, float Radius)[]
            {
                ("cosmos_planet_12", "Vespera Prime",      12, 7.6f),
                ("cosmos_planet_13", "Kaelor Abissal",     13, 8.4f),
                ("cosmos_planet_14", "Orbe de Obsidiana",  14, 7.2f),
                ("cosmos_planet_15", "Zefíria IV",         15, 8.0f),
                ("cosmos_planet_16", "Cinturão de Ágata",  16, 7.5f),
                ("cosmos_planet_17", "Nébula Draconis",    17, 9.2f),
                ("cosmos_planet_18", "Tálassa Gelada",     18, 8.6f),
                ("cosmos_planet_19", "Forja de Éter",      19, 7.8f),
                ("cosmos_planet_20", "Santuário de Jade",  20, 8.3f),
                ("cosmos_planet_21", "Escarpa Carmesim",   21, 7.4f),
                ("cosmos_planet_22", "Aurelia Nova",       22, 8.8f),
                ("cosmos_planet_23", "Bastião de Quartzo", 23, 7.9f),
                ("cosmos_planet_24", "Horizonte Cinza",    24, 9.0f),
                ("cosmos_planet_25", "Trono das Estrelas", 25, 9.6f),
                ("cosmos_planet_jupiter", "Júpiter Titã",  26, 13.5f)
            };
            var cosmosRng = new Random(seed ^ 0x3C7E9);
            for (int j = 0; j < extraPlanets.Length; j++)
            {
                var ep = extraPlanets[j];
                // Espalha em todas as direções do cosmos gigante (órbitas intermediárias e exteriores, +Y e -Y 3D)
                float semiMajor = (95f + j * 42f + (float)(cosmosRng.NextDouble() * 18.0)) * CosmicDistanceScaleMultiplier;
                float ecc = 0.03f + (j % 4) * 0.02f;
                float incDeg = ((j % 2 == 0) ? 1f : -1f) * (5f + (j % 6) * 3.0f);
                float initialAngle = (float)(cosmosRng.NextDouble() * Math.PI * 2.0);
                float keplerOmega = (float)(Math.Sqrt(SunGravitationalParam / (semiMajor * semiMajor * semiMajor)) * 0.11f);
                float muPlanet = ep.Radius * ep.Radius * 22f;

                var body = new CelestialBodyPhysicsState
                {
                    BodyId = ep.Id,
                    Name = ep.Name,
                    IsStar = false,
                    VisualPlanetIndex = ep.VisualIdx,
                    SurfaceRadius = ep.Radius,
                    AtmosphereRadius = ep.Radius + 3.5f,
                    DockingOrbitRadius = ep.Radius + 19.0f,
                    GravityWellRadius = ep.Radius + 56f,
                    GravitationalParameter = muPlanet,
                    SemiMajorAxis = semiMajor,
                    Eccentricity = ecc,
                    InclinationDeg = incDeg,
                    OrbitalAngleRad = initialAngle,
                    AngularSpeedRadPerSec = keplerOmega
                };
                EvaluateKeplerPositionAndVelocity(body);
                Bodies.Add(body);
            }

            // 3. Cinturão de Asteroides Físicos (escalado junto com o sistema 16×: 2,1 km .. 2,65 km do Sol)
            var rng = new Random(seed ^ 0x5A3F1);
            const int asteroidCount = 84;
            for (int i = 0; i < asteroidCount; i++)
            {
                float r = (132f + (float)rng.NextDouble() * 34f) * CosmicDistanceScaleMultiplier;
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float yOff = (float)((rng.NextDouble() * 2.0 - 1.0) * 96.0);
                float rad = 1.6f + (float)rng.NextDouble() * 3.4f;
                float omega = (float)(Math.Sqrt(SunGravitationalParam / (r * r * r)) * 0.14f);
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
        }

        public CelestialBodyPhysicsState GetBody(string bodyId)
        {
            if (string.IsNullOrWhiteSpace(bodyId)) return null;
            for (int i = 0; i < Bodies.Count; i++)
            {
                if (string.Equals(Bodies[i].BodyId, bodyId, StringComparison.OrdinalIgnoreCase))
                    return Bodies[i];
            }
            return null;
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

        public bool HasEnoughWarpFuelToEngage => Ship.WarpFuel >= Ship.WarpFuelMinToEngage;

        public float ComputeCurrentWarpFuelBurnRate()
        {
            if (!Ship.WarpActive) return 0f;
            float baseScale = Math.Max(120f, Ship.MaxWarpSpeed);
            float speedRatio = Math.Max(0f, Ship.Velocity.Magnitude / baseScale);
            return Math.Max(0.5f, Ship.WarpFuelBurnBasePerSec + (float)Math.Log(1.0 + speedRatio * 2.5) * Ship.WarpFuelBurnSpeedScale * 2.4f);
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

            Ship.WarpActive = true;
            Ship.WarpMode = SpaceWarpMode.Directional;
            Ship.WarpTargetBodyId = "";
            Ship.WarpHeadingWorld = dir;
            Ship.WarpElapsedSeconds = 0f;
            Ship.WarpEngageGraceTimer = 0.38f;
            Ship.WarpTurnBendX = 0f;
            Ship.WarpTurnBendY = 0f;
            Ship.OrbitMatchActive = false;
            Ship.OrbitMatchBodyId = "";
            Ship.LocalAngularVelocity = CosmicVec3.Zero;

            // Impulso imediato de entrada no horizonte de eventos (cresce ao infinito sem teto enquanto houver combustível!)
            float launchSpeed = Math.Max(Ship.Velocity.Magnitude, 180f);
            Ship.Velocity = dir * launchSpeed;
            Ship.WarpSpeedPeakReached = launchSpeed;

            message = $"Buraco de Minhoca engajado (velocidade ∞ · Comb. {Ship.WarpFuel:0}/{Ship.MaxWarpFuel:0} · [TAB] ou [X] sair)";
            return true;
        }

        public void DisengageWarp()
        {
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
                float exitCap = Math.Max(Ship.MaxNormalSpeed, 85f) * 1.05f;
                if (Ship.Velocity.Magnitude > exitCap)
                    Ship.Velocity = Ship.Velocity.Normalized * exitCap;
            }
        }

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
            message = $"Sincronia Orbital ativada ao redor de {dom.Name}!";
            return true;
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
            }
        }

        private void StepSingleSubstep(SpaceFlightControlInput input, float dt)
        {
            SimulationClockSeconds += dt;

            // 1. Atualiza órbitas Keplerianas de todos os planetas e do cinturão de asteroides
            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                if (b.IsStar) continue;
                b.OrbitalAngleRad += b.AngularSpeedRadPerSec * dt;
                EvaluateKeplerPositionAndVelocity(b);
            }

            for (int i = 0; i < Asteroids.Count; i++)
            {
                var ast = Asteroids[i];
                ast.OrbitAngleRad += ast.OrbitAngularSpeed * dt;
                UpdateAsteroidKinematics(ast);
            }

            UpdateCosmicComets(dt);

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
                    if (Bodies.Count > 0 && Bodies[0].IsStar && CosmicVec3.Distance(Ship.Position, Bodies[0].Position) <= Bodies[0].AtmosphereRadius + 160f)
                    {
                        regenMult = 3.0f;
                    }
                    else
                    {
                        var nearPlanet = FindDominantPlanet(Ship.Position, out float distP);
                        if (nearPlanet != null && distP <= nearPlanet.DockingOrbitRadius * 1.35f)
                            regenMult = 2.0f;
                    }
                    float regenRate = Math.Max(0f, Ship.WarpFuelPassiveRegenPerSec) * regenMult;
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
            // - Em Dobra guiada para Planeta, respeita a janela de graça inicial; depois, comando manual intencional cancela.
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
            if (manualLinearInput && Ship.OrbitMatchActive)
                Ship.OrbitMatchActive = false;

            // 2. Gravitação Universal de Newton: soma do Sol + planetas dentro da sua Esfera de Influência
            CosmicVec3 gravityAccel = ComputeTotalGravityAcceleration(Ship.Position);
            Ship.LastGravityAcceleration = gravityAccel;

            CosmicVec3 thrustAccel = CosmicVec3.Zero;

            if (Ship.WarpActive)
            {
                thrustAccel = StepWarpGuidance(input, dt);
                // Durante Dobra Quântica, o campo de dobra compensa a gravidade ambiente
                gravityAccel = gravityAccel * 0.08f;
            }
            else
            {
                // 3. Dinâmica Rotacional 3D (Pitch / Yaw / Roll sem gimbal lock)
                StepAttitudeDynamics(input, dt);

                if (Ship.OrbitMatchActive)
                {
                    thrustAccel = StepOrbitMatchGuidance(gravityAccel, dt);
                }
                else
                {
                    // 4. Propulsores 6-DOF (2ª Lei de Newton: a = F / m)
                    bool usingBoost = input.Afterburner && Ship.BoostEnergy > 0.02f &&
                                      (input.ThrottleForward > 0.05f || Math.Abs(input.StrafeRight) > 0.05f || Math.Abs(input.StrafeUp) > 0.05f);
                    if (usingBoost)
                        Ship.BoostEnergy = Math.Max(0f, Ship.BoostEnergy - Ship.BoostDrainPerSec * dt);
                    else
                        Ship.BoostEnergy = Math.Min(1f, Ship.BoostEnergy + Ship.BoostRegenPerSec * dt);

                    float boostMult = usingBoost ? Ship.AfterburnerMultiplier : 1.0f;
                    float fwdForce = input.ThrottleForward >= 0f
                        ? input.ThrottleForward * Ship.MainThrustForce * boostMult
                        : input.ThrottleForward * Ship.RetroThrustForce;
                    float rightForce = input.StrafeRight * Ship.StrafeThrustForce * (usingBoost ? 1.35f : 1f);
                    float upForce = input.StrafeUp * Ship.StrafeThrustForce * (usingBoost ? 1.35f : 1f);

                    CosmicVec3 forceWorld =
                        Ship.Orientation.Forward * fwdForce +
                        Ship.Orientation.Right * rightForce +
                        Ship.Orientation.Up * upForce;

                    thrustAccel = forceWorld * (1f / Math.Max(0.1f, Ship.Mass));
                    Ship.CurrentThrottleNormalized = Math.Min(1.4f, Math.Max(0f, Math.Abs(input.ThrottleForward) * (usingBoost ? 1.35f : 1f)));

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
                        if (!manualLinearInput)
                        {
                            // Contra-empuxo suave para estacionar na órbita
                            thrustAccel = thrustAccel - relVel * Ship.FlightAssistLinearDamp;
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
            CosmicVec3 totalAccel = thrustAccel + gravityAccel;
            Ship.LastTotalAcceleration = totalAccel;
            Ship.Velocity = Ship.Velocity + totalAccel * dt;

            // Motor convencional tem teto iônico; em Dobra de Buraco de Minhoca NÃO EXISTE teto de velocidade (cresce ao infinito)!
            float curSpeed = Ship.Velocity.Magnitude;
            if (Ship.WarpActive)
            {
                if (curSpeed > Ship.WarpSpeedPeakReached)
                    Ship.WarpSpeedPeakReached = curSpeed;
            }
            else
            {
                float speedLimit = input.Afterburner && Ship.BoostEnergy > 0.02f ? Ship.MaxBoostSpeed : Ship.MaxNormalSpeed;
                if (curSpeed > speedLimit)
                    Ship.Velocity = Ship.Velocity.Normalized * speedLimit;
            }

            CosmicVec3 prevShipPos = Ship.Position;
            CosmicVec3 deltaPos = Ship.Velocity * dt;
            Ship.Position = Ship.Position + deltaPos;
            Ship.TotalDistanceFlown += deltaPos.Magnitude;

            // 6. Colisões físicas: Escudo Repulsor Planetário/Solar + Cinturão de Asteroides + Cometas Cósmicos (-25%)
            ResolveCelestialRepulsorCollisions();
            ResolveAsteroidCollisions();
            ResolveCometCollisions(prevShipPos);

            // 7. Telemetria & Gatilhos de Entrada em Órbita
            UpdateTelemetry(dt);
        }

        private void StepAttitudeDynamics(SpaceFlightControlInput input, float dt)
        {
            float pitchAcc = input.Pitch * Ship.PitchAccelRad;
            float yawAcc = input.Yaw * Ship.YawAccelRad;
            float rollAcc = input.Roll * Ship.RollAccelRad;

            float damp = Ship.FlightAssistEnabled ? Ship.FlightAssistAngularDamp : Ship.PureNewtonAngularDamp;

            Ship.LocalAngularVelocity = new CosmicVec3(
                StepAxisAngular(Ship.LocalAngularVelocity.X, pitchAcc, damp, Ship.MaxAngularSpeedRad, dt),
                StepAxisAngular(Ship.LocalAngularVelocity.Y, yawAcc, damp, Ship.MaxAngularSpeedRad, dt),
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

            var target = GetBody(Ship.WarpTargetBodyId);
            if (target == null)
            {
                DisengageWarp();
                return CosmicVec3.Zero;
            }

            CosmicVec3 toTarget = target.Position - Ship.Position;
            float dist = toTarget.Magnitude;
            float arriveRadius = target.DockingOrbitRadius * 0.92f;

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
            float bendLerp = Math.Min(1f, dt * 6.5f);
            Ship.WarpTurnBendX += (Math.Max(-1f, Math.Min(1f, bendRight * 1.6f)) - Ship.WarpTurnBendX) * bendLerp;
            Ship.WarpTurnBendY += (Math.Max(-1f, Math.Min(1f, bendUp * 1.6f)) - Ship.WarpTurnBendY) * bendLerp;

            CosmicQuat desiredRot = CosmicQuat.LookRotation(dir, new CosmicVec3(0f, 1f, 0f));
            Ship.Orientation = CosmicQuat.Slerp(Ship.Orientation, desiredRot, Math.Min(1f, dt * 7.5f));
            Ship.LocalAngularVelocity = new CosmicVec3(0f, bendRight * 1.15f, 0f);

            // Aceleração crescente ao infinito (zero limite de velocidade!) + detecção contínua de chegada orbital
            float baseScale = Math.Max(120f, Ship.MaxWarpSpeed);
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

            // Desvio tangencial suave da coroa do Sol Central durante a dobra
            if (Bodies.Count > 0 && Bodies[0].IsStar)
            {
                var sun = Bodies[0];
                CosmicVec3 fromSun = Ship.Position - sun.Position;
                float distSun = fromSun.Magnitude;
                float safeSunR = sun.AtmosphereRadius + 30f;
                if (distSun < safeSunR && distSun > 0.01f)
                {
                    CosmicVec3 outNormal = fromSun.Normalized;
                    float towardSun = CosmicQuat.Dot(heading, outNormal);
                    if (towardSun < 0.25f)
                        heading = (heading + outNormal * ((0.35f - towardSun) * 2.2f * dt * 8f)).Normalized;
                }
            }

            // Acoplagem automática segura se o túnel cruzar diretamente a órbita de algum planeta à frente
            if (Ship.WarpElapsedSeconds > 0.55f)
            {
                for (int i = 0; i < Bodies.Count; i++)
                {
                    var b = Bodies[i];
                    if (b == null || b.IsStar) continue;
                    CosmicVec3 toBody = b.Position - Ship.Position;
                    float dist = toBody.Magnitude;
                    if (dist <= b.DockingOrbitRadius * 1.02f && dist > 0.01f && CosmicQuat.Dot(toBody.Normalized, heading) > 0.15f)
                    {
                        Ship.Velocity = b.Velocity;
                        Ship.LocalAngularVelocity = CosmicVec3.Zero;
                        SelectedTargetBodyId = b.BodyId;
                        DisengageWarp();
                        Ship.OrbitMatchActive = true;
                        Ship.OrbitMatchBodyId = b.BodyId;
                        OnWarpArrived?.Invoke(b);
                        return CosmicVec3.Zero;
                    }
                }
            }

            Ship.WarpHeadingWorld = heading;

            // Suaviza o fator de dobra visual do túnel 3D conforme o piloto curva dentro do buraco de minhoca
            float bendLerp = Math.Min(1f, dt * 6.5f);
            Ship.WarpTurnBendX += (yawCmd - Ship.WarpTurnBendX) * bendLerp;
            Ship.WarpTurnBendY += (-pitchCmd - Ship.WarpTurnBendY) * bendLerp;

            CosmicQuat desiredRot = CosmicQuat.LookRotation(heading, Ship.Orientation.Up);
            Ship.Orientation = CosmicQuat.Slerp(Ship.Orientation, desiredRot, Math.Min(1f, dt * 9.5f));
            Ship.LocalAngularVelocity = new CosmicVec3(pitchCmd * 0.9f, yawCmd * 1.35f, input.Roll * 1.1f);

            // Velocidade da Dobra CRESCENTE AO INFINITO (zero teto de velocidade; limitada apenas pelo Combustível de Dobra!)
            float baseScale = Math.Max(120f, Ship.MaxWarpSpeed);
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
            float desiredDist = Math.Max(body.AtmosphereRadius + 4.5f, body.DockingOrbitRadius * 0.85f);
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

                // Suavização Plummer no núcleo para evitar singularidade infinita
                float softenSq = (b.SurfaceRadius * 0.7f) * (b.SurfaceRadius * 0.7f);
                float denom = (float)Math.Pow(distSq + softenSq, 1.5);
                // Para o Sol, escala de gravidade jogável para não puxar demais à distância
                float scale = b.IsStar ? 0.32f : 1.0f;
                float factor = (b.GravitationalParameter * scale) / Math.Max(0.001f, denom);
                total = total + toBody * factor;
            }
            return total;
        }

        private CosmicVec3 GetReferenceFrameVelocity(CosmicVec3 worldPos)
        {
            var dom = FindDominantPlanet(worldPos, out float dist);
            if (dom != null && dist <= dom.GravityWellRadius)
                return dom.Velocity;
            return CosmicVec3.Zero;
        }

        private void ResolveCelestialRepulsorCollisions()
        {
            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                CosmicVec3 diff = Ship.Position - b.Position;
                float dist = diff.Magnitude;
                float minAllowed = b.AtmosphereRadius;
                if (dist < minAllowed)
                {
                    CosmicVec3 normal = dist > 0.001f ? diff.Normalized : new CosmicVec3(0f, 1f, 0f);
                    Ship.Position = b.Position + normal * minAllowed;

                    CosmicVec3 relVel = Ship.Velocity - b.Velocity;
                    float vn = CosmicQuat.Dot(relVel, normal);
                    if (vn < 0f)
                    {
                        float bounce = 0.45f;
                        CosmicVec3 impulse = normal * (-(1f + bounce) * vn);
                        Ship.Velocity = Ship.Velocity + impulse;
                        float mag = impulse.Magnitude;
                        if (mag > Ship.LastCollisionImpulse)
                            Ship.LastCollisionImpulse = mag;
                        if (mag > 4f)
                            OnCollisionImpact?.Invoke(mag);
                    }
                }
            }
        }

        private void ResolveAsteroidCollisions()
        {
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
                    if (imp > 2.5f)
                        OnCollisionImpact?.Invoke(imp);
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

        private CelestialBodyPhysicsState FindDominantPlanet(CosmicVec3 pos, out float closestDist)
        {
            CelestialBodyPhysicsState best = null;
            closestDist = float.MaxValue;
            for (int i = 0; i < Bodies.Count; i++)
            {
                var b = Bodies[i];
                if (b.IsStar) continue;
                float d = CosmicVec3.Distance(pos, b.Position);
                if (d < closestDist)
                {
                    closestDist = d;
                    best = b;
                }
            }
            return best;
        }

        private void UpdateTelemetry(float dt)
        {
            var domPlanet = FindDominantPlanet(Ship.Position, out float distPlanet);
            var sun = Bodies.Count > 0 ? Bodies[0] : null;
            float distSun = sun != null ? CosmicVec3.Distance(Ship.Position, sun.Position) : 999f;

            var dom = (domPlanet != null && distPlanet <= domPlanet.GravityWellRadius) ? domPlanet : sun;
            float domDist = dom == domPlanet ? distPlanet : distSun;
            CosmicVec3 domVel = dom != null ? dom.Velocity : CosmicVec3.Zero;
            float relSpeed = (Ship.Velocity - domVel).Magnitude;

            float mu = dom != null ? dom.GravitationalParameter : SunGravitationalParam;
            float safeR = Math.Max(1f, domDist);
            float vOrb = (float)Math.Sqrt(mu / safeR);
            float vEsc = (float)Math.Sqrt(2f * mu / safeR);

            // Força G sentida pela tripulação = |aceleração própria (empuxo)| / 9.81
            CosmicVec3 properAccel = Ship.LastTotalAcceleration - Ship.LastGravityAcceleration;
            float gForce = properAccel.Magnitude / EarthGravityG;

            bool inDockOrbit = domPlanet != null && distPlanet <= domPlanet.DockingOrbitRadius;
            bool inAtmoWarn = domPlanet != null && distPlanet <= domPlanet.AtmosphereRadius + 3.5f;
            bool inSolarHeat = sun != null && distSun <= sun.AtmosphereRadius + 14f;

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

            Telemetry = new SpaceFlightTelemetry
            {
                SpeedMetersPerSec = Ship.Velocity.Magnitude,
                GForce = gForce,
                GravityPullMetersPerSec2 = Ship.LastGravityAcceleration.Magnitude,
                DominantBodyId = dom != null ? dom.BodyId : "",
                DominantBodyName = dom != null ? dom.Name : "Espaço Profundo",
                DistanceToDominantBody = domDist,
                RelativeSpeedToDominantBody = relSpeed,
                CircularOrbitalVelocity = vOrb,
                EscapeVelocity = vEsc,
                IsInDockingOrbit = inDockOrbit,
                IsInAtmosphereWarning = inAtmoWarn,
                IsInSolarHeatZone = inSolarHeat,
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
                float semiMajor = 1450f + i * 740f + (float)(_cometSectorRng.NextDouble() * 340.0);
                float ecc = 0.36f + (float)(_cometSectorRng.NextDouble() * 0.28);
                float semiMinor = semiMajor * (float)Math.Sqrt(Math.Max(0.12f, 1f - ecc * ecc));
                float incRad = (float)((((i % 2 == 0) ? 1.0 : -1.0) * (7.0 + _cometSectorRng.NextDouble() * 19.0)) * Math.PI / 180.0);
                float yawRad = (float)(_cometSectorRng.NextDouble() * Math.PI * 2.0);
                float phaseRad = (float)(_cometSectorRng.NextDouble() * Math.PI * 2.0);
                float radius = 4.6f + (float)(_cometSectorRng.NextDouble() * 3.6);
                float targetSpeed = 76f + (float)(_cometSectorRng.NextDouble() * 68.0);
                float omega = targetSpeed / Math.Max(400f, semiMajor);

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
                    comet.OrbitPhaseRad += 0.85f;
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
                        comet.OrbitPhaseRad += 0.65f;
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
                    comet.OrbitPhaseRad += comet.OrbitAngularSpeed * dt;
                    EvaluateCometEllipticalKinematics(comet);
                }
            }
        }

        private static void EvaluateCometEllipticalKinematics(SpaceCometPhysicsBody comet)
        {
            if (comet == null) return;
            float a = Math.Max(200f, comet.OrbitSemiMajor);
            float b = Math.Max(120f, comet.OrbitSemiMinor);
            float focusOffset = a * comet.OrbitEccentricity * 0.65f;

            float cosP = (float)Math.Cos(comet.OrbitPhaseRad);
            float sinP = (float)Math.Sin(comet.OrbitPhaseRad);
            float cosInc = (float)Math.Cos(comet.OrbitInclinationRad);
            float sinInc = (float)Math.Sin(comet.OrbitInclinationRad);
            float cosYaw = (float)Math.Cos(comet.OrbitYawRad);
            float sinYaw = (float)Math.Sin(comet.OrbitYawRad);

            // Plano orbital local -> inclinação -> rotação orbital Y
            float lx = cosP * a - focusOffset;
            float lz = sinP * b;
            float ix = lx;
            float iy = lz * sinInc;
            float iz = lz * cosInc;

            comet.Position = new CosmicVec3(
                ix * cosYaw - iz * sinYaw,
                iy,
                ix * sinYaw + iz * cosYaw);

            // Derivada exata dP/dt = dP/dtheta * omega
            float w = comet.OrbitAngularSpeed;
            float dlx = -sinP * a * w;
            float dlz = cosP * b * w;
            float dix = dlx;
            float diy = dlz * sinInc;
            float diz = dlz * cosInc;

            comet.Velocity = new CosmicVec3(
                dix * cosYaw - diz * sinYaw,
                diy,
                dix * sinYaw + diz * cosYaw);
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

        public static void EvaluateKeplerPositionAndVelocity(CelestialBodyPhysicsState body)
        {
            if (body == null || body.IsStar || body.SemiMajorAxis <= 0.01f)
            {
                if (body != null)
                {
                    body.Position = CosmicVec3.Zero;
                    body.Velocity = CosmicVec3.Zero;
                }
                return;
            }

            float a = body.SemiMajorAxis;
            float e = Math.Max(0f, Math.Min(0.35f, body.Eccentricity));
            float b = a * (float)Math.Sqrt(1f - e * e);
            float incRad = body.InclinationDeg * (float)(Math.PI / 180.0);
            float cosA = (float)Math.Cos(body.OrbitalAngleRad);
            float sinA = (float)Math.Sin(body.OrbitalAngleRad);
            float sinInc = (float)Math.Sin(incRad);

            body.Position = new CosmicVec3(
                cosA * a - (a * e * 0.45f),
                sinA * a * sinInc,
                sinA * b);

            // Derivada exata dP/dt = dP/dtheta * omega
            float w = body.AngularSpeedRadPerSec;
            body.Velocity = new CosmicVec3(
                -sinA * a * w,
                cosA * a * sinInc * w,
                cosA * b * w);
        }

        private static void UpdateAsteroidKinematics(AsteroidPhysicsBody ast)
        {
            float c = (float)Math.Cos(ast.OrbitAngleRad);
            float s = (float)Math.Sin(ast.OrbitAngleRad);
            ast.Position = new CosmicVec3(c * ast.OrbitRadius, ast.OrbitYOffset, s * ast.OrbitRadius);
            ast.Velocity = new CosmicVec3(-s * ast.OrbitRadius * ast.OrbitAngularSpeed, 0f, c * ast.OrbitRadius * ast.OrbitAngularSpeed);
        }
    }
}
