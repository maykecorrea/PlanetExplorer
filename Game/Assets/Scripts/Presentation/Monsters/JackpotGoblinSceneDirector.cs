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
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;

            if (!IsCurrentSceneEligible(scene)) return;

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
                out Action<string, float> toastCb,
                out bool isEnglish);

            if (hero == null) return null;

            if (!TryFindValidGroundSpawnPoint(hero.position, groundSampler, walkableCheck, out Vector3 spawnPos))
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
                isEnglish);

            // Se estivermos em Khar-Dûn, registra imediatamente no KharDunWorldCombatController para alvo/skills/parceiro
            if (actor != null)
            {
                var kdCombat = FindFirstObjectByType<KharDunWorldCombatController>();
                if (kdCombat != null)
                    kdCombat.RegisterJackpotGoblinActor(actor);
            }

            return actor;
        }

        private bool TryFindValidGroundSpawnPoint(
            Vector3 heroPos,
            Func<Vector3, float, float> groundSampler,
            Func<Vector3, bool> walkableCheck,
            out Vector3 found)
        {
            found = Vector3.zero;
            for (int attempt = 0; attempt < 28; attempt++)
            {
                float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                float dist = 10.5f + (float)(_rng.NextDouble() * 7.5f);
                Vector3 cand = new Vector3(
                    heroPos.x + Mathf.Cos(angle) * dist,
                    heroPos.y,
                    heroPos.z + Mathf.Sin(angle) * dist);

                if (walkableCheck != null && !walkableCheck(cand)) continue;
                // Garante também que o ponto 2,6 m atrás (onde o portal abre) e o entorno sejam andáveis
                Vector3 toHero = (heroPos - cand); toHero.y = 0f;
                if (toHero.sqrMagnitude > 0.01f)
                {
                    toHero.Normalize();
                    Vector3 portalBack = cand - toHero * 2.4f;
                    if (walkableCheck != null && !walkableCheck(portalBack)) continue;
                }

                float gy = groundSampler != null ? groundSampler(cand, heroPos.y) : heroPos.y;
                if (Mathf.Abs(gy - heroPos.y) > 4.5f) continue;

                found = new Vector3(cand.x, gy, cand.z);
                return true;
            }
            return false;
        }

        private void ResolveSceneContext(
            out Transform hero,
            out int mapLevel,
            out Func<Vector3, float, float> groundSampler,
            out Func<Vector3, bool> walkableCheck,
            out Action<string, float> toastCb,
            out bool isEnglish)
        {
            hero = null;
            mapLevel = 3;
            groundSampler = null;
            walkableCheck = null;
            toastCb = null;
            isEnglish = false;

            // 1) Khar-Dûn (Cenários A, B, C)
            var kd = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (kd != null && kd.HeroTransform != null)
            {
                hero = kd.HeroTransform;
                mapLevel = Mathf.Max(1, kd.MinEnemyLevel + 1);
                var nav = kd.NavGraph;
                if (nav != null)
                {
                    walkableCheck = p =>
                    {
                        int gx = Mathf.FloorToInt((p.x - nav.OriginX) / nav.TileSize);
                        int gy = (nav.Height - 1) - Mathf.FloorToInt((p.z - nav.OriginZ) / nav.TileSize);
                        return nav.IsWalkable(gx, gy);
                    };
                    groundSampler = (p, fb) =>
                    {
                        int gx = Mathf.FloorToInt((p.x - nav.OriginX) / nav.TileSize);
                        int gy = (nav.Height - 1) - Mathf.FloorToInt((p.z - nav.OriginZ) / nav.TileSize);
                        if (nav.IsWalkable(gx, gy))
                            return nav.CellWorldY(gx, gy);
                        return RaycastGround(p, fb);
                    };
                }
                else
                {
                    groundSampler = RaycastGround;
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
                    mapLevel = host.HeroUnit != null ? Mathf.Max(1, host.HeroUnit.Level) : 12;
                    isEnglish = host.IsEnglish;
                    walkableCheck = p => { host.SampleGroundY(p, out bool w); return w; };
                    groundSampler = (p, fb) => { float y = host.SampleGroundY(p, out bool w); return w ? y : fb; };
                    toastCb = (msg, dur) => host.ShowCombatToast(msg, dur);
                    return;
                }
            }

            // 3) Fallback genérico (Vael Mora, DreamWorld, ou futuros mapas jogáveis)
            var anim = FindFirstObjectByType<HeroAnimationController>();
            if (anim != null)
            {
                hero = anim.transform;
                groundSampler = RaycastGround;
                walkableCheck = p => Physics.Raycast(p + Vector3.up * 6f, Vector3.down, 14f);
            }
        }

        private static float RaycastGround(Vector3 p, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(p.x, fallbackY + 6f, p.z), Vector3.down, out RaycastHit hit, 16f))
                return hit.point.y;
            return fallbackY;
        }
    }
}
