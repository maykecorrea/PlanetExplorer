using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Presentation.Loading;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed class MapLoadingScreenMetadata
    {
        public string MapId;
        public string ChapterTag;
        public string Title;
        public string LoreOrTip;
        public string BackgroundResourcePath;
        public Color AccentColor;
    }

    /// <summary>
    /// Controlador Oficial de Telas de Loading Exclusivas por Mapa (PC Instalável):
    /// - NUNCA usa uma única tela genérica para tudo: cada planeta, caverna, capítulo ou arena
    ///   carrega sua própria arte 16:9 exclusiva (Resources/Textures/UI/Loading/loading_{mapId}.png),
    ///   paleta temática, título e dica/lore compatíveis com o mapa que o jogador está entrando!
    /// - Roda em sincronia real com o PartyAssetPreloader: descarrega o mapa anterior e pré-carrega
    ///   SOMENTE os 1–5 personagens da Party ativa + mapa de destino antes de abrir a cena!
    /// </summary>
    public sealed class MapTransitionLoadingController : MonoBehaviour
    {
        private static readonly Dictionary<string, MapLoadingScreenMetadata> Catalog =
            new Dictionary<string, MapLoadingScreenMetadata>(StringComparer.OrdinalIgnoreCase);

        private static MapTransitionLoadingController _globalInstance;

        private UIThemeAndPanelManager _ui;
        private PartyAssetPreloader _preloader;

        // UI Toolkit overlay (usado em transições dentro de PlanetDiscover.unity)
        private VisualElement _overlay;
        private VisualElement _artBackground;
        private Label _chapterLabel;
        private Label _titleLabel;
        private Label _loreLabel;
        private Label _stageLabel;
        private VisualElement _barFill;
        private VisualElement _uitkLiquidCanvas;
        private Label _pctLabel;

        // uGUI DontDestroyOnLoad overlay (sobrevive a SceneManager.LoadSceneAsync entre TODAS as cenas!)
        private bool _isGlobalHost;
        private Canvas _globalCanvas;
        private CanvasGroup _globalGroup;
        private UnityEngine.UI.RawImage _globalArtImage;
        private UnityEngine.UI.AspectRatioFitter _globalArtFitter;
        private UnityEngine.UI.Image _globalFallbackBg;
        private UnityEngine.UI.Image _globalTopBorder;
        private UnityEngine.UI.Text _globalChapterText;
        private UnityEngine.UI.Text _globalTitleText;
        private UnityEngine.UI.Text _globalLoreText;
        private RectTransform _globalBarFillRt;
        private RectTransform _globalLiquidHostRt;
        private UnityEngine.UI.Image _globalBarFillImg;
        private Material _globalLiquidMaterial;
        private UnityEngine.UI.Text _globalStageText;
        private UnityEngine.UI.Text _globalPctText;

        private readonly LoadingProgressTracker _progress = new LoadingProgressTracker();
        private float _currentProgress01;
        private string _currentStageMessage = "";
        private bool _isTransitioning;

        // Moldura oficial da barra de loading (aço escuro + ouro antigo + cristais laterais/central com cavidade transparente)
        public const string LoadingBarFrameResource = "Textures/UI/Loading/loading_bar_frame_hourglass";
        public const string SandsOfTimeMaterialResource = "UI/LoadingSandsOfTime";
        public const string SandsOfTimeShaderName = "UI/LoadingSandsOfTime";
        private const float LoadingFrameAspect = 997f / 164f;
        // Cavidade interna normalizada (com 3 px de sobreposição sob o chanfro metálico da moldura)
        private const float CavityLeftNorm = 0.1013f;
        private const float CavityRightNorm = 0.8997f;
        private const float CavityBottomNorm = 0.3232f;
        private const float CavityTopNorm = 0.6768f;

        // Paleta oficial Areia do Tempo (Tailwind amber/gold glassmorphic: bronze profundo -> âmbar -> ouro -> champagne)
        private static readonly Color SandDeep = new Color(0.34f, 0.19f, 0.03f, 1f);
        private static readonly Color SandMid = new Color(0.82f, 0.56f, 0.12f, 1f);
        private static readonly Color SandBright = new Color(0.98f, 0.80f, 0.34f, 1f);
        private static readonly Color SandTip = new Color(1.00f, 0.96f, 0.78f, 1f);
        private static readonly Color SandTrackGlass = new Color(0.049f, 0.049f, 0.049f, 0.94f);

        private static readonly int IdFill = Shader.PropertyToID("_Fill");
        private static readonly int IdAnimTime = Shader.PropertyToID("_AnimTime");
        private static readonly int IdRectAspect = Shader.PropertyToID("_RectAspect");
        private static readonly int IdSandDeep = Shader.PropertyToID("_SandDeep");
        private static readonly int IdSandMid = Shader.PropertyToID("_SandMid");
        private static readonly int IdSandBright = Shader.PropertyToID("_SandBright");
        private static readonly int IdSandTip = Shader.PropertyToID("_SandTip");
        private static readonly int IdTrackColor = Shader.PropertyToID("_TrackColor");
        private static Sprite _cachedLoadingFrameSprite;

        // Fundo em vídeo (t545u/t546u): nebulosa procedural por baixo, vídeo por cima (crossfade no 1º frame)
        private UnityEngine.UI.RawImage _globalNebulaImage;
        private UnityEngine.UI.RawImage _globalVideoImage;
        private VisualElement _uitkNebula;
        private VisualElement _uitkVideo;
        private bool _backdropOn;
        private bool _backdropHasArt;
        private float _backdropStartedAt;
        private DreamSleepPreludeOverlay _sleepPrelude;

        public bool IsTransitioning => _isTransitioning;
        public float CurrentProgress01 => _currentProgress01;
        public string CurrentStageMessage => _currentStageMessage;
        public LoadingProgressTracker ProgressTracker => _progress;
        public string LastLoadedMapId { get; private set; }
        public static MapTransitionLoadingController GlobalInstance => _globalInstance;
        /// <summary>Troca de cena aditiva sob o loading (sem GC.Collect/UnloadUnusedAssets no frame de ativação).</summary>
        public static bool AdditiveSceneSwap = true;
        /// <summary>Fatia de integração (Application.backgroundLoadingPriority) durante ativação + descarga aditivas.</summary>
        public static ThreadPriority SwapIntegrationPriority = ThreadPriority.BelowNormal;
        public static string LastSwapReport { get; private set; } = "";

        public static bool IsAnyTransitioning => _globalInstance != null && _globalInstance._isTransitioning;

        /// <summary>
        /// Disparado imediatamente antes do fade-out da tela de loading (100% "Pronto!"), permitindo que vídeos
        /// cinematográficos pós-loading (ex.: saída da Nave-Mãe no Modo Nave) iniciem sob a cortina sem nenhum flash 3D.
        /// </summary>
        public static event Action<string> OnBeforeFadeOut;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnPlay()
        {
            _globalInstance = null;
            OnBeforeFadeOut = null;
        }

        static MapTransitionLoadingController()
        {
            Register("planet_terra_verde", "COLÔNIA SOBERANA", "TERRA NOVA — BASE DE ANU",
                "Organize sua Party (1–5 heróis), evolua equipamentos na forja e decole do Hangar Orbital.",
                "Textures/UI/Loading/loading_terra_nova", new Color(0.22f, 0.85f, 1.0f));
            Register("planet_terra_nova", "COLÔNIA SOBERANA", "TERRA NOVA — BASE DE ANU",
                "Organize sua Party (1–5 heróis), evolua equipamentos na forja e decole do Hangar Orbital.",
                "Textures/UI/Loading/loading_terra_nova", new Color(0.22f, 0.85f, 1.0f));

            Register("chapter01_khardun_surface", "CAPÍTULO I · MAPA 1", "KHAR-DÛN — SUPERFÍCIE DE FERRO",
                "\"Força verdadeira não é gritar mais alto — é dominar o próprio ego no meio do caos.\" — Valerius Korr",
                "Textures/UI/Loading/loading_khardun_surface", new Color(0.95f, 0.65f, 0.25f));
            // feat/dream-world: a volta B→A usava "chapter01_khardun_crater" (sem entrada → tela genérica de Terra Nova)
            Register("chapter01_khardun_crater", "CAPÍTULO I · MAPA 1", "KHAR-DÛN — SUPERFÍCIE DE FERRO",
                "\"Força verdadeira não é gritar mais alto — é dominar o próprio ego no meio do caos.\" — Valerius Korr",
                "Textures/UI/Loading/loading_khardun_surface", new Color(0.95f, 0.65f, 0.25f));
            Register("planet_khardun", "CAPÍTULO I · PLANETA", "KHAR-DÛN — TERRA DE VALERIUS KORR",
                "\"Força verdadeira não é gritar mais alto — é dominar o próprio ego no meio do caos.\" — Valerius Korr",
                "Textures/UI/Loading/loading_khardun_surface", new Color(0.95f, 0.65f, 0.25f));
            Register("chapter01_khardun_cavern", "CAPÍTULO I · MAPA 2", "KHAR-DÛN — CAVERNA DOS 4 PILARES",
                "Leia a placa 'SÍMBOLOS DOS PILARES' e ative os 4 Pilares (1º NE → 2º SE → 3º NW → 4º SW: C · ◇ · ^^ · C*) — errar desperta os Monstros de Pedra.",
                "Textures/UI/Loading/loading_khardun_cavern", new Color(0.32f, 0.90f, 1.0f));
            Register("chapter01_khardun_cenarioC", "CAPÍTULO I · MAPA 3", "KHAR-DÛN — CIDADE DO KOOR & COLOSSO",
                "Atravesse a Cidade Subterrânea do Koor, abasteça-se com O Anão e enfrente o Colosso Subterrâneo pelo Cristal da Matéria.",
                "Textures/UI/Loading/loading_khardun_cavern", new Color(0.98f, 0.42f, 0.24f));

            Register("planet_oceania", "CAPÍTULO II", "VAEL-MORA — CIDADELA SUBMERSA",
                "As ruínas afundadas de Vael-Mora guardam o Cristal da Chama Solar — e o destino do Portador.",
                "Textures/UI/Loading/loading_vael_mora", new Color(0.18f, 0.78f, 0.96f));
            Register("planet_vael_mora", "CAPÍTULO II", "VAEL-MORA — CIDADELA SUBMERSA",
                "As ruínas afundadas de Vael-Mora guardam o Cristal da Chama Solar — e o destino do Portador.",
                "Textures/UI/Loading/loading_vael_mora", new Color(0.18f, 0.78f, 0.96f));

            Register("planet_ferrum_ix", "CAPÍTULO III", "FERRUM-IX — FORNALHA INDUSTRIAL",
                "No mundo de Dante Ferros, cada disparo certeiro aproveita altura e linha de visão.",
                "Textures/UI/Loading/loading_ferrum_ix", new Color(1.0f, 0.45f, 0.18f));
            Register("planet_ferrum", "CAPÍTULO III", "FERRUM-IX — FORNALHA INDUSTRIAL",
                "No mundo de Dante Ferros, cada disparo certeiro aproveita altura e linha de visão.",
                "Textures/UI/Loading/loading_ferrum_ix", new Color(1.0f, 0.45f, 0.18f));
            Register("planet_vulcan", "SETOR VULCÂNICO", "PYROS IV — CALDEIRAS DE MAGMA",
                "A Hidra Mecânica de ANU vigia as forjas vulcânicas — prepare magias de Gelo e Água.",
                "Textures/UI/Loading/loading_ferrum_ix", new Color(1.0f, 0.38f, 0.16f));

            Register("planet_no_zero", "CAPÍTULO IV", "NÓ-ZERO — MEGAESTRUTURA DO LOOP",
                "Quebre o ciclo de 11 minutos ao lado de Rhea Voss para resgatar o Cristal do Passado.",
                "Textures/UI/Loading/loading_no_zero", new Color(0.75f, 0.35f, 1.0f));
            Register("planet_cristal", "CAPÍTULO IV", "AETHERION / NÓ-ZERO — MEGAESTRUTURA",
                "Quebre o ciclo de 11 minutos ao lado de Rhea Voss para resgatar o Cristal do Passado.",
                "Textures/UI/Loading/loading_no_zero", new Color(0.75f, 0.35f, 1.0f));

            Register("planet_miragem_vidro", "CAPÍTULO V", "MIRAGEM DE VIDRO — ORÁCULO SILENCIOSO",
                "Lucien Vey corta ilusões e profecias falsas — confie na ação presente, não no medo do amanhã.",
                "Textures/UI/Loading/loading_miragem_vidro", new Color(0.45f, 0.95f, 0.85f));
            Register("planet_duna", "CAPÍTULO V", "KHARAK DUNA / MIRAGEM DE VIDRO",
                "Lucien Vey corta ilusões e profecias falsas — confie na ação presente, não no medo do amanhã.",
                "Textures/UI/Loading/loading_miragem_vidro", new Color(0.45f, 0.95f, 0.85f));

            Register("planet_selva_vyr", "CAPÍTULO VI", "SELVA VENENOSA DE VYR — COPA-MÃE",
                "Prepare antídotos contra Radiação; a força de Nyra Astria floresce onde o veneno queima.",
                "Textures/UI/Loading/loading_selva_vyr", new Color(0.25f, 0.92f, 0.50f));
            Register("planet_vyr", "CAPÍTULO VI", "SELVA VENENOSA DE VYR — COPA-MÃE",
                "Prepare antídotos contra Radiação; a força de Nyra Astria floresce onde o veneno queima.",
                "Textures/UI/Loading/loading_selva_vyr", new Color(0.25f, 0.92f, 0.50f));

            Register("planet_fenda_destrocos", "CAPÍTULO VII", "FENDA DOS DESTROÇOS",
                "Kieran Ashvale domina saltos extremos entre destroços orbitais — aproveite o terreno elevado.",
                "Textures/UI/Loading/loading_fenda_destrocos", new Color(0.25f, 0.88f, 0.95f));
            Register("planet_fenda", "CAPÍTULO VII", "FENDA DOS DESTROÇOS",
                "Kieran Ashvale domina saltos extremos entre destroços orbitais — aproveite o terreno elevado.",
                "Textures/UI/Loading/loading_fenda_destrocos", new Color(0.25f, 0.88f, 0.95f));

            Register("planet_santuario_eclipse", "CAPÍTULO VIII", "SANTUÁRIO DO ECLIPSE",
                "Luz e Sombra caminham juntas: Selene e Noxian harmonizam os Cristais da Polaridade.",
                "Textures/UI/Loading/loading_santuario_eclipse", new Color(0.95f, 0.78f, 0.30f));
            Register("planet_eclipse_perpetuo", "CAPÍTULO VIII", "SANTUÁRIO DO ECLIPSE PERPÉTUO",
                "Luz e Sombra caminham juntas: Selene e Noxian harmonizam os Cristais da Polaridade.",
                "Textures/UI/Loading/loading_santuario_eclipse", new Color(0.95f, 0.78f, 0.30f));
            Register("planet_eclipse", "CAPÍTULO VIII", "SANTUÁRIO DO ECLIPSE",
                "Luz e Sombra caminham juntas: Selene e Noxian harmonizam os Cristais da Polaridade.",
                "Textures/UI/Loading/loading_santuario_eclipse", new Color(0.95f, 0.78f, 0.30f));

            Register("planet_mar_nevoa_omega", "CAPÍTULO IX", "MAR DE NÉVOA ÔMEGA",
                "Darian Locke conhece cada corrente estelar para romper o bloqueio rumo ao coração de ANU.",
                "Textures/UI/Loading/loading_mar_nevoa_omega", new Color(0.30f, 0.65f, 1.0f));
            Register("planet_mar_nevoa", "CAPÍTULO IX", "MAR DE NÉVOA ÔMEGA",
                "Darian Locke conhece cada corrente estelar para romper o bloqueio rumo ao coração de ANU.",
                "Textures/UI/Loading/loading_mar_nevoa_omega", new Color(0.30f, 0.65f, 1.0f));

            Register("planet_coracao_anu", "CAPÍTULO X · CLÍMAX", "CORAÇÃO ESTILHAÇADO DE ANU",
                "Todos os 7 Cristais do Destino e os 9 Heróis Lendários convergem diante do Arquiteto Malakor.",
                "Textures/UI/Loading/loading_coracao_anu", new Color(1.0f, 0.90f, 0.55f));
            Register("planet_anu_core", "CAPÍTULO X · CLÍMAX", "CORAÇÃO ESTILHAÇADO DE ANU",
                "Todos os 7 Cristais do Destino e os 9 Heróis Lendários convergem diante do Arquiteto Malakor.",
                "Textures/UI/Loading/loading_coracao_anu", new Color(1.0f, 0.90f, 0.55f));

            Register("planet_porto_livre", "EPÍLOGO", "PORTO LIVRE DE ANU",
                "O monumento escolhido ergue-se sobre a praça livre: os heróis descansam antes do desafio das 22 Supremas Divindades.",
                "Textures/UI/Loading/loading_aurea_nexo", new Color(1.0f, 0.86f, 0.38f));
            Register("porto_livre_anu", "EPÍLOGO", "PORTO LIVRE DE ANU",
                "O monumento escolhido ergue-se sobre a praça livre: os heróis descansam antes do desafio das 22 Supremas Divindades.",
                "Textures/UI/Loading/loading_aurea_nexo", new Color(1.0f, 0.86f, 0.38f));

            Register("cosmic_universe_map", "NAVEGAÇÃO ESTELAR", "MAPA CÓSMICO EM 4 CAMADAS",
                "Alterne entre Sistema Solar, Galáxias, Nebulosas e Universo — respeite o nível mínimo de cada planeta.",
                "Textures/UI/Loading/loading_cosmic_map", new Color(0.42f, 0.76f, 1.0f));
            Register("mothership_hub", "NAVE-MÃE · HUB DE COMANDO", "NAVE-MÃE DE ANU — CONVÉSES 1 A 3",
                "Coordene sua esquadra, forje equipamentos no Hangar, abra o Mapa Estelar e decole para conquistar novos planetas.",
                "Textures/UI/Loading/loading_cosmic_map", new Color(0.32f, 0.88f, 1.0f));
            Register("hangar_360_interior", "HANGAR ESPACIAL 360°", "BAÍA SUBTERRÂNEA & FORJA DE NAVES",
                "Explore o Hangar completo em 360°, inspecione o Caça Estelar Leve, equipe módulos na Forja e decole para o Espaço 3D.",
                "Textures/UI/Hangar/hangar_360_banner_art", new Color(0.28f, 0.86f, 1.0f));
            Register("aurea_nexo_orbital", "PLANETA CONFEDERADO GALÁCTICO · CAPITAL", "PLANETA CONFEDERADO GALÁCTICO — ÁUREA-NEXO",
                "Explore os 9 distritos da Cidade Principal: Grande Empório, Bolsa Prismática, Banco Quântico, Forja Aether, Botica, Clãs, Estaleiro e Vista Cósmica [V].",
                "Textures/UI/Loading/loading_aurea_nexo", new Color(0.95f, 0.78f, 0.34f));
            Register("arena_whitebox_combat", "SIMULAÇÃO TÁTICA", "ARENA LIVRE 360° — TESTE DE COMBATE",
                "Use terreno alto (+40% dano), ataques pelas costas (+45%) e Critical Knockback para derrubar inimigos de platôs.",
                "Textures/UI/Loading/loading_arena_combat", new Color(0.96f, 0.82f, 0.32f));
            Register("prologue_anu_citadel", "PRÓLOGO", "CIDADELA DOURADA DE ANU",
                "O meteoro cristalino rasgou os céus de ANU. Empunhe a Espada do Destino e o Anel Dimensional.",
                "Textures/UI/Loading/loading_prologue_anu", new Color(1.0f, 0.86f, 0.38f));

            // Mundo dos Sonhos (botão REST do acampamento) — vídeo por nº de Cristais do Destino; sem arte estática.
            Register("dream_errante", "MUNDO DOS SONHOS · SONHO ERRANTE", "O CASULO SONHA",
                "Nada aqui obedece. Portas sem parede, vasos que falam, chão que esquece de ser chão — apenas explore.",
                "", new Color(1.0f, 0.78f, 0.42f));
            Register("dream_lucido", "MUNDO DOS SONHOS · SONHO LÚCIDO", "O PORTADOR SABE QUE SONHA",
                "Erga o Anel Dimensional [Z]: pontes invisíveis surgem, portais param de fugir e o sono se alonga.",
                "", new Color(1.0f, 0.86f, 0.45f));
            Register("dream_pesadelo", "MUNDO DOS SONHOS · PESADELO", "A NOITE ETERNA INVADE O SONHO",
                "Os ecos de Malakor caçam dentro do inconsciente. Morrer aqui só te acorda — mas os tesouros raros ficam no abismo.",
                "", new Color(0.92f, 0.12f, 0.28f));
            Register("dream_wake", "DESPERTAR", "DE VOLTA AO MUNDO REAL",
                "O casulo não quebra para te destruir — quebra porque você ficou grande demais para a casca.",
                "", new Color(0.95f, 0.92f, 0.85f));
        }

        private static void Register(string id, string tag, string title, string lore, string bgPath, Color accent)
        {
            Catalog[id] = new MapLoadingScreenMetadata
            {
                MapId = id,
                ChapterTag = tag,
                Title = title,
                LoreOrTip = lore,
                BackgroundResourcePath = bgPath,
                AccentColor = accent
            };
        }

        public static MapLoadingScreenMetadata GetMetadataForMap(string mapId)
        {
            if (!string.IsNullOrEmpty(mapId) && Catalog.TryGetValue(mapId.Trim(), out var meta))
                return meta;

            // Busca parcial por palavra-chave
            string low = (mapId ?? "").ToLowerInvariant();
            foreach (var kv in Catalog)
            {
                if (!string.IsNullOrEmpty(low) && (low.Contains(kv.Key) || kv.Key.Contains(low)))
                    return kv.Value;
            }

            return new MapLoadingScreenMetadata
            {
                MapId = mapId ?? "unknown",
                ChapterTag = "TRANSIÇÃO PLANETÁRIA",
                Title = string.IsNullOrEmpty(mapId) ? "PLANET DISCOVER" : mapId.Replace('_', ' ').ToUpperInvariant(),
                LoreOrTip = "Pré-carregando sua Party ativa e o terreno do setor destino...",
                BackgroundResourcePath = "Textures/UI/Loading/loading_terra_nova",
                AccentColor = new Color(0.28f, 0.85f, 1.0f)
            };
        }

        public void Initialize(UIThemeAndPanelManager ui, PartyAssetPreloader preloader)
        {
            _ui = ui;
            _preloader = preloader;
            BuildOverlayUI();
        }

        private void BuildOverlayUI()
        {
            if (_ui == null || _ui.Root == null || _overlay != null) return;

            _overlay = new VisualElement { name = "MapTransitionLoadingOverlay" };
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0; _overlay.style.right = 0;
            _overlay.style.top = 0; _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = new Color(0.030f, 0.030f, 0.030f, 1f);
            _overlay.style.display = DisplayStyle.None;
            _overlay.style.justifyContent = Justify.SpaceBetween;
            _overlay.style.alignItems = Align.Stretch;

            // 1. Arte 16:9 Full-Bleed do Mapa/Planeta
            _artBackground = new VisualElement { name = "LoadingMapArt" };
            _artBackground.style.position = Position.Absolute;
            _artBackground.style.left = 0; _artBackground.style.right = 0;
            _artBackground.style.top = 0; _artBackground.style.bottom = 0;
            _artBackground.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            _artBackground.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _artBackground.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _overlay.Add(_artBackground);

            _uitkNebula = MakeUitkBackdropLayer("LoadingNebula");
            _overlay.Add(_uitkNebula);
            _uitkVideo = MakeUitkBackdropLayer("LoadingVideo");
            _overlay.Add(_uitkVideo);

            // Véu cinematográfico sutil sobre a imagem para contraste global
            var globalScrim = new VisualElement { name = "LoadingGlobalScrim" };
            globalScrim.style.position = Position.Absolute;
            globalScrim.style.left = 0; globalScrim.style.right = 0;
            globalScrim.style.top = 0; globalScrim.style.bottom = 0;
            globalScrim.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 0.24f);
            globalScrim.pickingMode = PickingMode.Ignore;
            _overlay.Add(globalScrim);

            // 2. FAIXA SUPERIOR COM SOMBRA PROFUNDA ATRÁS DOS TEXTOS (Máxima visibilidade!)
            var topShadowWrap = new VisualElement { name = "LoadingTopTextShadowWrap" };
            topShadowWrap.style.flexDirection = FlexDirection.Column;
            topShadowWrap.style.alignItems = Align.Stretch;

            var topTextBox = new VisualElement { name = "LoadingTopTextBox" };
            topTextBox.style.backgroundColor = new Color(0.039f, 0.039f, 0.039f, 0.86f);
            topTextBox.style.paddingLeft = 56;
            topTextBox.style.paddingRight = 56;
            topTextBox.style.paddingTop = 28;
            topTextBox.style.paddingBottom = 22;
            topTextBox.style.borderBottomWidth = 2;
            topTextBox.style.borderBottomColor = new Color(0.95f, 0.80f, 0.35f, 0.80f);

            var heavyShadow = new TextShadow
            {
                offset = new Vector2(2f, 3f),
                blurRadius = 10f,
                color = new Color(0f, 0f, 0f, 0.98f)
            };
            var crispShadow = new TextShadow
            {
                offset = new Vector2(1.5f, 2.5f),
                blurRadius = 8f,
                color = new Color(0f, 0f, 0f, 0.98f)
            };

            _chapterLabel = new Label("CAPÍTULO");
            _chapterLabel.style.fontSize = 14;
            _chapterLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _chapterLabel.style.color = new Color(0.38f, 0.92f, 1.0f);
            _chapterLabel.style.letterSpacing = 2.5f;
            _chapterLabel.style.marginBottom = 4;
            _chapterLabel.style.textShadow = crispShadow;

            _titleLabel = new Label("PLANET DISCOVER");
            _titleLabel.style.fontSize = 34;
            _titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLabel.style.color = new Color(1.00f, 0.96f, 0.84f);
            _titleLabel.style.marginBottom = 8;
            _titleLabel.style.textShadow = heavyShadow;

            _loreLabel = new Label("");
            _loreLabel.style.fontSize = 16;
            _loreLabel.style.unityFontStyleAndWeight = FontStyle.Normal;
            _loreLabel.style.color = new Color(0.94f, 0.97f, 1.00f);
            _loreLabel.style.whiteSpace = WhiteSpace.Normal;
            _loreLabel.style.maxWidth = 1020;
            _loreLabel.style.textShadow = crispShadow;

            topTextBox.Add(_chapterLabel);
            topTextBox.Add(_titleLabel);
            topTextBox.Add(_loreLabel);
            topShadowWrap.Add(topTextBox);

            // Degradê suave em camadas logo abaixo da caixa de texto para fundir a sombra na arte
            var shadowFade1 = new VisualElement();
            shadowFade1.style.height = 24;
            shadowFade1.style.backgroundColor = new Color(0.039f, 0.039f, 0.039f, 0.46f);
            var shadowFade2 = new VisualElement();
            shadowFade2.style.height = 20;
            shadowFade2.style.backgroundColor = new Color(0.039f, 0.039f, 0.039f, 0.18f);
            topShadowWrap.Add(shadowFade1);
            topShadowWrap.Add(shadowFade2);

            // 3. FAIXA INFERIOR CLEAN TAILWIND COM A MOLDURA OFICIAL + EFEITO AREIA DO TEMPO
            var bottomWrap = new VisualElement { name = "LoadingBottomProgressWrap" };
            bottomWrap.style.flexDirection = FlexDirection.Column;

            var bottomFade = new VisualElement();
            bottomFade.style.height = 24;
            bottomFade.style.backgroundColor = new Color(0.031f, 0.031f, 0.031f, 0.34f);
            bottomWrap.Add(bottomFade);

            var bottomTray = new VisualElement();
            bottomTray.style.backgroundColor = new Color(0.035f, 0.035f, 0.035f, 0.86f);
            bottomTray.style.paddingLeft = 48;
            bottomTray.style.paddingRight = 48;
            bottomTray.style.paddingTop = 12;
            bottomTray.style.paddingBottom = 18;
            bottomTray.style.alignItems = Align.Center;
            bottomTray.style.borderTopWidth = 1f;
            bottomTray.style.borderTopColor = new Color(0.92f, 0.74f, 0.34f, 0.38f);

            const float uitkBarWidth = 780f;
            float uitkBarHeight = Mathf.Round(uitkBarWidth / LoadingFrameAspect);
            var barTrack = new VisualElement { name = "LoadingVitalFrameBar" };
            barTrack.style.width = uitkBarWidth;
            barTrack.style.height = uitkBarHeight;
            barTrack.style.position = Position.Relative;
            barTrack.style.alignSelf = Align.Center;

            // Cavidade interna posicionada atrás da moldura transparente (vidro fumê + Areia do Tempo)
            var cavity = new VisualElement { name = "LoadingLiquidCavity" };
            cavity.style.position = Position.Absolute;
            cavity.style.left = Length.Percent(CavityLeftNorm * 100f);
            cavity.style.right = Length.Percent((1f - CavityRightNorm) * 100f);
            cavity.style.top = Length.Percent((1f - CavityTopNorm) * 100f);
            cavity.style.bottom = Length.Percent(CavityBottomNorm * 100f);
            cavity.style.overflow = Overflow.Hidden;
            cavity.style.borderTopLeftRadius = cavity.style.borderTopRightRadius = 5;
            cavity.style.borderBottomLeftRadius = cavity.style.borderBottomRightRadius = 5;
            cavity.style.backgroundColor = SandTrackGlass;

            _uitkLiquidCanvas = new VisualElement { name = "LoadingStarDustLiquid", pickingMode = PickingMode.Ignore };
            _uitkLiquidCanvas.style.position = Position.Absolute;
            _uitkLiquidCanvas.style.left = 0; _uitkLiquidCanvas.style.right = 0;
            _uitkLiquidCanvas.style.top = 0; _uitkLiquidCanvas.style.bottom = 0;
            _uitkLiquidCanvas.generateVisualContent += DrawUitkSandsOfTimeBar;
            cavity.Add(_uitkLiquidCanvas);

            _barFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _barFill.style.height = Length.Percent(100);
            _barFill.style.width = Length.Percent(0);
            _barFill.style.backgroundColor = Color.clear;
            cavity.Add(_barFill);
            barTrack.Add(cavity);

            // Moldura oficial sobreposta à cavidade (mantém proporção exata dos cristais laterais e emblema central)
            var frameTex = Resources.Load<Texture2D>(LoadingBarFrameResource);
            var frameOverlay = new VisualElement { name = "LoadingFrameOverlay", pickingMode = PickingMode.Ignore };
            frameOverlay.style.position = Position.Absolute;
            frameOverlay.style.left = 0; frameOverlay.style.right = 0;
            frameOverlay.style.top = 0; frameOverlay.style.bottom = 0;
            if (frameTex != null)
            {
                frameOverlay.style.backgroundImage = new StyleBackground(frameTex);
                frameOverlay.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                frameOverlay.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                frameOverlay.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            }
            else
            {
                frameOverlay.style.borderTopLeftRadius = frameOverlay.style.borderTopRightRadius = 10;
                frameOverlay.style.borderBottomLeftRadius = frameOverlay.style.borderBottomRightRadius = 10;
                frameOverlay.style.borderTopWidth = frameOverlay.style.borderBottomWidth = 1.5f;
                frameOverlay.style.borderLeftWidth = frameOverlay.style.borderRightWidth = 1.5f;
                frameOverlay.style.borderTopColor = frameOverlay.style.borderBottomColor = new Color(0.92f, 0.74f, 0.34f, 0.75f);
                frameOverlay.style.borderLeftColor = frameOverlay.style.borderRightColor = new Color(0.92f, 0.74f, 0.34f, 0.75f);
            }
            barTrack.Add(frameOverlay);

            var statusRow = new VisualElement();
            statusRow.style.flexDirection = FlexDirection.Row;
            statusRow.style.justifyContent = Justify.Center;
            statusRow.style.marginTop = 2;

            _stageLabel = new Label("Preparando transição...");
            _stageLabel.style.fontSize = 14;
            _stageLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stageLabel.style.color = new Color(0.96f, 0.92f, 0.80f);
            _stageLabel.style.letterSpacing = 0.8f;
            _stageLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _stageLabel.style.textShadow = crispShadow;

            // Porcentagem oculta conforme design oficial
            _pctLabel = new Label("");
            _pctLabel.style.display = DisplayStyle.None;

            statusRow.Add(_stageLabel);
            statusRow.Add(_pctLabel);

            bottomTray.Add(barTrack);
            bottomTray.Add(statusRow);
            bottomWrap.Add(bottomTray);

            _overlay.Add(topShadowWrap);
            _overlay.Add(bottomWrap);
            _ui.Root.Add(_overlay);
        }

        /// <summary>
        /// Executa a transição entre mapas exibindo a Tela de Loading EXCLUSIVA do mapa de destino,
        /// pré-carregando somente a Party ativa (1–5) + assets do mapa e invocando onReadyToSwitchScene!
        /// </summary>
        public void TransitionToMap(GameSession session, string targetMapId, Action onReadyToSwitchScene)
        {
            LastLoadedMapId = targetMapId;
            if (!Application.isPlaying)
            {
                _preloader?.PreloadPartySyncImmediate(session, targetMapId);
                onReadyToSwitchScene?.Invoke();
                return;
            }

            if (_isTransitioning)
            {
                StopAllCoroutines();
            }
            StartCoroutine(RunTransitionRoutine(session, targetMapId, onReadyToSwitchScene));
        }

        private IEnumerator RunTransitionRoutine(GameSession session, string targetMapId, Action onReadyToSwitchScene)
        {
            _isTransitioning = true;
            try
            {
                var meta = GetMetadataForMap(targetMapId);

                // Zera a barra ANTES de revelar o overlay para nunca piscar 100% de uma transição anterior
                ResetProgressForNewTransition();

                if (_overlay != null)
                {
                    _overlay.BringToFront();
                    _overlay.style.display = DisplayStyle.Flex;
                    _overlay.style.opacity = 1f;

                    _chapterLabel.text = LocalizationCatalog.TranslateText(meta.ChapterTag, GameSettingsManager.CurrentLanguage);
                    _chapterLabel.style.color = meta.AccentColor;
                    _titleLabel.text = LocalizationCatalog.TranslateText(meta.Title, GameSettingsManager.CurrentLanguage);
                    _loreLabel.text = LocalizationCatalog.TranslateText(meta.LoreOrTip, GameSettingsManager.CurrentLanguage);

                    // Somente vídeos nas transições (sem imagens estáticas)
                    _artBackground.style.backgroundImage = StyleKeyword.None;
                    _artBackground.style.backgroundColor = new Color(0.020f, 0.020f, 0.020f, 1f);
                    _artBackground.style.opacity = 1f;
                }

                StartBackdrop(meta, null, hasStaticArt: false);

                AdvanceInSceneStage(InSceneMapLoadingStage.Prepare, 0.65f, $"Entrando em {meta.Title}...", snap: true);
                yield return null;

                // Pré-carrega APENAS a Party ativa (1–5 heróis) + mapa destino dentro da faixa ponderada [0.08..0.84],
                // evitando que o "1.0f / Pronto!" interno do preloader faça a barra regredir depois para 96%.
                if (_preloader != null)
                {
                    yield return _preloader.PreloadPartyAndMapAsync(session, targetMapId, (rawPct, rawMsg) =>
                    {
                        string safeMsg = LoadingProgressTracker.SanitizePreloaderStageMessage(rawPct, rawMsg, "Finalizando setor...");
                        _progress.ReportInSceneStage(InSceneMapLoadingStage.AssetPreload, rawPct);
                        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.016f, 0.08f);
                        float displayed = _progress.AdvanceDisplay(dt, 2.2f);
                        PushVisualProgress(displayed, safeMsg);
                    });
                    AdvanceInSceneStage(InSceneMapLoadingStage.AssetPreload, 1.0f, "Finalizando setor...", speed: 2.2f);
                }
                else
                {
                    AdvanceInSceneStage(InSceneMapLoadingStage.AssetPreload, 0.85f, "Carregando setor...", speed: 2.2f);
                    yield return null;
                    AdvanceInSceneStage(InSceneMapLoadingStage.AssetPreload, 1.0f, "Carregando setor...", speed: 2.2f);
                }

                // Troca de fato o cenário/mapa com a tela de loading cobrindo o rebuild (zero flicker!)
                AdvanceInSceneStage(InSceneMapLoadingStage.SceneRebuild, 0.35f, "Construindo cenário e posicionando Party...", speed: 2.2f);
                onReadyToSwitchScene?.Invoke();
                yield return null;
                AdvanceInSceneStage(InSceneMapLoadingStage.SceneRebuild, 1.0f, "Construindo cenário e posicionando Party...", speed: 2.2f);

                // Aguarda janela elegante antes do "Pronto!" avançando suavemente em [0.95..0.99]
                const float readyHoldSeconds = 1.05f;
                float preReadyMinSeconds = Mathf.Max(0f, LoadingVideoRules.MinDisplaySeconds - readyHoldSeconds);
                while (Time.realtimeSinceStartup - _backdropStartedAt < preReadyMinSeconds)
                {
                    float elapsed = Time.realtimeSinceStartup - _backdropStartedAt;
                    float frac = preReadyMinSeconds > 0.01f
                        ? Mathf.Clamp01(elapsed / preReadyMinSeconds) * 0.85f
                        : 0.85f;
                    AdvanceInSceneStage(InSceneMapLoadingStage.Finalize, frac, "Finalizando setor...", speed: 1.4f);
                    yield return null;
                }

                // Desliza suavemente até 100% e só então exibe "Pronto!"
                yield return GlideToCompleteAndShowReadyRoutine();

                // Mantém brevemente (1.05s) para o jogador ler a dica/lore — e garante o tempo mínimo elegante (3 s) do vídeo
                yield return new WaitForSecondsRealtime(readyHoldSeconds);
                while (Time.realtimeSinceStartup - _backdropStartedAt < LoadingVideoRules.MinDisplaySeconds)
                    yield return null;

                OnBeforeFadeOut?.Invoke(targetMapId);

                if (_overlay != null)
                {
                    float t = 0f;
                    while (t < 0.35f)
                    {
                        t += Time.unscaledDeltaTime;
                        _overlay.style.opacity = Mathf.Clamp01(1f - (t / 0.35f));
                        yield return null;
                    }
                    _overlay.style.display = DisplayStyle.None;
                    _overlay.style.opacity = 1f;
                }
            }
            finally
            {
                if (_overlay != null)
                {
                    _overlay.style.display = DisplayStyle.None;
                    _overlay.style.opacity = 1f;
                }
                StopBackdrop();
                _isTransitioning = false;
            }
        }

        /// <summary>
        /// Reinicia a barra de carregamento para 0% exclusivamente no início de uma nova transição
        /// (antes do overlay ser exibido).
        /// </summary>
        public void ResetProgressForNewTransition()
        {
            _progress.Reset();
            _currentProgress01 = 0f;
            _currentStageMessage = "";

            if (_barFill != null) _barFill.style.width = Length.Percent(0f);
            if (_uitkLiquidCanvas != null) _uitkLiquidCanvas.MarkDirtyRepaint();

            if (_globalLiquidMaterial != null)
            {
                _globalLiquidMaterial.SetFloat(IdFill, 0f);
            }
            else if (_globalBarFillRt != null)
            {
                _globalBarFillRt.anchorMax = new Vector2(0f, 1f);
            }
        }

        /// <summary>
        /// Aplica um valor de progresso de forma estritamente monotônica (nunca diminui entre transições),
        /// sincronizando tanto o overlay UI Toolkit quanto o shader/preenchimento uGUI global.
        /// </summary>
        public float ApplyMonotonicProgress(float normalized01, string message = null)
        {
            float displayed = _progress.ReportAndSnap(normalized01);
            PushVisualProgress(displayed, message);
            return _currentProgress01;
        }

        private void AdvanceAsyncStage(
            AsyncSceneLoadingStage stage,
            float stageFraction01,
            string message,
            float speed = LoadingProgressTracker.DefaultDisplaySpeed,
            bool snap = false)
        {
            float target = _progress.ReportAsyncStage(stage, stageFraction01);
            float displayed = snap
                ? _progress.ReportAndSnap(target)
                : _progress.AdvanceDisplay(Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.08f), speed);
            PushVisualProgress(displayed, message);
        }

        private void AdvanceInSceneStage(
            InSceneMapLoadingStage stage,
            float stageFraction01,
            string message,
            float speed = LoadingProgressTracker.DefaultDisplaySpeed,
            bool snap = false)
        {
            float target = _progress.ReportInSceneStage(stage, stageFraction01);
            float displayed = snap
                ? _progress.ReportAndSnap(target)
                : _progress.AdvanceDisplay(Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.08f), speed);
            PushVisualProgress(displayed, message);
        }

        private IEnumerator GlideToCompleteAndShowReadyRoutine()
        {
            float remaining = Mathf.Max(0f, 1f - _progress.DisplayedProgress);
            float finishSpeed = LoadingProgressTracker.ComputeFinishGlideSpeed(remaining, 0.22f, 1.35f);
            _progress.ReportTarget(1f);
            int guard = 0;
            while (_progress.DisplayedProgress < 0.999f && guard++ < 60)
            {
                float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.004f, 0.05f);
                float displayed = _progress.AdvanceDisplay(dt, finishSpeed);
                PushVisualProgress(displayed, displayed >= 0.999f ? "Pronto!" : "Finalizando setor...");
                yield return null;
            }
            _progress.Complete();
            PushVisualProgress(_progress.DisplayedProgress, "Pronto!");
        }

        private void PushVisualProgress(float displayed01, string message)
        {
            float clamped = (float.IsNaN(displayed01) || float.IsNegativeInfinity(displayed01))
                ? _currentProgress01
                : Mathf.Clamp01(displayed01);

            // Trava defensiva de monotonicidade: durante uma transição a barra NUNCA pode diminuir.
            if (clamped < _currentProgress01)
                clamped = _currentProgress01;

            _currentProgress01 = clamped;

            if (_barFill != null) _barFill.style.width = Length.Percent(clamped * 100f);
            if (_uitkLiquidCanvas != null) _uitkLiquidCanvas.MarkDirtyRepaint();

            string translated = !string.IsNullOrEmpty(message)
                ? LocalizationCatalog.TranslateText(message, GameSettingsManager.CurrentLanguage)
                : null;
            if (translated != null)
                _currentStageMessage = translated;

            if (_stageLabel != null && translated != null)
                _stageLabel.text = translated;

            if (_globalLiquidMaterial != null)
            {
                _globalLiquidMaterial.SetFloat(IdFill, clamped);
            }
            else if (_globalBarFillRt != null)
            {
                _globalBarFillRt.anchorMax = new Vector2(clamped, 1f);
            }

            if (_globalStageText != null && translated != null)
                _globalStageText.text = translated;
        }

        // ==========================================================================================================
        // SERVIÇO GLOBAL PERSISTENTE (DontDestroyOnLoad) — TELA DE LOADING EM TODA TROCA DE CENA / MAPA!
        // Garante que nenhuma chamada de troca de cena congele o frame anterior: pinta o loading imediatamente,
        // carrega a cena via LoadSceneAsync com barra de progresso real e faz fade-out suave após o novo mapa abrir.
        // ==========================================================================================================

        public static string ResolveDefaultMapIdForScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return "planet_terra_verde";
            if (string.Equals(sceneName, KharDunSceneRuntimeController.SceneNameA, StringComparison.OrdinalIgnoreCase))
                return "chapter01_khardun_surface";
            if (string.Equals(sceneName, KharDunSceneRuntimeController.SceneNameB, StringComparison.OrdinalIgnoreCase))
                return "chapter01_khardun_cavern";
            if (string.Equals(sceneName, KharDunSceneRuntimeController.SceneNameC, StringComparison.OrdinalIgnoreCase))
                return "chapter01_khardun_cenarioC";
            if (string.Equals(sceneName, "Scene_MotherShip_Base", StringComparison.OrdinalIgnoreCase))
                return "mothership_hub";
            if (string.Equals(sceneName, PlanetDiscover.Core.World.HangarInteriorGridData.SceneName, StringComparison.OrdinalIgnoreCase))
                return PlanetDiscover.Core.World.HangarInteriorGridData.LoadingMapId;
            if (string.Equals(sceneName, PlanetDiscover.Core.World.AureaNexoWorldData.SceneName, StringComparison.OrdinalIgnoreCase))
                return PlanetDiscover.Core.World.AureaNexoWorldData.MapLoadingId;
            if (string.Equals(sceneName, PlanetDiscover.Core.VaelMora.VaelMoraIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return PlanetDiscover.Core.VaelMora.VaelMoraIds.LoadingMapId;
            if (string.Equals(sceneName, PlanetDiscover.Core.FerrumIX.FerrumIXIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return PlanetDiscover.Core.FerrumIX.FerrumIXIds.LoadingMapId;
            if (string.Equals(sceneName, PlanetDiscover.Core.NoZero.NoZeroIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return PlanetDiscover.Core.NoZero.NoZeroIds.LoadingMapId;
            if (string.Equals(sceneName, PlanetDiscover.Core.MiragemDeVidro.MiragemIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return PlanetDiscover.Core.MiragemDeVidro.MiragemIds.LoadingMapId;
            if (string.Equals(sceneName, PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return PlanetDiscover.Core.SelvaVyr.SelvaVyrIds.LoadingMapId;
            if (string.Equals(sceneName, PlanetDiscover.Core.FendaDestrocos.FendaDestrocosIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return "planet_fenda_destrocos";
            if (string.Equals(sceneName, PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return "planet_santuario_eclipse";
            if (string.Equals(sceneName, PlanetDiscover.Core.MarDeNevoa.MarDeNevoaIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return "planet_mar_nevoa_omega";
            if (string.Equals(sceneName, PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.SceneName, StringComparison.OrdinalIgnoreCase))
                return "planet_coracao_anu";
            if (string.Equals(sceneName, PlanetDiscover.Core.CoracaoAnu.CoracaoAnuIds.EpilogueSceneName, StringComparison.OrdinalIgnoreCase))
                return "planet_porto_livre";
            if (string.Equals(sceneName, PlanetDiscover.Core.Dream.DreamWorldRules.SceneName, StringComparison.OrdinalIgnoreCase))
                return PlanetDiscover.Core.Dream.DreamWorldRules.MapIdErrante;
            if (PlanetDiscover.Core.Cosmos.SecretPlanetSceneCatalog.TryGetBySceneName(sceneName, out var secretSpec))
                return secretSpec.LoadingMapId;
            if (string.Equals(sceneName, PlanetDiscover.Core.ArchonBase.ArchonBaseWorldData.SceneName, StringComparison.OrdinalIgnoreCase))
                return "archon_base";
            if (string.Equals(sceneName, PlanetDiscover.Presentation.SquadBattle.SquadBattleSceneBootstrap.SceneName, StringComparison.OrdinalIgnoreCase))
                return "planetary_conquest_rts";
            return "planet_terra_verde";
        }

        public static MapTransitionLoadingController EnsureGlobal()
        {
            if (_globalInstance != null) return _globalInstance;
            var go = new GameObject("[MapTransitionLoadingGlobal]");
            if (Application.isPlaying)
                DontDestroyOnLoad(go);
            _globalInstance = go.AddComponent<MapTransitionLoadingController>();
            _globalInstance._isGlobalHost = true;
            _globalInstance.BuildGlobalOverlayCanvas();
            return _globalInstance;
        }

        /// <summary>
        /// Troca de cena Unity SEMPRE coberta pela tela de loading persistente (DontDestroyOnLoad + LoadSceneAsync).
        /// Em EditMode/BatchMode sem Play Mode, executa <paramref name="beforeLoad"/> sincronamente sem travar testes.
        /// </summary>
        public static bool TransitionToScene(string targetSceneName, string targetMapId = null, GameSession session = null, Action beforeLoad = null)
        {
            if (string.IsNullOrEmpty(targetSceneName)) return false;
            string resolvedMapId = !string.IsNullOrEmpty(targetMapId)
                ? targetMapId
                : ResolveDefaultMapIdForScene(targetSceneName);

            if (!Application.isPlaying)
            {
                beforeLoad?.Invoke();
                return true;
            }

            if (!Application.CanStreamedLevelBeLoaded(targetSceneName))
                return false;

            var host = EnsureGlobal();
            if (host._isTransitioning)
                return true; // já está carregando outra cena — ignora spam de [F] ou duplo clique

            host.LastLoadedMapId = resolvedMapId;
            host.StartCoroutine(host.RunAsyncSceneTransitionRoutine(targetSceneName, resolvedMapId, session, beforeLoad));
            return true;
        }

        private void OnDestroy()
        {
            if (_globalLiquidMaterial != null)
            {
                if (Application.isPlaying) Destroy(_globalLiquidMaterial);
                else DestroyImmediate(_globalLiquidMaterial);
                _globalLiquidMaterial = null;
            }
            if (_globalInstance == this)
                _globalInstance = null;
        }

        private void BuildGlobalOverlayCanvas()
        {
            if (_globalCanvas != null) return;

            var canvasGo = new GameObject("GlobalMapLoadingCanvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);

            _globalCanvas = canvasGo.GetComponent<Canvas>();
            _globalCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _globalCanvas.sortingOrder = 31900; // acima de qualquer HUD/UITK/cutscene, logo abaixo do cursor (32000)

            var scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _globalGroup = canvasGo.GetComponent<CanvasGroup>();
            _globalGroup.alpha = 0f;
            _globalGroup.blocksRaycasts = true;
            _globalGroup.interactable = false;

            Font font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            if (font == null)
                font = Font.CreateDynamicFontFromOSFont("Segoe UI", 20);

            // 0. Fundo sólido de segurança (zero flash de cena antiga/vazia)
            var bgGo = CreateStretchUiObject("SolidBackdrop", canvasGo.transform);
            _globalFallbackBg = bgGo.AddComponent<UnityEngine.UI.Image>();
            _globalFallbackBg.color = new Color(0.030f, 0.030f, 0.030f, 1f);
            _globalFallbackBg.raycastTarget = true;

            // 1. Arte 16:9 full-bleed do mapa destino
            var artGo = CreateStretchUiObject("LoadingMapArt", canvasGo.transform);
            _globalArtImage = artGo.AddComponent<UnityEngine.UI.RawImage>();
            _globalArtImage.color = Color.white;
            _globalArtImage.raycastTarget = false;
            _globalArtFitter = artGo.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            _globalArtFitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
            _globalArtFitter.aspectRatio = 16f / 9f;

            _globalNebulaImage = MakeGlobalBackdropLayer("LoadingNebula", canvasGo.transform);
            _globalVideoImage = MakeGlobalBackdropLayer("LoadingVideo", canvasGo.transform);

            // Véu cinematográfico sutil
            var scrimGo = CreateStretchUiObject("GlobalScrim", canvasGo.transform);
            var scrimImg = scrimGo.AddComponent<UnityEngine.UI.Image>();
            scrimImg.color = new Color(0.020f, 0.020f, 0.020f, 0.24f);
            scrimImg.raycastTarget = false;

            // 2. Faixa superior escura com sombra profunda atrás dos textos
            var topBoxGo = new GameObject("TopTextBox", typeof(RectTransform));
            topBoxGo.transform.SetParent(canvasGo.transform, false);
            var topRt = topBoxGo.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = Vector2.zero;
            topRt.sizeDelta = new Vector2(0f, 186f);
            var topImg = topBoxGo.AddComponent<UnityEngine.UI.Image>();
            topImg.color = new Color(0.039f, 0.039f, 0.039f, 0.88f);
            topImg.raycastTarget = false;

            var topBorderGo = new GameObject("TopGoldBorder", typeof(RectTransform));
            topBorderGo.transform.SetParent(topBoxGo.transform, false);
            var topBorderRt = topBorderGo.GetComponent<RectTransform>();
            topBorderRt.anchorMin = new Vector2(0f, 0f);
            topBorderRt.anchorMax = new Vector2(1f, 0f);
            topBorderRt.pivot = new Vector2(0.5f, 0f);
            topBorderRt.sizeDelta = new Vector2(0f, 3f);
            _globalTopBorder = topBorderGo.AddComponent<UnityEngine.UI.Image>();
            _globalTopBorder.color = new Color(0.95f, 0.80f, 0.35f, 0.82f);
            _globalTopBorder.raycastTarget = false;

            // Degradê suave abaixo da faixa superior
            var topFadeGo = new GameObject("TopFade", typeof(RectTransform));
            topFadeGo.transform.SetParent(canvasGo.transform, false);
            var topFadeRt = topFadeGo.GetComponent<RectTransform>();
            topFadeRt.anchorMin = new Vector2(0f, 1f);
            topFadeRt.anchorMax = new Vector2(1f, 1f);
            topFadeRt.pivot = new Vector2(0.5f, 1f);
            topFadeRt.anchoredPosition = new Vector2(0f, -186f);
            topFadeRt.sizeDelta = new Vector2(0f, 44f);
            var topFadeImg = topFadeGo.AddComponent<UnityEngine.UI.Image>();
            topFadeImg.color = new Color(0.039f, 0.039f, 0.039f, 0.42f);
            topFadeImg.raycastTarget = false;

            _globalChapterText = CreateGlobalLoadingLabel(topBoxGo.transform, "ChapterLabel", font, 17, FontStyle.Bold,
                new Color(0.38f, 0.92f, 1.0f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(72f, -24f), new Vector2(-72f, -52f));

            _globalTitleText = CreateGlobalLoadingLabel(topBoxGo.transform, "TitleLabel", font, 40, FontStyle.Bold,
                new Color(1.00f, 0.96f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(72f, -56f), new Vector2(-72f, -110f));

            _globalLoreText = CreateGlobalLoadingLabel(topBoxGo.transform, "LoreLabel", font, 20, FontStyle.Normal,
                new Color(0.94f, 0.97f, 1.00f), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(72f, -114f), new Vector2(-72f, -176f));

            // 3. Faixa inferior clean Tailwind com a moldura oficial + efeito Areia do Tempo (sem %)
            const float trayHeight = 196f;
            const float barWidth = 960f;
            float barHeight = Mathf.Round(barWidth / LoadingFrameAspect); // ~158 px (proporção nativa exata)
            var bottomFadeGo = new GameObject("BottomFade", typeof(RectTransform));
            bottomFadeGo.transform.SetParent(canvasGo.transform, false);
            var bottomFadeRt = bottomFadeGo.GetComponent<RectTransform>();
            bottomFadeRt.anchorMin = new Vector2(0f, 0f);
            bottomFadeRt.anchorMax = new Vector2(1f, 0f);
            bottomFadeRt.pivot = new Vector2(0.5f, 0f);
            bottomFadeRt.anchoredPosition = new Vector2(0f, trayHeight);
            bottomFadeRt.sizeDelta = new Vector2(0f, 34f);
            var bottomFadeImg = bottomFadeGo.AddComponent<UnityEngine.UI.Image>();
            bottomFadeImg.color = new Color(0.031f, 0.031f, 0.031f, 0.34f);
            bottomFadeImg.raycastTarget = false;

            var bottomTrayGo = new GameObject("BottomTray", typeof(RectTransform));
            bottomTrayGo.transform.SetParent(canvasGo.transform, false);
            var bottomRt = bottomTrayGo.GetComponent<RectTransform>();
            bottomRt.anchorMin = new Vector2(0f, 0f);
            bottomRt.anchorMax = new Vector2(1f, 0f);
            bottomRt.pivot = new Vector2(0.5f, 0f);
            bottomRt.anchoredPosition = Vector2.zero;
            bottomRt.sizeDelta = new Vector2(0f, trayHeight);
            var bottomImg = bottomTrayGo.AddComponent<UnityEngine.UI.Image>();
            bottomImg.color = new Color(0.035f, 0.035f, 0.035f, 0.88f);
            bottomImg.raycastTarget = false;

            var bottomBorderGo = new GameObject("BottomGoldBorder", typeof(RectTransform));
            bottomBorderGo.transform.SetParent(bottomTrayGo.transform, false);
            var bottomBorderRt = bottomBorderGo.GetComponent<RectTransform>();
            bottomBorderRt.anchorMin = new Vector2(0f, 1f);
            bottomBorderRt.anchorMax = new Vector2(1f, 1f);
            bottomBorderRt.pivot = new Vector2(0.5f, 1f);
            bottomBorderRt.sizeDelta = new Vector2(0f, 1.5f);
            var bottomBorderImg = bottomBorderGo.AddComponent<UnityEngine.UI.Image>();
            bottomBorderImg.color = new Color(0.92f, 0.74f, 0.34f, 0.42f);
            bottomBorderImg.raycastTarget = false;

            // Container centralizado na proporção nativa exata da moldura (sem esticar o cristal central nem as pontas)
            var trackGo = new GameObject("ProgressTrack", typeof(RectTransform));
            trackGo.transform.SetParent(bottomTrayGo.transform, false);
            var trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0.5f, 1f);
            trackRt.anchorMax = new Vector2(0.5f, 1f);
            trackRt.pivot = new Vector2(0.5f, 1f);
            trackRt.anchoredPosition = new Vector2(0f, -8f);
            trackRt.sizeDelta = new Vector2(barWidth, barHeight);

            // Cavidade interna recortada ATRÁS da moldura transparente (efeito Areia do Tempo)
            var hostGo = new GameObject("LiquidHost", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D));
            hostGo.transform.SetParent(trackGo.transform, false);
            _globalLiquidHostRt = hostGo.GetComponent<RectTransform>();
            _globalLiquidHostRt.anchorMin = new Vector2(CavityLeftNorm, CavityBottomNorm);
            _globalLiquidHostRt.anchorMax = new Vector2(CavityRightNorm, CavityTopNorm);
            _globalLiquidHostRt.offsetMin = Vector2.zero;
            _globalLiquidHostRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("ProgressFill", typeof(RectTransform));
            fillGo.transform.SetParent(hostGo.transform, false);
            _globalBarFillRt = fillGo.GetComponent<RectTransform>();
            _globalBarFillRt.anchorMin = Vector2.zero;
            _globalBarFillRt.anchorMax = Vector2.one;
            _globalBarFillRt.offsetMin = Vector2.zero;
            _globalBarFillRt.offsetMax = Vector2.zero;
            _globalBarFillImg = fillGo.AddComponent<UnityEngine.UI.Image>();
            _globalBarFillImg.sprite = HudUiKit.WhiteSprite;
            _globalBarFillImg.type = UnityEngine.UI.Image.Type.Simple;
            _globalBarFillImg.color = Color.white;
            _globalBarFillImg.raycastTarget = false;

            _globalLiquidMaterial = CreateSandsOfTimeMaterial();
            if (_globalLiquidMaterial != null)
            {
                _globalLiquidMaterial.SetColor(IdSandDeep, SandDeep);
                _globalLiquidMaterial.SetColor(IdSandMid, SandMid);
                _globalLiquidMaterial.SetColor(IdSandBright, SandBright);
                _globalLiquidMaterial.SetColor(IdSandTip, SandTip);
                _globalLiquidMaterial.SetColor(IdTrackColor, SandTrackGlass);
                _globalLiquidMaterial.SetFloat(IdFill, 0f);
                _globalLiquidMaterial.SetFloat(IdRectAspect, 14f);
                _globalBarFillImg.material = _globalLiquidMaterial;
            }
            else
            {
                _globalBarFillRt.anchorMax = new Vector2(0f, 1f);
                _globalBarFillImg.color = SandBright;
            }

            // Moldura oficial (aço escuro + ouro + tubos ciano/violeta + cristais) renderizada POR CIMA da cavidade
            var frameGo = new GameObject("ProgressFrameOverlay", typeof(RectTransform));
            frameGo.transform.SetParent(trackGo.transform, false);
            var frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchorMin = Vector2.zero;
            frameRt.anchorMax = Vector2.one;
            frameRt.offsetMin = Vector2.zero;
            frameRt.offsetMax = Vector2.zero;
            var frameImg = frameGo.AddComponent<UnityEngine.UI.Image>();
            frameImg.raycastTarget = false;
            var frameSprite = LoadLoadingBarFrameSprite();
            if (frameSprite != null)
            {
                frameImg.sprite = frameSprite;
                frameImg.type = UnityEngine.UI.Image.Type.Simple;
                frameImg.color = Color.white;
                frameImg.preserveAspect = true;
            }
            else
            {
                frameImg.color = Color.clear;
                var trackOutline = trackGo.AddComponent<UnityEngine.UI.Outline>();
                trackOutline.effectColor = new Color(0.92f, 0.74f, 0.34f, 0.75f);
                trackOutline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            _globalStageText = CreateGlobalLoadingLabel(bottomTrayGo.transform, "StageLabel", font, 17, FontStyle.Bold,
                new Color(0.96f, 0.92f, 0.80f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(72f, 10f), new Vector2(-72f, 40f));

            // Porcentagem oculta conforme design oficial (sem %)
            _globalPctText = CreateGlobalLoadingLabel(bottomTrayGo.transform, "PctLabel", font, 19, FontStyle.Bold,
                new Color(1.0f, 0.88f, 0.42f), TextAnchor.MiddleRight,
                new Vector2(0.82f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(-72f, 40f));
            _globalPctText.text = "";
            _globalPctText.gameObject.SetActive(false);

            _globalCanvas.gameObject.SetActive(false);
        }

        public static Sprite LoadLoadingBarFrameSprite()
        {
            var sprite = Resources.Load<Sprite>(LoadingBarFrameResource);
            if (sprite != null) return sprite;

            var tex = Resources.Load<Texture2D>(LoadingBarFrameResource);
            if (tex == null) return null;
            if (_cachedLoadingFrameSprite != null && _cachedLoadingFrameSprite.texture == tex)
                return _cachedLoadingFrameSprite;
            _cachedLoadingFrameSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            _cachedLoadingFrameSprite.name = "PD_LoadingBarFrameHourglass";
            return _cachedLoadingFrameSprite;
        }

        public static Material CreateSandsOfTimeMaterial()
        {
            var src = Resources.Load<Material>(SandsOfTimeMaterialResource);
            if (src != null) return new Material(src);

            var shader = Shader.Find(SandsOfTimeShaderName);
            if (shader == null) return null;
            return new Material(shader) { name = "PD_LoadingSandsOfTime_Instance" };
        }

        private static GameObject CreateStretchUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private static UnityEngine.UI.Text CreateGlobalLoadingLabel(
            Transform parent, string name, Font font, int fontSize, FontStyle style, Color color,
            TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var txt = go.AddComponent<UnityEngine.UI.Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            var shadow = go.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return txt;
        }

        public static bool WarmOverlayFontFirst = true;
        public static bool PauseOldCamerasUnderOverlay = true;
        private readonly List<Camera> _pausedCameras = new List<Camera>();

        /// <summary>Overlay de loading visível (opaco ou em fade) — o "vídeo" está na tela.</summary>
        public static bool OverlayVisible => _globalInstance != null && _globalInstance._globalCanvas != null
            && _globalInstance._globalCanvas.gameObject.activeInHierarchy && _globalInstance._globalGroup != null && _globalInstance._globalGroup.alpha > 0.01f;

        private static void PauseSceneCameras(List<Camera> into)
        {
            into.Clear();
            foreach (var cam in Camera.allCameras) // só as habilitadas
            {
                if (cam == null || !cam.enabled || cam.targetTexture != null) continue; // RTs (palco, retratos) seguem
                if (cam.gameObject.scene.name == "DontDestroyOnLoad") continue;
                cam.enabled = false; into.Add(cam);
            }
        }
        public static bool PrewarmShadersUnderLoading = true;
        /// <summary>Desliga câmeras/Canvas do mundo por baixo do overlay opaco (t564u).</summary>
        public static bool PauseUnderlayUnderOverlay = true;
        public static string LastUnderlayReport { get; private set; } = "";
        public static string LastPostFadeCleanupReport { get; private set; } = "";
        private Loading.UnderlayPause _underlay;

        /// <summary>
        /// Resources.UnloadUnusedAssets da troca aditiva só depois do loading fechar e o fade terminar (t564u) — nunca
        /// com o vídeo na tela. Se outra transição começar antes, ela faz a limpeza antes de mostrar o overlay.
        /// </summary>
        private IEnumerator PostFadeAssetCleanup()
        {
            yield return null; yield return null;
            if (_isTransitioning || OverlayVisible) yield break;
            var op = Loading.AdditiveSceneSwap.StartPendingAssetCleanup();
            if (op == null) yield break;
            Loading.FrameTag.Stage = "cleanup.postfade";
            var sw = System.Diagnostics.Stopwatch.StartNew(); int frames = 0;
            while (!op.isDone) { frames++; yield return null; }
            if (Loading.FrameTag.Stage == "cleanup.postfade") Loading.FrameTag.Stage = "";
            LastPostFadeCleanupReport = (LastPostFadeCleanupReport.Length > 0 ? LastPostFadeCleanupReport + " | " : "") + $"frames={frames} parede={sw.Elapsed.TotalMilliseconds:0}ms";
        }
        public static string LastOverlayWarmReport { get; private set; } = "";
        private readonly HashSet<string> _overlayWarmed = new HashSet<string>();

        private IEnumerator WarmOverlayGlyphsRoutine(MapLoadingScreenMetadata meta, GameLanguage lang, double budgetMs)
        {
            var labels = new[] { _globalChapterText, _globalTitleText, _globalLoreText, _globalStageText, _globalPctText };
            string metaText = LocalizationCatalog.TranslateText(meta.ChapterTag, lang) + LocalizationCatalog.TranslateText(meta.Title, lang)
                              + LocalizationCatalog.TranslateText(meta.LoreOrTip, lang);
            string common = Loading.LoadingWarmup.HudGlyphs + "Carregando cenário e geometria... Preparando iluminação e entidades... Finalizando setor... mapa";
            // escala do CanvasScaler (ScaleWithScreenSize 1920x1080, match 0.5) — o canvas ainda está desligado
            float lw = Mathf.Log(Mathf.Max(1, Screen.width) / 1920f, 2f), lh = Mathf.Log(Mathf.Max(1, Screen.height) / 1080f, 2f);
            float scale = Mathf.Pow(2f, Mathf.Lerp(lw, lh, 0.5f));
            var gen = new TextGenerator(64);
            var frame = System.Diagnostics.Stopwatch.StartNew(); var total = System.Diagnostics.Stopwatch.StartNew();
            double worst = 0; int frames = 1, chars = 0;
            foreach (var t in labels)
            {
                if (t == null || t.font == null) continue;
                var st = t.GetGenerationSettings(new Vector2(4000f, 400f));
                st.scaleFactor = scale; st.generateOutOfBounds = true;
                string key = $"{t.font.name}|{t.fontSize}|{t.fontStyle}|{scale:0.000}";
                bool first = _overlayWarmed.Add(key);
                var set = new HashSet<char>();
                foreach (char c in (first ? common : "") + metaText) if (!char.IsControl(c)) set.Add(c);
                foreach (char c in set)
                {
                    gen.Populate(c.ToString(), st); chars++;
                    if (frame.Elapsed.TotalMilliseconds >= budgetMs)
                    {
                        worst = System.Math.Max(worst, frame.Elapsed.TotalMilliseconds);
                        total.Stop(); yield return null; total.Start(); frame.Restart(); frames++;
                    }
                }
            }
            worst = System.Math.Max(worst, frame.Elapsed.TotalMilliseconds);
            LastOverlayWarmReport = (LastOverlayWarmReport.Length > 0 ? LastOverlayWarmReport + " | " : "") + $"glifos={chars} frames={frames} trabalho={total.Elapsed.TotalMilliseconds:0.0}ms maior_frame={worst:0.0}ms escala={scale:0.00}";
        }

        private IEnumerator RunAsyncSceneTransitionRoutine(string targetSceneName, string targetMapId, GameSession session, Action beforeLoad)
        {
            _isTransitioning = true;
            try
            {
                var lang = GameSettingsManager.CurrentLanguage;
                bool playDreamSleepPrelude = DreamSleepPreludeOverlay.IsDreamEntryMap(targetMapId);
                if (playDreamSleepPrelude)
                {
                    Loading.FrameTag.Stage = "sleep_prelude";
                    if (_sleepPrelude == null)
                        _sleepPrelude = GetComponent<DreamSleepPreludeOverlay>() ?? gameObject.AddComponent<DreamSleepPreludeOverlay>();
                    yield return _sleepPrelude.PlayFadeOutAndSleepTitleRoutine(lang);
                }

                // antes do vídeo (troca aditiva anterior): espera a coleta terminar — ela roda num frame do preloading,
                // então precisa acabar ANTES de o overlay aparecer (senão cai num frame com o vídeo na tela)
                Loading.FrameTag.Stage = "cleanup";
                var cleanup = Loading.AdditiveSceneSwap.UnloadUnusedAssetsBeforeNextTransition();
                while (cleanup != null && !cleanup.isDone) yield return null;
                BuildGlobalOverlayCanvas();
                var meta = GetMetadataForMap(targetMapId);

                // Fonte fria do overlay (t563u): o 1º loading rasterizava todos os glifos num frame (122 ms de
                // Font.CacheFontForText). Aquece antes do overlay aparecer, ≤ 4 ms/frame, nas escalas reais dos rótulos.
                Loading.FrameTag.Stage = "glyphs";
                if (_globalCanvas != null && WarmOverlayFontFirst)
                {
                    var wf = WarmOverlayGlyphsRoutine(meta, lang, 4.0);
                    while (wf.MoveNext()) yield return wf.Current;
                }

                // Zera a barra ANTES de ativar o Canvas global para nunca exibir 100% residual de uma transição anterior
                ResetProgressForNewTransition();

                if (_globalCanvas != null)
                {
                    _globalCanvas.gameObject.SetActive(true);
                    _globalGroup.alpha = 1f;
                    _globalGroup.blocksRaycasts = true;

                    if (_globalChapterText != null)
                    {
                        _globalChapterText.text = LocalizationCatalog.TranslateText(meta.ChapterTag, lang);
                        _globalChapterText.color = meta.AccentColor;
                    }
                    if (_globalTitleText != null)
                        _globalTitleText.text = LocalizationCatalog.TranslateText(meta.Title, lang);
                    if (_globalLoreText != null)
                        _globalLoreText.text = LocalizationCatalog.TranslateText(meta.LoreOrTip, lang);
                    if (_globalBarFillImg != null && _globalLiquidMaterial == null)
                        _globalBarFillImg.color = SandBright;
                    if (_globalTopBorder != null)
                        _globalTopBorder.color = new Color(meta.AccentColor.r, meta.AccentColor.g, meta.AccentColor.b, 0.85f);

                    // Somente vídeos nas transições (sem imagens estáticas)
                    StartBackdrop(meta, targetSceneName, hasStaticArt: false);
                    if (_globalArtImage != null)
                    {
                        _globalArtImage.texture = null;
                        _globalArtImage.enabled = false;
                    }
                    if (_globalFallbackBg != null)
                        _globalFallbackBg.color = new Color(0.020f, 0.020f, 0.020f, 1f);
                }

                // Pinta 2 frames na GPU ANTES de iniciar o carregamento para o jogador ver a tela imediatamente (zero sensação de travamento!)
                Loading.FrameTag.Stage = "show";
                string localizedTitle = LocalizationCatalog.TranslateText(meta.Title, lang);
                AdvanceAsyncStage(AsyncSceneLoadingStage.Prepare, 0.45f, $"Entrando em {localizedTitle}...", snap: true);
                yield return null;
                AdvanceAsyncStage(AsyncSceneLoadingStage.Prepare, 0.72f, "Carregando mapa...", snap: true);
                yield return null;

                // Se veio do prelúdio "Dormindo", dissolve suavemente o véu preto revelando o vídeo de loading já ativo
                if (playDreamSleepPrelude && _sleepPrelude != null)
                    StartCoroutine(_sleepPrelude.FadeOutBlackVeilRoutine());

                // Aquecimentos fatiados sob o vídeo (t562u): glifos da fonte do sonho e assets do spawn do herói (pedidos
                // ANTES da cena entrar na fila). A ativação espera por eles só até um teto curto (nunca segura o jogador).
                var warm = Loading.LoadingWarmup.Begin(this, session);
                // Shaders/PSOs (t563u): ShaderVariantCollection.WarmUpProgressively ≤ 3 ms/frame com o vídeo rodando;
                // corre à parte (não segura a ativação).
                if (PrewarmShadersUnderLoading) StartCoroutine(Loading.LoadingShaderPrewarm.Run(LoadingVideoRules.IsDreamMap(targetMapId)));

                // Pré-carregamento (t547u): a cena pode já estar parqueada a 90% (LoadSceneAsync preditivo, prioridade Low).
                var director = LoadingPreloadDirector.Ensure();
                var resolution = director.Claim(targetSceneName, out AsyncOperation op); // sobe para High só aqui
                if (resolution == PreloadRequestResolution.DiscardParkedThenLoad)
                {
                    float discardStart = Time.realtimeSinceStartup;
                    var discard = director.DiscardParkedRoutine();
                    while (discard != null && discard.MoveNext())
                    {
                        float discardFrac = 0.72f + 0.26f * LoadingProgressTracker.EvaluateAsymptoticStageFraction(
                            Time.realtimeSinceStartup - discardStart, 0.6f, 0.95f);
                        AdvanceAsyncStage(AsyncSceneLoadingStage.Prepare, discardFrac, "Carregando mapa...", speed: 1.6f);
                        yield return discard.Current;
                    }
                }
                AdvanceAsyncStage(AsyncSceneLoadingStage.Prepare, 1.0f, "Carregando mapa...", speed: 1.8f);

                beforeLoad?.Invoke();
                // t563u: o overlay opaco cobre a tela — as câmeras da cena que sai param de renderizar (no GPU de software cada
                // frame invisível dela competia com o vídeo: Blit da nebulosa de 60–110 ms). Voltam no finally se a cena ficar.
                if (PauseOldCamerasUnderOverlay) PauseSceneCameras(_pausedCameras);
                // t564u: com o overlay opaco, nada do mundo por baixo é desenhado — câmeras e Canvas da cena que sai
                // (Canvas desativados um por frame), Canvas da cena que entra conforme ela os cria; religados aos poucos
                // no fim, ainda sob o overlay opaco, antes do fade.
                if (PauseUnderlayUnderOverlay)
                {
                    string target = targetSceneName;
                    _underlay = new Loading.UnderlayPause { Keep = transform, IsOld = sc => sc.name != target };
                    _underlay.Capture();
                }

                // Troca aditiva (t563u): LoadSceneMode.Single faz GC.Collect + UnloadUnusedAssets DENTRO do frame de
                // ativação (321 ms medidos no editor só no GC) e congela o vídeo. Aditiva: a cena nova entra ao lado,
                // a antiga é desligada aos poucos antes da ativação e descarregada com UnloadSceneAsync depois.
                bool additive = AdditiveSceneSwap && (op == null || director.LastClaimAdditive);
                var oldScenes = new List<Scene>();
                if (additive)
                    for (int si = 0; si < SceneManager.sceneCount; si++)
                    {
                        var sc = SceneManager.GetSceneAt(si);
                        if (sc.IsValid() && sc.isLoaded && sc.name != targetSceneName) oldScenes.Add(sc);
                    }
                MenuOpenState.ClearForSceneTransition();
                if (op == null)
                {
                    op = SceneManager.LoadSceneAsync(targetSceneName, additive ? LoadSceneMode.Additive : LoadSceneMode.Single);
                    if (op != null) op.allowSceneActivation = false;
                }
                if (op != null)
                {
                    // Vídeo em loop enquanto carrega; ativa só quando pronto (≥ 90%) E após o tempo mínimo elegante.
                    // Nunca trava: se o PC demorar 8–12 s o vídeo continua rodando (unscaled) e a barra segue a faixa SceneLoad [0.14..0.72].
                    Loading.FrameTag.Stage = "load";
                    float warmupWaitStart = -1f;
                    while (!LoadingVideoRules.ReadyToActivate(op.progress, Time.realtimeSinceStartup - _backdropStartedAt, LoadingVideoRules.MinDisplaySeconds)
                           || (!warm.Done && Time.realtimeSinceStartup - _backdropStartedAt < LoadingVideoRules.MinDisplaySeconds + 3f))
                    {
                        float elapsed = Time.realtimeSinceStartup - _backdropStartedAt;
                        bool loadReady = LoadingVideoRules.ReadyToActivate(op.progress, elapsed, LoadingVideoRules.MinDisplaySeconds);
                        if (loadReady && !warm.Done && warmupWaitStart < 0f)
                            warmupWaitStart = Time.realtimeSinceStartup;
                        float warmWait = warmupWaitStart >= 0f ? (Time.realtimeSinceStartup - warmupWaitStart) : 0f;

                        float stageFraction = LoadingProgressTracker.EvaluateAsyncLoadFraction(
                            op.progress, elapsed, LoadingVideoRules.MinDisplaySeconds, warm.Done, warmWait, 3f);
                        string stage = stageFraction < 0.35f
                            ? "Carregando cenário e geometria..."
                            : (stageFraction < 0.78f ? "Preparando iluminação e entidades..." : "Finalizando setor...");
                        AdvanceAsyncStage(AsyncSceneLoadingStage.SceneLoad, stageFraction, stage, speed: 1.6f);
                        _underlay?.Capture();
                        yield return null;
                    }
                    AdvanceAsyncStage(AsyncSceneLoadingStage.SceneLoad, 1.0f, "Finalizando setor...", speed: 1.6f);

                    var swap = additive ? new Loading.AdditiveSceneSwap(targetSceneName, oldScenes) : null;
                    var swapPrevPriority = Application.backgroundLoadingPriority;
                    if (swap != null)
                    {
                        // desliga a cena antiga raiz por raiz (≤ 4 ms/frame) com o vídeo rodando — faixa DeactivateOld [0.72..0.78]
                        Loading.FrameTag.Stage = "swap.off";
                        float offStart = Time.realtimeSinceStartup;
                        var off = swap.DeactivateOldRoots(4.0);
                        while (off.MoveNext())
                        {
                            float offFrac = LoadingProgressTracker.EvaluateAsymptoticStageFraction(Time.realtimeSinceStartup - offStart, 0.35f);
                            AdvanceAsyncStage(AsyncSceneLoadingStage.DeactivateOld, offFrac, "Finalizando setor...", speed: 1.6f);
                            _underlay?.Capture();
                            yield return off.Current;
                        }
                        AdvanceAsyncStage(AsyncSceneLoadingStage.DeactivateOld, 1.0f, "Finalizando setor...", speed: 1.6f);
                        swap.Arm(); // sceneLoaded da nova: move objetos criados no Awake para ela e a torna ativa (antes dos Start)
                        // integração da ativação/descarga com fatia de ~4 ms/frame (High = até 50 ms/frame) — o vídeo segue
                        swapPrevPriority = Application.backgroundLoadingPriority;
                        Application.backgroundLoadingPriority = SwapIntegrationPriority;
                    }
                    else
                    {
                        _progress.ReportAsyncStage(AsyncSceneLoadingStage.DeactivateOld, 1.0f);
                    }

                    // Ativação da cena — faixa ActivateScene [0.78..0.85] (estado persistido no tracker, imune a dt de hitch)
                    Loading.FrameTag.Stage = "activate";
                    float activateStart = Time.realtimeSinceStartup;
                    op.allowSceneActivation = true;
                    while (!op.isDone)
                    {
                        float actFrac = LoadingProgressTracker.EvaluateAsymptoticStageFraction(Time.realtimeSinceStartup - activateStart, 0.45f);
                        AdvanceAsyncStage(AsyncSceneLoadingStage.ActivateScene, actFrac, "Finalizando setor...", speed: 1.6f);
                        _underlay?.Capture();
                        yield return null;
                    }
                    AdvanceAsyncStage(AsyncSceneLoadingStage.ActivateScene, 1.0f, "Finalizando setor...", speed: 1.6f);

                    if (swap != null)
                    {
                        swap.EnsureActive();
                        // Descarga da cena antiga — faixa UnloadOld [0.85..0.90]
                        Loading.FrameTag.Stage = "unload";
                        float unloadStart = Time.realtimeSinceStartup;
                        var un = swap.UnloadOld();
                        _underlay?.ForgetOldScene(); // a cena antiga saiu: os Canvas dela não voltam
                        while (un.MoveNext())
                        {
                            float unFrac = LoadingProgressTracker.EvaluateAsymptoticStageFraction(Time.realtimeSinceStartup - unloadStart, 0.35f);
                            AdvanceAsyncStage(AsyncSceneLoadingStage.UnloadOld, unFrac, "Finalizando setor...", speed: 1.6f);
                            _underlay?.Capture();
                            yield return un.Current;
                        }
                        AdvanceAsyncStage(AsyncSceneLoadingStage.UnloadOld, 1.0f, "Finalizando setor...", speed: 1.6f);
                        MenuOpenState.ClearForSceneTransition();
                        LastSwapReport = (LastSwapReport.Length > 0 ? LastSwapReport + " || " : "") + targetSceneName + ": " + swap.Report;
                        Application.backgroundLoadingPriority = swapPrevPriority;
                    }
                    else
                    {
                        _progress.ReportAsyncStage(AsyncSceneLoadingStage.UnloadOld, 1.0f);
                    }
                }

                // Cena nova pode montar conteúdo em vários frames (ex.: Khar-Dûn / Mundo dos Sonhos): faixa WorldReadyGate [0.90..0.97],
                // contígua ao fim de UnloadOld (0.90) — nunca volta para trás mesmo quando LoadingSceneReadyGate.Progress == 0.
                yield return null;
                Loading.FrameTag.Stage = "gate";
                float holdStart = Time.realtimeSinceStartup;
                while (Loading.LoadingSceneReadyGate.IsHeld && Time.realtimeSinceStartup - holdStart < Loading.LoadingSceneReadyGate.MaxHoldSeconds)
                {
                    float gateFrac = LoadingProgressTracker.EvaluateGateStageFraction(
                        Loading.LoadingSceneReadyGate.Progress, Time.realtimeSinceStartup - holdStart, 1.8f);
                    AdvanceAsyncStage(AsyncSceneLoadingStage.WorldReadyGate, gateFrac, "Montando o mundo...", speed: 1.4f);
                    _underlay?.Capture();
                    yield return null;
                }
                AdvanceAsyncStage(AsyncSceneLoadingStage.WorldReadyGate, 1.0f, "Finalizando setor...", speed: 1.6f);

                // Novo mapa já carregou e rodou Awake/Start — restaura underlay sob o overlay opaco em Finalize [0.97..1.00]
                Loading.FrameTag.Stage = "ready";
                if (_underlay != null)
                {
                    _underlay.Capture(); // o que o init criou no último frame
                    LastUnderlayReport = (LastUnderlayReport.Length > 0 ? LastUnderlayReport + " | " : "") + $"{targetSceneName}: câmeras={_underlay.PausedCameras} canvas={_underlay.PausedCanvases}";
                    float restoreStart = Time.realtimeSinceStartup;
                    var back = _underlay.RestoreGradually();
                    while (back.MoveNext())
                    {
                        float restoreFrac = 0.55f * LoadingProgressTracker.EvaluateAsymptoticStageFraction(Time.realtimeSinceStartup - restoreStart, 0.20f);
                        AdvanceAsyncStage(AsyncSceneLoadingStage.Finalize, restoreFrac, "Finalizando setor...", speed: 1.8f);
                        yield return back.Current;
                    }
                    _underlay = null;
                }

                // Desliza suavemente até 100% e só então exibe "Pronto!" antes do fade-out
                yield return GlideToCompleteAndShowReadyRoutine();
                yield return null;
                yield return new WaitForSecondsRealtime(0.28f);

                OnBeforeFadeOut?.Invoke(targetMapId);

                if (_globalGroup != null && _globalCanvas != null)
                {
                    float t = 0f;
                    Loading.FrameTag.Stage = "fade";
                    const float fadeDuration = 0.32f;
                    while (t < fadeDuration)
                    {
                        t += Time.unscaledDeltaTime;
                        _globalGroup.alpha = Mathf.Clamp01(1f - (t / fadeDuration));
                        yield return null;
                    }
                    _globalGroup.alpha = 0f;
                    _globalGroup.blocksRaycasts = false;
                    _globalCanvas.gameObject.SetActive(false);
                }
            }
            finally
            {
                _sleepPrelude?.ForceHideImmediate();
                if (_globalGroup != null)
                {
                    _globalGroup.alpha = 0f;
                    _globalGroup.blocksRaycasts = false;
                }
                if (_globalCanvas != null)
                    _globalCanvas.gameObject.SetActive(false);
                StopBackdrop();
                LoadingPreloadDirector.RestoreDefaultPriority();
                Loading.FrameTag.Stage = "";
                foreach (var cam in _pausedCameras) if (cam != null) cam.enabled = true;
                _pausedCameras.Clear();
                _underlay?.RestoreAll(); _underlay = null;
                _isTransitioning = false;
                if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(PostFadeAssetCleanup());
            }
        }

        // ==========================================================================================================
        // FUNDO EM VÍDEO (TODAS AS TELAS): vídeo MP4 de StreamingAssets/Videos/Loading/ ou nebulosa procedural viva.
        // ==========================================================================================================

        private static VisualElement MakeUitkBackdropLayer(string name)
        {
            var ve = new VisualElement { name = name };
            ve.style.position = Position.Absolute;
            ve.style.left = 0; ve.style.right = 0; ve.style.top = 0; ve.style.bottom = 0;
            ve.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            ve.style.opacity = 0f;
            ve.pickingMode = PickingMode.Ignore;
            return ve;
        }

        private static UnityEngine.UI.RawImage MakeGlobalBackdropLayer(string name, Transform parent)
        {
            var go = CreateStretchUiObject(name, parent);
            var img = go.AddComponent<UnityEngine.UI.RawImage>();
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            var fit = go.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 16f / 9f;
            return img;
        }

        private void StartBackdrop(MapLoadingScreenMetadata meta, string sceneName, bool hasStaticArt)
        {
            _backdropStartedAt = Time.realtimeSinceStartup;
            if (_globalArtImage != null) _globalArtImage.rectTransform.localScale = Vector3.one;
            if (!Application.isPlaying || meta == null) return;
            var backdrop = LoadingVideoBackdrop.Ensure();
            backdrop.Show(meta.MapId, meta.BackgroundResourcePath, sceneName, meta.AccentColor);
            _backdropOn = true;
            _backdropHasArt = hasStaticArt;
            if (_globalNebulaImage != null) _globalNebulaImage.texture = backdrop.NebulaTexture;
            if (_uitkNebula != null && backdrop.NebulaTexture is RenderTexture nrt)
                _uitkNebula.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(nrt));
            SyncBackdropLayers();
        }

        private void StopBackdrop()
        {
            if (!_backdropOn) return;
            _backdropOn = false;
            LoadingVideoBackdrop.Instance?.Hide();
            if (_globalVideoImage != null) { _globalVideoImage.texture = null; _globalVideoImage.color = new Color(1f, 1f, 1f, 0f); }
            if (_globalNebulaImage != null) _globalNebulaImage.color = new Color(1f, 1f, 1f, 0f);
            if (_uitkVideo != null) { _uitkVideo.style.backgroundImage = StyleKeyword.None; _uitkVideo.style.opacity = 0f; }
            if (_uitkNebula != null) _uitkNebula.style.opacity = 0f;
        }

        /// <summary>
        /// Sem vídeo: arte estática atual (se houver) viva com nebulosa em véu (35%) — ou nebulosa cheia.
        /// Com vídeo: o vídeo entra em crossfade por cima de tudo assim que o 1º frame chega.
        /// </summary>
        private void SyncBackdropLayers()
        {
            var b = LoadingVideoBackdrop.Instance;
            if (!_backdropOn || b == null) return;
            float va = b.VideoAlpha;
            float nebulaA = (_backdropHasArt ? 0.35f : 1f) * (1f - va);
            if (_globalNebulaImage != null) _globalNebulaImage.color = new Color(1f, 1f, 1f, nebulaA);
            if (_globalVideoImage != null)
            {
                if (_globalVideoImage.texture != b.VideoTexture) _globalVideoImage.texture = b.VideoTexture;
                _globalVideoImage.color = new Color(1f, 1f, 1f, b.VideoTexture != null ? va : 0f);
            }
            if (_globalArtImage != null && _globalArtImage.enabled)
            {
                // Ken Burns lento na arte estática (fallback vivo até o vídeo chegar)
                float k = 1f + 0.05f * Mathf.Clamp01((Time.realtimeSinceStartup - _backdropStartedAt) / 12f);
                _globalArtImage.rectTransform.localScale = new Vector3(k, k, 1f);
            }
            if (_uitkNebula != null) { _uitkNebula.style.opacity = nebulaA; _uitkNebula.MarkDirtyRepaint(); }
            if (_uitkVideo != null)
            {
                if (b.VideoTexture is RenderTexture vrt)
                {
                    _uitkVideo.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(vrt));
                    _uitkVideo.style.opacity = va;
                    _uitkVideo.MarkDirtyRepaint();
                }
                else _uitkVideo.style.opacity = 0f;
            }
        }

        private void AnimateLoadingLiquidBar()
        {
            float t = Time.unscaledTime;
            if (_globalLiquidMaterial != null && _globalCanvas != null && _globalCanvas.gameObject.activeInHierarchy)
            {
                _globalLiquidMaterial.SetFloat(IdAnimTime, t);
                if (_globalLiquidHostRt != null && _globalLiquidHostRt.rect.width > 1f && _globalLiquidHostRt.rect.height > 1f)
                {
                    float aspect = Mathf.Max(1f, _globalLiquidHostRt.rect.width / _globalLiquidHostRt.rect.height);
                    _globalLiquidMaterial.SetFloat(IdRectAspect, aspect);
                }
            }
            if (_uitkLiquidCanvas != null && _overlay != null && _overlay.style.display == DisplayStyle.Flex)
            {
                _uitkLiquidCanvas.MarkDirtyRepaint();
            }
        }

        private void DrawUitkSandsOfTimeBar(MeshGenerationContext ctx)
        {
            var rect = _uitkLiquidCanvas != null ? _uitkLiquidCanvas.contentRect : Rect.zero;
            if (rect.width <= 2f || rect.height <= 2f || _currentProgress01 <= 0.002f) return;

            var p = ctx.painter2D;
            float fillW = rect.width * Mathf.Clamp01(_currentProgress01);
            float h = rect.height;
            float t = Time.unscaledTime;

            // Degradê contínuo Areia do Tempo: bronze profundo -> âmbar quente -> ouro radiante -> ponta champagne
            const int slices = 32;
            for (int i = 0; i < slices; i++)
            {
                float u0 = i / (float)slices;
                float u1 = (i + 1) / (float)slices;
                float um = (u0 + u1) * 0.5f;

                Color c = um < 0.50f
                    ? Color.Lerp(SandDeep, SandMid, Mathf.SmoothStep(0f, 1f, um / 0.50f))
                    : (um < 0.85f
                        ? Color.Lerp(SandMid, SandBright, Mathf.SmoothStep(0f, 1f, (um - 0.50f) / 0.35f))
                        : Color.Lerp(SandBright, SandTip, Mathf.Pow((um - 0.85f) / 0.15f, 1.2f)));

                // Estratos suaves de areia fluindo da esquerda para a direita (shimmer estilo Tailwind)
                float strata = 0.5f + 0.5f * Mathf.Sin(um * 12f - t * 3.1f);
                c = Color.Lerp(c, SandTip, strata * (0.07f + 0.15f * um));

                p.fillColor = c;
                p.BeginPath();
                p.MoveTo(new Vector2(u0 * fillW, 0f));
                p.LineTo(new Vector2(u1 * fillW + 0.6f, 0f));
                p.LineTo(new Vector2(u1 * fillW + 0.6f, h));
                p.LineTo(new Vector2(u0 * fillW, h));
                p.ClosePath();
                p.Fill();
            }

            // Faixa especular de vidro limpa no topo (acabamento glassmorphic Tailwind)
            p.fillColor = new Color(1.00f, 0.96f, 0.84f, 0.22f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, h * 0.08f));
            p.LineTo(new Vector2(fillW, h * 0.08f));
            p.LineTo(new Vector2(fillW, h * 0.28f));
            p.LineTo(new Vector2(0f, h * 0.28f));
            p.ClosePath();
            p.Fill();

            // Grãos dourados de Areia do Tempo fluindo em paralaxe dentro do cristal
            const int grainCount = 42;
            for (int s = 0; s < grainCount; s++)
            {
                float seed = s * 19.73f + 2.9f;
                float speed = 0.14f + (s % 5) * 0.055f;
                float ux = Mathf.Repeat(((s * 0.6180339f) + t * speed), 1f);
                float sx = ux * fillW;
                float baseY = (0.12f + 0.76f * Mathf.Abs(Mathf.Sin(seed))) * h;
                float sy = baseY + Mathf.Sin(t * 2.0f + seed) * (h * 0.08f);
                float twinkle = 0.38f + 0.62f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * (2.6f + (s % 4)) + seed), 2f);
                float radius = (s % 4 == 0 ? 1.9f : 1.15f) * (0.75f + 0.40f * ux);
                float alpha = twinkle * (0.36f + 0.56f * ux);

                p.fillColor = Color.Lerp(SandBright, Color.white, ux * 0.55f) * new Color(1f, 1f, 1f, alpha);
                p.BeginPath();
                p.Arc(new Vector2(sx, sy), radius, 0f, 360f);
                p.Fill();
            }

            // Talude diagonal luminoso + aura dourada na frente da Areia do Tempo
            float slope = Mathf.Min(10f, h * 0.24f);
            float glowW = Mathf.Min(30f, fillW * 0.32f);
            p.fillColor = new Color(1.00f, 0.90f, 0.56f, 0.36f);
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Max(0f, fillW - glowW), 0f));
            p.LineTo(new Vector2(Mathf.Max(0f, fillW - slope * 0.5f), 0f));
            p.LineTo(new Vector2(Mathf.Min(rect.width, fillW + slope * 0.5f), h));
            p.LineTo(new Vector2(Mathf.Max(0f, fillW - glowW), h));
            p.ClosePath();
            p.Fill();

            p.fillColor = new Color(1.00f, 0.98f, 0.88f, 0.88f);
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Max(0f, fillW - slope * 0.5f - 2.5f), 0f));
            p.LineTo(new Vector2(Mathf.Max(0f, fillW - slope * 0.5f + 1.2f), 0f));
            p.LineTo(new Vector2(Mathf.Min(rect.width, fillW + slope * 0.5f + 1.2f), h));
            p.LineTo(new Vector2(Mathf.Min(rect.width, fillW + slope * 0.5f - 2.5f), h));
            p.ClosePath();
            p.Fill();
        }

        private void LateUpdate()
        {
            if (_backdropOn) SyncBackdropLayers();
            if (_isTransitioning || OverlayVisible || (_overlay != null && _overlay.style.display == DisplayStyle.Flex))
                AnimateLoadingLiquidBar();
        }
    }
}
