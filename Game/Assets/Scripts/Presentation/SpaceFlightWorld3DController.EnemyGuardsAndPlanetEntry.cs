using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation
{
    public enum SpaceHitMarkerKind
    {
        None = 0,
        Normal = 1,
        Crit = 2,
        Kill = 3
    }

    public struct SpaceTargetLockSnapshot
    {
        public bool HasTarget;
        public string TargetName;
        public string RoleTag;
        public bool IsBoss;
        public Vector3 WorldPos;
        public Vector3 LeadWorldPos;
        public float Hp;
        public float MaxHp;
        public float Shield;
        public float MaxShield;
        public float DistanceMeters;
        public string PlanetId;
    }

    public sealed class SpaceDamagePopup
    {
        public Vector3 WorldPos;
        public Vector3 Velocity;
        public string Text;
        public Color Color;
        public float Age;
        public float Duration;
        public bool IsCrit;
        public bool IsBig;
    }

    /// <summary>
    /// Parte 2 do Mapa Cósmico 3D — Combate Espacial AAA em 8 Fases por Habilidade:
    /// - Esquadrões hostis (`enemy_space_fighter`, `enemy_space_heavy`, `enemy_space_sniper` + `Dreadnought Orbital`)
    ///   com turbinas volumétricas carmesim, escudos recarregáveis e IA de perseguição/órbita.
    /// - Sequenciador VFX 3D de 8 Fases sincronizado com a UI-UX para cada uma das 6 skills (`[1]`–`[6]`):
    ///   feixes plasma dual-core com rastro aditivo, mísseis teleguiados com ejeção escalonada, domo hexagonal
    ///   com ripple de impacto, anéis sônicos de pós-combustão, enxame nanita esmeralda e fenda de dobra quântica.
    /// - Explosões 3D multi-estágio (bola de fogo + onda de choque + faíscas radiais + luz), travamento de alvo
    ///   com Lead Pip preditivo (`[R]`), hit-marker, números de dano flutuantes e recompensas reais (Soberanos + XP/JP).
    /// - Entrada nos planetas (`[F]`) e Colonização exclusiva com a Nave Gota (`mothership_droplet_flight`).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private sealed class EnemyGuardShip
        {
            public string PlanetId;
            public string ShipRole;
            public string DisplayNamePt;
            public string DisplayNameEn;
            public string RoleTagPt;
            public string RoleTagEn;
            public bool IsBoss;
            public Transform Root;
            public ShipThrusterVfxRig ThrusterRig;
            public Vector3 LastPos;
            public Vector3 Velocity;
            public float OrbitRadius;
            public float OrbitAngle;
            public float OrbitSpeed;
            public float OrbitElevation;
            public float Hp;
            public float MaxHp;
            public float Shield;
            public float MaxShield;
            public float ShieldRegenDelay;
            public float FireCooldown;
            public bool IsChasing;
            public bool IsAlive = true;
        }

        private sealed class SpaceLaserBolt
        {
            public GameObject Go;
            public Vector3 Velocity;
            public float LifeRemaining;
            public bool FromPlayer;
            public bool IsHomingMissile;
            public bool IsCrit;
            public bool TerminalTriggered;
            public float Damage;
            public EnemyGuardShip LockedTarget;
        }

        private sealed class TransientSpaceVfx
        {
            public GameObject Go;
            public Material Mat;
            public Light FlashLight;
            public float Age;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public Color StartColor;
            public Color EndColor;
            public bool FaceCamera;
            public float LightStartIntensity;
        }

        private sealed class ScheduledPhaseFx
        {
            public float Delay;
            public Action Callback;
        }

        private static readonly string[] EnemyShipResources =
        {
            "Models/Ships/Enemies/enemy_space_fighter",
            "Models/Ships/Enemies/enemy_space_heavy",
            "Models/Ships/Enemies/enemy_space_sniper"
        };

        private static readonly string[] EnemyShipTexturePrefixes =
        {
            "enemy_space_fighter",
            "enemy_space_heavy",
            "enemy_space_sniper"
        };

        private readonly List<EnemyGuardShip> _enemyGuards = new List<EnemyGuardShip>();
        private readonly List<SpaceLaserBolt> _activeLasers = new List<SpaceLaserBolt>();
        private readonly List<TransientSpaceVfx> _transientVfx = new List<TransientSpaceVfx>();
        private readonly List<ScheduledPhaseFx> _scheduledFx = new List<ScheduledPhaseFx>();
        private readonly List<SpaceDamagePopup> _damagePopups = new List<SpaceDamagePopup>();
        private readonly HashSet<string> _colonizedMockPlanets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private EnemyGuardShip _lockedEnemy;
        private float _spawnGraceTimer = 6.0f;
        private float _shieldAlertCooldown;
        private float _lowEnergyToastCooldown;
        private float _warpRingAccum;
        private Texture2D _shockwaveRingTex;
        private Texture2D _impactStarTex;

        public SpaceTargetLockSnapshot CurrentTargetLock { get; private set; }
        public IReadOnlyList<SpaceDamagePopup> ActiveDamagePopups => _damagePopups;
        public SpaceHitMarkerKind HitMarkerKind { get; private set; }
        public float HitMarkerTimer { get; private set; }
        public int TotalSpaceKills { get; private set; }
        public int CurrentKillStreak { get; private set; }
        public float ThrusterBoostBlend01 => _thrusterBoostBlend;

        public bool IsPlanetColonized(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            if (_colonizedMockPlanets.Contains(planetId)) return true;
            return _session?.PlanetConquest?.GetRecord(planetId)?.IsConquered ?? false;
        }

        public int CountAliveEnemiesNearPlanet(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return 0;
            int count = 0;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g.IsAlive && string.Equals(g.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }

        public void CycleLockedEnemyTarget()
        {
            if (_shipRoot == null) return;
            Vector3 playerPos = _shipRoot.transform.position;
            var candidates = new List<EnemyGuardShip>();
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsAlive || g.Root == null) continue;
                if (Vector3.Distance(g.Root.position, playerPos) <= 290f)
                    candidates.Add(g);
            }
            if (candidates.Count == 0)
            {
                _lockedEnemy = null;
                return;
            }
            candidates.Sort((a, b) =>
                Vector3.Distance(a.Root.position, playerPos).CompareTo(Vector3.Distance(b.Root.position, playerPos)));
            int curIdx = _lockedEnemy != null ? candidates.IndexOf(_lockedEnemy) : -1;
            _lockedEnemy = candidates[(curIdx + 1) % candidates.Count];
            OnToastMessage?.Invoke(TLocal(
                $"Alvo travado: {_lockedEnemy.DisplayNamePt} ({Vector3.Distance(_lockedEnemy.Root.position, playerPos):0} m)",
                $"Target locked: {_lockedEnemy.DisplayNameEn} ({Vector3.Distance(_lockedEnemy.Root.position, playerPos):0} m)"));
        }

        public bool TriggerShipSkill(MothershipSkillId skill)
        {
            if (!IsActive || PhysicsWorld == null) return false;

            if (skill == MothershipSkillId.QuantumWarp)
            {
                if (PhysicsWorld.Ship.WarpActive)
                {
                    PhysicsWorld.DisengageWarp();
                    CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 7, 1.8f);
                    OnToastMessage?.Invoke(TLocal("Dobra Quântica cancelada — controle manual retomado.", "Quantum Warp canceled — manual control resumed."));
                }
                else
                {
                    PhysicsWorld.TryEngageWarpToTarget(out string warpMsg);
                    if (PhysicsWorld.Ship.WarpActive)
                    {
                        PlayQuantumWarpStartPhases();
                    }
                    OnToastMessage?.Invoke(warpMsg);
                }
                return true;
            }

            SyncMothershipStatsToPhysics(refillVitals: false);
            if (!CombatState.TryConsumeSkill(skill, CurrentStats, out string msg))
            {
                if (_lowEnergyToastCooldown <= 0f)
                {
                    _lowEnergyToastCooldown = 1.6f;
                    OnToastMessage?.Invoke(msg);
                }
                return false;
            }

            switch (skill)
            {
                case MothershipSkillId.LaserTwin:
                    PlayLaserTwinPhases();
                    break;
                case MothershipSkillId.MissileSalvo:
                    PlayMissileSalvoPhases();
                    OnToastMessage?.Invoke(msg);
                    break;
                case MothershipSkillId.ForceFieldOvercharge:
                    PlayForceFieldPhases();
                    OnToastMessage?.Invoke(msg);
                    break;
                case MothershipSkillId.WarpSurge:
                    PlayWarpSurgePhases();
                    OnToastMessage?.Invoke(msg);
                    break;
                case MothershipSkillId.RegenAiPulse:
                    PlayRegenAiPhases();
                    OnToastMessage?.Invoke(msg);
                    break;
            }
            return true;
        }

        // =====================================================================
        // SEQUENCIADOR CINEMATOGRÁFICO DE 8 FASES POR HABILIDADE (VFX 3D + UI)
        // =====================================================================
        private void PlayLaserTwinPhases()
        {
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            // Fase 1: Ignição dos Capacitores nos 2 canhões da proa
            Vector3 leftPort = st.position + st.forward * 3.15f - st.right * 1.35f;
            Vector3 rightPort = st.position + st.forward * 3.15f + st.right * 1.35f;
            SpawnSpaceShockwaveRing(leftPort, st.rotation, new Color(0.22f, 0.96f, 1.00f), 0.25f, 1.25f, 0.14f);
            SpawnSpaceShockwaveRing(rightPort, st.rotation, new Color(0.22f, 0.96f, 1.00f), 0.25f, 1.25f, 0.14f);

            // Fase 2 & 3: Clarão Dual na Proa + Disparo de Feixe Plasma Dual-Core
            SpawnStarFlash(leftPort + st.forward * 0.25f, new Color(0.55f, 0.98f, 1.00f), 1.65f, 0.12f, lightIntensity: 3.2f);
            SpawnStarFlash(rightPort + st.forward * 0.25f, new Color(0.55f, 0.98f, 1.00f), 1.65f, 0.12f, lightIntensity: 0f);
            FirePlayerLaser();

            // Fase 7: Dissipação Térmica sutil nos canhões após o disparo
            SchedulePhaseFx(0.18f, () =>
            {
                if (_shipRoot == null) return;
                Transform t = _shipRoot.transform;
                SpawnStarFlash(t.position + t.forward * 3.0f - t.right * 1.35f, new Color(0.28f, 0.72f, 1.00f), 0.75f, 0.14f, 0f);
                SpawnStarFlash(t.position + t.forward * 3.0f + t.right * 1.35f, new Color(0.28f, 0.72f, 1.00f), 0.75f, 0.14f, 0f);
            });
        }

        private void PlayMissileSalvoPhases()
        {
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            // Fase 1: Travamento Tático ×3 — pulso de radar dourado-ciano
            SpawnSpaceShockwaveRing(st.position + st.forward * 2.5f, st.rotation, new Color(1.00f, 0.80f, 0.24f), 0.8f, 5.2f, 0.26f);
            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
            {
                SpawnSpaceShockwaveRing(_lockedEnemy.Root.position, Quaternion.identity, new Color(1.00f, 0.74f, 0.20f), 6.2f, 1.8f, 0.34f);
            }
            _cameraShakeTimer = 0.14f;
            _cameraShakePower = 0.16f;

            // Fase 2 & 3: Ejeção escalonada dos 3 mísseis em leque com clarão nas baias
            FireSinglePlayerMissile(0);
            SchedulePhaseFx(0.07f, () => FireSinglePlayerMissile(1));
            SchedulePhaseFx(0.14f, () => FireSinglePlayerMissile(2));
        }

        private void PlayForceFieldPhases()
        {
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            _shieldImpactFlashTimer = 0.48f;
            _cameraShakeTimer = 0.14f;
            _cameraShakePower = 0.16f;

            // Fase 1: Pulso do Núcleo Defletor
            SpawnStarFlash(st.position, new Color(0.28f, 0.92f, 1.00f), 5.2f, 0.26f, lightIntensity: 5.5f);

            // Fase 2: Onda de Expansão 360°
            SchedulePhaseFx(0.05f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position, Quaternion.Euler(90f, 0f, 0f),
                    new Color(0.22f, 0.90f, 1.00f), 1.4f, 12.5f, 0.45f);
            });

            // Fase 3: Anel de calibração hexagonal vertical
            SchedulePhaseFx(0.16f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position, _shipRoot.transform.rotation,
                    new Color(0.45f, 0.78f, 1.00f), 2.2f, 10.5f, 0.40f);
                PushDamagePopup(_shipRoot.transform.position + Vector3.up * 2.2f,
                    TLocal("ESCUDO +45% · -50% DANO", "SHIELD +45% · -50% DMG"),
                    new Color(0.32f, 0.94f, 1.00f), isCrit: false, isBig: true);
            });
        }

        private void PlayWarpSurgePhases()
        {
            PhysicsWorld.Ship.BoostEnergy = 1.0f;
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            Vector3 fwd = st.forward;
            PhysicsWorld.Ship.Velocity = PhysicsWorld.Ship.Velocity + new CosmicVec3(fwd.x, fwd.y, fwd.z) * 44f;
            _cameraShakeTimer = 0.22f;
            _cameraShakePower = 0.26f;

            // Fase 1: Injeção de Plasma nos 3 Motores
            Vector3 tailCenter = st.position - fwd * 3.3f;
            SpawnStarFlash(tailCenter, new Color(1.00f, 0.82f, 0.30f), 4.6f, 0.24f, lightIntensity: 6.5f);
            SpawnStarFlash(tailCenter - st.right * 1.98f, new Color(0.35f, 0.94f, 1.00f), 2.8f, 0.20f, 0f);
            SpawnStarFlash(tailCenter + st.right * 1.98f, new Color(0.35f, 0.94f, 1.00f), 2.8f, 0.20f, 0f);

            // Fase 2: Anel Sônico Primário atrás da nave
            SchedulePhaseFx(0.04f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position - _shipRoot.transform.forward * 3.8f,
                    _shipRoot.transform.rotation, new Color(1.00f, 0.78f, 0.24f), 1.5f, 14.5f, 0.48f);
            });

            // Fase 4: Anel Sônico Secundário
            SchedulePhaseFx(0.18f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position - _shipRoot.transform.forward * 3.2f,
                    _shipRoot.transform.rotation, new Color(0.24f, 0.94f, 1.00f), 1.2f, 11.2f, 0.42f);
            });
        }

        private void PlayRegenAiPhases()
        {
            if (_shipRoot == null) return;
            Transform st = _shipRoot.transform;
            // Fase 1: Despertar do Núcleo Quântico Esmeralda
            SpawnStarFlash(st.position, new Color(0.22f, 1.00f, 0.68f), 4.8f, 0.28f, lightIntensity: 5.0f);

            // Fase 2: Onda de Varredura Bio-Quântica
            SchedulePhaseFx(0.06f, () =>
            {
                if (_shipRoot == null) return;
                SpawnSpaceShockwaveRing(_shipRoot.transform.position, Quaternion.Euler(90f, 0f, 0f),
                    new Color(0.22f, 1.00f, 0.68f), 1.2f, 11.8f, 0.50f);
            });

            // Fase 4: Popup verde de reconstrução de Casco + Energia
            SchedulePhaseFx(0.20f, () =>
            {
                if (_shipRoot == null) return;
                float hullGain = CurrentStats.MaxHullHp * 0.22f + CurrentStats.HullRegenPerSec * 4.0f;
                float enGain = 22f + CurrentStats.EnergyRegenPerSec * 1.2f;
                PushDamagePopup(_shipRoot.transform.position + Vector3.up * 2.5f,
                    $"+{hullGain:0} HP · +{enGain:0} EN",
                    new Color(0.28f, 1.00f, 0.70f), isCrit: false, isBig: true);
            });
        }

        private void PlayQuantumWarpStartPhases()
        {
            CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 0, 4.5f);
            if (_shipRoot == null) return;
            _cameraShakeTimer = 0.28f;
            _cameraShakePower = 0.28f;

            // Fase 2: Abertura da Fenda Quântica diante da proa
            SchedulePhaseFx(0.10f, () =>
            {
                if (_shipRoot == null) return;
                Transform t = _shipRoot.transform;
                SpawnSpaceShockwaveRing(t.position + t.forward * 9.5f, t.rotation,
                    new Color(0.76f, 0.36f, 1.00f), 1.8f, 20.0f, 0.62f);
                SpawnStarFlash(t.position + t.forward * 9.5f, new Color(1.00f, 0.84f, 0.36f), 6.5f, 0.32f, lightIntensity: 7.0f);
            });

            // Fase 4: Salto & Onda de Distorção Dupla
            SchedulePhaseFx(0.26f, () =>
            {
                if (_shipRoot == null) return;
                Transform t = _shipRoot.transform;
                SpawnSpaceShockwaveRing(t.position - t.forward * 3.0f, t.rotation,
                    new Color(0.22f, 0.94f, 1.00f), 1.5f, 16.5f, 0.50f);
                SpawnSpaceShockwaveRing(t.position, t.rotation,
                    new Color(1.00f, 0.76f, 0.24f), 1.2f, 13.0f, 0.42f);
            });
        }

        private void ApplyShipPbrTextures(GameObject model, string texturePrefix)
        {
            if (model == null || string.IsNullOrEmpty(texturePrefix)) return;

            Texture2D albedo = Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_albedo")
                            ?? Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_basecolor");
            Texture2D normal = Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_normal");
            Texture2D emissive = Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_emissive");
            Texture2D metallic = Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_metallic");

            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? _litTemplate?.shader ?? Shader.Find("Standard");
            if (litShader == null) return;

            var mat = new Material(litShader) { name = $"Mat_Ship_{texturePrefix}" };
            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_MainTex", albedo);
                mat.SetColor("_BaseColor", Color.white);
            }
            else
            {
                mat.SetColor("_BaseColor", new Color(0.76f, 0.82f, 0.90f, 1f));
            }
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallic != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", 0.92f);
            }
            else
            {
                mat.SetFloat("_Metallic", 0.32f);
                mat.SetFloat("_Smoothness", 0.56f);
            }
            if (emissive != null)
            {
                mat.SetTexture("_EmissionMap", emissive);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.white * 1.65f);
            }

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    renderers[i].sharedMaterial = mat;
            }
        }

        // Estado do interior mock de planeta (para planetas ainda sem mapa construído)
        public bool IsInsideMockPlanet { get; private set; }
        public string ActiveMockPlanetId { get; private set; }
        public string ActiveMockPlanetName { get; private set; }

        private GameObject _mockPlanetRoot;
        private GameObject _dropletColonizerObj;
        private float _dropletColonizeAnimTime = -1f;
        private bool _mockColonizedThisVisit;
        private UIDocument _mockOverlayDoc;
        private VisualElement _mockOverlayRoot;
        private Label _mockComingSoonBadge;
        private Label _mockTitleLabel;
        private Label _mockSubtitleLabel;
        private Button _mockColonizeBtn;
        private Button _mockReturnBtn;

        private static readonly Vector3 MockPlanetOriginOffset = new Vector3(0f, 3400f, 0f);

        private void BuildEnemyPlanetGuards()
        {
            _enemyGuards.Clear();
            _lockedEnemy = null;
            ClearActiveLasers();
            ClearTransientSpaceVfx();

            if (PhysicsWorld == null || _worldRoot == null) return;

            var guardsContainer = new GameObject("EnemyPlanetGuards");
            guardsContainer.transform.SetParent(_worldRoot, false);

            var rng = new System.Random(90421);

            foreach (var body in PhysicsWorld.Bodies)
            {
                if (body == null || body.IsStar) continue;
                if (!_planetRoots.TryGetValue(body.BodyId, out var planetTf) || planetTf == null) continue;

                bool isConquered = _session?.PlanetConquest?.GetRecord(body.BodyId)?.IsConquered ?? false;
                // Não spawna guardas hostis em planetas já conquistados ou no planeta seguro de origem (khar-dun)
                bool isSafeHome = string.Equals(body.BodyId, "khar-dun", StringComparison.OrdinalIgnoreCase)
                               || string.Equals(body.BodyId, "khardun", StringComparison.OrdinalIgnoreCase)
                               || string.Equals(body.BodyId, _session?.ActivePlanet?.PlanetId, StringComparison.OrdinalIgnoreCase);
                if (isConquered || isSafeHome) continue;

                int guardCount = body.SurfaceRadius >= 10f ? 3 : 2;
                bool spawnBossFlagship = body.SurfaceRadius >= 11f;

                for (int i = 0; i < guardCount; i++)
                {
                    bool isBoss = spawnBossFlagship && i == 0;
                    int variant = isBoss ? 1 : (i + Math.Abs(body.BodyId.GetHashCode())) % EnemyShipResources.Length;
                    string resPath = EnemyShipResources[variant];
                    string texPrefix = EnemyShipTexturePrefixes[variant];

                    var shipRoot = new GameObject($"EnemyGuard_{body.BodyId}_{i}");
                    shipRoot.transform.SetParent(guardsContainer.transform, false);

                    float visualScale = isBoss ? 4.15f : (variant == 1 ? 2.90f : 2.20f);
                    var prefab = Resources.Load<GameObject>(resPath);
                    GameObject model;
                    if (prefab != null)
                    {
                        model = Instantiate(prefab, shipRoot.transform);
                        NormalizeImportedShipOrientation(model);
                        FitAndCenterVisualModel(model, visualScale);
                        foreach (var col in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                        ApplyShipPbrTextures(model, texPrefix);
                    }
                    else
                    {
                        model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                        SafeDestroy(model.GetComponent<Collider>());
                        model.transform.SetParent(shipRoot.transform, false);
                        model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        model.transform.localScale = new Vector3(1.4f, 2.2f, 1.4f) * (isBoss ? 1.55f : 1f);
                        var mr = model.GetComponent<MeshRenderer>();
                        if (mr != null && _litTemplate != null)
                        {
                            var mat = new Material(_litTemplate);
                            mat.SetColor("_BaseColor", isBoss ? new Color(0.95f, 0.24f, 0.55f) : new Color(0.86f, 0.22f, 0.24f));
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", new Color(0.95f, 0.18f, 0.14f) * 1.4f);
                            mr.sharedMaterial = mat;
                        }
                    }

                    // Turbina volumétrica hostil AAA (carmesim / violeta para Dreadnought)
                    Color enemyJet = isBoss ? new Color(1.00f, 0.16f, 0.62f) : new Color(1.00f, 0.26f, 0.14f);
                    Color enemyOver = new Color(1.00f, 0.64f, 0.12f);
                    var thruster = ShipThrusterVfxRig.AttachToWithColor(
                        shipRoot.transform, enemyJet, enemyOver,
                        localNozzleOffset: new Vector3(0f, 0f, -visualScale * 0.85f),
                        localExhaustDirection: Vector3.back,
                        scale: isBoss ? 1.45f : 0.82f,
                        enableGroundWash: false);

                    float orbitRadius = body.SurfaceRadius * 1.75f + 12f + i * 7f;
                    float orbitAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float orbitSpeed = (0.26f + (float)rng.NextDouble() * 0.20f) * (i % 2 == 0 ? 1f : -1f);
                    float elevation = ((float)rng.NextDouble() - 0.5f) * (body.SurfaceRadius * 0.65f);

                    Vector3 initialOffset = new Vector3(
                        Mathf.Cos(orbitAngle) * orbitRadius,
                        elevation,
                        Mathf.Sin(orbitAngle) * orbitRadius);
                    shipRoot.transform.position = planetTf.position + initialOffset;

                    string namePt = isBoss ? $"Dreadnought de {body.Name}" : (variant == 1 ? "Cruzador Orbital" : (variant == 2 ? "Sniper Estelar" : "Caça Interceptador"));
                    string nameEn = isBoss ? $"{body.Name} Dreadnought" : (variant == 1 ? "Orbital Cruiser" : (variant == 2 ? "Star Sniper" : "Interceptor Fighter"));
                    string rolePt = isBoss ? "★ CAPITÂNIA" : (variant == 1 ? "PESADA" : (variant == 2 ? "SNIPER" : "CAÇA"));
                    string roleEn = isBoss ? "★ FLAGSHIP" : (variant == 1 ? "HEAVY" : (variant == 2 ? "SNIPER" : "FIGHTER"));

                    float maxHp = isBoss ? 240f : (variant == 1 ? 105f : 62f);
                    float maxShield = isBoss ? 140f : (variant == 1 ? 45f : 0f);

                    _enemyGuards.Add(new EnemyGuardShip
                    {
                        PlanetId = body.BodyId,
                        ShipRole = texPrefix,
                        DisplayNamePt = namePt,
                        DisplayNameEn = nameEn,
                        RoleTagPt = rolePt,
                        RoleTagEn = roleEn,
                        IsBoss = isBoss,
                        Root = shipRoot.transform,
                        ThrusterRig = thruster,
                        LastPos = shipRoot.transform.position,
                        OrbitRadius = orbitRadius,
                        OrbitAngle = orbitAngle,
                        OrbitSpeed = orbitSpeed,
                        OrbitElevation = elevation,
                        Hp = maxHp,
                        MaxHp = maxHp,
                        Shield = maxShield,
                        MaxShield = maxShield,
                        FireCooldown = 1.2f + (float)rng.NextDouble() * 1.2f
                    });
                }
            }
        }

        private void TickEnemyPlanetGuardsAndCombat(float dt, bool readLiveInput)
        {
            if (_shipRoot == null || PhysicsWorld == null) return;

            if (_spawnGraceTimer > 0f) _spawnGraceTimer -= dt;
            if (_shieldAlertCooldown > 0f) _shieldAlertCooldown -= dt;
            if (_lowEnergyToastCooldown > 0f) _lowEnergyToastCooldown -= dt;
            if (HitMarkerTimer > 0f)
            {
                HitMarkerTimer = Mathf.Max(0f, HitMarkerTimer - dt);
                if (HitMarkerTimer <= 0f) HitMarkerKind = SpaceHitMarkerKind.None;
            }

            TickScheduledPhaseFx(dt);
            TickTransientSpaceVfx(dt);
            TickDamagePopups(dt);

            // Anéis periódicos de hiperespaço durante Fase 5/6 da Dobra Quântica
            if (PhysicsWorld.Ship.WarpActive)
            {
                _warpRingAccum += dt;
                if (_warpRingAccum >= 0.38f)
                {
                    _warpRingAccum = 0f;
                    Transform st = _shipRoot.transform;
                    SpawnSpaceShockwaveRing(st.position + st.forward * 14f, st.rotation,
                        new Color(0.58f, 0.42f, 1.00f), 10.5f, 2.2f, 0.42f);
                }
            }
            else
            {
                _warpRingAccum = 0f;
            }

            // Disparo laser da Nave Base do jogador (Mouse esquerdo fora da UI ou tecla G)
            if (readLiveInput)
            {
                var mouse = Mouse.current;
                var kb = Keyboard.current;
                bool mouseFire = mouse != null && mouse.leftButton.isPressed && !PlanetDiscover.Presentation.Input.UIInputBlocker.IsPointerOverUi();
                bool keyFire = kb != null && kb.gKey.isPressed;
                if ((mouseFire || keyFire) && CombatState.GetCooldownRemaining(MothershipSkillId.LaserTwin) <= 0f)
                {
                    TriggerShipSkill(MothershipSkillId.LaserTwin);
                }
            }

            Vector3 playerPos = _shipRoot.transform.position;
            const float aggroRange = 145f;
            const float leashRange = 225f;
            const float fireRange = 108f;
            float now = Time.time;

            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var guard = _enemyGuards[i];
                if (!guard.IsAlive || guard.Root == null) continue;
                if (!_planetRoots.TryGetValue(guard.PlanetId, out var planetTf) || planetTf == null) continue;

                Vector3 prevPos = guard.Root.position;
                Vector3 planetPos = planetTf.position;
                float distToPlayer = Vector3.Distance(prevPos, playerPos);
                float distPlayerToPlanet = Vector3.Distance(playerPos, planetPos);

                // Regeneração passiva de escudo inimigo fora de impacto recente
                if (guard.MaxShield > 0f)
                {
                    if (guard.ShieldRegenDelay > 0f) guard.ShieldRegenDelay -= dt;
                    else if (guard.Shield < guard.MaxShield)
                        guard.Shield = Mathf.Min(guard.MaxShield, guard.Shield + (guard.IsBoss ? 9f : 5f) * dt);
                }

                if (_spawnGraceTimer <= 0f && distToPlayer <= aggroRange && distPlayerToPlanet <= leashRange)
                    guard.IsChasing = true;
                else if (distPlayerToPlanet > leashRange * 1.15f)
                    guard.IsChasing = false;

                if (guard.IsChasing)
                {
                    Vector3 toPlayer = playerPos - guard.Root.position;
                    Vector3 dir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : guard.Root.forward;
                    Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                    guard.Root.rotation = Quaternion.Slerp(guard.Root.rotation, targetRot, Mathf.Clamp01(dt * 4.5f));

                    float desiredStandOff = guard.IsBoss ? 32f : 24f;
                    float chaseSpd = guard.IsBoss ? 27f : 35f;
                    if (distToPlayer > desiredStandOff)
                        guard.Root.position += guard.Root.forward * (chaseSpd * dt);
                    else
                        guard.Root.position += guard.Root.right * ((guard.IsBoss ? 12f : 17f) * dt);

                    guard.FireCooldown -= dt;
                    if (guard.FireCooldown <= 0f && distToPlayer <= fireRange)
                    {
                        if (guard.IsBoss)
                        {
                            // Dreadnought dispara salva tripla de plasma carmesim
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.5f, dir, 16f);
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.0f + guard.Root.right * 2.2f, (dir + guard.Root.right * 0.05f).normalized, 14f);
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 3.0f - guard.Root.right * 2.2f, (dir - guard.Root.right * 0.05f).normalized, 14f);
                            guard.FireCooldown = 1.65f;
                        }
                        else
                        {
                            FireEnemyLaser(guard.Root.position + guard.Root.forward * 2.2f, dir, 11f);
                            guard.FireCooldown = 1.35f;
                        }
                    }
                    guard.ThrusterRig?.ApplyState(1.15f, 0f, guard.Root.position, now, 0.35f);
                }
                else
                {
                    guard.OrbitAngle += guard.OrbitSpeed * dt;
                    Vector3 desiredPos = planetPos + new Vector3(
                        Mathf.Cos(guard.OrbitAngle) * guard.OrbitRadius,
                        guard.OrbitElevation,
                        Mathf.Sin(guard.OrbitAngle) * guard.OrbitRadius);
                    Vector3 moveDir = desiredPos - guard.Root.position;
                    if (moveDir.sqrMagnitude > 0.04f)
                    {
                        guard.Root.position = Vector3.MoveTowards(guard.Root.position, desiredPos, 28f * dt);
                        Quaternion rot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                        guard.Root.rotation = Quaternion.Slerp(guard.Root.rotation, rot, Mathf.Clamp01(dt * 3.5f));
                    }
                    guard.ThrusterRig?.ApplyState(0.75f, 0f, guard.Root.position, now, 0f);
                }

                if (dt > 0.0001f)
                    guard.Velocity = (guard.Root.position - prevPos) / dt;
                guard.LastPos = guard.Root.position;
            }

            UpdateTargetLockSnapshot(playerPos);
            TickActiveLasers(dt);
        }

        private void UpdateTargetLockSnapshot(Vector3 playerPos)
        {
            Transform st = _shipRoot.transform;
            Vector3 fwd = st.forward;

            // Valida alvo atual; se morreu ou saiu de alcance, escolhe automaticamente o mais alinhado à mira
            if (_lockedEnemy == null || !_lockedEnemy.IsAlive || _lockedEnemy.Root == null ||
                Vector3.Distance(_lockedEnemy.Root.position, playerPos) > 290f)
            {
                EnemyGuardShip best = null;
                float bestScore = float.MaxValue;
                for (int i = 0; i < _enemyGuards.Count; i++)
                {
                    var g = _enemyGuards[i];
                    if (!g.IsAlive || g.Root == null) continue;
                    Vector3 to = g.Root.position - playerPos;
                    float dist = to.magnitude;
                    if (dist > 260f || dist < 0.1f) continue;
                    float dot = Vector3.Dot(fwd, to / dist);
                    // Prefere inimigos à frente da mira e mais próximos (dreadnoughts ganham leve prioridade)
                    float score = dist * (1.45f - Mathf.Clamp01((dot + 1f) * 0.5f)) * (g.IsBoss ? 0.85f : 1f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = g;
                    }
                }
                _lockedEnemy = best;
            }

            if (_lockedEnemy == null || !_lockedEnemy.IsAlive || _lockedEnemy.Root == null)
            {
                CurrentTargetLock = default;
                return;
            }

            Vector3 tgtPos = _lockedEnemy.Root.position;
            float tgtDist = Vector3.Distance(playerPos, tgtPos);
            float flightTime = Mathf.Clamp(tgtDist / 235f, 0f, 1.25f);
            Vector3 leadPos = tgtPos + _lockedEnemy.Velocity * flightTime;

            CurrentTargetLock = new SpaceTargetLockSnapshot
            {
                HasTarget = true,
                TargetName = TLocal(_lockedEnemy.DisplayNamePt, _lockedEnemy.DisplayNameEn),
                RoleTag = TLocal(_lockedEnemy.RoleTagPt, _lockedEnemy.RoleTagEn),
                IsBoss = _lockedEnemy.IsBoss,
                WorldPos = tgtPos,
                LeadWorldPos = leadPos,
                Hp = _lockedEnemy.Hp,
                MaxHp = _lockedEnemy.MaxHp,
                Shield = _lockedEnemy.Shield,
                MaxShield = _lockedEnemy.MaxShield,
                DistanceMeters = tgtDist,
                PlanetId = _lockedEnemy.PlanetId
            };
        }

        private void FirePlayerLaser()
        {
            if (_shipRoot == null || _worldRoot == null) return;
            Transform st = _shipRoot.transform;
            Vector3 aimDir = st.forward;

            // Leve assistência balística (gimbal de 11°) quando o alvo travado está na mira frontal
            if (CurrentTargetLock.HasTarget)
            {
                Vector3 toLead = (CurrentTargetLock.LeadWorldPos - st.position).normalized;
                if (Vector3.Dot(st.forward, toLead) >= 0.98f)
                    aimDir = toLead;
            }

            float dmg = Mathf.Max(14f, CurrentStats.Attack * 0.95f);
            bool isCrit = UnityEngine.Random.value < CurrentStats.CritChance;
            if (isCrit) dmg *= 1.55f;

            // Dois canhões laser simétricos na proa da Nave-Mãe
            SpawnLaserBolt(st.position + st.forward * 3.35f + st.right * 1.35f, aimDir * 235f, true, dmg, isMissile: false, isCrit: isCrit, locked: _lockedEnemy);
            SpawnLaserBolt(st.position + st.forward * 3.35f - st.right * 1.35f, aimDir * 235f, true, dmg, isMissile: false, isCrit: isCrit, locked: _lockedEnemy);
        }

        private void FireSinglePlayerMissile(int idx)
        {
            if (_shipRoot == null || _worldRoot == null) return;
            Transform st = _shipRoot.transform;
            float dmgPerMissile = Mathf.Max(22f, CurrentStats.Attack * 0.85f);
            bool isCrit = UnityEngine.Random.value < (CurrentStats.CritChance + 0.08f);
            if (isCrit) dmgPerMissile *= 1.45f;

            Vector3[] offsets =
            {
                st.forward * 3.1f + st.up * 0.65f,
                st.forward * 2.5f + st.right * 2.25f,
                st.forward * 2.5f - st.right * 2.25f
            };
            Vector3[] spreadDirs =
            {
                (st.forward + st.up * 0.08f).normalized,
                (st.forward + st.right * 0.18f + st.up * 0.05f).normalized,
                (st.forward - st.right * 0.18f + st.up * 0.05f).normalized
            };
            int slot = Mathf.Clamp(idx, 0, offsets.Length - 1);
            Vector3 launchPos = st.position + offsets[slot];
            SpawnStarFlash(launchPos, new Color(1.00f, 0.78f, 0.24f), 2.1f, 0.16f, lightIntensity: 3.5f);
            SpawnLaserBolt(launchPos, spreadDirs[slot] * 150f, true, dmgPerMissile, isMissile: true, isCrit: isCrit, locked: _lockedEnemy);
        }

        private void FireEnemyLaser(Vector3 origin, Vector3 direction, float damage = 11f)
        {
            SpawnStarFlash(origin, new Color(1.00f, 0.24f, 0.16f), 1.35f, 0.10f, 0f);
            SpawnLaserBolt(origin, direction.normalized * 138f, false, damage, isMissile: false, isCrit: false, locked: null);
        }

        private void SpawnLaserBolt(Vector3 worldPos, Vector3 velocity, bool fromPlayer, float damage, bool isMissile, bool isCrit, EnemyGuardShip locked)
        {
            if (_worldRoot == null) return;

            var boltRoot = new GameObject(fromPlayer ? (isMissile ? "PlayerHomingMissile" : "PlayerLaserBolt") : "EnemyLaserBolt");
            boltRoot.transform.SetParent(_worldRoot, true);
            boltRoot.transform.position = worldPos;
            boltRoot.transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);

            Color outerColor = isMissile
                ? new Color(1.00f, 0.72f, 0.16f)
                : (fromPlayer
                    ? (isCrit ? new Color(1.00f, 0.88f, 0.30f) : new Color(0.14f, 0.94f, 1.00f))
                    : new Color(1.00f, 0.20f, 0.16f));
            Color coreColor = Color.Lerp(outerColor, Color.white, 0.78f);

            // Núcleo branco-quente + envelope aditivo (dual-core plasma bolt)
            var coreGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            SafeDestroy(coreGo.GetComponent<Collider>());
            coreGo.transform.SetParent(boltRoot.transform, false);
            coreGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            coreGo.transform.localScale = isMissile
                ? new Vector3(0.24f, 1.15f, 0.24f)
                : (fromPlayer ? new Vector3(0.14f, 2.05f, 0.14f) : new Vector3(0.16f, 1.65f, 0.16f));
            ApplyAdditiveGlowMat(coreGo.GetComponent<MeshRenderer>(), coreColor, 3.6f);

            var sheathGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            SafeDestroy(sheathGo.GetComponent<Collider>());
            sheathGo.transform.SetParent(boltRoot.transform, false);
            sheathGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sheathGo.transform.localScale = isMissile
                ? new Vector3(0.46f, 1.55f, 0.46f)
                : (fromPlayer ? new Vector3(0.32f, 2.45f, 0.32f) : new Vector3(0.34f, 1.95f, 0.34f));
            ApplyAdditiveGlowMat(sheathGo.GetComponent<MeshRenderer>(), new Color(outerColor.r, outerColor.g, outerColor.b, 0.55f), 2.4f);

            // Rastro aditivo de alta energia (curvo nos mísseis, feixe rápido nos lasers)
            var tr = boltRoot.AddComponent<TrailRenderer>();
            tr.time = isMissile ? 0.52f : 0.14f;
            tr.minVertexDistance = 0.20f;
            tr.startWidth = isMissile ? 0.48f : (fromPlayer ? 0.26f : 0.24f);
            tr.endWidth = 0.02f;
            tr.material = _additiveTrailMat ?? _lineMat;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.startColor = new Color(outerColor.r, outerColor.g, outerColor.b, 0.92f);
            tr.endColor = new Color(outerColor.r, outerColor.g, outerColor.b, 0f);

            _activeLasers.Add(new SpaceLaserBolt
            {
                Go = boltRoot,
                Velocity = velocity,
                LifeRemaining = isMissile ? 3.6f : 1.75f,
                FromPlayer = fromPlayer,
                IsHomingMissile = isMissile,
                IsCrit = isCrit,
                Damage = damage,
                LockedTarget = locked
            });
        }

        private readonly Dictionary<long, Material> _boltGlowMatCache = new Dictionary<long, Material>();

        private void ApplyAdditiveGlowMat(MeshRenderer mr, Color col, float mult)
        {
            if (mr == null) return;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            long key = ((long)Mathf.RoundToInt(col.r * 255f) << 32)
                     | ((long)Mathf.RoundToInt(col.g * 255f) << 24)
                     | ((long)Mathf.RoundToInt(col.b * 255f) << 16)
                     | ((long)Mathf.RoundToInt(col.a * 255f) << 8)
                     | (long)Mathf.RoundToInt(mult * 20f);
            if (!_boltGlowMatCache.TryGetValue(key, out var mat) || mat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                      ?? Shader.Find("Universal Render Pipeline/Unlit")
                      ?? _litTemplate?.shader;
                if (sh == null) return;
                mat = new Material(sh);
                Color hdr = new Color(col.r * mult, col.g * mult, col.b * mult, col.a);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.One);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)RenderQueue.Transparent + 22;
                _boltGlowMatCache[key] = mat;
            }
            mr.sharedMaterial = mat;
        }

        private Transform FindNearestAliveEnemy(Vector3 fromPos, float maxRange)
        {
            Transform best = null;
            float bestSqr = maxRange * maxRange;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (!g.IsAlive || g.Root == null) continue;
                float sqr = (g.Root.position - fromPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = g.Root;
                }
            }
            return best;
        }

        private void TickActiveLasers(float dt)
        {
            Vector3 playerPos = _shipRoot != null ? _shipRoot.transform.position : Vector3.zero;

            for (int i = _activeLasers.Count - 1; i >= 0; i--)
            {
                var bolt = _activeLasers[i];
                bolt.LifeRemaining -= dt;
                if (bolt.Go == null || bolt.LifeRemaining <= 0f)
                {
                    if (bolt.Go != null) SafeDestroy(bolt.Go);
                    _activeLasers.RemoveAt(i);
                    continue;
                }

                // Mísseis teleguiados perseguem primeiro o alvo travado (ou o caça mais próximo) com aceleração terminal (Fase 5!)
                if (bolt.IsHomingMissile && bolt.FromPlayer)
                {
                    Transform target = (bolt.LockedTarget != null && bolt.LockedTarget.IsAlive && bolt.LockedTarget.Root != null)
                        ? bolt.LockedTarget.Root
                        : FindNearestAliveEnemy(bolt.Go.transform.position, 280f);
                    if (target != null)
                    {
                        float dist = Vector3.Distance(bolt.Go.transform.position, target.position);
                        if (!bolt.TerminalTriggered && dist < 24f)
                        {
                            bolt.TerminalTriggered = true;
                            CombatState.SetSkillPhase(MothershipSkillId.MissileSalvo, 4, 2.2f);
                            SpawnSpaceShockwaveRing(bolt.Go.transform.position, bolt.Go.transform.rotation,
                                new Color(1.00f, 0.80f, 0.24f), 0.35f, 2.2f, 0.18f);
                        }
                        float speed = bolt.TerminalTriggered ? 215f : Mathf.Max(148f, bolt.Velocity.magnitude);
                        Vector3 desiredDir = (target.position - bolt.Go.transform.position).normalized;
                        Vector3 curDir = Vector3.Slerp(bolt.Velocity.normalized, desiredDir, Mathf.Clamp01(dt * 7.5f));
                        bolt.Velocity = curDir * speed;
                        bolt.Go.transform.rotation = Quaternion.LookRotation(curDir, Vector3.up);
                    }
                }

                bolt.Go.transform.position += bolt.Velocity * dt;
                Vector3 pos = bolt.Go.transform.position;

                if (bolt.FromPlayer)
                {
                    bool hit = false;
                    for (int g = 0; g < _enemyGuards.Count; g++)
                    {
                        var guard = _enemyGuards[g];
                        if (!guard.IsAlive || guard.Root == null) continue;
                        float rad = (guard.IsBoss ? 6.4f : 3.9f) + (bolt.IsHomingMissile ? 1.4f : 0f);
                        if ((guard.Root.position - pos).sqrMagnitude <= rad * rad)
                        {
                            ApplyDamageToEnemyGuard(guard, bolt, pos);
                            hit = true;
                            break;
                        }
                    }

                    if (hit)
                    {
                        SafeDestroy(bolt.Go);
                        _activeLasers.RemoveAt(i);
                    }
                }
                else
                {
                    if ((playerPos - pos).sqrMagnitude <= 12.2f)
                    {
                        if (_spawnGraceTimer <= 0f)
                        {
                            bool emergency = CombatState.ApplyIncomingDamage(bolt.Damage, CurrentStats, out float finalDmg);
                            _shieldImpactFlashTimer = 0.45f;
                            _cameraShakeTimer = 0.16f;
                            _cameraShakePower = 0.24f;
                            SpawnStarFlash(pos, new Color(0.28f, 0.90f, 1.00f), 2.2f, 0.16f, lightIntensity: 3.0f);
                            SpawnSpaceShockwaveRing(pos, Quaternion.LookRotation((pos - playerPos).normalized, Vector3.up),
                                new Color(0.22f, 0.90f, 1.00f), 0.4f, 3.4f, 0.24f);
                            if (CombatState.IsForceFieldOvercharged)
                                CombatState.SetSkillPhase(MothershipSkillId.ForceFieldOvercharge, 4, 2.2f);
                            PushDamagePopup(pos, $"-{finalDmg:0}", new Color(1.00f, 0.42f, 0.36f), isCrit: false, isBig: false);

                            if (emergency && _shieldAlertCooldown <= 0f)
                            {
                                _shieldAlertCooldown = 8.0f;
                                OnToastMessage?.Invoke(TLocal(
                                    "IA Regenerativa ativou emergência de casco/escudo! Use [3] Campo de Força ou [5] IA Regen!",
                                    "Regenerative AI emergency hull/shield restore! Use [3] Force Field or [5] AI Regen!"));
                            }
                        }
                        SafeDestroy(bolt.Go);
                        _activeLasers.RemoveAt(i);
                    }
                }
            }
        }

        private void ApplyDamageToEnemyGuard(EnemyGuardShip guard, SpaceLaserBolt bolt, Vector3 hitPos)
        {
            guard.IsChasing = true;
            guard.ShieldRegenDelay = 4.5f;
            float remaining = bolt.Damage;
            bool shieldAbsorbed = false;

            if (guard.Shield > 0f)
            {
                shieldAbsorbed = true;
                float used = Mathf.Min(guard.Shield, remaining);
                guard.Shield -= used;
                remaining -= used;
            }
            if (remaining > 0f)
                guard.Hp -= remaining;

            // Fases 5 & 6 (Laser) ou 6 & 7 (Míssil): Impacto / Detonação Termobárica + Estilhaços
            if (bolt.IsHomingMissile)
            {
                CombatState.SetSkillPhase(MothershipSkillId.MissileSalvo, 5, 2.4f);
                SpawnSpaceExplosion(hitPos, scale: 1.05f, isBossExplosion: false);
                SchedulePhaseFx(0.06f, () => CombatState.SetSkillPhase(MothershipSkillId.MissileSalvo, 6, 2.2f));
            }
            else
            {
                CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 4, 1.6f);
                Color hitCol = shieldAbsorbed
                    ? new Color(0.32f, 0.90f, 1.00f)
                    : (bolt.IsCrit ? new Color(1.00f, 0.86f, 0.28f) : new Color(0.28f, 0.96f, 1.00f));
                SpawnStarFlash(hitPos, hitCol, bolt.IsCrit ? 3.2f : 2.1f, 0.16f, lightIntensity: 3.5f);
                SpawnSpaceShockwaveRing(hitPos, Quaternion.identity, hitCol, 0.35f, bolt.IsCrit ? 4.4f : 2.8f, 0.22f);
                SpawnSparkBurst(hitPos, hitCol, bolt.IsCrit ? 22 : 14, speed: 16f);
                SchedulePhaseFx(0.05f, () => CombatState.SetSkillPhase(MothershipSkillId.LaserTwin, 5, 1.5f));
            }

            bool killed = guard.Hp <= 0f;
            HitMarkerKind = killed ? SpaceHitMarkerKind.Kill : (bolt.IsCrit ? SpaceHitMarkerKind.Crit : SpaceHitMarkerKind.Normal);
            HitMarkerTimer = killed ? 0.36f : 0.20f;

            string dmgText = bolt.IsCrit ? $"CRIT -{bolt.Damage:0}!" : $"-{bolt.Damage:0}";
            Color dmgCol = shieldAbsorbed
                ? new Color(0.45f, 0.92f, 1.00f)
                : (bolt.IsCrit ? new Color(1.00f, 0.86f, 0.26f) : Color.white);
            PushDamagePopup(hitPos + Vector3.up * 1.4f, dmgText, dmgCol, bolt.IsCrit, isBig: bolt.IsCrit);

            if (killed)
            {
                Vector3 boomPos = guard.Root != null ? guard.Root.position : hitPos;
                guard.IsAlive = false;
                if (_lockedEnemy == guard) _lockedEnemy = null;
                if (guard.Root != null)
                {
                    SafeDestroy(guard.Root.gameObject);
                    guard.Root = null;
                }

                // Explosão 3D AAA Multi-Estágio!
                SpawnSpaceExplosion(boomPos, scale: guard.IsBoss ? 2.35f : 1.40f, isBossExplosion: guard.IsBoss);
                _cameraShakeTimer = guard.IsBoss ? 0.45f : 0.24f;
                _cameraShakePower = guard.IsBoss ? 0.48f : 0.24f;
                SfxBus.RaiseLootDrop(boomPos);

                TotalSpaceKills++;
                CurrentKillStreak++;
                GrantSpaceKillRewards(guard, boomPos);
            }
        }

        private void GrantSpaceKillRewards(EnemyGuardShip guard, Vector3 boomPos)
        {
            int gold = guard.IsBoss ? 420 : (guard.MaxShield > 0f ? 140 : 85);
            int xp = guard.IsBoss ? 180 : 55;
            int jp = guard.IsBoss ? 45 : 15;
            int dust = guard.IsBoss ? 28 : 8;

            if (_session != null)
            {
                if (_session.Inventory != null)
                    _session.Inventory.Gold += gold;
                _session.CrystalDust += dust;
                if (_session.PlayerSquad != null)
                {
                    for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    {
                        var u = _session.PlayerSquad[i];
                        if (u != null && u.IsAlive)
                            ExperienceSystem.AwardExperience(u, xp, jp, null);
                    }
                }
            }

            PushDamagePopup(boomPos + Vector3.up * 3.0f,
                TLocal($"ABATE! +{gold} Sob · +{xp} XP", $"KILL! +{gold} Sov · +{xp} XP"),
                new Color(1.00f, 0.86f, 0.30f), isCrit: true, isBig: true);

            OnToastMessage?.Invoke(guard.IsBoss
                ? TLocal($"★ {guard.DisplayNamePt} DESTRUÍDO! +{gold} Soberanos · +{xp} XP · +{dust} Pó Estelar!",
                         $"★ {guard.DisplayNameEn} DESTROYED! +{gold} Sovereigns · +{xp} XP · +{dust} Star Dust!")
                : TLocal($"{guard.DisplayNamePt} destruído! (+{gold} Sob · +{xp} XP · Sequência ×{CurrentKillStreak})",
                         $"{guard.DisplayNameEn} destroyed! (+{gold} Sov · +{xp} XP · Streak ×{CurrentKillStreak})"));
        }

        // =====================================================================
        // GERADORES DE VFX 3D AAA (ONDAS DE CHOQUE, CLARÕES, EXPLOSÕES & FAÍSCAS)
        // =====================================================================
        private void EnsureSpaceCombatTextures()
        {
            if (_shockwaveRingTex == null)
                _shockwaveRingTex = Resources.Load<Texture2D>("Textures/VFX/vfx_07b_shockwave_ring") ?? CreateSoftSpaceDustTexture();
            if (_impactStarTex == null)
                _impactStarTex = Resources.Load<Texture2D>("Textures/VFX/vfx_07_impact_star") ?? CreateSoftSpaceDustTexture();
        }

        private void SpawnSpaceShockwaveRing(Vector3 worldPos, Quaternion rot, Color color, float startScale, float endScale, float duration)
        {
            if (_worldRoot == null) return;
            EnsureSpaceCombatTextures();
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "SpaceShockwaveRingVfx";
            SafeDestroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(_worldRoot, true);
            quad.transform.position = worldPos;
            quad.transform.rotation = rot;
            quad.transform.localScale = Vector3.one * startScale;

            var mat = CreateBillboardAdditiveMat(_shockwaveRingTex, color * 2.2f);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = quad,
                Mat = mat,
                Age = 0f,
                Duration = Mathf.Max(0.08f, duration),
                StartScale = startScale,
                EndScale = endScale,
                StartColor = new Color(color.r * 2.4f, color.g * 2.4f, color.b * 2.4f, 0.95f),
                EndColor = new Color(color.r, color.g, color.b, 0f),
                FaceCamera = rot == Quaternion.identity
            });
        }

        private void SpawnStarFlash(Vector3 worldPos, Color color, float scale, float duration, float lightIntensity)
        {
            if (_worldRoot == null) return;
            EnsureSpaceCombatTextures();
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "SpaceStarFlashVfx";
            SafeDestroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(_worldRoot, true);
            quad.transform.position = worldPos;
            quad.transform.localScale = Vector3.one * (scale * 0.45f);

            var mat = CreateBillboardAdditiveMat(_impactStarTex, color * 2.8f);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Light pt = null;
            if (lightIntensity > 0.05f)
            {
                pt = quad.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = color;
                pt.intensity = lightIntensity;
                pt.range = Mathf.Max(14f, scale * 6f);
                pt.shadows = LightShadows.None;
            }

            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = quad,
                Mat = mat,
                FlashLight = pt,
                LightStartIntensity = lightIntensity,
                Age = 0f,
                Duration = Mathf.Max(0.06f, duration),
                StartScale = scale * 0.45f,
                EndScale = scale * 1.45f,
                StartColor = new Color(color.r * 3.0f, color.g * 3.0f, color.b * 3.0f, 1f),
                EndColor = new Color(color.r, color.g, color.b, 0f),
                FaceCamera = true
            });
        }

        private void SpawnSpaceExplosion(Vector3 worldPos, float scale, bool isBossExplosion)
        {
            if (_worldRoot == null) return;
            EnsureSpaceCombatTextures();

            // 1. Bola de fogo expansiva branco-ouro -> laranja ígneo
            var coreSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coreSphere.name = "SpaceExplosionCore";
            SafeDestroy(coreSphere.GetComponent<Collider>());
            coreSphere.transform.SetParent(_worldRoot, true);
            coreSphere.transform.position = worldPos;
            coreSphere.transform.localScale = Vector3.one * (0.8f * scale);
            var fireMat = CreateBillboardAdditiveMat(CreateSoftSpaceDustTexture(), new Color(3.6f, 2.2f, 0.7f, 1f));
            var mr = coreSphere.GetComponent<MeshRenderer>();
            mr.sharedMaterial = fireMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var flashLight = coreSphere.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1.00f, 0.74f, 0.28f);
            flashLight.intensity = isBossExplosion ? 10f : 6.5f;
            flashLight.range = 34f * scale;
            flashLight.shadows = LightShadows.None;

            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = coreSphere,
                Mat = fireMat,
                FlashLight = flashLight,
                LightStartIntensity = flashLight.intensity,
                Age = 0f,
                Duration = isBossExplosion ? 0.85f : 0.55f,
                StartScale = 0.8f * scale,
                EndScale = 6.2f * scale,
                StartColor = new Color(3.8f, 2.8f, 1.1f, 1f),
                EndColor = new Color(1.2f, 0.22f, 0.04f, 0f),
                FaceCamera = false
            });

            // 2. Clarão estrela central
            SpawnStarFlash(worldPos, new Color(1.00f, 0.84f, 0.36f), 5.5f * scale, 0.32f, 0f);

            // 3. Onda de choque orbital primária (+ secundária em Dreadnoughts!)
            SpawnSpaceShockwaveRing(worldPos, Quaternion.identity, new Color(1.00f, 0.68f, 0.18f), 1.0f * scale, 13.5f * scale, 0.58f);
            if (isBossExplosion)
            {
                SchedulePhaseFx(0.14f, () =>
                {
                    SpawnSpaceShockwaveRing(worldPos, Quaternion.Euler(75f, 25f, 0f), new Color(1.00f, 0.24f, 0.66f), 1.5f * scale, 19.0f * scale, 0.72f);
                    SpawnSparkBurst(worldPos, new Color(1.00f, 0.76f, 0.24f), 42, speed: 34f);
                });
            }

            // 4. Rajada radial de faíscas e destroços flamejantes (Stretched Billboard)
            SpawnSparkBurst(worldPos, new Color(1.00f, 0.66f, 0.18f), isBossExplosion ? 48 : 30, speed: 26f * scale);
        }

        private void SpawnSparkBurst(Vector3 worldPos, Color color, int count, float speed)
        {
            if (_worldRoot == null) return;
            var go = new GameObject("SpaceSparkBurstVfx");
            go.transform.SetParent(_worldRoot, true);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = false;
            m.playOnAwake = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.duration = 0.25f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.42f);
            m.maxParticles = count + 8;
            m.startColor = new ParticleSystem.MinMaxGradient(Color.white, color);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.55f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.35f), new GradientColorKey(new Color(0.8f, 0.18f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.07f;
                pr.lengthScale = 2.2f;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            ps.Play();

            _transientVfx.Add(new TransientSpaceVfx
            {
                Go = go,
                Age = 0f,
                Duration = 0.85f,
                StartScale = 1f,
                EndScale = 1f
            });
        }

        private Material CreateBillboardAdditiveMat(Texture2D tex, Color hdrCol)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Universal Render Pipeline/Unlit")
                  ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrCol);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.renderQueue = (int)RenderQueue.Transparent + 25;
            return mat;
        }

        private void SchedulePhaseFx(float delaySeconds, Action callback)
        {
            if (callback == null) return;
            _scheduledFx.Add(new ScheduledPhaseFx { Delay = Mathf.Max(0f, delaySeconds), Callback = callback });
        }

        private void TickScheduledPhaseFx(float dt)
        {
            for (int i = _scheduledFx.Count - 1; i >= 0; i--)
            {
                var item = _scheduledFx[i];
                item.Delay -= dt;
                if (item.Delay <= 0f)
                {
                    _scheduledFx.RemoveAt(i);
                    item.Callback?.Invoke();
                }
            }
        }

        private void TickTransientSpaceVfx(float dt)
        {
            Camera cam = FlightCamera;
            for (int i = _transientVfx.Count - 1; i >= 0; i--)
            {
                var fx = _transientVfx[i];
                fx.Age += dt;
                if (fx.Go == null || fx.Age >= fx.Duration)
                {
                    if (fx.Go != null) SafeDestroy(fx.Go);
                    if (fx.Mat != null) SafeDestroy(fx.Mat);
                    _transientVfx.RemoveAt(i);
                    continue;
                }

                float t = Mathf.Clamp01(fx.Age / fx.Duration);
                float easeOut = 1f - (1f - t) * (1f - t);
                if (Mathf.Abs(fx.EndScale - fx.StartScale) > 0.001f)
                    fx.Go.transform.localScale = Vector3.one * Mathf.Lerp(fx.StartScale, fx.EndScale, easeOut);
                if (fx.FaceCamera && cam != null)
                    fx.Go.transform.rotation = cam.transform.rotation;
                if (fx.Mat != null)
                {
                    Color c = Color.Lerp(fx.StartColor, fx.EndColor, t);
                    if (fx.Mat.HasProperty("_BaseColor")) fx.Mat.SetColor("_BaseColor", c);
                    if (fx.Mat.HasProperty("_Color")) fx.Mat.SetColor("_Color", c);
                }
                if (fx.FlashLight != null)
                    fx.FlashLight.intensity = Mathf.Lerp(fx.LightStartIntensity, 0f, t);
            }
        }

        private void PushDamagePopup(Vector3 worldPos, string text, Color color, bool isCrit, bool isBig)
        {
            if (_damagePopups.Count >= 18) _damagePopups.RemoveAt(0);
            _damagePopups.Add(new SpaceDamagePopup
            {
                WorldPos = worldPos + UnityEngine.Random.insideUnitSphere * 0.65f,
                Velocity = Vector3.up * (isBig ? 5.2f : 3.6f),
                Text = text,
                Color = color,
                Age = 0f,
                Duration = isBig ? 1.35f : 0.95f,
                IsCrit = isCrit,
                IsBig = isBig
            });
        }

        private void TickDamagePopups(float dt)
        {
            for (int i = _damagePopups.Count - 1; i >= 0; i--)
            {
                var p = _damagePopups[i];
                p.Age += dt;
                p.WorldPos += p.Velocity * dt;
                if (p.Age >= p.Duration)
                    _damagePopups.RemoveAt(i);
            }
        }

        private void ClearTransientSpaceVfx()
        {
            for (int i = 0; i < _transientVfx.Count; i++)
            {
                if (_transientVfx[i].Go != null) SafeDestroy(_transientVfx[i].Go);
                if (_transientVfx[i].Mat != null) SafeDestroy(_transientVfx[i].Mat);
            }
            _transientVfx.Clear();
            _scheduledFx.Clear();
            _damagePopups.Clear();
        }

        private void ClearActiveLasers()
        {
            for (int i = 0; i < _activeLasers.Count; i++)
            {
                if (_activeLasers[i].Go != null) SafeDestroy(_activeLasers[i].Go);
            }
            _activeLasers.Clear();
        }

        // =====================================================================
        // ENTRADA NOS PLANETAS ([F]) + INTERIOR MOCK ("EM BREVE" EM 7 IDIOMAS)
        // + COLONIZAÇÃO EXCLUSIVA COM A NAVE GOTA (mothership_droplet_flight)
        // =====================================================================

        private void HandlePlanetEntryRequest(CelestialBodyPhysicsState body)
        {
            if (body == null) return;

            // Planetas com mapa jogável já implementado entram no fluxo padrão
            if (IsPlayableMappedPlanet(body.BodyId))
            {
                OnRequestLandOrConquerPlanet?.Invoke(body.BodyId);
                return;
            }

            // Demais planetas do cosmos abrem o Interior Mock 3D ("Em breve" em todos os 7 idiomas)
            OpenMockPlanetInterior(body);
        }

        private static bool IsPlayableMappedPlanet(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            return string.Equals(planetId, "khar-dun", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planetId, "khardun", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planetId, "vael-mora", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planetId, "vaelmora", StringComparison.OrdinalIgnoreCase);
        }

        private void OpenMockPlanetInterior(CelestialBodyPhysicsState body)
        {
            IsInsideMockPlanet = true;
            ActiveMockPlanetId = body.BodyId;
            ActiveMockPlanetName = body.Name;
            _dropletColonizeAnimTime = -1f;
            _mockColonizedThisVisit = _session?.PlanetConquest?.GetRecord(body.BodyId)?.IsConquered ?? false;

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(false);

            BuildMockPlanetScene(body);
            EnsureMockOverlayUi();
            RefreshMockOverlayTexts();

            if (_mockOverlayRoot != null)
                _mockOverlayRoot.style.display = DisplayStyle.Flex;

            if (_flightCamera != null)
            {
                _flightCamera.transform.position = MockPlanetOriginOffset + new Vector3(0f, 11f, -24f);
                _flightCamera.transform.LookAt(MockPlanetOriginOffset + new Vector3(0f, 3.2f, 0f), Vector3.up);
                _flightCamera.fieldOfView = 62f;
            }

            OnToastMessage?.Invoke($"{body.Name} — {GetComingSoonText()}");
        }

        public void ExitMockPlanetInterior()
        {
            if (!IsInsideMockPlanet) return;
            IsInsideMockPlanet = false;
            ActiveMockPlanetId = null;
            ActiveMockPlanetName = null;
            _dropletColonizeAnimTime = -1f;

            if (_mockPlanetRoot != null)
            {
                SafeDestroy(_mockPlanetRoot);
                _mockPlanetRoot = null;
                _dropletColonizerObj = null;
            }

            if (_mockOverlayRoot != null)
                _mockOverlayRoot.style.display = DisplayStyle.None;

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(IsActive);

            SnapCameraBehindShip();
            RefreshConquestRings();
            OnToastMessage?.Invoke(TLocal("Retornou ao Espaço 3D na Nave Base.", "Returned to 3D Space in the Base Ship."));
        }

        private void BuildMockPlanetScene(CelestialBodyPhysicsState body)
        {
            if (_mockPlanetRoot != null)
                SafeDestroy(_mockPlanetRoot);

            _mockPlanetRoot = new GameObject($"MockPlanetInterior_{body.BodyId}");
            _mockPlanetRoot.transform.SetParent(transform, false);
            _mockPlanetRoot.transform.position = MockPlanetOriginOffset;

            Color themeTint = Color.HSVToRGB((Mathf.Abs(body.VisualPlanetIndex) * 0.137f) % 1f, 0.36f, 0.42f);

            // Plataforma circular planetária mock
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "MockPlanetSurfacePad";
            SafeDestroy(ground.GetComponent<Collider>());
            ground.transform.SetParent(_mockPlanetRoot.transform, false);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(44f, 0.5f, 44f);
            var gMr = ground.GetComponent<MeshRenderer>();
            if (gMr != null && _litTemplate != null)
            {
                var mat = new Material(_litTemplate);
                mat.SetColor("_BaseColor", themeTint);
                gMr.sharedMaterial = mat;
            }

            // Anel holográfico de pouso / setor em construção
            BuildRingLine(_mockPlanetRoot.transform, "MockLandingRing", 11.5f, new Color(0.22f, 0.90f, 1.00f, 0.80f), 0.22f);

            // Luz direcional dedicada do ambiente mock
            var lightGo = new GameObject("MockPlanetSunLight");
            lightGo.transform.SetParent(_mockPlanetRoot.transform, false);
            lightGo.transform.localRotation = Quaternion.Euler(42f, -35f, 0f);
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = Color.Lerp(Color.white, themeTint, 0.30f);
            dirLight.intensity = 1.65f;

            // Se já colonizado, já exibe a Nave Gota pousada no setor
            if (_mockColonizedThisVisit)
                SpawnDropletColonizerShip(landedImmediately: true);
        }

        private void SpawnDropletColonizerShip(bool landedImmediately)
        {
            if (_mockPlanetRoot == null) return;
            if (_dropletColonizerObj != null) SafeDestroy(_dropletColonizerObj);

            // A nave em forma de gota (mothership_droplet_flight) é usada EXCLUSIVAMENTE na colonização de planetas!
            var prefab = Resources.Load<GameObject>("Models/Ships/mothership_droplet_flight");
            _dropletColonizerObj = new GameObject("DropletColonizationShip");
            _dropletColonizerObj.transform.SetParent(_mockPlanetRoot.transform, false);
            _dropletColonizerObj.transform.localPosition = landedImmediately
                ? new Vector3(0f, 3.2f, 0f)
                : new Vector3(0f, 38f, 0f);

            if (prefab != null)
            {
                var model = Instantiate(prefab, _dropletColonizerObj.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = prefab.transform.localRotation;
                FitAndCenterVisualModel(model, 4.2f);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
            }
            else
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                SafeDestroy(fallback.GetComponent<Collider>());
                fallback.transform.SetParent(_dropletColonizerObj.transform, false);
                fallback.transform.localScale = new Vector3(3.0f, 5.2f, 3.0f);
                var mr = fallback.GetComponent<MeshRenderer>();
                if (mr != null && _litTemplate != null)
                {
                    var mat = new Material(_litTemplate);
                    mat.SetColor("_BaseColor", new Color(0.84f, 0.92f, 1.00f));
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.24f, 0.85f, 1.00f) * 0.9f);
                    mr.sharedMaterial = mat;
                }
            }
        }

        private void TriggerDropletColonization()
        {
            if (!IsInsideMockPlanet || _mockColonizedThisVisit) return;
            _mockColonizedThisVisit = true;
            if (!string.IsNullOrEmpty(ActiveMockPlanetId))
                _colonizedMockPlanets.Add(ActiveMockPlanetId);
            _dropletColonizeAnimTime = 0f;

            SpawnDropletColonizerShip(landedImmediately: false);

            // Remove guardas inimigos remanescentes deste planeta no mapa espacial
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g.IsAlive && string.Equals(g.PlanetId, ActiveMockPlanetId, StringComparison.OrdinalIgnoreCase))
                {
                    g.IsAlive = false;
                    if (g.Root != null)
                    {
                        SafeDestroy(g.Root.gameObject);
                        g.Root = null;
                    }
                }
            }

            RefreshMockOverlayTexts();
            OnToastMessage?.Invoke(TLocal(
                $"Nave Gota descendo para colonizar {ActiveMockPlanetName}!",
                $"Droplet Ship descending to colonize {ActiveMockPlanetName}!"));
        }

        private void TickMockPlanetInterior(float dt)
        {
            // Animação de descida da Nave Gota de colonização
            if (_dropletColonizerObj != null)
            {
                if (_dropletColonizeAnimTime >= 0f && _dropletColonizeAnimTime < 2.2f)
                {
                    _dropletColonizeAnimTime += dt;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_dropletColonizeAnimTime / 2.2f));
                    _dropletColonizerObj.transform.localPosition = Vector3.Lerp(
                        new Vector3(0f, 38f, 0f),
                        new Vector3(0f, 3.2f, 0f),
                        t);
                }
                _dropletColonizerObj.transform.Rotate(Vector3.up, dt * 16f, Space.Self);
            }

            // Câmera orbital suave ao redor do setor mock do planeta
            if (_flightCamera != null)
            {
                float angle = Time.unscaledTime * 0.22f;
                Vector3 camPos = MockPlanetOriginOffset + new Vector3(
                    Mathf.Sin(angle) * 24f,
                    10.5f,
                    -Mathf.Cos(angle) * 24f);
                _flightCamera.transform.position = camPos;
                _flightCamera.transform.LookAt(MockPlanetOriginOffset + new Vector3(0f, 3.2f, 0f), Vector3.up);
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.fKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                    ExitMockPlanetInterior();
                else if (kb.cKey.wasPressedThisFrame && !_mockColonizedThisVisit)
                    TriggerDropletColonization();
            }
        }

        private void EnsureMockOverlayUi()
        {
            if (_mockOverlayRoot != null) return;

            var docGo = new GameObject("MockPlanetInteriorOverlay");
            docGo.transform.SetParent(transform, false);
            _mockOverlayDoc = docGo.AddComponent<UIDocument>();
            _mockOverlayDoc.sortingOrder = 140;

            var panelSettings = Resources.Load<PanelSettings>("UI/RuntimePanelSettings")
                             ?? ScriptableObject.CreateInstance<PanelSettings>();
            _mockOverlayDoc.panelSettings = panelSettings;

            var root = _mockOverlayDoc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;

            _mockOverlayRoot = new VisualElement();
            _mockOverlayRoot.style.position = Position.Absolute;
            _mockOverlayRoot.style.left = 0;
            _mockOverlayRoot.style.right = 0;
            _mockOverlayRoot.style.top = 0;
            _mockOverlayRoot.style.bottom = 0;
            _mockOverlayRoot.style.justifyContent = Justify.FlexEnd;
            _mockOverlayRoot.style.alignItems = Align.Center;
            _mockOverlayRoot.style.paddingBottom = 42;
            _mockOverlayRoot.pickingMode = PickingMode.Ignore;
            root.Add(_mockOverlayRoot);

            var card = new VisualElement();
            card.style.width = 580;
            card.style.paddingLeft = 26;
            card.style.paddingRight = 26;
            card.style.paddingTop = 20;
            card.style.paddingBottom = 20;
            card.style.backgroundColor = new Color(0.04f, 0.07f, 0.14f, 0.92f);
            card.style.borderTopWidth = 2;
            card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2;
            card.style.borderRightWidth = 2;
            Color border = new Color(0.22f, 0.88f, 1.00f, 0.85f);
            card.style.borderTopColor = border;
            card.style.borderBottomColor = border;
            card.style.borderLeftColor = border;
            card.style.borderRightColor = border;
            card.style.borderTopLeftRadius = 10;
            card.style.borderTopRightRadius = 10;
            card.style.borderBottomLeftRadius = 10;
            card.style.borderBottomRightRadius = 10;
            card.style.alignItems = Align.Center;
            _mockOverlayRoot.Add(card);

            _mockComingSoonBadge = new Label();
            _mockComingSoonBadge.style.fontSize = 18;
            _mockComingSoonBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _mockComingSoonBadge.style.color = new Color(1.00f, 0.84f, 0.28f);
            _mockComingSoonBadge.style.backgroundColor = new Color(0.28f, 0.19f, 0.04f, 0.90f);
            _mockComingSoonBadge.style.paddingLeft = 18;
            _mockComingSoonBadge.style.paddingRight = 18;
            _mockComingSoonBadge.style.paddingTop = 5;
            _mockComingSoonBadge.style.paddingBottom = 5;
            _mockComingSoonBadge.style.borderTopLeftRadius = 6;
            _mockComingSoonBadge.style.borderTopRightRadius = 6;
            _mockComingSoonBadge.style.borderBottomLeftRadius = 6;
            _mockComingSoonBadge.style.borderBottomRightRadius = 6;
            _mockComingSoonBadge.style.marginBottom = 10;
            card.Add(_mockComingSoonBadge);

            _mockTitleLabel = new Label();
            _mockTitleLabel.style.fontSize = 24;
            _mockTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _mockTitleLabel.style.color = Color.white;
            _mockTitleLabel.style.marginBottom = 6;
            card.Add(_mockTitleLabel);

            _mockSubtitleLabel = new Label();
            _mockSubtitleLabel.style.fontSize = 14;
            _mockSubtitleLabel.style.color = new Color(0.78f, 0.88f, 0.96f);
            _mockSubtitleLabel.style.whiteSpace = WhiteSpace.Normal;
            _mockSubtitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _mockSubtitleLabel.style.marginBottom = 16;
            card.Add(_mockSubtitleLabel);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.Center;
            card.Add(btnRow);

            _mockColonizeBtn = new Button(TriggerDropletColonization);
            _mockColonizeBtn.style.height = 38;
            _mockColonizeBtn.style.paddingLeft = 18;
            _mockColonizeBtn.style.paddingRight = 18;
            _mockColonizeBtn.style.marginRight = 12;
            _mockColonizeBtn.style.backgroundColor = new Color(0.14f, 0.56f, 0.44f, 0.96f);
            _mockColonizeBtn.style.color = Color.white;
            _mockColonizeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btnRow.Add(_mockColonizeBtn);

            _mockReturnBtn = new Button(ExitMockPlanetInterior);
            _mockReturnBtn.style.height = 38;
            _mockReturnBtn.style.paddingLeft = 18;
            _mockReturnBtn.style.paddingRight = 18;
            _mockReturnBtn.style.backgroundColor = new Color(0.16f, 0.30f, 0.52f, 0.96f);
            _mockReturnBtn.style.color = Color.white;
            _mockReturnBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btnRow.Add(_mockReturnBtn);

            _mockOverlayRoot.style.display = DisplayStyle.None;
        }

        private void RefreshMockOverlayTexts()
        {
            if (_mockOverlayRoot == null) return;

            string comingSoon = GetComingSoonText();
            _mockComingSoonBadge.text = $"✦  {comingSoon.ToUpperInvariant()}  ✦";
            _mockTitleLabel.text = ActiveMockPlanetName ?? "PLANETA";
            _mockSubtitleLabel.text = _mockColonizedThisVisit
                ? TLocal(
                    $"{comingSoon} — Cenário interno em desenvolvimento. Nave Gota de colonização estabelecida em órbita.",
                    $"{comingSoon} — Planet interior map under construction. Droplet colonization ship deployed.")
                : TLocal(
                    $"{comingSoon} — O mapa interno deste planeta ainda não foi criado. Você já pode testar a colonização com a Nave Gota!",
                    $"{comingSoon} — This planet's interior map has not been built yet. You can already deploy the Droplet Ship to colonize!");

            _mockColonizeBtn.text = _mockColonizedThisVisit
                ? TLocal("✓ PLANETA COLONIZADO (NAVE GOTA)", "✓ PLANET COLONIZED (DROPLET SHIP)")
                : TLocal("[C] COLONIZAR (NAVE GOTA)", "[C] COLONIZE (DROPLET SHIP)");
            _mockColonizeBtn.SetEnabled(!_mockColonizedThisVisit);

            _mockReturnBtn.text = TLocal("[F / ESC] VOLTAR AO ESPAÇO", "[F / ESC] RETURN TO SPACE");
        }

        private static string GetComingSoonText()
        {
            return LocalizationCatalog.T("Em breve", "Coming soon", GameSettingsManager.CurrentLanguage);
        }

        private static string TLocal(string ptBr, string en)
        {
            return LocalizationCatalog.T(ptBr, en, GameSettingsManager.CurrentLanguage);
        }
    }
}
