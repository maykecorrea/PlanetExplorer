using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using UnityEngine;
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

        private UIThemeAndPanelManager _ui;
        private PartyAssetPreloader _preloader;

        private VisualElement _overlay;
        private VisualElement _artBackground;
        private Label _chapterLabel;
        private Label _titleLabel;
        private Label _loreLabel;
        private Label _stageLabel;
        private VisualElement _barFill;
        private Label _pctLabel;
        private bool _isTransitioning;

        public bool IsTransitioning => _isTransitioning;
        public string LastLoadedMapId { get; private set; }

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
            Register("planet_khardun", "CAPÍTULO I · PLANETA", "KHAR-DÛN — TERRA DE VALERIUS KORR",
                "\"Força verdadeira não é gritar mais alto — é dominar o próprio ego no meio do caos.\" — Valerius Korr",
                "Textures/UI/Loading/loading_khardun_surface", new Color(0.95f, 0.65f, 0.25f));
            Register("chapter01_khardun_cavern", "CAPÍTULO I · MAPA 2", "KHAR-DÛN — CAVERNA DOS 4 PILARES",
                "Observe os símbolos gravados no chão (Direita → Esquerda) antes de girar os 4 Pilares de Luz — errar desperta os Monstros de Pedra.",
                "Textures/UI/Loading/loading_khardun_cavern", new Color(0.32f, 0.90f, 1.0f));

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
            Register("planet_eclipse", "CAPÍTULO VIII", "SANTUÁRIO DO ECLIPSE",
                "Luz e Sombra caminham juntas: Selene e Noxian harmonizam os Cristais da Polaridade.",
                "Textures/UI/Loading/loading_santuario_eclipse", new Color(0.95f, 0.78f, 0.30f));

            Register("planet_mar_nevoa_omega", "CAPÍTULO IX", "MAR DE NÉVOA ÔMEGA",
                "Darian Locke conhece cada corrente estelar para romper o bloqueio rumo ao coração de ANU.",
                "Textures/UI/Loading/loading_mar_nevoa_omega", new Color(0.30f, 0.65f, 1.0f));
            Register("planet_coracao_anu", "CAPÍTULO X · CLÍMAX", "CORAÇÃO ESTILHAÇADO DE ANU",
                "Todos os 7 Cristais do Destino e os 9 Heróis Lendários convergem diante do Arquiteto Malakor.",
                "Textures/UI/Loading/loading_coracao_anu", new Color(1.0f, 0.90f, 0.55f));
            Register("planet_anu_core", "CAPÍTULO X · CLÍMAX", "CORAÇÃO ESTILHAÇADO DE ANU",
                "Todos os 7 Cristais do Destino e os 9 Heróis Lendários convergem diante do Arquiteto Malakor.",
                "Textures/UI/Loading/loading_coracao_anu", new Color(1.0f, 0.90f, 0.55f));

            Register("cosmic_universe_map", "NAVEGAÇÃO ESTELAR", "MAPA CÓSMICO EM 4 CAMADAS",
                "Alterne entre Sistema Solar, Galáxias, Nebulosas e Universo — respeite o nível mínimo de cada planeta.",
                "Textures/UI/Loading/loading_cosmic_map", new Color(0.42f, 0.76f, 1.0f));
            Register("mothership_hub", "NAVE-MÃE · HUB DE COMANDO", "NAVE-MÃE DE ANU — CONVÉSES 1 A 3",
                "Coordene sua esquadra, forje equipamentos no Hangar, abra o Mapa Estelar e decole para conquistar novos planetas.",
                "Textures/UI/Loading/loading_cosmic_map", new Color(0.32f, 0.88f, 1.0f));
            Register("arena_whitebox_combat", "SIMULAÇÃO TÁTICA", "ARENA LIVRE 360° — TESTE DE COMBATE",
                "Use terreno alto (+40% dano), ataques pelas costas (+45%) e Critical Knockback para derrubar inimigos de platôs.",
                "Textures/UI/Loading/loading_arena_combat", new Color(0.96f, 0.82f, 0.32f));
            Register("prologue_anu_citadel", "PRÓLOGO", "CIDADELA DOURADA DE ANU",
                "O meteoro cristalino rasgou os céus de ANU. Empunhe a Espada do Destino e o Anel Dimensional.",
                "Textures/UI/Loading/loading_prologue_anu", new Color(1.0f, 0.86f, 0.38f));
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
            _overlay.style.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f);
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

            // Véu cinematográfico sutil sobre a imagem para contraste global
            var globalScrim = new VisualElement { name = "LoadingGlobalScrim" };
            globalScrim.style.position = Position.Absolute;
            globalScrim.style.left = 0; globalScrim.style.right = 0;
            globalScrim.style.top = 0; globalScrim.style.bottom = 0;
            globalScrim.style.backgroundColor = new Color(0.01f, 0.02f, 0.05f, 0.24f);
            globalScrim.pickingMode = PickingMode.Ignore;
            _overlay.Add(globalScrim);

            // 2. FAIXA SUPERIOR COM SOMBRA PROFUNDA ATRÁS DOS TEXTOS (Máxima visibilidade!)
            var topShadowWrap = new VisualElement { name = "LoadingTopTextShadowWrap" };
            topShadowWrap.style.flexDirection = FlexDirection.Column;
            topShadowWrap.style.alignItems = Align.Stretch;

            var topTextBox = new VisualElement { name = "LoadingTopTextBox" };
            topTextBox.style.backgroundColor = new Color(0.02f, 0.04f, 0.09f, 0.86f);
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
            shadowFade1.style.backgroundColor = new Color(0.02f, 0.04f, 0.09f, 0.46f);
            var shadowFade2 = new VisualElement();
            shadowFade2.style.height = 20;
            shadowFade2.style.backgroundColor = new Color(0.02f, 0.04f, 0.09f, 0.18f);
            topShadowWrap.Add(shadowFade1);
            topShadowWrap.Add(shadowFade2);

            // 3. FAIXA INFERIOR COMPACTA DA BARRA DE PROGRESSO (deixa todo o centro da arte 100% livre!)
            var bottomWrap = new VisualElement { name = "LoadingBottomProgressWrap" };
            bottomWrap.style.flexDirection = FlexDirection.Column;

            var bottomFade = new VisualElement();
            bottomFade.style.height = 24;
            bottomFade.style.backgroundColor = new Color(0.02f, 0.04f, 0.09f, 0.38f);
            bottomWrap.Add(bottomFade);

            var bottomTray = new VisualElement();
            bottomTray.style.backgroundColor = new Color(0.02f, 0.04f, 0.09f, 0.88f);
            bottomTray.style.paddingLeft = 56;
            bottomTray.style.paddingRight = 56;
            bottomTray.style.paddingTop = 16;
            bottomTray.style.paddingBottom = 24;
            bottomTray.style.borderTopWidth = 1.5f;
            bottomTray.style.borderTopColor = new Color(0.32f, 0.84f, 1.00f, 0.55f);

            var barTrack = new VisualElement();
            barTrack.style.height = 12;
            barTrack.style.backgroundColor = new Color(0.06f, 0.10f, 0.20f, 0.98f);
            barTrack.style.borderTopLeftRadius = 6; barTrack.style.borderTopRightRadius = 6;
            barTrack.style.borderBottomLeftRadius = 6; barTrack.style.borderBottomRightRadius = 6;
            barTrack.style.borderTopWidth = 1; barTrack.style.borderBottomWidth = 1;
            barTrack.style.borderLeftWidth = 1; barTrack.style.borderRightWidth = 1;
            barTrack.style.borderTopColor = new Color(0.95f, 0.82f, 0.40f, 0.45f);
            barTrack.style.borderBottomColor = new Color(0.95f, 0.82f, 0.40f, 0.45f);
            barTrack.style.borderLeftColor = new Color(0.95f, 0.82f, 0.40f, 0.45f);
            barTrack.style.borderRightColor = new Color(0.95f, 0.82f, 0.40f, 0.45f);
            barTrack.style.overflow = Overflow.Hidden;

            _barFill = new VisualElement();
            _barFill.style.height = Length.Percent(100);
            _barFill.style.width = Length.Percent(0);
            _barFill.style.backgroundColor = new Color(0.25f, 0.88f, 1.0f);
            barTrack.Add(_barFill);

            var statusRow = new VisualElement();
            statusRow.style.flexDirection = FlexDirection.Row;
            statusRow.style.justifyContent = Justify.SpaceBetween;
            statusRow.style.marginTop = 8;

            _stageLabel = new Label("Preparando transição...");
            _stageLabel.style.fontSize = 13;
            _stageLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stageLabel.style.color = new Color(0.86f, 0.93f, 1.00f);
            _stageLabel.style.textShadow = crispShadow;

            _pctLabel = new Label("0%");
            _pctLabel.style.fontSize = 14;
            _pctLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _pctLabel.style.color = new Color(1.0f, 0.88f, 0.42f);
            _pctLabel.style.textShadow = crispShadow;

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
            var meta = GetMetadataForMap(targetMapId);

            if (_overlay != null)
            {
                _overlay.BringToFront();
                _overlay.style.display = DisplayStyle.Flex;
                _overlay.style.opacity = 1f;

                _chapterLabel.text = LocalizationCatalog.TranslateText(meta.ChapterTag, GameSettingsManager.CurrentLanguage);
                _chapterLabel.style.color = meta.AccentColor;
                _titleLabel.text = LocalizationCatalog.TranslateText(meta.Title, GameSettingsManager.CurrentLanguage);
                _loreLabel.text = LocalizationCatalog.TranslateText(meta.LoreOrTip, GameSettingsManager.CurrentLanguage);
                _barFill.style.backgroundColor = meta.AccentColor;

                // Carrega a arte 16:9 exclusiva deste mapa (ou fallback temático)
                Texture2D bg = Resources.Load<Texture2D>(meta.BackgroundResourcePath)
                    ?? Resources.Load<Texture2D>("Textures/UI/panels/bg_starmap_trade");
                if (bg != null)
                {
                    _artBackground.style.backgroundImage = new StyleBackground(bg);
                    _artBackground.style.opacity = 1f;
                }
                else
                {
                    _artBackground.style.backgroundImage = StyleKeyword.None;
                    _artBackground.style.backgroundColor = new Color(meta.AccentColor.r * 0.12f, meta.AccentColor.g * 0.14f, meta.AccentColor.b * 0.22f, 1f);
                }
            }

            UpdateProgress(0.05f, $"Entrando em {meta.Title}...");
            yield return null;

            // Pré-carrega APENAS a Party ativa (1–5 heróis) + mapa destino e descarrega o resto!
            if (_preloader != null)
            {
                yield return _preloader.PreloadPartyAndMapAsync(session, targetMapId, UpdateProgress);
            }
            else
            {
                UpdateProgress(0.75f, "Carregando setor...");
                yield return null;
            }

            // Troca de fato o cenário/mapa com a tela de loading cobrindo o rebuild (zero flicker!)
            UpdateProgress(0.96f, "Construindo cenário e posicionando Party...");
            onReadyToSwitchScene?.Invoke();
            yield return null;

            UpdateProgress(1.0f, "Pronto!");
            // Mantém brevemente (1.05s) para o jogador ler a dica/lore e admirar a arte exclusiva antes do fade-out suave
            yield return new WaitForSecondsRealtime(1.05f);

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

            _isTransitioning = false;
        }

        private void UpdateProgress(float normalized01, string message)
        {
            float clamped = Mathf.Clamp01(normalized01);
            if (_barFill != null) _barFill.style.width = Length.Percent(clamped * 100f);
            if (_pctLabel != null) _pctLabel.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
            if (_stageLabel != null && !string.IsNullOrEmpty(message))
                _stageLabel.text = LocalizationCatalog.TranslateText(message, GameSettingsManager.CurrentLanguage);
        }
    }
}
