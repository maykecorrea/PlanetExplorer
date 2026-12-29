using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Liga os SFX (HOOKUP.md) SEM editar o código de combate: assina os eventos públicos do
    /// KharDunWorldCombatController (SkillCastStart/Impact, ProjectileSpawn/Hit, ChainJump, ChannelTick,
    /// StatusApplied, HeroDodge, HeroBlink, HeroStrikeImpact), o ActionEvent do HeroAnimationController
    /// (swing do combo) e lê por frame a foto de inimigos/Boss/herói/status do partial KharDunWorldCombatController.Sfx.
    /// UI/save/baú/banner chegam pelo SfxBus. Tudo toca pelo SfxMixer (variação ±5 %, vozes, cooldown, 3D/2D, categorias).
    /// Nasce sozinho no Play (RuntimeInitializeOnLoadMethod) e persiste entre cenas.
    /// </summary>
    public sealed class SfxEventRouter : MonoBehaviour
    {
        public static SfxEventRouter Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var mixer = SfxMixer.Ensure();
            if (mixer == null) return;
            mixer.gameObject.AddComponent<SfxEventRouter>();
        }

        // ---- tempos
        private const float UiScanSeconds = 1.0f;
        private const float UitkLateRescanSeconds = 3f;
        private const float SocketRescanSeconds = 5f; // sockets que nascem depois do 1º scan da cena
        private const float HearingRadius = 26f;       // passos/idle de inimigo só perto do herói
        private const float SkillImpactDedupSeconds = 0.35f;
        private const float ProjectileMaxSeconds = 4f;
        private const float TelegraphMaxSeconds = 2.5f;
        private const float ChannelSilenceSeconds = 0.9f;

        private SfxMixer _mx;
        private float _uiScan;
        private bool _sceneEventsHooked;
        private readonly SfxSceneBindRetry _bindRetry = new SfxSceneBindRetry();

        // ---- cena
        private KharDunSceneRuntimeController _scene;
        private KharDunWorldCombatController _combat;       // referência C# para desassinar mesmo após Destroy
        private HeroAnimationController _heroAnim;
        private MotherShipInteriorRuntimeController _mother;
        private bool _sceneBound;   // a cena some com Destroy: o "== null" da Unity não serve para saber se ainda há assinatura
        private bool _motherBound;
        private Transform _motherHero;
        private AudioSource _ambience;
        private sealed class SocketLoopEntry { public Transform T; public AudioSource Loop; public int SceneHandle; }
        private readonly List<SocketLoopEntry> _socketLoops = new List<SocketLoopEntry>();
        private readonly HashSet<int> _scannedSocketScenes = new HashSet<int>();
        private bool _socketScanPending;
        private float _socketRescanIn = SocketRescanSeconds;

        // ---- inimigos / Boss / herói
        private sealed class EnemyTrack
        {
            public int Hp;
            public KharDunWorldCombatController.SfxEnemyState State;
            public bool Tele;
            public Vector3 LastPos;
            public float StepDist;
            public float IdleTimer;
            public float HurtCd;
            public AudioSource Loop;
            public readonly StatusTrack Status = new StatusTrack();
            public int SeenFrame;
        }

        private sealed class StatusTrack
        {
            public readonly Dictionary<StatusEffectType, float> Tick = new Dictionary<StatusEffectType, float>();
            public readonly List<StatusEffectType> Gone = new List<StatusEffectType>();
            public readonly HashSet<StatusEffectType> Present = new HashSet<StatusEffectType>();
        }

        private readonly List<KharDunWorldCombatController.SfxEnemyView> _views = new List<KharDunWorldCombatController.SfxEnemyView>(32);
        private readonly Dictionary<object, EnemyTrack> _enemies = new Dictionary<object, EnemyTrack>();
        private readonly List<object> _staleKeys = new List<object>();

        private KharDunCrabBossController _boss;
        private CrabBossMoveKind _bossMove = CrabBossMoveKind.Idle;
        private float _bossStep;
        private bool _bossOrb;
        private bool _bossOrbBoom;
        private bool _bossEngaged;
        private bool _bossDead;
        private AudioSource _bossIdleLoop;
        private AudioSource _bossOrbLoop;
        private readonly StatusTrack _bossStatus = new StatusTrack();

        private int _heroHp = int.MinValue;
        private bool _heroDead;
        private Vector3 _heroLastPos;
        private float _heroStepDist;
        private float _heroHurtCd;
        private readonly StatusTrack _heroStatus = new StatusTrack();
        private readonly Dictionary<string, float> _cooldowns = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _cooldownMax = new Dictionary<string, float>();
        private readonly List<string> _cdKeys = new List<string>();

        // ---- skills
        private readonly Dictionary<string, float> _lastSkillImpact = new Dictionary<string, float>();
        private sealed class Carrier { public string Id; public Transform T; public Vector3 Vel; public float Expire; }
        private readonly List<Carrier> _carriers = new List<Carrier>();
        private sealed class TimedLoop { public string Id; public AudioSource Src; public float Expire; }
        private readonly List<TimedLoop> _telegraphs = new List<TimedLoop>();
        private sealed class PendingTelegraph { public float At; public string Id; public Vector3 Pos; }
        private readonly List<PendingTelegraph> _pendingTelegraphs = new List<PendingTelegraph>();
        private AudioSource _channelLoop;
        private float _channelLastTick;
        private sealed class Delayed { public float At; public string Ref; public Vector3 Pos; public float Vol; }
        private readonly List<Delayed> _delayed = new List<Delayed>();

        // ---- UI
        private readonly HashSet<UnityEngine.UIElements.VisualElement> _uitkRoots = new HashSet<UnityEngine.UIElements.VisualElement>();
        private object _lastHover;
        private float _bannerCd;
        private UnityEngine.UI.Selectable[] _selectables = new UnityEngine.UI.Selectable[64];
        private bool _uitkRescanPending = true;
        private PlanetSurfaceRenderer _surface;
        private float _uitkLateRescanAt = -1f;
        private readonly SfxClickGate _clickGate = new SfxClickGate();
        private float _lastImmuneAt = -10f;

        private static float Now => Time.unscaledTime;

        // ================================================================ ciclo de vida

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            var own = GetComponent<SfxMixer>();
            _mx = own != null ? own : SfxMixer.Ensure();
            SfxBus.PanelChanged += OnPanelChanged;
            SfxBus.Toast += OnToast;
            SfxBus.Saved += OnSaved;
            SfxBus.LootDrop += OnLootDrop;
            SfxBus.Pickup += OnPickup;
            SfxBus.Rest += OnRest;
            PlanetDiscover.Core.Items.EquipmentManager.ItemEquipped += OnItemEquipped;
            SfxBus.ChestOpened += OnChestOpened;
            SfxBus.CheckpointBanner += OnCheckpointBanner;
            SfxBus.Immune += OnImmune;
            SfxBus.CastStart += OnBusCastStart;
            HookSceneEvents();
            // AfterSceneLoad: a 1ª cena já está carregada, mas o Start dela (onde nasce o WorldCombat) ainda não rodou.
            // O Find fica para o 1º Update, depois de todos os Start; se falhar, retry 1×/s por até 10 s.
            _bindRetry.NoteSceneEvent(Now);
            _socketScanPending = true;
            NoteUitkRescan();
        }

        private void OnDestroy()
        {
            SfxBus.PanelChanged -= OnPanelChanged;
            SfxBus.Toast -= OnToast;
            SfxBus.Saved -= OnSaved;
            SfxBus.LootDrop -= OnLootDrop;
            SfxBus.Pickup -= OnPickup;
            SfxBus.Rest -= OnRest;
            PlanetDiscover.Core.Items.EquipmentManager.ItemEquipped -= OnItemEquipped;
            SfxBus.ChestOpened -= OnChestOpened;
            SfxBus.CheckpointBanner -= OnCheckpointBanner;
            SfxBus.Immune -= OnImmune;
            SfxBus.CastStart -= OnBusCastStart;
            UnhookSceneEvents();
            UnbindScene();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_mx == null) _mx = SfxMixer.Ensure();
            if (_mx == null) return;
            float dt = Time.deltaTime;

            CleanupDestroyedBindings();
            TickSceneBindRetry();
            _uiScan -= Time.unscaledDeltaTime;
            if (_uiScan <= 0f) { _uiScan = UiScanSeconds; ScanUi(); }
            if (_uitkRescanPending || (_uitkLateRescanAt > 0f && Now >= _uitkLateRescanAt))
            {
                if (_uitkRescanPending) _uitkLateRescanAt = Now + UitkLateRescanSeconds; // reabre a janela de 1 retry tardio
                else _uitkLateRescanAt = -1f;
                _uitkRescanPending = false;
                RegisterUitkRoots();
            }
            _bannerCd -= Time.unscaledDeltaTime;

            if (_scene != null && _combat != null)
            {
                if (_scene.HeroAnimator != _heroAnim) RebindHeroAnim(_scene.HeroAnimator);
                TickHero(dt);
                TickEnemies(dt);
                TickBoss(dt);
            }
            else if (_motherBound && _mother != null) TickMotherShipFootsteps();
            else if (_surface != null) TickWaterFootsteps();

            TickSocketCache(); // tira sockets destruídos antes do rescan comparar com o cache
            FlushPendingSocketScan();
            TickLateSocketRescan();

            TickCarriers(dt);
            TickTimedLoops();
            TickDelayed();
            TickPendingTelegraphs();
        }

        // ================================================================ cena

        private void HookSceneEvents()
        {
            if (_sceneEventsHooked) return;
            SceneManager.sceneLoaded += OnUnitySceneLoaded;
            SceneManager.activeSceneChanged += OnUnityActiveSceneChanged;
            SceneManager.sceneUnloaded += OnUnitySceneUnloaded;
            _sceneEventsHooked = true;
        }

        private void UnhookSceneEvents()
        {
            if (!_sceneEventsHooked) return;
            SceneManager.sceneLoaded -= OnUnitySceneLoaded;
            SceneManager.activeSceneChanged -= OnUnityActiveSceneChanged;
            SceneManager.sceneUnloaded -= OnUnitySceneUnloaded;
            _sceneEventsHooked = false;
        }

        /// <summary>
        /// sceneLoaded dispara DEPOIS dos Awake/OnEnable e ANTES dos Start. O WorldCombat só existe após
        /// KharDunSceneRuntimeController.Start → InitializeRuntime, por isso aqui só marcamos pendência.
        /// </summary>
        private void OnUnitySceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _bindRetry.NoteSceneEvent(Now);
            _socketScanPending = true; // um scan desta cena no próximo Update (depois dos Start)
            NoteUitkRescan();
        }

        private void OnUnityActiveSceneChanged(Scene previous, Scene current)
        {
            CleanupDestroyedBindings();
            _bindRetry.NoteSceneEvent(Now);
            _socketScanPending = true;
            NoteUitkRescan();
        }

        private void OnUnitySceneUnloaded(Scene scene)
        {
            CleanupDestroyedBindings();
            InvalidateSocketCache(scene);
        }

        /// <summary>Detecta Destroy/unload sem Find: a Unity torna a referência falsa-nula.</summary>
        private void CleanupDestroyedBindings()
        {
            if (_sceneBound && (_scene == null || _combat == null)) UnbindScene();
            if (_motherBound && _mother == null) { _motherBound = false; _motherHero = null; StopAmbience(); }
        }

        /// <summary>
        /// Find depois do evento de cena: se não ligou (Find vazio ou WorldCombat ainda nulo), não baixa a pendência;
        /// tenta de 1 em 1 s até 10 s após o evento. Um evento novo reabre a janela.
        /// </summary>
        private void TickSceneBindRetry()
        {
            if (!_bindRetry.ShouldTry(Now)) return;
            ScanScenes();
            if ((_scene != null && _combat != null) || _motherBound || _surface != null) _bindRetry.NoteBound();
            else _bindRetry.NoteMiss(Now);
        }

        private void ScanScenes()
        {
            CleanupDestroyedBindings();

            if (_scene == null)
            {
                var s = FindFirstObjectByType<KharDunSceneRuntimeController>();
                if (s != null && s.WorldCombat != null) BindScene(s);
            }
            if (_scene == null && _mother == null)
            {
                var m = FindFirstObjectByType<MotherShipInteriorRuntimeController>();
                if (m != null)
                {
                    _mother = m;
                    _motherBound = true;
                    StartAmbience("amb_mothership_loop");
                }
            }
            if (_surface == null && _scene == null && _mother == null)
                _surface = FindFirstObjectByType<PlanetSurfaceRenderer>(); // superfície do planeta: único lugar com água registrada
            SyncMotherHero();
        }

        /// <summary>
        /// Herói da Nave-Mãe = o ator do próprio MotherShipInteriorRuntimeController (HeroTransform, o mesmo dono do rig
        /// e do HeroAnimationController do herói). Nunca "o 1º HeroAnimationController da cena" (poderia ser NPC/inimigo).
        /// Relê a cada chamada porque o ator some e volta no respawn/troca de deck.
        /// </summary>
        private void SyncMotherHero()
        {
            var ht = _mother != null ? _mother.HeroTransform : null;
            if (ht == _motherHero) return;
            _motherHero = ht;
            if (ht != null) { _heroLastPos = ht.position; _heroStepDist = 0f; }
        }

        private void BindScene(KharDunSceneRuntimeController s)
        {
            UnbindScene();
            if (_motherBound) { _motherBound = false; _mother = null; _motherHero = null; }
            _scene = s;
            _combat = s.WorldCombat;
            _sceneBound = true;
            _combat.SkillCastStart += OnSkillCastStart;
            _combat.SkillImpact += OnSkillImpact;
            _combat.ProjectileSpawn += OnProjectileSpawn;
            _combat.ProjectileHit += OnProjectileHit;
            _combat.HeroDodge += OnHeroDodge;
            _combat.SkillChainJump += OnChainJump;
            _combat.SkillChannelTick += OnChannelTick;
            _combat.SkillStatusApplied += OnStatusApplied;
            _combat.HeroStrikeImpact += OnHeroStrikeImpact;
            _combat.HeroBlink += OnHeroBlink;
            RebindHeroAnim(s.HeroAnimator);

            _heroHp = int.MinValue;
            _heroDead = false;
            _heroStepDist = 0f;
            if (s.HeroTransform != null) _heroLastPos = s.HeroTransform.position;
            _enemies.Clear();
            ResetBoss();

            StartAmbience(s.SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso ? "amb_cavern_loop" : "amb_khardun_crater_loop");
            _socketScanPending = true; // Start da cena já rodou quando BindScene vem do Update
        }

        private void UnbindScene()
        {
            if (!ReferenceEquals(_combat, null))
            {
                _combat.SkillCastStart -= OnSkillCastStart;
                _combat.SkillImpact -= OnSkillImpact;
                _combat.ProjectileSpawn -= OnProjectileSpawn;
                _combat.ProjectileHit -= OnProjectileHit;
                _combat.HeroDodge -= OnHeroDodge;
                _combat.SkillChainJump -= OnChainJump;
                _combat.SkillChannelTick -= OnChannelTick;
                _combat.SkillStatusApplied -= OnStatusApplied;
                _combat.HeroStrikeImpact -= OnHeroStrikeImpact;
                _combat.HeroBlink -= OnHeroBlink;
            }
            RebindHeroAnim(null);
            _combat = null;
            _scene = null;
            _sceneBound = false;
            _enemies.Clear();
            ResetBoss();
            for (int i = 0; i < _carriers.Count; i++) if (_carriers[i].T != null) Destroy(_carriers[i].T.gameObject);
            _carriers.Clear();
            for (int i = 0; i < _telegraphs.Count; i++) _mx?.StopLoop(_telegraphs[i].Src);
            _telegraphs.Clear();
            if (_channelLoop != null) { _mx?.StopLoop(_channelLoop); _channelLoop = null; }
            _delayed.Clear();
            _pendingTelegraphs.Clear();
            ClearSocketCache();
            StopAmbience();
        }

        private void RebindHeroAnim(HeroAnimationController ha)
        {
            if (!ReferenceEquals(_heroAnim, null)) _heroAnim.ActionEvent -= OnHeroAction;
            _heroAnim = ha;
            if (ha != null) ha.ActionEvent += OnHeroAction;
        }

        private void StartAmbience(string name)
        {
            StopAmbience();
            // MysticAudioRuntimeService gerencia os 18 ambientes estereo sem costura de todas as 26 cenas
            // com crossfade e ducking automatico da BGM (evita camada dobrada em Khar-Dun/Nave-Mae).
            if (MysticAudioRuntimeService.Ensure() != null)
            {
                if (name == "amb_cavern_loop")
                    MysticAudioRuntimeService.Instance.ApplyEnvironment(PlanetDiscover.Core.Audio.MysticAcousticEnvironment.CavernCrystal);
                else if (name == "amb_khardun_crater_loop")
                    MysticAudioRuntimeService.Instance.ApplyEnvironment(PlanetDiscover.Core.Audio.MysticAcousticEnvironment.KharDunCrater);
                else if (name == "amb_mothership_loop")
                    MysticAudioRuntimeService.Instance.ApplyEnvironment(PlanetDiscover.Core.Audio.MysticAcousticEnvironment.SpaceDeep);
                return;
            }
            _ambience = _mx.StartLoop("world", name, null, Vector3.zero);
        }

        private void StopAmbience()
        {
            if (_ambience != null) _mx?.StopLoop(_ambience);
            _ambience = null;
        }

        /// <summary>
        /// Um scan por cena carregada (raízes daquela cena, depois cache). Sem as 3 varreduras globais de Transform.
        /// Sockets criados no Start já existem: este flush roda no Update, depois de todos os Start.
        /// </summary>
        private void FlushPendingSocketScan()
        {
            if (!_socketScanPending) return;
            _socketScanPending = false;
            if (_mx == null) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                ScanSocketsInScene(SceneManager.GetSceneAt(i), onlyNew: false);
        }

        /// <summary>A cada 5 s, só a cena ativa, pelas raízes: cria loop só para socket que ainda não está no cache.</summary>
        private void TickLateSocketRescan()
        {
            _socketRescanIn -= Time.unscaledDeltaTime;
            if (_socketRescanIn > 0f) return;
            _socketRescanIn = SocketRescanSeconds;
            if (_mx == null) return;
            ScanSocketsInScene(SceneManager.GetActiveScene(), onlyNew: true);
        }

        private void ScanSocketsInScene(Scene scene, bool onlyNew)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            if (!onlyNew && !_scannedSocketScenes.Add(scene.handle.LegacyHandle())) return; // 1º scan desta cena já feito
            _scannedSocketScenes.Add(scene.handle.LegacyHandle());
            var roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null) continue;
                var all = roots[r].GetComponentsInChildren<Transform>(false);
                for (int i = 0; i < all.Length; i++)
                {
                    var t = all[i];
                    if (t == null) continue;
                    string loop = SfxWorldSocketRules.LoopName(t.name);
                    if (loop == null) continue;
                    if (HasSocketLoop(t)) continue; // já no cache (rescan de 5 s ou 1º scan parcial)
                    var src = _mx.StartLoop("world", loop, t, t.position, 0.7f);
                    if (src != null) _socketLoops.Add(new SocketLoopEntry { T = t, Loop = src, SceneHandle = scene.handle.LegacyHandle() });
                }
            }
        }

        private bool HasSocketLoop(Transform t)
        {
            for (int i = 0; i < _socketLoops.Count; i++)
                if (_socketLoops[i].T == t) return true;
            return false;
        }

        /// <summary>Socket destruído (troca de cena ou Destroy): para o loop se ainda existir e tira do cache.</summary>
        private void TickSocketCache()
        {
            for (int i = _socketLoops.Count - 1; i >= 0; i--)
            {
                var e = _socketLoops[i];
                if (e.T != null && e.Loop != null) continue;
                if (e.Loop != null) _mx?.StopLoop(e.Loop);
                _socketLoops.RemoveAt(i);
            }
        }

        private void InvalidateSocketCache(Scene scene)
        {
            int h = scene.handle.LegacyHandle();
            _scannedSocketScenes.Remove(h);
            for (int i = _socketLoops.Count - 1; i >= 0; i--)
            {
                var e = _socketLoops[i];
                if (e.SceneHandle != h && e.T != null) continue;
                if (e.Loop != null) _mx?.StopLoop(e.Loop);
                _socketLoops.RemoveAt(i);
            }
        }

        private void ClearSocketCache()
        {
            for (int i = 0; i < _socketLoops.Count; i++)
                if (_socketLoops[i].Loop != null) _mx?.StopLoop(_socketLoops[i].Loop);
            _socketLoops.Clear();
            _scannedSocketScenes.Clear();
            // não zera _socketScanPending: um sceneLoaded no mesmo ciclo (troca Single) ainda precisa do scan da cena nova
        }

        // ================================================================ helpers

        private static Vector3 SanitizeVec3(Vector3 p)
        {
            float x = float.IsNaN(p.x) || float.IsInfinity(p.x) ? 0f : p.x;
            float y = float.IsNaN(p.y) || float.IsInfinity(p.y) ? 0f : p.y;
            float z = float.IsNaN(p.z) || float.IsInfinity(p.z) ? 0f : p.z;
            return new Vector3(x, y, z);
        }

        /// <summary>
        /// Toca uma referencia "categoria/nome" em qualquer cena (Vael-Mora, Fases 3-10, Dream, Terra Nova, Khar-Dun),
        /// usando Instance / SfxMixer ou GameAudioManager.Instance com seguranca (nunca lanca excecao em headless).
        /// </summary>
        public static bool TryPlayRef(string refPath, Vector3 pos, float volume = 1f)
        {
            if (!Application.isPlaying || string.IsNullOrWhiteSpace(refPath)) return false;
            if (float.IsNaN(volume) || float.IsInfinity(volume) || volume <= 0.001f) return false;
            if (!SfxRef.TrySplit(refPath.Trim(), out var folder, out var name)) return false;

            try
            {
                if (!SfxLibrary.Exists(folder, name)) return false;

                Vector3 safePos = SanitizeVec3(pos);
                var router = Instance;
                SfxMixer mx = router != null ? router._mx : null;
                if (mx == null) mx = SfxMixer.Instance ?? SfxMixer.Ensure();
                if (router != null && router._mx == null && mx != null) router._mx = mx;

                if (mx != null)
                {
                    mx.Play(folder, name, safePos, volume);
                    return true;
                }

                var gam = GameAudioManager.Instance;
                if (gam != null)
                {
                    gam.PlaySfxResource("Audio/SFX/" + folder + "/sfx_" + folder + "_" + name + "_01", volume);
                    return true;
                }
            }
            catch (System.Exception)
            {
                // Headless / teardown safety: audio helper never throws.
            }
            return false;
        }

        /// <summary>
        /// Toca a primeira referencia existente de <paramref name="refs"/> em qualquer cena; seguro em modo headless.
        /// </summary>
        public static bool TryPlayBestRef(string[] refs, Vector3 pos, float volume = 1f)
        {
            if (!Application.isPlaying || refs == null || refs.Length == 0) return false;
            if (float.IsNaN(volume) || float.IsInfinity(volume) || volume <= 0.001f) return false;
            for (int i = 0; i < refs.Length; i++)
            {
                if (TryPlayRef(refs[i], pos, volume))
                    return true;
            }
            return false;
        }

        private AudioSource PlayRef(string reference, Vector3 pos, float vol = 1f) => _mx != null ? _mx.PlayRef(reference, pos, vol) : null;

        private AudioSource PlayFirstRef(string[] refs, Vector3 pos, float vol = 1f)
        {
            if (refs == null || _mx == null) return null;
            for (int i = 0; i < refs.Length; i++)
                if (SfxRef.TrySplit(refs[i], out var f, out var n) && SfxLibrary.Exists(f, n))
                    return _mx.Play(f, n, pos, vol);
            return null;
        }

        private AudioSource PlayUi(string folder, string name, float vol = 1f) =>
            _mx != null ? _mx.Play(SfxCategory.Ui, folder, name, Vector3.zero, vol) : null;

        private Vector3 HeroPos
        {
            get
            {
                if (_scene != null && _scene.HeroTransform != null) return _scene.HeroTransform.position;
                if (_motherHero != null) return _motherHero.position;
                var cam = Camera.main;
                return cam != null ? cam.transform.position : Vector3.zero;
            }
        }

        private void After(float seconds, string reference, Vector3 pos, float vol = 1f) =>
            _delayed.Add(new Delayed { At = Now + seconds, Ref = reference, Pos = pos, Vol = vol });

        private void TickDelayed()
        {
            float now = Now;
            for (int i = _delayed.Count - 1; i >= 0; i--)
            {
                if (_delayed[i].At > now) continue;
                var d = _delayed[i];
                _delayed.RemoveAt(i);
                PlayRef(d.Ref, d.Pos, d.Vol);
            }
        }

        private static bool StartsWithBasic(string tag) =>
            tag != null && tag.StartsWith("basic", System.StringComparison.Ordinal);

        // ================================================================ skills

        private void OnBusCastStart(string skillId, string castSchool, Vector3 pos, float castSeconds)
        {
            if (_mx == null || string.IsNullOrWhiteSpace(skillId)) return;
            if (string.Equals(skillId.Trim(), ClonePathCatalog.VazInvocarEspectro, System.StringComparison.OrdinalIgnoreCase))
                PlayRef("skills/cast_dark", SanitizeVec3(pos), 0.72f);
        }

        private void OnSkillCastStart(string id, SkillDeliveryType type, Vector3 heroPos, Vector3 target)
        {
            string cast = SfxSkillResolver.CastRef(id);
            if (cast != null) PlayRef(cast, heroPos);
            if (type == SkillDeliveryType.Dash || SfxSkillResolver.HasExtra(id, "skills/dash_kinetic"))
                PlayRef("skills/dash_kinetic", heroPos);
            bool ground = type == SkillDeliveryType.GroundTarget || SfxSkillResolver.HasExtra(id, "skills/ground_incoming");
            if (ground)
            {
                // Tempo do impacto: o gesto já foi iniciado (PlayTimedAction) antes do evento; ImpactSeconds − decorrido.
                // As skills do herói têm ~0,34 s até o impacto → atraso 0 (toca no cast); só um gesto com impacto > 1 s adia.
                float delay = SfxTelegraphRules.DelayFromCast(ImpactInSeconds());
                if (delay <= 0.001f) StartTelegraph(id, target);
                else _pendingTelegraphs.Add(new PendingTelegraph { At = Now + delay, Id = id, Pos = target });
            }
        }

        /// <summary>Segundos até o impacto da ação cronometrada do herói; 0 = desconhecido.</summary>
        private float ImpactInSeconds()
        {
            if (_heroAnim == null || !_heroAnim.IsTimedActionActive) return 0f;
            var info = _heroAnim.CurrentTimedAction;
            return info.Valid ? Mathf.Max(0f, info.ImpactSeconds - _heroAnim.TimedActionElapsed) : 0f;
        }

        private void StartTelegraph(string id, Vector3 target)
        {
            PlayRef("skills/ground_incoming", target, 0.9f);
            var loop = _mx != null ? _mx.StartLoop("skills", "telegraph_loop", null, target, 0.6f) : null;
            if (loop != null) _telegraphs.Add(new TimedLoop { Id = id, Src = loop, Expire = Now + TelegraphMaxSeconds });
        }

        private void TickPendingTelegraphs()
        {
            float now = Now;
            for (int i = _pendingTelegraphs.Count - 1; i >= 0; i--)
            {
                if (_pendingTelegraphs[i].At > now) continue;
                var p = _pendingTelegraphs[i];
                _pendingTelegraphs.RemoveAt(i);
                StartTelegraph(p.Id, p.Pos);
            }
        }

        private void OnSkillImpact(string id, SkillDeliveryType type, Vector3 pos, float radius)
        {
            _lastSkillImpact[id ?? string.Empty] = Now;
            for (int i = _pendingTelegraphs.Count - 1; i >= 0; i--)
                if (_pendingTelegraphs[i].Id == id) _pendingTelegraphs.RemoveAt(i); // impacto chegou antes do aviso: sem aviso tardio
            StopTelegraph(id);
            PlayFirstRef(SfxSkillResolver.ImpactRefs(id, type), pos, radius > 0.01f ? 1f : 0.9f);
        }

        private void StopTelegraph(string id)
        {
            for (int i = 0; i < _telegraphs.Count; i++)
            {
                if (_telegraphs[i].Id != id) continue;
                _mx.StopLoop(_telegraphs[i].Src);
                _telegraphs.RemoveAt(i);
                return; // o mais antigo dessa skill
            }
        }

        private void OnProjectileSpawn(string id, Vector3 pos, Vector3 dir, float speed)
        {
            if (_mx == null) return;
            Vector3 safePos = SanitizeVec3(pos);
            var go = new GameObject("SFX_Projectile_" + (id ?? "unknown"));
            go.transform.position = safePos;
            var refs = SfxSkillResolver.FlightLoopRefs(id);
            float loopVol = SfxSkillResolver.IsVoidSpecterBoltTag(id, out _) ? 0.55f : 0.75f;
            AudioSource loop = null;
            for (int i = 0; i < refs.Length && loop == null; i++)
                if (SfxRef.TrySplit(refs[i], out var f, out var n) && SfxLibrary.Exists(f, n))
                    loop = _mx.StartLoop(f, n, go.transform, safePos, loopVol);
            if (loop == null) { Destroy(go); return; }
            Vector3 safeDir = SanitizeVec3(dir);
            Vector3 vel = safeDir.sqrMagnitude > 0.0001f ? safeDir.normalized * Mathf.Max(0f, speed) : Vector3.zero;
            _carriers.Add(new Carrier { Id = id, T = go.transform, Vel = vel, Expire = Now + ProjectileMaxSeconds });
        }

        private void OnProjectileHit(string id, Vector3 at, bool hitEnemy)
        {
            for (int i = 0; i < _carriers.Count; i++)
            {
                if (!string.Equals(_carriers[i].Id, id, System.StringComparison.Ordinal)) continue;
                if (_carriers[i].T != null) Destroy(_carriers[i].T.gameObject);
                _carriers.RemoveAt(i);
                break;
            }
            // acerto em inimigo: o impacto vem do SkillImpact; no chão/parede toca aqui (mais baixo)
            if (!hitEnemy)
            {
                string[] impactRefs = SfxSkillResolver.IsVoidSpecterBoltTag(id, out bool isOvercharge)
                    ? SfxSkillResolver.SummonBoltImpactRefs(isOvercharge)
                    : SfxSkillResolver.ImpactRefs(id, SkillDeliveryType.Projectile);
                PlayFirstRef(impactRefs, SanitizeVec3(at), 0.6f);
            }
        }

        private void TickCarriers(float dt)
        {
            float now = Now;
            for (int i = _carriers.Count - 1; i >= 0; i--)
            {
                var c = _carriers[i];
                if (c.T == null || now >= c.Expire)
                {
                    if (c.T != null) Destroy(c.T.gameObject);
                    _carriers.RemoveAt(i);
                    continue;
                }
                c.T.position += c.Vel * dt;
            }
        }

        private void TickTimedLoops()
        {
            float now = Now;
            for (int i = _telegraphs.Count - 1; i >= 0; i--)
            {
                if (_telegraphs[i].Src != null && now < _telegraphs[i].Expire) continue;
                _mx.StopLoop(_telegraphs[i].Src);
                _telegraphs.RemoveAt(i);
            }
            if (_channelLoop != null && now - _channelLastTick > ChannelSilenceSeconds)
            {
                _mx.StopLoop(_channelLoop);
                _channelLoop = null;
            }
        }

        private void OnChainJump(string id, Vector3 from, Vector3 to) => PlayRef("skills/chain_jump", to);

        private void OnChannelTick(string id, Vector3 origin, Vector3 end)
        {
            _channelLastTick = Now;
            if (_channelLoop == null) _channelLoop = _mx.StartLoop("skills", "channel_beam_loop", null, origin, 0.8f);
            PlayRef("skills/channel_tick", end, 0.85f);
        }

        private void OnStatusApplied(string id, StatusEffectType st, Vector3 pos) =>
            PlayFirstRef(SfxSkillResolver.StatusApplyRefs(id, st), pos);

        private void OnHeroDodge(Vector3 from, Vector3 to) => PlayRef("hero/dodge", from);

        private void OnHeroBlink(string tag, Vector3 from, Vector3 to)
        {
            PlayRef("skills/blink_out", from);
            PlayRef("skills/blink_in", to);
        }

        // ================================================================ combo

        /// <summary>Início do golpe do combo (tag "basic_1..3" do StartHeroStrike): swing da arma equipada.</summary>
        private void OnHeroAction(HeroAnimationController.ActionEventKind kind, string tag)
        {
            if (kind != HeroAnimationController.ActionEventKind.WindupStart || !StartsWithBasic(tag) || _heroAnim == null) return;
            int step = 0;
            if (tag.Length > 6 && char.IsDigit(tag[6])) step = Mathf.Clamp(tag[6] - '1', 0, 2);
            var style = _heroAnim.ActiveWeaponStyle;
            _mx.Play("weapons", SfxLibrary.WeaponSwingName(style, step), HeroPos, step == 2 ? 1f : 0.9f);
        }

        /// <summary>Impacto do herói: básico = {arma}_hit (hit_stone no Colosso/Boss) + crítico; skill alvo único/suporte = impacto do CSV.</summary>
        private void OnHeroStrikeImpact(string tag, Vector3 pos, bool crit)
        {
            if (_mx == null) return;
            Vector3 safePos = SanitizeVec3(pos);
            if (StartsWithBasic(tag))
            {
                string hit = HitsStone(safePos) ? "hit_stone"
                    : SfxLibrary.WeaponKey(_heroAnim != null ? _heroAnim.ActiveWeaponStyle : WeaponMotionStyle.OneHandBlade) + "_hit";
                if (!SfxLibrary.Exists("weapons", hit)) hit = "blade_hit";
                _mx.Play("weapons", hit, safePos);
            }
            else if (SfxSkillResolver.IsVoidSpecterBoltTag(tag, out bool isOvercharge))
            {
                bool recentArea = _lastSkillImpact.TryGetValue(tag ?? string.Empty, out float t) && Now - t < SkillImpactDedupSeconds;
                if (!recentArea) PlayFirstRef(SfxSkillResolver.SummonBoltImpactRefs(isOvercharge), safePos);
            }
            else
            {
                bool recentArea = _lastSkillImpact.TryGetValue(tag ?? string.Empty, out float t) && Now - t < SkillImpactDedupSeconds;
                if (!recentArea) PlayFirstRef(SfxSkillResolver.ImpactRefs(tag, SkillDeliveryType.Single), safePos);
            }
            if (crit) _mx.PlayGameSfx(SfxCategory.Weapons, GameSfxKind.CriticalHit, safePos, 0.75f);
        }

        private bool HitsStone(Vector3 pos)
        {
            if (_combat == null) return false;
            if (_boss != null && (_boss.transform.position - pos).sqrMagnitude < 7f * 7f) return true;
            for (int i = 0; i < _views.Count; i++)
            {
                var v = _views[i];
                if (v.T == null || v.SpeciesId != "monster_colosso_pedra_general") continue;
                Vector3 d = v.T.position - pos; d.y = 0f;
                if (d.sqrMagnitude < 3.5f * 3.5f) return true;
            }
            return false;
        }

        // ================================================================ herói

        private void TickHero(float dt)
        {
            var hero = _combat.SfxHero;
            var ht = _scene.HeroTransform;
            Vector3 hp = ht != null ? ht.position : Vector3.zero;
            _heroHurtCd -= dt;
            if (hero != null)
            {
                int cur = hero.CurrentHp;
                bool dying = _combat.SfxHeroDeathSequence; // OnHeroDefeated → overlay do laço temporal → respawn
                if (_heroHp == int.MinValue) { _heroHp = cur; _heroDead = dying; }
                if (!_heroDead && dying)
                {
                    _heroDead = true;
                    _heroStatus.Tick.Clear(); // o rewind limpa os status: sem "fim de buff" no respawn
                    _cooldowns.Clear();       // nem "skill pronta" das recargas zeradas na morte
                    _cooldownMax.Clear();
                    PlayRef("hero/death", hp);
                    PlayRef("world/death_sting", hp);
                }
                else if (!_heroDead && cur < _heroHp && _heroHurtCd <= 0f)
                {
                    _heroHurtCd = 0.18f;
                    PlayRef(SfxSkillResolver.HeroHurtRef(_heroHp - cur, hero.MaxHp), hp);
                }
                else if (_heroDead && !dying)
                {
                    _heroDead = false; // fim do overlay
                    PlayRef("hero/respawn", hp);
                }
                _heroHp = cur;
                if (!_heroDead)
                {
                    TickStatuses(_heroStatus, hero.Statuses, hp);
                    TickSkillReady(hero);
                }
            }
            if (ht != null && !_heroDead)
                Footstep(ref _heroLastPos, ref _heroStepDist, hp, 1.55f,
                    _scene.SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso ? "hero/footstep_pedra" : "hero/footstep_terra", 0.55f);
        }

        /// <summary>
        /// Passos na água: só com o marcador real do jogo (RealisticWaterInteractionController.IsHeroInWater, calculado das zonas de água
        /// registradas). Sem o marcador (sem controller/herói) nada toca: nada de adivinhar por altura ou nome de objeto.
        /// </summary>
        private void TickWaterFootsteps()
        {
            var wc = _surface.WaterController;
            var hero = _surface.LiveHeroObject;
            if (wc == null || hero == null) return;
            Vector3 p = hero.transform.position;
            if (!wc.IsHeroInWater) { _heroLastPos = p; _heroStepDist = 0f; return; }
            Footstep(ref _heroLastPos, ref _heroStepDist, p, 1.3f, "hero/footstep_agua", 0.6f);
        }

        private void TickMotherShipFootsteps()
        {
            SyncMotherHero();
            if (_motherHero == null) return;
            Footstep(ref _heroLastPos, ref _heroStepDist, _motherHero.position, 1.55f, "hero/footstep_metal", 0.55f);
        }

        /// <summary>Passo por distância percorrida (teleporte/respawn &gt; 3 m no frame não conta).</summary>
        private void Footstep(ref Vector3 last, ref float acc, Vector3 now, float stride, string reference, float vol)
        {
            Vector3 d = now - last; d.y = 0f;
            last = now;
            float m = d.magnitude;
            if (m > 3f) { acc = 0f; return; }
            acc += m;
            if (acc < stride) return;
            acc = 0f;
            PlayRef(reference, now, vol);
        }

        /// <summary>Skill com recarga ≥ 2 s voltou: ui/skill_ready (2D).</summary>
        private void TickSkillReady(CombatUnitState hero)
        {
            var list = hero.SkillCooldowns;
            if (list == null) return;
            _cdKeys.Clear();
            foreach (var kv in _cooldowns) _cdKeys.Add(kv.Key);
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null || string.IsNullOrEmpty(c.SkillId)) continue;
                float prev = _cooldowns.TryGetValue(c.SkillId, out var p) ? p : 0f;
                float max = _cooldownMax.TryGetValue(c.SkillId, out var mx) ? mx : 0f;
                if (c.RemainingSeconds > prev + 0.05f) max = c.RemainingSeconds; // nova recarga
                _cooldownMax[c.SkillId] = max;
                if (prev > 0.01f && c.RemainingSeconds <= 0.01f && max >= 2f) PlayUi("ui", "skill_ready", 0.8f);
                _cooldowns[c.SkillId] = c.RemainingSeconds;
                _cdKeys.Remove(c.SkillId);
            }
            for (int i = 0; i < _cdKeys.Count; i++) // entrada removida ao zerar
            {
                string k = _cdKeys[i];
                if (_cooldowns[k] > 0.01f && _cooldownMax.TryGetValue(k, out var mx2) && mx2 >= 2f) PlayUi("ui", "skill_ready", 0.8f);
                _cooldowns.Remove(k);
                _cooldownMax.Remove(k);
            }
        }

        // ================================================================ status (ticks de 4 s e fim)

        private void TickStatuses(StatusTrack tr, List<ActiveStatusEffect> list, Vector3 pos)
        {
            tr.Present.Clear();
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    if (s == null) continue;
                    tr.Present.Add(s.Type);
                    if (tr.Tick.TryGetValue(s.Type, out float prevTick) && s.TickTimer < prevTick - 0.5f)
                    {
                        string tick = SfxSkillResolver.StatusTickRef(s.Type);
                        if (tick != null) PlayRef(tick, pos, 0.85f);
                    }
                    tr.Tick[s.Type] = s.TickTimer;
                }
            }
            tr.Gone.Clear();
            foreach (var kv in tr.Tick) if (!tr.Present.Contains(kv.Key)) tr.Gone.Add(kv.Key);
            for (int i = 0; i < tr.Gone.Count; i++)
            {
                var t = tr.Gone[i];
                tr.Tick.Remove(t);
                PlayRef(SfxSkillResolver.StatusEndRef(t, MapStatusRules.IsPositive(t)), pos, 0.8f);
            }
        }

        // ================================================================ inimigos

        private void TickEnemies(float dt)
        {
            _combat.SfxCollectEnemies(_views);
            Vector3 heroPos = HeroPos;
            int frame = Time.frameCount;
            for (int i = 0; i < _views.Count; i++)
            {
                var v = _views[i];
                if (v.T == null) continue;
                Vector3 p = v.T.position;
                string k = SfxSkillResolver.MonsterKeyOrFallback(v.SpeciesId);
                bool alive = v.Hp > 0 && v.State != KharDunWorldCombatController.SfxEnemyState.Dying
                             && v.State != KharDunWorldCombatController.SfxEnemyState.Dead;
                bool colosso = k == "colosso_pedra";

                if (!_enemies.TryGetValue(v.Key, out var tr))
                {
                    tr = new EnemyTrack { Hp = v.Hp, State = v.State, Tele = v.AttackTelegraphing, LastPos = p, IdleTimer = Random.Range(6f, 12f) };
                    _enemies[v.Key] = tr;
                }
                tr.SeenFrame = frame;
                tr.HurtCd -= dt;
                var prevState = tr.State;
                bool wasAlive = tr.Hp > 0 && prevState != KharDunWorldCombatController.SfxEnemyState.Dying
                                && prevState != KharDunWorldCombatController.SfxEnemyState.Dead;

                if (prevState == KharDunWorldCombatController.SfxEnemyState.Dead && alive)
                {
                    if (PlanetDiscover.Core.Audio.MysticAudioCatalog.HasDedicatedMonsterBank(v.SpeciesId))
                        MysticAudioRuntimeService.PlayMonster(v.SpeciesId, PlanetDiscover.Core.Audio.MysticMonsterAction.Spawn, p);
                    else
                        PlayRef("monsters/respawn", p);
                    tr.LastPos = p;
                    tr.StepDist = 0f;
                }
                else if (wasAlive && !alive)
                {
                    if (PlanetDiscover.Core.Audio.MysticAudioCatalog.HasDedicatedMonsterBank(v.SpeciesId))
                        MysticAudioRuntimeService.PlayMonster(v.SpeciesId, PlanetDiscover.Core.Audio.MysticMonsterAction.Death, p);
                    else
                        PlayRef("monsters/" + k + "_death", p);
                    After(0.55f, "monsters/bodyfall", p, 0.85f);
                    tr.Status.Tick.Clear();
                    if (tr.Loop != null) { _mx.StopLoop(tr.Loop); tr.Loop = null; }
                }
                else if (alive)
                {
                    bool hasMystic = PlanetDiscover.Core.Audio.MysticAudioCatalog.HasDedicatedMonsterBank(v.SpeciesId);
                    if (prevState == KharDunWorldCombatController.SfxEnemyState.Idle
                        && (v.State == KharDunWorldCombatController.SfxEnemyState.Chase || v.State == KharDunWorldCombatController.SfxEnemyState.Attack))
                    {
                        if (hasMystic) MysticAudioRuntimeService.PlayMonster(v.SpeciesId, PlanetDiscover.Core.Audio.MysticMonsterAction.Aggro, p);
                        else PlayRef("monsters/" + k + "_aggro", p);
                    }

                    if (v.Hp < tr.Hp && tr.HurtCd <= 0f)
                    {
                        tr.HurtCd = 0.25f;
                        if (hasMystic) MysticAudioRuntimeService.PlayMonster(v.SpeciesId, PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, p, 0.9f);
                        else PlayRef("monsters/" + k + "_hurt", p, 0.9f);
                    }

                    if (!tr.Tele && v.AttackTelegraphing)
                    {
                        if (hasMystic) MysticAudioRuntimeService.PlayMonster(v.SpeciesId, PlanetDiscover.Core.Audio.MysticMonsterAction.Attack, p);
                        else
                        {
                            // início do golpe telegrafado: Colosso só o swing (o "attack" pesado sai no impacto)
                            PlayRef("monsters/" + k + "_swing", p);
                            if (!colosso) PlayRef("monsters/" + k + "_attack", p);
                        }
                    }
                    else if (tr.Tele && !v.AttackTelegraphing && colosso && v.State == KharDunWorldCombatController.SfxEnemyState.Attack)
                        PlayRef("monsters/" + k + "_attack", p);

                    Vector3 toHero = p - heroPos; toHero.y = 0f;
                    bool near = toHero.sqrMagnitude < HearingRadius * HearingRadius;
                    if (v.State == KharDunWorldCombatController.SfxEnemyState.Idle)
                    {
                        tr.IdleTimer -= dt;
                        if (tr.IdleTimer <= 0f)
                        {
                            tr.IdleTimer = Random.Range(6f, 12f);
                            if (near && !colosso)
                            {
                                if (hasMystic) MysticAudioRuntimeService.PlayMonster(v.SpeciesId, PlanetDiscover.Core.Audio.MysticMonsterAction.Idle, p, 0.72f);
                                else PlayRef("monsters/" + k + "_idle", p, 0.8f);
                            }
                        }
                    }
                    if (near && v.T.gameObject.activeInHierarchy)
                        Footstep(ref tr.LastPos, ref tr.StepDist, p, colosso ? 2.4f : 1.4f, "monsters/" + k + "_footstep", colosso ? 0.9f : 0.5f);
                    else tr.LastPos = p;

                    if (colosso && tr.Loop == null && v.T.gameObject.activeInHierarchy)
                        tr.Loop = _mx.StartLoop("monsters", "colosso_pedra_idle_loop", v.T, p, 0.7f);

                    TickStatuses(tr.Status, v.Statuses, p + Vector3.up * Mathf.Min(v.Height, 3f));
                }

                tr.Hp = v.Hp;
                tr.State = v.State;
                tr.Tele = v.AttackTelegraphing;
            }

            _staleKeys.Clear();
            foreach (var kv in _enemies) if (kv.Value.SeenFrame != frame) _staleKeys.Add(kv.Key);
            for (int i = 0; i < _staleKeys.Count; i++)
            {
                var tr = _enemies[_staleKeys[i]];
                if (tr.Loop != null) _mx.StopLoop(tr.Loop);
                _enemies.Remove(_staleKeys[i]);
            }
        }

        // ================================================================ Boss (CrabBossMoveKind)

        private void ResetBoss()
        {
            if (_bossIdleLoop != null) _mx?.StopLoop(_bossIdleLoop);
            if (_bossOrbLoop != null) _mx?.StopLoop(_bossOrbLoop);
            _bossIdleLoop = null;
            _bossOrbLoop = null;
            if (!ReferenceEquals(_boss, null)) _boss.OnChargeImpact -= OnBossChargeImpact;
            _boss = null;
            _bossMove = CrabBossMoveKind.Idle;
            _bossOrb = false;
            _bossOrbBoom = false;
            _bossEngaged = false;
            _bossDead = false;
            _bossStatus.Tick.Clear();
        }

        private void TickBoss(float dt)
        {
            var boss = _combat.SfxBoss;
            if (boss != _boss)
            {
                ResetBoss();
                _boss = boss;
                if (boss != null) boss.OnChargeImpact += OnBossChargeImpact;
                if (boss != null && boss.Brain != null)
                {
                    _bossMove = boss.Brain.CurrentMove;
                    _bossDead = boss.Brain.IsDead;
                    _bossEngaged = _combat.SfxBossEngaged;
                }
            }
            if (_boss == null || _boss.Brain == null) return;
            var brain = _boss.Brain;
            Vector3 p = _boss.transform.position;

            if (!_bossEngaged && _combat.SfxBossEngaged) PlayRef("boss/crab_roar", p);
            _bossEngaged = _combat.SfxBossEngaged;

            var move = brain.CurrentMove;
            if (move != _bossMove)
            {
                if (!(move == CrabBossMoveKind.Death && _bossDead))
                {
                    string r = SfxSkillResolver.BossMoveRef(move);
                    if (r != null) PlayRef(r, p);
                }
                _bossMove = move;
                _bossStep = 0f;
            }

            // crab_hit: SÓ pelo HitReact (BossMoveRef(HitReact) acima, na troca de movimento).
            // Investida: crab_charge_impact vem do evento real OnChargeImpact(hit) (OnBossChargeImpact).

            if (!_bossDead && brain.IsDead)
            {
                _bossDead = true;
                if (move != CrabBossMoveKind.Death) PlayRef("boss/crab_death", p);
                if (_bossIdleLoop != null) { _mx.StopLoop(_bossIdleLoop); _bossIdleLoop = null; }
            }
            if (_bossDead) return;

            if (move == CrabBossMoveKind.Walk || move == CrabBossMoveKind.Run)
            {
                _bossStep -= dt;
                if (_bossStep <= 0f)
                {
                    _bossStep = move == CrabBossMoveKind.Run ? 0.36f : 0.6f;
                    PlayRef("boss/crab_step", p, 0.9f);
                }
            }

            if (_bossIdleLoop == null && !brain.IsVanishedInSpecial && _boss.gameObject.activeInHierarchy)
                _bossIdleLoop = _mx.StartLoop("boss", "crab_idle_loop", _boss.transform, p, 0.7f);

            var orb = brain.ActiveLightOrb;
            if (orb != null)
            {
                Vector3 c = new Vector3(orb.CenterX, p.y, orb.CenterZ);
                if (!_bossOrb && orb.IsActive)
                {
                    _bossOrbBoom = false;
                    PlayRef("boss/crab_orb_spawn", c);
                    if (_bossOrbLoop != null) _mx.StopLoop(_bossOrbLoop);
                    _bossOrbLoop = _mx.StartLoop("boss", "crab_orb_loop", null, c, 0.9f);
                }
                bool boom = orb.HasDetonated || (_bossOrb && !orb.IsActive);
                if (_bossOrb && boom && !_bossOrbBoom)
                {
                    _bossOrbBoom = true;
                    PlayRef("boss/crab_orb_explode", c);
                    if (_bossOrbLoop != null) { _mx.StopLoop(_bossOrbLoop); _bossOrbLoop = null; }
                }
                _bossOrb = orb.IsActive;
            }
            TickStatuses(_bossStatus, _combat.SfxBossStatuses, p + Vector3.up * 3f);
        }

        /// <summary>
        /// Resultado real da investida, vindo do ponto em que o combate decide o dano (KharDunWorldCombatController.TickBoss):
        /// acertou = crab_charge_impact cheio; errou (fora do alcance, Cego, esquiva com i-frames) = o mesmo impacto fraco no chão.
        /// </summary>
        private void OnBossChargeImpact(bool hit)
        {
            if (_mx == null || _boss == null) return;
            PlayRef("boss/crab_charge_impact", _boss.transform.position, SfxBossRules.ChargeImpactVolume(hit));
        }

        // ================================================================ UI

        public static bool LooksLikeTab(string name) =>
            !string.IsNullOrEmpty(name) && name.IndexOf("tab", System.StringComparison.OrdinalIgnoreCase) >= 0;

        public void PlayUiHover(object button)
        {
            if (button == null || Equals(button, _lastHover)) return;
            _lastHover = button;
            PlayUi("ui", "hover", 0.6f);
        }

        /// <summary>
        /// Clique de botão: NÃO toca na hora. Fica pendente até o LateUpdate e só toca se nenhum painel abriu
        /// (antes ou depois, no mesmo frame, ou há ≤ 0,1 s): botão que abre painel toca só o som de abrir.
        /// </summary>
        public void PlayUiClick(bool tab) => _clickGate.NoteClick(tab);

        private void LateUpdate()
        {
            if (_mx == null || !_clickGate.HasPending) return;
            if (_clickGate.TryFlush(Now, out bool tab)) PlayUiClickNow(tab);
        }

        private void PlayUiClickNow(bool tab)
        {
            if (_mx == null) return;
            if (tab) PlayUi("ui", "tab");
            else _mx.PlayGameSfx(SfxCategory.Ui, GameSfxKind.UiClick, Vector3.zero);
        }

        /// <summary>uGUI: põe SfxUiButtonHook nos Buttons novos (os que já têm EventTrigger próprio, como a barra de skills, já tocam som).</summary>
        private void ScanUi()
        {
            // Registro que o próprio uGUI mantém (Selectable.OnEnable/OnDisable): sem varrer a cena inteira por segundo.
            // Mesmo conjunto do antigo FindObjectsByType<Button>: só botões ativos e habilitados.
            int count = UnityEngine.UI.Selectable.allSelectableCount;
            if (_selectables.Length < count) _selectables = new UnityEngine.UI.Selectable[count + 16];
            count = UnityEngine.UI.Selectable.AllSelectablesNoAlloc(_selectables);
            for (int i = 0; i < count; i++)
            {
                var b = _selectables[i] as UnityEngine.UI.Button;
                _selectables[i] = null; // não segura referência entre varreduras
                if (b == null) continue;
                var go = b.gameObject;
                if (go.GetComponent<SfxUiButtonHook>() != null || go.GetComponent<UnityEngine.EventSystems.EventTrigger>() != null) continue;
                go.AddComponent<SfxUiButtonHook>();
            }
        }

        /// <summary>
        /// UI Toolkit: registra hover/clique nas raízes dos UIDocument. SEM varredura periódica: roda quando a cena muda
        /// (próximo Update, depois dos Start; e mais uma vez UitkLateRescanSeconds depois, para UIDocument criado por script
        /// no 1º segundo) e na hora em que um painel abre pelo SfxBus (o painel que abre já pertence a um UIDocument vivo).
        /// </summary>
        private void RegisterUitkRoots()
        {
            _uitkRoots.RemoveWhere(r => r == null || r.panel == null);
            var docs = FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None);
            for (int i = 0; i < docs.Length; i++)
            {
                var root = docs[i] != null ? docs[i].rootVisualElement : null;
                if (root == null || _uitkRoots.Contains(root)) continue;
                root.RegisterCallback<UnityEngine.UIElements.PointerOverEvent>(OnUitkPointerOver, UnityEngine.UIElements.TrickleDown.TrickleDown);
                root.RegisterCallback<UnityEngine.UIElements.ClickEvent>(OnUitkClick, UnityEngine.UIElements.TrickleDown.TrickleDown);
                _uitkRoots.Add(root);
            }
        }

        private static UnityEngine.UIElements.Button UitkButtonOf(UnityEngine.UIElements.IEventHandler target)
        {
            var ve = target as UnityEngine.UIElements.VisualElement;
            while (ve != null)
            {
                if (ve is UnityEngine.UIElements.Button b) return b;
                ve = ve.parent;
            }
            return null;
        }

        private static bool UitkLooksLikeTab(UnityEngine.UIElements.Button b)
        {
            if (LooksLikeTab(b.name)) return true;
            foreach (var c in b.GetClasses()) if (LooksLikeTab(c)) return true;
            return false;
        }

        private void OnUitkPointerOver(UnityEngine.UIElements.PointerOverEvent evt)
        {
            var b = UitkButtonOf(evt.target);
            if (b == null) { _lastHover = null; return; }
            if (!b.enabledInHierarchy) return;
            PlayUiHover(b);
        }

        private void OnUitkClick(UnityEngine.UIElements.ClickEvent evt)
        {
            var b = UitkButtonOf(evt.target);
            if (b == null || !b.enabledInHierarchy) return;
            PlayUiClick(UitkLooksLikeTab(b));
        }

        private void NoteUitkRescan() => _uitkRescanPending = true;

        private void OnPanelChanged(string panelName, bool open)
        {
            if (open) { _clickGate.NoteOpen(Now); RegisterUitkRoots(); } // UIDocument novo/recriado: painel que abre já tem raiz viva
            if (_mx == null) return;
            string n = panelName ?? string.Empty;
            if (open && (n.IndexOf("invent", System.StringComparison.OrdinalIgnoreCase) >= 0
                         || n.IndexOf("bag", System.StringComparison.OrdinalIgnoreCase) >= 0
                         || n.IndexOf("mochila", System.StringComparison.OrdinalIgnoreCase) >= 0))
                PlayUi("ui", "inventory_open");
            else
                _mx.PlayGameSfx(SfxCategory.Ui, open ? GameSfxKind.UiOpenModal : GameSfxKind.UiCloseModal, Vector3.zero);
        }

        private void OnToast(string message)
        {
            string n = SfxSkillResolver.ToastSfxName(message);
            if (n != null) PlayUi("ui", n, n == "notification" ? 0.7f : 1f);
        }

        private void OnSaved(bool ok)
        {
            if (ok) _mx?.Play(SfxCategory.Ui, "world", "quick_save", Vector3.zero);
            else PlayUi("ui", "error");
        }

        /// <summary>Popup "Imune" do combate (SkillEffects, via SfxBus): status/immune; vários alvos imunes no mesmo golpe = 1 som.</summary>
        private void OnImmune(Vector3 pos)
        {
            if (_mx == null || Now - _lastImmuneAt < 0.25f) return;
            _lastImmuneAt = Now;
            PlayRef("status/immune", pos);
        }

        /// <summary>Drop de dinheiro/itens no chão silenciado a pedido do jogador (não toca world/loot_drop).</summary>
        private void OnLootDrop(Vector3 pos)
        {
        }

        /// <summary>Loot de baú entregue ao inventário: world/item_pickup 2D.</summary>
        private void OnPickup() => _mx?.Play(SfxCategory.Ui, "world", "item_pickup", Vector3.zero);

        /// <summary>Descanso que curou: bed_rest (quarto/acampamento) ou cabin_heal (cabines), 2D.</summary>
        private void OnRest(string areaLabel)
        {
            if (_mx == null || !SfxRef.TrySplit(SfxWorldRules.RestRef(areaLabel), out var f, out var n)) return;
            _mx.Play(SfxCategory.Ui, f, n, Vector3.zero);
        }

        /// <summary>Item equipado com sucesso (evento do Core): ui/equip 2D.</summary>
        private void OnItemEquipped() => _mx?.Play(SfxCategory.Ui, "ui", "equip", Vector3.zero);

        private void OnChestOpened(Vector3 pos, bool super) =>
            _mx?.Play(SfxCategory.World, "world", super ? "chest_super_open" : "chest_open", pos);

        /// <summary>Banner de checkpoint: o GameSfxKind.CheckpointSave de sempre, agora na mixagem (categoria UI, 2D).</summary>
        private void OnCheckpointBanner(string text)
        {
            if (_mx == null || _bannerCd > 0f) return;
            _bannerCd = 1f;
            _mx.PlayGameSfx(SfxCategory.Ui, GameSfxKind.CheckpointSave, Vector3.zero, 0.9f);
        }
    }
}
