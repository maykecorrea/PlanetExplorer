using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Piloto Automático do Mapa do Universo: clique num planeta -> a Nave-Mãe voa sozinha no cruzeiro iônico (85 m/s base,
    /// sem dobra/turbo), desvia de planetas/Sol/buracos negros e, ao chegar na órbita de acoplagem, ENTRA no planeta
    /// pelo mesmo fluxo do [F]/Radar. Comando manual ou nova seleção cancela/substitui. [TAB] continua dobrando até o alvo.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public struct StarMapEnemyBlip
        {
            public float X;
            public float Z;
            public bool IsBoss;
            public bool IsRoamer;
            public bool IsSpaceMonster;
            public string AccentHex;
        }

        public SpaceAutopilotPhase AutopilotPhase { get; private set; } = SpaceAutopilotPhase.Idle;
        public string AutopilotTargetBodyId { get; private set; }
        public bool IsAutopilotEngaged => AutopilotPhase == SpaceAutopilotPhase.Cruising || AutopilotPhase == SpaceAutopilotPhase.WarpTransit;
        public float AutopilotEtaSeconds { get; private set; }
        public float AutopilotDistanceToArrival { get; private set; }

        /// <summary>Alvo escolhido explicitamente pelo jogador no Mapa do Universo: o [TAB] parado dobra até ele (e não até a Base).</summary>
        public string PlayerChosenWarpTargetId { get; private set; }

        /// <summary>O Mapa expandido ([M]) pede o cursor livre enquanto estiver aberto.</summary>
        public bool StarMapWantsCursor { get; set; }

        private SpaceFlightControlInput _lastManualPilotInput;
        private float _lastMouseSteerMagnitude;
        private float _autopilotManualCancelGraceTimer;
        private readonly List<AutopilotObstacle> _autopilotObstacles = new List<AutopilotObstacle>(48);

        /// <summary>Seleciona o planeta e liga o piloto automático rumo a ele (substitui qualquer rota anterior).</summary>
        public bool EngageAutopilotToBody(string bodyId)
        {
            if (PhysicsWorld == null || string.IsNullOrEmpty(bodyId)) return false;
            var body = PhysicsWorld.GetBody(bodyId);
            if (body == null || body.IsStar) return false;

            PhysicsWorld.SelectTargetBody(bodyId);
            PlayerChosenWarpTargetId = bodyId;

            float dist = CosmicVec3.Distance(PhysicsWorld.Ship.Position, body.Position);
            float arrive = SpaceAutopilotRules.ComputeArrivalRadius(body.DockingOrbitRadius, body.SurfaceRadius);
            if (!PhysicsWorld.Ship.WarpActive && SpaceAutopilotRules.HasArrived(dist, arrive))
            {
                // Já está na órbita: entra direto
                CancelAutopilot(silent: true);
                TryEnterPlanetFromRadarOrOrbit(bodyId);
                return true;
            }

            // Dobra em curso para outro destino (livre/base/buraco negro): sai dela para seguir a nova rota
            if (PhysicsWorld.Ship.WarpActive && !IsWarpHeadingTo(bodyId))
            {
                PhysicsWorld.DisengageWarp();
                TriggerWormholeExitBurst();
            }

            AutopilotTargetBodyId = bodyId;
            AutopilotPhase = PhysicsWorld.Ship.WarpActive ? SpaceAutopilotPhase.WarpTransit : SpaceAutopilotPhase.Cruising;
            PhysicsWorld.Ship.OrbitMatchActive = false;
            // Limpa qualquer delta residual do mouse ao fechar o Mapa do Universo / soltar SHIFT para o piloto automático não se cancelar no 1º frame.
            _lastManualPilotInput = default;
            _lastMouseSteerMagnitude = 0f;
            _jetMouseSteer = Vector2.zero;
            _ignoreNextMouseDeltaFrames = Mathf.Max(_ignoreNextMouseDeltaFrames, 6);
            _autopilotManualCancelGraceTimer = SpaceAutopilotRules.EngageManualCancelGraceSeconds;
            UpdateAutopilotTelemetry(body);
            OnToastMessage?.Invoke(TLocal(
                $"PILOTO AUTOMÁTICO -> {body.Name} · {UniverseStarMapRules.FormatDistance(dist, false)} · ETA {UniverseStarMapRules.FormatEta(AutopilotEtaSeconds)}  (mexa nos comandos para assumir)",
                $"AUTOPILOT -> {body.Name} · {UniverseStarMapRules.FormatDistance(dist, true)} · ETA {UniverseStarMapRules.FormatEta(AutopilotEtaSeconds)}  (use any control to take over)"));
            return true;
        }

        /// <summary>Seleciona sem ligar o piloto automático (o [TAB] passa a dobrar até ele).</summary>
        public void SelectStarMapTarget(string bodyId)
        {
            if (PhysicsWorld == null || string.IsNullOrEmpty(bodyId) || PhysicsWorld.GetBody(bodyId) == null) return;
            PhysicsWorld.SelectTargetBody(bodyId);
            PlayerChosenWarpTargetId = bodyId;
        }

        public void CancelAutopilot(bool silent = false)
        {
            bool was = IsAutopilotEngaged;
            _pendingAutopilotWarpArrivalId = null;
            _autopilotManualCancelGraceTimer = 0f;
            AutopilotPhase = SpaceAutopilotPhase.Idle;
            AutopilotTargetBodyId = null;
            AutopilotEtaSeconds = 0f;
            AutopilotDistanceToArrival = 0f;
            if (was && !silent)
                OnToastMessage?.Invoke(TLocal("Piloto automático desligado — controle manual.", "Autopilot disengaged — manual control."));
        }

        /// <summary>Chamado no StepAndSync depois de ler os comandos: troca o input pelo do piloto automático ou cancela.</summary>
        private void ApplyAutopilot(ref SpaceFlightControlInput input, bool readLiveInput, float deltaTime)
        {
            if (!IsAutopilotEngaged || PhysicsWorld == null) return;
            if (_autopilotManualCancelGraceTimer > 0f)
                _autopilotManualCancelGraceTimer = Mathf.Max(0f, _autopilotManualCancelGraceTimer - Mathf.Max(0f, deltaTime));
            if (!string.IsNullOrEmpty(_pendingAutopilotWarpArrivalId))
            {
                var arrived = PhysicsWorld.GetBody(_pendingAutopilotWarpArrivalId);
                _pendingAutopilotWarpArrivalId = null;
                if (arrived != null)
                {
                    CompleteAutopilotArrival(arrived);
                    input = default;
                    return;
                }
            }
            var body = PhysicsWorld.GetBody(AutopilotTargetBodyId);
            if (body == null)
            {
                CancelAutopilot(silent: true);
                return;
            }

            bool ignoreMouseDuringGrace = _autopilotManualCancelGraceTimer > 0f;
            if (readLiveInput && SpaceAutopilotRules.ShouldCancelForManualInput(_lastManualPilotInput, _lastMouseSteerMagnitude, ignoreMouseDuringGrace))
            {
                CancelAutopilot();
                return;
            }

            var ship = PhysicsWorld.Ship;
            if (ship.WarpActive && !IsWarpHeadingTo(body.BodyId))
            {
                // O piloto disparou uma dobra livre/para outro destino: o piloto automático entrega o controle
                CancelAutopilot();
                return;
            }
            if (ship.WarpActive)
            {
                // Em dobra até o alvo: zero comando para não derrubar a dobra; a chegada da dobra entra no planeta
                AutopilotPhase = SpaceAutopilotPhase.WarpTransit;
                input = default;
                UpdateAutopilotTelemetry(body);
                return;
            }

            AutopilotPhase = SpaceAutopilotPhase.Cruising;
            float dist = CosmicVec3.Distance(ship.Position, body.Position);
            float arrive = SpaceAutopilotRules.ComputeArrivalRadius(body.DockingOrbitRadius, body.SurfaceRadius);
            if (SpaceAutopilotRules.HasArrived(dist, arrive))
            {
                CompleteAutopilotArrival(body);
                input = default;
                return;
            }

            CollectAutopilotObstacles(body.BodyId);
            float lookAhead = Mathf.Max(600f, ship.Velocity.Magnitude * 12f);
            float cruise = ComputeAutopilotCruiseSpeed(ship);
            float leadBlend;
            CosmicVec3 leadPos = ComputeAutopilotLeadPosition(ship.Position, body.Position, body.Velocity, arrive, cruise, out leadBlend);
            CosmicVec3 heading = SpaceAutopilotRules.ComputeDesiredHeading(ship.Position, leadPos, _autopilotObstacles, lookAhead);
            float velMatchFactor = Mathf.Clamp01(1f - leadBlend);
            var ap = SpaceAutopilotRules.ComputeSteeringInput(ship.Orientation, ship.LocalAngularVelocity, ship.Velocity - body.Velocity * velMatchFactor, heading);
            input = ap;
            UpdateAutopilotTelemetry(body);
        }

        private bool IsWarpHeadingTo(string bodyId)
        {
            var ship = PhysicsWorld.Ship;
            return ship.WarpActive && ship.WarpMode == SpaceWarpMode.ToPlanet
                && string.Equals(ship.WarpTargetBodyId, bodyId, StringComparison.OrdinalIgnoreCase);
        }

        private void CompleteAutopilotArrival(CelestialBodyPhysicsState body)
        {
            var ship = PhysicsWorld.Ship;
            ship.Velocity = body.Velocity;
            ship.LocalAngularVelocity = CosmicVec3.Zero;
            ship.OrbitMatchActive = true;
            ship.OrbitMatchBodyId = body.BodyId;
            AutopilotPhase = SpaceAutopilotPhase.Arrived;
            AutopilotTargetBodyId = null;
            AutopilotEtaSeconds = 0f;
            AutopilotDistanceToArrival = 0f;
            TryEnterPlanetFromRadarOrOrbit(body.BodyId);
        }

        private string _pendingAutopilotWarpArrivalId;

        /// <summary>A dobra chegou no alvo do piloto automático: a entrada acontece no próximo quadro (fora do passo de física).</summary>
        private void HandleAutopilotWarpArrivedDeferred(CelestialBodyPhysicsState body)
        {
            if (body == null || !IsAutopilotEngaged) return;
            if (!string.Equals(body.BodyId, AutopilotTargetBodyId, StringComparison.OrdinalIgnoreCase)) return;
            _pendingAutopilotWarpArrivalId = body.BodyId;
        }

        private const float AutopilotMaxLeadSeconds = 45f;
        private const float AutopilotLeadTaperEndFactor = 1.5f;
        private const float AutopilotLeadTaperStartFactor = 2.5f;

        private static float ComputeAutopilotCruiseSpeed(SpaceShipPhysicsState ship)
        {
            return Mathf.Max(1f, ship.MaxNormalSpeed * Mathf.Max(0.15f, ship.SpeedLimiterRatio));
        }

        private static CosmicVec3 ComputeAutopilotLeadPosition(
            CosmicVec3 shipPos,
            CosmicVec3 targetPos,
            CosmicVec3 targetVel,
            float arrivalRadius,
            float cruiseSpeed,
            out float leadBlend)
        {
            leadBlend = 0f;
            float dist = CosmicVec3.Distance(shipPos, targetPos);
            float taperEnd = arrivalRadius * AutopilotLeadTaperEndFactor;
            if (dist <= taperEnd || targetVel.SqrMagnitude <= 1e-4f)
                return targetPos;

            float safeCruise = Mathf.Max(1f, cruiseSpeed);
            float edgeDist = Mathf.Max(0f, dist - arrivalRadius);
            float tLead = Mathf.Clamp(edgeDist / safeCruise, 0f, AutopilotMaxLeadSeconds);
            CosmicVec3 predicted = targetPos + targetVel * tLead;
            float rawLeadSeconds = Mathf.Max(0f, CosmicVec3.Distance(shipPos, predicted) - arrivalRadius) / safeCruise;
            tLead = Mathf.Clamp(rawLeadSeconds, 0f, AutopilotMaxLeadSeconds);

            float taperStart = arrivalRadius * AutopilotLeadTaperStartFactor;
            float taperSpan = Mathf.Max(1f, taperStart - taperEnd);
            float u = Mathf.Clamp01((dist - taperEnd) / taperSpan);
            float leadWeight = u * u * (3f - 2f * u);
            float capRatio = rawLeadSeconds > 1e-4f ? Mathf.Clamp01(tLead / rawLeadSeconds) : 0f;
            leadBlend = leadWeight * capRatio;
            return targetPos + targetVel * (tLead * leadWeight);
        }

        private void UpdateAutopilotTelemetry(CelestialBodyPhysicsState body)
        {
            var ship = PhysicsWorld.Ship;
            CosmicVec3 toT = body.Position - ship.Position;
            float dist = toT.Magnitude;
            float arrive = SpaceAutopilotRules.ComputeArrivalRadius(body.DockingOrbitRadius, body.SurfaceRadius);
            float remaining = (!float.IsNaN(dist) && !float.IsInfinity(dist)) ? Mathf.Max(0f, dist - arrive) : 0f;
            AutopilotDistanceToArrival = remaining;
            if (remaining <= 0f)
            {
                AutopilotEtaSeconds = 0f;
                return;
            }

            CosmicVec3 toTargetDir = dist > 1e-3f ? toT * (1f / dist) : CosmicVec3.Forward;
            float cruise = ComputeAutopilotCruiseSpeed(ship);
            float shipSpeedAlong = CosmicQuat.Dot(ship.Velocity, toTargetDir);
            float effectiveSpeed = (!float.IsNaN(shipSpeedAlong) && !float.IsInfinity(shipSpeedAlong))
                ? Mathf.Max(cruise, shipSpeedAlong)
                : cruise;
            AutopilotEtaSeconds = SpaceAutopilotRules.ComputeRelativeClosingEtaSeconds(
                ship.Position, body.Position, body.Velocity, arrive, effectiveSpeed);
        }

        private void CollectAutopilotObstacles(string targetId)
        {
            _autopilotObstacles.Clear();
            var pw = PhysicsWorld;
            for (int i = 0; i < pw.Bodies.Count; i++)
            {
                var b = pw.Bodies[i];
                if (b == null || string.Equals(b.BodyId, targetId, StringComparison.OrdinalIgnoreCase)) continue;
                float r = b.IsStar
                    ? Mathf.Max(b.AtmosphereRadius, b.SurfaceRadius * 1.6f) + 400f
                    : SpaceAutopilotRules.PlanetClearance(b.SurfaceRadius, b.AtmosphereRadius);
                _autopilotObstacles.Add(new AutopilotObstacle(b.Position, r));
            }
            if (pw.OrbitalHubs != null)
            {
                for (int i = 0; i < pw.OrbitalHubs.Count; i++)
                {
                    var hub = pw.OrbitalHubs[i];
                    if (hub == null || string.Equals(hub.BodyId, targetId, StringComparison.OrdinalIgnoreCase)) continue;
                    float r = string.Equals(hub.BodyId, SpaceFlightPhysicsWorld.PlanetaryMothershipHubId, StringComparison.OrdinalIgnoreCase)
                        ? SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius
                        : hub.SurfaceRadius + 7f;
                    _autopilotObstacles.Add(new AutopilotObstacle(hub.Position, r));
                }
            }
            for (int i = 0; i < pw.BlackHoles.Count; i++)
            {
                var bh = pw.BlackHoles[i];
                if (bh == null) continue;
                _autopilotObstacles.Add(new AutopilotObstacle(bh.Position,
                    SpaceAutopilotRules.BlackHoleClearance(bh.NoEscapeCaptureRadius, bh.AccretionOuterRadius)));
            }
        }

        /// <summary>Posições XZ (metros do mundo físico) das naves inimigas vivas para o Mapa do Universo.</summary>
        public void CollectStarMapEnemyBlips(List<StarMapEnemyBlip> into)
        {
            if (into == null) return;
            into.Clear();
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g == null || !g.IsAlive || g.Root == null) continue;
                Vector3 p = g.Root.position - SpaceOriginOffset;
                into.Add(new StarMapEnemyBlip { X = p.x, Z = p.z, IsBoss = g.IsBoss, IsRoamer = g.IsSectorRoamer });
            }
            AppendSpaceMonsterStarMapBlips(into);
        }
    }
}
