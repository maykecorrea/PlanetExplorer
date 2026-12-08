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
        public float MaxWarpSpeed = 420f;

        // Modos de voo
        public bool FlightAssistEnabled = true;   // true = amortecimento RCS suave; false = Newtoniano Puro (zero atrito no vácuo!)
        public float FlightAssistLinearDamp = 2.6f;
        public float FlightAssistAngularDamp = 6.2f;
        public float PureNewtonAngularDamp = 0.65f;

        // Energia de pós-combustão (0..1)
        public float BoostEnergy = 1.0f;
        public float BoostDrainPerSec = 0.24f;
        public float BoostRegenPerSec = 0.16f;

        // Piloto de Dobra Quântica & Sincronia Orbital
        public bool WarpActive;
        public string WarpTargetBodyId = "";
        public bool OrbitMatchActive;
        public string OrbitMatchBodyId = "";

        // Leituras instantâneas do último passo físico
        public CosmicVec3 LastTotalAcceleration;
        public CosmicVec3 LastGravityAcceleration;
        public float LastCollisionImpulse;
        public float CurrentThrottleNormalized;
        public float TotalDistanceFlown;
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
        public bool OrbitMatchActive;
        public float BoostEnergy01;
        public string TargetPlanetId;
        public string TargetPlanetName;
        public float DistanceToTargetPlanet;
    }

    /// <summary>
    /// Simulação física 3D completa do Mapa Espacial de Planet Discover (100% pura em Core):
    /// - 1ª e 2ª Leis de Newton (inércia real 6-DOF, F = m·a, modo Assistido vs. Newtoniano Puro sem atrito)
    /// - Lei da Gravitação Universal (F = G·M/r²) do Sol Central e de todos os 11 planetas em órbitas Keplerianas (3ª Lei)
    /// - Velocidade Orbital Circular, Velocidade de Escape, Força G e Sincronia Orbital (Match-Orbit)
    /// - Escudo Repulsor Atmosférico/Solar + Cinturão de Asteroides com colisão elástica 3D
    /// - Salto de Dobra Quântica com alinhamento automático e desaceleração na órbita do planeta destino.
    /// </summary>
    public sealed class SpaceFlightPhysicsWorld
    {
        public const string CentralSunId = "sun_helios_anu";
        public const float EarthGravityG = 9.81f;
        public const float SunGravitationalParam = 14000f;
        public const float MaxPhysicsSubStep = 0.02f;

        public SpaceShipPhysicsState Ship { get; } = new SpaceShipPhysicsState();
        public List<CelestialBodyPhysicsState> Bodies { get; } = new List<CelestialBodyPhysicsState>();
        public List<AsteroidPhysicsBody> Asteroids { get; } = new List<AsteroidPhysicsBody>();
        public SpaceFlightTelemetry Telemetry { get; private set; }
        public string SelectedTargetBodyId { get; private set; } = PlanetConquestManager.RecommendedFirstBasePlanetId;
        public float SimulationClockSeconds { get; private set; }

        public event Action<CelestialBodyPhysicsState> OnEnteredDockingOrbit;
        public event Action<float> OnCollisionImpact;
        public event Action<CelestialBodyPhysicsState> OnWarpArrived;

        private string _lastDockedBodyId = "";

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

            // 1. Sol Central (Centro de Massa do Sistema)
            Bodies.Add(new CelestialBodyPhysicsState
            {
                BodyId = CentralSunId,
                Name = "Sol Hélios-ANU",
                IsStar = true,
                VisualPlanetIndex = 0,
                SurfaceRadius = 18f,
                AtmosphereRadius = 26f,
                DockingOrbitRadius = 0f,
                GravityWellRadius = 460f,
                GravitationalParameter = SunGravitationalParam,
                SemiMajorAxis = 0f,
                Eccentricity = 0f,
                InclinationDeg = 0f,
                OrbitalAngleRad = 0f,
                AngularSpeedRadPerSec = 0f,
                Position = CosmicVec3.Zero,
                Velocity = CosmicVec3.Zero
            });

            // 2. Planetas da Campanha + Novos Planetas Espalhados por Todo o Cosmos (26 mundos 3D)
            int count = galaxy?.Planets != null ? galaxy.Planets.Count : 0;
            for (int i = 0; i < count; i++)
            {
                var p = galaxy.Planets[i];
                if (p == null) continue;

                float semiMajor = 58f + i * 26f;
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

            // 2b. Planetas Extras do Cosmos (modelos 12..25 + Júpiter espalhados em 3D pelo sistema inteiro)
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
                // Espalha em todas as direções do cosmos (órbitas intermediárias e exteriores, +Y e -Y 3D)
                float semiMajor = 95f + j * 42f + (float)(cosmosRng.NextDouble() * 18.0);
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

            // 3. Cinturão de Asteroides Físicos (entre o 3º e 5º planeta)
            var rng = new Random(seed ^ 0x5A3F1);
            const int asteroidCount = 84;
            for (int i = 0; i < asteroidCount; i++)
            {
                float r = 132f + (float)rng.NextDouble() * 34f;
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float yOff = (float)((rng.NextDouble() * 2.0 - 1.0) * 14.0);
                float rad = 1.2f + (float)rng.NextDouble() * 2.8f;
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
            Ship.OrbitMatchActive = false;
            SelectedTargetBodyId = body.BodyId;
        }

        public void ToggleFlightAssist()
        {
            Ship.FlightAssistEnabled = !Ship.FlightAssistEnabled;
        }

        public bool TryEngageWarpToTarget(out string message)
        {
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
            Ship.WarpActive = true;
            Ship.WarpTargetBodyId = target.BodyId;
            Ship.OrbitMatchActive = false;
            message = $"Dobra Quântica engajada rumo a {target.Name} ({dist:0} m)!";
            return true;
        }

        public void DisengageWarp()
        {
            Ship.WarpActive = false;
            Ship.WarpTargetBodyId = "";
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

            Ship.WarpActive = false;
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

            // Se o jogador der comando manual de aceleração/freio, cancela Warp ou Match-Orbit
            bool manualLinearInput = Math.Abs(input.ThrottleForward) > 0.08f
                                  || Math.Abs(input.StrafeRight) > 0.08f
                                  || Math.Abs(input.StrafeUp) > 0.08f
                                  || input.Brake;
            if (manualLinearInput && Ship.WarpActive)
                DisengageWarp();
            if (manualLinearInput && Ship.OrbitMatchActive)
                Ship.OrbitMatchActive = false;

            // 2. Gravitação Universal de Newton: soma do Sol + planetas dentro da sua Esfera de Influência
            CosmicVec3 gravityAccel = ComputeTotalGravityAcceleration(Ship.Position);
            Ship.LastGravityAcceleration = gravityAccel;

            CosmicVec3 thrustAccel = CosmicVec3.Zero;

            if (Ship.WarpActive)
            {
                thrustAccel = StepWarpGuidance(dt);
                // Durante Dobra Quântica, o campo de dobra compensa a gravidade ambiente
                gravityAccel = gravityAccel * 0.1f;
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

            // Teto relativístico do motor
            float speedLimit = Ship.WarpActive
                ? Ship.MaxWarpSpeed
                : (input.Afterburner && Ship.BoostEnergy > 0.02f ? Ship.MaxBoostSpeed : Ship.MaxNormalSpeed);
            float curSpeed = Ship.Velocity.Magnitude;
            if (curSpeed > speedLimit)
                Ship.Velocity = Ship.Velocity.Normalized * speedLimit;

            CosmicVec3 deltaPos = Ship.Velocity * dt;
            Ship.Position = Ship.Position + deltaPos;
            Ship.TotalDistanceFlown += deltaPos.Magnitude;

            // 6. Colisões físicas: Escudo Repulsor Planetário/Solar + Cinturão de Asteroides
            ResolveCelestialRepulsorCollisions();
            ResolveAsteroidCollisions();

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

        private CosmicVec3 StepWarpGuidance(float dt)
        {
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
            CosmicQuat desiredRot = CosmicQuat.LookRotation(dir, new CosmicVec3(0f, 1f, 0f));
            Ship.Orientation = CosmicQuat.Slerp(Ship.Orientation, desiredRot, Math.Min(1f, dt * 7.5f));
            Ship.LocalAngularVelocity = CosmicVec3.Zero;

            float desiredSpeed = Math.Min(Ship.MaxWarpSpeed, Math.Max(36f, (dist - arriveRadius) * 2.4f));
            CosmicVec3 desiredVel = dir * desiredSpeed + target.Velocity;
            Ship.CurrentThrottleNormalized = 1.4f;
            return (desiredVel - Ship.Velocity) * 6.0f;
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
                OrbitMatchActive = Ship.OrbitMatchActive,
                BoostEnergy01 = Ship.BoostEnergy,
                TargetPlanetId = target != null ? target.BodyId : "",
                TargetPlanetName = target != null ? target.Name : "Nenhum",
                DistanceToTargetPlanet = targetDist
            };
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
