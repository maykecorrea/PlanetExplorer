using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Sistema 3D de Habilidades Únicas por Nave (2 a 6 skills exclusivas para todas as 13 naves AAA do catálogo):
    /// - Vincula automaticamente <see cref="ActiveUniqueSkills"/> à nave atualmente pilotada pelo jogador.
    /// - Dispara lógica real de combate 3D (raios perfurantes, salvas de mísseis guiados, domos armilares de escudo,
    ///   ondas de reparo nanita na frota, buracos negros de singularidade que puxam inimigos, relâmpagos em cadeia,
    ///   lançamento dinâmico de esquadrões de caças em combate, colapso estelar ômega, salto de fase, etc.).
    /// - Gera efeitos visuais 3D exclusivos com materiais HDR URP + dispara evento para a UI-UX AAA (<see cref="UI.SpaceShipSkillUxOverlay"/>).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private sealed class ActiveUniqueSkillVfxNode
        {
            public GameObject Root;
            public Transform FollowTarget;
            public Vector3 LocalOffset;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public Vector3 SpinEulerPerSec;
            public float Elapsed;
            public float Duration;
            public bool PullsHostiles;
            public float PullRadius;
            public float DotDamagePerSec;
            public float DotTickAccum;
            public readonly List<Material> OwnedMaterials = new List<Material>(4);
            public readonly List<float> OwnedMaterialBaseAlphas = new List<float>(4);
        }

        public ShipUniqueSkillCombatState ActiveUniqueSkills { get; } = new ShipUniqueSkillCombatState();

        public event Action<ShipUniqueSkillDefinition> OnUniqueSkillTriggered;

        private readonly List<ActiveUniqueSkillVfxNode> _activeUniqueSkillVfx = new List<ActiveUniqueSkillVfxNode>(24);
        private string _boundUniqueSkillsShipId = "";

        private void EnsureUniqueSkillsSyncedToActiveShip()
        {
            string shipId = _session != null
                ? (_session.GetActivePilotShip()?.ShipId ?? PlayableShipCatalog.DefaultShipId)
                : PlayableShipCatalog.DefaultShipId;
            if (!string.Equals(_boundUniqueSkillsShipId, shipId, StringComparison.OrdinalIgnoreCase))
            {
                _boundUniqueSkillsShipId = shipId;
                ActiveUniqueSkills.BindShip(shipId);
            }
        }

        public bool TriggerUniqueShipSkill(int slot1To6)
        {
            if (!IsActive || PhysicsWorld == null || _shipRoot == null) return false;
            EnsureUniqueSkillsSyncedToActiveShip();

            if (slot1To6 < 1 || slot1To6 > ActiveUniqueSkills.SkillCount)
                return false;

            var res = ActiveUniqueSkills.TryActivateSlot(slot1To6, CombatState, CurrentStats);
            if (!res.Ok)
            {
                if (_lowEnergyToastCooldown <= 0f && !string.IsNullOrEmpty(res.Reason))
                {
                    _lowEnergyToastCooldown = 1.25f;
                    OnToastMessage?.Invoke(res.Reason);
                }
                return false;
            }

            ExecuteUniqueShipSkillEffect(res.Skill);
            OnUniqueSkillTriggered?.Invoke(res.Skill);
            return true;
        }

        private void TickUniqueShipSkillsAndVfx(float dt)
        {
            EnsureUniqueSkillsSyncedToActiveShip();
            ActiveUniqueSkills.Tick(dt);

            if (_fleetEngine != null)
                _fleetEngine.SetAlliedSkillDamageBuff(ActiveUniqueSkills.FleetDamageBuffMult);

            for (int i = _activeUniqueSkillVfx.Count - 1; i >= 0; i--)
            {
                var node = _activeUniqueSkillVfx[i];
                if (node == null || node.Root == null)
                {
                    _activeUniqueSkillVfx.RemoveAt(i);
                    continue;
                }

                node.Elapsed += dt;
                float u = Mathf.Clamp01(node.Duration > 0.01f ? (node.Elapsed / node.Duration) : 1f);
                if (node.FollowTarget != null)
                    node.Root.transform.position = node.FollowTarget.position + node.FollowTarget.TransformDirection(node.LocalOffset);

                node.Root.transform.localScale = Vector3.Lerp(node.StartScale, node.EndScale, 1f - (1f - u) * (1f - u));
                if (node.SpinEulerPerSec.sqrMagnitude > 0.001f)
                    node.Root.transform.Rotate(node.SpinEulerPerSec * dt, Space.Self);

                // Fade suave nos últimos 30% da vida preservando o alpha inicial de cada camada (ex.: domo Aegis 0.28)
                float fade = u > 0.70f ? Mathf.Clamp01(1f - (u - 0.70f) / 0.30f) : 1f;
                for (int m = 0; m < node.OwnedMaterials.Count; m++)
                {
                    var mat = node.OwnedMaterials[m];
                    if (mat == null) continue;
                    float baseAlpha = m < node.OwnedMaterialBaseAlphas.Count ? node.OwnedMaterialBaseAlphas[m] : 0.75f;
                    if (mat.HasProperty("_BaseColor"))
                    {
                        Color c = mat.GetColor("_BaseColor");
                        c.a = Mathf.Clamp01(fade * baseAlpha);
                        mat.SetColor("_BaseColor", c);
                    }
                }

                // Singularidade / Vórtice gravitacional puxa e esmaga naves Arconte e Monstros Espaciais mesmo sem frota ativa!
                if (node.PullsHostiles)
                {
                    Vector3 localPos = node.Root.transform.position - SpaceOriginOffset;
                    CosmicVec3 pullLocal = new CosmicVec3(localPos.x, localPos.y, localPos.z);
                    if (_fleetEngine != null)
                    {
                        _fleetEngine.PullHostilesToward(
                            pullLocal,
                            node.PullRadius,
                            48f * dt);
                    }
                    PullSpaceMonstersToward(pullLocal, node.PullRadius, 48f * dt);

                    node.DotTickAccum += dt;
                    if (node.DotTickAccum >= 0.35f)
                    {
                        node.DotTickAccum = 0f;
                        ApplyAreaDamageToAllSpaceHostiles(
                            node.Root.transform.position,
                            node.PullRadius,
                            node.DotDamagePerSec * 0.35f,
                            ignoresShield: false);
                    }
                }

                if (node.Elapsed >= node.Duration)
                {
                    DestroyUniqueVfxNode(node);
                    _activeUniqueSkillVfx.RemoveAt(i);
                }
            }
        }

        private void ClearUniqueShipSkillVfx()
        {
            for (int i = 0; i < _activeUniqueSkillVfx.Count; i++)
                DestroyUniqueVfxNode(_activeUniqueSkillVfx[i]);
            _activeUniqueSkillVfx.Clear();
        }

        private void DestroyUniqueVfxNode(ActiveUniqueSkillVfxNode node)
        {
            if (node == null) return;
            for (int i = 0; i < node.OwnedMaterials.Count; i++)
                SafeDestroy(node.OwnedMaterials[i]);
            node.OwnedMaterials.Clear();
            node.OwnedMaterialBaseAlphas.Clear();
            if (node.Root != null)
                SafeDestroy(node.Root);
        }

        private void ExecuteUniqueShipSkillEffect(ShipUniqueSkillDefinition skill)
        {
            if (skill == null || _shipRoot == null) return;

            Vector3 shipPos = _shipRoot.transform.position;
            Vector3 shipFwd = _shipRoot.transform.forward;
            Color primaryCol = ParseHexColor(skill.AccentHex, new Color(0.28f, 0.90f, 1.00f));
            Color secondaryCol = ParseHexColor(skill.SecondaryHex, new Color(1.00f, 0.82f, 0.32f));

            float baseAtk = Mathf.Max(28f, CurrentStats.Attack * ActiveUniqueSkills.BonusAttackMult);
            float skillDamage = baseAtk * Mathf.Max(0.45f, skill.DamageMultiplier);
            bool guaranteedCrit = ActiveUniqueSkills.ConsumeShieldPierceCrit();
            if (guaranteedCrit || UnityEngine.Random.value < (CurrentStats.CritChance + ActiveUniqueSkills.BonusCritChance))
                skillDamage *= 1.68f;

            // Direção de mira: alvo travado [R] ou chefe/inimigo mais próximo à frente
            Vector3 targetPos = ResolveUniqueSkillAimPoint(shipPos, shipFwd, skill.RangeMeters > 20f ? skill.RangeMeters : 620f);
            Vector3 aimDir = (targetPos - shipPos).sqrMagnitude > 4f ? (targetPos - shipPos).normalized : shipFwd;

            // Restaura escudo/casco próprio e da frota quando a skill inclui cura ou escudo
            if (skill.ShieldOrHealPercent > 0.005f)
            {
                bool isHeal = skill.EffectKind == ShipUniqueSkillEffectKind.FleetNaniteRepairWave
                           || skill.EffectKind == ShipUniqueSkillEffectKind.PlanetaryGenesisDome
                           || skill.EffectKind == ShipUniqueSkillEffectKind.GravityShieldSiphon;
                if (isHeal)
                {
                    CombatState.CurrentHullHp = Mathf.Min(CurrentStats.MaxHullHp, CombatState.CurrentHullHp + CurrentStats.MaxHullHp * skill.ShieldOrHealPercent);
                    CombatState.CurrentShieldHp = Mathf.Min(CurrentStats.MaxShieldHp, CombatState.CurrentShieldHp + CurrentStats.MaxShieldHp * skill.ShieldOrHealPercent * 0.75f);
                }
                else
                {
                    CombatState.CurrentShieldHp = Mathf.Min(CurrentStats.MaxShieldHp, CombatState.CurrentShieldHp + CurrentStats.MaxShieldHp * skill.ShieldOrHealPercent);
                }

                if (skill.AffectsAlliedFleet && _fleetEngine != null)
                {
                    int healed = _fleetEngine.HealAllAllies(skill.ShieldOrHealPercent);
                    if (healed > 0)
                        OnToastMessage?.Invoke(TLocal(
                            $"{skill.NamePt}: +{Mathf.RoundToInt(skill.ShieldOrHealPercent * 100f)}% integridade em {healed} naves da frota!",
                            $"{skill.NameEn}: +{Mathf.RoundToInt(skill.ShieldOrHealPercent * 100f)}% integrity across {healed} fleet ships!"));
                }
            }

            // Despacho especializado por efeito das 42 habilidades únicas!
            switch (skill.EffectKind)
            {
                // ---- SALTO DE FASE / RECUO TÁTICO / IMPACTO DE DOBRA ----
                case ShipUniqueSkillEffectKind.PhaseBlinkDash:
                case ShipUniqueSkillEffectKind.AbyssalRiftBlink:
                case ShipUniqueSkillEffectKind.TacticalWarpRecoil:
                case ShipUniqueSkillEffectKind.AssaultWarpImpact:
                {
                    float dirSign = skill.EffectKind == ShipUniqueSkillEffectKind.TacticalWarpRecoil ? -1f : 1f;
                    float jumpDist = Mathf.Max(80f, skill.RangeMeters);
                    Vector3 jumpDelta = shipFwd * (jumpDist * dirSign);
                    CosmicVec3 destLocal = new CosmicVec3(
                        PhysicsWorld.Ship.Position.X + jumpDelta.x,
                        PhysicsWorld.Ship.Position.Y + jumpDelta.y,
                        PhysicsWorld.Ship.Position.Z + jumpDelta.z);
                    destLocal = ClampPositionOutsideSpaceObstacles(destLocal, safetyMargin: 28f);
                    PhysicsWorld.Ship.Position = destLocal;
                    Vector3 newWorld = SpaceOriginOffset + ToV3(destLocal);
                    SpawnUniqueBeamVfx(shipPos, newWorld, primaryCol, secondaryCol, width: 2.2f, duration: 0.65f);
                    SpawnUniqueRingWaveVfx(shipPos, primaryCol, startRad: 4f, endRad: 36f, duration: 0.75f);
                    SpawnUniqueRingWaveVfx(newWorld, secondaryCol, startRad: 5f, endRad: Mathf.Max(42f, skill.RadiusMeters * 0.45f), duration: 0.95f);

                    if (skill.DamageMultiplier > 0.1f && skill.RadiusMeters > 10f)
                        ApplyAreaDamageToAllSpaceHostiles(newWorld, skill.RadiusMeters, skillDamage, skill.IgnoresShield);
                    break;
                }

                // ---- RAIOS PERFURANTES / RAILGUN / CANHÃO SOLAR / LANÇAS ----
                case ShipUniqueSkillEffectKind.HyperRailgunPierce:
                case ShipUniqueSkillEffectKind.ZigguratCoreSpear:
                case ShipUniqueSkillEffectKind.PrimordialSolarCannon:
                case ShipUniqueSkillEffectKind.DevourerJawBeam:
                case ShipUniqueSkillEffectKind.TwinCathedralArtillery:
                case ShipUniqueSkillEffectKind.FiveAbyssalSpears:
                {
                    int beams = Mathf.Max(1, skill.ProjectileCount);
                    float range = Mathf.Max(480f, skill.RangeMeters);
                    float beamWidth = skill.EffectKind == ShipUniqueSkillEffectKind.PrimordialSolarCannon ? 4.8f
                                    : (skill.EffectKind == ShipUniqueSkillEffectKind.HyperRailgunPierce ? 2.6f : 2.1f);
                    for (int b = 0; b < beams; b++)
                    {
                        float spread = beams > 1 ? ((b - (beams - 1) * 0.5f) * 3.8f) : 0f;
                        Vector3 lateral = _shipRoot.transform.right * spread;
                        Vector3 origin = shipPos + shipFwd * 4.5f + lateral;
                        Vector3 endPt = origin + aimDir * range;
                        SpawnUniqueBeamVfx(origin, endPt, primaryCol, secondaryCol, width: beamWidth, duration: 1.05f);
                        ApplyBeamLineDamageToAllSpaceHostiles(origin, aimDir, range, corridorRadius: beamWidth * 9.5f, damage: skillDamage / Mathf.Sqrt(beams), ignoresShield: skill.IgnoresShield);
                    }
                    // 3 anéis aceleradores ao longo do disparo!
                    for (int r = 1; r <= 3; r++)
                        SpawnUniqueRingWaveVfx(shipPos + aimDir * (r * 11f), secondaryCol, startRad: 3.5f, endRad: 14f + r * 3f, duration: 0.85f);
                    SpawnSpaceExplosion(targetPos, scale: 2.0f, isBossExplosion: true);
                    break;
                }

                // ---- RELÂMPAGO EM CADEIA / DISRUPTOR EMP ----
                case ShipUniqueSkillEffectKind.ArchonChainLightning:
                case ShipUniqueSkillEffectKind.EmpProngDisruptor:
                {
                    int jumps = Mathf.Max(3, skill.ProjectileCount);
                    float range = Mathf.Max(420f, skill.RangeMeters);
                    ApplyChainLightningToAllSpaceHostiles(shipPos, targetPos, range, jumps, skillDamage, primaryCol, secondaryCol, skill.IgnoresShield);
                    SpawnUniqueRingWaveVfx(shipPos, primaryCol, startRad: 5f, endRad: Mathf.Max(48f, skill.RadiusMeters * 0.32f), duration: 0.90f);
                    break;
                }

                // ---- SINGULARIDADE / BURACO NEGRO / ANÉIS GRAVITACIONAIS / COLAPSO ÔMEGA ----
                case ShipUniqueSkillEffectKind.SingularityBlackHoleVortex:
                case ShipUniqueSkillEffectKind.GravityShieldSiphon:
                case ShipUniqueSkillEffectKind.StasisGravityLens:
                case ShipUniqueSkillEffectKind.GoldenGravityRing:
                case ShipUniqueSkillEffectKind.CrushingGravityRings:
                case ShipUniqueSkillEffectKind.PlanetaryTectonicRupture:
                case ShipUniqueSkillEffectKind.OmegaStellarCollapse:
                case ShipUniqueSkillEffectKind.EntropicShockwave:
                {
                    bool isCenteredOnPlayer = skill.EffectKind == ShipUniqueSkillEffectKind.EntropicShockwave
                                           || skill.EffectKind == ShipUniqueSkillEffectKind.GoldenGravityRing
                                           || skill.EffectKind == ShipUniqueSkillEffectKind.PlanetaryTectonicRupture;
                    Vector3 center = isCenteredOnPlayer ? shipPos : targetPos;
                    float rad = Mathf.Max(140f, skill.RadiusMeters);

                    SpawnSingularityVortexVfx(center, primaryCol, secondaryCol, rad, Mathf.Max(2.4f, skill.DurationSeconds), skillDamage * 0.48f);
                    ApplyAreaDamageToAllSpaceHostiles(center, rad, skillDamage, skill.IgnoresShield);
                    SpawnSpaceExplosion(center, scale: 2.3f, isBossExplosion: true);
                    break;
                }

                // ---- CAMPO DE MINAS COSMICAS (MINAS REAIS DE PROXIMIDADE + [H]) ----
                case ShipUniqueSkillEffectKind.OrbitalMineCluster:
                {
                    int mineCount = Mathf.Clamp(skill.ProjectileCount, 3, 5);
                    float maxDeployRange = skill.RangeMeters > 20f ? skill.RangeMeters : 220f;
                    Vector3 toTarget = targetPos - shipPos;
                    float distToTarget = toTarget.magnitude;
                    Vector3 deployDir = distToTarget > 0.5f ? (toTarget / distToTarget) : shipFwd;
                    bool withinDeployRange = distToTarget <= maxDeployRange;
                    float minCenterDist = SpaceCosmicMineRules.PlayerSafeRadius + 6f;
                    float deployDist = withinDeployRange
                        ? Mathf.Max(minCenterDist, distToTarget)
                        : Mathf.Max(minCenterDist, maxDeployRange * 0.85f);
                    Vector3 clusterCenter = shipPos + deployDir * deployDist;

                    Vector3 refUp = Mathf.Abs(Vector3.Dot(deployDir, _shipRoot.transform.up)) > 0.92f
                        ? _shipRoot.transform.right
                        : _shipRoot.transform.up;
                    Vector3 ringRight = Vector3.Cross(refUp, deployDir).normalized;
                    Vector3 ringUp = Vector3.Cross(deployDir, ringRight).normalized;

                    float ringRadius = 14f;
                    float minMineDistFromShip = SpaceCosmicMineRules.PlayerSafeRadius + 4f;
                    float perMineDamage = skillDamage * 0.65f;
                    float blastRadius = Mathf.Max(SpaceCosmicMineRules.BlastRadius, skill.RadiusMeters);

                    for (int m = 0; m < mineCount; m++)
                    {
                        float ang = (m / (float)mineCount) * Mathf.PI * 2f + Mathf.PI * 0.5f;
                        Vector3 radialDir = ringRight * Mathf.Cos(ang) + ringUp * Mathf.Sin(ang);
                        Vector3 origin = shipPos + shipFwd * 4f
                                       + _shipRoot.transform.right * (Mathf.Cos(ang) * 5.2f)
                                       + _shipRoot.transform.up * (Mathf.Sin(ang) * 3.4f);

                        Vector3 mineWorldPos = clusterCenter + radialDir * ringRadius;
                        Vector3 fromShip = mineWorldPos - shipPos;
                        if (fromShip.sqrMagnitude < minMineDistFromShip * minMineDistFromShip)
                        {
                            Vector3 pushDir = fromShip.sqrMagnitude > 0.01f ? fromShip.normalized : deployDir;
                            mineWorldPos = shipPos + pushDir * minMineDistFromShip;
                        }

                        Vector3 ejectVel = withinDeployRange
                            ? radialDir * 4.5f
                            : (deployDir * 22f + radialDir * 6f);

                        SpawnUniqueBeamVfx(origin, mineWorldPos, primaryCol, secondaryCol, width: 0.95f, duration: 0.42f + (m % 4) * 0.08f);
                        DeployUniqueProximityMine(mineWorldPos, ejectVel, perMineDamage, blastRadius, armDelay: 0.35f);
                    }

                    SpawnUniqueRingWaveVfx(clusterCenter, primaryCol, startRad: 4f, endRad: ringRadius * 2f, duration: 0.65f);
                    break;
                }

                // ---- BARRAGEM DE MÍSSEIS / TORPEDOS / RAJADA SOLAR ----
                case ShipUniqueSkillEffectKind.ApocalypticMissileBarrage:
                case ShipUniqueSkillEffectKind.ArmorBreakerSalvo:
                case ShipUniqueSkillEffectKind.SolarTorpedoVolley:
                case ShipUniqueSkillEffectKind.SolarTwinBurst:
                case ShipUniqueSkillEffectKind.PrismBeamVolley:
                case ShipUniqueSkillEffectKind.VoidScytheSlash:
                {
                    int volley = Mathf.Clamp(skill.ProjectileCount, 2, 18);
                    float range = Mathf.Max(360f, skill.RangeMeters);
                    for (int p = 0; p < volley; p++)
                    {
                        float ang = (p / (float)volley) * Mathf.PI * 2f;
                        Vector3 offset = _shipRoot.transform.right * (Mathf.Cos(ang) * 5.2f)
                                       + _shipRoot.transform.up * (Mathf.Sin(ang) * 3.4f);
                        Vector3 origin = shipPos + shipFwd * 4f + offset;
                        Vector3 jitter = new Vector3(
                            UnityEngine.Random.Range(-14f, 14f),
                            UnityEngine.Random.Range(-9f, 9f),
                            UnityEngine.Random.Range(-14f, 14f));
                        Vector3 hitPt = targetPos + jitter;
                        SpawnUniqueBeamVfx(origin, hitPt, primaryCol, secondaryCol, width: 0.95f, duration: 0.42f + (p % 4) * 0.08f);
                    }
                    if (skill.EffectKind == ShipUniqueSkillEffectKind.ApocalypticMissileBarrage
                     || skill.EffectKind == ShipUniqueSkillEffectKind.ArmorBreakerSalvo
                     || skill.EffectKind == ShipUniqueSkillEffectKind.SolarTorpedoVolley)
                    {
                        SpawnUniqueTorpedoVolleyVfx(shipPos + shipFwd * 6f, targetPos, primaryCol, secondaryCol, Mathf.Clamp(volley, 4, 8), duration: 0.75f);
                    }
                    ApplyAreaDamageToAllSpaceHostiles(targetPos, Mathf.Max(110f, skill.RadiusMeters > 10f ? skill.RadiusMeters : 140f), skillDamage, skill.IgnoresShield);
                    SpawnUniqueRingWaveVfx(targetPos, primaryCol, startRad: 4f, endRad: 46f, duration: 0.85f);
                    SpawnSpaceExplosion(targetPos, scale: 1.55f, isBossExplosion: false);
                    break;
                }

                // ---- LANÇAR ESQUADRÕES DE CAÇAS EM COMBATE REAL (ARCA / DEVORADOR) ----
                case ShipUniqueSkillEffectKind.DeployAlliedFighterWing:
                case ShipUniqueSkillEffectKind.SummonVoidScytheSwarm:
                {
                    int spawnCount = Mathf.Clamp(skill.SpawnEscortCount, 2, 6);
                    string unitId = skill.EffectKind == ShipUniqueSkillEffectKind.SummonVoidScytheSwarm
                        ? "ship_archon_void_scythe"
                        : "ship_anu_solar_interceptor";
                    int spawned = 0;
                    Vector3 shipLocal = shipPos - SpaceOriginOffset;
                    for (int s = 0; s < spawnCount; s++)
                    {
                        float ang = s * (Mathf.PI * 2f / spawnCount);
                        Vector3 spawnLocal = shipLocal + new Vector3(Mathf.Cos(ang) * 42f, ((s % 2) == 0 ? 10f : -10f), Mathf.Sin(ang) * 42f);
                        if (SpawnDynamicAlliedFleetShip(unitId, spawnLocal, statScale: 1.15f, callsign: $"SCRAMBLE-{s + 1}"))
                        {
                            spawned++;
                            SpawnUniqueRingWaveVfx(SpaceOriginOffset + spawnLocal, primaryCol, startRad: 2f, endRad: 18f, duration: 0.75f);
                        }
                    }
                    OnToastMessage?.Invoke(TLocal(
                        $"{skill.NamePt}: {spawned} caças decolaram direto para sua frota!",
                        $"{skill.NameEn}: {spawned} fighters scrambled straight into your fleet!"));
                    break;
                }

                // ---- DOMOS DE ESCUDO, REPARO NANITA, RESSONÂNCIA DE FROTA & SOBRECARGA ----
                default:
                {
                    SpawnUniqueDomeVfx(_shipRoot.transform, primaryCol, secondaryCol, radius: Mathf.Max(9.5f, CurrentShipVisualRadius() * 2.2f), duration: Mathf.Max(2.2f, skill.DurationSeconds));
                    SpawnUniqueRingWaveVfx(shipPos, secondaryCol, startRad: 6f, endRad: Mathf.Max(64f, skill.RadiusMeters * 0.25f), duration: 1.15f);
                    if (skill.EffectKind == ShipUniqueSkillEffectKind.ArmadaQuantumSurge)
                        PhysicsWorld.Ship.WarpFuel = PhysicsWorld.Ship.MaxWarpFuel;
                    if (skill.DamageMultiplier > 0.1f && skill.RadiusMeters > 10f)
                        ApplyAreaDamageToAllSpaceHostiles(shipPos, skill.RadiusMeters, skillDamage, skill.IgnoresShield);
                    break;
                }
            }

            OnToastMessage?.Invoke(TLocal(
                $"[{skill.KeySlot}] {skill.NamePt.ToUpperInvariant()} — {skill.ShortTagPt}!",
                $"[{skill.KeySlot}] {skill.NameEn.ToUpperInvariant()} — {skill.ShortTagEn}!"));
        }

        private float CurrentShipVisualRadius()
        {
            var def = _session?.GetActivePilotShip();
            return def != null ? Mathf.Max(3.0f, def.FlightVisualRadius) : 3.4f;
        }

        private CosmicVec3 ClampPositionOutsideSpaceObstacles(CosmicVec3 candidateLocal, float safetyMargin)
        {
            if (PhysicsWorld == null) return candidateLocal;
            float margin = Mathf.Max(8f, safetyMargin);

            if (PhysicsWorld.Bodies != null)
            {
                for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
                {
                    var b = PhysicsWorld.Bodies[i];
                    if (b == null) continue;
                    float minR = (b.IsStar ? Mathf.Max(b.AtmosphereRadius, b.SurfaceRadius * 1.45f) : b.SurfaceRadius) + margin;
                    candidateLocal = PushOutOfSphere(candidateLocal, b.Position, minR);
                }
            }
            if (PhysicsWorld.OrbitalHubs != null)
            {
                for (int i = 0; i < PhysicsWorld.OrbitalHubs.Count; i++)
                {
                    var h = PhysicsWorld.OrbitalHubs[i];
                    if (h == null) continue;
                    float minR = Mathf.Max(h.SurfaceRadius, 60f) + margin;
                    candidateLocal = PushOutOfSphere(candidateLocal, h.Position, minR);
                }
            }
            if (PhysicsWorld.BlackHoles != null)
            {
                for (int i = 0; i < PhysicsWorld.BlackHoles.Count; i++)
                {
                    var bh = PhysicsWorld.BlackHoles[i];
                    if (bh == null) continue;
                    float minR = Mathf.Max(bh.EventHorizonRadius * 1.6f, bh.NoEscapeCaptureRadius) + margin;
                    candidateLocal = PushOutOfSphere(candidateLocal, bh.Position, minR);
                }
            }
            return candidateLocal;
        }

        private static CosmicVec3 PushOutOfSphere(CosmicVec3 pos, CosmicVec3 center, float minRadius)
        {
            float dx = pos.X - center.X;
            float dy = pos.Y - center.Y;
            float dz = pos.Z - center.Z;
            float dSq = dx * dx + dy * dy + dz * dz;
            if (dSq >= minRadius * minRadius) return pos;
            if (dSq < 0.0001f)
                return new CosmicVec3(center.X, center.Y + minRadius, center.Z);
            float inv = minRadius / Mathf.Sqrt(dSq);
            return new CosmicVec3(center.X + dx * inv, center.Y + dy * inv, center.Z + dz * inv);
        }

        private Vector3 ResolveUniqueSkillAimPoint(Vector3 shipPos, Vector3 shipFwd, float maxRange)
        {
            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
                return _lockedEnemy.Root.position;

            Transform lockedMonster = TryGetSpaceMonsterLockTransform();
            if (lockedMonster != null)
                return lockedMonster.position;

            // Tenta encontrar inimigo hostil mais próximo na frota (incluindo Bosses do Modo História!)
            if (TryFindNearestHostileFleetWorldPos(shipPos, maxRange, out Vector3 fleetTarget))
                return fleetTarget;

            // Ou guarda planetário vivo próximo
            EnemyGuardShip bestGuard = null;
            float bestDistSq = maxRange * maxRange;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsAlive || g.Root == null) continue;
                float dSq = (g.Root.position - shipPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestGuard = g;
                }
            }
            if (bestGuard != null)
                return bestGuard.Root.position;

            // Ou monstro espacial vivo próximo
            Transform bestMonster = null;
            bestDistSq = maxRange * maxRange;
            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                var m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null) continue;
                float dSq = (m.Root.position - shipPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestMonster = m.Root;
                }
            }
            if (bestMonster != null)
                return bestMonster.position;

            return shipPos + shipFwd * Mathf.Min(360f, maxRange * 0.65f);
        }

        private void ApplyAreaDamageToAllSpaceHostiles(Vector3 centerWorld, float radius, float damage, bool ignoresShield)
        {
            if (damage <= 0f) return;
            float radSq = radius * radius;

            // 1. Danifica guardas planetários
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsAlive || g.Root == null) continue;
                if ((g.Root.position - centerWorld).sqrMagnitude <= radSq)
                {
                    if (ignoresShield) g.Shield = 0f;
                    _reusableFleetFocusBolt.Damage = damage;
                    _reusableFleetFocusBolt.IsCrit = ignoresShield;
                    _reusableFleetFocusBolt.LockedTarget = g;
                    ApplyDamageToEnemyGuard(g, _reusableFleetFocusBolt, g.Root.position);
                }
            }

            // 2. Danifica naves da Armada Hostil & Chefes do Modo História Cósmico!
            ApplyAreaDamageToHostileFleetAgents(centerWorld, radius, damage);

            // 3. Danifica monstros espaciais cosmicos!
            ApplyAreaDamageToSpaceMonsters(centerWorld, radius, damage, ignoresShield);

            // 4. Danifica sub-objetivos e minas gravitacionais dos Atos Cosmicos!
            ApplyPlayerAreaDamageToCosmicMechanics(centerWorld, radius, damage);
        }

        private void ApplyBeamLineDamageToAllSpaceHostiles(Vector3 origin, Vector3 dir, float length, float corridorRadius, float damage, bool ignoresShield)
        {
            float corrSq = corridorRadius * corridorRadius;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsAlive || g.Root == null) continue;
                Vector3 toG = g.Root.position - origin;
                float proj = Vector3.Dot(toG, dir);
                if (proj < 0f || proj > length) continue;
                Vector3 closest = origin + dir * proj;
                if ((g.Root.position - closest).sqrMagnitude <= corrSq)
                {
                    if (ignoresShield) g.Shield = 0f;
                    _reusableFleetFocusBolt.Damage = damage;
                    _reusableFleetFocusBolt.IsCrit = true;
                    _reusableFleetFocusBolt.LockedTarget = g;
                    ApplyDamageToEnemyGuard(g, _reusableFleetFocusBolt, g.Root.position);
                }
            }

            ApplyBeamDamageToHostileFleetAgents(origin, dir, length, corridorRadius, damage);
            ApplyBeamLineDamageToSpaceMonsters(origin, dir, length, corridorRadius, damage, ignoresShield);
            ApplyPlayerBeamDamageToCosmicMechanics(origin, dir, length, corridorRadius, damage);
        }

        private void ApplyChainLightningToAllSpaceHostiles(
            Vector3 shipPos,
            Vector3 firstTargetPos,
            float range,
            int maxJumps,
            float damage,
            Color primaryCol,
            Color secondaryCol,
            bool ignoresShield)
        {
            var targets = new List<Vector3>(maxJumps + 1);
            var hitFleetIndices = new HashSet<int>();
            var hitGuards = new HashSet<EnemyGuardShip>();
            var hitSpaceMonsters = new HashSet<int>();
            Vector3 prev = shipPos;

            for (int j = 0; j < maxJumps; j++)
            {
                float bestSq = range * range;
                int bestFleetIdx = -1;
                EnemyGuardShip bestGuard = null;
                int bestSmIdx = -1;
                Vector3 bestPos = Vector3.zero;

                if (_fleetEngine != null)
                {
                    var agents = _fleetEngine.CurrentAgents;
                    int cnt = _fleetEngine.AgentCount;
                    for (int i = 0; i < cnt; i++)
                    {
                        if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon || hitFleetIndices.Contains(i))
                            continue;
                        Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                        float dSq = (wp - prev).sqrMagnitude;
                        if (dSq < bestSq) { bestSq = dSq; bestFleetIdx = i; bestGuard = null; bestSmIdx = -1; bestPos = wp; }
                    }
                }
                for (int i = 0; i < _enemyGuards.Count; i++)
                {
                    var g = _enemyGuards[i];
                    if (!g.IsAlive || g.Root == null || hitGuards.Contains(g)) continue;
                    float dSq = (g.Root.position - prev).sqrMagnitude;
                    if (dSq < bestSq) { bestSq = dSq; bestGuard = g; bestFleetIdx = -1; bestSmIdx = -1; bestPos = g.Root.position; }
                }
                for (int i = 0; i < _spaceMonsters.Count; i++)
                {
                    var sm = _spaceMonsters[i];
                    if (sm == null || !sm.IsAlive || sm.Root == null || hitSpaceMonsters.Contains(i)) continue;
                    float dSq = (sm.Root.position - prev).sqrMagnitude;
                    if (dSq < bestSq) { bestSq = dSq; bestSmIdx = i; bestGuard = null; bestFleetIdx = -1; bestPos = sm.Root.position; }
                }

                if (bestFleetIdx >= 0)
                {
                    hitFleetIndices.Add(bestFleetIdx);
                    DamageSingleHostileFleetAgent(bestFleetIdx, damage * Mathf.Pow(0.86f, j));
                    SpawnUniqueBeamVfx(prev, bestPos, primaryCol, secondaryCol, width: 1.5f, duration: 0.72f);
                    SpawnSpaceExplosion(bestPos, scale: 0.95f, isBossExplosion: false);
                    prev = bestPos;
                    targets.Add(bestPos);
                }
                else if (bestGuard != null)
                {
                    hitGuards.Add(bestGuard);
                    if (ignoresShield) bestGuard.Shield = 0f;
                    _reusableFleetFocusBolt.Damage = damage * Mathf.Pow(0.86f, j);
                    _reusableFleetFocusBolt.IsCrit = true;
                    _reusableFleetFocusBolt.LockedTarget = bestGuard;
                    ApplyDamageToEnemyGuard(bestGuard, _reusableFleetFocusBolt, bestPos);
                    SpawnUniqueBeamVfx(prev, bestPos, primaryCol, secondaryCol, width: 1.5f, duration: 0.72f);
                    prev = bestPos;
                    targets.Add(bestPos);
                }
                else if (bestSmIdx >= 0)
                {
                    hitSpaceMonsters.Add(bestSmIdx);
                    DamageSingleSpaceMonster(bestSmIdx, damage * Mathf.Pow(0.86f, j), true, bestPos, ignoresShield);
                    SpawnUniqueBeamVfx(prev, bestPos, primaryCol, secondaryCol, width: 1.8f, duration: 0.72f);
                    prev = bestPos;
                    targets.Add(bestPos);
                }
                else
                {
                    if (j == 0)
                        SpawnUniqueBeamVfx(shipPos, firstTargetPos, primaryCol, secondaryCol, width: 1.6f, duration: 0.70f);
                    break;
                }
            }
        }

        // ===================== GERADORES DE VFX 3D AAA =====================

        private void SpawnUniqueBeamVfx(Vector3 startW, Vector3 endW, Color primary, Color secondary, float width, float duration)
        {
            if (_worldRoot == null) return;
            Vector3 delta = endW - startW;
            float len = delta.magnitude;
            if (len < 1f) return;

            var node = new ActiveUniqueSkillVfxNode
            {
                Root = new GameObject("UniqueSkillBeamVfx"),
                StartScale = new Vector3(width, width, len),
                EndScale = new Vector3(width * 0.12f, width * 0.12f, len),
                Duration = Mathf.Max(0.25f, duration)
            };
            node.Root.transform.SetParent(_worldRoot, false);
            node.Root.transform.position = startW + delta * 0.5f;
            node.Root.transform.rotation = Quaternion.LookRotation(delta / len, Vector3.up);

            var core = InstantiateUniqueSkillProp("Models/SpaceProps/space_skill_torpedo", "BeamCore", node.Root.transform);
            core.transform.localRotation = Quaternion.identity;
            core.transform.localScale = new Vector3(0.45f, 0.45f, 1.0f);
            ApplyUniqueVfxMat(core, Color.Lerp(Color.white, secondary, 0.4f), 4.0f, node, alpha: 0.78f, additive: true);

            var outer = InstantiateUniqueSkillProp("Models/SpaceProps/space_skill_field_emitter", "BeamOuterSheath", node.Root.transform);
            outer.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            outer.transform.localScale = Vector3.one;
            ApplyUniqueVfxMat(outer, primary, 2.5f, node, alpha: 0.68f, additive: true);

            _activeUniqueSkillVfx.Add(node);
        }

        private void SpawnUniqueRingWaveVfx(Vector3 centerW, Color col, float startRad, float endRad, float duration)
        {
            if (_worldRoot == null) return;
            var node = new ActiveUniqueSkillVfxNode
            {
                Root = new GameObject("UniqueSkillRingVfx"),
                StartScale = new Vector3(startRad, startRad * 0.18f, startRad),
                EndScale = new Vector3(endRad, endRad * 0.08f, endRad),
                SpinEulerPerSec = new Vector3(0f, 95f, 0f),
                Duration = Mathf.Max(0.35f, duration)
            };
            node.Root.transform.SetParent(_worldRoot, false);
            node.Root.transform.position = centerW;

            var disc = InstantiateUniqueSkillProp("Models/SpaceProps/space_starmap_warp_ring", "RingWaveDisc", node.Root.transform);
            disc.transform.localScale = new Vector3(2.0f, 1.0f, 2.0f);
            ApplyUniqueVfxMat(disc, col, 2.8f, node, alpha: 0.75f, additive: true);

            _activeUniqueSkillVfx.Add(node);
        }

        private void SpawnUniqueDomeVfx(Transform followTarget, Color primary, Color secondary, float radius, float duration)
        {
            if (_worldRoot == null || followTarget == null) return;
            var node = new ActiveUniqueSkillVfxNode
            {
                Root = new GameObject("UniqueSkillDomeVfx"),
                FollowTarget = followTarget,
                StartScale = Vector3.one * (radius * 0.35f),
                EndScale = Vector3.one * radius,
                SpinEulerPerSec = new Vector3(18f, 65f, 12f),
                Duration = Mathf.Max(1.0f, duration)
            };
            node.Root.transform.SetParent(_worldRoot, false);
            node.Root.transform.position = followTarget.position;

            var dome = InstantiateUniqueSkillProp("Models/SpaceProps/space_skill_aegis_dome", "AegisDomeShell", node.Root.transform);
            dome.transform.localScale = Vector3.one * 2.0f;
            ApplyUniqueVfxMat(dome, primary, 1.8f, node, alpha: 0.28f, additive: true);

            var halo = InstantiateUniqueSkillProp("Models/SpaceProps/space_starmap_warp_ring", "AegisDomeHalo", node.Root.transform);
            halo.transform.localScale = new Vector3(2.35f, 0.45f, 2.35f);
            ApplyUniqueVfxMat(halo, secondary, 3.0f, node, alpha: 0.65f, additive: true);

            _activeUniqueSkillVfx.Add(node);
        }

        private void SpawnSingularityVortexVfx(Vector3 centerW, Color primary, Color secondary, float radius, float duration, float dps)
        {
            if (_worldRoot == null) return;
            var node = new ActiveUniqueSkillVfxNode
            {
                Root = new GameObject("UniqueSkillSingularityVfx"),
                StartScale = Vector3.one * 4f,
                EndScale = Vector3.one * Mathf.Clamp(radius * 0.22f, 16f, 44f),
                SpinEulerPerSec = new Vector3(22f, 140f, -36f),
                Duration = Mathf.Max(1.8f, duration),
                PullsHostiles = true,
                PullRadius = radius,
                DotDamagePerSec = dps
            };
            node.Root.transform.SetParent(_worldRoot, false);
            node.Root.transform.position = centerW;

            var core = InstantiateUniqueSkillProp("Models/SpaceProps/space_gravity_well_core", "SingularityCore", node.Root.transform);
            core.transform.localScale = Vector3.one * 0.9f;
            ApplyUniqueVfxMat(core, new Color(0.04f, 0.01f, 0.08f, 1f), 0.1f, node, alpha: 0.96f, additive: false);

            var accretion = InstantiateUniqueSkillProp("Models/SpaceProps/space_starmap_warp_ring", "SingularityAccretion", node.Root.transform);
            accretion.transform.localScale = new Vector3(2.8f, 0.40f, 2.8f);
            ApplyUniqueVfxMat(accretion, primary, 3.2f, node, alpha: 0.72f, additive: true);

            var outerRing = InstantiateUniqueSkillProp("Models/SpaceProps/space_skill_field_emitter", "SingularityOuterRing", node.Root.transform);
            outerRing.transform.localRotation = Quaternion.Euler(55f, 0f, 35f);
            outerRing.transform.localScale = new Vector3(3.4f, 0.35f, 3.4f);
            ApplyUniqueVfxMat(outerRing, secondary, 2.6f, node, alpha: 0.55f, additive: true);

            _activeUniqueSkillVfx.Add(node);
        }

        private void SpawnUniqueMineClusterVfx(Vector3 centerW, Color primary, Color secondary, int count, float duration)
        {
            if (_worldRoot == null) return;
            var node = new ActiveUniqueSkillVfxNode
            {
                Root = new GameObject("UniqueSkillMineClusterVfx"),
                StartScale = Vector3.one * 0.75f,
                EndScale = Vector3.one * 1.15f,
                SpinEulerPerSec = new Vector3(0f, 42f, 0f),
                Duration = Mathf.Max(1.2f, duration)
            };
            node.Root.transform.SetParent(_worldRoot, false);
            node.Root.transform.position = centerW;

            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f;
                var pod = InstantiateUniqueSkillProp("Models/SpaceProps/space_skill_mine_pod", $"MinePod_{i}", node.Root.transform);
                pod.transform.localPosition = new Vector3(Mathf.Cos(a) * 14f, (i % 2 == 0 ? 3.5f : -3.5f), Mathf.Sin(a) * 14f);
                pod.transform.localScale = Vector3.one * 3.8f;
                ApplyUniqueVfxMat(pod, (i % 2 == 0) ? primary : secondary, 2.6f, node, alpha: 0.88f, additive: true);
            }
            _activeUniqueSkillVfx.Add(node);
        }

        private void SpawnUniqueTorpedoVolleyVfx(Vector3 originW, Vector3 targetW, Color primary, Color secondary, int count, float duration)
        {
            if (_worldRoot == null) return;
            Vector3 dir = (targetW - originW);
            float dist = dir.magnitude;
            if (dist < 1f) return;
            Quaternion aimRot = Quaternion.LookRotation(dir / dist, Vector3.up);

            var node = new ActiveUniqueSkillVfxNode
            {
                Root = new GameObject("UniqueSkillTorpedoVolleyVfx"),
                StartScale = Vector3.one * 1.0f,
                EndScale = Vector3.one * 1.35f,
                Duration = Mathf.Max(0.45f, duration)
            };
            node.Root.transform.SetParent(_worldRoot, false);
            node.Root.transform.position = Vector3.Lerp(originW, targetW, 0.35f);
            node.Root.transform.rotation = aimRot;

            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f;
                var torp = InstantiateUniqueSkillProp("Models/SpaceProps/space_skill_torpedo", $"TorpedoPod_{i}", node.Root.transform);
                torp.transform.localPosition = new Vector3(Mathf.Cos(a) * 6.5f, Mathf.Sin(a) * 4.5f, (i - count * 0.5f) * 3.2f);
                torp.transform.localScale = new Vector3(2.2f, 2.2f, 4.8f);
                ApplyUniqueVfxMat(torp, (i % 2 == 0) ? primary : secondary, 3.0f, node, alpha: 0.85f, additive: true);
            }
            _activeUniqueSkillVfx.Add(node);
        }

        private static GameObject InstantiateUniqueSkillProp(string resourcePath, string objName, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(resourcePath)
                ?? Resources.Load<GameObject>("Models/SpaceProps/space_starmap_node");
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, parent);
                go.name = objName;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                var cols = go.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                    if (cols[i] != null) SafeDestroy(cols[i]);
            }
            else
            {
                go = new GameObject(objName);
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = BuildSmoothStarSphereMesh("UniqueSkillFallbackMesh", 12, 8);
                go.AddComponent<MeshRenderer>();
            }
            return go;
        }

        private static void ApplyUniqueVfxMat(
            GameObject go,
            Color col,
            float hdrIntensity,
            ActiveUniqueSkillVfxNode node,
            float alpha = 0.75f,
            bool additive = true)
        {
            if (go == null || node == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            if (sh == null) return;

            var mat = new Material(sh) { name = "Mat_UniqueSkillVfx" };
            Color c = new Color(col.r * hdrIntensity, col.g * hdrIntensity, col.b * hdrIntensity, alpha);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            mat.color = c;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + (additive ? 10 : 6);

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                int slotCount = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[slotCount];
                for (int s = 0; s < slotCount; s++) mats[s] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            node.OwnedMaterials.Add(mat);
            node.OwnedMaterialBaseAlphas.Add(alpha);
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
                return parsed;
            return fallback;
        }
    }
}
