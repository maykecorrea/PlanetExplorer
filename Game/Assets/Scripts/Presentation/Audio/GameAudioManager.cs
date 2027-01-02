using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace PlanetDiscover.Presentation.Audio
{
    public enum GameBgmTrack
    {
        None = 0,
        MainMenu = 1,
        TerraNovaBase = 2,
        DarkCavernAbyss = 3,
        TacticalCombat = 4,
        BossBattle = 5,
        CosmicStarMap = 6,
        KharDunDesert = 7,
        MotherShip = 8,
        Login = 9,
        SpaceCombat = 10,
        VaelMora = 11,
        FerrumIX = 12,
        MiragemDeVidro = 13,
        NoZero = 14,
        AureaNexo = 15,
        DreamWorld = 16,
        SelvaVyr = 17,
        FendaDestrocos = 18,
        EclipsePerpetuo = 19,
        MarDeNevoa = 20,
        CoracaoAnu = 21,
        PortoLivreAnu = 22,
        PlanetaryConquest = 23,
        ArchonBase = 24,
        SecretPlanets = 25
    }

    public enum BgmRadioCategory
    {
        All = 0,
        Combat = 1,
        Calm = 2,
        Dark = 3,
        ShipAndSpace = 4,
        Nature = 5,
        Custom = 6
    }

    public sealed class BgmPlaylistEntry
    {
        public string Id;
        public string FileStem;
        public GameBgmTrack Track;
        public BgmRadioCategory Category;
        public string Title;
        public string Subtitle;
        public string VideoFilePath;
        public bool IsCustomFile;

        public bool HasVideo => !string.IsNullOrEmpty(VideoFilePath);
    }

    public enum GameSfxKind
    {
        UiClick = 0,
        UiOpenModal = 1,
        UiCloseModal = 2,
        UiSovereignsCoin = 3,
        BlacksmithForgeHit = 4,
        SwordSlash = 5,
        MagicCast = 6,
        CriticalHit = 7,
        Headshot = 8,
        SkillchainBurst = 9,
        PotionDrink = 10,
        LevelUp = 11,
        CheckpointSave = 12,
        TargetLock = 13,
        TimeLoopRewind = 14,
        /// <summary>Teletransporte estilo Star Trek: cintilação de energia que cresce e se dissolve (~2,2 s).</summary>
        TransporterBeam = 15
    }

    /// <summary>
    /// Gerenciador Oficial de Áudio AAA do Planet Discover (18 Trilhas Padrão OGG + Rádio Cósmica + Shuffle-Bag + SFX):
    /// - Trilhas padrão em `Resources/Audio/BGM/<stem>.ogg` (Streaming Vorbis estéreo) com randomização anti-repetição
    ///   (Fisher-Yates Shuffle Bag) sempre que um ambiente possuir múltiplas versões (ex.: Chefe 2v, Espaço 3v, Combate Espacial 2v).
    /// - Mantém compatibilidade com a Rádio Cósmica MP4 (`StreamingAssets/Audio/BGM/*.mp4`) e fallback procedural zero-dependência.
    /// - Persistente entre cenas (`DontDestroyOnLoad` via `EnsureGlobal()`) e garante 1 `AudioListener` ativo em todas as cenas.
    /// - Sincronizado em tempo real com `GameSettingsManager.MusicVolume` e `GameSettingsManager.SfxVolume` (ativos por padrão).
    /// </summary>
    public sealed class GameAudioManager : MonoBehaviour
    {
        public static GameAudioManager Instance { get; private set; }

        private const int SampleRate = 22050;
        private const float CrossfadeSeconds = 1.25f;
        private const string PlanetaryConquestSceneName = "Scene_PlanetaryConquest";
        private const string SquadBattleRuntimeScenePrefix = "SquadBattle_Runtime";

        private readonly struct RadioTrackDef
        {
            public readonly string FileStem;
            public readonly GameBgmTrack Zone;
            public readonly BgmRadioCategory Category;
            public readonly string Title;
            public readonly string Subtitle;

            public RadioTrackDef(string stem, GameBgmTrack zone, BgmRadioCategory cat, string title, string subtitle)
            {
                FileStem = stem;
                Zone = zone;
                Category = cat;
                Title = title;
                Subtitle = subtitle;
            }
        }

        /// <summary>
        /// Catálogo oficial: 18 trilhas padrão do jogo (`Resources/Audio/BGM/*.ogg`) + 27 trilhas extras da Rádio Cósmica (`StreamingAssets/Audio/BGM/*.mp4`).
        /// </summary>
        private static readonly RadioTrackDef[] OfficialRadioCatalog =
        {
            // === 18 TRILHAS PADRÃO OFICIAIS DO JOGO (Resources/Audio/BGM/*.ogg) ===
            new RadioTrackDef("bgm_login_v1", GameBgmTrack.Login, BgmRadioCategory.ShipAndSpace, "Ecos do Despertar", "Tela de Login"),
            new RadioTrackDef("bgm_mainmenu", GameBgmTrack.MainMenu, BgmRadioCategory.ShipAndSpace, "Crônicas do Éter Partido", "Menu Principal"),
            new RadioTrackDef("bgm_khardun", GameBgmTrack.KharDunDesert, BgmRadioCategory.Calm, "Areias de Khar-Dûn", "Fase 1 · Cratera da Nave"),
            new RadioTrackDef("bgm_tension_dungeon_v3", GameBgmTrack.DarkCavernAbyss, BgmRadioCategory.Dark, "Ecos do Abismo", "Cavernas & Masmorras"),
            new RadioTrackDef("bgm_mothership", GameBgmTrack.MotherShip, BgmRadioCategory.ShipAndSpace, "Santuário da Nave-Mãe", "Convés da Tripulação"),
            new RadioTrackDef("bgm_ground_hangar_v2", GameBgmTrack.TerraNovaBase, BgmRadioCategory.Nature, "Hangar de Terra Nova", "Base & Hangar Terrestre"),
            new RadioTrackDef("bgm_tactical_combat", GameBgmTrack.TacticalCombat, BgmRadioCategory.Combat, "Confronto Tático", "Combate Terrestre"),
            new RadioTrackDef("bgm_boss_battle_v1", GameBgmTrack.BossBattle, BgmRadioCategory.Combat, "Fúria do Colosso I", "Batalha de Chefe I"),
            new RadioTrackDef("bgm_boss_battle_v3", GameBgmTrack.BossBattle, BgmRadioCategory.Combat, "Fúria do Colosso II", "Batalha de Chefe II"),
            new RadioTrackDef("bgm_space_exploration_v1", GameBgmTrack.CosmicStarMap, BgmRadioCategory.ShipAndSpace, "Deriva Cósmica I", "Exploração Espacial I"),
            new RadioTrackDef("bgm_space_exploration_v2", GameBgmTrack.CosmicStarMap, BgmRadioCategory.ShipAndSpace, "Deriva Cósmica II", "Exploração Espacial II"),
            new RadioTrackDef("bgm_space_exploration_v3", GameBgmTrack.CosmicStarMap, BgmRadioCategory.ShipAndSpace, "Deriva Cósmica III", "Exploração Espacial III"),
            new RadioTrackDef("bgm_space_combat_v4", GameBgmTrack.SpaceCombat, BgmRadioCategory.Combat, "Batalha Estelar I", "Combate Espacial I"),
            new RadioTrackDef("bgm_space_combat_v5", GameBgmTrack.SpaceCombat, BgmRadioCategory.Combat, "Batalha Estelar II", "Combate Espacial II"),
            new RadioTrackDef("bgm_vaelmora", GameBgmTrack.VaelMora, BgmRadioCategory.Nature, "Templo de Vael-Mora", "Fase 2 · Guardião do Tempo"),
            new RadioTrackDef("bgm_ferrum_ix", GameBgmTrack.FerrumIX, BgmRadioCategory.Dark, "Fornalha de Ferrum-IX", "Planeta Industrial"),
            new RadioTrackDef("bgm_miragem_vidro", GameBgmTrack.MiragemDeVidro, BgmRadioCategory.Calm, "Oráculo de Vidro", "Miragem de Vidro"),
            new RadioTrackDef("bgm_no_zero", GameBgmTrack.NoZero, BgmRadioCategory.Dark, "Horizonte do Nó Zero", "Fronteira Quântica"),
            new RadioTrackDef("bgm_aurea_nexo", GameBgmTrack.AureaNexo, BgmRadioCategory.Calm, "Sinfonia de Áurea-Nexo", "Capital Estelar · 9 Distritos"),
            new RadioTrackDef("bgm_dream_world", GameBgmTrack.DreamWorld, BgmRadioCategory.Calm, "Véu Onírico de ANU", "Mundo dos Sonhos · Ilhas Etéreas"),
            new RadioTrackDef("bgm_selva_vyr", GameBgmTrack.SelvaVyr, BgmRadioCategory.Nature, "Selva Venenosa de Vyr", "Capítulo VI - Copa-Mãe"),

            // === 27 TRILHAS EXTRAS DA RÁDIO CÓSMICA (StreamingAssets/Audio/BGM/*.mp4) ===
            new RadioTrackDef("login", GameBgmTrack.Login, BgmRadioCategory.ShipAndSpace, "Ecos de ANU", "Rádio · Login & Menu"),
            new RadioTrackDef("epic", GameBgmTrack.CosmicStarMap, BgmRadioCategory.ShipAndSpace, "Ascensão Cósmica", "Rádio · Mapa Estelar"),
            new RadioTrackDef("fase1-deserto", GameBgmTrack.KharDunDesert, BgmRadioCategory.Calm, "Dunas de Khar-Dûn", "Rádio · Cratera"),
            new RadioTrackDef("dentrodanave", GameBgmTrack.MotherShip, BgmRadioCategory.ShipAndSpace, "Convés Estelar", "Rádio · Nave-Mãe"),
            new RadioTrackDef("Throne_of_the_Colossus", GameBgmTrack.BossBattle, BgmRadioCategory.Combat, "Throne of the Colossus", "Rádio · Batalha de Chefe"),
            new RadioTrackDef("batalha1", GameBgmTrack.TacticalCombat, BgmRadioCategory.Combat, "Horizonte de Guerra", "Combate Tático I"),
            new RadioTrackDef("batalha2", GameBgmTrack.TacticalCombat, BgmRadioCategory.Combat, "Titan's Final Hour", "Combate Tático II"),
            new RadioTrackDef("batalha3", GameBgmTrack.TacticalCombat, BgmRadioCategory.Combat, "Choque Orbital", "Combate Tático III"),
            new RadioTrackDef("batalha4", GameBgmTrack.TacticalCombat, BgmRadioCategory.Combat, "Tempestade de Éter", "Combate Tático IV"),
            new RadioTrackDef("batalha5", GameBgmTrack.TacticalCombat, BgmRadioCategory.Combat, "Archon's Iron Hymn", "Combate Tático V"),
            new RadioTrackDef("batalha6", GameBgmTrack.TacticalCombat, BgmRadioCategory.Combat, "Siege of Khar-Dûn", "Combate Tático VI"),
            new RadioTrackDef("caverna1", GameBgmTrack.DarkCavernAbyss, BgmRadioCategory.Dark, "Abismo Cristalino", "Cavernas de Khar-Dûn"),
            new RadioTrackDef("DARK", GameBgmTrack.DarkCavernAbyss, BgmRadioCategory.Dark, "Escuridão Eterna I", "Planetas Abissais"),
            new RadioTrackDef("DARK2", GameBgmTrack.DarkCavernAbyss, BgmRadioCategory.Dark, "Escuridão Eterna II", "Fenda Profunda"),
            new RadioTrackDef("gothic", GameBgmTrack.DarkCavernAbyss, BgmRadioCategory.Dark, "Catedral do Vazio", "Santuário Gótico I"),
            new RadioTrackDef("gothic2", GameBgmTrack.DarkCavernAbyss, BgmRadioCategory.Dark, "Réquiem da Noite Eterna", "Santuário Gótico II"),
            new RadioTrackDef("Breath_of_the_Elder_Grove", GameBgmTrack.TerraNovaBase, BgmRadioCategory.Nature, "Breath of the Elder Grove", "Base Terra Nova"),
            new RadioTrackDef("ambiental", GameBgmTrack.TerraNovaBase, BgmRadioCategory.Nature, "Under the Celestial Canopy", "Ambiente Cósmico"),
            new RadioTrackDef("natural", GameBgmTrack.TerraNovaBase, BgmRadioCategory.Nature, "Pulso da Biosfera", "Natureza Alienígena I"),
            new RadioTrackDef("naturesa2", GameBgmTrack.TerraNovaBase, BgmRadioCategory.Nature, "Jardins de Cristal", "Natureza Alienígena II"),
            new RadioTrackDef("naturesa3", GameBgmTrack.TerraNovaBase, BgmRadioCategory.Nature, "Brisa de Terra Nova", "Natureza Alienígena III"),
            new RadioTrackDef("calma", GameBgmTrack.MotherShip, BgmRadioCategory.Calm, "Serenidade Estelar I", "Descanso & Nave"),
            new RadioTrackDef("calma2", GameBgmTrack.MotherShip, BgmRadioCategory.Calm, "Serenidade Estelar II", "Descanso & Nave"),
            new RadioTrackDef("CALMA3", GameBgmTrack.CosmicStarMap, BgmRadioCategory.Calm, "Nebulosa Silenciosa", "Espaço & Calma"),
            new RadioTrackDef("calma4", GameBgmTrack.TerraNovaBase, BgmRadioCategory.Calm, "Alvorada do Portador", "Descanso & Colônia"),
            new RadioTrackDef("calma5", GameBgmTrack.CosmicStarMap, BgmRadioCategory.Calm, "Deriva das Estrelas", "Espaço & Nave"),
            new RadioTrackDef("calma6", GameBgmTrack.MotherShip, BgmRadioCategory.Calm, "Silêncio do Horizonte", "Descanso & Nave")
        };

        /// <summary>
        /// Pools padrão oficiais de cada ambiente/contexto do jogo (100% usando as 18 novas faixas).
        /// Ambientes com 2+ versões (BossBattle, CosmicStarMap, SpaceCombat) sorteiam automaticamente via Shuffle-Bag anti-repetição!
        /// </summary>
        private static readonly Dictionary<GameBgmTrack, string[]> ZoneTrackPools = new Dictionary<GameBgmTrack, string[]>
        {
            { GameBgmTrack.Login,          new[] { "bgm_login_v1" } },
            { GameBgmTrack.MainMenu,       new[] { "bgm_mainmenu" } },
            { GameBgmTrack.KharDunDesert,  new[] { "bgm_khardun" } },
            { GameBgmTrack.DarkCavernAbyss,new[] { "bgm_tension_dungeon_v3" } },
            { GameBgmTrack.MotherShip,     new[] { "bgm_mothership" } },
            { GameBgmTrack.TerraNovaBase,  new[] { "bgm_ground_hangar_v2" } },
            { GameBgmTrack.TacticalCombat, new[] { "bgm_tactical_combat" } },
            { GameBgmTrack.BossBattle,     new[] { "bgm_boss_battle_v1", "bgm_boss_battle_v3" } },
            { GameBgmTrack.CosmicStarMap,  new[] { "bgm_space_exploration_v1", "bgm_space_exploration_v2", "bgm_space_exploration_v3" } },
            { GameBgmTrack.SpaceCombat,    new[] { "bgm_space_combat_v4", "bgm_space_combat_v5" } },
            { GameBgmTrack.VaelMora,       new[] { "bgm_vaelmora" } },
            { GameBgmTrack.FerrumIX,       new[] { "bgm_ferrum_ix" } },
            { GameBgmTrack.MiragemDeVidro, new[] { "bgm_miragem_vidro" } },
            { GameBgmTrack.NoZero,         new[] { "bgm_no_zero" } },
            { GameBgmTrack.AureaNexo,       new[] { "bgm_aurea_nexo" } },
            { GameBgmTrack.DreamWorld,      new[] { "bgm_dream_world" } },
            { GameBgmTrack.SelvaVyr,        new[] { "bgm_selva_vyr" } },
            { GameBgmTrack.FendaDestrocos,  new[] { "bgm_space_exploration_v2", "bgm_tension_dungeon_v3" } },
            { GameBgmTrack.EclipsePerpetuo, new[] { "bgm_dream_world", "bgm_no_zero" } },
            { GameBgmTrack.MarDeNevoa,      new[] { "bgm_space_combat_v4", "bgm_tension_dungeon_v3" } },
            { GameBgmTrack.CoracaoAnu,      new[] { "bgm_boss_battle_v1", "bgm_boss_battle_v3" } },
            { GameBgmTrack.PortoLivreAnu,   new[] { "bgm_aurea_nexo", "bgm_mothership" } },
            { GameBgmTrack.PlanetaryConquest, new[] { "bgm_tactical_combat", "bgm_space_combat_v4", "bgm_space_combat_v5" } },
            { GameBgmTrack.ArchonBase,        new[] { "bgm_tension_dungeon_v3", "bgm_ferrum_ix" } },
            { GameBgmTrack.SecretPlanets,     new[] { "bgm_dream_world", "bgm_miragem_vidro" } }
        };

        private readonly Dictionary<GameBgmTrack, List<string>> _zoneShuffleBags = new Dictionary<GameBgmTrack, List<string>>();
        private readonly Dictionary<GameBgmTrack, string> _zoneLastPlayedStem = new Dictionary<GameBgmTrack, string>();
        private readonly List<string> _playlistShuffleBag = new List<string>();
        private readonly System.Random _shuffleRng = new System.Random();

        private AudioSource _bgmSourceA;
        private AudioSource _bgmSourceB;
        private AudioSource _bgmVideoAudioSource;
        private VideoPlayer _bgmVideoPlayer;
        private RenderTexture _bgmVideoRt;
        private AudioSource _sfxSource;
        private bool _usingSourceA = true;
        private bool _sceneHooked;
        private bool _playingVideoBgm;
        private bool _videoPrepared;
        private bool _audioClipPlaybackStarted;
        private float _audioClipTrackStartRealtime;
        private string _activeVideoPath = string.Empty;
        private float _currentVideoAspect = 1f;

        private float _crossfadeProgress = 1f;
        private bool _waitingVideoPrepareForCrossfade;
        private bool _fadingOutToNone;
        private bool _fadingOutVideoToClip;
        private float _gainA;
        private float _gainB;
        private float _gainVideo;
        private float _fadeStartGainA;
        private float _fadeStartGainB;
        private float _fadeStartGainVideo;
        private bool _bgmSuspended;
        private bool _rtsBgmSuspended;
        private bool _playerPaused;
        private bool _shuffleEnabled;
        private float _lastObservedMusicVolume = -1f;
        private bool _lastObservedMusicMuted;
        private readonly Dictionary<GameBgmTrack, AudioClip> _bgmCache = new Dictionary<GameBgmTrack, AudioClip>();
        private readonly Dictionary<string, AudioClip> _bgmStemCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<GameSfxKind, AudioClip> _sfxCache = new Dictionary<GameSfxKind, AudioClip>();

        public GameBgmTrack CurrentBgm { get; private set; } = GameBgmTrack.None;
        public GameBgmTrack RequestedZoneTrack { get; private set; } = GameBgmTrack.MainMenu;
        public bool IsManualTrackOverrideActive { get; private set; }
        public bool IsPlayerPaused => _playerPaused;
        public bool IsShuffleEnabled => _shuffleEnabled;
        public string CurrentEntryId { get; private set; } = string.Empty;
        public string CurrentFileStem { get; private set; } = string.Empty;
        public string CurrentTrackTitle { get; private set; } = string.Empty;
        public string CurrentTrackSubtitle { get; private set; } = string.Empty;
        public bool IsCurrentTrackVideo => _playingVideoBgm && _bgmVideoRt != null;
        public bool IsVideoFrameReady => _playingVideoBgm && _videoPrepared && _bgmVideoRt != null;
        public Texture CurrentVideoTexture => _playingVideoBgm ? _bgmVideoRt : null;
        public float CurrentVideoAspect => _currentVideoAspect;
        public bool IsInitialized { get; private set; }
        private bool IsAnyBgmSuspended => _bgmSuspended || _rtsBgmSuspended;
        public bool IsBgmSuspended => IsAnyBgmSuspended;
        public bool IsRtsBgmSuspended => _rtsBgmSuspended;
        public float MusicVolume
        {
            get
            {
                GameSettingsManager.EnsureLoaded();
                float v = GameSettingsManager.MusicVolume;
                return float.IsNaN(v) ? 0f : Mathf.Clamp01(v);
            }
        }
        public bool IsMusicMuted => MusicVolume <= 0.001f;
        public bool HasActiveAudioOrVideoBgm => CurrentBgm != GameBgmTrack.None && !IsAnyBgmSuspended && !_playerPaused && MusicVolume > 0.001f;
        public AudioSource ActiveBgmSource => _playingVideoBgm ? _bgmVideoAudioSource : (_usingSourceA ? _bgmSourceA : _bgmSourceB);

        public event Action OnTrackChanged;
        public event Action<float> OnMusicVolumeChanged;

        public void SetMusicVolume(float normalizedVolume)
        {
            EnsureInitialized();
            float clamped = float.IsNaN(normalizedVolume) ? 0f : Mathf.Clamp01(normalizedVolume);
            GameSettingsManager.SetMusicVolume(clamped);
            SyncVolumes();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapGlobal()
        {
            var mgr = EnsureGlobal();
            if (mgr != null)
            {
                EnsureAudioListener();
                if (!Application.isBatchMode)
                    BgmMusicPlayerOverlay.Ensure(mgr);
            }
        }

        /// <summary>
        /// Garante uma única instância global persistente (`DontDestroyOnLoad`) do `GameAudioManager`
        /// e ao menos 1 `AudioListener` ativo na cena atual.
        /// </summary>
        public static GameAudioManager EnsureGlobal()
        {
            if (Instance != null)
            {
                Instance.EnsureInitialized();
                if (Application.isPlaying) EnsureAudioListener();
                return Instance;
            }

            var existing = FindFirstObjectByType<GameAudioManager>();
            if (existing != null)
            {
                existing.EnsureInitialized();
                if (Application.isPlaying && existing.transform.parent == null)
                    DontDestroyOnLoad(existing.gameObject);
                if (Application.isPlaying) EnsureAudioListener();
                return existing;
            }

            var go = new GameObject("PD_GameAudioManager");
            if (Application.isPlaying)
                DontDestroyOnLoad(go);
            var mgr = go.AddComponent<GameAudioManager>();
            mgr.EnsureInitialized();
            if (Application.isPlaying) EnsureAudioListener();
            return mgr;
        }

        /// <summary>
        /// Garante exatamente 1 `AudioListener` ativo na cena atual (anexado à `Main Camera` sempre que existir).
        /// Sem um `AudioListener` ativo, a engine FMOD da Unity silencia 100% de BGM, SFX, Vozes e Vídeos.
        /// </summary>
        /// <summary>`??` não detecta o fake-null de GetComponent no Editor (set_enabled lançava MissingComponentException): checagem explícita.</summary>
        private static AudioListener GetOrAddListener(GameObject go)
        {
            var l = go.GetComponent<AudioListener>();
            if (l == null) l = go.AddComponent<AudioListener>();
            return l;
        }

        public static AudioListener EnsureAudioListener(Camera preferredCamera = null)
        {
            var listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            // Se já existe um listener em uma câmera real e também um fallback no PD_GameAudioManager, remove o fallback.
            AudioListener fallbackOnManager = Instance != null ? Instance.GetComponent<AudioListener>() : null;
            Camera targetCam = preferredCamera != null ? preferredCamera : Camera.main;
            if (targetCam == null)
                targetCam = FindFirstObjectByType<Camera>();

            if (fallbackOnManager != null && targetCam != null && targetCam.gameObject != Instance.gameObject)
            {
                var camListener = GetOrAddListener(targetCam.gameObject);
                camListener.enabled = true;
                if (Application.isPlaying) Destroy(fallbackOnManager);
                else DestroyImmediate(fallbackOnManager);
                listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            }

            if (listeners != null && listeners.Length > 0)
            {
                AudioListener chosen = null;
                for (int i = 0; i < listeners.Length; i++)
                {
                    if (listeners[i] != null && listeners[i].enabled)
                    {
                        chosen = listeners[i];
                        break;
                    }
                }
                if (chosen == null)
                {
                    chosen = listeners[0];
                    if (chosen != null) chosen.enabled = true;
                }
                for (int i = 0; i < listeners.Length; i++)
                {
                    if (listeners[i] != null && listeners[i] != chosen && listeners[i].enabled)
                        listeners[i].enabled = false;
                }
                return chosen;
            }

            if (targetCam != null)
            {
                var camListener = GetOrAddListener(targetCam.gameObject);
                camListener.enabled = true;
                return camListener;
            }

            if (Instance != null)
            {
                var fallback = GetOrAddListener(Instance.gameObject);
                fallback.enabled = true;
                return fallback;
            }

            return null;
        }

        public bool IsManagedSource(AudioSource src)
        {
            return src != null && (src == _bgmSourceA || src == _bgmSourceB || src == _bgmVideoAudioSource || src == _sfxSource);
        }

        public void EnsureInitialized()
        {
            if (IsInitialized) return;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(this);
                return;
            }
            Instance = this;

            _bgmSourceA = CreateSource("BGM_ChannelA", loop: true);
            _bgmSourceB = CreateSource("BGM_ChannelB", loop: true);
            _bgmVideoAudioSource = CreateSource("BGM_VideoAudioChannel", loop: true);
            _sfxSource = CreateSource("SFX_OneShotChannel", loop: false);

            GameSettingsManager.EnsureLoaded();
            GameSettingsManager.OnSettingsChanged -= SyncVolumes;
            GameSettingsManager.OnSettingsChanged += SyncVolumes;
            if (!_sceneHooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.sceneUnloaded += OnSceneUnloaded;
                _sceneHooked = true;
            }
            SyncVolumes();

            IsInitialized = true;
        }

        private static bool IsRtsSceneName(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            return string.Equals(sceneName, PlanetaryConquestSceneName, StringComparison.OrdinalIgnoreCase)
                || sceneName.StartsWith(SquadBattleRuntimeScenePrefix, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAnyRtsSceneLoaded(Scene? excludedScene = null)
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (excludedScene.HasValue && s == excludedScene.Value)
                    continue;
                if (s.IsValid() && s.isLoaded && IsRtsSceneName(s.name))
                    return true;
            }
            return false;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureAudioListener();
            // SquadBattleLauncher suspends BGM before loading Scene_PlanetaryConquest additively;
            // only clear _rtsBgmSuspended when entering a non-RTS scene without any active RTS scene remaining.
            if (_rtsBgmSuspended && !IsRtsSceneName(scene.name))
            {
                if (mode == LoadSceneMode.Single || !IsAnyRtsSceneLoaded())
                    SetRtsBgmSuspended(false);
            }
            SyncVolumes();
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (_rtsBgmSuspended && IsRtsSceneName(scene.name) && !IsAnyRtsSceneLoaded(scene))
                SetRtsBgmSuspended(false);
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= SyncVolumes;
            if (_sceneHooked)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                _sceneHooked = false;
            }
            if (_bgmVideoPlayer != null)
            {
                _bgmVideoPlayer.Stop();
            }
            if (_bgmVideoRt != null)
            {
                _bgmVideoRt.Release();
                if (Application.isPlaying) Destroy(_bgmVideoRt);
                else DestroyImmediate(_bgmVideoRt);
                _bgmVideoRt = null;
            }
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateSource(string childName, bool loop)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.mute = false;
            return src;
        }

        private void EnsureBgmVideoPlayer()
        {
            if (_bgmVideoRt == null)
            {
                // Capas musicais oficiais do Gemini são quadradas 1:1 — 384x384 dá nitidez AAA com VRAM mínima.
                _bgmVideoRt = new RenderTexture(384, 384, 0, RenderTextureFormat.ARGB32)
                {
                    name = "PD_BgmVideoPreviewRT",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                _bgmVideoRt.Create();
            }

            if (_bgmVideoPlayer == null)
            {
                var vpGo = new GameObject("BGM_VideoPlayer");
                vpGo.transform.SetParent(transform, false);
                _bgmVideoPlayer = vpGo.AddComponent<VideoPlayer>();
                _bgmVideoPlayer.playOnAwake = false;
                _bgmVideoPlayer.isLooping = false;
                _bgmVideoPlayer.skipOnDrop = true;
                _bgmVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
                _bgmVideoPlayer.targetTexture = _bgmVideoRt;
                _bgmVideoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                _bgmVideoPlayer.controlledAudioTrackCount = 1;
                _bgmVideoPlayer.EnableAudioTrack(0, true);
                _bgmVideoPlayer.SetTargetAudioSource(0, _bgmVideoAudioSource);
                _bgmVideoPlayer.prepareCompleted += OnBgmVideoPrepared;
                _bgmVideoPlayer.loopPointReached += OnBgmVideoLoopPointReached;
                _bgmVideoPlayer.errorReceived += OnBgmVideoError;
            }
        }

        private void OnBgmVideoPrepared(VideoPlayer vp)
        {
            _videoPrepared = true;
            _waitingVideoPrepareForCrossfade = false;
            if (vp != null && vp.height > 0)
                _currentVideoAspect = Mathf.Clamp((float)vp.width / vp.height, 0.5f, 2.5f);
            if (!_playingVideoBgm) return;
            vp.Play();
            if (IsAnyBgmSuspended || _playerPaused)
            {
                vp.Pause();
                if (_bgmVideoAudioSource != null) _bgmVideoAudioSource.Pause();
            }
            SyncVolumes();
            OnTrackChanged?.Invoke();
        }

        private void OnBgmVideoLoopPointReached(VideoPlayer vp)
        {
            if (!_playingVideoBgm || IsAnyBgmSuspended || _playerPaused) return;
            if (IsManualTrackOverrideActive)
            {
                NextPlayerTrack();
                return;
            }

            // No modo automático por ambiente, avança para a próxima faixa do pool da zona (ex.: batalha1 -> batalha6 -> ...)
            if (TryAdvanceZonePoolTrack(RequestedZoneTrack))
                return;

            // Se só houver 1 faixa disponível, reinicia suavemente
            if (vp != null)
            {
                vp.time = 0d;
                vp.Play();
            }
        }

        private void OnBgmVideoError(VideoPlayer vp, string message)
        {
            Debug.LogWarning($"[GameAudioManager] Erro ao reproduzir vídeo BGM '{_activeVideoPath}': {message}");
            if (!_playingVideoBgm)
            {
                StopVideoBgmInternal();
                return;
            }
            _playingVideoBgm = false;
            _videoPrepared = false;
            _waitingVideoPrepareForCrossfade = false;
            _activeVideoPath = string.Empty;
            if (CurrentBgm != GameBgmTrack.None)
                StartAudioClipBgm(CurrentBgm, immediate: false);
        }

        private void StopVideoBgmInternal()
        {
            _playingVideoBgm = false;
            _videoPrepared = false;
            _waitingVideoPrepareForCrossfade = false;
            _fadingOutVideoToClip = false;
            _gainVideo = 0f;
            _fadeStartGainVideo = 0f;
            _activeVideoPath = string.Empty;
            if (_bgmVideoPlayer != null && (_bgmVideoPlayer.isPlaying || _bgmVideoPlayer.isPrepared))
                _bgmVideoPlayer.Stop();
            if (_bgmVideoAudioSource != null)
            {
                _bgmVideoAudioSource.volume = 0f;
                if (_bgmVideoAudioSource.isPlaying) _bgmVideoAudioSource.Stop();
            }
        }

        public void SetBgmSuspended(bool suspended)
        {
            if (_bgmSuspended == suspended) return;
            _bgmSuspended = suspended;
            if (!IsInitialized) return;

            ApplyPlaybackPauseState();
        }

        /// <summary>
        /// Suspende ou retoma o BGM exclusivamente para o modo RTS, pausando explicitamente `_bgmVideoPlayer`
        /// além de `_bgmVideoAudioSource` para impedir decodificação silenciosa em segundo plano e dessincronização ao sair.
        /// </summary>
        public void SetRtsBgmSuspended(bool suspended)
        {
            if (_rtsBgmSuspended == suspended) return;
            _rtsBgmSuspended = suspended;
            if (suspended)
            {
                if (_bgmVideoPlayer != null && (_bgmVideoPlayer.isPlaying || (_videoPrepared && !_bgmVideoPlayer.isPaused)))
                    _bgmVideoPlayer.Pause();
                if (_bgmVideoAudioSource != null)
                {
                    _bgmVideoAudioSource.volume = 0f;
                    if (_bgmVideoAudioSource.isPlaying) _bgmVideoAudioSource.Pause();
                }
            }
            if (!IsInitialized) return;

            ApplyPlaybackPauseState();
        }

        public void TogglePlayerPause()
        {
            EnsureInitialized();
            _playerPaused = !_playerPaused;
            ApplyPlaybackPauseState();
            OnTrackChanged?.Invoke();
        }

        public void SetPlayerPaused(bool paused)
        {
            EnsureInitialized();
            if (_playerPaused == paused) return;
            _playerPaused = paused;
            ApplyPlaybackPauseState();
            OnTrackChanged?.Invoke();
        }

        private void ApplyPlaybackPauseState()
        {
            bool shouldSilence = IsAnyBgmSuspended || _playerPaused;
            if (shouldSilence)
            {
                if (_bgmSourceA != null) { _bgmSourceA.volume = 0f; if (_bgmSourceA.isPlaying) _bgmSourceA.Pause(); }
                if (_bgmSourceB != null) { _bgmSourceB.volume = 0f; if (_bgmSourceB.isPlaying) _bgmSourceB.Pause(); }
                if (_bgmVideoAudioSource != null) { _bgmVideoAudioSource.volume = 0f; if (_bgmVideoAudioSource.isPlaying) _bgmVideoAudioSource.Pause(); }
                if (_bgmVideoPlayer != null && (_bgmVideoPlayer.isPlaying || (_videoPrepared && !_bgmVideoPlayer.isPaused)))
                    _bgmVideoPlayer.Pause();
            }
            else
            {
                if (_playingVideoBgm)
                {
                    // Retoma AudioSource antes do VideoPlayer para manter o relógio A/V sincronizado.
                    if (_bgmVideoAudioSource != null && Application.isPlaying && !_bgmVideoAudioSource.isPlaying)
                        _bgmVideoAudioSource.UnPause();
                    if (_bgmVideoPlayer != null && _videoPrepared && Application.isPlaying && !_bgmVideoPlayer.isPlaying)
                        _bgmVideoPlayer.Play();
                    if ((_crossfadeProgress < 1f || _waitingVideoPrepareForCrossfade) && Application.isPlaying)
                    {
                        if (_bgmSourceA != null && _bgmSourceA.clip != null && _fadeStartGainA > 0.001f && !_bgmSourceA.isPlaying)
                            _bgmSourceA.UnPause();
                        if (_bgmSourceB != null && _bgmSourceB.clip != null && _fadeStartGainB > 0.001f && !_bgmSourceB.isPlaying)
                            _bgmSourceB.UnPause();
                    }
                }
                else
                {
                    AudioSource active = _usingSourceA ? _bgmSourceA : _bgmSourceB;
                    AudioSource fading = _usingSourceA ? _bgmSourceB : _bgmSourceA;
                    if (!_fadingOutToNone && active != null && active.clip != null && CurrentBgm != GameBgmTrack.None && Application.isPlaying)
                    {
                        if (!active.isPlaying) active.UnPause();
                        if (!active.isPlaying) active.Play();
                    }
                    if (_crossfadeProgress < 1f && (CurrentBgm != GameBgmTrack.None || _fadingOutToNone) && Application.isPlaying)
                    {
                        float activeStartGain = _usingSourceA ? _fadeStartGainA : _fadeStartGainB;
                        float fadingStartGain = _usingSourceA ? _fadeStartGainB : _fadeStartGainA;
                        if (_fadingOutToNone && active != null && active.clip != null && activeStartGain > 0.001f && !active.isPlaying)
                            active.UnPause();
                        if (fading != null && fading.clip != null && fadingStartGain > 0.001f && !fading.isPlaying)
                            fading.UnPause();
                        if (_fadingOutVideoToClip)
                        {
                            if (_bgmVideoAudioSource != null && !_bgmVideoAudioSource.isPlaying)
                                _bgmVideoAudioSource.UnPause();
                            if (_bgmVideoPlayer != null && _videoPrepared && !_bgmVideoPlayer.isPlaying)
                                _bgmVideoPlayer.Play();
                        }
                    }
                }
                SyncVolumes();
            }
        }

        private void CaptureFadeStartGains()
        {
            _fadeStartGainA = _gainA;
            _fadeStartGainB = _gainB;
            _fadeStartGainVideo = _gainVideo;
        }

        private static float ComputeEqualPowerGain(float start, float target, float fadeIn, float fadeOut)
        {
            if (target > start)
                return Mathf.Lerp(start, target, fadeIn);
            if (target < start)
                return Mathf.Lerp(target, start, fadeOut);
            return target;
        }

        public void SyncVolumes()
        {
            float rawMusicVol = GameSettingsManager.MusicVolume;
            rawMusicVol = float.IsNaN(rawMusicVol) ? 0f : Mathf.Clamp01(rawMusicVol);
            bool musicMuted = rawMusicVol <= 0.001f;
            float mVol = (IsAnyBgmSuspended || _playerPaused) ? 0f : rawMusicVol;
            float sVol = GameSettingsManager.SfxVolume;
            if (_sfxSource != null) _sfxSource.volume = sVol;

            if (_waitingVideoPrepareForCrossfade)
            {
                _gainA = _fadeStartGainA;
                _gainB = _fadeStartGainB;
                _gainVideo = 0f;
            }
            else
            {
                float t = Mathf.Clamp01(_crossfadeProgress);
                float halfPi = Mathf.PI * 0.5f;
                float fadeIn = Mathf.Sin(t * halfPi);
                float fadeOut = Mathf.Cos(t * halfPi);

                float targetA = 0f;
                float targetB = 0f;
                float targetVideo = 0f;
                if (!_fadingOutToNone)
                {
                    if (_playingVideoBgm) targetVideo = 1f;
                    else if (_usingSourceA) targetA = 1f;
                    else targetB = 1f;
                }

                if (t >= 1f)
                {
                    _gainA = targetA;
                    _gainB = targetB;
                    _gainVideo = targetVideo;
                }
                else
                {
                    _gainA = ComputeEqualPowerGain(_fadeStartGainA, targetA, fadeIn, fadeOut);
                    _gainB = ComputeEqualPowerGain(_fadeStartGainB, targetB, fadeIn, fadeOut);
                    _gainVideo = ComputeEqualPowerGain(_fadeStartGainVideo, targetVideo, fadeIn, fadeOut);
                }
            }

            if (_bgmVideoAudioSource != null) _bgmVideoAudioSource.volume = mVol * _gainVideo;
            if (_bgmSourceA != null) _bgmSourceA.volume = mVol * _gainA;
            if (_bgmSourceB != null) _bgmSourceB.volume = mVol * _gainB;

            bool hadPrevious = _lastObservedMusicVolume >= 0f;
            bool volumeChanged = !hadPrevious
                || Mathf.Abs(rawMusicVol - _lastObservedMusicVolume) > 0.0005f
                || musicMuted != _lastObservedMusicMuted;
            if (volumeChanged)
            {
                _lastObservedMusicVolume = rawMusicVol;
                _lastObservedMusicMuted = musicMuted;
                if (hadPrevious)
                    OnMusicVolumeChanged?.Invoke(rawMusicVol);
            }
        }

        public void ToggleShuffle()
        {
            EnsureInitialized();
            _shuffleEnabled = !_shuffleEnabled;
            OnTrackChanged?.Invoke();
        }

        public void SetShuffleEnabled(bool enabled)
        {
            EnsureInitialized();
            if (_shuffleEnabled == enabled) return;
            _shuffleEnabled = enabled;
            OnTrackChanged?.Invoke();
        }

        /// <summary>Retorna a lista de stems oficiais configurados no pool de uma zona.</summary>
        public static string[] GetZonePoolStems(GameBgmTrack zone)
        {
            if (ZoneTrackPools.TryGetValue(zone, out var pool) && pool != null)
                return (string[])pool.Clone();
            return Array.Empty<string>();
        }

        /// <summary>
        /// Sorteia a próxima versão de uma zona com múltiplas faixas usando Shuffle-Bag (Fisher-Yates) sem repetição:
        /// garante que todas as versões toquem antes de reembaralhar e nunca repete a mesma versão duas vezes seguidas.
        /// </summary>
        private string DrawNextZoneStem(GameBgmTrack zone)
        {
            if (!ZoneTrackPools.TryGetValue(zone, out var pool) || pool == null || pool.Length == 0)
                return GetBgmFileStem(zone);

            if (pool.Length == 1)
            {
                _zoneLastPlayedStem[zone] = pool[0];
                return pool[0];
            }

            if (!_zoneShuffleBags.TryGetValue(zone, out var bag) || bag == null)
            {
                bag = new List<string>(pool.Length);
                _zoneShuffleBags[zone] = bag;
            }

            if (bag.Count == 0)
            {
                for (int i = 0; i < pool.Length; i++)
                    bag.Add(pool[i]);

                // Fisher-Yates shuffle
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int j = _shuffleRng.Next(i + 1);
                    string tmp = bag[i];
                    bag[i] = bag[j];
                    bag[j] = tmp;
                }

                // Evita repetir a última faixa tocada na virada do saco
                if (_zoneLastPlayedStem.TryGetValue(zone, out string last) &&
                    !string.IsNullOrEmpty(last) &&
                    bag.Count > 1 &&
                    string.Equals(bag[0], last, StringComparison.OrdinalIgnoreCase))
                {
                    int swapIdx = 1 + _shuffleRng.Next(bag.Count - 1);
                    string tmp = bag[0];
                    bag[0] = bag[swapIdx];
                    bag[swapIdx] = tmp;
                }
            }

            string picked = bag[0];
            bag.RemoveAt(0);
            _zoneLastPlayedStem[zone] = picked;
            return picked;
        }

        /// <summary>
        /// Chamada automática pelos controladores de ambiente/cena.
        /// Se o jogador tiver escolhido uma música manualmente na Rádio Cósmica, respeita a escolha do jogador
        /// (exceto quando `track == GameBgmTrack.None`, ex.: vídeo do Prólogo / cutscene).
        /// </summary>
        public void PlayBgm(GameBgmTrack track, bool immediate = false)
        {
            EnsureInitialized();
            if (Application.isPlaying)
                EnsureAudioListener();

            if (track == GameBgmTrack.None)
            {
                CurrentBgm = GameBgmTrack.None;
                IsManualTrackOverrideActive = false;
                CurrentEntryId = string.Empty;
                CurrentFileStem = string.Empty;
                CurrentTrackTitle = string.Empty;
                CurrentTrackSubtitle = string.Empty;
                _audioClipPlaybackStarted = false;

                bool hasAudibleClip =
                    (_bgmSourceA != null && _bgmSourceA.isPlaying && _gainA > 0.001f) ||
                    (_bgmSourceB != null && _bgmSourceB.isPlaying && _gainB > 0.001f);
                bool hasAudibleVideo =
                    (_playingVideoBgm || _fadingOutVideoToClip) && _videoPrepared && _gainVideo > 0.001f;

                if (immediate || !Application.isPlaying || (!hasAudibleClip && !hasAudibleVideo && !_fadingOutToNone))
                {
                    _fadingOutToNone = false;
                    _crossfadeProgress = 1f;
                    _gainA = 0f;
                    _gainB = 0f;
                    _fadeStartGainA = 0f;
                    _fadeStartGainB = 0f;
                    StopVideoBgmInternal();
                    if (_bgmSourceA != null) { _bgmSourceA.volume = 0f; _bgmSourceA.Stop(); }
                    if (_bgmSourceB != null) { _bgmSourceB.volume = 0f; _bgmSourceB.Stop(); }
                }
                else if (!_fadingOutToNone)
                {
                    CaptureFadeStartGains();
                    _waitingVideoPrepareForCrossfade = false;
                    if (_playingVideoBgm)
                    {
                        _playingVideoBgm = false;
                        if (_videoPrepared)
                            _fadingOutVideoToClip = true;
                        else
                            StopVideoBgmInternal();
                    }
                    else if (!hasAudibleVideo)
                    {
                        StopVideoBgmInternal();
                    }
                    _fadingOutToNone = true;
                    _crossfadeProgress = 0f;
                    SyncVolumes();
                }

                OnTrackChanged?.Invoke();
                return;
            }

            bool zoneChanged = RequestedZoneTrack != track;
            RequestedZoneTrack = track;
            if (IsManualTrackOverrideActive && !string.IsNullOrEmpty(CurrentEntryId))
                return;
            if (_playerPaused && CurrentBgm != GameBgmTrack.None && !string.IsNullOrEmpty(CurrentEntryId))
                return;

            // Se já está tocando (ou carregando) uma faixa válida pertencente a esta mesma zona, não reinicia!
            if (!zoneChanged && CurrentBgm == track && !string.IsNullOrEmpty(CurrentEntryId))
            {
                if (!Application.isPlaying)
                    return;
                if (_playingVideoBgm && _bgmVideoPlayer != null && (_bgmVideoPlayer.isPlaying || !_videoPrepared || IsAnyBgmSuspended || _playerPaused))
                    return;
                AudioSource currentActive = _usingSourceA ? _bgmSourceA : _bgmSourceB;
                bool clipStillStarting = currentActive != null && currentActive.clip != null &&
                    (currentActive.clip.loadState == AudioDataLoadState.Loading ||
                     (Time.unscaledTime - _audioClipTrackStartRealtime) < 1.5f);
                if (!_playingVideoBgm && ((currentActive != null && currentActive.isPlaying) || clipStillStarting || IsAnyBgmSuspended || _playerPaused))
                    return;
            }

            // Sempre sorteia nova versão (sem repetir) ao entrar em uma zona com 2+ versões!
            var entry = ResolveZoneEntry(track, drawNextFromBag: true);
            StartTrackInternal(
                entryId: entry.Id,
                fileStem: entry.FileStem,
                track: track,
                title: entry.Title,
                subtitle: entry.Subtitle,
                videoPath: entry.VideoFilePath,
                immediate: immediate);
        }

        public bool TryAdvanceZonePoolTrack(GameBgmTrack zone)
        {
            if (zone == GameBgmTrack.None) return false;
            if (!ZoneTrackPools.TryGetValue(zone, out var pool) || pool == null || pool.Length <= 1)
                return false;

            var nextEntry = ResolveZoneEntry(zone, drawNextFromBag: true);
            if (nextEntry == null || string.Equals(nextEntry.Id, CurrentEntryId, StringComparison.OrdinalIgnoreCase))
                return false;

            StartTrackInternal(
                entryId: nextEntry.Id,
                fileStem: nextEntry.FileStem,
                track: zone,
                title: nextEntry.Title,
                subtitle: nextEntry.Subtitle,
                videoPath: nextEntry.VideoFilePath,
                immediate: false,
                forceRestartIfSame: true);
            return true;
        }

        private BgmPlaylistEntry ResolveZoneEntry(GameBgmTrack zone, bool drawNextFromBag)
        {
            if (ZoneTrackPools.TryGetValue(zone, out var pool) && pool != null && pool.Length > 0)
            {
                string stem = drawNextFromBag
                    ? DrawNextZoneStem(zone)
                    : (_zoneLastPlayedStem.TryGetValue(zone, out string prev) && !string.IsNullOrEmpty(prev) ? prev : DrawNextZoneStem(zone));

                string mp4 = ResolveVideoPathByStem(stem);
                if (TryFindCatalogDef(stem, out var def))
                {
                    return new BgmPlaylistEntry
                    {
                        Id = "radio:" + def.FileStem.ToLowerInvariant(),
                        FileStem = def.FileStem,
                        Track = zone,
                        Category = def.Category,
                        Title = def.Title,
                        Subtitle = def.Subtitle,
                        VideoFilePath = mp4,
                        IsCustomFile = false
                    };
                }

                return new BgmPlaylistEntry
                {
                    Id = "radio:" + stem.ToLowerInvariant(),
                    FileStem = stem,
                    Track = zone,
                    Category = BgmRadioCategory.All,
                    Title = GetTrackTitle(zone),
                    Subtitle = GetTrackSubtitle(zone),
                    VideoFilePath = mp4,
                    IsCustomFile = false
                };
            }

            return new BgmPlaylistEntry
            {
                Id = GetTrackEntryId(zone),
                FileStem = GetBgmFileStem(zone),
                Track = zone,
                Category = BgmRadioCategory.All,
                Title = GetTrackTitle(zone),
                Subtitle = GetTrackSubtitle(zone),
                VideoFilePath = ResolveBgmVideoAbsolutePath(zone),
                IsCustomFile = false
            };
        }

        /// <summary>Seleciona uma trilha manualmente pelo Music Player (mantém tocando mesmo ao mudar de ambiente até voltar ao modo AUTO).</summary>
        public void SelectPlayerTrack(GameBgmTrack track)
        {
            if (track == GameBgmTrack.None) return;
            EnsureInitialized();
            IsManualTrackOverrideActive = true;
            _playerPaused = false;
            var entry = ResolveZoneEntry(track, drawNextFromBag: true);
            StartTrackInternal(
                entryId: entry.Id,
                fileStem: entry.FileStem,
                track: track,
                title: entry.Title,
                subtitle: entry.Subtitle,
                videoPath: entry.VideoFilePath,
                immediate: false,
                forceRestartIfSame: false);
        }

        /// <summary>Seleciona qualquer entrada da playlist (faixa oficial ou `.mp4` personalizado em StreamingAssets/Audio/BGM).</summary>
        public void SelectPlayerTrack(BgmPlaylistEntry entry)
        {
            if (entry == null) return;
            EnsureInitialized();
            IsManualTrackOverrideActive = true;
            _playerPaused = false;
            StartTrackInternal(
                entryId: entry.Id,
                fileStem: entry.FileStem,
                track: entry.Track,
                title: entry.Title,
                subtitle: entry.Subtitle,
                videoPath: entry.VideoFilePath,
                immediate: false,
                forceRestartIfSame: false);
        }

        /// <summary>Desativa o override manual e retorna imediatamente à música oficial do ambiente atual.</summary>
        public void SetAutoEnvironmentMode()
        {
            EnsureInitialized();
            IsManualTrackOverrideActive = false;
            _playerPaused = false;
            GameBgmTrack target = RequestedZoneTrack != GameBgmTrack.None ? RequestedZoneTrack : GameBgmTrack.MainMenu;
            var entry = ResolveZoneEntry(target, drawNextFromBag: true);
            StartTrackInternal(
                entryId: entry.Id,
                fileStem: entry.FileStem,
                track: target,
                title: entry.Title,
                subtitle: entry.Subtitle,
                videoPath: entry.VideoFilePath,
                immediate: false,
                forceRestartIfSame: false);
            OnTrackChanged?.Invoke();
        }

        public void NextPlayerTrack() => StepPlaylist(1);
        public void PreviousPlayerTrack() => StepPlaylist(-1);

        private void StepPlaylist(int delta)
        {
            var list = GetAvailablePlaylist();
            if (list.Count == 0) return;

            int idx = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Id, CurrentEntryId, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }

            if (_shuffleEnabled && list.Count > 1 && delta > 0)
            {
                if (_playlistShuffleBag.Count == 0)
                {
                    for (int i = 0; i < list.Count; i++)
                        _playlistShuffleBag.Add(list[i].Id);
                    for (int i = _playlistShuffleBag.Count - 1; i > 0; i--)
                    {
                        int j = _shuffleRng.Next(i + 1);
                        string tmp = _playlistShuffleBag[i];
                        _playlistShuffleBag[i] = _playlistShuffleBag[j];
                        _playlistShuffleBag[j] = tmp;
                    }
                    if (!string.IsNullOrEmpty(CurrentEntryId) &&
                        _playlistShuffleBag.Count > 1 &&
                        string.Equals(_playlistShuffleBag[0], CurrentEntryId, StringComparison.OrdinalIgnoreCase))
                    {
                        int swapIdx = 1 + _shuffleRng.Next(_playlistShuffleBag.Count - 1);
                        string tmp = _playlistShuffleBag[0];
                        _playlistShuffleBag[0] = _playlistShuffleBag[swapIdx];
                        _playlistShuffleBag[swapIdx] = tmp;
                    }
                }

                string nextId = _playlistShuffleBag[0];
                _playlistShuffleBag.RemoveAt(0);
                var picked = list.Find(e => string.Equals(e.Id, nextId, StringComparison.OrdinalIgnoreCase));
                if (picked != null)
                {
                    SelectPlayerTrack(picked);
                    return;
                }
            }

            int nextIdx = idx < 0 ? 0 : (idx + delta + list.Count) % list.Count;
            SelectPlayerTrack(list[nextIdx]);
        }

        /// <summary>
        /// Retorna a playlist completa da Rádio Cósmica: todas as 27 trilhas oficiais + quaisquer `.mp4` extras
        /// colocados pelo jogador em `StreamingAssets/Audio/BGM/`.
        /// </summary>
        public List<BgmPlaylistEntry> GetAvailablePlaylist(BgmRadioCategory categoryFilter = BgmRadioCategory.All)
        {
            var result = new List<BgmPlaylistEntry>(32);
            var knownStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < OfficialRadioCatalog.Length; i++)
            {
                var def = OfficialRadioCatalog[i];
                knownStems.Add(def.FileStem);
                if (categoryFilter != BgmRadioCategory.All && def.Category != categoryFilter)
                    continue;

                result.Add(new BgmPlaylistEntry
                {
                    Id = "radio:" + def.FileStem.ToLowerInvariant(),
                    FileStem = def.FileStem,
                    Track = def.Zone,
                    Category = def.Category,
                    Title = def.Title,
                    Subtitle = def.Subtitle,
                    VideoFilePath = ResolveVideoPathByStem(def.FileStem),
                    IsCustomFile = false
                });
            }

            // Também marca os nomes legados bgm_* para não duplicar caso existam
            foreach (GameBgmTrack tr in Enum.GetValues(typeof(GameBgmTrack)))
            {
                string legacy = GetBgmFileStem(tr);
                if (!string.IsNullOrEmpty(legacy)) knownStems.Add(legacy);
            }

            if (categoryFilter == BgmRadioCategory.All || categoryFilter == BgmRadioCategory.Custom)
            {
                string dir = ResolveBgmVideoDirectory();
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    try
                    {
                        string[] files = Directory.GetFiles(dir, "*.mp4", SearchOption.TopDirectoryOnly);
                        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < files.Length; i++)
                        {
                            string file = files[i];
                            string stem = Path.GetFileNameWithoutExtension(file);
                            if (string.IsNullOrEmpty(stem) || knownStems.Contains(stem)) continue;

                            result.Add(new BgmPlaylistEntry
                            {
                                Id = "custom:" + stem.ToLowerInvariant(),
                                FileStem = stem,
                                Track = GameBgmTrack.MainMenu,
                                Category = BgmRadioCategory.Custom,
                                Title = HumanizeCustomTrackName(stem),
                                Subtitle = "Trilha Personalizada (MP4)",
                                VideoFilePath = file,
                                IsCustomFile = true
                            });
                        }
                    }
                    catch
                    {
                        // StreamingAssets pode não ser enumerável diretamente em certas plataformas; mantém o catálogo oficial.
                    }
                }
            }

            return result;
        }

        private static bool TryFindCatalogDef(string stem, out RadioTrackDef found)
        {
            for (int i = 0; i < OfficialRadioCatalog.Length; i++)
            {
                if (string.Equals(OfficialRadioCatalog[i].FileStem, stem, StringComparison.OrdinalIgnoreCase))
                {
                    found = OfficialRadioCatalog[i];
                    return true;
                }
            }
            found = default;
            return false;
        }

        public static string ResolveVideoPathByStem(string stem)
        {
            if (string.IsNullOrEmpty(stem)) return string.Empty;
            string dir = ResolveBgmVideoDirectory();
            string candidate = Path.Combine(dir, stem + ".mp4");
            if (File.Exists(candidate)) return candidate;
            return string.Empty;
        }

        private void StartTrackInternal(
            string entryId,
            string fileStem,
            GameBgmTrack track,
            string title,
            string subtitle,
            string videoPath,
            bool immediate,
            bool forceRestartIfSame = false)
        {
            bool hasAudioResource = !string.IsNullOrEmpty(fileStem) && TryLoadBgmClipByStem(fileStem) != null;
            bool hasVideoFile = !hasAudioResource && Application.isPlaying && !string.IsNullOrEmpty(videoPath) && File.Exists(videoPath);

            if (!forceRestartIfSame && string.Equals(CurrentEntryId, entryId, StringComparison.OrdinalIgnoreCase))
            {
                if (_playingVideoBgm && hasVideoFile && _bgmVideoPlayer != null && (_bgmVideoPlayer.isPlaying || !_videoPrepared || IsAnyBgmSuspended || _playerPaused))
                    return;
                AudioSource currentActive = _usingSourceA ? _bgmSourceA : _bgmSourceB;
                if (!_playingVideoBgm && !hasVideoFile && ((currentActive != null && currentActive.isPlaying) || IsAnyBgmSuspended || _playerPaused))
                    return;
            }

            CurrentBgm = track;
            CurrentEntryId = entryId ?? string.Empty;
            CurrentFileStem = fileStem ?? string.Empty;
            CurrentTrackTitle = title ?? string.Empty;
            CurrentTrackSubtitle = subtitle ?? string.Empty;

            if (hasVideoFile)
            {
                _audioClipPlaybackStarted = false;
                StartVideoBgm(videoPath, immediate, forceRestartIfSame);
                OnTrackChanged?.Invoke();
                return;
            }

            if (!immediate && Application.isPlaying && _playingVideoBgm && _videoPrepared && _bgmVideoPlayer != null && _bgmVideoPlayer.isPlaying)
            {
                _fadingOutVideoToClip = true;
                _playingVideoBgm = false;
                _waitingVideoPrepareForCrossfade = false;
            }
            else if (!_fadingOutVideoToClip || immediate || !Application.isPlaying)
            {
                StopVideoBgmInternal();
            }

            bool shouldAutoRotate = IsManualTrackOverrideActive
                ? _shuffleEnabled
                : (ZoneTrackPools.TryGetValue(track, out var pool) && pool != null && pool.Length > 1);
            StartAudioClipBgm(track, fileStem, shouldLoop: !shouldAutoRotate, immediate: immediate, forceRestartIfSame: forceRestartIfSame);
            OnTrackChanged?.Invoke();
        }

        private void StartVideoBgm(string fullMp4Path, bool immediate, bool forceRestartIfSame = false)
        {
            EnsureBgmVideoPlayer();
            CaptureFadeStartGains();

            // Em trocas rápidas (ex.: vídeo A -> clipe B -> vídeo A durante o fade), reutiliza o player já tocando sem cortar.
            bool reuseVideo = !forceRestartIfSame && !immediate && Application.isPlaying &&
                              _fadingOutVideoToClip && _videoPrepared &&
                              !string.IsNullOrEmpty(_activeVideoPath) &&
                              string.Equals(_activeVideoPath, fullMp4Path, StringComparison.OrdinalIgnoreCase) &&
                              _bgmVideoPlayer != null && _bgmVideoPlayer.isPlaying;
            if (reuseVideo)
            {
                _fadingOutToNone = false;
                _fadingOutVideoToClip = false;
                _playingVideoBgm = true;
                _waitingVideoPrepareForCrossfade = false;
                if (_bgmVideoAudioSource != null) _bgmVideoAudioSource.mute = false;
                if (IsAnyBgmSuspended || _playerPaused)
                {
                    _bgmVideoPlayer.Pause();
                    if (_bgmVideoAudioSource != null) _bgmVideoAudioSource.Pause();
                }
                else if (_bgmVideoAudioSource != null && !_bgmVideoAudioSource.isPlaying)
                {
                    _bgmVideoAudioSource.UnPause();
                }
                _crossfadeProgress = 0f;
                SyncVolumes();
                return;
            }

            _fadingOutToNone = false;
            _fadingOutVideoToClip = false;
            _playingVideoBgm = true;
            _videoPrepared = false;
            _activeVideoPath = fullMp4Path;

            _bgmVideoPlayer.Stop();
            _bgmVideoPlayer.source = VideoSource.Url;
            _bgmVideoPlayer.url = new Uri(fullMp4Path).AbsoluteUri;
            _bgmVideoPlayer.isLooping = false;
            _bgmVideoPlayer.SetTargetAudioSource(0, _bgmVideoAudioSource);
            _bgmVideoAudioSource.mute = false;

            if (immediate || !Application.isPlaying)
            {
                _waitingVideoPrepareForCrossfade = false;
                _crossfadeProgress = 1f;
                _gainA = 0f;
                _gainB = 0f;
                _gainVideo = 1f;
                _fadeStartGainA = 0f;
                _fadeStartGainB = 0f;
                _fadeStartGainVideo = 1f;
                if (_bgmSourceA != null) { _bgmSourceA.volume = 0f; _bgmSourceA.Stop(); }
                if (_bgmSourceB != null) { _bgmSourceB.volume = 0f; _bgmSourceB.Stop(); }
                _bgmVideoAudioSource.volume = (IsAnyBgmSuspended || _playerPaused) ? 0f : MusicVolume;
            }
            else
            {
                _waitingVideoPrepareForCrossfade = true;
                _fadeStartGainVideo = 0f;
                _gainVideo = 0f;
                _crossfadeProgress = 0f;
                _bgmVideoAudioSource.volume = 0f;
            }

            _bgmVideoPlayer.Prepare();
        }

        private void StartAudioClipBgm(GameBgmTrack track, string fileStem = null, bool shouldLoop = true, bool immediate = false, bool forceRestartIfSame = false)
        {
            AudioClip clip = GetOrLoadBgmClipByStem(fileStem, track);
            if (clip == null)
            {
                if (_fadingOutVideoToClip && (immediate || !Application.isPlaying || _crossfadeProgress >= 1f))
                    StopVideoBgmInternal();
                return;
            }

            CaptureFadeStartGains();
            _waitingVideoPrepareForCrossfade = false;
            _fadingOutToNone = false;

            // Em trocas rápidas (ex.: A -> B -> A durante o fade), reutiliza o canal que ainda toca o mesmo clipe sem cortar.
            bool reuseA = !forceRestartIfSame && !immediate && Application.isPlaying &&
                          _bgmSourceA != null && _bgmSourceA.clip == clip && _bgmSourceA.isPlaying;
            bool reuseB = !forceRestartIfSame && !immediate && Application.isPlaying &&
                          _bgmSourceB != null && _bgmSourceB.clip == clip && _bgmSourceB.isPlaying;
            if (reuseA || reuseB)
            {
                _usingSourceA = reuseA;
                AudioSource resumed = _usingSourceA ? _bgmSourceA : _bgmSourceB;
                resumed.loop = shouldLoop;
                resumed.mute = false;
                _audioClipPlaybackStarted = true;
                if (IsAnyBgmSuspended || _playerPaused) resumed.Pause();
                _crossfadeProgress = 0f;
                SyncVolumes();
                return;
            }

            bool bothPlaying = _bgmSourceA != null && _bgmSourceB != null && _bgmSourceA.isPlaying && _bgmSourceB.isPlaying;
            if (!immediate && Application.isPlaying && _crossfadeProgress < 1f && bothPlaying)
            {
                // Em A -> B -> C rápido, reutiliza o canal mais baixo para deixar o mais alto sair suavemente.
                _usingSourceA = _gainA <= _gainB;
            }
            else
            {
                _usingSourceA = !_usingSourceA;
            }

            AudioSource next = _usingSourceA ? _bgmSourceA : _bgmSourceB;
            AudioSource prev = _usingSourceA ? _bgmSourceB : _bgmSourceA;

            if (_usingSourceA)
            {
                _fadeStartGainA = 0f;
                _gainA = 0f;
            }
            else
            {
                _fadeStartGainB = 0f;
                _gainB = 0f;
            }

            next.Stop();
            next.clip = clip;
            next.loop = shouldLoop;
            next.mute = false;
            _audioClipPlaybackStarted = false;
            _audioClipTrackStartRealtime = Time.unscaledTime;
            if (Application.isPlaying)
            {
                next.Play();
                _audioClipPlaybackStarted = true;
                if (IsAnyBgmSuspended || _playerPaused) next.Pause();
            }

            if (immediate || !Application.isPlaying)
            {
                _crossfadeProgress = 1f;
                _fadingOutVideoToClip = false;
                _gainA = _usingSourceA ? 1f : 0f;
                _gainB = _usingSourceA ? 0f : 1f;
                _fadeStartGainA = _gainA;
                _fadeStartGainB = _gainB;
                StopVideoBgmInternal();
                SyncVolumes();
                prev.volume = 0f;
                prev.Stop();
            }
            else
            {
                _crossfadeProgress = 0f;
                next.volume = 0f;
                SyncVolumes();
            }
        }

        public static string GetTrackEntryId(GameBgmTrack track)
        {
            return "track:" + track.ToString().ToLowerInvariant();
        }

        public static string GetBgmFileStem(GameBgmTrack track)
        {
            switch (track)
            {
                case GameBgmTrack.MainMenu: return "bgm_mainmenu";
                case GameBgmTrack.TerraNovaBase: return "bgm_ground_hangar_v2";
                case GameBgmTrack.DarkCavernAbyss: return "bgm_tension_dungeon_v3";
                case GameBgmTrack.TacticalCombat: return "bgm_tactical_combat";
                case GameBgmTrack.BossBattle: return "bgm_boss_battle_v1";
                case GameBgmTrack.CosmicStarMap: return "bgm_space_exploration_v1";
                case GameBgmTrack.KharDunDesert: return "bgm_khardun";
                case GameBgmTrack.MotherShip: return "bgm_mothership";
                case GameBgmTrack.Login: return "bgm_login_v1";
                case GameBgmTrack.SpaceCombat: return "bgm_space_combat_v4";
                case GameBgmTrack.VaelMora: return "bgm_vaelmora";
                case GameBgmTrack.FerrumIX: return "bgm_ferrum_ix";
                case GameBgmTrack.MiragemDeVidro: return "bgm_miragem_vidro";
                case GameBgmTrack.NoZero: return "bgm_no_zero";
                case GameBgmTrack.AureaNexo: return "bgm_aurea_nexo";
                case GameBgmTrack.DreamWorld: return "bgm_dream_world";
                case GameBgmTrack.SelvaVyr: return "bgm_selva_vyr";
                case GameBgmTrack.FendaDestrocos: return "bgm_space_exploration_v2";
                case GameBgmTrack.EclipsePerpetuo: return "bgm_dream_world";
                case GameBgmTrack.MarDeNevoa: return "bgm_space_combat_v4";
                case GameBgmTrack.CoracaoAnu: return "bgm_boss_battle_v1";
                case GameBgmTrack.PortoLivreAnu: return "bgm_aurea_nexo";
                case GameBgmTrack.PlanetaryConquest: return "bgm_tactical_combat";
                case GameBgmTrack.ArchonBase: return "bgm_tension_dungeon_v3";
                case GameBgmTrack.SecretPlanets: return "bgm_dream_world";
                default: return string.Empty;
            }
        }

        public static string GetBgmResourcePath(GameBgmTrack track)
        {
            string stem = GetBgmFileStem(track);
            return string.IsNullOrEmpty(stem) ? string.Empty : "Audio/BGM/" + stem;
        }

        public static string ResolveBgmVideoDirectory()
        {
            return Path.Combine(Application.streamingAssetsPath, "Audio", "BGM");
        }

        public static string ResolveBgmVideoAbsolutePath(GameBgmTrack track)
        {
            if (ZoneTrackPools.TryGetValue(track, out var pool) && pool != null)
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    string found = ResolveVideoPathByStem(pool[i]);
                    if (!string.IsNullOrEmpty(found)) return found;
                }
            }

            string stem = GetBgmFileStem(track);
            if (string.IsNullOrEmpty(stem)) return string.Empty;
            string primary = ResolveVideoPathByStem(stem);
            if (!string.IsNullOrEmpty(primary)) return primary;

            var fallback = GetBgmFallbackTrack(track);
            if (fallback != GameBgmTrack.None)
            {
                string fbPath = ResolveBgmVideoAbsolutePath(fallback);
                if (!string.IsNullOrEmpty(fbPath)) return fbPath;
            }
            return string.Empty;
        }

        public static bool HasOfficialAudioAsset(GameBgmTrack track)
        {
            if (ZoneTrackPools.TryGetValue(track, out var pool) && pool != null)
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    if (Resources.Load<AudioClip>("Audio/BGM/" + pool[i]) != null)
                        return true;
                }
            }
            return !string.IsNullOrEmpty(ResolveBgmVideoAbsolutePath(track));
        }

        public static string GetTrackTitle(GameBgmTrack track)
        {
            if (ZoneTrackPools.TryGetValue(track, out var pool) && pool != null && pool.Length > 0 &&
                TryFindCatalogDef(pool[0], out var def))
                return def.Title;

            switch (track)
            {
                case GameBgmTrack.Login: return "Ecos do Despertar";
                case GameBgmTrack.MainMenu: return "Crônicas do Éter Partido";
                case GameBgmTrack.KharDunDesert: return "Areias de Khar-Dûn";
                case GameBgmTrack.DarkCavernAbyss: return "Ecos do Abismo";
                case GameBgmTrack.TacticalCombat: return "Confronto Tático";
                case GameBgmTrack.BossBattle: return "Fúria do Colosso I";
                case GameBgmTrack.MotherShip: return "Santuário da Nave-Mãe";
                case GameBgmTrack.CosmicStarMap: return "Deriva Cósmica I";
                case GameBgmTrack.SpaceCombat: return "Batalha Estelar I";
                case GameBgmTrack.TerraNovaBase: return "Hangar de Terra Nova";
                case GameBgmTrack.VaelMora: return "Templo de Vael-Mora";
                case GameBgmTrack.FerrumIX: return "Fornalha de Ferrum-IX";
                case GameBgmTrack.MiragemDeVidro: return "Oráculo de Vidro";
                case GameBgmTrack.NoZero: return "Horizonte do Nó Zero";
                case GameBgmTrack.AureaNexo: return "Sinfonia de Áurea-Nexo";
                case GameBgmTrack.DreamWorld: return "Véu Onírico de ANU";
                case GameBgmTrack.SelvaVyr: return "Copa-Mãe de Vyr";
                case GameBgmTrack.FendaDestrocos: return "Deriva dos Destroços";
                case GameBgmTrack.EclipsePerpetuo: return "Penumbra do Eclipse";
                case GameBgmTrack.MarDeNevoa: return "Tempestade de Névoa Ômega";
                case GameBgmTrack.CoracaoAnu: return "Coração Estilhaçado de ANU";
                case GameBgmTrack.PortoLivreAnu: return "Alvorada do Porto Livre";
                case GameBgmTrack.PlanetaryConquest: return "Conquista Planetária";
                case GameBgmTrack.ArchonBase: return "Fortaleza Imperial Arconde";
                case GameBgmTrack.SecretPlanets: return "Santuário dos Planetas Secretos";
                default: return "Silêncio Cósmico";
            }
        }

        public static string GetTrackSubtitle(GameBgmTrack track)
        {
            switch (track)
            {
                case GameBgmTrack.Login: return "Tela de Login";
                case GameBgmTrack.MainMenu: return "Menu Principal";
                case GameBgmTrack.KharDunDesert: return "Khar-Dûn · Cratera da Nave";
                case GameBgmTrack.DarkCavernAbyss: return "Cavernas & Masmorras";
                case GameBgmTrack.TacticalCombat: return "Combate Terrestre";
                case GameBgmTrack.BossBattle: return "Batalha de Chefe";
                case GameBgmTrack.MotherShip: return "Nave-Mãe · Convés";
                case GameBgmTrack.CosmicStarMap: return "Exploração Espacial";
                case GameBgmTrack.SpaceCombat: return "Combate Espacial";
                case GameBgmTrack.TerraNovaBase: return "Base & Hangar Terrestre";
                case GameBgmTrack.VaelMora: return "Fase 2 · Guardião do Tempo";
                case GameBgmTrack.FerrumIX: return "Planeta Industrial";
                case GameBgmTrack.MiragemDeVidro: return "Miragem de Vidro";
                case GameBgmTrack.NoZero: return "Fronteira Quântica";
                case GameBgmTrack.AureaNexo: return "Capital Estelar · 9 Distritos";
                case GameBgmTrack.DreamWorld: return "Mundo dos Sonhos · Ilhas Etéreas";
                case GameBgmTrack.SelvaVyr: return "Fase 6 · Selva Venenosa de Vyr";
                case GameBgmTrack.FendaDestrocos: return "Fase 7 · Fenda dos Destroços";
                case GameBgmTrack.EclipsePerpetuo: return "Fase 8 · Santuário do Eclipse";
                case GameBgmTrack.MarDeNevoa: return "Fase 9 · Mar de Névoa Ômega";
                case GameBgmTrack.CoracaoAnu: return "Fase 10 · Coração de ANU";
                case GameBgmTrack.PortoLivreAnu: return "Epílogo · Porto Livre de ANU";
                case GameBgmTrack.PlanetaryConquest: return "Conquista Planetária · RTS";
                case GameBgmTrack.ArchonBase: return "Fortaleza Imperial Arconde";
                case GameBgmTrack.SecretPlanets: return "Planetas Secretos · Santuários";
                default: return string.Empty;
            }
        }

        private static string HumanizeCustomTrackName(string stem)
        {
            if (string.IsNullOrWhiteSpace(stem)) return "Trilha Personalizada";
            string cleaned = stem.Replace('_', ' ').Replace('-', ' ').Trim();
            if (cleaned.Length == 0) return "Trilha Personalizada";
            return char.ToUpperInvariant(cleaned[0]) + (cleaned.Length > 1 ? cleaned.Substring(1) : string.Empty);
        }

        private static GameBgmTrack GetBgmFallbackTrack(GameBgmTrack track)
        {
            switch (track)
            {
                case GameBgmTrack.KharDunDesert: return GameBgmTrack.TerraNovaBase;
                case GameBgmTrack.MotherShip: return GameBgmTrack.CosmicStarMap;
                case GameBgmTrack.Login: return GameBgmTrack.MainMenu;
                case GameBgmTrack.SpaceCombat: return GameBgmTrack.TacticalCombat;
                case GameBgmTrack.VaelMora: return GameBgmTrack.TerraNovaBase;
                case GameBgmTrack.FerrumIX: return GameBgmTrack.DarkCavernAbyss;
                case GameBgmTrack.MiragemDeVidro: return GameBgmTrack.CosmicStarMap;
                case GameBgmTrack.NoZero: return GameBgmTrack.DarkCavernAbyss;
                case GameBgmTrack.AureaNexo: return GameBgmTrack.CosmicStarMap;
                case GameBgmTrack.DreamWorld: return GameBgmTrack.DarkCavernAbyss;
                case GameBgmTrack.SelvaVyr: return GameBgmTrack.VaelMora;
                case GameBgmTrack.FendaDestrocos: return GameBgmTrack.CosmicStarMap;
                case GameBgmTrack.EclipsePerpetuo: return GameBgmTrack.DreamWorld;
                case GameBgmTrack.MarDeNevoa: return GameBgmTrack.SpaceCombat;
                case GameBgmTrack.CoracaoAnu: return GameBgmTrack.BossBattle;
                case GameBgmTrack.PortoLivreAnu: return GameBgmTrack.AureaNexo;
                case GameBgmTrack.PlanetaryConquest: return GameBgmTrack.TacticalCombat;
                case GameBgmTrack.ArchonBase: return GameBgmTrack.DarkCavernAbyss;
                case GameBgmTrack.SecretPlanets: return GameBgmTrack.DreamWorld;
                default: return GameBgmTrack.None;
            }
        }

        private static SfxCategory ResolveGameSfxCategory(GameSfxKind kind)
        {
            switch (kind)
            {
                case GameSfxKind.BlacksmithForgeHit:
                    return SfxCategory.World;
                case GameSfxKind.SwordSlash:
                case GameSfxKind.CriticalHit:
                case GameSfxKind.Headshot:
                    return SfxCategory.Weapons;
                case GameSfxKind.MagicCast:
                case GameSfxKind.SkillchainBurst:
                case GameSfxKind.TimeLoopRewind:
                case GameSfxKind.TransporterBeam:
                    return SfxCategory.Skills;
                case GameSfxKind.PotionDrink:
                    return SfxCategory.Hero;
                default:
                    return SfxCategory.Ui;
            }
        }

        private static void ResolveResourceSfxMeta(string resourcePath, out SfxCategory cat, out string mixerKey)
        {
            string normalized = resourcePath.Replace('\\', '/');
            mixerKey = normalized;
            const string prefix = "Audio/SFX/";
            int idx = normalized.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            string rel = idx >= 0 ? normalized.Substring(idx + prefix.Length) : normalized;
            if (SfxRef.TrySplit(rel, out string folder, out string leaf))
            {
                string folderLower = folder.ToLowerInvariant();
                string filePrefix = "sfx_" + folderLower + "_";
                string cleanLeaf = leaf.StartsWith(filePrefix, StringComparison.OrdinalIgnoreCase)
                    ? leaf.Substring(filePrefix.Length)
                    : leaf;
                if (folderLower == "mystic_general")
                {
                    cat = cleanLeaf.IndexOf("ui_", StringComparison.OrdinalIgnoreCase) >= 0
                          || cleanLeaf.IndexOf("pickup", StringComparison.OrdinalIgnoreCase) >= 0
                          || cleanLeaf.IndexOf("decode", StringComparison.OrdinalIgnoreCase) >= 0
                        ? SfxCategory.Ui
                        : SfxCategory.Skills;
                }
                else
                {
                    cat = SfxCategoryRules.FromFolder(folderLower, cleanLeaf.ToLowerInvariant());
                }
                mixerKey = folderLower + "/" + cleanLeaf;
            }
            else
            {
                cat = SfxCategory.Ui;
            }
        }

        public void PlaySfx(GameSfxKind kind, float volumeScale = 1f)
        {
            EnsureInitialized();
            if (!Application.isPlaying) return;
            var mx = SfxMixer.Ensure();
            if (mx != null)
            {
                mx.PlayGameSfx(ResolveGameSfxCategory(kind), kind, Vector3.zero, volumeScale, force2D: true);
                return;
            }
            AudioClip clip = GetOrCreateSfxClip(kind);
            if (clip == null || _sfxSource == null) return;
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * volumeScale);
            if (vol > 0.001f)
                _sfxSource.PlayOneShot(clip, vol);
        }

        public static void PlaySfxGlobal(GameSfxKind kind, float volumeScale = 1f)
        {
            if (Instance != null) Instance.PlaySfx(kind, volumeScale);
        }

        private readonly Dictionary<string, AudioClip> _resourceSfxCache = new Dictionary<string, AudioClip>();

        /// <summary>Toca um SFX diretamente de Resources (ex.: "Audio/SFX/ui/sfx_base_build_confirm") respeitando o mixer e volume global.</summary>
        public void PlaySfxResource(string resourcePath, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(resourcePath)) return;
            EnsureInitialized();
            if (!Application.isPlaying) return;
            if (!_resourceSfxCache.TryGetValue(resourcePath, out var clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>(resourcePath);
                if (clip != null) _resourceSfxCache[resourcePath] = clip;
            }
            if (clip == null) return;
            var mx = SfxMixer.Ensure();
            if (mx != null)
            {
                ResolveResourceSfxMeta(resourcePath, out SfxCategory cat, out string mixerKey);
                mx.PlayExternalClip(cat, mixerKey, clip, Vector3.zero, volumeScale, force2D: true);
                return;
            }
            if (_sfxSource == null) return;
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * volumeScale);
            if (vol > 0.001f)
                _sfxSource.PlayOneShot(clip, vol);
        }

        public static void PlaySfxResourceGlobal(string resourcePath, float volumeScale = 1f)
        {
            if (Instance != null) Instance.PlaySfxResource(resourcePath, volumeScale);
        }

        private void Update()
        {
            if (!IsInitialized) return;

            if (_crossfadeProgress < 1f)
            {
                if (IsAnyBgmSuspended || _playerPaused) return;
                if (_waitingVideoPrepareForCrossfade)
                {
                    if (_videoPrepared)
                        _waitingVideoPrepareForCrossfade = false;
                    else
                        return;
                }
                _crossfadeProgress = Mathf.Clamp01(_crossfadeProgress + Time.unscaledDeltaTime / CrossfadeSeconds);
                SyncVolumes();
                if (_crossfadeProgress >= 1f)
                {
                    if (_fadingOutToNone)
                    {
                        _fadingOutToNone = false;
                        if (_bgmSourceA != null && _bgmSourceA.isPlaying) _bgmSourceA.Stop();
                        if (_bgmSourceB != null && _bgmSourceB.isPlaying) _bgmSourceB.Stop();
                        StopVideoBgmInternal();
                    }
                    else if (_playingVideoBgm)
                    {
                        if (_bgmSourceA != null && _bgmSourceA.isPlaying) _bgmSourceA.Stop();
                        if (_bgmSourceB != null && _bgmSourceB.isPlaying) _bgmSourceB.Stop();
                    }
                    else
                    {
                        if (_fadingOutVideoToClip)
                            StopVideoBgmInternal();
                        AudioSource prev = _usingSourceA ? _bgmSourceB : _bgmSourceA;
                        if (prev != null && prev.isPlaying) prev.Stop();
                    }
                }
                return;
            }

            // Auto-rotação randomizada (Shuffle-Bag) quando uma faixa OGG de múltiplas versões termina naturalmente
            if (!_playingVideoBgm && _audioClipPlaybackStarted && Application.isPlaying &&
                !IsAnyBgmSuspended && !_playerPaused && CurrentBgm != GameBgmTrack.None &&
                (Time.unscaledTime - _audioClipTrackStartRealtime) >= 1.5f)
            {
                AudioSource active = _usingSourceA ? _bgmSourceA : _bgmSourceB;
                if (active != null && active.clip != null &&
                    active.clip.loadState != AudioDataLoadState.Loading &&
                    !active.loop && !active.isPlaying)
                {
                    _audioClipPlaybackStarted = false;
                    if (IsManualTrackOverrideActive)
                    {
                        NextPlayerTrack();
                    }
                    else if (!TryAdvanceZonePoolTrack(RequestedZoneTrack))
                    {
                        _audioClipTrackStartRealtime = Time.unscaledTime;
                        active.Play();
                        _audioClipPlaybackStarted = true;
                    }
                }
            }
        }

        private AudioClip TryLoadBgmClipByStem(string fileStem)
        {
            if (string.IsNullOrEmpty(fileStem)) return null;
            if (_bgmStemCache.TryGetValue(fileStem, out var cached) && cached != null)
                return cached;
            var loaded = Resources.Load<AudioClip>("Audio/BGM/" + fileStem);
            if (loaded != null)
                _bgmStemCache[fileStem] = loaded;
            return loaded;
        }

        public AudioClip GetOrLoadBgmClipByStem(string fileStem, GameBgmTrack fallbackTrack)
        {
            var byStem = TryLoadBgmClipByStem(fileStem);
            if (byStem != null) return byStem;
            return GetOrCreateBgmClip(fallbackTrack);
        }

        public AudioClip GetOrCreateBgmClip(GameBgmTrack track)
        {
            if (_bgmCache.TryGetValue(track, out var cached) && cached != null)
                return cached;

            // 1. Tenta carregar a faixa padrão oficial do pool da zona em Resources/Audio/BGM/
            if (ZoneTrackPools.TryGetValue(track, out var pool) && pool != null)
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    var fromPool = TryLoadBgmClipByStem(pool[i]);
                    if (fromPool != null)
                    {
                        _bgmCache[track] = fromPool;
                        return fromPool;
                    }
                }
            }

            // 1b. Tenta carregar pelo caminho legado (bgm_<track>)
            string resPath = GetBgmResourcePath(track);
            if (!string.IsNullOrEmpty(resPath))
            {
                var loaded = Resources.Load<AudioClip>(resPath);
                if (loaded != null)
                {
                    _bgmCache[track] = loaded;
                    return loaded;
                }
            }

            // 1c. Faixa opcional ausente: aproveita a faixa externa principal equivalente se existir
            var fallbackTrack = GetBgmFallbackTrack(track);
            if (fallbackTrack != GameBgmTrack.None)
            {
                if (ZoneTrackPools.TryGetValue(fallbackTrack, out var fbPool) && fbPool != null)
                {
                    for (int i = 0; i < fbPool.Length; i++)
                    {
                        var fromFbPool = TryLoadBgmClipByStem(fbPool[i]);
                        if (fromFbPool != null)
                        {
                            _bgmCache[track] = fromFbPool;
                            return fromFbPool;
                        }
                    }
                }
                string fallbackPath = GetBgmResourcePath(fallbackTrack);
                if (!string.IsNullOrEmpty(fallbackPath))
                {
                    var fallbackLoaded = Resources.Load<AudioClip>(fallbackPath);
                    if (fallbackLoaded != null)
                    {
                        _bgmCache[track] = fallbackLoaded;
                        return fallbackLoaded;
                    }
                }
            }

            // 2. Fallback procedural musical limpo (loop perfeito de 6 segundos)
            var synth = SynthesizeProceduralBgm(track);
            _bgmCache[track] = synth;
            return synth;
        }

        public AudioClip GetOrCreateSfxClip(GameSfxKind kind)
        {
            if (_sfxCache.TryGetValue(kind, out var cached) && cached != null)
                return cached;

            // 1. Tenta carregar SFX externo plug-and-play em Resources/Audio/SFX/
            string resPath = $"Audio/SFX/sfx_{kind.ToString().ToLowerInvariant()}";
            var loaded = Resources.Load<AudioClip>(resPath);
            if (loaded != null)
            {
                _sfxCache[kind] = loaded;
                return loaded;
            }

            // 1b. TransporterBeam ainda nao possui WAV dedicado; usa o chime sci-fi existente gen_space_warp_jump.
            if (kind == GameSfxKind.TransporterBeam)
            {
                var sciFiChime = Resources.Load<AudioClip>("Audio/SFX/mystic_general/gen_space_warp_jump");
                if (sciFiChime != null)
                {
                    _sfxCache[kind] = sciFiChime;
                    return sciFiChime;
                }
            }

            // 2. Fallback procedural nítido
            var synth = SynthesizeProceduralSfx(kind);
            _sfxCache[kind] = synth;
            return synth;
        }

        private static AudioClip SynthesizeProceduralBgm(GameBgmTrack track)
        {
            float duration = 6.0f;
            int totalSamples = (int)(SampleRate * duration);
            float[] data = new float[totalSamples];

            float rootHz;
            float[] chordRatios;
            float pulseHz;
            float amp;
            bool darkMode = false;

            switch (track)
            {
                case GameBgmTrack.DarkCavernAbyss:
                case GameBgmTrack.FerrumIX:
                case GameBgmTrack.NoZero:
                case GameBgmTrack.ArchonBase:
                    rootHz = 73.42f; // D2 sombrio abissal
                    chordRatios = new[] { 1f, 1.189f, 1.498f, 1.888f }; // Dm + b6 tenso
                    pulseHz = 0.5f;
                    amp = 0.34f;
                    darkMode = true;
                    break;
                case GameBgmTrack.BossBattle:
                case GameBgmTrack.CoracaoAnu:
                    rootHz = 110.0f; // A2 épico
                    chordRatios = new[] { 1f, 1.189f, 1.498f, 2.0f };
                    pulseHz = 3.0f;
                    amp = 0.38f;
                    break;
                case GameBgmTrack.TacticalCombat:
                case GameBgmTrack.SpaceCombat:
                case GameBgmTrack.MarDeNevoa:
                case GameBgmTrack.PlanetaryConquest:
                    rootHz = 130.81f; // C3 tático
                    chordRatios = new[] { 1f, 1.189f, 1.498f, 1.782f };
                    pulseHz = 2.0f;
                    amp = 0.35f;
                    break;
                case GameBgmTrack.CosmicStarMap:
                case GameBgmTrack.MiragemDeVidro:
                case GameBgmTrack.FendaDestrocos:
                    rootHz = 146.83f; // D3 espacial etéreo
                    chordRatios = new[] { 1f, 1.498f, 2.0f, 2.245f };
                    pulseHz = 0.33f;
                    amp = 0.32f;
                    break;
                case GameBgmTrack.MotherShip:
                    rootHz = 98.0f; // G2 santuário espacial acolhedor
                    chordRatios = new[] { 1f, 1.26f, 1.498f, 1.888f };
                    pulseHz = 0.40f;
                    amp = 0.32f;
                    break;
                case GameBgmTrack.KharDunDesert:
                    rootHz = 82.41f; // E2 árido frígio
                    chordRatios = new[] { 1f, 1.059f, 1.498f, 1.782f };
                    pulseHz = 0.66f;
                    amp = 0.33f;
                    break;
                case GameBgmTrack.Login:
                case GameBgmTrack.MainMenu:
                    rootHz = 110.0f; // A2 nobre
                    chordRatios = new[] { 1f, 1.498f, 1.782f, 2.378f };
                    pulseHz = 0.5f;
                    amp = 0.34f;
                    break;
                case GameBgmTrack.AureaNexo:
                case GameBgmTrack.PortoLivreAnu:
                    rootHz = 146.83f; // D3 lídio imperial (Áurea-Nexo / Porto Livre)
                    chordRatios = new[] { 1f, 1.26f, 1.498f, 1.888f, 2.245f }; // Dmaj9 majestoso
                    pulseHz = 0.5f;
                    amp = 0.32f;
                    break;
                case GameBgmTrack.DreamWorld:
                case GameBgmTrack.EclipsePerpetuo:
                case GameBgmTrack.SecretPlanets:
                    rootHz = 92.50f; // F#2 onírico etéreo (Mundo dos Sonhos / Eclipse Perpétuo)
                    chordRatios = new[] { 1f, 1.189f, 1.498f, 1.782f, 2.245f }; // F#m9 flutuante
                    pulseHz = 0.25f;
                    amp = 0.30f;
                    break;
                default: // TerraNovaBase / VaelMora / SelvaVyr
                    rootHz = 130.81f; // C3 calmo
                    chordRatios = new[] { 1f, 1.26f, 1.498f, 1.888f };
                    pulseHz = 0.66f;
                    amp = 0.31f;
                    break;
            }

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float swell = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * pulseHz * t);
                float sample = 0f;
                for (int c = 0; c < chordRatios.Length; c++)
                {
                    float freq = rootHz * chordRatios[c];
                    sample += Mathf.Sin(2f * Mathf.PI * freq * t) * (1f / (c + 1.2f));
                }
                if (darkMode)
                {
                    // Sub-drone profundo para cavernas & planetas da escuridão eterna
                    sample += 0.45f * Mathf.Sin(2f * Mathf.PI * (rootHz * 0.5f) * t);
                }
                // Envelope nas pontas para loop 100% sem clique
                float edgeFade = 1f;
                int fadeSamples = SampleRate / 10;
                if (i < fadeSamples) edgeFade = (float)i / fadeSamples;
                else if (i > totalSamples - fadeSamples) edgeFade = (float)(totalSamples - i) / fadeSamples;

                data[i] = Mathf.Clamp(sample * amp * swell * edgeFade, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create($"SynthBGM_{track}", totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeProceduralSfx(GameSfxKind kind)
        {
            float duration;
            switch (kind)
            {
                case GameSfxKind.TimeLoopRewind:
                    duration = 0.85f;
                    break;
                case GameSfxKind.TransporterBeam:
                    duration = 2.2f;
                    break;
                case GameSfxKind.LevelUp:
                case GameSfxKind.CheckpointSave:
                case GameSfxKind.SkillchainBurst:
                    duration = 0.65f;
                    break;
                case GameSfxKind.BlacksmithForgeHit:
                case GameSfxKind.CriticalHit:
                case GameSfxKind.Headshot:
                case GameSfxKind.MagicCast:
                    duration = 0.34f;
                    break;
                default:
                    duration = 0.18f;
                    break;
            }

            int total = Math.Max(256, (int)(SampleRate * duration));
            float[] data = new float[total];
            var rng = new System.Random((int)kind * 7919 + 13);

            for (int i = 0; i < total; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / total;
                float env = kind == GameSfxKind.TransporterBeam
                    ? Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.1f)), 0.7f)
                    : Mathf.Pow(1f - u, 1.8f);
                float s = 0f;

                switch (kind)
                {
                    case GameSfxKind.UiClick:
                    case GameSfxKind.TargetLock:
                        s = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(980f, 620f, u) * t) * 0.42f;
                        break;
                    case GameSfxKind.UiOpenModal:
                        s = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 880f, u) * t) * 0.35f;
                        break;
                    case GameSfxKind.UiCloseModal:
                        s = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(780f, 340f, u) * t) * 0.35f;
                        break;
                    case GameSfxKind.UiSovereignsCoin:
                        s = (Mathf.Sin(2f * Mathf.PI * 1318f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1975f * t)) * 0.36f;
                        break;
                    case GameSfxKind.BlacksmithForgeHit:
                        s = (Mathf.Sin(2f * Mathf.PI * 1580f * t) + 0.7f * Mathf.Sin(2f * Mathf.PI * 2410f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 220f * t)) * 0.48f;
                        break;
                    case GameSfxKind.SwordSlash:
                        float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                        s = (noise * 0.45f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(540f, 120f, u) * t) * 0.45f) * 0.60f;
                        break;
                    case GameSfxKind.MagicCast:
                        s = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 1180f, u) * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 740f * t)) * 0.42f;
                        break;
                    case GameSfxKind.CriticalHit:
                    case GameSfxKind.Headshot:
                        float punch = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f;
                        s = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 55f, u) * t) * 0.75f + Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.35f + punch) * 0.68f;
                        break;
                    case GameSfxKind.SkillchainBurst:
                        float chord = Mathf.Sin(2f * Mathf.PI * 440f * t) + Mathf.Sin(2f * Mathf.PI * 659f * t) + Mathf.Sin(2f * Mathf.PI * 880f * t);
                        s = chord * 0.30f;
                        break;
                    case GameSfxKind.PotionDrink:
                        s = Mathf.Sin(2f * Mathf.PI * (520f + 220f * Mathf.Sin(26f * t)) * t) * 0.40f;
                        break;
                    case GameSfxKind.TimeLoopRewind:
                    {
                        // Whoosh descendente (Éter/Rollback): ouro agudo no ataque, ciano grave na queda.
                        float whoosh = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1480f, 180f, u * u) * t);
                        float cyan = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(740f, 110f, u) * t);
                        float goldChime = u < 0.22f ? Mathf.Sin(2f * Mathf.PI * 523.25f * t) * (1f - u / 0.22f) : 0f;
                        float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * (1f - u) * 0.18f;
                        s = (whoosh * 0.38f + cyan * 0.28f + goldChime * 0.22f + grit) * 0.72f;
                        break;
                    }
                    case GameSfxKind.TransporterBeam:
                    {
                        // Cintilação de energia: parciais agudas com tremolo rápido + sopro suave + zumbido grave (sem ataque seco).
                        float trem = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (22f + 10f * u) * t);
                        float shimmer = Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.30f
                                      + Mathf.Sin(2f * Mathf.PI * 2217.5f * t + 1.3f) * 0.24f
                                      + Mathf.Sin(2f * Mathf.PI * 2637f * t + 2.1f) * 0.20f
                                      + Mathf.Sin(2f * Mathf.PI * 3520f * t + 0.7f) * 0.12f;
                        float air = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.10f;
                        float hum = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.18f + Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.10f;
                        float goldChime = u > 0.70f ? Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * (u - 0.70f) * 0.9f : 0f;
                        s = (shimmer * trem + air + hum + goldChime) * 0.62f;
                        break;
                    }
                    case GameSfxKind.LevelUp:
                    case GameSfxKind.CheckpointSave:
                        float noteHz = u < 0.33f ? 523.25f : (u < 0.66f ? 659.25f : 1046.50f);
                        s = (Mathf.Sin(2f * Mathf.PI * noteHz * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * (noteHz * 1.5f) * t)) * 0.40f;
                        break;
                }

                data[i] = Mathf.Clamp(s * env, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create($"SynthSFX_{kind}", total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
