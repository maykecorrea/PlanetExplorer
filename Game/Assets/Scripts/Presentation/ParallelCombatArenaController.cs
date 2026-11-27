using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador Runtime das 3 Arenas Paralelas Limpas de Combate da Fase 1 (Mundo Paralelo Apenas pro Combate):
    /// - Scene_Arena_KharDun_CenarioA (38×38m · Mapa Inicial)
    /// - Scene_Arena_KharDun_CenarioC (42×42m · Mapa do Boss / General Colosso de Pedra)
    /// - Scene_Arena_KharDun_Boss     (60×60m · Arena GRANDE do BOSS Caranguejo Cósmico!)
    ///
    /// - Spawna o protagonista v2 escolhido (Masculino ou Feminino) via HeroRuntimeSpawnAndLocomotion,
    ///   aterrado (|delta| < 0.03m), armado e animado (Idle/Walk/Run/Sprint/Attack).
    /// - Aterra Valerius Korr (aliado #2), demais aliados, todos os inimigos e o Boss Caranguejo Cósmico
    ///   via SampleGroundY + ComputeFootOffsetY (zero afundamento ou flutuação sobre os platôs!).
    /// - Impõe Time.timeScale = 1f na entrada e expõe hooks diagnósticos para verificação automatizada GPU.
    /// </summary>
    public sealed class ParallelCombatArenaController : MonoBehaviour
    {
        public ParallelCombatArenaKind ArenaKind = ParallelCombatArenaKind.KharDun_CenarioA;
        public Camera ArenaCamera;

        [Header("Movimento & Combate")]
        public float HeroWalkSpeed = 10.5f;
        public float HeroSprintSpeed = 16.5f;
        public float CameraPitchDegrees = 40f;
        public float CameraDistance = 26f;

        private sealed class PartyActorRig
        {
            public Transform Transform;
            public HeroAnimationController Animator;
            public CharacterWeaponAttachmentController WeaponController;
            public float FootOffsetY;
            public float GroundY;
        }

        private sealed class ArenaEnemyActor
        {
            public string Name;
            public string SpeciesId;
            public MonsterCombatRank Rank;
            public int Level;
            public int MaxHp;
            public int CurrentHp;
            public int Atk;
            public int Def;
            public float AttackCooldown;
            public float FootOffsetY;
            public float GroundY;
            public Transform Transform;
            public HeroAnimationController Animator;
        }

        private GameSession _session;
        private ParallelArenaReturnSnapshot _encounter;
        private ParallelArenaDescriptor _descriptor;

        private readonly List<PartyActorRig> _partyActors = new List<PartyActorRig>();
        private readonly List<ArenaEnemyActor> _standardEnemies = new List<ArenaEnemyActor>();
        private KharDunCrabBossController _crabBossController;
        private float _bossFootOffsetY;
        private float _bossGroundY;

        private float _heroStunTimer;
        private float _heroAttackCooldown;
        private float _heroSkillCooldown;
        private float _partyAllyAutoTimer;
        private float _cameraYaw = -35f;
        private float _targetCameraYaw = -35f;
        private bool _battleEnded;
        private float _endReturnTimer;
        private bool _endPlayerWon;
        private bool _initialized;

        // HUD tática limpa
        private Text _headerText;
        private Text _bossOrTargetText;
        private Text _alertBannerText;
        private Text _controlsText;
        private Text _statusLogText;

        // Hooks públicos de diagnóstico e QA automatizado (Stage 3B GPU verification)
        public GameSession Session => _session;
        public Transform LeaderTransform => _partyActors.Count > 0 ? _partyActors[0].Transform : null;
        public HeroAnimationController LeaderAnimator => _partyActors.Count > 0 ? _partyActors[0].Animator : null;
        public CharacterWeaponAttachmentController LeaderWeaponController => _partyActors.Count > 0 ? _partyActors[0].WeaponController : null;
        public float LeaderGroundY => _partyActors.Count > 0 ? _partyActors[0].GroundY : 0f;
        public float LeaderGroundDelta => (_partyActors.Count > 0 && _partyActors[0].Transform != null)
            ? HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(_partyActors[0].Transform, _partyActors[0].GroundY)
            : 0f;
        public Transform BossTransform => _crabBossController != null ? _crabBossController.transform : null;
        public float BossGroundY => _bossGroundY;
        public float BossGroundDelta => _crabBossController != null
            ? HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(_crabBossController.transform, _bossGroundY)
            : 0f;
        public int PartyActorCount => _partyActors.Count;
        public int AliveEnemyCount
        {
            get
            {
                if (_crabBossController != null && _crabBossController.Brain != null)
                    return _crabBossController.Brain.IsDead ? 0 : 1;
                int alive = 0;
                for (int i = 0; i < _standardEnemies.Count; i++)
                    if (_standardEnemies[i].CurrentHp > 0) alive++;
                return alive;
            }
        }

        private void Start()
        {
            InitializeArenaRuntime(session: null, createHud: true);
        }

        /// <summary>
        /// Inicialização completa da Arena Paralela (chamada por Start() no runtime e reutilizável em batch QA GPU).
        /// </summary>
        public void InitializeArenaRuntime(GameSession session = null, bool createHud = true)
        {
            // Garante relógio normal ao iniciar qualquer arena paralela (nunca herdar slow-mo/pausa!)
            Time.timeScale = 1f;

            if (ArenaCamera == null) ArenaCamera = Camera.main;

            if (session != null)
            {
                _session = session;
                KharDunSceneRuntimeController.SharedPhase1Session = session;
            }
            else
            {
                _session = KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }

            _descriptor = ParallelCombatDimensionSystem.GetDescriptor(ArenaKind);

            // Limpa atores antigos caso InitializeArenaRuntime seja reinvocado em verificação automatizada
            ClearSpawnedRuntimeActors();

            // Se abriu a cena da Arena direto no Editor para testar, cria encontro padrão limpo
            if (_session.ParallelCombat.ActiveEncounter == null || _session.ParallelCombat.ActiveEncounter.ArenaKind != ArenaKind)
            {
                bool isBoss = ArenaKind == ParallelCombatArenaKind.KharDun_Boss;
                _session.ParallelCombat.BeginParallelEncounter(new ParallelArenaReturnSnapshot
                {
                    ReturnSceneName = ArenaKind == ParallelCombatArenaKind.KharDun_CenarioA
                        ? KharDunSceneRuntimeController.SceneNameA
                        : KharDunSceneRuntimeController.SceneNameC,
                    EncounterSocketId = isBoss ? "Socket_Boss_ColossoSubterraneo" : "Socket_Encounter_Preview",
                    EnemySpeciesId = isBoss ? CrabBossCombatBrain.BossSpeciesId : (ArenaKind == ParallelCombatArenaKind.KharDun_CenarioC ? "monster_colosso_pedra_general" : "khardun_scout_weak"),
                    EnemyDisplayName = isBoss ? CrabBossCombatBrain.BossDisplayName : (ArenaKind == ParallelCombatArenaKind.KharDun_CenarioC ? "Colosso de Pedra da Crosta" : "Batedor da Horda"),
                    EnemyLevel = isBoss ? 6 : (ArenaKind == ParallelCombatArenaKind.KharDun_CenarioC ? 5 : 1),
                    EnemyCount = isBoss ? 1 : (ArenaKind == ParallelCombatArenaKind.KharDun_CenarioC ? 2 : 3),
                    EnemyRank = isBoss ? MonsterCombatRank.UniqueBoss : (ArenaKind == ParallelCombatArenaKind.KharDun_CenarioC ? MonsterCombatRank.General : MonsterCombatRank.Soldier),
                    ArenaKind = ArenaKind,
                    IsFinalPhase1Boss = isBoss
                });
            }

            _encounter = _session.ParallelCombat.ActiveEncounter;
            _battleEnded = false;
            _heroStunTimer = 0f;
            _heroAttackCooldown = 0f;
            _heroSkillCooldown = 0f;

            // Harmoniza Volume ACES preservando legibilidade tática AAA nas 3 arenas (sem escurecimento excessivo!)
            HD2DEnvironmentController.HarmonizeActiveSceneVolumes(forceDarkCavern: false);
            Physics.SyncTransforms();

            SpawnPartyUpToFiveHeroes();
            SpawnEnemiesOrBoss();
            if (createHud)
                BuildArenaHud();
            UpdateCamera(immediate: true);
            _initialized = true;
        }

        private void ClearSpawnedRuntimeActors()
        {
            for (int i = 0; i < _partyActors.Count; i++)
            {
                var rig = _partyActors[i];
                if (rig == null) continue;
                rig.Animator?.DisposeGraphForBatch();
                if (rig.Transform != null)
                {
                    if (Application.isPlaying) Destroy(rig.Transform.gameObject);
                    else DestroyImmediate(rig.Transform.gameObject);
                }
            }
            _partyActors.Clear();

            for (int i = 0; i < _standardEnemies.Count; i++)
            {
                var e = _standardEnemies[i];
                e?.Animator?.DisposeGraphForBatch();
                if (e != null && e.Transform != null)
                {
                    if (Application.isPlaying) Destroy(e.Transform.gameObject);
                    else DestroyImmediate(e.Transform.gameObject);
                }
            }
            _standardEnemies.Clear();
            _crabBossController = null;
        }

        private void SpawnPartyUpToFiveHeroes()
        {
            int count = Mathf.Clamp(_session.PlayerSquad != null ? _session.PlayerSquad.Count : 1,
                1, ParallelCombatDimensionSystem.MaxSupportedPartyHeroes);
            // Cenário A: o herói chega sozinho; Valerius Korr (1º parceiro) só entra após o recrutamento no Portão Leste.
            // O PlayerSquad legado traz um 2º slot semeado (Aria) que não existe na história do Capítulo 1.
            if (ArenaKind == ParallelCombatArenaKind.KharDun_CenarioA &&
                !(_session.Chapter01Trilogy != null && _session.Chapter01Trilogy.ValeriusKorrRecruited))
                count = 1;
            var spawns = ParallelCombatDimensionSystem.GetPartySpawnPositions(ArenaKind, count);

            for (int i = 0; i < count; i++)
            {
                var pt = spawns[i];
                Vector3 fallbackPos = new Vector3(pt.X, pt.Y, pt.Z);

                if (i == 0)
                {
                    // Líder da party: protagonista v2 escolhido (Masculino ou Feminino), aterrado, armado e animado!
                    var rig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                        existingPlaceholder: null,
                        fallbackSpawnPos: fallbackPos,
                        fallbackYawDegrees: 0f,
                        session: _session,
                        parent: null,
                        combatStance: true,
                        equipWeapon: true);

                    Physics.SyncTransforms();
                    float groundY = SampleArenaGroundY(fallbackPos, rig.Transform, null);
                    float footOffsetY = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(rig.Transform);
                    rig.Transform.position = new Vector3(fallbackPos.x, groundY + footOffsetY, fallbackPos.z);

                    _partyActors.Add(new PartyActorRig
                    {
                        Transform = rig.Transform,
                        Animator = rig.AnimatorController,
                        WeaponController = rig.WeaponController,
                        FootOffsetY = footOffsetY,
                        GroundY = groundY
                    });
                }
                else
                {
                    // Aliado #2 = Valerius Korr; demais aliados usam modelo de personagem real aterrado e animado!
                    string modelRes = i == 1
                        ? "Models/Characters/Legendaries/Legendary_02_ValeriusKorr"
                        : "Models/Characters/Legendaries/Legendary_01_AngelicaSolis";
                    string profileId = i == 1 ? "grao_arquiteto_lamina" : "paladina_solar";
                    float targetH = i == 1 ? HeroRuntimeSpawnAndLocomotion.DefaultPartnerHeightMeters : 1.82f;

                    GameObject go = SpawnModelOrFallback(modelRes, $"PartyHero_{i + 1}",
                        fallbackPos, 0f, targetH, new Color(0.32f, 0.88f, 0.62f));

                    float groundY = SampleArenaGroundY(fallbackPos, go.transform, LeaderTransform);
                    var allyAnim = HeroRuntimeSpawnAndLocomotion.ConfigureExistingPartnerActor(
                        go.transform,
                        profileId: profileId,
                        fallbackGroundY: groundY,
                        footOffsetY: out float allyFootOffsetY,
                        ignoreOther: LeaderTransform);
                    allyAnim?.SetCombatStance(true, playTransitionAnim: false);
                    allyAnim?.EvaluateGraphStepForBatch(0.35f + i * 0.45f);

                    var allyWeapon = go.GetComponent<CharacterWeaponAttachmentController>()
                        ?? go.AddComponent<CharacterWeaponAttachmentController>();
                    CombatUnitState allyUnit = (_session.PlayerSquad != null && i < _session.PlayerSquad.Count)
                        ? _session.PlayerSquad[i]
                        : null;
                    allyWeapon.ApplyLoadoutForUnit(allyUnit, profileId, _session?.WeaponEnchants);

                    Physics.SyncTransforms();
                    allyFootOffsetY = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
                    go.transform.position = new Vector3(fallbackPos.x, groundY + allyFootOffsetY, fallbackPos.z);

                    _partyActors.Add(new PartyActorRig
                    {
                        Transform = go.transform,
                        Animator = allyAnim,
                        WeaponController = allyWeapon,
                        FootOffsetY = allyFootOffsetY,
                        GroundY = groundY
                    });
                }
            }
        }

        private void SpawnEnemiesOrBoss()
        {
            bool isBoss = _encounter.IsFinalPhase1Boss || ArenaKind == ParallelCombatArenaKind.KharDun_Boss;
            if (isBoss)
            {
                var sp = ParallelCombatDimensionSystem.GetEnemySpawnPositions(ArenaKind, 1, isBoss: true)[0];
                Vector3 bossSpawn = new Vector3(sp.X, sp.Y, sp.Z);

                // Reaproveita preview da cena se já existir, senão instancia o FBX animado real!
                GameObject bossGo = GameObject.Find("Boss_Colosso_Caranguejo_Cosmico");
                if (bossGo == null)
                {
                    bossGo = SpawnModelOrFallback("Models/KharDun/boss_colosso_caranguejo_cosmico",
                        "Boss_Colosso_Caranguejo_Cosmico",
                        bossSpawn, 180f, 5.8f, new Color(0.42f, 0.16f, 0.68f));
                }

                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(bossGo);
                _crabBossController = bossGo.GetComponent<KharDunCrabBossController>() ?? bossGo.AddComponent<KharDunCrabBossController>();
                var brain = new CrabBossCombatBrain(_encounter.EnemyLevel, sp.X, sp.Z);
                _crabBossController.Initialize(brain);

                // Aterramento exato do Boss via SampleGroundY + ComputeFootOffsetY (corrige pivô +0.525m do FBX!)
                var bossLegacyAnim = bossGo.GetComponentInChildren<Animation>(true);
                if (bossLegacyAnim != null)
                    bossLegacyAnim.Sample();
                Physics.SyncTransforms();
                _bossFootOffsetY = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(bossGo.transform);
                _crabBossController.FootOffsetY = _bossFootOffsetY;
                _bossGroundY = SampleArenaGroundY(bossSpawn, bossGo.transform, LeaderTransform);
                bossGo.transform.position = new Vector3(sp.X, _bossGroundY + _bossFootOffsetY, sp.Z);
                return;
            }

            int enemyCount = Mathf.Clamp(_encounter.EnemyCount, 1, 6);
            var spawns = ParallelCombatDimensionSystem.GetEnemySpawnPositions(ArenaKind, enemyCount, isBoss: false);
            var rankProfile = CombatEarlyGameBalanceSystem.GetRankCombatProfile(_encounter.EnemyRank);
            var bestiaryEntry = MonsterBestiaryCodex.GetMonster(_encounter.EnemySpeciesId);
            string modelKey = bestiaryEntry != null && !string.IsNullOrEmpty(bestiaryEntry.ModelAssetId)
                ? $"Models/KharDun/{bestiaryEntry.ModelAssetId}"
                : "Models/KharDun/khardun_scout_weak";

            float targetH = _encounter.EnemyRank == MonsterCombatRank.General ? 3.3f : 1.95f;
            for (int i = 0; i < enemyCount; i++)
            {
                var pt = spawns[i];
                Vector3 spawnPos = new Vector3(pt.X, pt.Y, pt.Z);
                var baseEnemy = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(_encounter.EnemyLevel, false, _encounter.EnemyDisplayName);
                int hp = Mathf.RoundToInt(baseEnemy.BaseMaxHp * rankProfile.HpMultiplier);
                int atk = Mathf.RoundToInt(baseEnemy.BaseAtk * rankProfile.AtkMultiplier);
                int def = Mathf.RoundToInt(baseEnemy.BaseDef * rankProfile.DefMultiplier);

                var go = SpawnModelOrFallback(modelKey, $"Enemy_{i + 1}_{_encounter.EnemySpeciesId}",
                    spawnPos, 180f, targetH,
                    _encounter.EnemyRank == MonsterCombatRank.General ? new Color(0.95f, 0.25f, 0.35f) : new Color(0.85f, 0.45f, 0.25f));

                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                HeroMotionState enemyIdle = _encounter.EnemyRank == MonsterCombatRank.General
                    ? HeroMotionState.MonsterIdle2
                    : (i % 2 == 0 ? HeroMotionState.MonsterIdle1 : HeroMotionState.SoldierIdle);
                var enemyAnim = HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(
                    go, enemyIdle, 0.30f + i * 0.55f, combatStance: true);
                Physics.SyncTransforms();
                float enemyGroundY = SampleArenaGroundY(spawnPos, go.transform, LeaderTransform);
                float enemyFootOffsetY = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
                go.transform.position = new Vector3(spawnPos.x, enemyGroundY + enemyFootOffsetY, spawnPos.z);

                _standardEnemies.Add(new ArenaEnemyActor
                {
                    Name = $"{_encounter.EnemyDisplayName} #{i + 1}",
                    SpeciesId = _encounter.EnemySpeciesId,
                    Rank = _encounter.EnemyRank,
                    Level = _encounter.EnemyLevel,
                    MaxHp = hp,
                    CurrentHp = hp,
                    Atk = atk,
                    Def = def,
                    AttackCooldown = 1.4f + i * 0.45f,
                    FootOffsetY = enemyFootOffsetY,
                    GroundY = enemyGroundY,
                    Transform = go.transform,
                    Animator = enemyAnim
                });
            }
        }

        private float SampleArenaGroundY(Vector3 worldPos, Transform ignoreA, Transform ignoreB)
        {
            float logicalY = ParallelCombatDimensionSystem.SampleArenaElevationMeters(ArenaKind, worldPos.x, worldPos.z);
            return HeroRuntimeSpawnAndLocomotion.SampleGroundY(worldPos, logicalY, ignoreA, ignoreB);
        }

        /// <summary>
        /// Passo determinístico de movimento na Arena (2 argumentos) para verificação automatizada GPU (Stage 3B).
        /// </summary>
        public bool SimulateArenaMovementStep(Vector2 move, float dt)
        {
            return SimulateArenaMovementStep(move, dt, sprint: false);
        }

        /// <summary>
        /// Passo determinístico de movimento + animação + aterramento na Arena (utilizável em PlayMode ou batch QA).
        /// </summary>
        public bool SimulateArenaMovementStep(Vector2 move, float dt, bool sprint)
        {
            if (!_initialized || _partyActors.Count == 0 || dt <= 0f) return false;

            bool moved = ApplyLeaderAndPartyMovementStep(move, dt, sprint);

            if (!Application.isPlaying)
            {
                var leader = _partyActors[0];
                if (leader.Animator != null)
                {
                    leader.Animator.EvaluateGraphStepForBatch(dt);
                    leader.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                        leader.Transform, leader.Animator, leader.FootOffsetY, leader.GroundY, dt);
                }
                for (int i = 1; i < _partyActors.Count; i++)
                {
                    var ally = _partyActors[i];
                    if (ally.Animator != null)
                    {
                        ally.Animator.EvaluateGraphStepForBatch(dt);
                        ally.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                            ally.Transform, ally.Animator, ally.FootOffsetY, ally.GroundY, dt);
                    }
                }
            }

            UpdateCamera(immediate: false);
            return moved;
        }

        private void Update()
        {
            if (!_initialized) return;

            // Não anula o hit-stop do HD2DCameraRig (ele mesmo devolve a escala ao terminar).
            if (Time.timeScale < 0.99f && !HD2DCameraRig.IsGlobalHitStopActive)
                Time.timeScale = 1f;

            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            if (_battleEnded)
            {
                _endReturnTimer -= dt;
                if (_endReturnTimer <= 0f)
                {
                    ReturnToExplorationScene();
                }
                return;
            }

            // Rotação da câmera (Q/E ou LB/RB) + Analógico Direito + Zoom (Scroll ou RightStick Y)
            if (DesktopInputRouter.WasCameraRotateLeftPressed()) _targetCameraYaw -= 90f;
            if (DesktopInputRouter.WasCameraRotateRightPressed()) _targetCameraYaw += 90f;
            Vector2 rStick = DesktopInputRouter.GetRightStickVector();
            if (Mathf.Abs(rStick.x) > 0.05f) _targetCameraYaw += rStick.x * 115f * dt;
            _cameraYaw = Mathf.LerpAngle(_cameraYaw, _targetCameraYaw, Mathf.Clamp01(dt * 10f));
            float zoomDelta = DesktopInputRouter.GetCameraZoomDelta(dt);
            if (Mathf.Abs(zoomDelta) > 0.001f)
                CameraDistance = Mathf.Clamp(CameraDistance - zoomDelta * 14f, 14f, 44f);

            // Tick das Poções de Vida (% MaxHP/s)
            if (_session.PlayerSquad != null)
                PotionBuffSystem.TickPotionBuffs(_session.PlayerSquad, dt);

            _heroAttackCooldown = Mathf.Max(0f, _heroAttackCooldown - dt);
            _heroSkillCooldown = Mathf.Max(0f, _heroSkillCooldown - dt);
            _heroStunTimer = Mathf.Max(0f, _heroStunTimer - dt);

            Vector2 move = _heroStunTimer <= 0f ? DesktopInputRouter.GetMoveVector() : Vector2.zero;
            bool sprint = DesktopInputRouter.IsSprintHeld();
            ApplyLeaderAndPartyMovementStep(move, dt, sprint);

            HandlePlayerCombatInputs();
            TickAlliesSupportAttacks(dt);
            TickBossOrStandardEnemies(dt);
            UpdateCamera(immediate: false);
            RefreshArenaHud();
        }

        private bool ApplyLeaderAndPartyMovementStep(Vector2 move, float dt, bool isSprinting)
        {
            if (_partyActors.Count == 0) return false;
            var leader = _partyActors[0];
            if (leader == null || leader.Transform == null) return false;

            float halfBound = _descriptor.PlayableHalfExtent;
            bool moved = false;
            Vector3 leaderVel = Vector3.zero;

            if (move.sqrMagnitude > 0.001f)
            {
                Quaternion yawRot = Quaternion.Euler(0f, _cameraYaw, 0f);
                Vector3 dir = yawRot * Vector3.forward * move.y + yawRot * Vector3.right * move.x;
                if (dir.sqrMagnitude > 1f) dir.Normalize();

                float spd = isSprinting ? HeroSprintSpeed : HeroWalkSpeed;
                Vector3 prevPos = leader.Transform.position;
                Vector3 next = prevPos + dir * (spd * dt);
                next.x = Mathf.Clamp(next.x, -halfBound, halfBound);
                next.z = Mathf.Clamp(next.z, -halfBound, halfBound);

                float groundY = SampleArenaGroundY(next, leader.Transform, null);
                leader.GroundY = groundY;
                next.y = groundY + leader.FootOffsetY;

                Vector3 flatDelta = new Vector3(next.x - prevPos.x, 0f, next.z - prevPos.z);
                if (dt > 0.0001f) leaderVel = flatDelta / dt;
                moved = flatDelta.sqrMagnitude > 0.000001f;

                leader.Transform.position = next;
                Vector3 lookDir = flatDelta.sqrMagnitude > 0.0001f ? flatDelta.normalized : dir.normalized;
                if (lookDir.sqrMagnitude > 0.001f)
                    leader.Transform.rotation = Quaternion.Slerp(leader.Transform.rotation, Quaternion.LookRotation(lookDir, Vector3.up), Mathf.Clamp01(dt * 12f));
            }
            else
            {
                // Mantém aterramento exato mesmo parado
                float groundY = SampleArenaGroundY(leader.Transform.position, leader.Transform, null);
                leader.GroundY = groundY;
                Vector3 p = leader.Transform.position;
                leader.Transform.position = new Vector3(p.x, groundY + leader.FootOffsetY, p.z);
            }

            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                leader.Animator, leaderVel, leader.GroundY, dt, isSprinting, HeroWalkSpeed);
            if (Application.isPlaying)
            {
                leader.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    leader.Transform, leader.Animator, leader.FootOffsetY, leader.GroundY, dt);
            }

            // Demais heróis da party (Valerius Korr + até 5 heróis) acompanham em leque limpo, aterrados e animados!
            for (int i = 1; i < _partyActors.Count; i++)
            {
                var ally = _partyActors[i];
                if (ally == null || ally.Transform == null) continue;

                float side = (i % 2 == 1 ? -1f : 1f) * (2.6f + (i / 2) * 1.4f);
                Vector3 desired = leader.Transform.position - leader.Transform.forward * 2.6f + leader.Transform.right * side;
                desired.x = Mathf.Clamp(desired.x, -halfBound, halfBound);
                desired.z = Mathf.Clamp(desired.z, -halfBound, halfBound);

                Vector3 prevFlat = new Vector3(ally.Transform.position.x, 0f, ally.Transform.position.z);
                Vector3 nextFlat = Vector3.Lerp(prevFlat, new Vector3(desired.x, 0f, desired.z), Mathf.Clamp01(dt * 5.2f));
                Vector3 allyVel = dt > 0.0001f ? (nextFlat - prevFlat) / dt : Vector3.zero;

                float allyGroundY = SampleArenaGroundY(new Vector3(nextFlat.x, desired.y, nextFlat.z), ally.Transform, leader.Transform);
                ally.GroundY = allyGroundY;
                ally.Transform.position = new Vector3(nextFlat.x, allyGroundY + ally.FootOffsetY, nextFlat.z);

                Vector3 faceDir = allyVel.sqrMagnitude > 0.04f
                    ? allyVel.normalized
                    : new Vector3(leader.Transform.forward.x, 0f, leader.Transform.forward.z).normalized;
                if (faceDir.sqrMagnitude > 0.001f)
                    ally.Transform.rotation = Quaternion.Slerp(ally.Transform.rotation, Quaternion.LookRotation(faceDir, Vector3.up), Mathf.Clamp01(dt * 8f));

                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                    ally.Animator, allyVel, ally.GroundY, dt, isSprinting, HeroWalkSpeed);
                if (Application.isPlaying)
                {
                    ally.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                        ally.Transform, ally.Animator, ally.FootOffsetY, ally.GroundY, dt);
                }
            }

            return moved;
        }

        private void HandlePlayerCombatInputs()
        {
            if (_heroStunTimer > 0f || _partyActors.Count == 0) return;

            var leaderUnit = _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);

            // Ataque Básico (Espaço / Clique Esq / X ou □ no Controle)
            if (DesktopInputRouter.WasPrimaryAttackPressed() && _heroAttackCooldown <= 0f)
            {
                _heroAttackCooldown = 0.55f;
                PerformPlayerStrike(leaderUnit, skillMultiplier: 1.0f, label: "Golpe Básico", isSkill: false);
            }
            // Magia / Skill Tática (Tecla 1 / Clique Dir / Y ou △ no Controle)
            else if (DesktopInputRouter.WasPrimarySkillPressed() && _heroSkillCooldown <= 0f)
            {
                if (leaderUnit.CurrentMp >= 6)
                {
                    leaderUnit.CurrentMp -= 6;
                    _heroSkillCooldown = 2.4f;
                    PerformPlayerStrike(leaderUnit, skillMultiplier: 1.85f, label: "Explosão de Éter", isSkill: true);
                }
                else
                {
                    SetStatusLog("MP insuficiente para Explosão de Éter!");
                }
            }
            // Poção de Vida % HP/s (Tecla 2 / LT ou D-Pad ↓ no Controle)
            else if (DesktopInputRouter.WasUsePotionPressed())
            {
                if (ConsumableAndFoodRules.UseMedicalItem("pot_heal", leaderUnit, null, _session.Inventory, true, out string msg))
                    SetStatusLog(msg);
                else
                    SetStatusLog("Sem Poção de Vida (T1) no inventário!");
            }
        }

        private void PerformPlayerStrike(CombatUnitState attacker, float skillMultiplier, string label, bool isSkill)
        {
            var leader = _partyActors[0];
            Vector3 heroPos = leader.Transform.position;

            // Dispara animação real de ataque/magia e rastro luminoso na arma 3D equipada!
            if (leader.Animator != null)
            {
                leader.Animator.TriggerActionAnimation(
                    isSkill ? HeroMotionState.MagicCast1 : HeroMotionState.MeleeDownwardAttack,
                    isSkill ? 0.85f : 0.52f);
            }
            leader.WeaponController?.TriggerWeaponSwingTrail(
                durationSeconds: isSkill ? 0.48f : 0.34f,
                tint: isSkill ? new Color(0.35f, 0.92f, 1.0f) : (Color?)null,
                intensity: isSkill ? 1.35f : 1.0f);

            if (_crabBossController != null && _crabBossController.Brain != null)
            {
                var brain = _crabBossController.Brain;
                if (brain.IsVanishedInSpecial)
                {
                    SetStatusLog("O Colosso sumiu para lançar o Bolão de Luz! CORRA PARA FORA DO CÍRCULO!");
                    return;
                }
                float dist = Vector2.Distance(new Vector2(heroPos.x, heroPos.z), new Vector2(brain.PosX, brain.PosZ));
                if (dist > 9.5f)
                {
                    SetStatusLog($"Alvo muito longe ({dist:0.0}m)! Aproxime-se ou use magia.");
                    return;
                }
                float bossY = _bossGroundY;
                bool bossCrit = UnityEngine.Random.value < 0.25f;
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(
                    attacker.Level, brain.Level, attacker.BaseAtk, brain.DefensePower,
                    isCritical: bossCrit, flankOrBackMult: 1.0f, skillMultiplier: skillMultiplier);
                int dealt = brain.TakeDamage(raw, leader.GroundY, bossY);
                if (_crabBossController != null)
                    FloatingDamageNumberSystem.Spawn(_crabBossController.transform.position + Vector3.up * 1.2f, dealt, DamagePopupKind.Physical, bossCrit);
                float hMult = ParallelCombatDimensionSystem.ComputeHeightAdvantageMultiplier(leader.GroundY, bossY);
                string hTag = hMult > 1.05f ? $" [ALTURA +{Mathf.RoundToInt((hMult - 1f) * 100f)}%]" : "";
                SetStatusLog($"{attacker.Name} usou {label} no Colosso: -{dealt} HP{hTag}!");
                if (brain.IsDead)
                    FinishBattle(playerWon: true);
                return;
            }

            // Alvo mais próximo entre inimigos padrão / General
            ArenaEnemyActor target = FindNearestAliveEnemy(heroPos);
            if (target == null) return;
            float d = Vector3.Distance(heroPos, target.Transform.position);
            if (d > 9.0f)
            {
                SetStatusLog($"Aproxime-se de {target.Name} ({d:0.0}m) para acertar!");
                return;
            }
            float hMultStd = ParallelCombatDimensionSystem.ComputeHeightAdvantageMultiplier(leader.GroundY, target.GroundY);
            bool stdCrit = UnityEngine.Random.value < 0.22f;
            int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(
                attacker.Level, target.Level, attacker.BaseAtk, target.Def,
                isCritical: stdCrit, flankOrBackMult: hMultStd, skillMultiplier: skillMultiplier);
            target.CurrentHp = Mathf.Max(0, target.CurrentHp - dmg);
            if (target.Transform != null)
                FloatingDamageNumberSystem.Spawn(target.Transform.position, dmg, DamagePopupKind.Physical, stdCrit);
            string tag = hMultStd > 1.05f ? $" [ALTURA +{Mathf.RoundToInt((hMultStd - 1f) * 100f)}%]" : "";
            SetStatusLog($"{attacker.Name} acertou {target.Name} com {label}: -{dmg} HP{tag}!");
            if (target.CurrentHp <= 0 && target.Transform != null)
                target.Transform.gameObject.SetActive(false);

            if (FindNearestAliveEnemy(heroPos) == null)
                FinishBattle(playerWon: true);
        }

        private void TickAlliesSupportAttacks(float dt)
        {
            if (_session.PlayerSquad == null || _session.PlayerSquad.Count <= 1) return;
            _partyAllyAutoTimer += dt;
            if (_partyAllyAutoTimer < 2.2f) return;
            _partyAllyAutoTimer = 0f;

            for (int i = 1; i < _session.PlayerSquad.Count && i < _partyActors.Count; i++)
            {
                var ally = _session.PlayerSquad[i];
                var rig = _partyActors[i];
                if (ally == null || ally.IsDowned || ally.CurrentHp <= 0 || rig == null || rig.Transform == null) continue;
                Vector3 pos = rig.Transform.position;

                if (_crabBossController != null && _crabBossController.Brain != null && !_crabBossController.Brain.IsDead && !_crabBossController.Brain.IsVanishedInSpecial)
                {
                    var brain = _crabBossController.Brain;
                    int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(ally.Level, brain.Level, ally.BaseAtk, brain.DefensePower);
                    brain.TakeDamage(raw, rig.GroundY, _bossGroundY);
                    rig.Animator?.TriggerActionAnimation(HeroMotionState.MeleeDownwardAttack, 0.45f);
                    rig.WeaponController?.TriggerWeaponSwingTrail(0.30f);
                    if (brain.IsDead) { FinishBattle(true); return; }
                }
                else
                {
                    var e = FindNearestAliveEnemy(pos);
                    if (e != null)
                    {
                        float hMult = ParallelCombatDimensionSystem.ComputeHeightAdvantageMultiplier(rig.GroundY, e.GroundY);
                        int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(ally.Level, e.Level, ally.BaseAtk, e.Def, false, hMult);
                        e.CurrentHp = Mathf.Max(0, e.CurrentHp - dmg);
                        rig.Animator?.TriggerActionAnimation(HeroMotionState.MeleeDownwardAttack, 0.45f);
                        rig.WeaponController?.TriggerWeaponSwingTrail(0.30f);
                        if (e.CurrentHp <= 0 && e.Transform != null) e.Transform.gameObject.SetActive(false);
                        if (FindNearestAliveEnemy(pos) == null) { FinishBattle(true); return; }
                    }
                }
            }
        }

        private void TickBossOrStandardEnemies(float dt)
        {
            if (_partyActors.Count == 0) return;
            var leader = _partyActors[0];
            Vector3 heroPos = leader.Transform.position;
            var leaderUnit = _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(1);

            if (_crabBossController != null && _crabBossController.Brain != null)
            {
                var brain = _crabBossController.Brain;
                brain.Tick(dt, heroPos.x, heroPos.z, leader.GroundY, leaderUnit.BaseDef, leaderUnit.Level, out var outcome);
                _crabBossController.TickVisuals(dt, heroPos);

                // Preserva o aterramento real do Boss Caranguejo Cósmico sobre o terreno 3D (quando não está sumido no Especial!)
                if (!brain.IsVanishedInSpecial)
                {
                    Vector3 bp = _crabBossController.transform.position;
                    _bossGroundY = SampleArenaGroundY(bp, _crabBossController.transform, leader.Transform);
                    _crabBossController.transform.position = new Vector3(bp.x, _bossGroundY + _bossFootOffsetY, bp.z);
                }

                if (outcome != null)
                {
                    if (outcome.IsMassiveSpecialHit)
                    {
                        _crabBossController.TriggerReturnImpactFlash(new Vector3(brain.PosX, leader.GroundY, brain.PosZ));
                        DesktopInputRouter.TriggerRumble(0.95f, 0.85f, 0.42f);
                    }

                    if (outcome.DamageDealt > 0)
                    {
                        leaderUnit.CurrentHp = Mathf.Max(0, leaderUnit.CurrentHp - outcome.DamageDealt);
                        leader.Animator?.TriggerActionAnimation(HeroMotionState.ReceiveDamage, 0.35f);
                        if (outcome.AppliedStatus == StatusEffectType.Stun)
                        {
                            _heroStunTimer = outcome.StunDurationSeconds;
                            DesktopInputRouter.TriggerRumble(0.80f, 0.45f, 0.32f);
                        }
                        else if (!outcome.IsMassiveSpecialHit)
                        {
                            DesktopInputRouter.TriggerRumble(0.45f, 0.25f, 0.16f);
                        }
                    }
                    SetStatusLog(outcome.Summary);

                    if (leaderUnit.CurrentHp <= 0)
                        FinishBattle(playerWon: false);
                }
                return;
            }

            // Inimigos padrão / General nas arenas A e C (aterrados via SampleGroundY + FootOffsetY em todo frame!)
            for (int i = 0; i < _standardEnemies.Count; i++)
            {
                var e = _standardEnemies[i];
                if (e.CurrentHp <= 0 || e.Transform == null) continue;

                Vector3 toHero = heroPos - e.Transform.position;
                float dist = new Vector2(toHero.x, toHero.z).magnitude;
                if (dist > 2.8f)
                {
                    Vector3 stepDir = new Vector3(toHero.x, 0f, toHero.z).normalized;
                    Vector3 next = e.Transform.position + stepDir * (4.8f * dt);
                    float eGroundY = SampleArenaGroundY(next, e.Transform, leader.Transform);
                    e.GroundY = eGroundY;
                    next.y = eGroundY + e.FootOffsetY;
                    e.Transform.position = next;
                    e.Transform.rotation = Quaternion.Slerp(e.Transform.rotation, Quaternion.LookRotation(stepDir, Vector3.up), Mathf.Clamp01(dt * 8f));
                }
                else
                {
                    e.AttackCooldown -= dt;
                    if (e.AttackCooldown <= 0f)
                    {
                        e.AttackCooldown = 2.1f;
                        float hMult = ParallelCombatDimensionSystem.ComputeHeightAdvantageMultiplier(e.GroundY, leader.GroundY);
                        int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(e.Level, leaderUnit.Level, e.Atk, leaderUnit.BaseDef, false, hMult);
                        leaderUnit.CurrentHp = Mathf.Max(0, leaderUnit.CurrentHp - dmg);
                        if (leader.Transform != null)
                            FloatingDamageNumberSystem.Spawn(leader.Transform.position, dmg, DamagePopupKind.Physical);
                        leader.Animator?.TriggerActionAnimation(HeroMotionState.ReceiveDamage, 0.32f);
                        SetStatusLog($"{e.Name} acertou {leaderUnit.Name}: -{dmg} HP!");
                        if (leaderUnit.CurrentHp <= 0) { FinishBattle(false); return; }
                    }
                }
            }
        }

        private void FinishBattle(bool playerWon)
        {
            if (_battleEnded) return;
            _battleEnded = true;
            _endPlayerWon = playerWon;
            _endReturnTimer = 2.2f;

            if (playerWon)
            {
                if (_partyActors.Count > 0)
                    _partyActors[0].Animator?.TriggerActionAnimation(HeroMotionState.VictoryCelebration, 2.0f);

                var prog = _session.Chapter01Trilogy;
                if (!string.IsNullOrEmpty(_encounter.EncounterSocketId))
                {
                    if (_encounter.EnemyRank == MonsterCombatRank.General)
                        prog.MarkMiniBossDefeated(_encounter.EncounterSocketId);
                    else if (!_encounter.IsFinalPhase1Boss)
                        prog.MarkEncounterCleared(_encounter.EncounterSocketId);
                }

                int xp = CombatEarlyGameBalanceSystem.ComputeRankedEnemyKillXp(_encounter.EnemyLevel, _encounter.EnemyRank) * Mathf.Max(1, _encounter.EnemyCount);
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u != null) ExperienceSystem.AwardExperience(u, xp, 15);
                }

                var rankProfile = CombatEarlyGameBalanceSystem.GetRankCombatProfile(_encounter.EnemyRank);
                int gold = Mathf.RoundToInt((28 * _encounter.EnemyLevel * Mathf.Max(1, _encounter.EnemyCount)) * rankProfile.GoldMultiplier);
                _session.Inventory.Gold += gold;
                _session.Bestiary.RecordKill(_encounter.EnemySpeciesId, Mathf.Max(1, _encounter.EnemyCount));
                var drops = MonsterBestiaryCodex.RollMonsterDrops(_encounter.EnemySpeciesId, _session.Rng);
                for (int i = 0; i < drops.Count; i++)
                    _session.Inventory.AddItem(drops[i].ItemId, drops[i].Quantity);

                // Drop Oficial do Super Baú do Tesouro (100% Chefe / 1% General) aguardando no mapa de exploração!
                bool superChestDropped = _session.TryRollAndSpawnSuperChestFromKill(
                    _encounter.EnemyRank,
                    _encounter.EnemyDisplayName,
                    _encounter.ReturnHeroX + 1.8f,
                    _encounter.ReturnHeroZ + 1.2f,
                    out _,
                    "planet_khardun");

                string superTag = superChestDropped ? " · 👑 SUPER BAÚ DO TESOURO DROPADO!" : "";
                SetStatusLog($"VITÓRIA NA ARENA PARALELA! +{xp} XP · +{gold:N0} Soberanos · {drops.Count} drop(s){superTag}. Retornando ao mapa...");
            }
            else
            {
                // Recupera party antes do retorno ao mapa/checkpoint
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u != null) { u.IsDowned = false; u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; }
                }
                SetStatusLog("DERROTA! Retornando ao último ponto seguro de exploração...");
            }

            _session.ParallelCombat.CompleteParallelBattle(playerWon);
        }

        private void ReturnToExplorationScene()
        {
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            string returnScene = !string.IsNullOrEmpty(_encounter?.ReturnSceneName)
                ? _encounter.ReturnSceneName
                : KharDunSceneRuntimeController.SceneNameA;
            SceneManager.LoadScene(returnScene);
        }

        private ArenaEnemyActor FindNearestAliveEnemy(Vector3 fromPos)
        {
            ArenaEnemyActor best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < _standardEnemies.Count; i++)
            {
                var e = _standardEnemies[i];
                if (e.CurrentHp <= 0 || e.Transform == null) continue;
                float d = Vector3.Distance(fromPos, e.Transform.position);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        private void UpdateCamera(bool immediate)
        {
            if (ArenaCamera == null || _partyActors.Count == 0 || _partyActors[0].Transform == null) return;
            Vector3 focus = new Vector3(_partyActors[0].Transform.position.x, _partyActors[0].GroundY, _partyActors[0].Transform.position.z);
            if (_crabBossController != null && _crabBossController.Brain != null && !_crabBossController.Brain.IsVanishedInSpecial)
                focus = Vector3.Lerp(focus, new Vector3(_crabBossController.transform.position.x, _bossGroundY, _crabBossController.transform.position.z), 0.30f);

            Quaternion rot = Quaternion.Euler(CameraPitchDegrees, immediate ? _targetCameraYaw : _cameraYaw, 0f);
            Vector3 targetPos = focus - (rot * Vector3.forward) * CameraDistance;
            ArenaCamera.transform.position = immediate ? targetPos : Vector3.Lerp(ArenaCamera.transform.position, targetPos, Mathf.Clamp01(Time.deltaTime * 8f));
            ArenaCamera.transform.LookAt(focus + Vector3.up * 1.4f);
        }

        private static GameObject SpawnModelOrFallback(string resourcePath, string name, Vector3 pos, float yaw, float targetHeight, Color fallbackColor)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f));
                go.name = name;
                ApplyKharDunMonsterTexturesIfUntextured(go, resourcePath);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, targetHeight);
                return go;
            }

            go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.position = pos + Vector3.up * (targetHeight * 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(targetHeight * 0.45f, targetHeight * 0.5f, targetHeight * 0.45f);
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var mr = go.GetComponent<MeshRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", fallbackColor);
            mr.sharedMaterial = m;
            return go;
        }

        internal static void ApplyKharDunMonsterTexturesIfUntextured(GameObject go, string resourcePath)
        {
            if (go == null || string.IsNullOrEmpty(resourcePath)) return;
            if (resourcePath.IndexOf("Models/KharDun/", StringComparison.OrdinalIgnoreCase) < 0) return;

            int slash = resourcePath.LastIndexOf('/');
            string assetKey = slash >= 0 ? resourcePath.Substring(slash + 1) : resourcePath;
            if (string.IsNullOrEmpty(assetKey)) return;

            var alb = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_albedo");
            var nrm = Resources.Load<Texture2D>($"Textures/KharDun/{assetKey}_normal");
            if (alb == null && nrm == null) return;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (urpLit == null) return;

            bool isStoneGeneral = assetKey.IndexOf("colosso_pedra", StringComparison.OrdinalIgnoreCase) >= 0;
            var mat = new Material(urpLit) { name = $"Mat_ArenaEnemy_{assetKey}" };
            mat.enableInstancing = true;
            if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.05f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", isStoneGeneral ? 0.14f : 0.28f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", isStoneGeneral ? 0.36f : 0.48f);

            if (isStoneGeneral && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                if (alb != null && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", alb);
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.28f, 0.22f) * 0.65f);
            }

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var shared = r.sharedMaterial;
                bool hasTex = shared != null &&
                    ((shared.HasProperty("_BaseMap") && shared.GetTexture("_BaseMap") != null) ||
                     (shared.HasProperty("_MainTex") && shared.GetTexture("_MainTex") != null));
                if (!hasTex)
                    r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        private void BuildArenaHud()
        {
            if (_headerText != null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cGo = new GameObject("ParallelArenaCombatHud");
            cGo.transform.SetParent(transform, false);
            var canvas = cGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            _headerText = MakeBanner(cGo.transform, "HeaderBar", new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(1260f, 40f),
                font, 17, new Color(1f, 0.90f, 0.55f), new Color(0.05f, 0.05f, 0.10f, 0.82f));
            _bossOrTargetText = MakeBanner(cGo.transform, "TargetBar", new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(940f, 38f),
                font, 18, new Color(1f, 0.45f, 0.45f), new Color(0.14f, 0.03f, 0.08f, 0.84f));
            _alertBannerText = MakeBanner(cGo.transform, "AlertBanner", new Vector2(0.5f, 0.82f), Vector2.zero, new Vector2(1040f, 48f),
                font, 22, new Color(1f, 0.92f, 0.25f), new Color(0.45f, 0.04f, 0.16f, 0.86f));
            _alertBannerText.transform.parent.gameObject.SetActive(false);

            _statusLogText = MakeBanner(cGo.transform, "StatusLog", new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(1180f, 36f),
                font, 16, new Color(0.48f, 0.96f, 1f), new Color(0.03f, 0.05f, 0.10f, 0.78f));
            _controlsText = MakeBanner(cGo.transform, "ControlsBar", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1260f, 36f),
                font, 15, Color.white, new Color(0.04f, 0.04f, 0.08f, 0.80f));
            _controlsText.text = "WASD: Mover  |  SHIFT: Correr (Esquivar Bolão de Luz!)  |  ESPAÇO/Clique: Atacar  |  1: Magia  |  2: Poção Vida (%HP/s)  |  Q/E: Câmera";
        }

        private void RefreshArenaHud()
        {
            if (_headerText == null || _partyActors.Count == 0) return;
            var hero = _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            float heroY = _partyActors[0].GroundY;
            string elevTag = heroY >= 0.65f ? $"  |  ALTURA +{heroY:0.0}m (VANTAGEM DE DANO!)" : "";
            _headerText.text = $"{_descriptor.DisplayTitle}  |  Party: {_partyActors.Count}/5  |  HP: {(hero != null ? $"{hero.CurrentHp}/{hero.MaxHp}" : "-")}  MP: {(hero != null ? $"{hero.CurrentMp}/{hero.MaxMp}" : "-")}{elevTag}";

            if (_controlsText != null)
            {
                string atkG = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.PrimaryAttack);
                string sklG = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.SkillPrimary);
                string potG = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.UsePotion);
                string sprG = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.SprintOrDodge);
                string cL = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.CameraLeft);
                string cR = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.CameraRight);
                _controlsText.text = DesktopInputRouter.IsUsingGamepad
                    ? $"Analógico Esq: Mover  |  {sprG}: Correr (Esquivar Bolão 2s!)  |  {atkG}: Atacar  |  {sklG}: Magia  |  {potG}: Poção  |  {cL}/{cR}: Câmera"
                    : $"WASD: Mover  |  {sprG}: Correr (Esquivar Bolão 2s!)  |  {atkG}: Atacar  |  {sklG}: Magia  |  {potG}: Poção  |  {cL}/{cR}: Câmera";
            }

            if (_crabBossController != null && _crabBossController.Brain != null)
            {
                var b = _crabBossController.Brain;
                _bossOrTargetText.text = $"BOSS ÚNICO · {CrabBossCombatBrain.BossDisplayName} (Lv.{b.Level})  —  HP: {b.CurrentHp}/{b.MaxHp}  [{b.CurrentMove}]";
                if (b.ActiveLightOrb.IsActive)
                {
                    _alertBannerText.transform.parent.gameObject.SetActive(true);
                    _alertBannerText.text = $"⚠ BOLÃO DE LUZ! CORRA DA ÁREA (RAIO 7,5m) — IMPACTO EM {b.ActiveLightOrb.RemainingDelaySeconds:0.0}s! ⚠";
                }
                else if (_heroStunTimer > 0f)
                {
                    _alertBannerText.transform.parent.gameObject.SetActive(true);
                    _alertBannerText.text = $"★ ATORDOADO (STUN) PELA PINÇA DO BOSS: {_heroStunTimer:0.0}s! ★";
                }
                else
                {
                    _alertBannerText.transform.parent.gameObject.SetActive(false);
                }
            }
            else
            {
                int alive = AliveEnemyCount;
                _bossOrTargetText.text = $"{MonsterBestiaryCodex.GetMonsterRankLabel(_encounter.EnemyRank)} · {_encounter.EnemyDisplayName} (Lv.{_encounter.EnemyLevel})  —  Vivos: {alive}/{_standardEnemies.Count}";
                _alertBannerText.transform.parent.gameObject.SetActive(false);
            }
        }

        private void SetStatusLog(string msg)
        {
            if (_statusLogText != null) _statusLogText.text = msg;
        }

        private static Text MakeBanner(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Font font, int fontSize, Color textCol, Color bgCol)
        {
            var bar = new GameObject(name);
            bar.transform.SetParent(parent, false);
            var rt = bar.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            bar.AddComponent<Image>().color = bgCol;

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(bar.transform, false);
            var trt = txtGo.AddComponent<RectTransform>();
            trt.sizeDelta = size;
            var t = txtGo.AddComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = textCol;
            return t;
        }
    }
}
