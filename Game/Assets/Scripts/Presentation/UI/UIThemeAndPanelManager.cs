using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Presentation.UI
{
    public enum ExclusivePanelId
    {
        None = 0,
        Login = 1,
        MainMenu = 2,
        PartyAndTrusts = 3,
        ClassesAndDeities = 4,
        EquipmentAndGearSwap = 5,
        InventoryAndCraft = 6,
        FFXICombatHUD = 7,
        CombatAdmin = 8,
        BaseFarmMine = 9,
        HangarFleet = 10,
        StarMapTrade = 11,
        StoryDialogue = 12,
        PvPArena = 13,
        Settings = 14,
        SplitCharacterModal = 15,
        BestiaryCodex = 16,
        DwarfMerchantAndBlacksmith = 17,
        HeroCreation = 18,
        PrologueIntro = 19,
        TreasureChestLootModal = 20,
        Journal = 21,
        LanguageSelection = 22,
        MountShowcase = 23,
        GlobalMarket = 24
    }

    /// <summary>
    /// Gerenciador leve de UI Toolkit (USS/CSS nativo do Unity 6):
    /// - Aplica automaticamente as 6 artes-base 2D (bordas 9-slice + fundos clean) de Resources/Textures/UI/Panels/
    /// - Garante abertura exclusiva de painéis (zero sobreposição de modais)
    /// - Funciona 100% em WebGL e EditMode com fallback CSS elegante caso a arte ainda não tenha sido importada.
    /// </summary>
    public sealed class UIThemeAndPanelManager : MonoBehaviour
    {
        public const string PanelsTexturesPath = "Textures/UI/Panels/";
        private static readonly string[] UiSearchFolders =
        {
            "Textures/UI/Login/",
            "Textures/UI/Panels/",
            "Textures/UI/Portraits/",
            "Textures/UI/Portraits/Characters/",
            "Textures/UI/Deities/",
            "Textures/UI/Items/",
            "Textures/UI/StatusEffects/",
            "Textures/UI/Bestiary/",
            "Textures/UI/Loading/"
        };

        // Mapa de aliases em memória (0 bytes de duplicata em disco!) para resolver qualquer ID de personagem,
        // classe, divindade Lv.100, status effect ou item diretamente para seu único arquivo canônico otimizado:
        private static readonly Dictionary<string, string> UiAssetAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Protagonistas, Rei & Antagonista
                { "portrait_01_prince_of_anu", "char_portrait_bb900844" },
                { "portrait_03_first_elder_king_anu", "char_portrait_1e104ff0" },
                { "kael", "char_portrait_bb900844" },
                { "rei_anu", "char_portrait_1e104ff0" },
                { "portrait_02_princess_of_anu", "char_portrait_e2557c69" },
                { "portrait_02_princess_of_anu_serious", "char_portrait_e2557c69" },
                { "portrait_02_princess_of_anu_smiling", "char_portrait_e2557c69" },
                { "aelira", "char_portrait_e2557c69" },
                { "aelira_serious", "char_portrait_e2557c69" },
                { "aelira_smiling", "char_portrait_e2557c69" },
                { "portrait_14_arquiteto_malakor", "char_portrait_7127419f" },
                { "arquiteto_malakor", "char_portrait_7127419f" },
                { "malakor", "char_portrait_7127419f" },

                // 10 Heróis Lendários
                { "portrait_04_angelica_solis", "char_portrait_8f9d1436" },
                { "angelica_solis", "char_portrait_8f9d1436" },
                { "leg_paladina_solar", "paladina_solar" },
                { "portrait_05_valerius_korr", "char_portrait_18b24b36" },
                { "valerius_korr", "char_portrait_18b24b36" },
                { "leg_valerius_korr", "char_portrait_18b24b36" },
                { "portrait_06_dante_ferros", "char_portrait_953ddc38" },
                { "engenheiro_balistico", "cronomante_estelar" },
                { "dante_ferros", "char_portrait_953ddc38" },
                { "leg_dante_ferros", "char_portrait_953ddc38" },
                { "engenheiro_balistico_lv100", "cronomante_estelar_lv100" },
                { "portrait_07_rhea_voss", "char_portrait_49147482" },
                { "rhea_voss", "char_portrait_49147482" },
                { "leg_rhea_voss", "char_portrait_49147482" },
                { "portrait_08_lucien_vey", "char_portrait_a141f97e" },
                { "inquisidor_psionico", "cavaleiro_vazio" },
                { "lucien_vey", "char_portrait_a141f97e" },
                { "leg_lucien_vey", "char_portrait_a141f97e" },
                { "inquisidor_psionico_lv100", "cavaleiro_vazio_lv100" },
                { "portrait_09_nyra_astria", "char_portrait_a26a8dc9" },
                { "nyra_astria", "char_portrait_a26a8dc9" },
                { "leg_nyra_astria", "char_portrait_a26a8dc9" },
                { "portrait_10_kieran_ashvale", "char_portrait_57d3329a" },
                { "kieran_ashvale", "char_portrait_57d3329a" },
                { "leg_kieran_ashvale", "char_portrait_57d3329a" },
                { "portrait_11_selene_vaelor", "char_portrait_0ee45017" },
                { "selene_vaelor", "char_portrait_0ee45017" },
                { "leg_selene_vaelor", "char_portrait_0ee45017" },
                { "selene_vaelor_lv100", "gemeos_anomalia_lv100" },
                { "portrait_12_noxian_vaelor", "char_portrait_9523c0b2" },
                { "leg_noxian_vaelor", "char_portrait_9523c0b2" },
                { "portrait_13_darian_locke", "char_portrait_5b9c9047" },
                { "darian_locke", "char_portrait_5b9c9047" },
                { "leg_darian_locke", "char_portrait_5b9c9047" },

                // 22 Supremas Divindades (deity_XX -> <class>_lv100)
                { "deity_00_sucateiro", "sucateiro_lv100" },
                { "deity_01_bio_alquimista", "bio_alquimista_lv100" },
                { "deity_02_luminar", "luminar_lv100" },
                { "deity_03_terraformador", "terraformador_lv100" },
                { "deity_04_vanguarda", "vanguarda_lv100" },
                { "deity_05_emissario", "emissario_lv100" },
                { "deity_06_sintetizador", "sintetizador_lv100" },
                { "deity_07_lancador_orbital", "lancador_orbital_lv100" },
                { "deity_08_cibermonge", "cibermonge_lv100" },
                { "deity_09_psionico", "psionico_lv100" },
                { "deity_10_cronomante_estelar", "cronomante_estelar_lv100" },
                { "deity_11_ronin_cristal", "ronin_cristal_lv100" },
                { "deity_12_saqueador", "saqueador_lv100" },
                { "deity_13_cavaleiro_vazio", "cavaleiro_vazio_lv100" },
                { "deity_14_oraculo_quantico", "oraculo_quantico_lv100" },
                { "deity_15_arcanista_plasma", "arcanista_plasma_lv100" },
                { "deity_16_atirador_fotons", "atirador_fotons_lv100" },
                { "deity_17_tecela_neon", "tecela_neon_lv100" },
                { "deity_18_espectro_fase", "espectro_fase_lv100" },
                { "deity_19_invocador_cosmico", "invocador_cosmico_lv100" },
                { "deity_20_holografico", "holografico_lv100" },
                { "deity_21_nucleo_primordial", "nucleo_primordial_lv100" },

                // Status Effects (nome curto -> fx_<id>, ícones oficiais de StatusEffectIconCatalog)
                { "protect", "fx_protect" },
                { "shell", "fx_shell" },
                { "haste", "fx_haste" },
                { "regen", "fx_regen" },
                { "reraise", "fx_reraise" },
                { "reflect", "fx_reflect" },
                { "float", "fx_float" },
                { "invisible", "fx_invisible" },
                { "faith_up", "fx_faith" },
                { "faithup", "fx_faith" },
                { "poison", "fx_poison" },
                { "blind", "fx_blind" },
                { "silence", "fx_silence" },
                { "slow", "fx_slow" },
                { "stop", "fx_stop" },
                { "immobilize", "fx_immobilize" },
                { "disable", "fx_disable" },
                { "sleep", "fx_sleep" },
                { "petrify", "fx_petrify" },
                { "confuse", "fx_confuse" },
                { "berserk", "fx_berserk" },
                { "charm", "fx_charm" },
                { "doom", "fx_doom" },
                { "toad", "fx_toad" },
                { "undead", "fx_undead" },
                { "atheist", "fx_atheist" },
                { "burn", "fx_burn" },
                { "stun", "fx_stun" },
                { "shield", "fx_shield" },
                { "pressagio", "fx_pressagio" },

                // Itens, Mochilas & Relíquias (Grupo A & B -> ItemCatalog IDs)
                { "backpack_tier1_explorer", "eq_backpack_t1" },
                { "backpack_tier2_expedition", "eq_backpack_t2" },
                { "backpack_tier3_dimensional", "eq_backpack_t3" },
                { "eq_ring_dimensional", "relic_dimensional_ring" },
                { "potion_heal_minor", "pot_heal" },
                { "potion_heal_major", "pot_heal_high" },
                { "potion_mana_tonic", "pot_mana_rare" },
                { "potion_stamina_boost", "pot_ct" },
                { "meal_cosmic_feast", "food_special_tupa_feast" },
                { "meal_royal_ambrosia", "food_special_aether_ambrosia" },
                { "meal_wheat_bread", "food_hp_pie" },
                { "meal_cheese_fondue", "food_def_fondue" },
                { "meal_egg_omelet", "food_crit_omelet" },
                { "meal_pepper_skewer", "food_spd_pepper" },
                { "meal_berry_soup", "food_int_elixir_soup" },
                { "meal_turnip_steak", "food_atk_steak" },
                { "meal_ration_pack", "food_special_titan_ration" },
                { "meal_herb_tea", "food_mp_tea" },
                { "crop_lunar_wheat", "crop_moonwheat" },
                { "crop_crystal_berry", "crop_crystalberry" },
                { "crop_star_turnip", "crop_turnip" },
                { "crop_solar_pepper", "crop_solarpepper" },
                { "prod_bio_milk", "prod_milk" },
                { "prod_crystal_egg", "prod_egg" },
                { "prod_star_wool", "prod_wool" }
            };

        private UIDocument _uiDocument;
        private VisualElement _root;
        private StyleSheet _designSystemStyle;
        private StyleSheet _commonStyle;

        private readonly Dictionary<ExclusivePanelId, VisualElement> _panels = new Dictionary<ExclusivePanelId, VisualElement>();
        private readonly Dictionary<ExclusivePanelId, Action> _lazyPanelBuilders = new Dictionary<ExclusivePanelId, Action>();
        private readonly Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>();

        private ExclusivePanelId _activePanel = ExclusivePanelId.None;
        public ExclusivePanelId ActivePanel
        {
            get => _activePanel;
            private set
            {
                _activePanel = value;
                MenuOpenState.ReportExclusivePanel(this, value); // estado central: HUD (rádio…) some com menu aberto
            }
        }

        private void OnEnable()
        {
            if (_activePanel != ExclusivePanelId.None)
                MenuOpenState.ReportExclusivePanel(this, _activePanel);
        }

        private void OnDisable() => MenuOpenState.ReleaseExclusivePanel(this);
        private void OnDestroy() => MenuOpenState.ReleaseExclusivePanel(this);
        public VisualElement Root => _root;

        /// <summary>
        /// Estado LÓGICO do painel: true de OpenExclusive até o instante em que o fechamento começa (a animação de saída não conta).
        /// Use no lugar de ler style.display == Flex (que só vira None 0,14 s depois).
        /// </summary>
        public bool IsPanelOpen(ExclusivePanelId id) => id != ExclusivePanelId.None && ActivePanel == id;

        /// <summary>
        /// Na tela: aberto OU ainda na animação de saída (0,14 s). Use para liberar input de jogo/câmera só depois que o painel sumiu;
        /// para tudo o mais (estado, hotkeys, refresh) use <see cref="IsPanelOpen"/>.
        /// </summary>
        public bool IsPanelVisibleOrClosing(ExclusivePanelId id)
        {
            return _panels.TryGetValue(id, out var el) && PanelTransitionAnimator.IsVisibleOrClosing(el);
        }
        public bool IsBlockingFrontendScreenOpen =>
            ActivePanel == ExclusivePanelId.LanguageSelection ||
            ActivePanel == ExclusivePanelId.Login ||
            ActivePanel == ExclusivePanelId.MainMenu ||
            ActivePanel == ExclusivePanelId.HeroCreation ||
            ActivePanel == ExclusivePanelId.PrologueIntro ||
            ActivePanel == ExclusivePanelId.MountShowcase;

        public void EnsureInitialized()
        {
            if (_root != null) return;

            _uiDocument = GetComponent<UIDocument>();
            if (_uiDocument == null)
                _uiDocument = gameObject.AddComponent<UIDocument>();

            if (_uiDocument.panelSettings == null)
            {
                var ps = ScriptableObject.CreateInstance<PanelSettings>();
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null)
                    ps.themeStyleSheet = defaultTheme;
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                ps.sortingOrder = 200;
                _uiDocument.panelSettings = ps;
            }

            _root = _uiDocument.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.AddToClassList("pd-root");
            // Elementos visíveis e clicáveis desta UI bloqueiam clique no mundo (a raiz cheia de tela, não).
            PlanetDiscover.Presentation.Input.UIInputBlocker.RegisterPanelRoot(_root);
            if (PerformanceProfile.IsLowSpec) _root.AddToClassList("pd-lowspec"); // USS: botões sem transição/brilho
            GameCursorTheme.ApplyHardwareCursor(); // cursor de espada no SO (no-op até a arte icon_cursor_sword existir)
            // CRÍTICO Unity 6 UI Toolkit: o rootVisualElement NÃO pode ficar com height:auto nem position:absolute solto;
            // usar Position.Relative + flexGrow:1 + sync automático com panel.visualTree.layout garante 100% fullscreen
            // em qualquer resolução (720p, 1080p, 1440p, 4K) sem jamais cortar o fundo!
            _root.style.position = Position.Relative;
            _root.style.flexGrow = 1;
            _root.style.flexShrink = 0;
            _root.style.width = Length.Percent(100);
            _root.style.height = Length.Percent(100);

            _root.RegisterCallback<AttachToPanelEvent>(evt =>
            {
                if (evt.destinationPanel?.visualTree != null)
                {
                    var vt = evt.destinationPanel.visualTree;
                    vt.RegisterCallback<GeometryChangedEvent>(_ => SyncRootToViewport(vt));
                    SyncRootToViewport(vt);
                }
            });

            // Carrega PRIMEIRO o CommonPanels.uss (base estrutural legada) e POR ÚLTIMO o PlanetDiscoverDesignSystem.uss
            // para que a paleta oficial harmonizada AAA e as transições Tailwind sempre prevaleçam na cascata CSS!
            _commonStyle = Resources.Load<StyleSheet>("UI/CommonPanels");
            if (_commonStyle != null && !_root.styleSheets.Contains(_commonStyle))
                _root.styleSheets.Add(_commonStyle);

            _designSystemStyle = Resources.Load<StyleSheet>("UI/PlanetDiscoverDesignSystem");
            if (_designSystemStyle != null && !_root.styleSheets.Contains(_designSystemStyle))
                _root.styleSheets.Add(_designSystemStyle);

            // Tema cósmico por último (tokens, vidro, neon, energia): Game/Docs/UI_STYLE_PLAN.md.
            var cosmic = Resources.Load<StyleSheet>(CosmicTheme.UssResource);
            if (cosmic != null && !_root.styleSheets.Contains(cosmic))
                _root.styleSheets.Add(cosmic);
        }

        private void SyncRootToViewport(VisualElement visualTree)
        {
            if (_root == null || visualTree == null) return;
            float w = visualTree.layout.width;
            float h = visualTree.layout.height;
            if (w > 10f && h > 10f)
            {
                _root.style.minWidth = w;
                _root.style.minHeight = h;
                _root.style.width = w;
                _root.style.height = h;
            }
        }

        private void LateUpdate()
        {
            if (_root != null && _root.panel?.visualTree != null)
            {
                var vt = _root.panel.visualTree;
                if (vt.layout.width > 10f && vt.layout.height > 10f &&
                    (Mathf.Abs(_root.layout.width - vt.layout.width) > 1f ||
                     Mathf.Abs(_root.layout.height - vt.layout.height) > 1f))
                {
                    SyncRootToViewport(vt);
                }
            }
        }

        public Texture2D LoadPanelArt(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return null;
            bool heroDependent = CharacterPortraitCatalog.IsHeroDependentKey(assetName);
            if (!heroDependent && _textureCache.TryGetValue(assetName, out var cached) && cached != null) return cached;

            // Retratos de personagem (incluindo a escolha salva do jogador) antes dos aliases de classe.
            string resolvedCharacter = CharacterPortraitCatalog.ResolveAssetName(assetName);
            string lookup = resolvedCharacter;
            if (UiAssetAliases.TryGetValue(lookup, out var canonicalFromResolved))
                lookup = canonicalFromResolved;
            else if (UiAssetAliases.TryGetValue(assetName, out var canonical) && string.Equals(resolvedCharacter, assetName, System.StringComparison.OrdinalIgnoreCase))
                lookup = canonical;

            Texture2D tex = null;
            if (lookup.Contains("/"))
            {
                tex = Resources.Load<Texture2D>(lookup);
            }
            for (int i = 0; i < UiSearchFolders.Length && tex == null; i++)
            {
                tex = Resources.Load<Texture2D>(UiSearchFolders[i] + lookup);
            }
            if (!heroDependent)
                _textureCache[assetName] = tex;
            return tex;
        }

        /// <summary>
        /// Aplica arte 2D opcional (borda 9-slice ou fundo clean) em qualquer VisualElement.
        /// Se a imagem ainda não existir em Resources/Textures/UI/Panels/, mantém o estilo CSS limpo!
        /// </summary>
        public void ApplyArtIfPresent(VisualElement el, string assetName)
        {
            if (el == null) return;
            var tex = LoadPanelArt(assetName);
            if (tex != null)
            {
                el.style.backgroundImage = new StyleBackground(tex);
                el.AddToClassList("pd-has-art-bg");
                if (el is Button)
                {
                    el.RemoveFromClassList("pd-btn-gold");
                    el.RemoveFromClassList("pd-btn-ghost");
                    el.RemoveFromClassList("pd-btn-primary");
                    el.RemoveFromClassList("pd-btn-secondary");
                    el.RemoveFromClassList("pd-btn-sapphire");
                    el.RemoveFromClassList("pd-btn-neutral");
                    el.RemoveFromClassList("pd-btn-danger");
                    el.style.backgroundColor = Color.clear;
                    PDDesignSystem.SetUniformBorder(el, 0f, Color.clear);
                    PDDesignSystem.SetUniformRadius(el, 0f);
                }
            }
        }

        public void RegisterPanel(ExclusivePanelId id, VisualElement panelElement)
        {
            EnsureInitialized();
            if (panelElement == null) return;
            _lazyPanelBuilders.Remove(id);
            // Harmoniza automaticamente contraste, inputs e botões em TODOS os modais registrados
            PDDesignSystem.HarmonizePanelTree(panelElement);
            _panels[id] = panelElement;
            CosmicThemeApplier.ApplyToPanel(id, panelElement);
            if (panelElement.parent != _root)
                _root.Add(panelElement);
            PanelTransitionAnimator.ForceHidden(panelElement); // display None + estado lógico Hidden
        }

        public void RegisterLazyPanel(ExclusivePanelId id, Action ensureBuilt)
        {
            if (ensureBuilt == null)
                _lazyPanelBuilders.Remove(id);
            else
                _lazyPanelBuilders[id] = ensureBuilt;
        }

        public bool HasPanel(ExclusivePanelId id) => _panels.ContainsKey(id);

        public void OpenExclusive(ExclusivePanelId id)
        {
            EnsureInitialized();
            if (!_panels.ContainsKey(id) && _lazyPanelBuilders.TryGetValue(id, out var lazyBuilder))
            {
                _lazyPanelBuilders.Remove(id);
                lazyBuilder?.Invoke();
            }
            foreach (var kv in _panels)
            {
                bool show = kv.Key == id;
                if (show)
                {
                    PanelTransitionAnimator.Show(kv.Value); // display Flex + fade/zoom de abertura (instantâneo no modo leve); reabrir no meio do fechamento volta suave
                    kv.Value.BringToFront();
                    var activePanelEl = kv.Value;
                    var activeId = kv.Key;
                    PDDesignSystem.HarmonizePanelTree(activePanelEl);
                    RuntimeEnglishTextTranslator.ApplyToVisualTree(activePanelEl, GameSettingsManager.CurrentLanguage);
                    activePanelEl.schedule.Execute(() =>
                    {
                        PDDesignSystem.HarmonizePanelTree(activePanelEl);
                        CosmicThemeApplier.ApplyToPanel(activeId, activePanelEl);
                        RuntimeEnglishTextTranslator.ApplyToVisualTree(activePanelEl, GameSettingsManager.CurrentLanguage);
                    });
                }
                else
                {
                    // Troca direta de painel: o anterior some na hora (sem cross-fade entre telas cheias)
                    PanelTransitionAnimator.Hide(kv.Value, animate: false);
                }
            }
            ActivePanel = _panels.ContainsKey(id) ? id : ExclusivePanelId.None;
            PerformanceProfile.SetMenuCapActive(IsMenuFrontendPanel(ActivePanel));
            SyncClickCursor();
            if (ActivePanel != ExclusivePanelId.SplitCharacterModal)
                HudSafeArea.SetRightInset(0f);
        }

        /// <summary>Telas de frontend (sem gameplay atrás): têm teto de fps para não gastar CPU/GPU à toa.</summary>
        public static bool IsMenuFrontendPanel(ExclusivePanelId id)
        {
            return id == ExclusivePanelId.LanguageSelection || id == ExclusivePanelId.Login || id == ExclusivePanelId.MainMenu
                   || id == ExclusivePanelId.HeroCreation || id == ExclusivePanelId.PrologueIntro
                   || id == ExclusivePanelId.MountShowcase;
        }

        public void ToggleExclusive(ExclusivePanelId id)
        {
            if (ActivePanel == id)
                CloseAll();
            else
                OpenExclusive(id);
        }

        public void CloseAll()
        {
            // ActivePanel (estado lógico) muda já; cada painel aberto faz fade + zoom 1→0,975 em 0,14 s e só então some
            foreach (var kv in _panels)
                PanelTransitionAnimator.Hide(kv.Value, animate: true);
            ActivePanel = ExclusivePanelId.None;
            PerformanceProfile.SetMenuCapActive(false);
            SyncClickCursor();
            HudSafeArea.SetRightInset(0f);
        }

        /// <summary>
        /// Painéis que o jogador clica (login, baú, loja, ficha, diálogo, configurações…).
        /// O HUD de combate FFXI fica de fora: usa o cursor de jogo.
        /// </summary>
        public static bool RequiresClickCursor(ExclusivePanelId id)
        {
            if (id == ExclusivePanelId.None || id == ExclusivePanelId.FFXICombatHUD)
                return false;
            return true;
        }

        private void SyncClickCursor()
        {
            GameCursorTheme.SetUiPointerRequired("exclusive-panel", RequiresClickCursor(ActivePanel));
        }
    }
}
