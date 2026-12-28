using System;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.SquadBattle;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Monsters
{
    /// <summary>
    /// Diretor global do Monstro Jackpot (Coletor Dourado):
    /// - Inicializa automaticamente em runtime e monitora as cenas carregadas;
    /// - Garante que o Jackpot NUNCA apareça em Batalha de Esquadrões / Terra Nova nem na Nave (ponte, hangar, voo espacial);
    /// - Em mapas jogáveis permitidos, rola surgimento aleatório (chance baixa + intervalo mínimo de 3 minutos),
    ///   escolhendo um ponto válido no chão, alcançável e fora de paredes.
    /// </summary>
    public sealed class JackpotGoblinSceneDirector : MonoBehaviour
    {
        private static JackpotGoblinSceneDirector _instance;
        private static float _lastGlobalSpawnUnscaledTime = -9999f;

        private float _sceneElapsed;
        private float _checkTimer;
        private System.Random _rng;
        private JackpotGoblinRuntimeActor _pendingKharDunRegistration;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _lastGlobalSpawnUnscaledTime = -9999f;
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
            _sceneElapsed = 0f;
            _checkTimer = 0f;
            _pendingKharDunRegistration = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;

            if (!IsCurrentSceneEligible(scene)) return;

            EnsurePendingKharDunRegistration(scene);

            float dt = Time.deltaTime;
            _sceneElapsed += dt;
            if (_sceneElapsed < JackpotGoblinRules.InitialGraceAfterSceneLoadSeconds) return;

            _checkTimer += dt;
            if (_checkTimer < JackpotGoblinRules.SpawnCheckIntervalSeconds) return;
            _checkTimer = 0f;

            float sinceLast = Time.unscaledTime - _lastGlobalSpawnUnscaledTime;
            bool alreadyActive = JackpotGoblinRuntimeActor.ActiveInScene(scene) != null;
            bool uiBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            if (!JackpotGoblinRules.CanAttemptRandomSpawn(sinceLast, alreadyActive, uiBlocked))
                return;

            if (!JackpotGoblinRules.RollSpawnChance(_rng.NextDouble()))
                return;

            TrySpawnInActiveScene(scene);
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
            bool isSquad = SquadBattleController.Active != null;
            bool isTerraNova = FindFirstObjectByType<TerraNovaBaseWorldController>() != null;
            bool isSpace = FindFirstObjectByType<SpaceFlightWorld3DController>() != null;
            return JackpotGoblinRules.IsSceneAllowed(scene.name, isSquad, isTerraNova, isSpace);
        }

        public JackpotGoblinRuntimeActor TrySpawnInActiveScene(Scene scene)
        {
            if (!IsCurrentSceneEligible(scene)) return null;

            ResolveSceneContext(
                out Transform hero,
                out int mapLevel,
                out Func<Vector3, float, float> groundSampler,
                out Func<Vector3, bool> walkableCheck,
                out Func<Vector3, Vector3, bool> navCanMove,
                out Func<Vector3, Vector3, bool> pathReachableCheck,
                out Action<string, float> toastCb,
                out bool isEnglish);

            if (hero == null) return null;

            if (!TryFindValidGroundSpawnPoint(hero, groundSampler, walkableCheck, navCanMove, pathReachableCheck, out Vector3 spawnPos))
                return null;

            _lastGlobalSpawnUnscaledTime = Time.unscaledTime;
            var actor = JackpotGoblinRuntimeActor.SpawnInScene(
                scene,
                spawnPos,
                hero,
                mapLevel,
                groundSampler,
                walkableCheck,
                toastCb,
                isEnglish,
                navCanMove);

            // Se estivermos em Khar-Dûn, registra imediatamente no KharDunWorldCombatController para alvo/skills/parceiro
            if (actor != null && scene.name.StartsWith("Scene_KharDun_", StringComparison.OrdinalIgnoreCase))
            {
                _pendingKharDunRegistration = actor;
                EnsurePendingKharDunRegistration(scene);
            }

            return actor;
        }

        private bool TryFindValidGroundSpawnPoint(
            Transform hero,
            Func<Vector3, float, float> groundSampler,
            Func<Vector3, bool> walkableCheck,
            Func<Vector3, Vector3, bool> navCanMove,
            Func<Vector3, Vector3, bool> pathReachableCheck,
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

        private void ResolveSceneContext(
            out Transform hero,
            out int mapLevel,
            out Func<Vector3, float, float> groundSampler,
            out Func<Vector3, bool> walkableCheck,
            out Func<Vector3, Vector3, bool> navCanMove,
            out Func<Vector3, Vector3, bool> pathReachableCheck,
            out Action<string, float> toastCb,
            out bool isEnglish)
        {
            hero = null;
            mapLevel = 3;
            groundSampler = null;
            walkableCheck = null;
            navCanMove = null;
            pathReachableCheck = null;
            toastCb = null;
            isEnglish = false;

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
                mapLevel = Mathf.Max(1, kd.MinEnemyLevel + 1);
                var nav = kd.NavGraph;
                if (nav != null)
                {
                    navCanMove = (a, b) => nav.CanMoveWorld(a.x, a.z, b.x, b.z);
                    pathReachableCheck = (a, b) =>
                    {
                        var path = new System.Collections.Generic.List<PlanetDiscover.Core.Navigation.NavPoint>(64);
                        if (!nav.FindPathWorld(a.x, a.z, b.x, b.z, path, snapRadius: 2) || path.Count == 0)
                            return false;
                        var last = path[path.Count - 1];
                        float dx = last.X - b.x;
                        float dz = last.Z - b.z;
                        return (dx * dx + dz * dz) <= 2.2f * 2.2f;
                    };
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

            // 2) Planetas com IWorldCombatHost (Selva Vyr, Ferrum IX, Nó Zero, Miragem de Vidro)
            var monos = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < monos.Length; i++)
            {
                if (monos[i] is IWorldCombatHost host && host.HeroTransform != null)
                {
                    hero = host.HeroTransform;
                    Transform heroRef = hero;
                    mapLevel = host.HeroUnit != null ? Mathf.Max(1, host.HeroUnit.Level) : 12;
                    isEnglish = host.IsEnglish;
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

            // 3) Fallback genérico (Vael Mora, DreamWorld, ou futuros mapas jogáveis)
            var anim = FindFirstObjectByType<HeroAnimationController>();
            if (anim != null)
            {
                hero = anim.transform;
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

        private static float RaycastGround(Vector3 p, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(p.x, fallbackY + 6f, p.z), Vector3.down, out RaycastHit hit, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return fallbackY;
        }
    }
}
