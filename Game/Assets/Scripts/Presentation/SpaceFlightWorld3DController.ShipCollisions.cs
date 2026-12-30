using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Colisao fisica solida e frontal entre a nave do jogador e naves da frota/guardas inimigos:
    /// deteccao varrida anti-tunelamento, separacao/ricochete limpo, dano de -50% de casco
    /// ignorando escudos em choques frontais (com supressao temporaria de regeneracao de casco),
    /// dano simetrico apenas contra alvos hostis, VFX/SFX AAA e morte fatal na ruptura.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public float ShipCollisionFlashTimer { get; private set; }
        public bool ShipCollisionFlashIsFatal { get; private set; }
        public int LastShipCollisionDamageHp { get; private set; }
        public string LastShipCollisionTargetLabel { get; private set; } = string.Empty;

        private float _headOnDamageCooldownTimer;
        private float _glancingToastCooldownTimer;
        private float _glancingFxCooldownTimer;
        private CosmicVec3 _prevPlayerShipLocalPos;
        private bool _hasPrevPlayerShipLocalPos;

        private static CosmicVec3 ToC3(Vector3 v) => new CosmicVec3(v.x, v.y, v.z);

        private void CapturePlayerShipPrevLocalPos()
        {
            if (PhysicsWorld?.Ship == null)
            {
                _hasPrevPlayerShipLocalPos = false;
                return;
            }

            _prevPlayerShipLocalPos = PhysicsWorld.Ship.Position;
            _hasPrevPlayerShipLocalPos = true;
        }

        private void ClearShipCollisionState()
        {
            ShipCollisionFlashTimer = 0f;
            ShipCollisionFlashIsFatal = false;
            LastShipCollisionDamageHp = 0;
            LastShipCollisionTargetLabel = string.Empty;
            _headOnDamageCooldownTimer = 0f;
            _glancingToastCooldownTimer = 0f;
            _glancingFxCooldownTimer = 0f;
            _hasPrevPlayerShipLocalPos = false;
        }

        private void TickPlayerShipCollisions(float deltaTime)
        {
            float dt = (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) ? 0f : Mathf.Max(0f, deltaTime);
            if (ShipCollisionFlashTimer > 0f)
                ShipCollisionFlashTimer = Mathf.Max(0f, ShipCollisionFlashTimer - dt);
            if (_headOnDamageCooldownTimer > 0f)
                _headOnDamageCooldownTimer = Mathf.Max(0f, _headOnDamageCooldownTimer - dt);
            if (_glancingToastCooldownTimer > 0f)
                _glancingToastCooldownTimer = Mathf.Max(0f, _glancingToastCooldownTimer - dt);
            if (_glancingFxCooldownTimer > 0f)
                _glancingFxCooldownTimer = Mathf.Max(0f, _glancingFxCooldownTimer - dt);

            if (!IsActive
                || PhysicsWorld?.Ship == null
                || _isSpaceShipDead
                || InvulnerabilityGuard.IsInvulnerable
                || IsAct1CutscenePlaying
                || IsCosmicAct1IntroPaused
                || PhysicsWorld.Ship.WarpActive
                || _spawnGraceTimer > 0f
                || CombatState.IsDamageImmune
                || ActiveUniqueSkills.PhaseInvulnerableActive)
            {
                if (PhysicsWorld?.Ship != null)
                {
                    _prevPlayerShipLocalPos = PhysicsWorld.Ship.Position;
                    _hasPrevPlayerShipLocalPos = true;
                }
                else
                {
                    _hasPrevPlayerShipLocalPos = false;
                }
                return;
            }

            var ship = PhysicsWorld.Ship;
            CosmicVec3 currPos = ship.Position;
            CosmicVec3 prevPos = _hasPrevPlayerShipLocalPos ? _prevPlayerShipLocalPos : currPos;
            CosmicVec3 stepDelta = currPos - prevPos;
            if (stepDelta.SqrMagnitude > 400f * 400f)
                prevPos = currPos;

            CosmicVec3 shipVel = ship.Velocity;
            CosmicVec3 shipFwd = ship.Orientation.Forward;

            PlayableShipDefinition activeHull = _session != null
                ? _session.GetActivePilotShip()
                : PlayableShipCatalog.Get(PlayableShipCatalog.SovereignShipId);
            float playerRadius = SpaceShipCollisionRules.ComputePlayerCollisionRadius(
                activeHull != null ? activeHull.FlightVisualRadius : 3.25f);

            float fleetDt = Mathf.Min(dt, 0.05f);
            float guardDt = Mathf.Min(dt, 0.25f);

            bool hasBest = false;
            ShipCollisionEvaluation bestEval = default;
            int bestFleetIdx = -1;
            bool bestFleetIsHostile = false;
            EnemyGuardShip bestGuard = null;
            string bestTargetLabel = string.Empty;

            // 1. Pool da Frota Orbital (aliadas ANU e hostis Arcontes colidem solidamente)
            if (_fleetEngine != null)
            {
                SpaceFleetAgent[] agents = _fleetEngine.CurrentAgents;
                int agentCount = Math.Min(_fleetEngine.AgentCount, agents != null ? agents.Length : 0);
                for (int i = 0; i < agentCount; i++)
                {
                    var agent = agents[i];
                    if (agent.Alive == 0) continue;

                    FleetShipRuntimeMeta meta = i < _fleetShipMetas.Count ? _fleetShipMetas[i] : null;
                    float otherRadius = Math.Max(3.1f, meta != null ? meta.VisualRadius : 3.1f);

                    CosmicVec3 prevOtherPos = agent.Position - agent.Velocity * fleetDt;
                    if (!SpaceShipCollisionRules.EvaluateSweptShipCollision(
                            prevPos,
                            currPos,
                            shipVel,
                            shipFwd,
                            playerRadius,
                            prevOtherPos,
                            agent.Position,
                            agent.Velocity,
                            agent.Forward,
                            otherRadius,
                            out ShipCollisionEvaluation eval))
                    {
                        continue;
                    }

                    if (!hasBest
                        || eval.ClosestDistance < bestEval.ClosestDistance
                        || (Mathf.Abs(eval.ClosestDistance - bestEval.ClosestDistance) < 0.01f && eval.IsHeadOn && !bestEval.IsHeadOn))
                    {
                        hasBest = true;
                        bestEval = eval;
                        bestFleetIdx = i;
                        bestFleetIsHostile = agent.Faction == SpaceFleetFaction.HostileArchon;
                        bestGuard = null;
                        bestTargetLabel = meta != null && !string.IsNullOrEmpty(meta.BossTitle)
                            ? meta.BossTitle
                            : (meta != null && !string.IsNullOrEmpty(meta.Callsign)
                                ? meta.Callsign
                                : (bestFleetIsHostile
                                    ? TLocal("Nave Inimiga da Frota", "Hostile Fleet Ship")
                                    : TLocal("Nave Aliada da Frota", "Allied Fleet Ship")));
                    }
                }
            }

            // 2. Pool de Guardas Orbitais e Patrulhas Inimigas
            if (_enemyGuards != null)
            {
                for (int i = 0; i < _enemyGuards.Count; i++)
                {
                    EnemyGuardShip guard = _enemyGuards[i];
                    if (guard == null || !guard.IsAlive || guard.Root == null) continue;

                    CosmicVec3 otherPos = ToC3(guard.Root.localPosition);
                    CosmicVec3 otherVel = ToC3(guard.Velocity);
                    CosmicVec3 otherFwd = ToC3(guard.Root.forward);
                    CosmicVec3 prevOtherPos = otherPos - otherVel * guardDt;
                    float otherRadius = GetEnemyGuardHitRadius(guard);

                    if (!SpaceShipCollisionRules.EvaluateSweptShipCollision(
                            prevPos,
                            currPos,
                            shipVel,
                            shipFwd,
                            playerRadius,
                            prevOtherPos,
                            otherPos,
                            otherVel,
                            otherFwd,
                            otherRadius,
                            out ShipCollisionEvaluation eval))
                    {
                        continue;
                    }

                    if (!hasBest
                        || eval.ClosestDistance < bestEval.ClosestDistance
                        || (Mathf.Abs(eval.ClosestDistance - bestEval.ClosestDistance) < 0.01f && eval.IsHeadOn && !bestEval.IsHeadOn))
                    {
                        hasBest = true;
                        bestEval = eval;
                        bestFleetIdx = -1;
                        bestFleetIsHostile = false;
                        bestGuard = guard;
                        bestTargetLabel = TLocal(
                            string.IsNullOrEmpty(guard.DisplayNamePt) ? "Nave Inimiga" : guard.DisplayNamePt,
                            string.IsNullOrEmpty(guard.DisplayNameEn) ? "Enemy Ship" : guard.DisplayNameEn);
                    }
                }
            }

            if (hasBest)
            {
                // Mantem o ricochete fora de planetas, estrela central e Nave-Mae Planetaria
                CosmicVec3 safeResolvedPos = ClampLocalPositionOutsideKeepOutSpheres(bestEval.ResolvedPlayerPosition, extraMargin: 0.25f);
                ship.Position = safeResolvedPos;
                ship.Velocity = bestEval.ResolvedPlayerVelocity;
                ship.LastCollisionImpulse = Math.Max(bestEval.ClosingSpeed, SpaceShipCollisionRules.MinBounceSpeed);
                if (_shipRoot != null)
                    _shipRoot.transform.localPosition = ToV3(safeResolvedPos);

                Vector3 contactWorldPos = SpaceOriginOffset + ToV3(bestEval.ContactPoint);

                // Raspao lateral ou periodo de imunidade pos-choque frontal (separado para raspao nunca bloquear choque frontal!)
                if (!bestEval.IsHeadOn || _headOnDamageCooldownTimer > 0f)
                {
                    _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.22f);
                    _cameraShakePower = Mathf.Max(_cameraShakePower, 0.22f);
                    NotifyShieldImpactPulse(0.45f, heavyImpact: false);
                    SpawnSparkBurst(contactWorldPos, new Color(1.00f, 0.80f, 0.36f), 14, speed: 16f);

                    if (_glancingFxCooldownTimer <= 0f)
                    {
                        _glancingFxCooldownTimer = 0.28f;
                        // Raspao metalico suave distinto do impacto frontal pesado
                        GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/mystic_general/gen_space_dock_latch", 0.26f);
                        GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/weapons/sfx_weapons_sword_shield_hit_02", 0.18f);
                    }

                    if (!bestEval.IsHeadOn && _glancingToastCooldownTimer <= 0f)
                    {
                        _glancingToastCooldownTimer = 0.85f;
                        if (ShipCollisionFlashTimer <= 0f)
                            OnToastMessage?.Invoke(SpaceShipCollisionRules.GetGlancingToastText(GameSettingsManager.CurrentLanguage));
                    }

                    _prevPlayerShipLocalPos = ship.Position;
                    _hasPrevPlayerShipLocalPos = true;
                    return;
                }

                // Colisao frontal ativa: -50% do casco maximo (ignorando escudo e defesa) + supressao de regen
                _headOnDamageCooldownTimer = SpaceShipCollisionRules.CollisionDamageCooldownSeconds;
                if (CurrentStats.MaxHullHp <= 0.01f)
                    SyncMothershipStatsToPhysics(refillVitals: false);

                CombatState.ApplyHeadOnShipCollisionDamage(
                    CurrentStats,
                    SpaceShipCollisionRules.HeadOnHullDamageRatio,
                    SpaceShipCollisionRules.HullRegenSuppressSeconds,
                    out float appliedDmg,
                    out bool breached);

                NotifyPlayerReceivedSpaceCombatDamage();
                _spaceImpactChromaPulse = Mathf.Max(_spaceImpactChromaPulse, 0.16f);

                // Dano simetrico de abalroamento apenas em naves HOSTIS (zero fogo amigo em escoltas ANU)
                // Se o jogador sofreu ruptura fatal, nao dispara abate/vitoria simultanea do Ato.
                if (!breached)
                {
                    if (bestFleetIdx >= 0 && bestFleetIsHostile)
                    {
                        if (_fleetEngine != null && !_fleetEngine.PreventHostileKillsDuringIntro && bestFleetIdx < _fleetEngine.AgentCount)
                        {
                            float ramDamage = _fleetEngine.CurrentAgents[bestFleetIdx].MaxHealth * SpaceShipCollisionRules.HeadOnHullDamageRatio;
                            if (ramDamage > 0f)
                                DamageSingleHostileFleetAgent(bestFleetIdx, ramDamage, isCrit: true, fromPlayer: true);
                        }
                    }
                    else if (bestGuard != null && bestGuard.IsAlive)
                    {
                        float ramDamage = bestGuard.MaxHp * SpaceShipCollisionRules.HeadOnHullDamageRatio;
                        if (ramDamage > 0f)
                            ApplyRamDamageToEnemyGuard(bestGuard, ramDamage, contactWorldPos);
                    }
                }

                ShipCollisionFlashTimer = 1.15f;
                ShipCollisionFlashIsFatal = breached;
                LastShipCollisionDamageHp = Mathf.RoundToInt(appliedDmg);
                LastShipCollisionTargetLabel = bestTargetLabel ?? string.Empty;

                // VFX & SFX AAA no ponto exato do impacto
                _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.62f);
                _cameraShakePower = Mathf.Max(_cameraShakePower, 0.68f);
                NotifyShieldImpactPulse(1.0f, heavyImpact: true);

                Vector3 normalWorld = ToV3(bestEval.ContactNormal);
                Quaternion impactRot = normalWorld.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(normalWorld.normalized, Vector3.up)
                    : Quaternion.identity;

                SpawnStarFlash(contactWorldPos, new Color(1.00f, 0.86f, 0.42f), 5.6f, 0.32f, lightIntensity: 9.0f);
                SpawnSpaceShockwaveRing(contactWorldPos, impactRot, new Color(1.00f, 0.28f, 0.18f), 1.0f, 12.8f, 0.48f);
                SpawnSpaceShockwaveRing(contactWorldPos, Quaternion.Euler(75f, 30f, 0f), new Color(1.00f, 0.62f, 0.18f), 0.75f, 9.6f, 0.40f);
                SpawnSparkBurst(contactWorldPos, new Color(1.00f, 0.56f, 0.18f), 48, speed: 30f);
                SpawnSpaceExplosion(contactWorldPos, 1.35f, isBossExplosion: false);

                // Impacto frontal pesado distinto do raspao metalico suave
                GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/boss/sfx_boss_crab_charge_impact_01", 0.82f);
                GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/weapons/sfx_weapons_heavy_hit_01", 0.62f);
                GameAudioManager.Instance?.PlaySfxResource("Audio/SFX/hero/sfx_hero_footstep_metal_02", 0.38f);

                GameLanguage lang = GameSettingsManager.CurrentLanguage;
                PushDamagePopup(
                    contactWorldPos + Vector3.up * 2.2f,
                    SpaceShipCollisionRules.GetHeadOnPopupText(lang, LastShipCollisionDamageHp),
                    new Color(1f, 0.24f, 0.22f, 1f),
                    isCrit: true,
                    isBig: true);

                int pct = CurrentStats.MaxHullHp > 0.01f
                    ? Mathf.Clamp(Mathf.RoundToInt((CombatState.CurrentHullHp / CurrentStats.MaxHullHp) * 100f), 0, 100)
                    : 0;
                OnToastMessage?.Invoke(SpaceShipCollisionRules.GetHeadOnWarningBannerText(lang, LastShipCollisionDamageHp, pct));

                if (breached)
                {
                    HandlePlayerSpaceShipFatalDeath(
                        contactWorldPos,
                        "Colisão frontal entre naves",
                        "Head-on ship collision",
                        relocateToPlanetaryMothership: false);
                }
            }

            _prevPlayerShipLocalPos = ship.Position;
            _hasPrevPlayerShipLocalPos = true;
        }
    }
}
