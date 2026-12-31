using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Parte de Frota Orbital 3D do <see cref="SpaceFlightWorld3DController"/>:
    /// - Embarca TODA a Frota de Batalha que o jogador construiu no Hangar (<see cref="HangarBattleFleetRules.GetDeployedFleet"/>),
    ///   usando os modelos 3D reais das 13 naves AAA, níveis Mk.1–5, formações de Ala (Vanguarda/Escolta/Artilharia/Suporte)
    ///   e disparos periódicos de habilidades de assinatura em combate!
    /// - Suporta spawnar QUALQUER nave ANU ou Arconte (incluindo Bosses Capitânias do Modo História Cósmico)
    ///   com 0 Rigidbody / 0 MeshCollider e lasers GPU-Instanced em 2 draw calls (<c>FleetLaserInstanced.shader</c>).
    /// - 100% New Input System (<c>[F1]</c> Fogo Concentrado, <c>[F2]</c> Cúpula de Escolta, <c>[F3]</c> Romper Órbita).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const string FleetLaserShaderResource = "Shaders/VFX/FleetLaserInstanced";

        private const int MaxFleetAgentsCapacity = 120;
        private const int MaxInstancedFleetBoltsPerFaction = 256;
        private const float FleetLaserVisualDuration = 0.34f;
        private const float FleetLaserThickness = 2.8f;
        private const float FleetLaserMinThickness = 2.2f;
        private const float FleetLaserMaxThickness = 4.6f;
        private const float AlliedExternalVolleyInterval = 0.75f;
        private const float AlliedExternalTargetRange = 950f;
        private const float AlliedExternalMonsterTargetRange = 750f;
        private const float AlliedExternalPeacefulMonsterPlayerRange = 450f;
        private const int MaxAlliedExternalShotsPerTick = 6;
        private const float FleetExplosionSfxCooldownSeconds = 0.16f;
        private const float FleetExplosionBossSfxCooldownSeconds = 0.08f;
        private const float FleetExplosionMaxAudibleDistanceMeters = 1600f;
        private const float FleetSkillPlayerDamageMult = 0.28f;
        private const float FleetSkillShieldDrainMult = 0.40f;
        private const float FleetSkillMothershipDamageMult = 0.90f;
        private const string FleetExplosionNormalSfxResource = "Audio/SFX/skills/sfx_skills_impact_cosmic_01";
        private const string FleetExplosionBossSfxResource = "Audio/SFX/boss/sfx_boss_crab_orb_explode_01";

        private struct ActiveFleetLaserBolt
        {
            public Vector3 MidPoint;
            public Quaternion Rotation;
            public Vector3 Scale;
            public float RemainingTime;
        }

        private sealed class FleetShipRuntimeMeta
        {
            public string ShipCatalogId;
            public string Callsign;
            public bool IsPlayerHangarShip;
            public bool IsBoss;
            public string BossTitle;
            public BattleFleetWingRole WingRole;
            public float SpecialSkillTimer;
            public float ExternalVolleyCooldown;
            public float VisualRadius;
            public MotherShipThrusterVfxController ArkThrusters;
            public List<ShipThrusterVfxRig> PropulsionThrusters;
            public List<TrailRenderer> PropulsionTrails;
            public float[] PropulsionLengthWeights;
            public EnemyShipSkillDef ActiveTelegraphSkill;
            public string ActiveTelegraphSkillId;
            public int SkillCycleIndex;
            public List<Material> OwnedMaterials;
            public GameObject DamageVfxRoot;
            public ParticleSystem DamageSmokePs;
            public ParticleSystem DamageSparksPs;
            public bool DamageVfxActive;
        }

        private SpaceFleetSimulationEngine _fleetEngine;
        private Transform _fleetRoot;
        private readonly List<GameObject> _fleetShipObjects = new List<GameObject>(64);
        private readonly List<FleetShipRuntimeMeta> _fleetShipMetas = new List<FleetShipRuntimeMeta>(64);
        private readonly List<Material> _fleetOwnedMaterials = new List<Material>(64);

        private Mesh _fleetLaserUnitMesh;
        private Material _alliedFleetLaserMat;
        private Material _hostileFleetLaserMat;
        private Material _hostileFleetTrailMat;
        private AudioSource _fleetExplosionAudioSrc;
        private AudioClip _fleetExplosionNormalClip;
        private AudioClip _fleetExplosionBossClip;
        private bool _fleetExplosionClipsLoaded;
        private float _fleetExplosionLastPlayUnscaledTime = -10f;

        private readonly ActiveFleetLaserBolt[] _alliedFleetBolts = new ActiveFleetLaserBolt[MaxInstancedFleetBoltsPerFaction];
        private readonly ActiveFleetLaserBolt[] _hostileFleetBolts = new ActiveFleetLaserBolt[MaxInstancedFleetBoltsPerFaction];
        private readonly Matrix4x4[] _alliedFleetMatrices = new Matrix4x4[MaxInstancedFleetBoltsPerFaction];
        private readonly Matrix4x4[] _hostileFleetMatrices = new Matrix4x4[MaxInstancedFleetBoltsPerFaction];
        private readonly bool[] _agentFiredThisTick = new bool[MaxFleetAgentsCapacity];
        private int _alliedBoltCursor;
        private int _hostileBoltCursor;
        private int _alliedExternalRoundRobinCursor;

        // Instância única reutilizada para rotear dano aliado [F1] pelo pipeline oficial de ApplyDamageToEnemyGuard (0 GC)
        private readonly SpaceLaserBolt _reusableFleetFocusBolt = new SpaceLaserBolt
        {
            FromPlayer = true,
            IsHomingMissile = false,
            IsCrit = false
        };

        public SpaceFleetTacticalOrder CurrentFleetOrder =>
            _fleetEngine != null ? _fleetEngine.CurrentOrder : SpaceFleetTacticalOrder.EscortDome_F2;
        public float OrbitalSupremacyRatio =>
            _fleetEngine != null ? _fleetEngine.OrbitalSupremacyRatio : 1f;
        public int AliveAlliedFleetCount =>
            _fleetEngine != null ? _fleetEngine.AliveAlliedCount : 0;
        public int AliveHostileFleetCount =>
            _fleetEngine != null ? _fleetEngine.AliveHostileCount : 0;
        public int DeployedPlayerHangarShipCount { get; private set; }

        public event Action<SpaceFleetTacticalOrder> OnFleetOrderChanged;

        private void BuildOrbitalFleetBattleSquadrons()
        {
            ClearFleetBattleResources();
            if (_worldRoot == null) return;

            _fleetEngine = new SpaceFleetSimulationEngine(MaxFleetAgentsCapacity, MaxInstancedFleetBoltsPerFaction);
            _fleetEngine.SetTacticalOrder(SpaceFleetTacticalOrder.EscortDome_F2);

            var rootGo = new GameObject("OrbitalFleetBattleRoot");
            _fleetRoot = rootGo.transform;
            _fleetRoot.SetParent(_worldRoot, false);
            _fleetRoot.localPosition = Vector3.zero;

            EnsureFleetInstancedLaserResources();

            Vector3 shipLocal = PhysicsWorld?.Ship != null
                ? new Vector3(PhysicsWorld.Ship.Position.X, PhysicsWorld.Ship.Position.Y, PhysicsWorld.Ship.Position.Z)
                : Vector3.zero;

            // 1. FROTA DE BATALHA REAL DO JOGADOR MONTADA NO HANGAR! (Todas as naves ativas voam juntas!)
            int builtCount = SpawnPlayerBuiltHangarFleet(shipLocal);

            // Se o jogador recolheu tudo ao Hangar (0 ativas), fornece 2 batedores de segurança da Aliança ANU
            if (builtCount == 0)
            {
                SpawnArmadaFleetShip(SpaceFleetFaction.AlliedAnu, "ship_anu_solar_interceptor", shipLocal + new Vector3(-70f, 8f, 35f), 0.95f, false, false, "", "ANU-ESC-01", BattleFleetWingRole.Escort);
                SpawnArmadaFleetShip(SpaceFleetFaction.AlliedAnu, "ship_anu_solar_interceptor", shipLocal + new Vector3(70f, -8f, 35f), 0.95f, false, false, "", "ANU-ESC-02", BattleFleetWingRole.Escort);
            }

            // 2. Ala de Patrulha Hostil Arconte (usa as novas naves 3D Arconte em perímetro orbital distante)
            int patrolLv = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel(
                _session?.ActivePlanet?.PlanetId,
                _session?.Galaxy,
                ResolveMainHeroLevel(),
                isBoss: false,
                isRoamer: false);
            float patrolHpMult = SpaceEnemyScalingRules.EvaluateFleetProgressionHpMult(patrolLv);
            string[] ambientArchons =
            {
                "ship_archon_void_scythe",
                "ship_archon_void_scythe",
                "ship_archon_void_scythe",
                "ship_archon_void_scythe",
                "ship_archon_lightning_lance",
                "ship_archon_lightning_lance",
                "ship_archon_siege_dreadnought"
            };
            for (int i = 0; i < ambientArchons.Length; i++)
            {
                float ang = i * (Mathf.PI * 2f / ambientArchons.Length) + 0.35f;
                bool isHeavy = ambientArchons[i] == "ship_archon_siege_dreadnought";
                float rad = isHeavy ? 760f : (ambientArchons[i] == "ship_archon_lightning_lance" ? 660f : 580f);
                float elev = ((i % 3) - 1) * 32f;
                Vector3 localPos = shipLocal + new Vector3(Mathf.Cos(ang) * rad, elev, Mathf.Sin(ang) * rad);
                SpawnArmadaFleetShip(SpaceFleetFaction.HostileArchon, ambientArchons[i], localPos, 0.92f, false, false, "", $"ARC-PAT-{i + 1}", BattleFleetWingRole.Vanguard, hostileHpExtraMult: patrolHpMult);
            }
        }

        private int SpawnPlayerBuiltHangarFleet(Vector3 anchorLocal)
        {
            DeployedPlayerHangarShipCount = 0;
            if (_session == null) return 0;

            var deployed = _session.GetDeployedBattleFleet();
            if (deployed == null || deployed.Count == 0) return 0;

            int vanguardIdx = 0, escortIdx = 0, artilleryIdx = 0, supportIdx = 0;
            for (int i = 0; i < deployed.Count; i++)
            {
                var unit = deployed[i];
                if (unit == null) continue;
                var def = PlayableShipCatalog.TryGetExact(unit.ShipCatalogId);
                if (def == null) continue;

                // Posicionamento tático real por Ala (Vanguarda à frente, Escolta 360°, Artilharia nos flancos largos, Suporte atrás/acima)
                Vector3 offset;
                switch (unit.WingRole)
                {
                    case BattleFleetWingRole.Vanguard:
                    {
                        float side = (vanguardIdx % 2 == 0) ? -1f : 1f;
                        int row = vanguardIdx / 2;
                        offset = new Vector3(side * (46f + row * 28f), ((vanguardIdx % 3) - 1) * 12f, 62f + row * 26f);
                        vanguardIdx++;
                        break;
                    }
                    case BattleFleetWingRole.Artillery:
                    {
                        float side = (artilleryIdx % 2 == 0) ? -1f : 1f;
                        int row = artilleryIdx / 2;
                        offset = new Vector3(side * (115f + row * 34f), 16f + (artilleryIdx % 2) * 14f, -22f - row * 28f);
                        artilleryIdx++;
                        break;
                    }
                    case BattleFleetWingRole.Support:
                    {
                        float ang = supportIdx * 1.65f + 0.5f;
                        offset = new Vector3(Mathf.Cos(ang) * 95f, 24f + supportIdx * 8f, -45f + Mathf.Sin(ang) * 40f);
                        supportIdx++;
                        break;
                    }
                    default:
                    {
                        float ang = escortIdx * (Mathf.PI * 2f / Math.Max(2, deployed.Count)) + 0.4f;
                        offset = new Vector3(Mathf.Cos(ang) * 76f, ((escortIdx % 3) - 1) * 16f, Mathf.Sin(ang) * 76f);
                        escortIdx++;
                        break;
                    }
                }

                float scale = unit.LevelStatMultiplier * (0.95f + def.Tier * 0.10f);
                int idx = SpawnArmadaFleetShip(
                    SpaceFleetFaction.AlliedAnu,
                    def.ShipId,
                    anchorLocal + offset,
                    statScale: scale,
                    isPlayerHangarShip: true,
                    isBoss: false,
                    bossTitle: "",
                    callsign: string.IsNullOrEmpty(unit.CustomCallsign) ? def.Callsign : unit.CustomCallsign,
                    wingRole: unit.WingRole);

                if (idx >= 0) DeployedPlayerHangarShipCount++;
            }
            return DeployedPlayerHangarShipCount;
        }

        public bool SpawnDynamicAlliedFleetShip(string shipCatalogId, Vector3 localPos, float statScale = 1.0f, string callsign = "SCRAMBLE")
        {
            return SpawnArmadaFleetShip(SpaceFleetFaction.AlliedAnu, shipCatalogId, localPos, statScale, false, false, "", callsign, BattleFleetWingRole.Vanguard) >= 0;
        }

        private int SpawnArmadaFleetShip(
            SpaceFleetFaction faction,
            string shipCatalogId,
            Vector3 localPos,
            float statScale,
            bool isPlayerHangarShip,
            bool isBoss,
            string bossTitle,
            string callsign,
            BattleFleetWingRole wingRole,
            float hostileHpExtraMult = 1.0f)
        {
            if (_fleetEngine == null || _fleetRoot == null)
                return -1;

            var def = PlayableShipCatalog.TryGetExact(shipCatalogId) ?? PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);
            var simClass = HangarBattleFleetRules.MapToSimulationClass(def);

            // Escala cinematográfica por classe e Boss (Fortalezas Planetárias são verdadeiramente colossais no espaço!)
            float visualRadius;
            if (def.ShipClass == PlayableShipClass.PlanetaryCapital)
                visualRadius = isBoss ? 22.0f : 15.5f;
            else if (def.ShipClass == PlayableShipClass.Battlecruiser || def.ShipClass == PlayableShipClass.SiegeDreadnought)
                visualRadius = isBoss ? 12.8f : 7.8f;
            else if (def.ShipClass == PlayableShipClass.MissileCruiser || def.ShipClass == PlayableShipClass.RailArtillery || def.ShipClass == PlayableShipClass.SupportFrigate)
                visualRadius = isBoss ? 8.2f : 4.9f;
            else
                visualRadius = isBoss ? 5.6f : 3.1f;

            float hostileScale = faction == SpaceFleetFaction.HostileArchon ? Mathf.Max(0.25f, hostileHpExtraMult) : 1.0f;
            float hpScale = statScale * def.HullHpMult * (isBoss ? 2.45f : 1.0f) * (def.ShipClass == PlayableShipClass.PlanetaryCapital ? 2.2f : 1.0f) * hostileScale;
            float dmgScale = statScale * def.AttackMult * (isBoss ? 1.35f : 1.0f);
            float spdScale = def.SpeedMult * (isBoss ? 0.78f : 1.0f);
            float rngScale = (wingRole == BattleFleetWingRole.Artillery || def.ShipClass == PlayableShipClass.RailArtillery) ? 1.35f : 1.05f;

            int agentIdx = _fleetEngine.RegisterCustomAgent(
                faction,
                simClass,
                new CosmicVec3(localPos.x, localPos.y, localPos.z),
                faction == SpaceFleetFaction.AlliedAnu ? CosmicVec3.Forward : new CosmicVec3(0f, 0f, -1f),
                hpScale,
                dmgScale,
                spdScale,
                rngScale,
                tagId: isBoss ? 999 : (isPlayerHangarShip ? 100 : 1),
                out bool recycled);

            if (agentIdx < 0)
                return -1;

            if (recycled || agentIdx < _fleetShipObjects.Count)
                ClearRecycledFleetSlot(agentIdx);

            var shipGo = new GameObject($"Fleet_{faction}_{def.ShipId}_{agentIdx}");
            shipGo.transform.SetParent(_fleetRoot, false);
            shipGo.transform.localPosition = localPos;
            shipGo.transform.localRotation = Quaternion.identity;

            var slotMaterials = new List<Material>(4);
            var fitted = PlayableShipVisualHelper.InstantiateFittedShip(
                def,
                shipGo.transform,
                targetRadius: visualRadius,
                lockedHologram: false,
                disableShadows: true,
                createdMaterialsOut: slotMaterials);
            MotherShipThrusterVfxController arkThrusters = null;
            if (fitted != null)
            {
                foreach (var col in fitted.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                foreach (var rb in fitted.GetComponentsInChildren<Rigidbody>(true)) SafeDestroy(rb);

                if (string.Equals(def.ShipId, SpaceFlightPhysicsWorld.PlanetaryMothershipShipId, StringComparison.OrdinalIgnoreCase))
                {
                    arkThrusters = MotherShipThrusterVfxController.AttachToPlanetaryMothership(fitted, visualRadius);
                    if (arkThrusters != null)
                        arkThrusters.ExternalStepDriven = true;
                }
            }

            var meta = new FleetShipRuntimeMeta
            {
                ShipCatalogId = def.ShipId,
                Callsign = callsign,
                IsPlayerHangarShip = isPlayerHangarShip,
                IsBoss = isBoss,
                BossTitle = bossTitle,
                WingRole = wingRole,
                SpecialSkillTimer = UnityEngine.Random.Range(4.5f, 10.5f),
                ExternalVolleyCooldown = UnityEngine.Random.Range(0.15f, AlliedExternalVolleyInterval),
                VisualRadius = visualRadius,
                ArkThrusters = arkThrusters,
                OwnedMaterials = slotMaterials
            };

            bool isPlanetaryArk = string.Equals(def.ShipId, SpaceFlightPhysicsWorld.PlanetaryMothershipShipId, StringComparison.OrdinalIgnoreCase);
            if (fitted != null && !isPlanetaryArk && arkThrusters == null)
                AttachFleetShipPropulsionVfx(shipGo, fitted, faction, def, visualRadius, isBoss, meta);

            while (_fleetShipObjects.Count < agentIdx)
                _fleetShipObjects.Add(null);
            while (_fleetShipMetas.Count < agentIdx)
                _fleetShipMetas.Add(null);

            if (agentIdx < _fleetShipObjects.Count)
                _fleetShipObjects[agentIdx] = shipGo;
            else
                _fleetShipObjects.Add(shipGo);

            if (agentIdx < _fleetShipMetas.Count)
                _fleetShipMetas[agentIdx] = meta;
            else
                _fleetShipMetas.Add(meta);

            return agentIdx;
        }

        private void ClearRecycledFleetSlot(int agentIdx)
        {
            FleetShipRuntimeMeta oldMeta = agentIdx >= 0 && agentIdx < _fleetShipMetas.Count ? _fleetShipMetas[agentIdx] : null;
            if (_lockedFleetHostileIndex == agentIdx)
                _lockedFleetHostileIndex = -1;
            NotifyHostileInvalidated(SpaceMissileTargetKind.FleetHostile, agentIdx, BuildFleetAimId(agentIdx, oldMeta));
            RemoveMothershipFleetThreat(agentIdx);
            RemoveStoryBossSlotRef(agentIdx);

            if (oldMeta != null)
            {
                DisposeFleetShipDamageVfx(oldMeta);
                ClearFleetPropulsionVfx(oldMeta);
                oldMeta.ActiveTelegraphSkill = null;
                oldMeta.ActiveTelegraphSkillId = null;
                oldMeta.ArkThrusters?.DisposeRuntimeResources();
                oldMeta.ArkThrusters = null;
                if (oldMeta.OwnedMaterials != null)
                {
                    for (int m = 0; m < oldMeta.OwnedMaterials.Count; m++)
                        SafeDestroy(oldMeta.OwnedMaterials[m]);
                    oldMeta.OwnedMaterials.Clear();
                }
            }

            if (agentIdx >= 0 && agentIdx < _fleetShipObjects.Count && _fleetShipObjects[agentIdx] != null)
            {
                SafeDestroy(_fleetShipObjects[agentIdx]);
                _fleetShipObjects[agentIdx] = null;
            }
            if (agentIdx >= 0 && agentIdx < _fleetShipMetas.Count)
                _fleetShipMetas[agentIdx] = null;
        }

        private void RemoveStoryBossSlotRef(int agentIdx)
        {
            for (int b = _storyBossAgentIndices.Count - 1; b >= 0; b--)
            {
                if (_storyBossAgentIndices[b] == agentIdx)
                    _storyBossAgentIndices.RemoveAt(b);
            }
        }

        private sealed class FleetHostileHitTag
        {
            public int AgentIndex;
        }

        private int _lockedFleetHostileIndex = -1;

        // ---- PONTES DE DANO, TRAVA [R] E RAYCAST DO JOGADOR CONTRA NAVES HOSTIS DA FROTA & BOSSES DO MODO HISTÓRIA ----

        private bool TryFindNearestHostileFleetWorldPos(Vector3 originW, float maxRange, out Vector3 bestPos)
        {
            bestPos = Vector3.zero;
            if (_fleetEngine == null) return false;

            // Se o jogador travou [R] em um Boss ou nave Arconte da frota, mira exatamente nele!
            if (_lockedFleetHostileIndex >= 0 && _lockedFleetHostileIndex < _fleetEngine.AgentCount)
            {
                var locked = _fleetEngine.CurrentAgents[_lockedFleetHostileIndex];
                if (locked.Alive == 1 && locked.Faction == SpaceFleetFaction.HostileArchon)
                {
                    Vector3 wp = SpaceOriginOffset + new Vector3(locked.Position.X, locked.Position.Y, locked.Position.Z);
                    if (maxRange <= 0f || (wp - originW).sqrMagnitude <= maxRange * maxRange)
                    {
                        bestPos = wp;
                        return true;
                    }
                }
            }

            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            float bestSq = maxRange * maxRange;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                float dSq = (wp - originW).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestPos = wp;
                    found = true;
                }
            }
            return found;
        }

        private bool TryIntersectHostileFleetWithLaserRay(Vector3 origin, Vector3 dir, ref float bestDist, out Vector3 hitPt, out Vector3 hitNrm, out object hitTag)
        {
            hitPt = Vector3.zero;
            hitNrm = -dir;
            hitTag = null;
            if (_fleetEngine == null) return false;

            bool any = false;
            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 center = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                float rad = (i < _fleetShipMetas.Count && _fleetShipMetas[i] != null) ? Mathf.Max(5.2f, _fleetShipMetas[i].VisualRadius * 1.45f) : 6.0f;
                if (TryIntersectRaySphere(origin, dir, center, rad, bestDist, out float t, out Vector3 pt, out Vector3 nrm))
                {
                    bestDist = t;
                    hitPt = pt;
                    hitNrm = nrm;
                    hitTag = new FleetHostileHitTag { AgentIndex = i };
                    any = true;
                }
            }
            return any;
        }

        private bool TryCycleLockedHostileFleetAgent(Vector3 playerPos)
        {
            if (_fleetEngine == null) return false;
            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            var candidates = new List<(int idx, float score)>();
            float maxDist = IsCosmicStoryBattleActive ? 1400f : 680f;

            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                float d = Vector3.Distance(wp, playerPos);
                if (d > maxDist) continue;
                candidates.Add((i, d));
            }
            if (candidates.Count == 0)
            {
                _lockedFleetHostileIndex = -1;
                return false;
            }
            candidates.Sort((a, b) => a.score.CompareTo(b.score));
            int curPos = candidates.FindIndex(c => c.idx == _lockedFleetHostileIndex);
            _lockedFleetHostileIndex = candidates[(curPos + 1) % candidates.Count].idx;
            _lockedEnemy = null;
            FleetShipRuntimeMeta selectedMeta = _lockedFleetHostileIndex >= 0 && _lockedFleetHostileIndex < _fleetShipMetas.Count
                ? _fleetShipMetas[_lockedFleetHostileIndex]
                : null;
            SetManualPinnedTarget(SpaceMissileTargetKind.FleetHostile, _lockedFleetHostileIndex, BuildFleetAimId(_lockedFleetHostileIndex, selectedMeta));

            string label = ResolveFleetAgentDisplayName(_lockedFleetHostileIndex);
            Vector3 lockedPos = SpaceOriginOffset + new Vector3(agents[_lockedFleetHostileIndex].Position.X, agents[_lockedFleetHostileIndex].Position.Y, agents[_lockedFleetHostileIndex].Position.Z);
            OnToastMessage?.Invoke(TLocal(
                $"Alvo da Armada travado [R]: {label} ({Vector3.Distance(lockedPos, playerPos):0} m)",
                $"Armada target locked [R]: {label} ({Vector3.Distance(lockedPos, playerPos):0} m)"));
            return true;
        }

        private bool TryBuildHostileFleetTargetLockSnapshot(Vector3 playerPos, Vector3 shipFwd, out SpaceTargetLockSnapshot snapshot)
        {
            snapshot = default;
            if (_fleetEngine == null) return false;
            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            float maxDist = IsCosmicStoryBattleActive ? 1450f : 680f;

            // Valida índice travado atual ou seleciona automaticamente
            if (_lockedFleetHostileIndex < 0
                || _lockedFleetHostileIndex >= count
                || agents[_lockedFleetHostileIndex].Alive == 0
                || agents[_lockedFleetHostileIndex].Faction != SpaceFleetFaction.HostileArchon
                || Vector3.Distance(SpaceOriginOffset + new Vector3(agents[_lockedFleetHostileIndex].Position.X, agents[_lockedFleetHostileIndex].Position.Y, agents[_lockedFleetHostileIndex].Position.Z), playerPos) > maxDist)
            {
                int bestIdx = -1;
                float bestScore = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                    Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                    Vector3 to = wp - playerPos;
                    float d = to.magnitude;
                    if (d > maxDist || d < 0.1f) continue;
                    float dot = Vector3.Dot(shipFwd, to / d);
                    float score = d * (1.45f - Mathf.Clamp01((dot + 1f) * 0.5f));
                    if (score < bestScore) { bestScore = score; bestIdx = i; }
                }
                _lockedFleetHostileIndex = bestIdx;
            }

            if (_lockedFleetHostileIndex < 0 || _lockedFleetHostileIndex >= count || agents[_lockedFleetHostileIndex].Alive == 0)
                return false;

            var a = agents[_lockedFleetHostileIndex];
            Vector3 tgtPos = SpaceOriginOffset + new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
            Vector3 vel = new Vector3(a.Velocity.X, a.Velocity.Y, a.Velocity.Z);
            float dist = Vector3.Distance(playerPos, tgtPos);
            float flightTime = Mathf.Clamp(dist / 235f, 0f, 1.25f);
            FleetShipRuntimeMeta meta = _lockedFleetHostileIndex < _fleetShipMetas.Count ? _fleetShipMetas[_lockedFleetHostileIndex] : null;
            bool boss = meta != null && meta.IsBoss;

            snapshot = new SpaceTargetLockSnapshot
            {
                HasTarget = true,
                TargetName = ResolveFleetAgentDisplayName(_lockedFleetHostileIndex),
                RoleTag = boss ? TLocal("CAPITÂNIA ARCONTE · BOSS", "ARCHON FLAGSHIP · BOSS") : TLocal("ARMADA ARCONTE", "ARCHON ARMADA"),
                IsBoss = boss,
                WorldPos = tgtPos,
                LeadWorldPos = tgtPos + vel * flightTime,
                Hp = a.Health,
                MaxHp = a.MaxHealth,
                Shield = 0f,
                MaxShield = 0f,
                DistanceMeters = dist,
                PlanetId = "",
                TargetKind = SpaceMissileTargetKind.FleetHostile,
                TargetId = BuildFleetAimId(_lockedFleetHostileIndex, meta),
                TargetIndex = _lockedFleetHostileIndex,
                IsMissionTarget = IsFleetAgentMissionTarget(_lockedFleetHostileIndex)
            };
            return true;
        }

        private Transform ResolveLockedTargetTransformForLaser()
        {
            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
                return _lockedEnemy.Root;
            if (_fleetEngine != null
                && _lockedFleetHostileIndex >= 0
                && _lockedFleetHostileIndex < _fleetShipObjects.Count
                && _lockedFleetHostileIndex < _fleetEngine.AgentCount
                && _fleetEngine.CurrentAgents[_lockedFleetHostileIndex].Alive == 1
                && _fleetShipObjects[_lockedFleetHostileIndex] != null)
                return _fleetShipObjects[_lockedFleetHostileIndex].transform;
            return null;
        }

        private string ResolveFleetAgentDisplayName(int idx)
        {
            if (idx >= 0 && idx < _fleetShipMetas.Count && _fleetShipMetas[idx] != null)
            {
                var meta = _fleetShipMetas[idx];
                if (!string.IsNullOrEmpty(meta.BossTitle)) return meta.BossTitle;
                var def = PlayableShipCatalog.TryGetExact(meta.ShipCatalogId);
                if (def != null) return TLocal(def.NamePt, def.NameEn);
                if (!string.IsNullOrEmpty(meta.Callsign)) return meta.Callsign;
            }
            return TLocal("Nave Arconte", "Archon Ship");
        }

        private void ApplyAreaDamageToHostileFleetAgents(Vector3 centerW, float radius, float damage)
        {
            if (_fleetEngine == null || damage <= 0f) return;
            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            float radSq = radius * radius;
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                if ((wp - centerW).sqrMagnitude <= radSq)
                    DamageSingleHostileFleetAgent(i, damage);
            }
        }

        private float GetHostileFleetMineHitRadius(int index)
        {
            if (index >= 0 && index < _fleetShipMetas.Count && _fleetShipMetas[index] != null)
            {
                float r = _fleetShipMetas[index].VisualRadius;
                if (!float.IsNaN(r) && !float.IsInfinity(r) && r > 0f)
                    return r;
            }
            return 4.0f;
        }

        internal bool TryGetNearestHostileFleetEdgeDistance(Vector3 worldPos, out float edgeDist, out Vector3 nearestWorldPos)
        {
            edgeDist = float.MaxValue;
            nearestWorldPos = Vector3.zero;
            if (_fleetEngine == null) return false;
            var agents = _fleetEngine.CurrentAgents;
            if (agents == null) return false;

            int count = Math.Min(_fleetEngine.AgentCount, agents.Length);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 agentWorld = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                float visualRadius = GetHostileFleetMineHitRadius(i);
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(worldPos, agentWorld), visualRadius);
                if (edge < edgeDist)
                {
                    edgeDist = edge;
                    nearestWorldPos = agentWorld;
                    found = true;
                }
            }
            return found;
        }

        internal int ApplyAreaDamageToHostileFleetAgentsWithCounts(Vector3 centerW, float radius, float baseDamage, out int killedCount)
        {
            killedCount = 0;
            if (_fleetEngine == null || baseDamage <= 0f || radius <= 0f || float.IsNaN(baseDamage) || float.IsInfinity(baseDamage) || float.IsNaN(radius) || float.IsInfinity(radius))
                return 0;
            var agents = _fleetEngine.CurrentAgents;
            if (agents == null) return 0;

            int count = Math.Min(_fleetEngine.AgentCount, agents.Length);
            int hitCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 agentWorld = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                float visualRadius = GetHostileFleetMineHitRadius(i);
                float edge = SpaceCosmicMineRules.ComputeEdgeDistance(Vector3.Distance(centerW, agentWorld), visualRadius);
                if (edge > radius) continue;

                float falloff = SpaceCosmicMineRules.EvaluateMineDamageFalloff(edge, radius, out bool isCrit);
                bool aliveBefore = agents[i].Alive != 0;
                DamageSingleHostileFleetAgent(i, baseDamage * falloff, isCrit, fromPlayer: true, applyCritMultiplier: true);
                hitCount++;
                if (aliveBefore && _fleetEngine.CurrentAgents[i].Alive == 0)
                    killedCount++;
            }
            return hitCount;
        }

        private void ApplyBeamDamageToHostileFleetAgents(Vector3 originW, Vector3 dir, float length, float corridorRadius, float damage)
        {
            if (_fleetEngine == null || damage <= 0f) return;
            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                Vector3 toA = wp - originW;
                float proj = Vector3.Dot(toA, dir);
                if (proj < 0f || proj > length) continue;
                float extraRad = (i < _fleetShipMetas.Count && _fleetShipMetas[i] != null) ? _fleetShipMetas[i].VisualRadius * 1.4f : 4f;
                float rSq = (corridorRadius + extraRad) * (corridorRadius + extraRad);
                if ((wp - (originW + dir * proj)).sqrMagnitude <= rSq)
                    DamageSingleHostileFleetAgent(i, damage);
            }
        }

        private bool TryHitHostileFleetWithPlayerBolt(Vector3 boltWorldPos, float damage, bool isCrit = false)
        {
            return TryHitHostileFleetWithPlayerBolt(boltWorldPos, boltWorldPos, damage, isCrit, PolarityShieldMode.None);
        }

        private bool TryHitHostileFleetWithPlayerBolt(
            Vector3 prevBoltWorldPos,
            Vector3 boltWorldPos,
            float damage,
            bool isCrit = false,
            PolarityShieldMode shotPolarity = PolarityShieldMode.None)
        {
            if (_fleetEngine == null || damage <= 0f) return false;
            var agents = _fleetEngine.CurrentAgents;
            int count = _fleetEngine.AgentCount;
            int bestIdx = -1;
            float bestOriginDistSq = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.HostileArchon) continue;
                Vector3 wp = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                float visualRad = (i < _fleetShipMetas.Count && _fleetShipMetas[i] != null) ? _fleetShipMetas[i].VisualRadius * 2.2f : 9f;
                float hitRad = visualRad + 5.5f;
                if (DistSqPointToSegment(prevBoltWorldPos, boltWorldPos, wp) <= hitRad * hitRad)
                {
                    float originDistSq = (wp - prevBoltWorldPos).sqrMagnitude;
                    if (originDistSq < bestOriginDistSq)
                    {
                        bestOriginDistSq = originDistSq;
                        bestIdx = i;
                    }
                }
            }

            if (bestIdx >= 0)
            {
                DamageSingleHostileFleetAgent(
                    bestIdx,
                    damage,
                    isCrit: isCrit,
                    fromPlayer: true,
                    triggerRecentHit: true,
                    applyCritMultiplier: false,
                    shotPolarity: shotPolarity);
                return true;
            }
            return false;
        }

        private void DamageSingleHostileFleetAgent(
            int index,
            float damage,
            bool isCrit = false,
            bool fromPlayer = true,
            bool triggerRecentHit = true,
            bool applyCritMultiplier = false,
            PolarityShieldMode shotPolarity = PolarityShieldMode.None)
        {
            if (_fleetEngine == null || index < 0 || index >= _fleetEngine.AgentCount) return;
            var agents = _fleetEngine.CurrentAgents;
            if (agents == null || agents[index].Alive == 0 || agents[index].Faction != SpaceFleetFaction.HostileArchon)
                return;

            float safeDamage = (float.IsNaN(damage) || float.IsInfinity(damage)) ? 0f : Mathf.Max(0f, damage);
            // Callers like lasers/missiles/beams already scale crit damage; ramming passes exact HP ratio; mines set applyCritMultiplier = true.
            if (isCrit && applyCritMultiplier && safeDamage > 0f)
                safeDamage *= SpaceCosmicMineRules.CritDamageMultiplier;

            Vector3 wp = SpaceOriginOffset + new Vector3(agents[index].Position.X, agents[index].Position.Y, agents[index].Position.Z);
            FleetShipRuntimeMeta meta = index < _fleetShipMetas.Count ? _fleetShipMetas[index] : null;
            bool isBoss = meta != null && meta.IsBoss;
            SpaceFleetShipClass shipClass = agents[index].ShipClass;
            bool wasPlayerTagged = _fleetEngine.WasRecentlyTaggedByPlayer(index);

            // Mitigacao sincrona pre-dano de chefe (Pilones Ato II, Escudo Ato VI, Portais Ato VII, Polaridade Ato VIII, Estase Ato X)
            int bossSlot = _storyBossAgentIndices.IndexOf(index);
            if (bossSlot >= 0 && ActiveCosmicMechanicState != null && safeDamage > 0f)
            {
                safeDamage = ApplyCosmicBossPreDamageMitigation(index, safeDamage, shotPolarity);
                if (safeDamage <= 0f)
                {
                    if (fromPlayer)
                    {
                        _fleetEngine.TagAgentByPlayer(index, 12f);
                        if (triggerRecentHit)
                            NotifyPlayerHitHostile(SpaceMissileTargetKind.FleetHostile, index, BuildFleetAimId(index, meta));
                        PushDamagePopup(wp + Vector3.up * 2.2f, TLocal("ESC", "SHD"), new Color(0.32f, 0.90f, 1.00f), false, isBig: isBoss);
                    }
                    SpawnUniqueRingWaveVfx(wp, new Color(0.30f, 0.88f, 1.00f), 2.5f, isBoss ? 14f : 7f, 0.25f);
                    return;
                }
            }

            if (_fleetEngine.DamageAgent(index, safeDamage, out bool killed))
            {
                bool isPlayerCredit = fromPlayer || wasPlayerTagged;
                if (fromPlayer)
                {
                    if (killed || HitMarkerKind != SpaceHitMarkerKind.Kill || HitMarkerTimer <= 0f)
                    {
                        HitMarkerKind = killed ? SpaceHitMarkerKind.Kill : (isCrit ? SpaceHitMarkerKind.Crit : SpaceHitMarkerKind.Normal);
                        HitMarkerTimer = killed ? 0.36f : 0.20f;
                    }
                    PushDamagePopup(wp + Vector3.up * 2.2f, isCrit ? $"{safeDamage:0}!" : $"{safeDamage:0}", isCrit ? new Color(1.00f, 0.86f, 0.26f) : new Color(0.45f, 0.94f, 1.00f), isCrit, isBig: isBoss || isCrit);
                }

                if (killed)
                {
                    if (_lockedFleetHostileIndex == index) _lockedFleetHostileIndex = -1;
                    NotifyHostileInvalidated(SpaceMissileTargetKind.FleetHostile, index, BuildFleetAimId(index, meta));
                    RemoveMothershipFleetThreat(index);
                    DisposeFleetShipDamageVfx(meta);
                    ClearFleetPropulsionVfx(meta);
                    if (meta != null)
                    {
                        meta.ActiveTelegraphSkill = null;
                        meta.ActiveTelegraphSkillId = null;
                    }
                    if (index < _fleetShipObjects.Count && _fleetShipObjects[index] != null)
                    {
                        CancelEnemyShipTelegraphsForCaster(_fleetShipObjects[index].transform);
                        _fleetShipObjects[index].SetActive(false);
                    }
                    SpawnFleetShipDeathExplosion(wp, meta, SpaceFleetFaction.HostileArchon, shipClass, isBoss);
                    PlayFleetExplosionSfx(wp, isBoss, shipClass);
                    if (isPlayerCredit)
                    {
                        TotalSpaceKills++;
                        CurrentKillStreak++;
                        GrantHostileFleetAgentKillRewards(meta, isBoss, ResolveFleetAgentDisplayName(index));
                    }
                    NotifyHostileFleetAgentKilled(isPlayerCredit);
                }
                else
                {
                    if (fromPlayer)
                    {
                        _fleetEngine.TagAgentByPlayer(index, 12f);
                        if (triggerRecentHit)
                            NotifyPlayerHitHostile(SpaceMissileTargetKind.FleetHostile, index, BuildFleetAimId(index, meta));
                    }
                    SpawnSpaceExplosion(wp, scale: 0.45f, isBossExplosion: false);
                }
            }
        }

        private static bool IsHeavyFleetShip(string shipCatalogId)
        {
            return string.Equals(shipCatalogId, "ship_archon_siege_dreadnought", StringComparison.OrdinalIgnoreCase)
                || string.Equals(shipCatalogId, "ship_archon_singularity_leviathan", StringComparison.OrdinalIgnoreCase)
                || string.Equals(shipCatalogId, "ship_archon_lightning_lance", StringComparison.OrdinalIgnoreCase);
        }

        private void GrantHostileFleetAgentKillRewards(FleetShipRuntimeMeta meta, bool isBoss, string sourceDisplayName)
        {
            if (_session == null) return;
            bool isStory = IsCosmicStoryBattleActive && ActiveCosmicStoryAct != null;
            int heroLv = ResolveMainHeroLevel();
            string planetId = _session.ActivePlanet?.PlanetId ?? PhysicsWorld?.Telemetry.DominantBodyId ?? "";
            int enemyLv = TerraNovaOrbitalEntryRules.ResolveSpaceEnemyLevel(
                planetId,
                _session.Galaxy,
                heroLv,
                isBoss,
                isRoamer: !isStory);
            if (isStory)
            {
                int actFloorLv = isBoss
                    ? Math.Max(heroLv + 3, ActiveCosmicStoryAct.ActNumber * 5 + 3)
                    : Math.Max(1, ActiveCosmicStoryAct.ActNumber * 4);
                enemyLv = Math.Min(105, Math.Max(enemyLv, actFloorLv));
            }

            var fleetRank = isBoss ? MonsterCombatRank.UniqueBoss : MonsterCombatRank.Soldier;
            var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(enemyLv, fleetRank);
            if (_session.Inventory != null)
                _session.Inventory.Gold += snap.SovereignsReward;
            _session.CrystalDust += snap.CrystalDustReward;
            if (_session.PlayerSquad != null)
            {
                for (int si = 0; si < _session.PlayerSquad.Count; si++)
                {
                    var member = _session.PlayerSquad[si];
                    if (member != null && member.IsAlive)
                        ExperienceSystem.AwardExperience(member, snap.XpReward, snap.JobPointsReward, null);
                }
            }

            bool isElite = isBoss || (meta != null && IsHeavyFleetShip(meta.ShipCatalogId));
            string displayLabel = !string.IsNullOrEmpty(sourceDisplayName)
                ? sourceDisplayName
                : TLocal("Nave Arconte", "Archon Ship");
            GrantAndAnnounceSpaceLoot(
                SpaceLootSourceKind.HostileFleetAgent,
                meta?.ShipCatalogId ?? "",
                planetId,
                enemyLv,
                isElite,
                isBoss,
                displayLabel);
        }

        public void SetFleetTacticalOrder(SpaceFleetTacticalOrder order)
        {
            if (_fleetEngine == null || _fleetEngine.CurrentOrder == order) return;
            _fleetEngine.SetTacticalOrder(order);
            OnFleetOrderChanged?.Invoke(order);

            switch (order)
            {
                case SpaceFleetTacticalOrder.FocusTarget_F1:
                    Transform smLock = TryGetSpaceMonsterLockTransform();
                    string tgt = _lockedEnemy != null && _lockedEnemy.IsAlive
                        ? TLocal(_lockedEnemy.DisplayNamePt, _lockedEnemy.DisplayNameEn)
                        : (_lockedSpaceMonsterIndex >= 0 && _lockedSpaceMonsterIndex < _spaceMonsters.Count && _spaceMonsters[_lockedSpaceMonsterIndex] != null && _spaceMonsters[_lockedSpaceMonsterIndex].IsAlive && smLock != null
                            ? TLocal(_spaceMonsters[_lockedSpaceMonsterIndex].Species.NamePt, _spaceMonsters[_lockedSpaceMonsterIndex].Species.NameEn)
                            : (_lockedFleetHostileIndex >= 0 ? ResolveFleetAgentDisplayName(_lockedFleetHostileIndex) : TLocal("ALVO TRAVADO [R]", "LOCKED TARGET [R]")));
                    OnToastMessage?.Invoke(TLocal(
                        $"[F1] FROTA ANU: FOGO CONCENTRADO EM {tgt}!",
                        $"[F1] ANU FLEET: FOCUS FIRE ON {tgt}!"));
                    break;
                case SpaceFleetTacticalOrder.EscortDome_F2:
                    OnToastMessage?.Invoke(TLocal(
                        "[F2] FROTA ANU: CÚPULA DE ESCOLTA (360m DA NAVE-MÃE)",
                        "[F2] ANU FLEET: ESCORT DOME (360m AROUND MOTHERSHIP)"));
                    break;
                default:
                    OnToastMessage?.Invoke(TLocal(
                        "[F3] FROTA ANU: ROMPER ÓRBITA · ATAQUE LIVRE!",
                        "[F3] ANU FLEET: BREAK ORBIT · FREE ENGAGEMENT!"));
                    break;
            }
        }

        private void TickAlliedAndOrbitalFleetBattle(float dt, bool readLiveInput)
        {
            if (_fleetEngine == null || _fleetRoot == null || PhysicsWorld?.Ship == null) return;

            // 1. Ordens táticas 100% New Input System ([F1], [F2], [F3])
            if (readLiveInput
                && !PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused()
                && !PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.f1Key.wasPressedThisFrame) SetFleetTacticalOrder(SpaceFleetTacticalOrder.FocusTarget_F1);
                    else if (kb.f2Key.wasPressedThisFrame) SetFleetTacticalOrder(SpaceFleetTacticalOrder.EscortDome_F2);
                    else if (kb.f3Key.wasPressedThisFrame) SetFleetTacticalOrder(SpaceFleetTacticalOrder.FreeBreakOrbit_F3);
                }
            }

            CosmicVec3 shipLocal = PhysicsWorld.Ship.Position;

            CosmicVec3 nearestPlanetPos = CosmicVec3.Zero;
            float nearestKeepOut = 0f;
            float bestDistSq = float.MaxValue;
            var bodies = PhysicsWorld.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                if (b == null) continue;
                float dx = b.Position.X - shipLocal.X;
                float dy = b.Position.Y - shipLocal.Y;
                float dz = b.Position.Z - shipLocal.Z;
                float dSq = dx * dx + dy * dy + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearestPlanetPos = b.Position;
                    nearestKeepOut = b.SurfaceRadius + 42f;
                }
            }

            bool hasLockedGuard = _lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null;
            SpaceMonsterEntity lockedMonster = null;
            Transform lockedMonsterTransform = null;
            if (!hasLockedGuard
                && _lockedSpaceMonsterIndex >= 0
                && _lockedSpaceMonsterIndex < _spaceMonsters.Count)
            {
                var smCand = _spaceMonsters[_lockedSpaceMonsterIndex];
                if (smCand != null && smCand.IsAlive && !smCand.Loco.IsReturningHome)
                {
                    lockedMonsterTransform = TryGetSpaceMonsterLockTransform();
                    if (lockedMonsterTransform != null)
                        lockedMonster = smCand;
                }
            }
            bool hasLockedMonster = lockedMonster != null && lockedMonsterTransform != null;
            bool hasLockedFleetFoe = !hasLockedGuard && !hasLockedMonster
                && _lockedFleetHostileIndex >= 0
                && _lockedFleetHostileIndex < _fleetEngine.AgentCount
                && _fleetEngine.CurrentAgents[_lockedFleetHostileIndex].Alive == 1
                && _fleetEngine.CurrentAgents[_lockedFleetHostileIndex].Faction == SpaceFleetFaction.HostileArchon;
            bool hasLockedEnemy = hasLockedGuard || hasLockedMonster || hasLockedFleetFoe;

            CosmicVec3 lockedLocal = CosmicVec3.Zero;
            if (hasLockedGuard)
            {
                Vector3 lp = _lockedEnemy.Root.position - SpaceOriginOffset;
                lockedLocal = new CosmicVec3(lp.x, lp.y, lp.z);
            }
            else if (hasLockedMonster)
            {
                Vector3 lp = lockedMonsterTransform.position - SpaceOriginOffset;
                lockedLocal = new CosmicVec3(lp.x, lp.y, lp.z);
            }
            else if (hasLockedFleetFoe)
            {
                lockedLocal = _fleetEngine.CurrentAgents[_lockedFleetHostileIndex].Position;
            }

            float guardHostileWeight = 0f;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsAlive || g.Root == null) continue;
                Vector3 gp = g.Root.position - SpaceOriginOffset;
                float dx = gp.x - shipLocal.X;
                float dy = gp.y - shipLocal.Y;
                float dz = gp.z - shipLocal.Z;
                if (dx * dx + dy * dy + dz * dz <= 1600f * 1600f)
                    guardHostileWeight += g.IsBoss ? 10f : 2.5f;
            }

            bool isMsDefense = IsMothershipDefenseMissionActive;
            bool isAct1 = IsCosmicStoryBattleActive
                && ActiveCosmicStoryAct != null
                && string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase);
            bool isAct5 = IsCosmicStoryBattleActive
                && ActiveCosmicStoryAct != null
                && string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act5Id, StringComparison.OrdinalIgnoreCase);
            bool isAct9 = IsCosmicStoryBattleActive
                && ActiveCosmicStoryAct != null
                && string.Equals(ActiveCosmicStoryAct.ActId, CosmicStoryCampaignCatalog.Act9Id, StringComparison.OrdinalIgnoreCase);

            Vector3 objectiveAnchorLocal = isMsDefense ? GetCosmicStoryObjectiveAnchorLocal() : Vector3.zero;
            if (isAct5 && TryGetLiveAct5ArkLocalPosAndRadius(out Vector3 liveArkPos, out float arkRadius))
            {
                objectiveAnchorLocal = liveArkPos;
                float safeArkRadius = Mathf.Clamp(arkRadius + 6f, 18f, SpaceFleetSimulationEngine.SafeSmallObjectiveRadiusMeters);
                _fleetEngine.MothershipHullRadiusMeters = safeArkRadius;
                _fleetEngine.SetDynamicObjectiveAnchor(
                    new CosmicVec3(liveArkPos.x, liveArkPos.y, liveArkPos.z),
                    safeArkRadius);
            }
            else if (isAct9)
            {
                float safeConvoyRadius = Mathf.Min(24f, SpaceFleetSimulationEngine.SafeSmallObjectiveRadiusMeters);
                _fleetEngine.MothershipHullRadiusMeters = safeConvoyRadius;
                _fleetEngine.SetDynamicObjectiveAnchor(
                    new CosmicVec3(objectiveAnchorLocal.x, objectiveAnchorLocal.y, objectiveAnchorLocal.z),
                    safeConvoyRadius);
            }
            else if (isAct1)
            {
                _fleetEngine.ClearDynamicObjectiveAnchor();
                _fleetEngine.MothershipHullRadiusMeters = 175f;
            }
            else if (isMsDefense)
            {
                float clampedRadius = Mathf.Clamp(
                    _fleetEngine.MothershipHullRadiusMeters > 0f ? _fleetEngine.MothershipHullRadiusMeters : 24f,
                    18f,
                    SpaceFleetSimulationEngine.SafeSmallObjectiveRadiusMeters);
                _fleetEngine.MothershipHullRadiusMeters = clampedRadius;
                _fleetEngine.SetDynamicObjectiveAnchor(
                    new CosmicVec3(objectiveAnchorLocal.x, objectiveAnchorLocal.y, objectiveAnchorLocal.z),
                    clampedRadius);
            }
            else
            {
                _fleetEngine.ClearDynamicObjectiveAnchor();
            }

            CosmicVec3 simAnchor = isMsDefense
                ? new CosmicVec3(objectiveAnchorLocal.x, objectiveAnchorLocal.y, objectiveAnchorLocal.z)
                : shipLocal;

            bool hasRealMothership = GetPlanetaryMothershipHub() != null || _planetaryMothershipVisual != null;
            if (hasRealMothership)
            {
                Vector3 realMsLocal = GetMothershipLocalPosition();
                _fleetEngine.SetPlanetaryMothershipObstacle(
                    new CosmicVec3(realMsLocal.x, realMsLocal.y, realMsLocal.z),
                    SpaceFlightPhysicsWorld.PlanetaryMothershipCollisionRadius);
            }
            else
            {
                _fleetEngine.SetPlanetaryMothershipObstacle(CosmicVec3.Zero, 0f);
            }

            bool invuln = InvulnerabilityGuard.IsInvulnerable;
            bool showcaseBattle = invuln || IsCosmicAct1IntroPaused || IsAct1CutscenePlaying;
            bool prevPreventKills = _fleetEngine.PreventHostileKillsDuringIntro;
            int shotCount = 0;
            try
            {
                if (showcaseBattle)
                    _fleetEngine.PreventHostileKillsDuringIntro = true;

                shotCount = _fleetEngine.Step(
                    dt,
                    simAnchor,
                    nearestPlanetPos,
                    nearestKeepOut,
                    hasLockedEnemy,
                    lockedLocal,
                    guardHostileWeight);
            }
            finally
            {
                _fleetEngine.PreventHostileKillsDuringIntro = prevPreventKills;
            }

            // 2. Sincroniza Transforms das malhas 3D + Habilidades de Assinatura periódicas da Frota!
            var agents = _fleetEngine.CurrentAgents;
            int agentCount = Math.Min(_fleetEngine.AgentCount, _fleetShipObjects.Count);
            if (agentCount > 0)
                Array.Clear(_agentFiredThisTick, 0, Math.Min(agentCount, _agentFiredThisTick.Length));

            for (int i = 0; i < agentCount; i++)
            {
                var go = _fleetShipObjects[i];
                if (go == null) continue;
                bool alive = agents[i].Alive == 1;
                if (go.activeSelf != alive)
                {
                    go.SetActive(alive);
                    if (!alive)
                    {
                        FleetShipRuntimeMeta meta = i < _fleetShipMetas.Count ? _fleetShipMetas[i] : null;
                        bool isBoss = meta != null && meta.IsBoss;
                        SpaceFleetShipClass shipClass = agents[i].ShipClass;
                        Vector3 boomWorld = SpaceOriginOffset + new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                        RemoveMothershipFleetThreat(i);
                        DisposeFleetShipDamageVfx(meta);
                        ClearFleetPropulsionVfx(meta);
                        if (meta != null)
                        {
                            meta.ActiveTelegraphSkill = null;
                            meta.ActiveTelegraphSkillId = null;
                        }
                        CancelEnemyShipTelegraphsForCaster(go.transform);
                        NotifyHostileInvalidated(SpaceMissileTargetKind.FleetHostile, i, BuildFleetAimId(i, meta));
                        SpawnFleetShipDeathExplosion(boomWorld, meta, agents[i].Faction, shipClass, isBoss);
                        PlayFleetExplosionSfx(boomWorld, isBoss, shipClass);
                        if (_lockedFleetHostileIndex == i) _lockedFleetHostileIndex = -1;
                        if (agents[i].Faction == SpaceFleetFaction.HostileArchon)
                        {
                            bool playerCredit = _fleetEngine.WasRecentlyTaggedByPlayer(i);
                            if (playerCredit)
                            {
                                TotalSpaceKills++;
                                CurrentKillStreak++;
                                GrantHostileFleetAgentKillRewards(meta, isBoss, ResolveFleetAgentDisplayName(i));
                            }
                            NotifyHostileFleetAgentKilled(fromPlayer: playerCredit);
                        }
                    }
                }
                if (!alive) continue;

                var a = agents[i];
                Vector3 worldPos = SpaceOriginOffset + new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                go.transform.localPosition = new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                Vector3 fwd = new Vector3(a.Forward.X, a.Forward.Y, a.Forward.Z);
                if (fwd.sqrMagnitude > 0.001f)
                    go.transform.localRotation = Quaternion.LookRotation(fwd, Vector3.up);

                // Habilidades especiais autônomas aliadas e propulsão volumétrica (skills hostis vêm de LastStepSkillEvents!)
                if (i < _fleetShipMetas.Count && _fleetShipMetas[i] != null)
                {
                    var meta = _fleetShipMetas[i];
                    float fleetClock = PhysicsWorld != null ? PhysicsWorld.SimulationClockSeconds : Time.time;
                    UpdateFleetShipDamageVfx(go, meta, in a);

                    if (meta.ArkThrusters != null)
                    {
                        meta.ArkThrusters.ApplyReactorAndThreatState(
                            driveMode: meta.IsBoss ? 2 : 1,
                            thrusterPips: meta.IsBoss ? 6 : MotherShipThrusterVfxController.NeutralThrusterPips,
                            thermalLoad01: meta.IsBoss ? 0.55f : 0.30f,
                            fuelDepleted: false,
                            hasActiveThreat: AliveHostileFleetCount > 0 && a.Faction == SpaceFleetFaction.AlliedAnu,
                            dt: dt,
                            clockSeconds: fleetClock);
                    }

                    if (meta.PropulsionThrusters != null && meta.PropulsionThrusters.Count > 0)
                    {
                        UpdateFleetShipPropulsionVfx(meta, in a, worldPos, fleetClock);
                    }

                    if (a.Faction == SpaceFleetFaction.AlliedAnu)
                    {
                        meta.SpecialSkillTimer -= dt;
                        if (meta.SpecialSkillTimer <= 0f)
                        {
                            meta.SpecialSkillTimer = meta.IsBoss ? 9.5f : 13.0f;
                            if (meta.ShipCatalogId == "ship_anu_astrolabe_frigate" || meta.ShipCatalogId == "ship_anu_ark_planetary")
                            {
                                if (!showcaseBattle)
                                {
                                    _fleetEngine.HealAllAllies(0.08f);
                                    if (!_isSpaceShipDead)
                                        CombatState.CurrentShieldHp = Mathf.Min(CurrentStats.MaxShieldHp, CombatState.CurrentShieldHp + CurrentStats.MaxShieldHp * 0.07f);
                                }
                                SpawnUniqueRingWaveVfx(worldPos, new Color(0.24f, 0.94f, 0.98f), 4f, 38f, 0.95f, allowLargeBossRadius: true);
                            }
                            else if (meta.ShipCatalogId == "ship_anu_railgun_destroyer"
                                     && a.AssignedTargetIndex >= 0
                                     && a.AssignedTargetIndex < agentCount
                                     && agents[a.AssignedTargetIndex].Alive == 1
                                     && agents[a.AssignedTargetIndex].Faction == SpaceFleetFaction.HostileArchon)
                            {
                                Vector3 tgtW = SpaceOriginOffset + new Vector3(agents[a.AssignedTargetIndex].Position.X, agents[a.AssignedTargetIndex].Position.Y, agents[a.AssignedTargetIndex].Position.Z);
                                SpawnUniqueBeamVfx(worldPos, tgtW, new Color(0.32f, 0.92f, 1.00f), new Color(1.00f, 0.84f, 0.30f), 1.35f, 0.55f);
                                if (!showcaseBattle)
                                    DamageSingleHostileFleetAgent(a.AssignedTargetIndex, a.WeaponDamage * 2.2f, isCrit: false, fromPlayer: false);
                            }
                        }
                    }
                }
            }

            // 2b. Consome habilidades reais telegrafadas e liberadas pela Armada Arconte (SpaceFleetSimulationEngine.LastStepSkillEvents)
            ConsumeHostileFleetSkillEvents(shipLocal, isMsDefense, showcaseBattle, invuln, agentCount);

            // 3. Processa disparos da frota -> ring-buffer GPU-Instanced + dano real [R] -> [F1] + defesa/retaliação da Nave-Mãe
            for (int s = 0; s < shotCount; s++)
            {
                var shot = _fleetEngine.GetShotEvent(s);
                if (shot.AttackerAgentIndex >= 0 && shot.AttackerAgentIndex < _agentFiredThisTick.Length)
                    _agentFiredThisTick[shot.AttackerAgentIndex] = true;

                Vector3 startW = SpaceOriginOffset + new Vector3(shot.Origin.X, shot.Origin.Y, shot.Origin.Z);
                Vector3 endW = SpaceOriginOffset + new Vector3(shot.EndPoint.X, shot.EndPoint.Y, shot.EndPoint.Z);
                EnqueueFleetLaserSalvo(startW, endW, shot.Faction, shot.AttackerAgentIndex, shot.Damage);

                if (shot.VictimAgentIndex == SpaceFleetSimulationEngine.VictimLockedEnemyCode
                    && hasLockedGuard
                    && _lockedEnemy != null
                    && _lockedEnemy.IsAlive)
                {
                    if (!showcaseBattle)
                    {
                        float dmg = Mathf.Max(2f, shot.Damage * 0.25f);
                        ApplyAllyDamageToEnemyGuard(_lockedEnemy, shot.AttackerAgentIndex, dmg, endW - SpaceOriginOffset, false);
                        hasLockedGuard = _lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null;
                    }
                }
                else if (shot.VictimAgentIndex == SpaceFleetSimulationEngine.VictimLockedEnemyCode
                         && hasLockedMonster
                         && lockedMonster != null
                         && lockedMonster.IsAlive
                         && !lockedMonster.Loco.IsReturningHome)
                {
                    if (!showcaseBattle)
                    {
                        float dmg = Mathf.Max(3f, shot.Damage * 0.35f);
                        DamageSingleSpaceMonsterFromAlly(lockedMonster, shot.AttackerAgentIndex, dmg, endW - SpaceOriginOffset, false);
                        hasLockedMonster = lockedMonster.IsAlive && !lockedMonster.Loco.IsReturningHome;
                    }
                }
                else if (shot.VictimAgentIndex == SpaceFleetSimulationEngine.VictimLockedEnemyCode
                         && hasLockedFleetFoe
                         && _lockedFleetHostileIndex >= 0
                         && _lockedFleetHostileIndex < _fleetEngine.AgentCount
                         && _fleetEngine.CurrentAgents[_lockedFleetHostileIndex].Alive == 1)
                {
                    if (!showcaseBattle)
                    {
                        DamageSingleHostileFleetAgent(_lockedFleetHostileIndex, Mathf.Max(4f, shot.Damage * 0.55f), isCrit: false, fromPlayer: false, triggerRecentHit: false);
                        hasLockedFleetFoe = _lockedFleetHostileIndex >= 0
                            && _lockedFleetHostileIndex < _fleetEngine.AgentCount
                            && _fleetEngine.CurrentAgents[_lockedFleetHostileIndex].Alive == 1;
                    }
                }
                else if (shot.VictimAgentIndex == SpaceFleetSimulationEngine.VictimPlayerMothershipCode)
                {
                    if (shot.Faction == SpaceFleetFaction.HostileArchon && shot.AttackerAgentIndex >= 0)
                        RecordMothershipFleetThreat(shot.AttackerAgentIndex);

                    if (isMsDefense)
                    {
                        if (!invuln && !_isSpaceShipDead)
                            ApplyMothershipDefenseDamage(Mathf.Max(6f, shot.Damage * 0.85f));
                        if (_mothershipImpactVfxCooldown <= 0f)
                        {
                            _mothershipImpactVfxCooldown = 0.28f;
                            SpawnUniqueRingWaveVfx(endW, new Color(1.00f, 0.28f, 0.48f), 4f, 24f, 0.36f, allowLargeBossRadius: true);
                            SpawnUniqueRingWaveVfx(endW, new Color(0.28f, 0.94f, 1.00f), 6f, 20f, 0.30f, allowLargeBossRadius: true);
                            NotifyMothershipShieldHitSfx(endW);
                        }
                    }
                    else if (!invuln
                             && !_isSpaceShipDead
                             && !showcaseBattle
                             && _spawnGraceTimer <= 0f
                             && !CombatState.IsDamageImmune
                             && !ActiveUniqueSkills.PhaseInvulnerableActive)
                    {
                        float dmgReduction = 1f - Mathf.Clamp01(ActiveUniqueSkills.DamageReductionFraction);
                        float incoming = Mathf.Max(1.2f, shot.Damage * 0.16f * dmgReduction);
                        bool emergency = CombatState.ApplyIncomingDamage(incoming, CurrentStats, out _);
                        Vector3 playerW = SpaceOriginOffset + new Vector3(shipLocal.X, shipLocal.Y, shipLocal.Z);
                        Vector3 hitWorldPos = (endW - playerW).sqrMagnitude > 0.25f ? endW : startW;
                        NotifyShieldImpactPulse(0.32f, heavyImpact: false, hitWorldPos: hitWorldPos);
                        if (ActiveUniqueSkills.ThornsShieldActive
                            && shot.Faction == SpaceFleetFaction.HostileArchon
                            && shot.AttackerAgentIndex >= 0
                            && shot.AttackerAgentIndex < _fleetEngine.AgentCount)
                        {
                            DamageSingleHostileFleetAgent(
                                shot.AttackerAgentIndex,
                                Mathf.Max(8f, shot.Damage * 0.35f),
                                isCrit: false,
                                fromPlayer: true,
                                triggerRecentHit: false);
                        }
                        if (emergency)
                        {
                            HandlePlayerSpaceShipFatalDeath(
                                playerW,
                                causePt: "CASCO DESTRUÍDO PELA FROTA INIMIGA!",
                                causeEn: "HULL DESTROYED BY HOSTILE FLEET!",
                                relocateToPlanetaryMothership: false);
                        }
                    }
                }
            }

            // 3b. Escolta aliada ANU -> inimigos externos (_enemyGuards / _spaceMonsters) em voo livre ([F2]/[F3] ou sem trava)
            TickAlliedExternalEscortVolleys(dt, shipLocal, simAnchor, isMsDefense, hasLockedEnemy, showcaseBattle, agentCount);

            // 4. Desenha todos os feixes de frota em 2 draw calls GPU-Instanced (0 GameObjects!)
            RenderInstancedFleetLasers(dt);

            // 5. Atualiza VFX Next-Gen pooled de habilidades de naves inimigas (telégrafos, feixes e explosões volumétricas)
            TickEnemyShipSkillVfx(dt);
        }

        private bool TryGetLiveAct5ArkLocalPosAndRadius(out Vector3 arkLocalPos, out float arkVisualRadius)
        {
            arkLocalPos = Vector3.zero;
            arkVisualRadius = 15.5f;
            if (_fleetEngine == null) return false;
            var agents = _fleetEngine.CurrentAgents;
            int count = Math.Min(_fleetEngine.AgentCount, _fleetShipMetas.Count);
            int fallbackIdx = -1;
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.AlliedAnu) continue;
                var meta = _fleetShipMetas[i];
                if (meta == null || !string.Equals(meta.ShipCatalogId, SpaceFlightPhysicsWorld.PlanetaryMothershipShipId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!meta.IsPlayerHangarShip)
                {
                    arkLocalPos = new Vector3(agents[i].Position.X, agents[i].Position.Y, agents[i].Position.Z);
                    arkVisualRadius = meta.VisualRadius;
                    return true;
                }
                if (fallbackIdx < 0) fallbackIdx = i;
            }
            if (fallbackIdx >= 0)
            {
                arkLocalPos = new Vector3(agents[fallbackIdx].Position.X, agents[fallbackIdx].Position.Y, agents[fallbackIdx].Position.Z);
                arkVisualRadius = _fleetShipMetas[fallbackIdx].VisualRadius;
                return true;
            }
            return false;
        }

        private void TickAlliedExternalEscortVolleys(
            float dt,
            CosmicVec3 shipLocal,
            CosmicVec3 simAnchor,
            bool isMsDefense,
            bool hasLockedEnemy,
            bool showcaseBattle,
            int agentCount)
        {
            if (_fleetEngine == null || agentCount <= 0) return;

            var agents = _fleetEngine.CurrentAgents;
            int metaCount = Math.Min(agentCount, _fleetShipMetas.Count);
            bool anyReady = false;
            for (int i = 0; i < metaCount; i++)
            {
                if (agents[i].Alive == 0 || agents[i].Faction != SpaceFleetFaction.AlliedAnu) continue;
                var meta = _fleetShipMetas[i];
                if (meta == null) continue;
                if (meta.ExternalVolleyCooldown > 0f)
                    meta.ExternalVolleyCooldown -= dt;
                if (meta.ExternalVolleyCooldown <= 0f)
                    anyReady = true;
            }

            if (!anyReady) return;
            if (_fleetEngine.CurrentOrder == SpaceFleetTacticalOrder.FocusTarget_F1 && hasLockedEnemy) return;

            Vector3 shipPosLocal = new Vector3(shipLocal.X, shipLocal.Y, shipLocal.Z);
            Vector3 anchorPosLocal = new Vector3(simAnchor.X, simAnchor.Y, simAnchor.Z);

            // Early-out zero-GC: se nenhum guarda (1400 + 950 = 2350m) ou monstro elegível (1400 + 750 = 2150m) estiver ao alcance de qualquer aliado próximo, evita varreduras extras
            const float guardEarlyOutRange = 1400f + AlliedExternalTargetRange;
            const float monsterEarlyOutRange = 1400f + AlliedExternalMonsterTargetRange;
            bool anyExternalTargetNear = FindNearestAliveEnemyGuard(shipPosLocal, guardEarlyOutRange) != null
                || FindNearestEligibleAlliedTargetSpaceMonster(shipPosLocal, shipPosLocal, monsterEarlyOutRange) != null
                || (isMsDefense && (FindNearestAliveEnemyGuard(anchorPosLocal, guardEarlyOutRange) != null
                    || FindNearestEligibleAlliedTargetSpaceMonster(anchorPosLocal, shipPosLocal, monsterEarlyOutRange) != null));
            if (!anyExternalTargetNear) return;

            int shotsFired = 0;
            int startIdx = metaCount > 0 ? (_alliedExternalRoundRobinCursor % metaCount) : 0;
            const float nearbyAllyRadSq = 1400f * 1400f;
            float allyDamageMult = _fleetEngine.AlliedStoryDamageCapMult * _fleetEngine.AlliedSkillDamageBuffMult;

            for (int step = 0; step < metaCount && shotsFired < MaxAlliedExternalShotsPerTick; step++)
            {
                int idx = (startIdx + step) % metaCount;
                var a = agents[idx];
                if (a.Alive == 0 || a.Faction != SpaceFleetFaction.AlliedAnu) continue;

                var meta = _fleetShipMetas[idx];
                if (meta == null || meta.ExternalVolleyCooldown > 0f) continue;
                if (idx < _agentFiredThisTick.Length && _agentFiredThisTick[idx]) continue;

                Vector3 allyLocal = new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
                bool nearPlayer = (allyLocal - shipPosLocal).sqrMagnitude <= nearbyAllyRadSq;
                bool nearAnchor = isMsDefense && (allyLocal - anchorPosLocal).sqrMagnitude <= nearbyAllyRadSq;
                if (!nearPlayer && !nearAnchor) continue;

                EnemyGuardShip bestGuard = FindNearestAliveEnemyGuard(allyLocal, AlliedExternalTargetRange);
                SpaceMonsterEntity bestMonster = FindNearestEligibleAlliedTargetSpaceMonster(
                    allyLocal,
                    shipPosLocal,
                    AlliedExternalMonsterTargetRange);
                bool guardValid = bestGuard != null && bestGuard.IsAlive && bestGuard.Root != null;
                bool monsterValid = bestMonster != null && bestMonster.IsAlive && bestMonster.Root != null && !bestMonster.Loco.IsReturningHome;
                if (!guardValid && !monsterValid) continue;

                bool pickGuard = guardValid;
                Vector3 targetLocal = Vector3.zero;
                if (guardValid && monsterValid)
                {
                    Vector3 gLocal = bestGuard.Root.position - SpaceOriginOffset;
                    Vector3 mLocal = bestMonster.Root.position - SpaceOriginOffset;
                    pickGuard = (gLocal - allyLocal).sqrMagnitude <= (mLocal - allyLocal).sqrMagnitude;
                    targetLocal = pickGuard ? gLocal : mLocal;
                }
                else
                {
                    targetLocal = (guardValid ? bestGuard.Root.position : bestMonster.Root.position) - SpaceOriginOffset;
                }

                Vector3 toTarget = targetLocal - allyLocal;
                float distToTarget = toTarget.magnitude;
                if (distToTarget <= 0.1f) continue;
                Vector3 dirToTarget = toTarget / distToTarget;

                Vector3 allyFwd = new Vector3(a.Forward.X, a.Forward.Y, a.Forward.Z);
                if (allyFwd.sqrMagnitude > 0.001f)
                    allyFwd.Normalize();
                else
                    allyFwd = Vector3.forward;

                float minCos = SpaceFleetSimulationEngine.GetFireConeMinCos(a.ShipClass);
                if (Vector3.Dot(allyFwd, dirToTarget) < minCos)
                    continue;

                Vector3 jitter = new Vector3(
                    UnityEngine.Random.Range(-1.2f, 1.2f),
                    UnityEngine.Random.Range(-1.0f, 1.0f),
                    UnityEngine.Random.Range(-1.2f, 1.2f));
                Vector3 startW = SpaceOriginOffset + allyLocal + allyFwd * 4.5f;
                Vector3 hitLocal = targetLocal + jitter;
                Vector3 endW = SpaceOriginOffset + hitLocal;
                float rawDmg = Mathf.Max(1f, a.WeaponDamage * allyDamageMult);

                EnqueueFleetLaserSalvo(startW, endW, SpaceFleetFaction.AlliedAnu, idx, rawDmg);
                meta.ExternalVolleyCooldown = AlliedExternalVolleyInterval + UnityEngine.Random.Range(-0.08f, 0.14f);

                if (!showcaseBattle)
                {
                    if (pickGuard)
                        ApplyAllyDamageToEnemyGuard(bestGuard, idx, Mathf.Max(1f, rawDmg * 0.42f), hitLocal, false);
                    else
                        DamageSingleSpaceMonsterFromAlly(bestMonster, idx, Mathf.Max(1f, rawDmg * 0.48f), hitLocal, false);
                }

                shotsFired++;
                _alliedExternalRoundRobinCursor = (idx + 1) % metaCount;
            }
        }

        private SpaceMonsterEntity FindNearestEligibleAlliedTargetSpaceMonster(
            Vector3 allyLocal,
            Vector3 shipPosLocal,
            float maxDistFromAlly)
        {
            if (maxDistFromAlly <= 0f || _spaceMonsters == null || _spaceMonsters.Count == 0)
                return null;

            float bestSq = maxDistFromAlly * maxDistFromAlly;
            const float peacefulPlayerRangeSq = AlliedExternalPeacefulMonsterPlayerRange * AlliedExternalPeacefulMonsterPlayerRange;
            SpaceMonsterEntity best = null;

            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                SpaceMonsterEntity m = _spaceMonsters[i];
                if (m == null || !m.IsAlive || m.Root == null || m.Loco.IsReturningHome)
                    continue;

                Vector3 mLocal = new Vector3(m.Loco.Position.X, m.Loco.Position.Y, m.Loco.Position.Z);
                if (!m.InCombat && (mLocal - shipPosLocal).sqrMagnitude > peacefulPlayerRangeSq)
                    continue;

                float dSq = (mLocal - allyLocal).sqrMagnitude;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = m;
                }
            }

            return best;
        }

        private float ComputeFleetBoltThickness(int attackerAgentIndex, float damage, out bool isTwinBolt)
        {
            isTwinBolt = false;
            if (_fleetEngine != null && attackerAgentIndex >= 0 && attackerAgentIndex < _fleetEngine.AgentCount)
            {
                var cls = _fleetEngine.CurrentAgents[attackerAgentIndex].ShipClass;
                switch (cls)
                {
                    case SpaceFleetShipClass.SiegeCruiser:
                        return Mathf.Clamp(3.6f + damage * 0.012f, 3.6f, FleetLaserMaxThickness);
                    case SpaceFleetShipClass.Frigate:
                        return Mathf.Clamp(2.75f + damage * 0.018f, 2.75f, 3.6f);
                    default:
                        isTwinBolt = true;
                        return Mathf.Clamp(FleetLaserMinThickness + damage * 0.020f, FleetLaserMinThickness, 2.8f);
                }
            }
            return Mathf.Clamp(FleetLaserThickness + (damage - 18f) * 0.025f, FleetLaserMinThickness, FleetLaserMaxThickness);
        }

        private void EnqueueFleetLaserSalvo(Vector3 startW, Vector3 endW, SpaceFleetFaction faction, int attackerAgentIndex, float damage)
        {
            float thickness = ComputeFleetBoltThickness(attackerAgentIndex, damage, out bool isTwinBolt);
            if (!isTwinBolt)
            {
                EnqueueFleetLaserBolt(startW, endW, faction, thickness);
                return;
            }

            Vector3 delta = endW - startW;
            float len = delta.magnitude;
            if (len < 0.6f) return;

            Vector3 dir = delta / len;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 0.001f)
                side = Vector3.Cross(dir, Vector3.right);
            side = side.normalized * 1.35f;

            EnqueueFleetLaserBolt(startW - side, endW - side * 0.35f, faction, thickness);
            EnqueueFleetLaserBolt(startW + side, endW + side * 0.35f, faction, thickness);
        }

        private void EnqueueFleetLaserBolt(Vector3 startW, Vector3 endW, SpaceFleetFaction faction, float thickness = FleetLaserThickness)
        {
            Vector3 delta = endW - startW;
            float len = delta.magnitude;
            if (len < 0.6f) return;

            float clampedThickness = Mathf.Clamp(thickness, FleetLaserMinThickness, FleetLaserMaxThickness);
            var bolt = new ActiveFleetLaserBolt
            {
                MidPoint = startW + delta * 0.5f,
                Rotation = Quaternion.LookRotation(delta / len, Vector3.up),
                Scale = new Vector3(clampedThickness, clampedThickness, len),
                RemainingTime = FleetLaserVisualDuration
            };

            if (faction == SpaceFleetFaction.AlliedAnu)
            {
                _alliedFleetBolts[_alliedBoltCursor] = bolt;
                _alliedBoltCursor = (_alliedBoltCursor + 1) % MaxInstancedFleetBoltsPerFaction;
            }
            else
            {
                _hostileFleetBolts[_hostileBoltCursor] = bolt;
                _hostileBoltCursor = (_hostileBoltCursor + 1) % MaxInstancedFleetBoltsPerFaction;
            }
        }

        private void RenderInstancedFleetLasers(float dt)
        {
            if (_fleetLaserUnitMesh == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            int alliedCount = PackFleetLaserMatrices(_alliedFleetBolts, _alliedFleetMatrices, dt);
            if (alliedCount > 0 && _alliedFleetLaserMat != null)
            {
                Graphics.DrawMeshInstanced(
                    _fleetLaserUnitMesh,
                    0,
                    _alliedFleetLaserMat,
                    _alliedFleetMatrices,
                    alliedCount,
                    null,
                    UnityEngine.Rendering.ShadowCastingMode.Off,
                    false,
                    0,
                    null);
            }

            int hostileCount = PackFleetLaserMatrices(_hostileFleetBolts, _hostileFleetMatrices, dt);
            if (hostileCount > 0 && _hostileFleetLaserMat != null)
            {
                Graphics.DrawMeshInstanced(
                    _fleetLaserUnitMesh,
                    0,
                    _hostileFleetLaserMat,
                    _hostileFleetMatrices,
                    hostileCount,
                    null,
                    UnityEngine.Rendering.ShadowCastingMode.Off,
                    false,
                    0,
                    null);
            }
        }

        private static int PackFleetLaserMatrices(ActiveFleetLaserBolt[] bolts, Matrix4x4[] matrices, float dt)
        {
            int count = 0;
            for (int i = 0; i < bolts.Length; i++)
            {
                if (bolts[i].RemainingTime <= 0f) continue;
                bolts[i].RemainingTime -= dt;
                if (bolts[i].RemainingTime <= 0f) continue;

                float shrink = Mathf.Clamp01(0.45f + bolts[i].RemainingTime / FleetLaserVisualDuration * 0.55f);
                Vector3 s = new Vector3(bolts[i].Scale.x * shrink, bolts[i].Scale.y * shrink, bolts[i].Scale.z);
                matrices[count++] = Matrix4x4.TRS(bolts[i].MidPoint, bolts[i].Rotation, s);
            }
            return count;
        }

        private void EnsureFleetInstancedLaserResources()
        {
            if (_fleetLaserUnitMesh == null)
                _fleetLaserUnitMesh = BuildCrossedLaserUnitMesh();

            var sh = Resources.Load<Shader>(FleetLaserShaderResource)
                  ?? Shader.Find("PlanetDiscover/URP/FleetLaserInstanced")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");

            if (_alliedFleetLaserMat == null && sh != null)
            {
                _alliedFleetLaserMat = new Material(sh)
                {
                    name = "Mat_FleetLaser_AlliedAnu",
                    enableInstancing = true
                };
                if (_alliedFleetLaserMat.HasProperty("_BeamColor"))
                    _alliedFleetLaserMat.SetColor("_BeamColor", new Color(0.55f, 3.05f, 3.90f, 1f));
                if (_alliedFleetLaserMat.HasProperty("_CoreSharpness"))
                    _alliedFleetLaserMat.SetFloat("_CoreSharpness", 3.1f);
            }

            if (_hostileFleetLaserMat == null && sh != null)
            {
                _hostileFleetLaserMat = new Material(sh)
                {
                    name = "Mat_FleetLaser_HostileArchon",
                    enableInstancing = true
                };
                if (_hostileFleetLaserMat.HasProperty("_BeamColor"))
                    _hostileFleetLaserMat.SetColor("_BeamColor", new Color(3.85f, 0.38f, 0.86f, 1f));
                if (_hostileFleetLaserMat.HasProperty("_CoreSharpness"))
                    _hostileFleetLaserMat.SetFloat("_CoreSharpness", 3.0f);
            }
        }

        private static Mesh BuildCrossedLaserUnitMesh()
        {
            var mesh = new Mesh { name = "FleetLaserCrossedUnitMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3(0f, -0.5f, -0.5f),
                new Vector3(0f,  0.5f, -0.5f),
                new Vector3(0f,  0.5f,  0.5f),
                new Vector3(0f, -0.5f,  0.5f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            mesh.triangles = new[]
            {
                0, 2, 1, 0, 3, 2,
                4, 6, 5, 4, 7, 6
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void EnsureFleetExplosionAudioAssets()
        {
            if (!_fleetExplosionClipsLoaded)
            {
                _fleetExplosionClipsLoaded = true;
                _fleetExplosionNormalClip = Resources.Load<AudioClip>(FleetExplosionNormalSfxResource);
                _fleetExplosionBossClip = Resources.Load<AudioClip>(FleetExplosionBossSfxResource);
            }

            if (_fleetExplosionAudioSrc == null && _fleetRoot != null)
            {
                var go = new GameObject("FleetExplosionAudioSource");
                go.transform.SetParent(_fleetRoot, false);
                _fleetExplosionAudioSrc = go.AddComponent<AudioSource>();
                _fleetExplosionAudioSrc.playOnAwake = false;
                _fleetExplosionAudioSrc.loop = false;
                _fleetExplosionAudioSrc.spatialBlend = 0f;
                _fleetExplosionAudioSrc.dopplerLevel = 0f;
                _fleetExplosionAudioSrc.pitch = 1f;
            }
        }

        private void PlayFleetExplosionSfx(Vector3 worldPos, bool isBoss, SpaceFleetShipClass shipClass)
        {
            if (!Application.isPlaying) return;
            float now = Time.unscaledTime;
            float minCd = isBoss ? FleetExplosionBossSfxCooldownSeconds : FleetExplosionSfxCooldownSeconds;
            if (now - _fleetExplosionLastPlayUnscaledTime < minCd) return;

            Vector3 listenerPos;
            if (_flightCamera != null)
                listenerPos = _flightCamera.transform.position;
            else if (PhysicsWorld?.Ship != null)
                listenerPos = SpaceOriginOffset + new Vector3(PhysicsWorld.Ship.Position.X, PhysicsWorld.Ship.Position.Y, PhysicsWorld.Ship.Position.Z);
            else
                return;

            float dist = Vector3.Distance(worldPos, listenerPos);
            if (dist >= FleetExplosionMaxAudibleDistanceMeters) return;
            float atten = dist <= 140f ? 1f : Mathf.Clamp01(1f - (dist - 140f) / (FleetExplosionMaxAudibleDistanceMeters - 140f));
            atten *= atten;

            float baseVol = isBoss ? 0.62f : (shipClass == SpaceFleetShipClass.SiegeCruiser ? 0.44f : 0.28f);
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * baseVol * atten);
            if (vol <= 0.008f) return;

            EnsureFleetExplosionAudioAssets();
            AudioClip clip = (isBoss || shipClass == SpaceFleetShipClass.SiegeCruiser)
                ? (_fleetExplosionBossClip ?? _fleetExplosionNormalClip)
                : (_fleetExplosionNormalClip ?? _fleetExplosionBossClip);
            if (clip == null || _fleetExplosionAudioSrc == null || !_fleetExplosionAudioSrc.isActiveAndEnabled)
                return;

            _fleetExplosionLastPlayUnscaledTime = now;
            _fleetExplosionAudioSrc.pitch = isBoss ? 0.88f : UnityEngine.Random.Range(0.92f, 1.08f);
            _fleetExplosionAudioSrc.PlayOneShot(clip, vol);
        }

        private void UpdateFleetShipDamageVfx(GameObject shipGo, FleetShipRuntimeMeta meta, in SpaceFleetAgent agent)
        {
            if (shipGo == null || meta == null) return;
            bool isCapital = meta.IsBoss || agent.ShipClass == SpaceFleetShipClass.SiegeCruiser || meta.VisualRadius >= 7.5f;
            if (!isCapital || agent.MaxHealth <= 0.1f)
            {
                if (meta.DamageVfxActive)
                    StopFleetShipDamageVfx(meta);
                return;
            }

            float hpRatio = agent.Health / agent.MaxHealth;
            if (hpRatio < 0.60f)
            {
                EnsureFleetShipDamageVfx(shipGo, meta);
                float sev = Mathf.Clamp01((0.60f - hpRatio) / 0.50f);
                if (meta.DamageVfxRoot != null && !meta.DamageVfxRoot.activeSelf)
                    meta.DamageVfxRoot.SetActive(true);
                if (meta.DamageSmokePs != null)
                {
                    var sem = meta.DamageSmokePs.emission;
                    sem.rateOverTime = Mathf.Lerp(4f, 14f, sev);
                    if (!meta.DamageSmokePs.isPlaying) meta.DamageSmokePs.Play();
                }
                if (meta.DamageSparksPs != null)
                {
                    var kem = meta.DamageSparksPs.emission;
                    kem.rateOverTime = Mathf.Lerp(3f, 12f, sev);
                    if (!meta.DamageSparksPs.isPlaying) meta.DamageSparksPs.Play();
                }
                meta.DamageVfxActive = true;
            }
            else if (hpRatio >= 0.65f && meta.DamageVfxActive)
            {
                StopFleetShipDamageVfx(meta);
            }
        }

        private void EnsureFleetShipDamageVfx(GameObject shipGo, FleetShipRuntimeMeta meta)
        {
            if (meta.DamageVfxRoot != null) return;

            var root = new GameObject("CapitalDamageVfx");
            root.transform.SetParent(shipGo.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            float radiusScale = Mathf.Max(2.4f, meta.VisualRadius * 0.45f);
            Texture2D softTex = CreateSoftSpaceDustTexture();
            Material smokeMat = SkillWorldVfx.MaterialFor(softTex, additive: false);
            Material sparkMat = SkillWorldVfx.MaterialFor(softTex, additive: true);

            // Subtle dark warm smoke trail
            var smokeGo = new GameObject("DamageSmoke");
            smokeGo.transform.SetParent(root.transform, false);
            var smokePs = smokeGo.AddComponent<ParticleSystem>();
            var sm = smokePs.main;
            sm.loop = true;
            sm.playOnAwake = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(radiusScale * 0.45f, radiusScale * 1.05f);
            sm.maxParticles = 28;
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.18f, 0.14f, 0.13f, 0.48f), new Color(0.45f, 0.24f, 0.12f, 0.36f));
            var sem = smokePs.emission;
            sem.rateOverTime = 0f;
            var ssh = smokePs.shape;
            ssh.enabled = true;
            ssh.shapeType = ParticleSystemShapeType.Sphere;
            ssh.radius = radiusScale * 0.85f;
            var scol = smokePs.colorOverLifetime;
            scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.48f, 0.18f), 0f), new GradientColorKey(new Color(0.16f, 0.14f, 0.15f), 0.35f), new GradientColorKey(new Color(0.08f, 0.08f, 0.10f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.44f, 0.2f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;
            var spr = smokeGo.GetComponent<ParticleSystemRenderer>();
            if (spr != null)
            {
                if (smokeMat != null) spr.sharedMaterial = smokeMat;
                spr.shadowCastingMode = ShadowCastingMode.Off;
                spr.receiveShadows = false;
            }

            // Subtle hull sparks
            var sparkGo = new GameObject("DamageSparks");
            sparkGo.transform.SetParent(root.transform, false);
            var sparkPs = sparkGo.AddComponent<ParticleSystem>();
            var km = sparkPs.main;
            km.loop = true;
            km.playOnAwake = false;
            km.simulationSpace = ParticleSystemSimulationSpace.World;
            km.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
            km.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 12.0f);
            km.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.62f);
            km.maxParticles = 24;
            km.startColor = new ParticleSystem.MinMaxGradient(new Color(1.00f, 0.92f, 0.45f, 1f), new Color(1.00f, 0.42f, 0.10f, 1f));
            var kem = sparkPs.emission;
            kem.rateOverTime = 0f;
            var ksh = sparkPs.shape;
            ksh.enabled = true;
            ksh.shapeType = ParticleSystemShapeType.Sphere;
            ksh.radius = radiusScale * 0.72f;
            var kcol = sparkPs.colorOverLifetime;
            kcol.enabled = true;
            var kgrad = new Gradient();
            kgrad.SetKeys(
                new[] { new GradientColorKey(new Color(1.00f, 0.94f, 0.56f), 0f), new GradientColorKey(new Color(1.00f, 0.40f, 0.10f), 0.55f), new GradientColorKey(new Color(0.75f, 0.12f, 0.03f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            kcol.color = kgrad;
            var kpr = sparkGo.GetComponent<ParticleSystemRenderer>();
            if (kpr != null)
            {
                if (sparkMat != null) kpr.sharedMaterial = sparkMat;
                kpr.renderMode = ParticleSystemRenderMode.Stretch;
                kpr.velocityScale = 0.055f;
                kpr.lengthScale = 2.2f;
                kpr.shadowCastingMode = ShadowCastingMode.Off;
                kpr.receiveShadows = false;
            }

            meta.DamageVfxRoot = root;
            meta.DamageSmokePs = smokePs;
            meta.DamageSparksPs = sparkPs;
        }

        private static void StopFleetShipDamageVfx(FleetShipRuntimeMeta meta)
        {
            if (meta == null) return;
            if (meta.DamageSmokePs != null)
            {
                var em = meta.DamageSmokePs.emission;
                em.rateOverTime = 0f;
                if (meta.DamageSmokePs.isPlaying)
                    meta.DamageSmokePs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
            if (meta.DamageSparksPs != null)
            {
                var em = meta.DamageSparksPs.emission;
                em.rateOverTime = 0f;
                if (meta.DamageSparksPs.isPlaying)
                    meta.DamageSparksPs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
            meta.DamageVfxActive = false;
        }

        private static void DisposeFleetShipDamageVfx(FleetShipRuntimeMeta meta)
        {
            if (meta == null) return;
            if (meta.DamageVfxRoot != null)
                SafeDestroy(meta.DamageVfxRoot);
            meta.DamageVfxRoot = null;
            meta.DamageSmokePs = null;
            meta.DamageSparksPs = null;
            meta.DamageVfxActive = false;
        }

        private static string ResolveFleetPropulsionShipKey(
            PlayableShipDefinition def,
            FleetShipRuntimeMeta meta,
            SpaceFleetFaction faction,
            bool isBoss)
        {
            if (def != null && !string.IsNullOrWhiteSpace(def.ShipId))
                return def.ShipId;
            if (meta != null && !string.IsNullOrWhiteSpace(meta.ShipCatalogId))
                return meta.ShipCatalogId;
            if (faction == SpaceFleetFaction.HostileArchon)
                return isBoss ? "enemy_leviathan_dreadnought" : "enemy_void_interceptor";
            return ShipNozzleProfileCatalog.DefaultShipId;
        }

        private static Color NormalizePaletteRgb(ShipRgb rgb, Color fallback)
        {
            if (float.IsNaN(rgb.R) || float.IsNaN(rgb.G) || float.IsNaN(rgb.B)
                || float.IsInfinity(rgb.R) || float.IsInfinity(rgb.G) || float.IsInfinity(rgb.B))
                return fallback;

            float r = Mathf.Max(0f, rgb.R);
            float g = Mathf.Max(0f, rgb.G);
            float b = Mathf.Max(0f, rgb.B);
            float maxComp = Mathf.Max(r, Mathf.Max(g, b));
            if (maxComp <= 0.0001f)
                return fallback;
            if (maxComp > 1f)
            {
                float inv = 1f / maxComp;
                r *= inv;
                g *= inv;
                b *= inv;
            }
            return new Color(r, g, b, 1f);
        }

        private static Vector3 ResolveNozzleExhaustDir(in ShipNozzleSpec spec)
        {
            Vector3 d = new Vector3(spec.LocalExhaustDir.X, spec.LocalExhaustDir.Y, spec.LocalExhaustDir.Z);
            if (d.sqrMagnitude < 0.0001f || float.IsNaN(d.x) || float.IsNaN(d.y) || float.IsNaN(d.z))
                return Vector3.back;
            return d.normalized;
        }

        private Material EnsureHostileFleetTrailMaterial()
        {
            if (_hostileFleetTrailMat != null)
                return _hostileFleetTrailMat;

            Shader cosmicSh = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceCosmicParticle");
            if (!IsUsableVfxShader(cosmicSh))
                cosmicSh = Shader.Find("PlanetDiscover/VFX/SpaceCosmicParticle");

            if (IsUsableVfxShader(cosmicSh))
            {
                var mat = new Material(cosmicSh) { name = "Mat_FleetTrail_URP" };
                if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
                if (mat.HasProperty("_UseTex")) mat.SetFloat("_UseTex", 0f);
                if (mat.HasProperty("_SpikeStrength")) mat.SetFloat("_SpikeStrength", 0f);
                if (mat.HasProperty("_CoreBoost")) mat.SetFloat("_CoreBoost", 1.42f);
                if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", 4.6f);
                if (mat.HasProperty("_SoftClipStrength")) mat.SetFloat("_SoftClipStrength", 0.50f);
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", Color.white);
                mat.renderQueue = (int)RenderQueue.Transparent + 18;
                _hostileFleetTrailMat = mat;
                return _hostileFleetTrailMat;
            }

            Shader urpFallback = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!IsUsableVfxShader(urpFallback))
                urpFallback = Shader.Find("Universal Render Pipeline/Unlit");
            if (!IsUsableVfxShader(urpFallback))
                return null;

            var fallbackMat = new Material(urpFallback) { name = "Mat_FleetTrail_URPFallback" };
            Texture2D softTex = CreateSoftSpaceDustTexture();
            fallbackMat.mainTexture = softTex;
            if (fallbackMat.HasProperty("_BaseMap")) fallbackMat.SetTexture("_BaseMap", softTex);
            if (fallbackMat.HasProperty("_BaseColor")) fallbackMat.SetColor("_BaseColor", Color.white);
            if (fallbackMat.HasProperty("_Color")) fallbackMat.SetColor("_Color", Color.white);
            if (fallbackMat.HasProperty("_Surface")) fallbackMat.SetFloat("_Surface", 1f);
            if (fallbackMat.HasProperty("_Blend")) fallbackMat.SetFloat("_Blend", 2f);
            if (fallbackMat.HasProperty("_SrcBlend")) fallbackMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (fallbackMat.HasProperty("_DstBlend")) fallbackMat.SetInt("_DstBlend", (int)BlendMode.One);
            if (fallbackMat.HasProperty("_ZWrite")) fallbackMat.SetInt("_ZWrite", 0);
            fallbackMat.renderQueue = (int)RenderQueue.Transparent + 18;
            _hostileFleetTrailMat = fallbackMat;
            return _hostileFleetTrailMat;
        }

        private void AttachFleetShipPropulsionVfx(
            GameObject shipGo,
            GameObject fitted,
            SpaceFleetFaction faction,
            PlayableShipDefinition def,
            float visualRadius,
            bool isBoss,
            FleetShipRuntimeMeta meta)
        {
            if (shipGo == null || fitted == null || meta == null) return;
            if (def != null && string.Equals(def.ShipId, SpaceFlightPhysicsWorld.PlanetaryMothershipShipId, StringComparison.OrdinalIgnoreCase))
                return;

            bool isAllied = faction == SpaceFleetFaction.AlliedAnu;
            string shipKey = ResolveFleetPropulsionShipKey(def, meta, faction, isBoss);
            if (!ShipNozzleProfileCatalog.TryGet(shipKey, out ShipPropulsionProfile profile))
            {
                string fallbackKey = isAllied
                    ? ShipNozzleProfileCatalog.DefaultShipId
                    : (isBoss ? "enemy_leviathan_dreadnought" : "enemy_void_interceptor");
                profile = ShipNozzleProfileCatalog.Get(fallbackKey);
            }

            IReadOnlyList<ShipNozzleSpec> nozzles = profile != null ? profile.Nozzles : null;
            if (nozzles == null || nozzles.Count == 0)
                return;

            ShipPropulsionPalette palette = profile.Palette;
            Color fallbackPrimary = isAllied
                ? new Color(0.08f, 0.72f, 1.00f, 1f)
                : new Color(0.96f, 0.18f, 0.38f, 1f);
            Color fallbackOverdrive = isAllied
                ? new Color(0.24f, 0.90f, 1.00f, 1f)
                : new Color(1.00f, 0.36f, 0.56f, 1f);

            // Normalize HDR palette channels so ShipThrusterVfxRig does not double-multiply into clipped white
            Color primaryCol = palette != null ? NormalizePaletteRgb(palette.OuterHdr, fallbackPrimary) : fallbackPrimary;
            Color overdriveCol = palette != null ? NormalizePaletteRgb(palette.LightColor, fallbackOverdrive) : fallbackOverdrive;
            Color trailCoreCol = palette != null ? NormalizePaletteRgb(palette.LightColor, primaryCol) : primaryCol;
            Color trailTailCol = palette != null ? NormalizePaletteRgb(palette.WakeHdr, overdriveCol) : overdriveCol;

            int primaryNozzleIdx = 0;
            float bestPrimaryLip = -1f;
            bool foundNonVernier = false;
            int leftmostIdx = 0;
            int rightmostIdx = 0;
            Vector3 centroidNorm = Vector3.zero;

            for (int n = 0; n < nozzles.Count; n++)
            {
                ShipNozzleSpec spec = nozzles[n];
                centroidNorm += new Vector3(spec.NormalizedLipPos.X, spec.NormalizedLipPos.Y, spec.NormalizedLipPos.Z);
                if (spec.NormalizedLipPos.X < nozzles[leftmostIdx].NormalizedLipPos.X)
                    leftmostIdx = n;
                if (spec.NormalizedLipPos.X > nozzles[rightmostIdx].NormalizedLipPos.X)
                    rightmostIdx = n;

                bool isPrimaryCandidate = !spec.IsSecondaryVernier;
                if ((isPrimaryCandidate && !foundNonVernier)
                    || (isPrimaryCandidate == foundNonVernier && spec.InnerLipRadiusFrac > bestPrimaryLip))
                {
                    foundNonVernier = foundNonVernier || isPrimaryCandidate;
                    bestPrimaryLip = spec.InnerLipRadiusFrac;
                    primaryNozzleIdx = n;
                }
            }
            centroidNorm /= nozzles.Count;

            var thrusters = new List<ShipThrusterVfxRig>(nozzles.Count);
            var weights = new List<float>(nozzles.Count);
            var trails = new List<TrailRenderer>(3);
            float clockNow = PhysicsWorld != null ? PhysicsWorld.SimulationClockSeconds : Time.time;
            float baseInitThrottle = isBoss ? 1.05f : (isAllied ? 0.72f : 0.86f);
            float initBoost = isBoss ? 0.30f : (isAllied ? 0.06f : 0.12f);

            for (int n = 0; n < nozzles.Count; n++)
            {
                ShipNozzleSpec spec = nozzles[n];
                float innerLipRadius = Mathf.Max(0.01f, spec.InnerLipRadiusFrac) * visualRadius;
                float scaleDenom = spec.IsSecondaryVernier ? 0.35f : 0.30f;
                float nozzleScale = Mathf.Clamp(innerLipRadius / scaleDenom, 0.28f, 3.6f);

                Vector3 exhaustDir = ResolveNozzleExhaustDir(in spec);
                Vector3 lipPos = new Vector3(spec.NormalizedLipPos.X, spec.NormalizedLipPos.Y, spec.NormalizedLipPos.Z) * visualRadius;
                // Tuck slightly inside the measured bell lip along -exhaustDir without punching through shallow backplates
                float recessDepth = Mathf.Min(Mathf.Max(0f, spec.InnerRecessFrac) * visualRadius * 0.35f, nozzleScale * 0.06f);
                Vector3 nozzleOffset = lipPos - exhaustDir * recessDepth;
                float lengthWeight = Mathf.Clamp(spec.PlumeLengthScale, 0.72f, 1.24f) * (spec.IsSecondaryVernier ? 0.84f : 1.0f);

                var rig = ShipThrusterVfxRig.AttachToWithColor(
                    shipGo.transform,
                    primaryCol,
                    overdriveCol,
                    localNozzleOffset: nozzleOffset,
                    localExhaustDirection: exhaustDir,
                    scale: nozzleScale,
                    enableGroundWash: false);
                if (rig != null)
                {
                    if (n != primaryNozzleIdx)
                    {
                        // Keep at most one shared PointLight per fleet ship to avoid stacked light blowout and URP Forward cost
                        var extraLights = rig.GetComponentsInChildren<Light>(true);
                        for (int li = 0; li < extraLights.Length; li++)
                        {
                            if (extraLights[li] != null)
                                SafeDestroy(extraLights[li].gameObject);
                        }
                    }

                    float initThrottle = Mathf.Clamp(baseInitThrottle * lengthWeight, 0.25f, isBoss ? 1.62f : 1.48f);
                    rig.ApplyState(initThrottle, 0f, shipGo.transform.position, clockNow, initBoost);
                    thrusters.Add(rig);
                    weights.Add(lengthWeight);
                }
            }

            Material trailMat = EnsureHostileFleetTrailMaterial();
            if (trailMat != null)
            {
                float coreTime = isBoss ? 1.15f : (isAllied ? 0.72f : 0.82f);
                float flankTime = coreTime * 0.78f;
                float coreAlpha = isBoss ? 0.82f : (isAllied ? 0.56f : 0.72f);
                float flankAlpha = isBoss ? 0.56f : (isAllied ? 0.40f : 0.50f);
                string tag = isAllied ? "Allied" : "Archon";
                Color coreStart = new Color(trailCoreCol.r, trailCoreCol.g, trailCoreCol.b, coreAlpha);
                Color coreEnd = new Color(trailTailCol.r, trailTailCol.g, trailTailCol.b, 0f);
                Color flankStart = new Color(trailCoreCol.r, trailCoreCol.g, trailCoreCol.b, flankAlpha);
                Color flankEnd = new Color(trailTailCol.r, trailTailCol.g, trailTailCol.b, 0f);

                if (nozzles.Count == 1)
                {
                    ShipNozzleSpec n0 = nozzles[0];
                    Vector3 d0 = ResolveNozzleExhaustDir(in n0);
                    float r0 = Mathf.Max(0.01f, n0.InnerLipRadiusFrac) * visualRadius;
                    Vector3 p0 = new Vector3(n0.NormalizedLipPos.X, n0.NormalizedLipPos.Y, n0.NormalizedLipPos.Z) * visualRadius
                               + d0 * Mathf.Max(0.06f, r0 * 0.45f);
                    trails.Add(CreateFleetEngineTrail(
                        shipGo.transform,
                        $"{tag}CoreEngineTrail",
                        p0,
                        trailMat,
                        time: coreTime,
                        startWidth: Mathf.Clamp(r0 * (isBoss ? 1.05f : 0.90f), 0.14f, 1.35f),
                        endWidth: 0.02f,
                        startColor: coreStart,
                        endColor: coreEnd));
                }
                else if (nozzles.Count == 2)
                {
                    for (int n = 0; n < 2; n++)
                    {
                        ShipNozzleSpec ns = nozzles[n];
                        Vector3 dn = ResolveNozzleExhaustDir(in ns);
                        float rn = Mathf.Max(0.01f, ns.InnerLipRadiusFrac) * visualRadius;
                        Vector3 pn = new Vector3(ns.NormalizedLipPos.X, ns.NormalizedLipPos.Y, ns.NormalizedLipPos.Z) * visualRadius
                                   + dn * Mathf.Max(0.06f, rn * 0.45f);
                        trails.Add(CreateFleetEngineTrail(
                            shipGo.transform,
                            n == 0 ? $"{tag}PortEngineTrail" : $"{tag}StarboardEngineTrail",
                            pn,
                            trailMat,
                            time: coreTime * 0.92f,
                            startWidth: Mathf.Clamp(rn * (isBoss ? 0.96f : 0.84f), 0.12f, 1.10f),
                            endWidth: 0.02f,
                            startColor: coreStart,
                            endColor: coreEnd));
                    }
                }
                else
                {
                    ShipNozzleSpec primarySpec = nozzles[primaryNozzleIdx];
                    Vector3 primaryDir = ResolveNozzleExhaustDir(in primarySpec);
                    float primaryLipR = Mathf.Max(0.01f, primarySpec.InnerLipRadiusFrac) * visualRadius;
                    Vector3 coreNorm = Mathf.Abs(primarySpec.NormalizedLipPos.X) <= 0.03f
                        ? new Vector3(primarySpec.NormalizedLipPos.X, primarySpec.NormalizedLipPos.Y, primarySpec.NormalizedLipPos.Z)
                        : centroidNorm;
                    Vector3 corePos = coreNorm * visualRadius + primaryDir * Mathf.Max(0.06f, primaryLipR * 0.45f);
                    trails.Add(CreateFleetEngineTrail(
                        shipGo.transform,
                        $"{tag}CoreEngineTrail",
                        corePos,
                        trailMat,
                        time: coreTime,
                        startWidth: Mathf.Clamp(primaryLipR * (isBoss ? 1.05f : 0.92f), 0.14f, 1.35f),
                        endWidth: 0.02f,
                        startColor: coreStart,
                        endColor: coreEnd));

                    float spanX = nozzles[rightmostIdx].NormalizedLipPos.X - nozzles[leftmostIdx].NormalizedLipPos.X;
                    if (leftmostIdx != rightmostIdx && spanX >= 0.12f)
                    {
                        int[] flankIndices = { leftmostIdx, rightmostIdx };
                        for (int fi = 0; fi < flankIndices.Length; fi++)
                        {
                            ShipNozzleSpec fs = nozzles[flankIndices[fi]];
                            Vector3 fd = ResolveNozzleExhaustDir(in fs);
                            float fr = Mathf.Max(0.01f, fs.InnerLipRadiusFrac) * visualRadius;
                            Vector3 fp = new Vector3(fs.NormalizedLipPos.X, fs.NormalizedLipPos.Y, fs.NormalizedLipPos.Z) * visualRadius
                                       + fd * Mathf.Max(0.05f, fr * 0.45f);
                            trails.Add(CreateFleetEngineTrail(
                                shipGo.transform,
                                fi == 0 ? $"{tag}PortContrail" : $"{tag}StarboardContrail",
                                fp,
                                trailMat,
                                time: flankTime,
                                startWidth: Mathf.Clamp(fr * (isBoss ? 0.85f : 0.72f), 0.10f, 0.85f),
                                endWidth: 0.02f,
                                startColor: flankStart,
                                endColor: flankEnd));
                        }
                    }
                }
            }

            meta.PropulsionThrusters = thrusters;
            meta.PropulsionTrails = trails;
            meta.PropulsionLengthWeights = weights.ToArray();
        }

        private static TrailRenderer CreateFleetEngineTrail(
            Transform parent,
            string name,
            Vector3 localPos,
            Material sharedUrpMat,
            float time,
            float startWidth,
            float endWidth,
            Color startColor,
            Color endColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.startWidth = startWidth;
            tr.endWidth = endWidth;
            tr.minVertexDistance = 0.65f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.sharedMaterial = sharedUrpMat;
            tr.startColor = startColor;
            tr.endColor = endColor;
            return tr;
        }

        private static void UpdateFleetShipPropulsionVfx(
            FleetShipRuntimeMeta meta,
            in SpaceFleetAgent agent,
            Vector3 worldPos,
            float clockSeconds)
        {
            if (meta?.PropulsionThrusters == null) return;
            float speed = agent.Velocity.Magnitude;
            if (float.IsNaN(speed) || float.IsInfinity(speed)) speed = 0f;

            bool isAllied = agent.Faction == SpaceFleetFaction.AlliedAnu;
            float idleFloor = meta.IsBoss ? 0.65f : (isAllied ? 0.34f : 0.48f);
            float maxThrottle = meta.IsBoss ? 1.56f : (isAllied ? 1.38f : 1.44f);
            float baseThrottle = Mathf.Clamp((isAllied ? 0.28f : 0.40f) + speed / 68f, idleFloor, maxThrottle);
            float boost = meta.IsBoss
                ? Mathf.Clamp(0.28f + (speed / 48f) * 0.22f, 0.28f, 0.50f)
                : (isAllied
                    ? Mathf.Clamp01((speed - 42f) / 38f) * 0.42f
                    : Mathf.Clamp01((speed - 30f) / 36f) * 0.44f);

            var weights = meta.PropulsionLengthWeights;
            float maxNozzleThrottle = meta.IsBoss ? 1.62f : 1.48f;
            for (int t = 0; t < meta.PropulsionThrusters.Count; t++)
            {
                var rig = meta.PropulsionThrusters[t];
                if (rig == null) continue;
                float w = (weights != null && t < weights.Length) ? weights[t] : 1.0f;
                rig.ApplyState(Mathf.Clamp(baseThrottle * w, 0.25f, maxNozzleThrottle), 0f, worldPos, clockSeconds, boost);
            }
        }

        private static void ClearFleetPropulsionVfx(FleetShipRuntimeMeta meta)
        {
            if (meta == null) return;
            if (meta.PropulsionTrails != null)
            {
                for (int i = 0; i < meta.PropulsionTrails.Count; i++)
                {
                    var tr = meta.PropulsionTrails[i];
                    if (tr != null)
                    {
                        tr.emitting = false;
                        tr.Clear();
                        SafeDestroy(tr.gameObject);
                    }
                }
                meta.PropulsionTrails.Clear();
                meta.PropulsionTrails = null;
            }
            if (meta.PropulsionThrusters != null)
            {
                for (int i = 0; i < meta.PropulsionThrusters.Count; i++)
                {
                    var rig = meta.PropulsionThrusters[i];
                    if (rig != null)
                        SafeDestroy(rig.gameObject);
                }
                meta.PropulsionThrusters.Clear();
                meta.PropulsionThrusters = null;
            }
            meta.PropulsionLengthWeights = null;
        }

        private void SpawnFleetShipDeathExplosion(
            Vector3 worldPos,
            FleetShipRuntimeMeta meta,
            SpaceFleetFaction faction,
            SpaceFleetShipClass shipClass,
            bool isBoss)
        {
            bool heavyCapital = isBoss
                || shipClass == SpaceFleetShipClass.SiegeCruiser
                || (meta != null && meta.VisualRadius >= 7.5f);
            float baseRadius = meta != null ? meta.VisualRadius : 5.5f;
            float volRadius = Mathf.Clamp(baseRadius * (isBoss ? 2.4f : (heavyCapital ? 2.0f : 1.6f)), 6.5f, 48.0f);

            Color tint = faction == SpaceFleetFaction.AlliedAnu
                ? new Color(0.28f, 0.88f, 1.00f)
                : (isBoss ? new Color(1.00f, 0.22f, 0.54f) : new Color(1.00f, 0.36f, 0.20f));

            SpawnVolumetricSpaceExplosion(worldPos, volRadius, tint, heavyCapital);
        }

        private void ConsumeHostileFleetSkillEvents(
            CosmicVec3 shipLocal,
            bool isMsDefense,
            bool showcaseBattle,
            bool invuln,
            int agentCount)
        {
            if (_fleetEngine == null) return;
            var skillEvents = _fleetEngine.LastStepSkillEvents;
            if (skillEvents == null || skillEvents.Count == 0) return;

            var agents = _fleetEngine.CurrentAgents;
            if (agents == null) return;

            Vector3 playerW = SpaceOriginOffset + new Vector3(shipLocal.X, shipLocal.Y, shipLocal.Z);

            for (int e = 0; e < skillEvents.Count; e++)
            {
                var ev = skillEvents[e];
                if (ev.AgentIndex < 0 || ev.AgentIndex >= agentCount || ev.AgentIndex >= agents.Length)
                    continue;

                FleetShipRuntimeMeta meta = ev.AgentIndex < _fleetShipMetas.Count ? _fleetShipMetas[ev.AgentIndex] : null;
                Transform casterTransform = ev.AgentIndex < _fleetShipObjects.Count && _fleetShipObjects[ev.AgentIndex] != null
                    ? _fleetShipObjects[ev.AgentIndex].transform
                    : null;
                Vector3 originW = SpaceOriginOffset + new Vector3(ev.WorldX, ev.WorldY, ev.WorldZ);
                Vector3 targetW = SpaceOriginOffset + new Vector3(ev.TargetX, ev.TargetY, ev.TargetZ);
                float distToTarget = Vector3.Distance(originW, targetW);
                SpaceFleetShipClass shipClass = agents[ev.AgentIndex].ShipClass;

                if (ev.Phase == FleetSkillCastPhase.Telegraph)
                {
                    if (agents[ev.AgentIndex].Alive != 1
                        || casterTransform == null
                        || !casterTransform.gameObject.activeInHierarchy)
                        continue;

                    EnemyShipSkillDef skillDef = ResolveHostileFleetSkillDef(meta, shipClass, ev.SkillId, ev.VfxPattern, ev.RadiusMeters, distToTarget, alignWindup: true);
                    if (meta != null)
                    {
                        meta.ActiveTelegraphSkill = skillDef;
                        meta.ActiveTelegraphSkillId = ev.SkillId;
                    }
                    if (skillDef != null)
                        TriggerEnemyShipSkillTelegraph(originW, targetW, skillDef, casterTransform);
                }
                else if (ev.Phase == FleetSkillCastPhase.Release)
                {
                    EnemyShipSkillDef skillDef;
                    if (meta != null
                        && meta.ActiveTelegraphSkill != null
                        && string.Equals(meta.ActiveTelegraphSkillId, ev.SkillId, StringComparison.OrdinalIgnoreCase))
                    {
                        skillDef = meta.ActiveTelegraphSkill;
                    }
                    else
                    {
                        skillDef = ResolveHostileFleetSkillDef(meta, shipClass, ev.SkillId, ev.VfxPattern, ev.RadiusMeters, distToTarget, alignWindup: false);
                    }
                    if (meta != null)
                    {
                        meta.ActiveTelegraphSkill = null;
                        meta.ActiveTelegraphSkillId = null;
                    }

                    float worldRadius = Mathf.Max(8f,
                        skillDef != null && skillDef.RadiusMeters > 0.1f
                            ? skillDef.RadiusMeters
                            : (ev.RadiusMeters > 0.1f ? ev.RadiusMeters : 24f));

                    if (skillDef != null)
                        TriggerEnemyShipSkillRelease(originW, targetW, skillDef, worldRadius);

                    // Dano interno contra aliados ja foi aplicado em SpaceFleetSimulationEngine.Step().
                    // Aqui aplicamos apenas o impacto real contra a Nave-Mae ou a nave do jogador.
                    if (ev.TargetIndex == SpaceFleetSimulationEngine.VictimPlayerMothershipCode
                        && ev.TargetIndex != ev.AgentIndex)
                    {
                        RecordMothershipFleetThreat(ev.AgentIndex);

                        if (isMsDefense)
                        {
                            if (!invuln && !_isSpaceShipDead && ev.Damage > 0f)
                                ApplyMothershipDefenseDamage(Mathf.Max(6f, ev.Damage * FleetSkillMothershipDamageMult));
                            SpawnUniqueRingWaveVfx(targetW, new Color(1.00f, 0.22f, 0.50f), 6f, Mathf.Clamp(worldRadius * 0.45f, 22f, 68f), 0.55f, allowLargeBossRadius: true);
                            SpawnUniqueRingWaveVfx(targetW, new Color(0.30f, 0.94f, 1.00f), 8f, Mathf.Clamp(worldRadius * 0.35f, 18f, 52f), 0.42f, allowLargeBossRadius: true);
                            NotifyMothershipShieldHitSfx(targetW);
                        }
                        else if (!invuln
                                 && !_isSpaceShipDead
                                 && !showcaseBattle
                                 && _spawnGraceTimer <= 0f
                                 && !CombatState.IsDamageImmune
                                 && !ActiveUniqueSkills.PhaseInvulnerableActive)
                        {
                            float dmgReduction = 1f - Mathf.Clamp01(ActiveUniqueSkills.DamageReductionFraction);
                            float rawDrain = ev.ShieldDrain > 0f ? ev.ShieldDrain : (skillDef != null ? skillDef.ShieldDrainFraction : 0f);
                            if (rawDrain > 0f && CombatState.CurrentShieldHp > 0f && CurrentStats.MaxShieldHp > 0f)
                            {
                                float drainAmount = CurrentStats.MaxShieldHp * Mathf.Clamp01(rawDrain * FleetSkillShieldDrainMult) * dmgReduction;
                                CombatState.CurrentShieldHp = Mathf.Max(0f, CombatState.CurrentShieldHp - drainAmount);
                            }

                            float skillDmg = ev.Damage > 0f
                                ? Mathf.Max(2.5f, ev.Damage * FleetSkillPlayerDamageMult * dmgReduction)
                                : 0f;
                            bool emergency = skillDmg > 0f && CombatState.ApplyIncomingDamage(skillDmg, CurrentStats, out _);
                            Vector3 hitWorldPos = (targetW - playerW).sqrMagnitude > 0.25f ? targetW : originW;
                            bool isHeavy = (skillDef != null && skillDef.IsUltimate) || skillDmg >= 18f;
                            NotifyShieldImpactPulse(isHeavy ? 0.78f : 0.52f, heavyImpact: isHeavy, hitWorldPos: hitWorldPos);

                            if (ActiveUniqueSkills.ThornsShieldActive && skillDmg > 0f)
                            {
                                DamageSingleHostileFleetAgent(
                                    ev.AgentIndex,
                                    Mathf.Max(10f, ev.Damage * 0.32f),
                                    isCrit: false,
                                    fromPlayer: true,
                                    triggerRecentHit: false);
                            }

                            if (emergency)
                            {
                                HandlePlayerSpaceShipFatalDeath(
                                    playerW,
                                    causePt: "CASCO DESTRUÍDO POR HABILIDADE ARCONTE!",
                                    causeEn: "HULL DESTROYED BY ARCHON SKILL!",
                                    relocateToPlanetaryMothership: false);
                            }
                        }
                    }
                }
            }
        }

        private EnemyShipSkillDef ResolveHostileFleetSkillDef(
            FleetShipRuntimeMeta meta,
            SpaceFleetShipClass shipClass,
            string eventSkillId,
            EnemyShipVfxPattern eventPattern,
            float eventRadius,
            float distToTarget,
            bool alignWindup)
        {
            EnemyShipSkillDef simDef = null;
            if (!string.IsNullOrEmpty(eventSkillId))
                EnemyShipSkillCatalog.TryGetById(eventSkillId, out simDef);

            EnemyShipSkillDef resolved = simDef;
            bool isArchonHull = meta != null
                && !string.IsNullOrEmpty(meta.ShipCatalogId)
                && meta.ShipCatalogId.StartsWith("ship_archon_", StringComparison.OrdinalIgnoreCase);

            // Para Bosses Arcontes (ou se a skill da classe não constar no catálogo), roteia pela skill assinatura real da nave
            if (isArchonHull && (meta.IsBoss || resolved == null))
            {
                EnemyShipSkillDef archonDef = null;
                ShipUniqueSkillDefinition sig = ShipUniqueSkillCatalog.GetSignatureFleetAiSkill(meta.ShipCatalogId);
                if (meta.IsBoss)
                {
                    archonDef = EnemyShipSkillCatalog.SelectNextSkill(meta.ShipCatalogId, meta.SkillCycleIndex++, distToTarget, isBoss: true);
                }
                if (archonDef == null && sig != null && !string.IsNullOrEmpty(sig.SkillId))
                {
                    EnemyShipSkillCatalog.TryGetById(sig.SkillId, out archonDef);
                }
                if (archonDef == null && sig != null)
                {
                    archonDef = AdaptSignatureSkillToEnemyDef(sig, meta.ShipCatalogId, eventPattern, eventRadius);
                }
                if (archonDef != null)
                    resolved = archonDef;
            }

            if (resolved == null)
            {
                resolved = EnemyShipSkillCatalog.SelectNextSkill(shipClass.ToString(), meta != null ? meta.SkillCycleIndex++ : 0, distToTarget, meta != null && meta.IsBoss);
            }

            if (resolved == null)
                return null;

            bool keepSimPattern = ReferenceEquals(resolved, simDef);
            float effectiveTelegraph = alignWindup
                ? Mathf.Clamp(resolved.TelegraphSec > 0f ? resolved.TelegraphSec : 1.5f, 1.2f, 2.2f)
                : resolved.TelegraphSec;
            float effectiveRadius = keepSimPattern
                ? (eventRadius > 0.1f ? eventRadius : resolved.RadiusMeters)
                : Mathf.Clamp(Mathf.Max(eventRadius, resolved.RadiusMeters), 12f, 260f);

            return new EnemyShipSkillDef
            {
                SkillId = resolved.SkillId,
                ShipArchetypeId = resolved.ShipArchetypeId,
                DisplayNamePt = resolved.DisplayNamePt,
                DisplayNameEn = resolved.DisplayNameEn,
                TelegraphSec = effectiveTelegraph,
                DurationSec = resolved.DurationSec,
                CooldownSec = resolved.CooldownSec,
                RangeMeters = resolved.RangeMeters,
                RadiusMeters = effectiveRadius,
                DamageMultiplier = resolved.DamageMultiplier,
                ShieldDrainFraction = resolved.ShieldDrainFraction,
                PrimaryColorHex = resolved.PrimaryColorHex,
                SecondaryColorHex = resolved.SecondaryColorHex,
                VfxPattern = keepSimPattern ? eventPattern : resolved.VfxPattern,
                IconResourcePath = resolved.IconResourcePath,
                IsUltimate = resolved.IsUltimate || (meta != null && meta.IsBoss && resolved.DamageMultiplier >= 2.5f)
            };
        }

        private static EnemyShipSkillDef AdaptSignatureSkillToEnemyDef(
            ShipUniqueSkillDefinition sig,
            string shipCatalogId,
            EnemyShipVfxPattern fallbackPattern,
            float fallbackRadius)
        {
            return new EnemyShipSkillDef
            {
                SkillId = sig.SkillId ?? "archon_signature",
                ShipArchetypeId = shipCatalogId ?? "",
                DisplayNamePt = !string.IsNullOrEmpty(sig.NamePt) ? sig.NamePt : "Habilidade Arconte",
                DisplayNameEn = !string.IsNullOrEmpty(sig.NameEn) ? sig.NameEn : "Archon Skill",
                TelegraphSec = 1.5f,
                DurationSec = sig.DurationSeconds > 0.2f ? sig.DurationSeconds : 1.2f,
                CooldownSec = sig.CooldownSeconds > 1f ? sig.CooldownSeconds : 10f,
                RangeMeters = sig.RangeMeters > 10f ? sig.RangeMeters : 680f,
                RadiusMeters = sig.RadiusMeters > 1f ? sig.RadiusMeters : (fallbackRadius > 1f ? fallbackRadius : 48f),
                DamageMultiplier = sig.DamageMultiplier > 0f ? sig.DamageMultiplier : 1.8f,
                ShieldDrainFraction = sig.IgnoresShield ? 0.25f : 0.12f,
                PrimaryColorHex = !string.IsNullOrEmpty(sig.AccentHex) ? sig.AccentHex : "#FF2860",
                SecondaryColorHex = !string.IsNullOrEmpty(sig.SecondaryHex) ? sig.SecondaryHex : "#B838FF",
                VfxPattern = fallbackPattern,
                IconResourcePath = sig.IconResourcePath ?? "",
                IsUltimate = sig.DamageMultiplier >= 2.5f
            };
        }

        private void ClearFleetBattleResources()
        {
            _lockedFleetHostileIndex = -1;
            _alliedExternalRoundRobinCursor = 0;
            _fleetExplosionLastPlayUnscaledTime = -10f;
            _fleetExplosionAudioSrc = null;
            Array.Clear(_agentFiredThisTick, 0, _agentFiredThisTick.Length);
            _msFleetThreats.Clear();

            for (int i = 0; i < _fleetShipMetas.Count; i++)
            {
                var meta = _fleetShipMetas[i];
                if (meta == null) continue;
                DisposeFleetShipDamageVfx(meta);
                ClearFleetPropulsionVfx(meta);
                meta.ActiveTelegraphSkill = null;
                meta.ActiveTelegraphSkillId = null;
                meta.ArkThrusters?.DisposeRuntimeResources();
                meta.ArkThrusters = null;
                if (meta.OwnedMaterials != null)
                {
                    for (int m = 0; m < meta.OwnedMaterials.Count; m++)
                        SafeDestroy(meta.OwnedMaterials[m]);
                    meta.OwnedMaterials.Clear();
                }
            }
            _fleetShipObjects.Clear();
            _fleetShipMetas.Clear();
            _fleetEngine?.Clear();

            for (int i = 0; i < _alliedFleetBolts.Length; i++) _alliedFleetBolts[i].RemainingTime = 0f;
            for (int i = 0; i < _hostileFleetBolts.Length; i++) _hostileFleetBolts[i].RemainingTime = 0f;

            for (int i = 0; i < _fleetOwnedMaterials.Count; i++)
                SafeDestroy(_fleetOwnedMaterials[i]);
            _fleetOwnedMaterials.Clear();

            SafeDestroy(_alliedFleetLaserMat);
            _alliedFleetLaserMat = null;
            SafeDestroy(_hostileFleetLaserMat);
            _hostileFleetLaserMat = null;
            SafeDestroy(_hostileFleetTrailMat);
            _hostileFleetTrailMat = null;
            SafeDestroy(_fleetLaserUnitMesh);
            _fleetLaserUnitMesh = null;

            DisposeEnemyShipSkillVfx();

            if (_fleetRoot != null)
            {
                SafeDestroy(_fleetRoot.gameObject);
                _fleetRoot = null;
            }
        }
    }
}
