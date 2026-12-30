using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Dream;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.SquadBattle;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Monsters
{
    /// <summary>
    /// Diretor global do Monstro Jackpot (Coletor Dourado):
    /// - Inicializa automaticamente em runtime e monitora as cenas carregadas;
    /// - Garante que o Jackpot NUNCA apareça em Batalha de Esquadrões / Terra Nova nem na Nave (ponte, hangar, voo espacial);
    /// - Em mapas jogáveis permitidos, rola surgimento aleatório raro (ver <see cref="JackpotGoblinRules"/>),
    ///   escolhendo um ponto válido no chão, alcançável e fora de paredes, com nível baseado no setor (+3).
    /// </summary>
    public sealed class JackpotGoblinSceneDirector : MonoBehaviour
    {
        private const float KharDunSectorSampleRadiusMeters = 36f;
        private const float PlanetSectorSampleRadiusMeters = 40f;
        private const string VaelMoraControllerTypeName = "PlanetDiscover.Presentation.VaelMora.VaelMoraSceneRuntimeController";
        private const string VaelMoraHudTypeName = "PlanetDiscover.Presentation.VaelMora.VaelMoraHud";

        private static JackpotGoblinSceneDirector _instance;
        private static float _lastGlobalSpawnUnscaledTime = -9999f;

        private static Type _cachedWorldEnemyType;
        private static FieldInfo _cachedWorldEnemyLevelField;
        private static FieldInfo _cachedWorldEnemyIsJackpotField;

        private static Type _cachedVaelControllerType;
        private static PropertyInfo _cachedVaelHeroProp;
        private static PropertyInfo _cachedVaelHeroLevelProp;
        private static FieldInfo _cachedVaelSurfaceMobsField;
        private static Type _cachedVaelMobType;
        private static FieldInfo _cachedVaelMobAliveField;
        private static FieldInfo _cachedVaelMobTransformField;
        private static FieldInfo _cachedVaelMobDefField;
        private static MethodInfo _cachedVaelEffectiveMobLevelMethod;
        private static Type _cachedVaelHudType;
        private static MethodInfo _cachedVaelHudToastMethod;

        private float _sceneElapsed;
        private float _checkTimer;
        private string _lastActiveSceneName = string.Empty;
        private bool _eligibilityCacheValid;
        private string _cachedEligibilitySceneName = string.Empty;
        private bool _cachedSceneEligible;
        private System.Random _rng;
        private JackpotGoblinRuntimeActor _pendingKharDunRegistration;
        private KharDunSceneRuntimeController _cachedKharDun;
        private float _kharDunLookupCooldown;

        private readonly List<int> _nearbyLevelsScratch = new List<int>(24);
        private readonly List<KharDunWorldCombatController.SfxEnemyView> _kdEnemiesScratch =
            new List<KharDunWorldCombatController.SfxEnemyView>(24);
        private readonly List<IWorldCombatTarget> _combatTargetsScratch = new List<IWorldCombatTarget>(24);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _lastGlobalSpawnUnscaledTime = -9999f;
            _cachedWorldEnemyType = null;
            _cachedWorldEnemyLevelField = null;
            _cachedWorldEnemyIsJackpotField = null;
            _cachedVaelControllerType = null;
            _cachedVaelHeroProp = null;
            _cachedVaelHeroLevelProp = null;
            _cachedVaelSurfaceMobsField = null;
            _cachedVaelMobType = null;
            _cachedVaelMobAliveField = null;
            _cachedVaelMobTransformField = null;
            _cachedVaelMobDefField = null;
            _cachedVaelEffectiveMobLevelMethod = null;
            _cachedVaelHudType = null;
            _cachedVaelHudToastMethod = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        public static JackpotGoblinSceneDirector EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("JackpotGoblinSceneDirector");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<JackpotGoblinSceneDirector>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            _rng = new System.Random(unchecked(System.Environment.TickCount ^ 0x5A17C3));
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) _instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _eligibilityCacheValid = false;
            string loadedName = scene.IsValid() ? (scene.name ?? string.Empty) : string.Empty;
            if (mode == LoadSceneMode.Single || !string.Equals(loadedName, _lastActiveSceneName, StringComparison.Ordinal))
            {
                _sceneElapsed = 0f;
                _checkTimer = 0f;
                _pendingKharDunRegistration = null;
                _cachedKharDun = null;
                _kharDunLookupCooldown = 0f;
                _lastActiveSceneName = loadedName;
            }
        }

        private KharDunSceneRuntimeController ResolveCachedKharDun(Scene scene)
        {
            if (!scene.IsValid() || scene.name == null
                || !scene.name.StartsWith("Scene_KharDun_", StringComparison.OrdinalIgnoreCase))
            {
                _cachedKharDun = null;
                return null;
            }
            if (_cachedKharDun != null && _cachedKharDun.gameObject.scene != scene)
                _cachedKharDun = null;
            if (_cachedKharDun == null)
            {
                _kharDunLookupCooldown -= Time.unscaledDeltaTime;
                if (_kharDunLookupCooldown <= 0f)
                {
                    _kharDunLookupCooldown = 0.5f;
                    _cachedKharDun = FindFirstObjectByType<KharDunSceneRuntimeController>();
                }
            }
            return _cachedKharDun;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;

            string sceneName = scene.name ?? string.Empty;
            if (!string.Equals(sceneName, _lastActiveSceneName, StringComparison.Ordinal))
            {
                _lastActiveSceneName = sceneName;
                _sceneElapsed = 0f;
                _checkTimer = 0f;
                _pendingKharDunRegistration = null;
                _cachedKharDun = null;
                _kharDunLookupCooldown = 0f;
                _eligibilityCacheValid = false;
            }

            if (!IsSceneEligibleCached(scene)) return;

            EnsurePendingKharDunRegistration(scene);

            if (JackpotGoblinRuntimeActor.ShouldPauseJackpotWorld(ResolveCachedKharDun(scene)))
                return;

            float dt = Time.deltaTime;
            _sceneElapsed += dt;
            if (_sceneElapsed < JackpotGoblinRules.InitialGraceAfterSceneLoadSeconds) return;

            _checkTimer += dt;
            if (_checkTimer < JackpotGoblinRules.SpawnCheckIntervalSeconds) return;
            _checkTimer = 0f;

            // Re-verifica ao vivo somente no tick de sorteio (evita FindFirstObjectByType por frame).
            if (!IsCurrentSceneEligible(scene)) return;

            float sinceLast = Time.unscaledTime - _lastGlobalSpawnUnscaledTime;
            bool alreadyActive = JackpotGoblinRuntimeActor.ActiveInScene(scene) != null;
            bool uiBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            if (!JackpotGoblinRules.CanAttemptRandomSpawn(sinceLast, alreadyActive, uiBlocked))
                return;

            if (!JackpotGoblinRules.RollSpawnChance(_rng.NextDouble()))
                return;

            TrySpawnInActiveScene(scene);
        }

        private bool IsSceneEligibleCached(Scene scene)
        {
            if (!scene.IsValid()) return false;
            if (SquadBattleController.Active != null) return false;
            string sceneName = scene.name ?? string.Empty;
            if (_eligibilityCacheValid && string.Equals(_cachedEligibilitySceneName, sceneName, StringComparison.Ordinal))
                return _cachedSceneEligible;
            return IsCurrentSceneEligible(scene);
        }

        private void EnsurePendingKharDunRegistration(Scene scene)
        {
            if (_pendingKharDunRegistration == null) return;
            if (!_pendingKharDunRegistration.IsTargetable
                || _pendingKharDunRegistration.gameObject.scene != scene
                || !scene.name.StartsWith("Scene_KharDun_", StringComparison.OrdinalIgnoreCase))
            {
                _pendingKharDunRegistration = null;
                return;
            }
            var kdCombat = FindFirstObjectByType<KharDunWorldCombatController>();
            if (kdCombat != null)
            {
                kdCombat.RegisterJackpotGoblinActor(_pendingKharDunRegistration);
                _pendingKharDunRegistration = null;
            }
        }

        public bool IsCurrentSceneEligible(Scene scene)
        {
            string sceneName = scene.IsValid() ? (scene.name ?? string.Empty) : string.Empty;
            if (SquadBattleController.Active != null)
                return JackpotGoblinRules.IsSceneAllowed(sceneName, true, false, false);

            bool isTerraNova = FindFirstObjectByType<TerraNovaBaseWorldController>() != null;
            bool isSpace = FindFirstObjectByType<SpaceFlightWorld3DController>() != null;
            bool eligible = JackpotGoblinRules.IsSceneAllowed(sceneName, false, isTerraNova, isSpace);
            _eligibilityCacheValid = true;
            _cachedEligibilitySceneName = sceneName;
            _cachedSceneEligible = eligible;
            return eligible;
        }

        public JackpotGoblinRuntimeActor TrySpawnInActiveScene(Scene scene)
        {
            if (!IsCurrentSceneEligible(scene)) return null;

            var existing = JackpotGoblinRuntimeActor.ActiveInScene(scene);
            if (existing != null && existing.Alive) return existing;

            ResolveSceneContext(
                scene,
                out Transform hero,
                out int mapLevel,
                out Func<Vector3, float, float> groundSampler,
                out Func<Vector3, bool> walkableCheck,
                out Func<Vector3, Vector3, bool> navCanMove,
                out Func<Vector3, Vector3, bool> pathReachableCheck,
                out Func<Vector3, bool> forbiddenZoneCheck,
                out Transform[] allyTransforms,
                out Action<string, float> toastCb,
                out bool isEnglish);

            if (hero == null) return null;

            if (!TryFindValidGroundSpawnPoint(hero, groundSampler, walkableCheck, navCanMove, pathReachableCheck, forbiddenZoneCheck, out Vector3 spawnPos))
                return null;

            var actor = JackpotGoblinRuntimeActor.SpawnInScene(
                scene,
                spawnPos,
                hero,
                mapLevel,
                groundSampler,
                walkableCheck,
                toastCb,
                isEnglish,
                navCanMove,
                forbiddenZoneCheck,
                allyTransforms);

            if (actor != null && actor != existing)
            {
                _lastGlobalSpawnUnscaledTime = Time.unscaledTime;

                // Se estivermos em Khar-Dûn, registra imediatamente no KharDunWorldCombatController para alvo/skills/parceiro
                if (scene.name.StartsWith("Scene_KharDun_", StringComparison.OrdinalIgnoreCase))
                {
                    _pendingKharDunRegistration = actor;
                    EnsurePendingKharDunRegistration(scene);
                }
            }

            return actor;
        }

        private bool TryFindValidGroundSpawnPoint(
            Transform hero,
            Func<Vector3, float, float> groundSampler,
            Func<Vector3, bool> walkableCheck,
            Func<Vector3, Vector3, bool> navCanMove,
            Func<Vector3, Vector3, bool> pathReachableCheck,
            Func<Vector3, bool> forbiddenZoneCheck,
            out Vector3 found)
        {
            found = Vector3.zero;
            Vector3 heroPos = hero.position;
            float r = JackpotGoblinRules.CollisionRadiusMeters;
            float h = JackpotGoblinRules.TargetHeightMeters;
            float step = JackpotGoblinRules.MaxStepUpMeters;

            for (int attempt = 0; attempt < 36; attempt++)
            {
                float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                float dist = 9.0f + (float)(_rng.NextDouble() * 8.0f);
                Vector3 cand = new Vector3(
                    heroPos.x + Mathf.Cos(angle) * dist,
                    heroPos.y,
                    heroPos.z + Mathf.Sin(angle) * dist);

                if (forbiddenZoneCheck != null && forbiddenZoneCheck(cand)) continue;
                if (walkableCheck != null && !walkableCheck(cand)) continue;
                float gy = groundSampler != null ? groundSampler(cand, heroPos.y) : heroPos.y;
                if (Mathf.Abs(gy - heroPos.y) > 4.0f) continue;
                cand.y = gy;

                if (CharacterCollisionSweep.IsBlockedAt(cand, gy, r, h, step, hero))
                    continue;

                // Garante que existe caminho andável REAL do herói até o Coletor Dourado (nunca nasce em ilhas isoladas/atrás de abismo!)
                if (pathReachableCheck != null && !pathReachableCheck(heroPos, cand))
                    continue;

                // Garante também que o ponto 2,6 m atrás (onde o portal abre) e o salto inteiro estejam livres de paredes/pedras
                Vector3 toHero = heroPos - cand;
                toHero.y = 0f;
                if (toHero.sqrMagnitude > 0.01f)
                {
                    toHero.Normalize();
                    Vector3 portalBack = cand - toHero * 2.6f;
                    float py = groundSampler != null ? groundSampler(portalBack, gy) : gy;
                    portalBack.y = py;
                    if (forbiddenZoneCheck != null && forbiddenZoneCheck(portalBack)) continue;
                    if (Mathf.Abs(py - gy) > 1.8f) continue;
                    if (walkableCheck != null && !walkableCheck(portalBack)) continue;
                    if (navCanMove != null && !navCanMove(portalBack, cand)) continue;
                    if (CharacterCollisionSweep.IsBlockedAt(portalBack, py, r, h, step, hero)) continue;
                    if (!CharacterCollisionSweep.TrySweep(portalBack, cand, Mathf.Min(py, gy), out _, r, h, step, CharacterCollisionSweep.DefaultSkinMeters, hero))
                        continue;
                }

                found = cand;
                return true;
            }
            return false;
        }

        private static WalkGridNavGraph ResolveWalkGridNav(MonoBehaviour controller)
        {
            if (controller == null) return null;
            var prop = controller.GetType().GetProperty("Nav", BindingFlags.Public | BindingFlags.Instance)
                ?? controller.GetType().GetProperty("NavGraph", BindingFlags.Public | BindingFlags.Instance);
            return prop != null ? prop.GetValue(controller) as WalkGridNavGraph : null;
        }

        private static void BuildNavReachabilityChecks(
            WalkGridNavGraph nav,
            out Func<Vector3, Vector3, bool> navCanMove,
            out Func<Vector3, Vector3, bool> pathReachableCheck)
        {
            navCanMove = null;
            pathReachableCheck = null;
            if (nav == null) return;
            navCanMove = (a, b) => nav.CanMoveWorld(a.x, a.z, b.x, b.z);
            pathReachableCheck = (a, b) =>
            {
                var path = new List<PlanetDiscover.Core.Navigation.NavPoint>(64);
                if (!nav.FindPathWorld(a.x, a.z, b.x, b.z, path, snapRadius: 2) || path.Count == 0)
                    return false;
                var last = path[path.Count - 1];
                float dx = last.X - b.x;
                float dz = last.Z - b.z;
                return (dx * dx + dz * dz) <= 2.2f * 2.2f;
            };
        }

        private void ResolveSceneContext(
            Scene scene,
            out Transform hero,
            out int mapLevel,
            out Func<Vector3, float, float> groundSampler,
            out Func<Vector3, bool> walkableCheck,
            out Func<Vector3, Vector3, bool> navCanMove,
            out Func<Vector3, Vector3, bool> pathReachableCheck,
            out Func<Vector3, bool> forbiddenZoneCheck,
            out Transform[] allyTransforms,
            out Action<string, float> toastCb,
            out bool isEnglish)
        {
            string sceneName = scene.IsValid() ? (scene.name ?? string.Empty) : string.Empty;
            hero = null;
            mapLevel = JackpotGoblinRules.ComputeGoblinLevelForSector(
                JackpotGoblinRules.ResolveSectorMonsterLevel(sceneName, null, 1));
            groundSampler = null;
            walkableCheck = null;
            navCanMove = null;
            pathReachableCheck = null;
            forbiddenZoneCheck = null;
            allyTransforms = null;
            toastCb = null;
            isEnglish = LocalizationCatalog.ActiveLanguage == GameLanguage.EN;
            _nearbyLevelsScratch.Clear();

            float r = JackpotGoblinRules.CollisionRadiusMeters;
            float h = JackpotGoblinRules.TargetHeightMeters;
            float step = JackpotGoblinRules.MaxStepUpMeters;

            // 1) Khar-Dûn (Cenários A, B, C)
            var kd = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (kd != null && kd.HeroTransform != null)
            {
                hero = kd.HeroTransform;
                Transform heroRef = hero;
                Transform partnerRef = kd.PartnerTransform;
                Transform extraAllyRef = kd.ExtraAllyTransform;
                if (partnerRef != null && extraAllyRef != null)
                    allyTransforms = new[] { partnerRef, extraAllyRef };
                else if (partnerRef != null)
                    allyTransforms = new[] { partnerRef };
                else if (extraAllyRef != null)
                    allyTransforms = new[] { extraAllyRef };
                var kdRef = kd;
                forbiddenZoneCheck = p =>
                {
                    var wc = kdRef != null ? kdRef.WorldCombat : null;
                    return wc != null && wc.SafeAreaEnabled
                        && SafeAreaRules.IsInside(p.x, p.z, wc.SafeAreaCenter.x, wc.SafeAreaCenter.z, wc.SafeAreaRadius);
                };
                CollectKharDunNearbyMonsterLevels(kd.WorldCombat, hero.position, _nearbyLevelsScratch);
                int heroLevel = ResolveHeroLevelFromSession(kd.Session, Mathf.Max(1, kd.MinEnemyLevel));
                int sectorLevel = JackpotGoblinRules.ResolveSectorMonsterLevel(sceneName, _nearbyLevelsScratch, heroLevel);
                mapLevel = JackpotGoblinRules.ComputeGoblinLevelForSector(sectorLevel);
                _nearbyLevelsScratch.Clear();
                isEnglish = LocalizationCatalog.ActiveLanguage == GameLanguage.EN;

                var nav = kd.NavGraph;
                if (nav != null)
                {
                    BuildNavReachabilityChecks(nav, out navCanMove, out pathReachableCheck);
                    walkableCheck = p =>
                    {
                        int gx = Mathf.FloorToInt((p.x - nav.OriginX) / nav.TileSize);
                        int gy = (nav.Height - 1) - Mathf.FloorToInt((p.z - nav.OriginZ) / nav.TileSize);
                        if (!nav.IsWalkable(gx, gy)) return false;
                        float cellY = nav.CellWorldY(gx, gy);
                        return !CharacterCollisionSweep.IsBlockedAt(p, cellY, r, h, step, heroRef, partnerRef);
                    };
                    groundSampler = (p, fb) =>
                    {
                        int gx = Mathf.FloorToInt((p.x - nav.OriginX) / nav.TileSize);
                        int gy = (nav.Height - 1) - Mathf.FloorToInt((p.z - nav.OriginZ) / nav.TileSize);
                        float baseY = nav.IsWalkable(gx, gy) ? nav.CellWorldY(gx, gy) : fb;
                        return HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(p.x, baseY, p.z), baseY, heroRef, partnerRef, step);
                    };
                }
                else
                {
                    groundSampler = (p, fb) => HeroRuntimeSpawnAndLocomotion.SampleGroundY(p, fb, heroRef, partnerRef, step);
                    walkableCheck = p => !CharacterCollisionSweep.IsBlockedAt(p, p.y, r, h, step, heroRef, partnerRef);
                }
                toastCb = (msg, dur) => kd.Toast(msg);
                return;
            }

            // 2) Planetas com IWorldCombatHost (Ferrum IX, Nó Zero, Miragem, Selva Vyr, Fenda, Eclipse, Mar de Névoa, Coração de ANU)
            var monos = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < monos.Length; i++)
            {
                if (monos[i] is IWorldCombatHost host && host.HeroTransform != null)
                {
                    hero = host.HeroTransform;
                    Transform heroRef = hero;
                    CollectHostNearbyMonsterLevels(host, hero.position, _nearbyLevelsScratch);
                    int heroLevel = host.HeroUnit != null ? Mathf.Max(1, host.HeroUnit.Level) : 1;
                    int sectorLevel = JackpotGoblinRules.ResolveSectorMonsterLevel(sceneName, _nearbyLevelsScratch, heroLevel);
                    mapLevel = JackpotGoblinRules.ComputeGoblinLevelForSector(sectorLevel);
                    _nearbyLevelsScratch.Clear();
                    isEnglish = host.IsEnglish;
                    var hostNav = ResolveWalkGridNav(monos[i]);
                    BuildNavReachabilityChecks(hostNav, out navCanMove, out pathReachableCheck);
                    walkableCheck = p =>
                    {
                        float y = host.SampleGroundY(p, out bool w);
                        if (!w) return false;
                        return !CharacterCollisionSweep.IsBlockedAt(p, y, r, h, step, heroRef);
                    };
                    groundSampler = (p, fb) =>
                    {
                        float y = host.SampleGroundY(p, out bool w);
                        return w ? y : fb;
                    };
                    toastCb = (msg, dur) => host.ShowCombatToast(msg, dur);
                    return;
                }
            }

            // 3) Vael-Mora (via reflexão para evitar ciclo com asmdef PlanetDiscover.VaelMora), DreamWorld ou fallback
            if (TryResolveVaelMoraContext(monos, sceneName, out hero, out mapLevel, out toastCb))
            {
                isEnglish = LocalizationCatalog.ActiveLanguage == GameLanguage.EN;
                for (int i = 0; i < monos.Length; i++)
                {
                    var m = monos[i];
                    if (m != null && string.Equals(m.GetType().FullName, VaelMoraControllerTypeName, StringComparison.Ordinal))
                    {
                        BuildNavReachabilityChecks(ResolveWalkGridNav(m), out navCanMove, out pathReachableCheck);
                        break;
                    }
                }
            }
            else
            {
                var dream = FindFirstObjectByType<DreamWorldSceneRuntimeController>();
                if (dream != null && dream.Hero != null)
                {
                    hero = dream.Hero;
                    var session = DreamWorldDirector.Session ?? KharDunSceneRuntimeController.SharedPhase1Session;
                    int heroLevel = ResolveHeroLevelFromSession(session, 1);
                    int sectorLevel = JackpotGoblinRules.ResolveSectorMonsterLevel(sceneName, _nearbyLevelsScratch, heroLevel);
                    mapLevel = JackpotGoblinRules.ComputeGoblinLevelForSector(sectorLevel);
                    BuildNavReachabilityChecks(dream.Nav, out navCanMove, out pathReachableCheck);
                    var dreamHud = FindFirstObjectByType<DreamHud>();
                    if (dreamHud != null) toastCb = (msg, dur) => dreamHud.Toast(msg, dur);
                    isEnglish = LocalizationCatalog.ActiveLanguage == GameLanguage.EN;
                }
                else
                {
                    var anim = FindFirstObjectByType<HeroAnimationController>();
                    if (anim != null)
                    {
                        hero = anim.transform;
                        var session = KharDunSceneRuntimeController.SharedPhase1Session ?? DreamWorldDirector.Session;
                        int heroLevel = ResolveHeroLevelFromSession(session, 1);
                        int sectorLevel = JackpotGoblinRules.ResolveSectorMonsterLevel(sceneName, _nearbyLevelsScratch, heroLevel);
                        mapLevel = JackpotGoblinRules.ComputeGoblinLevelForSector(sectorLevel);
                        isEnglish = LocalizationCatalog.ActiveLanguage == GameLanguage.EN;
                    }
                }
            }

            _nearbyLevelsScratch.Clear();
            if (hero != null)
            {
                Transform heroRef = hero;
                groundSampler = (p, fb) => RaycastGround(p, fb);
                walkableCheck = p =>
                {
                    if (!Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        return false;
                    if (!SolidWorldPropColliders.IsWalkableGroundCollider(hit.collider) && hit.normal.y < CharacterCollisionSweep.MinWalkableNormalY)
                        return false;
                    return !CharacterCollisionSweep.IsBlockedAt(p, hit.point.y, r, h, step, heroRef);
                };
            }
        }

        private void CollectKharDunNearbyMonsterLevels(KharDunWorldCombatController kdCombat, Vector3 heroPos, List<int> output)
        {
            output.Clear();
            if (kdCombat == null) return;

            _kdEnemiesScratch.Clear();
            kdCombat.SfxCollectEnemies(_kdEnemiesScratch);
            float maxDistSq = KharDunSectorSampleRadiusMeters * KharDunSectorSampleRadiusMeters;
            for (int i = 0; i < _kdEnemiesScratch.Count; i++)
            {
                var view = _kdEnemiesScratch[i];
                if (view.Key == null || view.T == null) continue;
                if (view.Hp <= 0
                    || view.State == KharDunWorldCombatController.SfxEnemyState.Dying
                    || view.State == KharDunWorldCombatController.SfxEnemyState.Dead)
                    continue;
                if (string.Equals(view.SpeciesId, JackpotGoblinRules.SpeciesId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if ((view.T.position - heroPos).sqrMagnitude > maxDistSq)
                    continue;

                EnsureWorldEnemyFields(view.Key.GetType());
                if (_cachedWorldEnemyIsJackpotField != null
                    && _cachedWorldEnemyIsJackpotField.GetValue(view.Key) is bool isJackpot
                    && isJackpot)
                    continue;
                if (_cachedWorldEnemyLevelField != null
                    && _cachedWorldEnemyLevelField.GetValue(view.Key) is int lv
                    && lv > 0)
                    output.Add(lv);
            }
            _kdEnemiesScratch.Clear();
        }

        private static void EnsureWorldEnemyFields(Type enemyType)
        {
            if (enemyType == null || _cachedWorldEnemyType == enemyType) return;
            _cachedWorldEnemyType = enemyType;
            _cachedWorldEnemyLevelField = enemyType.GetField("Level", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _cachedWorldEnemyIsJackpotField = enemyType.GetField("IsJackpotGoblin", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        }

        private void CollectHostNearbyMonsterLevels(IWorldCombatHost host, Vector3 heroPos, List<int> output)
        {
            output.Clear();
            _combatTargetsScratch.Clear();
            host.CollectAliveCombatTargets(_combatTargetsScratch);
            float maxDistSq = PlanetSectorSampleRadiusMeters * PlanetSectorSampleRadiusMeters;
            for (int i = 0; i < _combatTargetsScratch.Count; i++)
            {
                var t = _combatTargetsScratch[i];
                if (t == null || !t.Alive || t.Transform == null) continue;
                if (string.Equals(t.SpeciesId, JackpotGoblinRules.SpeciesId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (t.Level <= 0) continue;
                if ((t.WorldPosition - heroPos).sqrMagnitude > maxDistSq)
                    continue;
                output.Add(t.Level);
            }
            _combatTargetsScratch.Clear();
        }

        private bool TryResolveVaelMoraContext(
            MonoBehaviour[] monos,
            string sceneName,
            out Transform hero,
            out int mapLevel,
            out Action<string, float> toastCb)
        {
            hero = null;
            mapLevel = 1;
            toastCb = null;
            if (monos == null) return false;

            MonoBehaviour vm = null;
            MonoBehaviour vmHud = null;
            for (int i = 0; i < monos.Length; i++)
            {
                var m = monos[i];
                if (m == null) continue;
                string fullName = m.GetType().FullName;
                if (vm == null && string.Equals(fullName, VaelMoraControllerTypeName, StringComparison.Ordinal))
                    vm = m;
                else if (vmHud == null && string.Equals(fullName, VaelMoraHudTypeName, StringComparison.Ordinal))
                    vmHud = m;
            }
            if (vm == null) return false;

            Type vmType = vm.GetType();
            if (_cachedVaelControllerType != vmType)
            {
                _cachedVaelControllerType = vmType;
                _cachedVaelHeroProp = vmType.GetProperty("Hero", BindingFlags.Public | BindingFlags.Instance);
                _cachedVaelHeroLevelProp = vmType.GetProperty("HeroLevel", BindingFlags.Public | BindingFlags.Instance);
                _cachedVaelSurfaceMobsField = vmType.GetField("SurfaceMobs", BindingFlags.Public | BindingFlags.Instance);
                _cachedVaelMobType = null;
                _cachedVaelMobAliveField = null;
                _cachedVaelMobTransformField = null;
                _cachedVaelMobDefField = null;
                _cachedVaelEffectiveMobLevelMethod = null;
            }

            hero = _cachedVaelHeroProp != null ? _cachedVaelHeroProp.GetValue(vm) as Transform : null;
            if (hero == null) return false;

            Vector3 heroPos = hero.position;
            _nearbyLevelsScratch.Clear();
            if (_cachedVaelSurfaceMobsField != null && _cachedVaelSurfaceMobsField.GetValue(vm) is IList mobs)
            {
                float maxDistSq = PlanetSectorSampleRadiusMeters * PlanetSectorSampleRadiusMeters;
                for (int i = 0; i < mobs.Count; i++)
                {
                    object mob = mobs[i];
                    if (mob == null) continue;
                    Type mobType = mob.GetType();
                    if (_cachedVaelMobType != mobType)
                    {
                        _cachedVaelMobType = mobType;
                        _cachedVaelMobAliveField = mobType.GetField("Alive", BindingFlags.Public | BindingFlags.Instance);
                        _cachedVaelMobTransformField = mobType.GetField("T", BindingFlags.Public | BindingFlags.Instance);
                        _cachedVaelMobDefField = mobType.GetField("Def", BindingFlags.Public | BindingFlags.Instance);
                        _cachedVaelEffectiveMobLevelMethod = vmType.GetMethod(
                            "EffectiveMobLevel",
                            BindingFlags.Public | BindingFlags.Instance,
                            null,
                            new[] { mobType },
                            null);
                    }

                    if (_cachedVaelMobAliveField == null
                        || !(_cachedVaelMobAliveField.GetValue(mob) is bool alive)
                        || !alive)
                        continue;
                    if (_cachedVaelMobDefField != null && _cachedVaelMobDefField.GetValue(mob) == null)
                        continue;
                    var mobTf = _cachedVaelMobTransformField != null ? _cachedVaelMobTransformField.GetValue(mob) as Transform : null;
                    if (mobTf == null || (mobTf.position - heroPos).sqrMagnitude > maxDistSq)
                        continue;
                    if (_cachedVaelEffectiveMobLevelMethod != null
                        && _cachedVaelEffectiveMobLevelMethod.Invoke(vm, new[] { mob }) is int lv
                        && lv > 0)
                        _nearbyLevelsScratch.Add(lv);
                }
            }

            int heroLevel = (_cachedVaelHeroLevelProp != null && _cachedVaelHeroLevelProp.GetValue(vm) is int hl)
                ? Mathf.Max(1, hl)
                : 1;
            int sectorLevel = JackpotGoblinRules.ResolveSectorMonsterLevel(sceneName, _nearbyLevelsScratch, heroLevel);
            mapLevel = JackpotGoblinRules.ComputeGoblinLevelForSector(sectorLevel);

            if (vmHud != null)
            {
                Type hudType = vmHud.GetType();
                if (_cachedVaelHudType != hudType)
                {
                    _cachedVaelHudType = hudType;
                    _cachedVaelHudToastMethod = hudType.GetMethod(
                        "Toast",
                        BindingFlags.Public | BindingFlags.Instance,
                        null,
                        new[] { typeof(string), typeof(float) },
                        null);
                }
                if (_cachedVaelHudToastMethod != null)
                {
                    MonoBehaviour hudRef = vmHud;
                    MethodInfo toastMethod = _cachedVaelHudToastMethod;
                    toastCb = (msg, dur) =>
                    {
                        if (hudRef != null)
                            toastMethod.Invoke(hudRef, new object[] { msg, dur });
                    };
                }
            }

            return true;
        }

        private static int ResolveHeroLevelFromSession(GameSession session, int fallbackLevel)
        {
            if (session?.PlayerSquad != null && session.PlayerSquad.Count > 0 && session.PlayerSquad[0] != null)
                return Mathf.Max(1, session.PlayerSquad[0].Level);
            return Mathf.Max(1, fallbackLevel);
        }

        private static float RaycastGround(Vector3 p, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(p.x, fallbackY + 6f, p.z), Vector3.down, out RaycastHit hit, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return fallbackY;
        }
    }
}
