using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Quests;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aba AAA "PROFISSÕES" (Seleção de Classe — 22 Arcanos):
    /// 1) Tela Mural: os 22 Arcanos separados por pilar (ORDEM / EQUILÍBRIO / CAOS) em cards verticais altos
    ///    com header padrão dourado/prata e barra inferior de prévia.
    /// 2) Tela Inspeção 3D: ao clicar em qualquer classe, exibe o modelo 3D real daquela classe EM PÉ NO CENTRO
    ///    sobre o pedestal holográfico rotativo, 5 ícones de habilidades na base, a RODA RADAR HEXAGONAL à direita
    ///    com os Atributos Default (escalados pela dificuldade/avanço da classe), e à esquerda o botão ATIVAR
    ///    (se desbloqueada) ou o painel completo do que fazer para desbloquear (se bloqueada).
    ///
    /// Slots Plug-and-Play para artes personalizadas do Google Flow:
    /// - Ícone da aba:        Resources/Textures/UI/Tabs/tab_professions_icon.png
    /// - Cards revelados:     Resources/Textures/UI/Professions/Cards/card_{classId}.png  (exibidos quando DESBLOQUEADA)
    /// - Silhuetas bloqueadas: Resources/Textures/UI/Professions/Silhouettes/silhouette_{classId}.png (exibidas enquanto BLOQUEADA; 3D só libera após desbloqueio!)
    /// - Fundo câmara 3D:     Resources/Textures/UI/Professions/bg_profession_chamber.png (fallback: bg_classes_sanctuary)
    /// - Pedestal central:    Resources/Textures/UI/Professions/pedestal_profession_holo.png (fallback: bg_hero_pedestal_sidebar)
    /// - Molduras de pilar:   Resources/Textures/UI/Professions/frame_card_{ordem|equilibrio|caos}.png
    /// - Moldura do radar:    Resources/Textures/UI/Professions/frame_radar_panel.png
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private const string ProfArtRoot = "Textures/UI/Professions/";
        public const string ProfCardsArtRoot = "Textures/UI/Professions/Cards/";
        public const string ProfSilhouettesArtRoot = "Textures/UI/Professions/Silhouettes/";
        public const string ProfUnlockStylesheetResource = "UI/ProfessionUnlockModal";
        public const string ProfUnlockModalFrameResource = "Textures/UI/Professions/frame_prof_unlock_modal";
        public const string ProfSilhouetteShrineFrameResource = "Textures/UI/Professions/frame_prof_silhouette_shrine";
        public const string ProfUnlockBackdropResource = "Textures/UI/Professions/bg_prof_unlock_sanctum";
        public const string ProfUnlockBtnPrimaryResource = "Textures/UI/Professions/btn_prof_unlock_primary";
        public const string ProfUnlockBtnGoldResource = "Textures/UI/Professions/btn_prof_unlock_gold";
        public const string ProfUnlockBtnCloseResource = "Textures/UI/Professions/btn_prof_unlock_close";
        public const string ProfSilhouetteAuraShaderResource = "Shaders/UI/PD_SilhouetteEnergyAuraUI";
        private static readonly Color EmeraldGlow = CosmicTheme.Hex(0x4EE69E);
        private static readonly int SilhouetteAuraTimePropId = Shader.PropertyToID("_AnimTime");
        private static readonly int SilhouetteAuraPillarColorPropId = Shader.PropertyToID("_PillarColor");
        private static readonly int SilhouetteAuraIntensityPropId = Shader.PropertyToID("_AuraIntensity");

        private string _selectedMuralClassId = "vanguarda";
        private string _inspectingProfessionClassId = "";
        private string _unlockPopupClassId = "";
        private VisualElement _professionUnlockPopupOverlay;
        private VisualElement _professionUnlockPopupCard;
        private float _professionUnlockPopupOpenTime;
        private VisualElement _professionActivatedOverlay;
        private VisualElement _professionActivatedExplosionLayer;
        private VisualElement _professionActivatedCard;
        private VisualElement _professionActivatedCardSheen;
        private VisualElement _professionActivatedArrowBadge;
        private float _professionActivatedStartTime;
        private Color _professionActivatedPillarColor = CosmicTheme.Cyan;
        private VisualElement _professionSkillHoverModal;
        private Image _professionDetail3DImage;
        private bool _isDraggingProfessionStage;
        private float _lastProfessionDragX;
        private float _lastProfessionDragY;
        private static Texture2D _fallbackProfessionsTabIcon;
        private static StyleSheet _professionRadarSciFiSheet;
        private static StyleSheet _professionUnlockModalSheet;
        private VisualElement _professionRadarChassisLayer;
        private VisualElement _professionRadarCanvas;
        private VisualElement _professionRadarPulseDot;
        private readonly List<VisualElement> _professionRadarStatBars = new List<VisualElement>(6);
        private float _professionRadarStartTime;
        private QuantumLiquidMetalButtonFx _professionActivateBtnFx;

        // Aura GPU AAA em tempo real (Dual-Phase Flowmap + FBM + Rim Flow + Brasas) ao redor das silhuetas bloqueadas
        private RenderTexture _silhouetteAuraRt;
        private Material _silhouetteAuraMat;
        private Texture2D _silhouetteAuraSourceTex;
        private Image _silhouetteAuraTargetImage;
        private Color _silhouetteAuraPillarColor = CosmicTheme.Gold;
        private bool _professionsFullscreenExpanded;
        private bool _professionsOverrodeHostPadding;
        private VisualElement _professionsMuralRoot;
        private Button _professionsFullscreenToggleBtn;

        public string InspectingProfessionClassId => _inspectingProfessionClassId;
        public string UnlockPopupProfessionClassId => _unlockPopupClassId;
        public bool IsProfessionUnlockPopupOpen => !string.IsNullOrEmpty(_unlockPopupClassId) && _professionUnlockPopupOverlay != null;
        public bool IsProfessionActivatedModalOpen => _professionActivatedOverlay != null && _professionActivatedOverlay.parent != null;
        public bool IsProfessionsFullscreenExpanded => _professionsFullscreenExpanded;

        private bool IsInspectingUnlockedProfession3D()
        {
            if (_activeTab != CharacterModalTab.Professions || string.IsNullOrEmpty(_inspectingProfessionClassId))
                return false;
            var eval = ArcanaProfessionCatalog.EvaluateUnlock(
                _inspectingProfessionClassId,
                GetActiveSideQuestsState(),
                _unit,
                GetCurrentStoryChapterIndex(),
                DevModeController.IsDevModeEnabled);
            return eval != null && eval.IsUnlocked;
        }

        private static void EnsureProfessionUnlockStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_professionUnlockModalSheet == null)
                _professionUnlockModalSheet = Resources.Load<StyleSheet>(ProfUnlockStylesheetResource);
            if (_professionUnlockModalSheet != null && !target.styleSheets.Contains(_professionUnlockModalSheet))
                target.styleSheets.Add(_professionUnlockModalSheet);
        }

        private void BindAnimatedSilhouetteAura(Image targetImage, Texture2D sourceTex, Color pillarColor)
        {
            if (targetImage == null) return;
            _silhouetteAuraTargetImage = targetImage;
            _silhouetteAuraSourceTex = sourceTex;
            _silhouetteAuraPillarColor = pillarColor;

            if (sourceTex == null)
            {
                targetImage.image = null;
                return;
            }

            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                if (_silhouetteAuraMat == null)
                {
                    var shader = Resources.Load<Shader>(ProfSilhouetteAuraShaderResource)
                                 ?? Shader.Find("Hidden/PD/SilhouetteEnergyAuraUI");
                    if (shader != null)
                        _silhouetteAuraMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                }

                if (_silhouetteAuraMat != null)
                {
                    if (_silhouetteAuraRt == null)
                    {
                        _silhouetteAuraRt = new RenderTexture(512, 684, 0, RenderTextureFormat.ARGB32)
                        {
                            name = "PD_ProfessionSilhouetteAuraRT",
                            wrapMode = TextureWrapMode.Clamp,
                            filterMode = FilterMode.Bilinear,
                            hideFlags = HideFlags.HideAndDontSave
                        };
                        _silhouetteAuraRt.Create();
                    }

                    RenderSilhouetteAuraFrame(Time.unscaledTime);
                    targetImage.image = _silhouetteAuraRt;
                    return;
                }
            }

            targetImage.image = sourceTex;
        }

        private void RenderSilhouetteAuraFrame(float unscaledTime)
        {
            if (_silhouetteAuraMat == null || _silhouetteAuraRt == null || _silhouetteAuraSourceTex == null)
                return;
            if (!_silhouetteAuraRt.IsCreated())
                _silhouetteAuraRt.Create();

            _silhouetteAuraMat.SetFloat(SilhouetteAuraTimePropId, unscaledTime);
            _silhouetteAuraMat.SetColor(SilhouetteAuraPillarColorPropId, _silhouetteAuraPillarColor);
            _silhouetteAuraMat.SetFloat(SilhouetteAuraIntensityPropId, 1.0f);

            var prevActive = RenderTexture.active;
            Graphics.Blit(_silhouetteAuraSourceTex, _silhouetteAuraRt, _silhouetteAuraMat);
            RenderTexture.active = prevActive;
        }

        private void UpdateProfessionSilhouetteAuraVfx()
        {
            if (IsProfessionUnlockPopupOpen && _professionUnlockPopupCard != null)
            {
                float elapsed = Mathf.Max(0f, Time.unscaledTime - _professionUnlockPopupOpenTime);
                float t = Mathf.Clamp01(elapsed / 0.20f);
                float ease = 1f - (1f - t) * (1f - t) * (1f - t);
                float sc = Mathf.Lerp(0.94f, 1.0f, ease);
                _professionUnlockPopupCard.style.scale = new Scale(new Vector3(sc, sc, 1f));
                _professionUnlockPopupCard.style.opacity = Mathf.Lerp(0.15f, 1.0f, ease);
            }

            if (_silhouetteAuraTargetImage == null || _silhouetteAuraTargetImage.panel == null)
                return;
            if (_silhouetteAuraSourceTex == null || _silhouetteAuraMat == null || _silhouetteAuraRt == null)
                return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;

            RenderSilhouetteAuraFrame(Time.unscaledTime);
            _silhouetteAuraTargetImage.MarkDirtyRepaint();
        }

        private void ClearProfessionSilhouetteAuraTarget()
        {
            _silhouetteAuraTargetImage = null;
            _silhouetteAuraSourceTex = null;
            _professionUnlockPopupCard = null;
            if (_activeTab != CharacterModalTab.Professions)
            {
                DetachProfessionsFullscreenOverlayIfNeeded(resetExpandedFlag: true);
                RestoreProfessionsHostPaddingIfNeeded();
            }
        }

        private void RestoreProfessionsHostPaddingIfNeeded()
        {
            if (!_professionsOverrodeHostPadding)
                return;
            _professionsOverrodeHostPadding = false;
            if (_leftContentContainer == null)
                return;
            _leftContentContainer.style.paddingTop = StyleKeyword.Null;
            _leftContentContainer.style.paddingBottom = StyleKeyword.Null;
            _leftContentContainer.style.paddingLeft = StyleKeyword.Null;
            _leftContentContainer.style.paddingRight = StyleKeyword.Null;
            _leftContentContainer.style.borderRightWidth = StyleKeyword.Null;
        }

        private void DetachProfessionsFullscreenOverlayIfNeeded(bool resetExpandedFlag)
        {
            if (_professionsMuralRoot != null && _sidebarPanel != null && _professionsMuralRoot.parent == _sidebarPanel)
                _professionsMuralRoot.RemoveFromHierarchy();
            _professionsMuralRoot = null;
            _professionsFullscreenToggleBtn = null;
            if (resetExpandedFlag)
            {
                _professionsFullscreenExpanded = false;
                RestoreProfessionsHostPaddingIfNeeded();
            }
        }

        private static void ApplyProfessionsFullscreenStyle(VisualElement root, bool expanded)
        {
            if (root == null) return;
            if (expanded)
            {
                root.AddToClassList("pd-prof-mural--fullscreen");
                root.style.position = Position.Absolute;
                root.style.left = 4f;
                root.style.top = 4f;
                root.style.right = 4f;
                root.style.bottom = 4f;
                root.style.width = StyleKeyword.Auto;
                root.style.height = StyleKeyword.Auto;
            }
            else
            {
                root.RemoveFromClassList("pd-prof-mural--fullscreen");
                root.style.position = Position.Relative;
                root.style.left = StyleKeyword.Null;
                root.style.top = StyleKeyword.Null;
                root.style.right = StyleKeyword.Null;
                root.style.bottom = StyleKeyword.Null;
                root.style.width = Length.Percent(100);
                root.style.height = Length.Percent(100);
            }
        }

        /// <summary>Expande ou restaura o Mural da Constelação dos 22 Arcanos em modo Tela Cheia real (~99% da viewport).</summary>
        public void SetProfessionsFullscreenExpanded(bool expanded)
        {
            _professionsFullscreenExpanded = expanded;
            if (_professionsMuralRoot == null)
                return;

            if (_professionsFullscreenExpanded && _sidebarPanel != null)
            {
                ApplyProfessionsFullscreenStyle(_professionsMuralRoot, expanded: true);
                if (_professionsMuralRoot.parent != _sidebarPanel)
                {
                    _professionsMuralRoot.RemoveFromHierarchy();
                    _sidebarPanel.Add(_professionsMuralRoot);
                }
                _professionsMuralRoot.BringToFront();
            }
            else
            {
                ApplyProfessionsFullscreenStyle(_professionsMuralRoot, expanded: false);
                if (_leftContentContainer != null && _professionsMuralRoot.parent != _leftContentContainer)
                {
                    _professionsMuralRoot.RemoveFromHierarchy();
                    _leftContentContainer.Add(_professionsMuralRoot);
                }
            }

            if (_professionsFullscreenToggleBtn != null)
            {
                CosmicUi.SetButtonIconAndText(
                    _professionsFullscreenToggleBtn,
                    _professionsFullscreenExpanded ? CosmicUi.IconUiFullscreenCollapse : CosmicUi.IconUiFullscreenExpand,
                    _professionsFullscreenExpanded ? "RESTAURAR ABAS" : "TELA CHEIA",
                    iconSizePx: 14f,
                    gapPx: 6f);
                if (_professionsFullscreenExpanded)
                    _professionsFullscreenToggleBtn.AddToClassList("pd-const-fullscreen-btn--active");
                else
                    _professionsFullscreenToggleBtn.RemoveFromClassList("pd-const-fullscreen-btn--active");
            }
        }

        private void DisposeProfessionSilhouetteAuraResources()
        {
            ClearProfessionSilhouetteAuraTarget();
            if (_silhouetteAuraRt != null)
            {
                if (_silhouetteAuraRt.IsCreated())
                    _silhouetteAuraRt.Release();
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(_silhouetteAuraRt);
                else
                    UnityEngine.Object.DestroyImmediate(_silhouetteAuraRt);
                _silhouetteAuraRt = null;
            }
            if (_silhouetteAuraMat != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(_silhouetteAuraMat);
                else
                    UnityEngine.Object.DestroyImmediate(_silhouetteAuraMat);
                _silhouetteAuraMat = null;
            }
        }

        public void CloseProfessionActivatedModal()
        {
            if (_professionActivatedOverlay != null)
            {
                _professionActivatedOverlay.RemoveFromHierarchy();
                _professionActivatedOverlay = null;
            }
            _professionActivatedExplosionLayer = null;
            _professionActivatedCard = null;
            _professionActivatedCardSheen = null;
            _professionActivatedArrowBadge = null;
        }

        private void UpdateProfessionActivatedCosmicVfx()
        {
            if (!IsProfessionActivatedModalOpen)
                return;

            float elapsed = Mathf.Max(0f, Time.unscaledTime - _professionActivatedStartTime);

            if (_professionActivatedCard != null)
            {
                NextGenUpgradeCssVfx.EvaluateCosmicModalEntrance(elapsed, out float sc, out float offY, out float op);
                _professionActivatedCard.style.scale = new Scale(new Vector3(sc, sc, 1f));
                _professionActivatedCard.style.translate = new Translate(0f, offY, 0f);
                _professionActivatedCard.style.opacity = op;
            }

            if (_professionActivatedArrowBadge != null)
            {
                float pulse = 1.0f + 0.075f * Mathf.Sin(elapsed * 4.4f);
                _professionActivatedArrowBadge.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
            }

            _professionActivatedExplosionLayer?.MarkDirtyRepaint();
            _professionActivatedCardSheen?.MarkDirtyRepaint();
        }

        private void UpdateProfessionRadarSciFiVfx()
        {
            if (_activeTab != CharacterModalTab.Professions)
                return;

            float t = Time.unscaledTime;
            if (_professionActivateBtnFx != null && _professionActivateBtnFx.IsActive && _professionActivateBtnFx.Host?.panel != null)
                _professionActivateBtnFx.Tick(t);

            bool hasChassis = _professionRadarChassisLayer != null && _professionRadarChassisLayer.panel != null;
            bool hasRadar = _professionRadarCanvas != null && _professionRadarCanvas.panel != null;
            if (!hasChassis && !hasRadar)
                return;

            if (hasChassis)
                _professionRadarChassisLayer.MarkDirtyRepaint();
            if (hasRadar)
                _professionRadarCanvas.MarkDirtyRepaint();

            if (_professionRadarPulseDot != null && _professionRadarPulseDot.panel != null)
            {
                float p = 0.55f + 0.45f * Mathf.Sin(t * 4.8f);
                _professionRadarPulseDot.style.opacity = p;
                float sc = 0.90f + 0.28f * p;
                _professionRadarPulseDot.style.scale = new Scale(new Vector3(sc, sc, 1f));
            }

            for (int i = 0; i < _professionRadarStatBars.Count; i++)
            {
                var bar = _professionRadarStatBars[i];
                if (bar != null && bar.panel != null)
                    bar.MarkDirtyRepaint();
            }
        }

        private static readonly TextShadow ReadableDarkTextShadow = new TextShadow
        {
            offset = new Vector2(0f, 1.5f),
            blurRadius = 4f,
            color = new Color(0f, 0f, 0f, 0.94f)
        };

        private static void ApplyReadableTextShadow(Label lbl)
        {
            if (lbl != null)
                lbl.style.textShadow = ReadableDarkTextShadow;
        }

        private static VisualElement CreateDarkCardShadowScrim(float alpha = 0.88f, float radius = 8f)
        {
            var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.style.position = Position.Absolute;
            scrim.style.left = 2;
            scrim.style.top = 2;
            scrim.style.right = 2;
            scrim.style.bottom = 2;
            scrim.style.backgroundColor = new Color(0.010f, 0.016f, 0.044f, alpha);
            SetBorderRadius(scrim.style, radius);
            return scrim;
        }

        /// <summary>Abre o modal de requisitos de desbloqueio direto sobre o Mural ("lá fora") para classes bloqueadas.</summary>
        public void ShowProfessionUnlockModal(string classId)
        {
            if (string.IsNullOrEmpty(classId) || ArcanaProfessionCatalog.GetProfile(classId) == null)
                return;
            _selectedMuralClassId = classId;
            _unlockPopupClassId = classId;
            _inspectingProfessionClassId = "";
            if (_activeTab != CharacterModalTab.Professions)
                _activeTab = CharacterModalTab.Professions;
            SyncTabActiveVisuals();
            RefreshActiveTabContent();
        }

        /// <summary>Fecha o modal de requisitos de desbloqueio mantendo o jogador no Mural dos 22 Arcanos.</summary>
        public void CloseProfessionUnlockModal()
        {
            _unlockPopupClassId = "";
            _professionUnlockPopupOverlay = null;
            ClearProfessionSilhouetteAuraTarget();
            if (_activeTab == CharacterModalTab.Professions)
                RefreshActiveTabContent();
        }

        /// <summary>Abre diretamente a tela de inspeção 3D de uma classe específica (usado pelo mural e testes).</summary>
        public void OpenProfessionDetail(string classId)
        {
            if (string.IsNullOrEmpty(classId) || ArcanaProfessionCatalog.GetProfile(classId) == null)
                return;
            _selectedMuralClassId = classId;
            _unlockPopupClassId = "";
            _professionUnlockPopupOverlay = null;
            ClearProfessionSilhouetteAuraTarget();
            ClearProfessionConstellationVfx();
            _inspectingProfessionClassId = classId;
            if (_activeTab != CharacterModalTab.Professions)
                _activeTab = CharacterModalTab.Professions;
            SyncTabActiveVisuals();
            RefreshActiveTabContent();
        }

        /// <summary>Volta da tela de inspeção 3D para o Mural dos 22 Arcanos.</summary>
        public void CloseProfessionDetail()
        {
            _inspectingProfessionClassId = "";
            _unlockPopupClassId = "";
            _professionUnlockPopupOverlay = null;
            _professionSkillHoverModal = null;
            ClearProfessionSilhouetteAuraTarget();
            RestoreHeroStageToActiveUnitIfNeeded();
            if (_activeTab == CharacterModalTab.Professions)
                RefreshActiveTabContent();
        }

        private SideQuestProgressState GetActiveSideQuestsState()
        {
            var session = ResolveSession();
            return session != null ? session.SideQuests : null;
        }

        private int GetCurrentStoryChapterIndex()
        {
            var session = ResolveSession();
            return session != null && session.MainStory != null ? session.MainStory.CurrentChapterIndex : 0;
        }

        /// <summary>Resolve o caminho exato do modelo 3D FBX de qualquer uma das 22 Classes Arcanas (nunca cai em Kael!).</summary>
        public static string ResolveProfessionModelResourcePath(string classId)
        {
            if (string.IsNullOrEmpty(classId)) return "Models/Characters/Classes/Class_00_Sucateiro";
            var profile = CharacterActionProfileCatalog.GetProfile(classId);
            if (profile != null &&
                string.Equals(profile.ProfileId, classId, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(profile.ModelResourcePath))
            {
                return profile.ModelResourcePath;
            }

            switch (classId.ToLowerInvariant())
            {
                case "sucateiro": return "Models/Characters/Classes/Class_00_Sucateiro";
                case "bio_alquimista": return "Models/Characters/Classes/Class_01_BioAlquimista";
                case "luminar": return "Models/Characters/Classes/Class_02_Luminar";
                case "terraformador": return "Models/Characters/Classes/Class_03_Terraformador";
                case "vanguarda": return "Models/Characters/Classes/Class_04_Vanguarda";
                case "emissario": return "Models/Characters/Classes/Class_05_Emissario";
                case "sintetizador": return "Models/Characters/Classes/Class_06_Sintetizador";
                case "lancador_orbital": return "Models/Characters/Classes/Class_07_LancadorOrbital";
                case "cibermonge": return "Models/Characters/Classes/Class_08_Cibermonge";
                case "psionico": return "Models/Characters/Classes/Class_09_Psionico";
                case "cronomante_estelar": return "Models/Characters/Classes/Class_10_CronomanteEstelar";
                case "ronin_cristal": return "Models/Characters/Classes/Class_11_RoninCristal";
                case "saqueador": return "Models/Characters/Classes/Class_12_Saqueador";
                case "cavaleiro_vazio": return "Models/Characters/Classes/Class_13_CavaleiroVazio";
                case "oraculo_quantico": return "Models/Characters/Classes/Class_14_OraculoQuantico";
                case "arcanista_plasma": return "Models/Characters/Classes/Class_15_ArcanistaPlasma";
                case "atirador_fotons": return "Models/Characters/Classes/Class_16_AtiradorFotons";
                case "tecela_neon": return "Models/Characters/Classes/Class_17_TecelaNeon";
                case "espectro_fase": return "Models/Characters/Classes/Class_18_EspectroFase";
                case "invocador_cosmico": return "Models/Characters/Classes/Class_19_InvocadorCosmico";
                case "holografico": return "Models/Characters/Classes/Class_20_Holografico";
                case "nucleo_primordial": return "Models/Characters/Classes/Class_21_NucleoPrimordial";
                case "arconte_eter": return "Models/Characters/Classes/Class_21_NucleoPrimordial";
                default: return "Models/Characters/Classes/Class_00_Sucateiro";
            }
        }

        private void PreviewClassOnHeroStage(string classId)
        {
            if (_heroStage == null || string.IsNullOrEmpty(classId)) return;
            string modelPath = ResolveProfessionModelResourcePath(classId);
            _heroStagePreviewingOtherClass = true;
            _heroStage.SpawnOrRefreshHeroModelForProfile(modelPath, classId, unit: null);
            _heroStage.SetStageVisible(true);
            _heroStage.FrameCameraOnHero();
            _heroStage.RenderSingleFrame();
        }

        private void RestoreHeroStageToActiveUnitIfNeeded()
        {
            if (!_heroStagePreviewingOtherClass || _heroStage == null) return;
            _heroStagePreviewingOtherClass = false;
            SyncHeroStageToCurrentUnit();
        }

        /// <summary>Ícone quadrado procedural 64x64 (estrela cósmica de 8 pontas) usado enquanto a arte Flow da aba não é instalada.</summary>
        private static Texture2D GetOrCreateFallbackProfessionsTabIcon()
        {
            if (_fallbackProfessionsTabIcon != null) return _fallbackProfessionsTabIcon;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "PD_FallbackProfessionsTabIcon",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float half = (S - 1) * 0.5f;
            var gold = new Color(1.00f, 0.84f, 0.34f, 1f);
            var cyan = new Color(0.32f, 0.88f, 1.00f, 1f);
            var core = new Color(1.00f, 0.97f, 0.86f, 1f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.08f, 2f));
                    float star4 = Mathf.Max(
                        Mathf.Exp(-Mathf.Abs(dx) * 8.5f) * Mathf.Clamp01(1f - Mathf.Abs(dy) / 0.88f),
                        Mathf.Exp(-Mathf.Abs(dy) * 8.5f) * Mathf.Clamp01(1f - Mathf.Abs(dx) / 0.88f));
                    float rotX = (dx + dy) * 0.7071f;
                    float rotY = (dy - dx) * 0.7071f;
                    float starDiag = Mathf.Max(
                        Mathf.Exp(-Mathf.Abs(rotX) * 11f) * Mathf.Clamp01(1f - Mathf.Abs(rotY) / 0.62f),
                        Mathf.Exp(-Mathf.Abs(rotY) * 11f) * Mathf.Clamp01(1f - Mathf.Abs(rotX) / 0.62f));
                    float gem = Mathf.Clamp01(1f - r / 0.28f);
                    float glow = Mathf.Exp(-r * r * 3.4f) * 0.35f;

                    float a = Mathf.Clamp01(ring * 0.85f + star4 * 0.95f + starDiag * 0.65f + gem * 0.95f + glow);
                    Color c = Color.Lerp(cyan, gold, Mathf.Clamp01(ring + star4 * 0.7f));
                    c = Color.Lerp(c, core, Mathf.Clamp01(gem * 0.9f + star4 * 0.35f));
                    tex.SetPixel(x, y, new Color(c.r, c.g, c.b, a));
                }
            }
            tex.Apply(false, false);
            _fallbackProfessionsTabIcon = tex;
            return tex;
        }

        private static Color GetProfessionGroupColor(ArcanaProfessionGroup group)
        {
            switch (group)
            {
                case ArcanaProfessionGroup.Ordem: return CosmicTheme.Hex(0xE8C266);
                case ArcanaProfessionGroup.Equilibrio: return CosmicTheme.Hex(0x42DCE8);
                case ArcanaProfessionGroup.Caos: return CosmicTheme.Hex(0xEB586E);
                default: return CosmicTheme.Gold;
            }
        }

        public static Texture2D LoadProfessionSilhouetteTexture(string classId)
        {
            if (string.IsNullOrEmpty(classId)) return null;
            var sil = Resources.Load<Texture2D>(ProfSilhouettesArtRoot + "silhouette_" + classId);
            if (sil != null) return sil;
            return LoadProfessionCardTexture(classId);
        }

        public static Texture2D LoadProfessionCardTexture(string classId, bool isUnlocked)
        {
            return isUnlocked ? LoadProfessionCardTexture(classId) : LoadProfessionSilhouetteTexture(classId);
        }

        private static Texture2D LoadProfessionCardTexture(string classId)
        {
            if (string.IsNullOrEmpty(classId)) return null;
            // 1) Arte vertical revelada (exibida quando a profissão está DESBLOQUEADA)
            var custom = Resources.Load<Texture2D>(ProfCardsArtRoot + "card_" + classId);
            if (custom != null) return custom;
            // 2) Fallback automático para o retrato oficial já existente em Resources/Textures/UI/Portraits/
            return Resources.Load<Texture2D>("Textures/UI/Portraits/" + classId);
        }

        private void BuildProfessionsView(VisualElement host)
        {
            // Maximiza a área útil full-screen (igual às abas Grupo/Clã/Missões, ocultando a barra extra de roster)
            if (_partyRosterBar != null)
                _partyRosterBar.style.display = DisplayStyle.None;

            host.style.paddingTop = 2;
            host.style.paddingBottom = 2;
            host.style.paddingLeft = 2;
            host.style.paddingRight = 2;
            host.style.borderRightWidth = 0;
            _professionsOverrodeHostPadding = true;

            if (!string.IsNullOrEmpty(_inspectingProfessionClassId) &&
                ArcanaProfessionCatalog.GetProfile(_inspectingProfessionClassId) != null)
            {
                DetachProfessionsFullscreenOverlayIfNeeded(resetExpandedFlag: false);
                BuildProfessionDetailView(host, _inspectingProfessionClassId);
            }
            else
            {
                BuildProfessionsMuralView(host);
            }
        }

        // =========================================================================
        // HEADER PADRÃO CÓSMICO (Print 6):  ——— SELEÇÃO DE CLASSE — 22 ARCANOS ———
        // =========================================================================
        private VisualElement BuildProfessionsStandardHeader(VisualElement leftSlot, VisualElement rightSlot)
        {
            var bar = new VisualElement { name = "professions_standard_header" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            bar.style.height = 38;
            bar.style.flexShrink = 0;
            bar.style.marginBottom = 6;
            bar.style.paddingLeft = 4;
            bar.style.paddingRight = 4;

            var leftWrap = new VisualElement();
            leftWrap.style.flexDirection = FlexDirection.Row;
            leftWrap.style.alignItems = Align.Center;
            leftWrap.style.minWidth = 220;
            leftWrap.style.flexShrink = 0;
            if (leftSlot != null) leftWrap.Add(leftSlot);

            // Centro: linha dourada — SELEÇÃO DE CLASSE — 22 ARCANOS — linha dourada
            var centerWrap = new VisualElement { name = "professions_header_title_group" };
            centerWrap.style.flexDirection = FlexDirection.Row;
            centerWrap.style.alignItems = Align.Center;
            centerWrap.style.justifyContent = Justify.Center;
            centerWrap.style.flexGrow = 1;
            centerWrap.style.flexShrink = 1;

            centerWrap.Add(CreateHeaderRuleLine(true));

            var titleGold = new Label("SELEÇÃO DE CLASSE");
            titleGold.style.fontSize = 20;
            titleGold.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleGold.style.letterSpacing = 2.4f;
            titleGold.style.color = CosmicTheme.Hex(0xE8CA82);
            titleGold.style.textShadow = CosmicUi.Glow(CosmicTheme.Gold, 8f, 0.45f);
            titleGold.style.whiteSpace = WhiteSpace.NoWrap;
            titleGold.style.marginLeft = 14;
            titleGold.style.marginRight = 8;

            var sepDash = new Label("—");
            sepDash.style.fontSize = 18;
            sepDash.style.color = CosmicTheme.Hex(0x9BAAC0);
            sepDash.style.marginRight = 8;

            var titleSilver = new Label("22 ARCANOS");
            titleSilver.style.fontSize = 19;
            titleSilver.style.unityFontStyleAndWeight = FontStyle.Normal;
            titleSilver.style.letterSpacing = 2.0f;
            titleSilver.style.color = CosmicTheme.Hex(0xBAC8DC);
            titleSilver.style.whiteSpace = WhiteSpace.NoWrap;
            titleSilver.style.marginRight = 14;

            centerWrap.Add(titleGold);
            centerWrap.Add(sepDash);
            centerWrap.Add(titleSilver);
            centerWrap.Add(CreateHeaderRuleLine(false));

            var rightWrap = new VisualElement();
            rightWrap.style.flexDirection = FlexDirection.Row;
            rightWrap.style.alignItems = Align.Center;
            rightWrap.style.justifyContent = Justify.FlexEnd;
            rightWrap.style.minWidth = 220;
            rightWrap.style.flexShrink = 0;
            if (rightSlot != null) rightWrap.Add(rightSlot);

            bar.Add(leftWrap);
            bar.Add(centerWrap);
            bar.Add(rightWrap);
            return bar;
        }

        private static VisualElement CreateHeaderRuleLine(bool leftSide)
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexGrow = 1;
            line.style.maxWidth = 170;
            line.style.minWidth = 28;
            line.style.height = 14;
            line.generateVisualContent += ctx =>
            {
                Rect r = line.contentRect;
                if (r.width < 8f) return;
                var p = ctx.painter2D;
                float cy = r.height * 0.5f;
                p.lineWidth = 1.2f;
                p.strokeColor = new Color(0.86f, 0.72f, 0.38f, 0.65f);
                p.BeginPath();
                p.MoveTo(new Vector2(leftSide ? 4f : 0f, cy));
                p.LineTo(new Vector2(leftSide ? r.width : r.width - 4f, cy));
                p.Stroke();

                // Pequeno losango ornamentado na ponta externa
                float tipX = leftSide ? 4f : r.width - 4f;
                p.fillColor = new Color(0.92f, 0.78f, 0.44f, 0.85f);
                p.BeginPath();
                p.MoveTo(new Vector2(tipX, cy - 3.2f));
                p.LineTo(new Vector2(tipX + 3.2f, cy));
                p.LineTo(new Vector2(tipX, cy + 3.2f));
                p.LineTo(new Vector2(tipX - 3.2f, cy));
                p.ClosePath();
                p.Fill();
            };
            return line;
        }

        // =========================================================================
        // TELA 1: MURAL ESPECTRAL DOS 22 ARCANOS (ORDEM / EQUILÍBRIO / CAOS)
        // =========================================================================
        private void BuildProfessionsMuralView(VisualElement host)
        {
            bool preserveFullscreen = _professionsFullscreenExpanded;
            DetachProfessionsFullscreenOverlayIfNeeded(resetExpandedFlag: false);

            var sideQuests = GetActiveSideQuestsState();
            int chapter = GetCurrentStoryChapterIndex();
            bool devOverride = DevModeController.IsDevModeEnabled;

            int unlockedCount = 0;
            var allProfiles = ArcanaProfessionCatalog.AllProfiles;
            for (int i = 0; i < allProfiles.Count; i++)
            {
                if (ArcanaProfessionCatalog.EvaluateUnlock(allProfiles[i].ClassId, sideQuests, _unit, chapter, devOverride).IsUnlocked)
                    unlockedCount++;
            }

            if (string.IsNullOrEmpty(_selectedMuralClassId) || ArcanaProfessionCatalog.GetProfile(_selectedMuralClassId) == null)
            {
                string currentHeroClass = _unit != null ? _unit.ArcanaClassId : "";
                _selectedMuralClassId = ArcanaProfessionCatalog.GetProfile(currentHeroClass) != null ? currentHeroClass : "vanguarda";
            }

            var container = new VisualElement { name = "professions_mural_root" };
            EnsureProfessionConstellationStylesheet(container);
            container.style.flexDirection = FlexDirection.Column;
            container.style.flexGrow = 1;
            container.style.flexShrink = 1;
            container.style.minHeight = 0;
            container.style.overflow = Overflow.Hidden;
            ApplyProfessionsFullscreenStyle(container, expanded: false);
            CosmicSkin.Attach(container, CosmicSurface.Panel, CosmicTheme.Cyan).Chamfer = 12f;
            _professionsMuralRoot = container;

            // Fundo estrelado sutil da galáxia
            var bgOverlay = new VisualElement { name = "professions_mural_bg", pickingMode = PickingMode.Ignore };
            bgOverlay.style.position = Position.Absolute;
            bgOverlay.style.left = 0; bgOverlay.style.top = 0; bgOverlay.style.right = 0; bgOverlay.style.bottom = 0;
            var muralBgTex = Resources.Load<Texture2D>(ProfArtRoot + "bg_profession_mural")
                             ?? Resources.Load<Texture2D>("Textures/UI/panels/bg_classes_sanctuary");
            if (muralBgTex != null)
            {
                bgOverlay.style.backgroundImage = new StyleBackground(muralBgTex);
                bgOverlay.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                bgOverlay.style.opacity = 0.58f;
            }
            container.Add(bgOverlay);

            // Badge esquerda: Profissão ativa atual | Direita: X / 22 DESBLOQUEADAS + Botão Tela Cheia
            string activeClassName = "Herdeiro de ANU";
            if (_unit != null && !string.IsNullOrEmpty(_unit.ArcanaClassId))
            {
                var curDef = AetherChroniclesCatalog.GetClass(_unit.ArcanaClassId);
                if (curDef != null) activeClassName = curDef.Name;
            }
            var activeChip = CosmicUi.Badge($"ATUAL: {activeClassName.ToUpperInvariant()}", CosmicTheme.Gold, out _, size: 11);

            var rightHeaderGroup = new VisualElement();
            rightHeaderGroup.style.flexDirection = FlexDirection.Row;
            rightHeaderGroup.style.alignItems = Align.Center;
            var countChip = CosmicUi.Badge($"{unlockedCount} / {allProfiles.Count} DESBLOQUEADAS", CosmicTheme.Cyan, out _, size: 11);
            var fsToggleBtn = new Button(() => SetProfessionsFullscreenExpanded(!_professionsFullscreenExpanded))
            {
                name = "professions_fullscreen_toggle_btn"
            };
            CosmicUi.SetButtonIconAndText(
                fsToggleBtn,
                preserveFullscreen ? CosmicUi.IconUiFullscreenCollapse : CosmicUi.IconUiFullscreenExpand,
                preserveFullscreen ? "RESTAURAR ABAS" : "TELA CHEIA",
                iconSizePx: 14f,
                gapPx: 6f);
            fsToggleBtn.AddToClassList("pd-const-fullscreen-btn");
            if (preserveFullscreen)
                fsToggleBtn.AddToClassList("pd-const-fullscreen-btn--active");
            _professionsFullscreenToggleBtn = fsToggleBtn;
            rightHeaderGroup.Add(countChip);
            rightHeaderGroup.Add(fsToggleBtn);

            container.Add(BuildProfessionsStandardHeader(activeChip, rightHeaderGroup));

            // Referências dinâmicas do resumo de classe selecionada (atualizam no hover instantaneamente sem reconstruir)
            Label footerNameLbl = null;
            Label footerRoleLbl = null;
            Label footerStatusLbl = null;
            VisualElement footerHpFill = null;
            VisualElement footerDefFill = null;
            VisualElement footerPowFill = null;
            Button footerActionBtn = null;

            Action<string> refreshFooter = classId =>
            {
                var p = ArcanaProfessionCatalog.GetProfile(classId);
                var d = AetherChroniclesCatalog.GetClass(classId);
                if (p == null || d == null) return;
                var ev = ArcanaProfessionCatalog.EvaluateUnlock(classId, sideQuests, _unit, chapter, devOverride);
                var nodeSnap = _constellationSnapshot != null ? _constellationSnapshot.GetNode(classId) : null;
                if (footerNameLbl != null)
                    footerNameLbl.text = $"{d.Name.ToUpperInvariant()} — ARCANO {ArcanaProfessionCatalog.ToRomanArcana(d.ArcanaNumber)}";
                if (footerRoleLbl != null)
                    footerRoleLbl.text = $"{p.RoleTitlePt} · {ArcanaProfessionCatalog.TierLabelPt(p.UnlockTier)}";
                if (footerStatusLbl != null)
                {
                    bool isCur = _unit != null && string.Equals(_unit.ArcanaClassId, classId, StringComparison.OrdinalIgnoreCase);
                    if (isCur)
                    {
                        footerStatusLbl.text = "ATIVA";
                        footerStatusLbl.style.color = CosmicTheme.Gold;
                    }
                    else if (ev.IsUnlocked)
                    {
                        footerStatusLbl.text = "DESBLOQUEADA";
                        footerStatusLbl.style.color = EmeraldGlow;
                    }
                    else if (ev.Readiness == ArcanaUnlockReadiness.ReadyToClaim)
                    {
                        footerStatusLbl.text = "✦ PRONTA P/ DESBLOQUEAR";
                        footerStatusLbl.style.color = EmeraldGlow;
                    }
                    else if (ev.Readiness == ArcanaUnlockReadiness.TrialInProgress)
                    {
                        footerStatusLbl.text = $"● PROVAÇÃO EM ANDAMENTO ({ev.TrialProgress}/{ev.TrialRequired})";
                        footerStatusLbl.style.color = CosmicTheme.Hex(0xFFB84D);
                    }
                    else if (ev.Readiness == ArcanaUnlockReadiness.TrialAvailable)
                    {
                        footerStatusLbl.text = "◆ PROVAÇÃO DISPONÍVEL";
                        footerStatusLbl.style.color = EquilibrioConstColor;
                    }
                    else if (!string.IsNullOrEmpty(ev.BlockingReasonPt))
                    {
                        footerStatusLbl.text = $"BLOQUEADA · {ev.BlockingReasonPt.ToUpperInvariant()}";
                        footerStatusLbl.style.color = CosmicTheme.Hex(0xFF9C72);
                    }
                    else if (nodeSnap != null && nodeSnap.TotalPrereqCount > 0)
                    {
                        footerStatusLbl.text = $"BLOQUEADA · VÍNCULOS {nodeSnap.SatisfiedPrereqCount}/{nodeSnap.TotalPrereqCount}";
                        footerStatusLbl.style.color = CosmicTheme.Hex(0xFF9C72);
                    }
                    else
                    {
                        footerStatusLbl.text = "BLOQUEADA";
                        footerStatusLbl.style.color = CosmicTheme.Hex(0xFF9C72);
                    }
                }
                if (footerHpFill != null)
                    footerHpFill.style.width = Length.Percent(Mathf.Clamp01(p.DefaultMaxHp / 290f) * 100f);
                if (footerDefFill != null)
                    footerDefFill.style.width = Length.Percent(Mathf.Clamp01(p.DefaultDef / 34f) * 100f);
                if (footerPowFill != null)
                    footerPowFill.style.width = Length.Percent(Mathf.Clamp01(Mathf.Max(p.DefaultAtk, p.DefaultMag) / 58f) * 100f);
                if (footerActionBtn != null)
                {
                    if (ev.IsUnlocked)
                        footerActionBtn.text = "INSPECIONAR E CONFIRMAR";
                    else if (ev.CanClaimUnlock)
                        footerActionBtn.text = "✦ DESBLOQUEAR AGORA";
                    else if (ev.Readiness == ArcanaUnlockReadiness.TrialAvailable)
                        footerActionBtn.text = "ACEITAR PROVAÇÃO";
                    else if (ev.Readiness == ArcanaUnlockReadiness.TrialInProgress)
                        footerActionBtn.text = "VER PROVAÇÃO";
                    else
                        footerActionBtn.text = "VER COMO DESBLOQUEAR";
                }
            };

            // Constelação Cósmica AAA Monumental dos 22 Arcanos (ORDEM | EQUILÍBRIO | CAOS) + barra dedicada de legenda/filtros
            var constellationStage = BuildProfessionsConstellationStage(
                sideQuests, chapter, devOverride,
                onHoverClass: cid =>
                {
                    _selectedMuralClassId = cid;
                    refreshFooter(cid);
                },
                onClickClass: cid =>
                {
                    var clickEval = ArcanaProfessionCatalog.EvaluateUnlock(cid, sideQuests, _unit, chapter, devOverride);
                    if (clickEval.IsUnlocked)
                        OpenProfessionDetail(cid);
                    else
                        ShowProfessionUnlockModal(cid);
                },
                out var dedicatedLegendBar);

            // ScrollView vertical suave full-screen:
            //   1) Barra dedicada de Filtros & Legenda (ZERO sobreposição com nós!)
            //   2) Constelação Monumental dos 22 Arcanos (1260px–1340px, protagonista absoluta!)
            //   3) Divisor ornamental + Resumo da Classe Selecionada + HERÓIS ÚNICOS lá embaixo no final de tudo!
            var bodyScroll = new ScrollView(ScrollViewMode.Vertical) { name = "professions_mural_scroll" };
            bodyScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            bodyScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            bodyScroll.mouseWheelScrollSize = 72f;
            bodyScroll.style.flexGrow = 1;
            bodyScroll.style.flexShrink = 1;
            bodyScroll.style.minHeight = 0;
            bodyScroll.style.width = Length.Percent(100);
            bodyScroll.contentContainer.style.flexGrow = 0;

            bodyScroll.Add(dedicatedLegendBar);
            bodyScroll.Add(constellationStage);

            // Divisor ornamental entre a Constelação protagonista e os blocos complementares no final do scroll
            var belowDivider = new VisualElement { name = "professions_below_constellation_divider", pickingMode = PickingMode.Ignore };
            belowDivider.AddToClassList("pd-const-section-divider");
            var divLineLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            divLineLeft.AddToClassList("pd-const-section-divider-line");
            var divLabel = new Label("✦  DETALHES DA CLASSE SELECIONADA & HERÓIS ÚNICOS  ✦") { pickingMode = PickingMode.Ignore };
            divLabel.AddToClassList("pd-const-section-divider-lbl");
            var divLineRight = new VisualElement { pickingMode = PickingMode.Ignore };
            divLineRight.AddToClassList("pd-const-section-divider-line");
            belowDivider.Add(divLineLeft);
            belowDivider.Add(divLabel);
            belowDivider.Add(divLineRight);
            bodyScroll.Add(belowDivider);

            // Painel complementar de resumo/ação da classe selecionada (agora abaixo da constelação — nunca rouba tela!)
            var footer = new VisualElement { name = "professions_mural_footer" };
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.alignItems = Align.Center;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.minHeight = 72;
            footer.style.flexShrink = 0;
            footer.style.paddingLeft = 18;
            footer.style.paddingRight = 18;
            footer.style.paddingTop = 10;
            footer.style.paddingBottom = 10;
            CosmicSkin.Attach(footer, CosmicSurface.Panel, CosmicTheme.Gold).Chamfer = 10f;

            var fLeft = new VisualElement();
            fLeft.style.flexDirection = FlexDirection.Column;
            fLeft.style.justifyContent = Justify.Center;
            fLeft.style.flexGrow = 1;
            fLeft.style.flexShrink = 1;

            var fTitleRow = new VisualElement();
            fTitleRow.style.flexDirection = FlexDirection.Row;
            fTitleRow.style.alignItems = Align.Center;
            fTitleRow.style.marginBottom = 4;

            footerNameLbl = new Label();
            footerNameLbl.style.fontSize = 20;
            footerNameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            footerNameLbl.style.letterSpacing = 1.4f;
            footerNameLbl.style.color = CosmicTheme.Hex(0xFFE7A4);
            footerNameLbl.style.marginRight = 14;

            footerStatusLbl = new Label();
            footerStatusLbl.style.fontSize = 11;
            footerStatusLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            footerStatusLbl.style.letterSpacing = 1.1f;

            fTitleRow.Add(footerNameLbl);
            fTitleRow.Add(footerStatusLbl);

            var fMetaRow = new VisualElement();
            fMetaRow.style.flexDirection = FlexDirection.Row;
            fMetaRow.style.alignItems = Align.Center;

            footerRoleLbl = new Label();
            footerRoleLbl.style.fontSize = 11.5f;
            footerRoleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            footerRoleLbl.style.color = CosmicTheme.Hex(0xD6C08A);
            footerRoleLbl.style.backgroundColor = new Color(0.18f, 0.14f, 0.06f, 0.85f);
            footerRoleLbl.style.paddingLeft = 8;
            footerRoleLbl.style.paddingRight = 8;
            footerRoleLbl.style.paddingTop = 2;
            footerRoleLbl.style.paddingBottom = 2;
            SetBorderRadius(footerRoleLbl.style, 4f);
            footerRoleLbl.style.marginRight = 16;

            fMetaRow.Add(footerRoleLbl);
            fMetaRow.Add(CreateFooterMiniStatBar("Vida", CosmicTheme.Life, out footerHpFill));
            fMetaRow.Add(CreateFooterMiniStatBar("Escudo", CosmicTheme.Cyan, out footerDefFill));
            fMetaRow.Add(CreateFooterMiniStatBar("Poder", CosmicTheme.Gold, out footerPowFill));

            fLeft.Add(fTitleRow);
            fLeft.Add(fMetaRow);

            footerActionBtn = new Button(() =>
            {
                var btnEval = ArcanaProfessionCatalog.EvaluateUnlock(_selectedMuralClassId, sideQuests, _unit, chapter, devOverride);
                if (btnEval.IsUnlocked)
                    OpenProfessionDetail(_selectedMuralClassId);
                else if (btnEval.CanClaimUnlock)
                    TryClaimOrUnlockProfession(_selectedMuralClassId);
                else
                    ShowProfessionUnlockModal(_selectedMuralClassId);
            })
            {
                name = "professions_mural_confirm_btn",
                text = "INSPECIONAR E CONFIRMAR"
            };
            footerActionBtn.style.height = 42;
            footerActionBtn.style.minWidth = 228;
            footerActionBtn.style.paddingLeft = 20;
            footerActionBtn.style.paddingRight = 20;
            footerActionBtn.style.fontSize = 13;
            footerActionBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            footerActionBtn.style.letterSpacing = 1.4f;
            footerActionBtn.style.color = CosmicTheme.Hex(0xFFF6D6);
            footerActionBtn.style.backgroundColor = new Color(0.22f, 0.17f, 0.07f, 0.92f);
            SetBorderWidth(footerActionBtn.style, 1.5f);
            SetBorderColor(footerActionBtn.style, CosmicTheme.Gold);
            SetBorderRadius(footerActionBtn.style, 6f);
            footerActionBtn.style.flexShrink = 0;

            footer.Add(fLeft);
            footer.Add(footerActionBtn);
            bodyScroll.Add(footer);

            // HERÓIS ÚNICOS · CLASSES DE PARTY sempre lá embaixo no final de tudo após rolar
            BuildUniqueHeroClassesSection(bodyScroll);
            container.Add(bodyScroll);

            refreshFooter(_selectedMuralClassId);

            // Se o jogador clicou em uma classe BLOQUEADA no Mural ("lá fora"), exibe o Modal de Como Desbloquear por cima!
            _professionUnlockPopupOverlay = null;
            if (!string.IsNullOrEmpty(_unlockPopupClassId))
            {
                var popupOverlay = BuildProfessionUnlockPopupOverlay(_unlockPopupClassId, sideQuests, chapter, devOverride);
                if (popupOverlay != null)
                {
                    _professionUnlockPopupOverlay = popupOverlay;
                    container.Add(popupOverlay);
                    popupOverlay.BringToFront();
                }
            }

            if (preserveFullscreen && _sidebarPanel != null)
            {
                _professionsFullscreenExpanded = true;
                ApplyProfessionsFullscreenStyle(container, expanded: true);
                _sidebarPanel.Add(container);
                container.BringToFront();
            }
            else
            {
                host.Add(container);
            }
        }

        private VisualElement BuildProfessionUnlockPopupOverlay(
            string classId,
            SideQuestProgressState sideQuests,
            int chapter,
            bool devOverride)
        {
            var prof = ArcanaProfessionCatalog.GetProfile(classId);
            var def = AetherChroniclesCatalog.GetClass(classId);
            if (prof == null || def == null) return null;

            var eval = ArcanaProfessionCatalog.EvaluateUnlock(classId, sideQuests, _unit, chapter, devOverride);
            if (eval.IsUnlocked)
            {
                _unlockPopupClassId = "";
                return null;
            }
            Color pillarCol = GetProfessionGroupColor(prof.Group);

            var backdrop = new VisualElement { name = "profession_unlock_popup_overlay" };
            EnsureProfessionUnlockStylesheet(backdrop);
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                    CloseProfessionUnlockModal();
            });

            var modal = new VisualElement
            {
                name = "profession_unlock_popup_card",
                pickingMode = PickingMode.Position
            };
            _professionUnlockPopupCard = modal;
            _professionUnlockPopupOpenTime = Time.unscaledTime;
            if (Application.isPlaying)
            {
                modal.style.scale = new Scale(new Vector3(0.94f, 0.94f, 1f));
                modal.style.opacity = 0.15f;
            }

            // 1) Fundo Santuário Cósmico gravado + scrim de contraste (encaixados atrás da moldura metálica)
            var bgArt = new VisualElement { name = "profession_unlock_popup_bg_art", pickingMode = PickingMode.Ignore };
            bgArt.AddToClassList("pd-profunlock-bg-art");
            var sanctumTex = Resources.Load<Texture2D>(ProfUnlockBackdropResource);
            if (sanctumTex != null)
                bgArt.style.backgroundImage = new StyleBackground(sanctumTex);
            modal.Add(bgArt);

            var bgScrim = new VisualElement { pickingMode = PickingMode.Ignore };
            bgScrim.AddToClassList("pd-profunlock-bg-scrim");
            modal.Add(bgScrim);

            // 2) Cabeçalho Monumental: Badges de Pilar / Grau / Arcano + Título Dourado + Botão Fechar AAA
            var topRow = new VisualElement();
            topRow.AddToClassList("pd-profunlock-header");

            var titleStack = new VisualElement();
            titleStack.AddToClassList("pd-profunlock-title-stack");

            var badgesRow = new VisualElement();
            badgesRow.AddToClassList("pd-profunlock-badges-row");

            string pillarGlyph = prof.Group == ArcanaProfessionGroup.Ordem
                ? "✦ "
                : (prof.Group == ArcanaProfessionGroup.Equilibrio ? "✦ " : "● ");
            var pillarPill = new Label(pillarGlyph + ArcanaProfessionCatalog.GroupTitlePt(prof.Group).ToUpperInvariant());
            pillarPill.AddToClassList("pd-profunlock-pillar-pill");
            pillarPill.style.color = pillarCol;
            pillarPill.style.borderTopColor = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.72f);
            pillarPill.style.borderBottomColor = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.72f);
            pillarPill.style.borderLeftColor = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.72f);
            pillarPill.style.borderRightColor = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.72f);
            pillarPill.style.backgroundColor = new Color(pillarCol.r * 0.18f, pillarCol.g * 0.18f, pillarCol.b * 0.18f, 0.88f);
            badgesRow.Add(pillarPill);

            var tierPill = new Label($"★ {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier).ToUpperInvariant()} · GRAU {prof.UnlockTier}");
            tierPill.AddToClassList("pd-profunlock-tier-pill");
            badgesRow.Add(tierPill);

            var arcanaPill = new Label($"ARCANO {ArcanaProfessionCatalog.ToRomanArcana(def.ArcanaNumber)}");
            arcanaPill.AddToClassList("pd-profunlock-arcana-pill");
            badgesRow.Add(arcanaPill);

            var classHeader = new Label(def.Name.ToUpperInvariant());
            classHeader.AddToClassList("pd-profunlock-title");

            titleStack.Add(badgesRow);
            titleStack.Add(classHeader);

            var closeBtn = new Button(CloseProfessionUnlockModal)
            {
                name = "profession_unlock_popup_close_btn",
                text = "✕ FECHAR [ESC]"
            };
            closeBtn.AddToClassList("pd-profunlock-btn-close");
            var closeTex = Resources.Load<Texture2D>(ProfUnlockBtnCloseResource);
            if (closeTex != null)
                closeBtn.style.backgroundImage = new StyleBackground(closeTex);

            topRow.Add(titleStack);
            topRow.Add(closeBtn);
            modal.Add(topRow);

            // Divisor ornamental dourado com gema central
            var divider = new VisualElement { pickingMode = PickingMode.Ignore };
            divider.AddToClassList("pd-profunlock-divider");
            var divLeft = new VisualElement { pickingMode = PickingMode.Ignore };
            divLeft.AddToClassList("pd-profunlock-divider-line");
            var divGem = new VisualElement { pickingMode = PickingMode.Ignore };
            divGem.AddToClassList("pd-profunlock-divider-gem");
            var divRight = new VisualElement { pickingMode = PickingMode.Ignore };
            divRight.AddToClassList("pd-profunlock-divider-line");
            divider.Add(divLeft);
            divider.Add(divGem);
            divider.Add(divRight);
            modal.Add(divider);

            // 3) Corpo em 2 colunas: [Esquerda: Relicário da Silhueta com Aura GPU Fluindo] | [Direita: Lore & Requisitos]
            var contentRow = new VisualElement();
            contentRow.AddToClassList("pd-profunlock-body");

            var silCol = new VisualElement { name = "profession_unlock_popup_silhouette_panel" };

            var silClip = new VisualElement { pickingMode = PickingMode.Ignore };
            silClip.AddToClassList("pd-profunlock-sil-clip");

            var silTex = LoadProfessionSilhouetteTexture(classId);
            if (silTex != null)
            {
                var silImg = new Image
                {
                    name = "profession_unlock_popup_silhouette",
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                silImg.AddToClassList("pd-profunlock-sil-image");
                BindAnimatedSilhouetteAura(silImg, silTex, pillarCol);
                silClip.Add(silImg);
            }
            silCol.Add(silClip);

            var shrineFrame = new VisualElement
            {
                name = "profession_unlock_popup_shrine_frame",
                pickingMode = PickingMode.Ignore
            };
            shrineFrame.AddToClassList("pd-profunlock-shrine-frame");
            var shrineTex = Resources.Load<Texture2D>(ProfSilhouetteShrineFrameResource);
            if (shrineTex != null)
                shrineFrame.style.backgroundImage = new StyleBackground(shrineTex);
            silCol.Add(shrineFrame);

            var silPlaque = new VisualElement { pickingMode = PickingMode.Ignore };
            silPlaque.AddToClassList("pd-profunlock-locked-plaque");
            var silTitle = new Label(eval.CanClaimUnlock ? "✦ PRONTA PARA DESBLOQUEAR" : "MODELO 3D BLOQUEADO") { pickingMode = PickingMode.Ignore };
            silTitle.AddToClassList("pd-profunlock-locked-title");
            if (eval.CanClaimUnlock)
                silTitle.style.color = EmeraldGlow;
            var silSub = new Label(eval.CanClaimUnlock ? "Resgate abaixo para revelar o 3D" : "Desbloqueie para revelar o 3D") { pickingMode = PickingMode.Ignore };
            silSub.AddToClassList("pd-profunlock-locked-sub");
            silPlaque.Add(silTitle);
            silPlaque.Add(silSub);
            silCol.Add(silPlaque);
            contentRow.Add(silCol);

            var rightInfoCol = new VisualElement();
            rightInfoCol.AddToClassList("pd-profunlock-right-col");

            // Cartão de Lore / Identidade Cósmica da Profissão
            var loreCard = new VisualElement { name = "profession_unlock_popup_lore_card" };
            loreCard.AddToClassList("pd-profunlock-lore-card");
            loreCard.style.borderLeftColor = pillarCol;

            var roleKicker = new Label(prof.RoleTitlePt.ToUpperInvariant());
            roleKicker.AddToClassList("pd-profunlock-role-kicker");
            roleKicker.style.color = Color.Lerp(pillarCol, Color.white, 0.35f);

            var loreLbl = new Label(def.CosmicOrigin);
            loreLbl.AddToClassList("pd-profunlock-lore-text");

            loreCard.Add(roleKicker);
            loreCard.Add(loreLbl);
            rightInfoCol.Add(loreCard);

            // Bloco Principal: COMO DESBLOQUEAR ESTA PROFISSÃO
            var reqBox = new VisualElement { name = "profession_unlock_popup_requirements" };

            int doneReqs = 0;
            int totalReqs = eval.Requirements != null ? eval.Requirements.Count : 0;
            for (int i = 0; i < totalReqs; i++)
            {
                if (eval.Requirements[i].Satisfied)
                    doneReqs++;
            }

            var reqHdr = new VisualElement();
            reqHdr.AddToClassList("pd-profunlock-req-hdr");

            var lockTitle = new Label("COMO DESBLOQUEAR ESTA PROFISSÃO");
            lockTitle.AddToClassList("pd-profunlock-req-title");

            var reqCounter = new Label(eval.CanClaimUnlock ? "✦ PRONTA P/ DESBLOQUEAR" : $"{doneReqs}/{totalReqs} CONCLUÍDOS");
            reqCounter.AddToClassList("pd-profunlock-req-counter");
            if (eval.CanClaimUnlock)
                reqCounter.style.color = EmeraldGlow;

            reqHdr.Add(lockTitle);
            reqHdr.Add(reqCounter);
            reqBox.Add(reqHdr);

            if (eval.TrialQuest != null)
            {
                var qDesc = new Label(eval.TrialQuest.Description);
                qDesc.AddToClassList("pd-profunlock-trial-desc");
                reqBox.Add(qDesc);

                float pct = eval.TrialRequired > 0 ? Mathf.Clamp01((float)eval.TrialProgress / eval.TrialRequired) : 0f;
                int pctInt = Mathf.RoundToInt(pct * 100f);

                var progRow = new VisualElement();
                progRow.AddToClassList("pd-profunlock-progress-row");

                var progTrack = new VisualElement();
                progTrack.AddToClassList("pd-profunlock-progress-track");

                var progFill = new VisualElement();
                progFill.AddToClassList("pd-profunlock-progress-fill");
                progFill.style.width = Length.Percent(pct * 100f);
                if (eval.CanClaimUnlock)
                    progFill.style.backgroundColor = EmeraldGlow;
                progTrack.Add(progFill);

                var progLbl = new Label($"{eval.TrialProgress} / {eval.TrialRequired} · {pctInt}%");
                progLbl.AddToClassList("pd-profunlock-progress-lbl");

                progRow.Add(progTrack);
                progRow.Add(progLbl);
                reqBox.Add(progRow);
            }

            for (int i = 0; i < totalReqs; i++)
            {
                var req = eval.Requirements[i];
                var rCard = new VisualElement();
                rCard.AddToClassList("pd-profunlock-req-card");
                if (req.Satisfied)
                    rCard.AddToClassList("pd-profunlock-req-card--done");

                var rLeft = new VisualElement();
                rLeft.AddToClassList("pd-profunlock-req-left");

                var mark = new Label(req.Satisfied ? "✓" : "✕");
                mark.AddToClassList("pd-profunlock-req-orb");

                var txt = new Label(req.LabelPt);
                txt.AddToClassList("pd-profunlock-req-text");

                var statePill = new Label(req.Satisfied ? "CONCLUÍDO" : "PENDENTE");
                statePill.AddToClassList("pd-profunlock-req-state");

                rLeft.Add(mark);
                rLeft.Add(txt);
                rCard.Add(rLeft);
                rCard.Add(statePill);
                reqBox.Add(rCard);
            }

            rightInfoCol.Add(reqBox);
            contentRow.Add(rightInfoCol);
            modal.Add(contentRow);

            // 4) Rodapé de ações com botões AAA exclusivos (sem botão 3D enquanto bloqueada!)
            var footerBtns = new VisualElement();
            footerBtns.AddToClassList("pd-profunlock-footer");

            var goldBtnTex = Resources.Load<Texture2D>(ProfUnlockBtnGoldResource);
            if (eval.Readiness == ArcanaUnlockReadiness.ReadyToClaim)
            {
                var claimBtn = new Button(() => TryClaimOrUnlockProfession(classId))
                {
                    name = "profession_popup_claim_unlock_btn",
                    text = "✦ RESGATAR E DESBLOQUEAR CLASSE"
                };
                claimBtn.AddToClassList("pd-profunlock-btn-gold");
                if (goldBtnTex != null)
                    claimBtn.style.backgroundImage = new StyleBackground(goldBtnTex);
                claimBtn.style.color = CosmicTheme.Hex(0xE8FFF4);
                SetBorderColor(claimBtn.style, EmeraldGlow);
                footerBtns.Add(claimBtn);
            }
            else if (eval.Readiness == ArcanaUnlockReadiness.TrialAvailable && eval.TrialQuest != null)
            {
                var trialDef = eval.TrialQuest;
                var acceptBtn = new Button(() => AcceptProfessionTrialQuest(trialDef))
                {
                    name = "profession_popup_accept_trial_btn",
                    text = "✦ ACEITAR PROVAÇÃO DE DESBLOQUEIO"
                };
                acceptBtn.AddToClassList("pd-profunlock-btn-gold");
                if (goldBtnTex != null)
                    acceptBtn.style.backgroundImage = new StyleBackground(goldBtnTex);
                footerBtns.Add(acceptBtn);
            }
            else if (eval.Readiness == ArcanaUnlockReadiness.TrialInProgress && eval.TrialQuest != null)
            {
                var trialDef = eval.TrialQuest;
                var trackBtn = new Button(() => TrackProfessionTrialQuest(trialDef))
                {
                    name = "profession_popup_track_trial_btn",
                    text = $"● EM ANDAMENTO ({eval.TrialProgress}/{eval.TrialRequired}) · RASTREAR"
                };
                trackBtn.AddToClassList("pd-profunlock-btn-gold");
                if (goldBtnTex != null)
                    trackBtn.style.backgroundImage = new StyleBackground(goldBtnTex);
                footerBtns.Add(trackBtn);
            }
            else if (!string.IsNullOrEmpty(eval.BlockingReasonPt))
            {
                var blockerPill = new Label($"✕ {eval.BlockingReasonPt}") { name = "profession_popup_blocker_pill" };
                blockerPill.style.fontSize = 12;
                blockerPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                blockerPill.style.color = CosmicTheme.Hex(0xFFB38A);
                blockerPill.style.backgroundColor = new Color(0.18f, 0.08f, 0.06f, 0.90f);
                blockerPill.style.paddingLeft = 12;
                blockerPill.style.paddingRight = 12;
                blockerPill.style.paddingTop = 8;
                blockerPill.style.paddingBottom = 8;
                blockerPill.style.marginRight = 10;
                blockerPill.style.whiteSpace = WhiteSpace.Normal;
                blockerPill.style.flexShrink = 1;
                SetBorderWidth(blockerPill.style, 1f);
                SetBorderColor(blockerPill.style, new Color(1.0f, 0.48f, 0.34f, 0.65f));
                SetBorderRadius(blockerPill.style, 6f);
                footerBtns.Add(blockerPill);
            }

            var inspectDetailsBtn = new Button(() => OpenProfessionDetail(classId))
            {
                name = "profession_popup_inspect_btn",
                text = "✦ VER ATRIBUTOS E HABILIDADES"
            };
            inspectDetailsBtn.AddToClassList("pd-profunlock-btn-primary");
            var primaryBtnTex = Resources.Load<Texture2D>(ProfUnlockBtnPrimaryResource);
            if (primaryBtnTex != null)
                inspectDetailsBtn.style.backgroundImage = new StyleBackground(primaryBtnTex);
            footerBtns.Add(inspectDetailsBtn);

            modal.Add(footerBtns);

            // 5) Moldura Ornada Alada + Astrolábio por cima das bordas do card (100% click-through)
            var frameArt = new VisualElement
            {
                name = "profession_unlock_popup_frame_art",
                pickingMode = PickingMode.Ignore
            };
            frameArt.AddToClassList("pd-profunlock-frame-art");
            var modalFrameTex = Resources.Load<Texture2D>(ProfUnlockModalFrameResource);
            if (modalFrameTex != null)
                frameArt.style.backgroundImage = new StyleBackground(modalFrameTex);
            modal.Add(frameArt);

            backdrop.Add(modal);
            return backdrop;
        }

        private static VisualElement CreateFooterMiniStatBar(string label, Color barColor, out VisualElement fillEl)
        {
            var wrap = new VisualElement();
            wrap.style.flexDirection = FlexDirection.Row;
            wrap.style.alignItems = Align.Center;
            wrap.style.marginRight = 14;

            var lbl = new Label(label);
            lbl.style.fontSize = 11.5f;
            lbl.style.color = CosmicTheme.TextMuted;
            lbl.style.marginRight = 6;

            var track = new VisualElement();
            track.style.width = 64;
            track.style.height = 6;
            track.style.backgroundColor = new Color(0.05f, 0.08f, 0.16f, 0.90f);
            SetBorderRadius(track.style, 3f);
            track.style.overflow = Overflow.Hidden;

            fillEl = new VisualElement();
            fillEl.style.height = Length.Percent(100);
            fillEl.style.width = Length.Percent(50);
            fillEl.style.backgroundColor = barColor;
            SetBorderRadius(fillEl.style, 3f);
            track.Add(fillEl);

            wrap.Add(lbl);
            wrap.Add(track);
            return wrap;
        }

        // =========================================================================
        // TELA 2: CÂMARA DE INSPEÇÃO 3D (CENTRO) + RODA RADAR HEXAGONAL (DIREITA)
        // =========================================================================
        private void BuildProfessionDetailView(VisualElement host, string classId)
        {
            var prof = ArcanaProfessionCatalog.GetProfile(classId);
            var def = AetherChroniclesCatalog.GetClass(classId);
            if (prof == null || def == null)
            {
                BuildProfessionsMuralView(host);
                return;
            }

            var sideQuests = GetActiveSideQuestsState();
            int chapter = GetCurrentStoryChapterIndex();
            bool devOverride = DevModeController.IsDevModeEnabled;
            var eval = ArcanaProfessionCatalog.EvaluateUnlock(classId, sideQuests, _unit, chapter, devOverride);
            bool isCurrentActive = _unit != null && string.Equals(_unit.ArcanaClassId, classId, StringComparison.OrdinalIgnoreCase);
            Color pillarCol = GetProfessionGroupColor(prof.Group);

            // Regra: o modelo 3D REAL só é carregado e exibido quando a classe já estiver DESBLOQUEADA!
            // Enquanto estiver bloqueada, oculta o palco 3D e exibe a silhueta oficial da classe no centro.
            if (eval.IsUnlocked)
            {
                PreviewClassOnHeroStage(classId);
            }
            else
            {
                RestoreHeroStageToActiveUnitIfNeeded();
                _heroStage?.SetStageVisible(false);
                _professionDetail3DImage = null;
            }

            var root = new VisualElement { name = "profession_detail_root" };
            root.style.flexDirection = FlexDirection.Column;
            root.style.flexGrow = 1;
            root.style.flexShrink = 1;
            root.style.minHeight = 0;
            root.style.position = Position.Relative;
            root.style.overflow = Overflow.Hidden;
            CosmicSkin.Attach(root, CosmicSurface.Panel, pillarCol).Chamfer = 12f;
            SetPadding(root.style, 10f);

            // Fundo da Câmara Cósmica (plug-and-play Flow)
            var chamberBg = new VisualElement { name = "profession_chamber_bg", pickingMode = PickingMode.Ignore };
            chamberBg.style.position = Position.Absolute;
            chamberBg.style.left = 0; chamberBg.style.top = 0; chamberBg.style.right = 0; chamberBg.style.bottom = 0;
            var chamberTex = Resources.Load<Texture2D>(ProfArtRoot + "bg_profession_chamber")
                             ?? Resources.Load<Texture2D>("Textures/UI/panels/bg_classes_sanctuary");
            if (chamberTex != null)
            {
                chamberBg.style.backgroundImage = new StyleBackground(chamberTex);
                chamberBg.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                chamberBg.style.opacity = 0.52f;
            }
            root.Add(chamberBg);

            // Header padrão + Botão Voltar + Badge de Status
            var backBtn = new Button(CloseProfessionDetail)
            {
                name = "profession_back_to_mural_btn",
                text = "◂  VOLTAR AO MURAL"
            };
            backBtn.AddToClassList("pd-btn-secondary");
            backBtn.style.height = 34;
            backBtn.style.paddingLeft = 14;
            backBtn.style.paddingRight = 14;
            backBtn.style.fontSize = 12;
            backBtn.style.unityFontStyleAndWeight = FontStyle.Bold;

            string statusText;
            Color statusCol;
            if (isCurrentActive)
            {
                statusText = "PROFISSÃO ATIVA";
                statusCol = CosmicTheme.Gold;
            }
            else if (eval.IsUnlocked)
            {
                statusText = $"DESBLOQUEADA · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}";
                statusCol = EmeraldGlow;
            }
            else if (eval.CanClaimUnlock)
            {
                statusText = $"✦ PRONTA P/ DESBLOQUEAR · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}";
                statusCol = EmeraldGlow;
            }
            else if (eval.Readiness == ArcanaUnlockReadiness.TrialInProgress)
            {
                statusText = $"EM PROVAÇÃO ({eval.TrialProgress}/{eval.TrialRequired}) · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}";
                statusCol = CosmicTheme.Hex(0xFFB84D);
            }
            else if (eval.Readiness == ArcanaUnlockReadiness.TrialAvailable)
            {
                statusText = $"PROVAÇÃO DISPONÍVEL · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}";
                statusCol = EquilibrioConstColor;
            }
            else
            {
                statusText = $"BLOQUEADA · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}";
                statusCol = CosmicTheme.Hex(0xFF8A65);
            }
            var statusChip = CosmicUi.Badge(statusText, statusCol, out _, size: 11);

            root.Add(BuildProfessionsStandardHeader(backBtn, statusChip));

            // Corpo Principal em 3 Colunas: [Esquerda: Lore & Desbloqueio/Ativar] | [Centro: 3D (se liberada) ou Silhueta + 5 Habilidades] | [Direita: Roda Radar Hexagonal]
            var body = new VisualElement { name = "profession_detail_body" };
            body.style.flexDirection = FlexDirection.Row;
            body.style.alignItems = Align.Stretch;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;

            _professionSkillHoverModal = BuildProfessionSkillHoverModalHost(pillarCol);

            body.Add(BuildProfessionLeftColumn(prof, def, eval, pillarCol, isCurrentActive));
            body.Add(BuildProfessionCenter3DColumn(prof, def, pillarCol, eval.IsUnlocked));
            body.Add(BuildProfessionRightRadarColumn(prof, def, pillarCol));

            root.Add(body);
            root.Add(_professionSkillHoverModal);
            host.Add(root);
        }

        private VisualElement BuildProfessionLeftColumn(
            ArcanaProfessionProfile prof,
            ArcanaClassDefinition def,
            ArcanaUnlockEvaluation eval,
            Color pillarCol,
            bool isCurrentActive)
        {
            var col = new VisualElement { name = "profession_detail_left_col" };
            col.style.flexDirection = FlexDirection.Column;
            col.style.justifyContent = Justify.SpaceBetween;
            col.style.flexGrow = 0.92f;
            col.style.flexShrink = 1;
            col.style.flexBasis = 0;
            col.style.minWidth = 280;
            col.style.marginRight = 12;

            var scroll = CreateTabScroll(col);
            scroll.style.paddingRight = 4;

            // Card de Identidade & Lore
            var loreCard = CreateProfessionPanelCard(pillarCol, "profession_lore_card", withLoreFrame: true);
            loreCard.style.marginBottom = 10;

            var pillarLbl = new Label($"{ArcanaProfessionCatalog.GroupTitlePt(prof.Group)}  ·  {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)} (GRAU {prof.UnlockTier})");
            pillarLbl.style.fontSize = 11;
            pillarLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            pillarLbl.style.letterSpacing = 1.4f;
            pillarLbl.style.color = pillarCol;
            pillarLbl.style.marginBottom = 4;
            ApplyReadableTextShadow(pillarLbl);

            var roleLbl = new Label(prof.RoleTitlePt);
            roleLbl.style.fontSize = 16;
            roleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            roleLbl.style.color = CosmicTheme.TextTitle;
            roleLbl.style.marginBottom = 6;
            ApplyReadableTextShadow(roleLbl);

            var originLbl = new Label(def.CosmicOrigin);
            originLbl.style.fontSize = 12.5f;
            originLbl.style.color = CosmicTheme.Hex(0xDCE8FA);
            originLbl.style.whiteSpace = WhiteSpace.Normal;
            originLbl.style.marginBottom = 10;
            ApplyReadableTextShadow(originLbl);

            loreCard.Add(pillarLbl);
            loreCard.Add(roleLbl);
            loreCard.Add(originLbl);

            if (def.AllowedEquipment != null && def.AllowedEquipment.Length > 0)
            {
                var eqTitle = new Label("ARMAMENTOS E TRAJES COMPATÍVEIS");
                eqTitle.style.fontSize = 10;
                eqTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                eqTitle.style.letterSpacing = 1.1f;
                eqTitle.style.color = CosmicTheme.Gold;
                eqTitle.style.marginBottom = 3;
                ApplyReadableTextShadow(eqTitle);

                var eqList = new Label(string.Join(" · ", def.AllowedEquipment));
                eqList.style.fontSize = 11.5f;
                eqList.style.color = CosmicTheme.Hex(0xC8D8EC);
                eqList.style.whiteSpace = WhiteSpace.Normal;
                ApplyReadableTextShadow(eqList);

                loreCard.Add(eqTitle);
                loreCard.Add(eqList);
            }
            scroll.Add(loreCard);

            // Card de Desbloqueio (se bloqueada) OU Pronto para Ativar (se desbloqueada)
            if (!eval.IsUnlocked)
            {
                Color lockAccent = eval.CanClaimUnlock ? EmeraldGlow : CosmicTheme.Hex(0xFF8A5B);
                var lockCard = CreateProfessionPanelCard(lockAccent, "profession_unlock_requirements_card", withLoreFrame: true);
                lockCard.style.marginBottom = 10;

                var lockHeader = new Label(eval.CanClaimUnlock ? "✦ PRONTA PARA DESBLOQUEAR" : "COMO DESBLOQUEAR ESTA PROFISSÃO");
                lockHeader.style.fontSize = 13;
                lockHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
                lockHeader.style.letterSpacing = 1.2f;
                lockHeader.style.color = eval.CanClaimUnlock ? EmeraldGlow : CosmicTheme.Hex(0xFFB37A);
                lockHeader.style.marginBottom = 8;
                ApplyReadableTextShadow(lockHeader);
                lockCard.Add(lockHeader);

                if (eval.TrialQuest != null)
                {
                    var qDesc = new Label(eval.TrialQuest.Description);
                    qDesc.style.fontSize = 12;
                    qDesc.style.color = CosmicTheme.Hex(0xE8F0FC);
                    qDesc.style.whiteSpace = WhiteSpace.Normal;
                    qDesc.style.marginBottom = 8;
                    ApplyReadableTextShadow(qDesc);
                    lockCard.Add(qDesc);

                    // Barra de progresso da Provação
                    float pct = eval.TrialRequired > 0 ? Mathf.Clamp01((float)eval.TrialProgress / eval.TrialRequired) : 0f;
                    var progTrack = new VisualElement();
                    progTrack.style.height = 8;
                    progTrack.style.width = Length.Percent(100);
                    progTrack.style.backgroundColor = new Color(0.06f, 0.08f, 0.14f, 0.92f);
                    SetBorderRadius(progTrack.style, 4f);
                    progTrack.style.overflow = Overflow.Hidden;
                    progTrack.style.marginBottom = 10;
                    var progFill = new VisualElement();
                    progFill.style.height = Length.Percent(100);
                    progFill.style.width = Length.Percent(pct * 100f);
                    progFill.style.backgroundColor = eval.CanClaimUnlock ? EmeraldGlow : CosmicTheme.Hex(0xFFB35C);
                    progTrack.Add(progFill);
                    lockCard.Add(progTrack);
                }

                for (int i = 0; i < eval.Requirements.Count; i++)
                {
                    var req = eval.Requirements[i];
                    var reqRow = new VisualElement();
                    reqRow.style.flexDirection = FlexDirection.Row;
                    reqRow.style.alignItems = Align.FlexStart;
                    reqRow.style.marginBottom = 6;

                    var mark = new Label(req.Satisfied ? "✓" : "✕");
                    mark.style.fontSize = 13;
                    mark.style.unityFontStyleAndWeight = FontStyle.Bold;
                    mark.style.color = req.Satisfied ? EmeraldGlow : CosmicTheme.Hex(0xFF8A65);
                    mark.style.marginRight = 8;
                    mark.style.flexShrink = 0;
                    ApplyReadableTextShadow(mark);

                    var txt = new Label(req.LabelPt);
                    txt.style.fontSize = 12;
                    txt.style.color = req.Satisfied ? CosmicTheme.Hex(0xA8F0C4) : CosmicTheme.Hex(0xF0F5FF);
                    txt.style.whiteSpace = WhiteSpace.Normal;
                    txt.style.flexShrink = 1;
                    ApplyReadableTextShadow(txt);

                    reqRow.Add(mark);
                    reqRow.Add(txt);
                    lockCard.Add(reqRow);
                }

                // Ação contextual honesta conforme ArcanaUnlockReadiness
                if (eval.Readiness == ArcanaUnlockReadiness.ReadyToClaim)
                {
                    var claimBtn = new Button(() => TryClaimOrUnlockProfession(prof.ClassId))
                    {
                        name = "profession_claim_unlock_btn",
                        text = "✦ RESGATAR E DESBLOQUEAR CLASSE"
                    };
                    claimBtn.style.height = 40;
                    claimBtn.style.marginTop = 8;
                    claimBtn.style.fontSize = 12;
                    claimBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                    claimBtn.style.color = CosmicTheme.Hex(0xE8FFF4);
                    claimBtn.style.backgroundColor = new Color(0.04f, 0.28f, 0.20f, 0.96f);
                    SetBorderWidth(claimBtn.style, 1.6f);
                    SetBorderColor(claimBtn.style, EmeraldGlow);
                    SetBorderRadius(claimBtn.style, 6f);
                    lockCard.Add(claimBtn);
                }
                else if (eval.Readiness == ArcanaUnlockReadiness.TrialAvailable && eval.TrialQuest != null)
                {
                    var trialDef = eval.TrialQuest;
                    var acceptBtn = new Button(() => AcceptProfessionTrialQuest(trialDef))
                    {
                        name = "profession_accept_trial_btn",
                        text = "✦ ACEITAR PROVAÇÃO DE DESBLOQUEIO"
                    };
                    acceptBtn.style.height = 38;
                    acceptBtn.style.marginTop = 8;
                    acceptBtn.style.fontSize = 12;
                    acceptBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                    acceptBtn.style.color = CosmicTheme.Hex(0xFFF3D4);
                    acceptBtn.style.backgroundColor = new Color(0.28f, 0.14f, 0.05f, 0.94f);
                    SetBorderWidth(acceptBtn.style, 1.4f);
                    SetBorderColor(acceptBtn.style, CosmicTheme.Hex(0xFFB35C));
                    SetBorderRadius(acceptBtn.style, 6f);
                    lockCard.Add(acceptBtn);
                }
                else if (eval.Readiness == ArcanaUnlockReadiness.TrialInProgress && eval.TrialQuest != null)
                {
                    var trialDef = eval.TrialQuest;
                    var trackBtn = new Button(() => TrackProfessionTrialQuest(trialDef))
                    {
                        name = "profession_track_trial_btn",
                        text = $"● EM ANDAMENTO ({eval.TrialProgress}/{eval.TrialRequired}) · RASTREAR"
                    };
                    trackBtn.style.height = 38;
                    trackBtn.style.marginTop = 8;
                    trackBtn.style.fontSize = 11.5f;
                    trackBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                    trackBtn.style.color = CosmicTheme.Hex(0xFFE5A4);
                    trackBtn.style.backgroundColor = new Color(0.24f, 0.15f, 0.04f, 0.94f);
                    SetBorderWidth(trackBtn.style, 1.4f);
                    SetBorderColor(trackBtn.style, CosmicTheme.Hex(0xFFB84D));
                    SetBorderRadius(trackBtn.style, 6f);
                    lockCard.Add(trackBtn);
                }
                else if (!string.IsNullOrEmpty(eval.BlockingReasonPt))
                {
                    var blockerLbl = new Label($"✕ {eval.BlockingReasonPt}") { name = "profession_detail_blocker_pill" };
                    blockerLbl.style.marginTop = 8;
                    blockerLbl.style.fontSize = 11.5f;
                    blockerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    blockerLbl.style.color = CosmicTheme.Hex(0xFFB38A);
                    blockerLbl.style.backgroundColor = new Color(0.18f, 0.08f, 0.06f, 0.90f);
                    blockerLbl.style.paddingLeft = 10;
                    blockerLbl.style.paddingRight = 10;
                    blockerLbl.style.paddingTop = 7;
                    blockerLbl.style.paddingBottom = 7;
                    blockerLbl.style.whiteSpace = WhiteSpace.Normal;
                    SetBorderWidth(blockerLbl.style, 1f);
                    SetBorderColor(blockerLbl.style, new Color(1.0f, 0.48f, 0.34f, 0.65f));
                    SetBorderRadius(blockerLbl.style, 6f);
                    lockCard.Add(blockerLbl);
                }

                scroll.Add(lockCard);
            }
            else
            {
                var readyCard = CreateProfessionPanelCard(EmeraldGlow, "profession_unlocked_card", withLoreFrame: true);
                readyCard.style.marginBottom = 10;

                var okTitle = new Label(isCurrentActive ? "PROFISSÃO EQUIPADA NO HERÓI" : "PROFISSÃO DESBLOQUEADA");
                okTitle.style.fontSize = 13;
                okTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                okTitle.style.letterSpacing = 1.1f;
                okTitle.style.color = isCurrentActive ? CosmicTheme.Gold : EmeraldGlow;
                okTitle.style.marginBottom = 6;

                var okDesc = new Label(isCurrentActive
                    ? "Seu herói já está canalizando esta linhagem arcana com todos os seus atributos base e habilidades."
                    : "Você cumpriu os requisitos desta classe. Ao ativar, os atributos base do herói e a árvore de habilidades serão atualizados imediatamente.");
                okDesc.style.fontSize = 12;
                okDesc.style.color = CosmicTheme.Hex(0xD2E2F5);
                okDesc.style.whiteSpace = WhiteSpace.Normal;

                readyCard.Add(okTitle);
                readyCard.Add(okDesc);
                scroll.Add(readyCard);
            }

            // Botão de ação principal fixo na base da coluna esquerda
            _professionActivateBtnFx = null;
            var actionBtn = new Button(() =>
            {
                if (eval.CanClaimUnlock)
                {
                    TryClaimOrUnlockProfession(prof.ClassId);
                    return;
                }
                if (!eval.IsUnlocked)
                {
                    string reason = !string.IsNullOrEmpty(eval.BlockingReasonPt)
                        ? eval.BlockingReasonPt
                        : "Conclua os requisitos listados acima para desbloquear esta profissão.";
                    _feedback?.ShowToast(reason, CombatFeedbackStyle.NormalDamage, 2.2f);
                    return;
                }
                if (isCurrentActive) return;
                ActivateProfessionForHero(prof.ClassId);
            })
            {
                name = "profession_activate_btn",
                text = isCurrentActive
                    ? "★  PROFISSÃO ATIVA"
                    : (eval.IsUnlocked
                        ? "ATIVAR ESTA PROFISSÃO"
                        : (eval.CanClaimUnlock ? "✦ RESGATAR E DESBLOQUEAR" : "BLOQUEADA — VER REQUISITOS"))
            };
            actionBtn.style.height = 46;
            actionBtn.style.flexShrink = 0;
            actionBtn.style.marginTop = 8;
            actionBtn.style.fontSize = 14;
            actionBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            actionBtn.style.letterSpacing = 1.4f;
            SetBorderRadius(actionBtn.style, 8.5f);
            SetBorderWidth(actionBtn.style, 1.8f);
            if (isCurrentActive)
            {
                actionBtn.style.color = CosmicTheme.Hex(0xFFE7A4);
                actionBtn.style.backgroundColor = new Color(0.18f, 0.14f, 0.05f, 0.90f);
                SetBorderColor(actionBtn.style, CosmicTheme.Gold);
            }
            else if (eval.IsUnlocked)
            {
                actionBtn.AddToClassList("pd-prof-activate-qlm");
                actionBtn.AddToClassList("pd-tw-btn");
                actionBtn.AddToClassList(SolidTextBackdrop.SkipClass);
                actionBtn.style.backgroundColor = new Color(0.02f, 0.16f, 0.17f, 1f);
                actionBtn.style.paddingLeft = 0;
                actionBtn.style.paddingRight = 0;
                actionBtn.style.paddingTop = 0;
                actionBtn.style.paddingBottom = 0;
                _professionActivateBtnFx = QuantumLiquidMetalButtonFx.Attach(actionBtn, QuantumLiquidMetalTheme.Aqua);
                if (_professionActivateBtnFx?.Label != null)
                {
                    _professionActivateBtnFx.Label.style.fontSize = 14;
                    _professionActivateBtnFx.Label.style.unityFontStyleAndWeight = FontStyle.Bold;
                    _professionActivateBtnFx.Label.style.letterSpacing = 1.8f;
                    _professionActivateBtnFx.Label.style.color = new Color(0.96f, 1.00f, 0.99f, 1f);
                }
                _professionActivateBtnFx?.SetActive(true);
            }
            else if (eval.CanClaimUnlock)
            {
                actionBtn.style.color = CosmicTheme.Hex(0xE8FFF4);
                actionBtn.style.backgroundColor = new Color(0.04f, 0.28f, 0.20f, 0.96f);
                SetBorderColor(actionBtn.style, EmeraldGlow);
            }
            else
            {
                actionBtn.style.color = CosmicTheme.Hex(0xB8C4D4);
                actionBtn.style.backgroundColor = new Color(0.10f, 0.11f, 0.16f, 0.88f);
                SetBorderColor(actionBtn.style, new Color(0.45f, 0.50f, 0.62f, 0.50f));
            }
            col.Add(actionBtn);
            return col;
        }

        // ---- Palco 3D da Seleção de Classe: geometria proporcional à caixa (aspecto do RT = 1024x1280) ----
        // Pés do herói no RT: Hero3DInspectionStage.FeetViewportFromTop (0,755 do topo). A arte do pedestal
        // (pedestal_profession_holo.png, 640x640) tem o centro do disco superior em ~(0,50 ; 0,425) da textura e o
        // disco ocupa ~0,60 da largura. Largura do pedestal = 0,92 da caixa -> disco ≈ 0,55 da largura do palco
        // (~2x a largura do herói, que ocupa ~0,25), com os pés exatamente no centro do disco.
        public const float ProfessionStageAspect = (float)Hero3DInspectionStage.StageTextureWidth / Hero3DInspectionStage.StageTextureHeight;
        public const float ProfessionPedestalTexTopCenterY = 0.425f;
        public const float ProfessionStagePedestalWidthFrac = 0.92f;
        public const float ProfessionStagePedestalLeftPct = (1f - ProfessionStagePedestalWidthFrac) * 50f;
        public const float ProfessionStagePedestalWidthPct = ProfessionStagePedestalWidthFrac * 100f;
        // altura (fração da altura da caixa) = largura_px / altura_px_da_caixa = 0,92 * aspecto
        public const float ProfessionStagePedestalHeightFrac = ProfessionStagePedestalWidthFrac * ProfessionStageAspect;
        public const float ProfessionStagePedestalHeightPct = ProfessionStagePedestalHeightFrac * 100f;
        public const float ProfessionStagePedestalTopPct =
            (Hero3DInspectionStage.FeetViewportFromTop - ProfessionPedestalTexTopCenterY * ProfessionStagePedestalHeightFrac) * 100f;
        public const float ProfessionStageRingWidthFrac = 0.90f;
        public const float ProfessionStageRingLeftPct = (1f - ProfessionStageRingWidthFrac) * 50f;
        public const float ProfessionStageRingWidthPct = ProfessionStageRingWidthFrac * 100f;
        public const float ProfessionStageRingHeightFrac = ProfessionStageRingWidthFrac * ProfessionStageAspect;
        public const float ProfessionStageRingHeightPct = ProfessionStageRingHeightFrac * 100f;
        // anel centrado no tronco do herói (~45% da altura do RT)
        public const float ProfessionStageRingTopPct = (0.45f - 0.5f * ProfessionStageRingHeightFrac) * 100f;
        public const float ProfessionStageReservedBottomPx = 38f; // faixa dos botões de girar

        /// <summary>Encaixa a caixa do palco (aspecto do RT) no host, centrada, deixando a faixa dos botões de girar livre.</summary>
        public static Rect ComputeProfessionStageBox(float hostW, float hostH)
        {
            float availH = Mathf.Max(40f, hostH - ProfessionStageReservedBottomPx);
            float w = Mathf.Min(hostW, availH * ProfessionStageAspect);
            float h = w / ProfessionStageAspect;
            float x = (hostW - w) * 0.5f;
            float y = Mathf.Max(0f, (availH - h) * 0.5f);
            return new Rect(x, y, w, h);
        }

        private static void LayoutProfessionStageBox(VisualElement host, VisualElement box)
        {
            if (host == null || box == null) return;
            float hw = host.layout.width, hh = host.layout.height;
            if (float.IsNaN(hw) || float.IsNaN(hh) || hw < 8f || hh < 8f) return;
            Rect r = ComputeProfessionStageBox(hw, hh);
            box.style.left = r.x;
            box.style.top = r.y;
            box.style.width = r.width;
            box.style.height = r.height;
        }


        private VisualElement BuildProfessionCenter3DColumn(
            ArcanaProfessionProfile prof,
            ArcanaClassDefinition def,
            Color pillarCol,
            bool isUnlocked)
        {
            var col = new VisualElement { name = "profession_detail_center_3d_col" };
            col.style.flexDirection = FlexDirection.Column;
            col.style.alignItems = Align.Center;
            col.style.justifyContent = Justify.SpaceBetween;
            col.style.flexGrow = 1.35f;
            col.style.flexShrink = 1;
            col.style.flexBasis = 0;
            col.style.minWidth = 340;
            col.style.minHeight = 0;
            col.style.marginRight = 12;

            // Palco central: 3D ao vivo se DESBLOQUEADA, ou Silhueta Oficial em alta resolução se BLOQUEADA
            var stageHost = new VisualElement { name = "profession_3d_stage_host" };
            stageHost.style.flexGrow = 1;
            stageHost.style.flexShrink = 1;
            stageHost.style.minHeight = 240;
            stageHost.style.width = Length.Percent(100);
            stageHost.style.position = Position.Relative;
            stageHost.style.alignItems = Align.Center;
            stageHost.style.justifyContent = Justify.Center;
            stageHost.style.overflow = Overflow.Hidden;
            stageHost.tooltip = isUnlocked
                ? "Arraste para girar o modelo 3D da profissão"
                : "Modelo 3D bloqueado — desbloqueie esta profissão para revelar o 3D";

            // Caixa do palco com a MESMA proporção do RenderTexture 3D (1024x1280): anel, pedestal e herói ficam todos
            // em coordenadas proporcionais a ela, então os pés (FeetViewportFromTop) sempre caem no centro do disco do
            // pedestal em qualquer resolução/aspecto e para todos os modelos de classe (a câmera enquadra pelo corpo real).
            var stageBox = new VisualElement { name = "profession_3d_stage_box", pickingMode = PickingMode.Ignore };
            stageBox.style.position = Position.Absolute;
            stageHost.Add(stageBox);

            // 1) Anel cósmico luminoso atrás do personagem (centrado no tronco)
            var ringTex = Resources.Load<Texture2D>("Textures/UI/Attributes/hero_pedestal_constellation_ring");
            if (ringTex != null)
            {
                var ringEl = new VisualElement { name = "profession_3d_ring_bg", pickingMode = PickingMode.Ignore };
                ringEl.style.position = Position.Absolute;
                ringEl.style.left = Length.Percent(ProfessionStageRingLeftPct);
                ringEl.style.width = Length.Percent(ProfessionStageRingWidthPct);
                ringEl.style.top = Length.Percent(ProfessionStageRingTopPct);
                ringEl.style.height = Length.Percent(ProfessionStageRingHeightPct);
                ringEl.style.backgroundImage = new StyleBackground(ringTex);
                ringEl.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                ringEl.style.opacity = isUnlocked ? 0.48f : 0.34f;
                stageBox.Add(ringEl);
            }

            // 2) Pedestal holográfico (quando desbloqueada, sob os pés do 3D)
            if (isUnlocked)
            {
                var pedestalBackdrop = new VisualElement { name = "profession_3d_pedestal_bg", pickingMode = PickingMode.Ignore };
                pedestalBackdrop.style.position = Position.Absolute;
                pedestalBackdrop.style.left = Length.Percent(ProfessionStagePedestalLeftPct);
                pedestalBackdrop.style.width = Length.Percent(ProfessionStagePedestalWidthPct);
                pedestalBackdrop.style.top = Length.Percent(ProfessionStagePedestalTopPct);
                pedestalBackdrop.style.height = Length.Percent(ProfessionStagePedestalHeightPct);
                var pedTex = Resources.Load<Texture2D>(ProfArtRoot + "pedestal_profession_holo")
                             ?? Resources.Load<Texture2D>("Textures/UI/panels/bg_hero_pedestal_sidebar");
                if (pedTex != null)
                {
                    pedestalBackdrop.style.backgroundImage = new StyleBackground(pedTex);
                    pedestalBackdrop.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                }
                stageBox.Add(pedestalBackdrop);

                // 3) RenderTexture 3D ao vivo do modelo da classe na frente do anel e sobre o pedestal
                _professionDetail3DImage = new Image { name = "profession_detail_3d_rt" };
                _professionDetail3DImage.scaleMode = ScaleMode.ScaleToFit; // preserva proporção exata do RT 1024x1280 sem espremer
                _professionDetail3DImage.pickingMode = PickingMode.Ignore;
                _professionDetail3DImage.style.position = Position.Absolute;
                _professionDetail3DImage.style.left = 0; _professionDetail3DImage.style.right = 0;
                _professionDetail3DImage.style.top = 0; _professionDetail3DImage.style.bottom = 0;
                if (_heroStage != null && _heroStage.StageTexture != null)
                    _professionDetail3DImage.image = _heroStage.StageTexture;
                stageBox.Add(_professionDetail3DImage);

                // Arrastar com botão esquerdo ou direito para mover a câmera/personagem 3D em qualquer direção
                stageHost.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0 && evt.button != 1) return;
                    _isDraggingProfessionStage = true;
                    _lastProfessionDragX = evt.position.x;
                    _lastProfessionDragY = evt.position.y;
                    stageHost.CapturePointer(evt.pointerId);
                });
                stageHost.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (!_isDraggingProfessionStage || _heroStage == null) return;
                    float dx = evt.position.x - _lastProfessionDragX;
                    float dy = evt.position.y - _lastProfessionDragY;
                    _lastProfessionDragX = evt.position.x;
                    _lastProfessionDragY = evt.position.y;
                    if (Mathf.Abs(dx) > 0.05f || Mathf.Abs(dy) > 0.05f)
                        _heroStage.OrbitCamera(-dx * 0.55f, dy * 0.25f);
                });
                stageHost.RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (!_isDraggingProfessionStage) return;
                    _isDraggingProfessionStage = false;
                    if (stageHost.HasPointerCapture(evt.pointerId))
                        stageHost.ReleasePointer(evt.pointerId);
                });
                // Rolar o scroll do mouse sobre o palco aproxima/afasta o zoom da câmera 3D
                stageHost.RegisterCallback<WheelEvent>(evt =>
                {
                    if (_heroStage == null || Mathf.Approximately(evt.delta.y, 0f)) return;
                    _heroStage.ZoomCamera(evt.delta.y);
                    _professionDetail3DImage?.MarkDirtyRepaint();
                    evt.StopPropagation();
                }, TrickleDown.TrickleDown);

                // Botões discretos de rotação na base do palco 3D
                var rotBar = new VisualElement();
                rotBar.style.position = Position.Absolute;
                rotBar.style.bottom = 6;
                rotBar.style.flexDirection = FlexDirection.Row;
                rotBar.style.alignItems = Align.Center;
                rotBar.style.justifyContent = Justify.Center;
                rotBar.Add(MakeCompactRotateButton("◂ Girar", () => _heroStage?.RotateCharacter(-22f)));
                rotBar.Add(MakeCompactRotateButton("Frente", () => _heroStage?.ResetCameraOrbit()));
                rotBar.Add(MakeCompactRotateButton("Girar ▸", () => _heroStage?.RotateCharacter(22f)));
                stageHost.Add(rotBar);
            }
            else
            {
                // CLASSE BLOQUEADA: 3D rigorosamente oculto — exibe a Silhueta Oficial com Aura GPU Fluindo + Relicário Ornado!
                _professionDetail3DImage = null;

                var silFrame = new VisualElement { name = "profession_detail_silhouette_frame", pickingMode = PickingMode.Ignore };
                silFrame.style.position = Position.Absolute;
                silFrame.style.left = Length.Percent(4);
                silFrame.style.right = Length.Percent(4);
                silFrame.style.top = Length.Percent(2);
                silFrame.style.bottom = Length.Percent(3);
                silFrame.style.overflow = Overflow.Visible;
                silFrame.style.backgroundColor = Color.clear;

                var silClip = new VisualElement { pickingMode = PickingMode.Ignore };
                silClip.style.position = Position.Absolute;
                silClip.style.left = Length.Percent(9);
                silClip.style.right = Length.Percent(9);
                silClip.style.top = Length.Percent(12);
                silClip.style.bottom = Length.Percent(8);
                silClip.style.overflow = Overflow.Hidden;
                silClip.style.backgroundColor = new Color(0.012f, 0.018f, 0.036f, 0.98f);
                SetBorderRadius(silClip.style, 8f);

                var silTex = LoadProfessionSilhouetteTexture(prof.ClassId);
                var silImg = new Image
                {
                    name = "profession_detail_locked_silhouette",
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                silImg.style.position = Position.Absolute;
                silImg.style.left = 0; silImg.style.top = 0; silImg.style.right = 0; silImg.style.bottom = 0;
                BindAnimatedSilhouetteAura(silImg, silTex, GetProfessionGroupColor(prof.Group));
                silClip.Add(silImg);
                silFrame.Add(silClip);

                var detailShrineFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                detailShrineFrame.style.position = Position.Absolute;
                detailShrineFrame.style.left = 0; detailShrineFrame.style.top = 0;
                detailShrineFrame.style.right = 0; detailShrineFrame.style.bottom = 0;
                var detailShrineTex = Resources.Load<Texture2D>(ProfSilhouetteShrineFrameResource);
                if (detailShrineTex != null)
                {
                    detailShrineFrame.style.backgroundImage = new StyleBackground(detailShrineTex);
                    detailShrineFrame.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                }
                silFrame.Add(detailShrineFrame);

                // Cadeado discreto no canto superior direito interno da moldura
                var lockCorner = new VisualElement { pickingMode = PickingMode.Ignore };
                lockCorner.style.position = Position.Absolute;
                lockCorner.style.top = Length.Percent(16);
                lockCorner.style.right = Length.Percent(14);
                lockCorner.style.width = 28;
                lockCorner.style.height = 28;
                lockCorner.style.backgroundColor = new Color(0.02f, 0.03f, 0.07f, 0.88f);
                lockCorner.style.alignItems = Align.Center;
                lockCorner.style.justifyContent = Justify.Center;
                SetBorderRadius(lockCorner.style, 6f);
                SetBorderWidth(lockCorner.style, 1.2f);
                SetBorderColor(lockCorner.style, new Color(CosmicTheme.Gold.r, CosmicTheme.Gold.g, CosmicTheme.Gold.b, 0.72f));
                var lockGlyph = new VisualElement { pickingMode = PickingMode.Ignore };
                lockGlyph.style.width = 18;
                lockGlyph.style.height = 18;
                lockGlyph.generateVisualContent += ctx => PaintMiniPadlock(ctx.painter2D, lockGlyph.contentRect);
                lockCorner.Add(lockGlyph);
                silFrame.Add(lockCorner);

                stageBox.Add(silFrame);

                // Faixa informativa elegante na base do palco (substituindo os controles 3D)
                var lockedBanner = new VisualElement { name = "profession_detail_3d_locked_banner", pickingMode = PickingMode.Ignore };
                lockedBanner.style.position = Position.Absolute;
                lockedBanner.style.bottom = 6;
                lockedBanner.style.flexDirection = FlexDirection.Row;
                lockedBanner.style.alignItems = Align.Center;
                lockedBanner.style.justifyContent = Justify.Center;
                lockedBanner.style.paddingLeft = 14;
                lockedBanner.style.paddingRight = 14;
                lockedBanner.style.paddingTop = 5;
                lockedBanner.style.paddingBottom = 5;
                lockedBanner.style.backgroundColor = new Color(0.03f, 0.04f, 0.09f, 0.92f);
                SetBorderRadius(lockedBanner.style, 6f);
                SetBorderWidth(lockedBanner.style, 1.2f);
                SetBorderColor(lockedBanner.style, new Color(1f, 0.72f, 0.36f, 0.62f));

                var lockTxt = new Label("MODELO 3D BLOQUEADO  ·  DESBLOQUEIE ESTA CLASSE PARA REVELAR O 3D");
                lockTxt.style.fontSize = 10.5f;
                lockTxt.style.unityFontStyleAndWeight = FontStyle.Bold;
                lockTxt.style.letterSpacing = 0.9f;
                lockTxt.style.color = CosmicTheme.Hex(0xFFE7A4);
                ApplyReadableTextShadow(lockTxt);
                lockedBanner.Add(lockTxt);
                stageHost.Add(lockedBanner);
            }

            stageHost.RegisterCallback<GeometryChangedEvent>(_ => LayoutProfessionStageBox(stageHost, stageBox));

            col.Add(stageHost);

            // Base do Centro: Nome + Arcano + 5 Habilidades GRANDES, CENTRALIZADAS e ESPAÇADAS (sem status redundantes!)
            // Ao passar o mouse sobre qualquer habilidade, abre o Modal Flutuante de Alerta explicando tudo que ela faz.
            var baseCard = CreateProfessionPanelCard(pillarCol, "profession_center_skills_bar", withLoreFrame: false);
            CosmicUi.SetPadding(baseCard, 12, 16);
            baseCard.style.width = Length.Percent(100);
            baseCard.style.flexShrink = 0;
            baseCard.style.marginTop = 8;
            baseCard.style.alignItems = Align.Center;

            var nameHeader = new Label($"{def.Name.ToUpperInvariant()} — ARCANO {ArcanaProfessionCatalog.ToRomanArcana(def.ArcanaNumber)}");
            nameHeader.style.fontSize = 19;
            nameHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameHeader.style.letterSpacing = 1.6f;
            nameHeader.style.color = CosmicTheme.Hex(0xFFE9A8);
            nameHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
            nameHeader.style.marginBottom = 2;
            ApplyReadableTextShadow(nameHeader);
            baseCard.Add(nameHeader);

            var hoverHint = new Label("Passe o mouse sobre uma habilidade para ver detalhes completos");
            hoverHint.style.fontSize = 10.5f;
            hoverHint.style.color = CosmicTheme.Hex(0x9FB5D1);
            hoverHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hoverHint.style.marginBottom = 10;
            ApplyReadableTextShadow(hoverHint);
            baseCard.Add(hoverHint);

            // 5 Ícones GRANDES (68×68), CENTRALIZADOS e bem ESPAÇADOS
            var skillsRow = new VisualElement { name = "profession_skills_icons_row" };
            skillsRow.style.flexDirection = FlexDirection.Row;
            skillsRow.style.alignItems = Align.Center;
            skillsRow.style.justifyContent = Justify.Center;
            skillsRow.style.width = Length.Percent(100);
            int skillCount = def.ActiveSkills != null ? Mathf.Min(5, def.ActiveSkills.Count) : 0;
            for (int i = 0; i < skillCount; i++)
            {
                var sk = def.ActiveSkills[i];
                var node = SkillTreeSystem.GetNode(sk.Id);
                Texture2D skTex = ResolveSkillIconTexture(node)
                                  ?? Resources.Load<Texture2D>($"Textures/UI/Skills/{sk.Id}")
                                  ?? Resources.Load<Texture2D>(SkillTreeSystem.ResolveUniqueSkillThumbnailPath(sk.Id));

                var skSlot = new VisualElement { name = "profession_skill_icon_" + sk.Id };
                skSlot.style.width = 68;
                skSlot.style.height = 68;
                skSlot.style.marginLeft = 10;
                skSlot.style.marginRight = 10;
                skSlot.style.backgroundColor = new Color(0.03f, 0.06f, 0.14f, 0.96f);
                SetBorderWidth(skSlot.style, 2.0f);
                Color normalBorder = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.85f);
                SetBorderColor(skSlot.style, normalBorder);
                SetBorderRadius(skSlot.style, 9f);
                skSlot.style.overflow = Overflow.Hidden;

                if (skTex != null)
                {
                    skSlot.style.backgroundImage = new StyleBackground(skTex);
                    skSlot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                }
                else
                {
                    var fallbackLbl = new Label(sk.Name.Length >= 2 ? sk.Name.Substring(0, 2).ToUpperInvariant() : "★");
                    fallbackLbl.style.flexGrow = 1;
                    fallbackLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                    fallbackLbl.style.fontSize = 18;
                    fallbackLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    fallbackLbl.style.color = pillarCol;
                    ApplyReadableTextShadow(fallbackLbl);
                    skSlot.Add(fallbackLbl);
                }

                // Hover: destaca o ícone e abre o Modal Flutuante Cósmico (estilo Text Alert AAA) com tudo sobre a habilidade
                var capturedSk = sk;
                var capturedNode = node;
                var capturedTex = skTex;
                var capturedSlot = skSlot;
                skSlot.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    SetBorderColor(capturedSlot.style, CosmicTheme.Gold);
                    SetBorderWidth(capturedSlot.style, 2.6f);
                    ShowProfessionSkillHoverModal(capturedSk, capturedNode, capturedTex, pillarCol);
                });
                skSlot.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    SetBorderColor(capturedSlot.style, normalBorder);
                    SetBorderWidth(capturedSlot.style, 2.0f);
                    HideProfessionSkillHoverModal();
                });

                skillsRow.Add(skSlot);
            }
            baseCard.Add(skillsRow);
            col.Add(baseCard);
            return col;
        }

        /// <summary>Largura do modal de habilidade: ~54% do painel, entre 460 e 860 px (responsivo).</summary>
        public const float SkillHoverModalWidthPct = 58f;
        public const float SkillHoverModalMinWidth = 460f;
        public const float SkillHoverModalMaxWidth = 980f;

        /// <summary>Lado da arte grande (direita) do modal de habilidade, proporcional ao tamanho do painel.</summary>
        public static float SkillHoverArtSizeFor(float panelWidth)
            => Mathf.Clamp(panelWidth * 0.19f, 170f, 340f);

        private static VisualElement BuildProfessionSkillHoverModalHost(Color accent)
        {
            var box = new VisualElement { name = "profession_skill_hover_modal", pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = Length.Percent(50);
            box.style.translate = new Translate(Length.Percent(-50), 0);
            box.style.width = Length.Percent(SkillHoverModalWidthPct);
            box.style.minWidth = SkillHoverModalMinWidth;
            box.style.maxWidth = SkillHoverModalMaxWidth;
            box.style.bottom = 148;
            box.style.display = DisplayStyle.None;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Stretch;
            box.style.backgroundColor = new Color(0.015f, 0.026f, 0.068f, 1f);   // 100% opaco (texto sempre legível)
            SetBorderWidth(box.style, 2.4f);
            SetBorderColor(box.style, CosmicTheme.Hex(0xE8C870));
            SetBorderRadius(box.style, 12f);
            CosmicUi.SetPadding(box, 18, 22);
            return box;
        }

        private void ShowProfessionSkillHoverModal(
            ArcanaSkillEntry sk,
            SkillTreeNodeDefinition node,
            Texture2D iconTex,
            Color pillarCol)
        {
            if (_professionSkillHoverModal == null || sk == null) return;
            _professionSkillHoverModal.Clear();

            float panelW = _professionSkillHoverModal.parent != null && _professionSkillHoverModal.parent.layout.width > 1f
                ? _professionSkillHoverModal.parent.layout.width : 1500f;
            float art = SkillHoverArtSizeFor(panelW);
            Color accent = CosmicTheme.Hex(0xE8C870);

            // ── COLUNA ESQUERDA: textos (título, chips, divisória, descrição, detalhes) ──
            var textCol = new VisualElement { name = "skill_hover_text_col", pickingMode = PickingMode.Ignore };
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.flexGrow = 1;
            textCol.style.flexShrink = 1;
            textCol.style.minWidth = 0;
            textCol.style.marginRight = 20;
            textCol.style.justifyContent = Justify.Center;

            var titleLbl = new Label(sk.Name) { name = "skill_hover_title" };
            titleLbl.style.fontSize = 24;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = CosmicTheme.Hex(0xFFE9A8);
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            titleLbl.style.marginBottom = 8;
            ApplyReadableTextShadow(titleLbl);
            textCol.Add(titleLbl);

            bool isPassive = node != null && node.Kind == SkillKind.Passive;
            string kindTag = (node != null && node.IsCapstone)
                ? "SUPREMA"
                : (isPassive ? "PASSIVA" : "ATIVA");
            int displayMp = isPassive ? 0 : Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, sk.MpCost);
            string costTag = isPassive ? "Passiva" : $"Custo: {displayMp} MP";
            float cdSec = isPassive ? 0f : Math.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, sk.CooldownSeconds);
            string cdTag = isPassive ? "Sempre ativa" : $"Recarga: {CombatUnitState.FormatCooldownDuration(cdSec)}";
            string lvTag = $"Nível {Mathf.Max(1, sk.RequiredLevel)}";

            var chips = new VisualElement { name = "skill_hover_chips", pickingMode = PickingMode.Ignore };
            chips.style.flexDirection = FlexDirection.Row;
            chips.style.flexWrap = Wrap.Wrap;
            chips.style.marginBottom = 10;
            void AddChip(string text, Color c)
            {
                var chip = new Label(text) { pickingMode = PickingMode.Ignore };
                chip.style.fontSize = 14;
                chip.style.unityFontStyleAndWeight = FontStyle.Bold;
                chip.style.color = c;
                chip.style.backgroundColor = new Color(0.05f, 0.10f, 0.20f, 1f);
                SetBorderWidth(chip.style, 1.2f);
                SetBorderColor(chip.style, new Color(c.r, c.g, c.b, 0.75f));
                SetBorderRadius(chip.style, 6f);
                CosmicUi.SetPadding(chip, 3, 9);
                chip.style.marginRight = 6;
                chip.style.marginBottom = 5;
                chips.Add(chip);
            }
            AddChip($"[{kindTag}]", CosmicTheme.Gold);
            AddChip(lvTag, CosmicTheme.Hex(0xBFD8FF));
            AddChip(costTag, CosmicTheme.Cyan);
            AddChip(cdTag, CosmicTheme.Hex(0xA8F0C0));
            textCol.Add(chips);

            var sep = new VisualElement { pickingMode = PickingMode.Ignore };
            sep.style.height = 1.5f;
            sep.style.width = Length.Percent(100);
            sep.style.backgroundColor = new Color(0.92f, 0.78f, 0.42f, 0.55f);
            sep.style.marginBottom = 10;
            textCol.Add(sep);

            string fullDesc = !string.IsNullOrWhiteSpace(sk.Mechanics)
                ? sk.Mechanics
                : (node != null && !string.IsNullOrWhiteSpace(node.DescriptionPt) ? node.DescriptionPt : "Habilidade exclusiva desta profissão arcana.");
            fullDesc = SkillPlayerTooltipText.DescribePt(sk.Id, fullDesc);
            var descLbl = new Label(fullDesc) { name = "skill_hover_desc" };
            descLbl.style.fontSize = 16;
            descLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            descLbl.style.color = CosmicTheme.Hex(0xEDF4FF);
            descLbl.style.whiteSpace = WhiteSpace.Normal;
            ApplyReadableTextShadow(descLbl);
            textCol.Add(descLbl);

            if (node != null && (node.RangeMax > 0 || node.Element != ElementType.Physical))
            {
                string extra = "";
                if (node.RangeMax > 0) extra += $"Alcance: {node.RangeMin}–{node.RangeMax}m";
                if (node.Element != ElementType.Physical) extra += (extra.Length > 0 ? "  ·  " : "") + $"Elemento: {ElementDisplayNames.Pt(node.Element)}";
                if (node.BasePowerMultiplier > 0.01f) extra += (extra.Length > 0 ? "  ·  " : "") + $"Multiplicador base: ×{node.BasePowerMultiplier:0.00}";
                if (!string.IsNullOrEmpty(extra))
                {
                    var extraLbl = new Label(extra) { name = "skill_hover_extra" };
                    extraLbl.style.fontSize = 14;
                    extraLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    extraLbl.style.color = CosmicTheme.Hex(0xC9DAF0);
                    extraLbl.style.whiteSpace = WhiteSpace.Normal;
                    extraLbl.style.marginTop = 10;
                    ApplyReadableTextShadow(extraLbl);
                    textCol.Add(extraLbl);
                }
            }
            _professionSkillHoverModal.Add(textCol);

            // ── COLUNA DIREITA: ARTE GRANDE valorizada (moldura dourada + halo da cor do pilar) ──
            var artCol = new VisualElement { name = "skill_hover_art_col", pickingMode = PickingMode.Ignore };
            artCol.style.width = art + 28f;
            artCol.style.flexShrink = 0;
            artCol.style.justifyContent = Justify.Center;
            artCol.style.alignItems = Align.Center;

            var halo = new VisualElement { pickingMode = PickingMode.Ignore };
            halo.style.position = Position.Absolute;
            halo.style.left = 0; halo.style.right = 0; halo.style.top = 0; halo.style.bottom = 0;
            Color haloCol = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 1f);
            halo.generateVisualContent += ctx => PaintAaaShowcaseSocket(ctx.painter2D, BorderBoxOf(halo), haloCol);
            artCol.Add(halo);

            var artFrame = new VisualElement { name = "skill_hover_art", pickingMode = PickingMode.Ignore };
            artFrame.style.width = art;
            artFrame.style.height = art;
            artFrame.style.backgroundColor = new Color(0.02f, 0.04f, 0.10f, 1f);
            SetBorderWidth(artFrame.style, 3f);
            SetBorderColor(artFrame.style, accent);
            SetBorderRadius(artFrame.style, 14f);
            artFrame.style.overflow = Overflow.Hidden;
            if (iconTex != null)
            {
                artFrame.style.backgroundImage = new StyleBackground(iconTex);
                artFrame.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            else
            {
                var fb = new Label(sk.Name.Length >= 2 ? sk.Name.Substring(0, 2).ToUpperInvariant() : "★");
                fb.style.flexGrow = 1;
                fb.style.unityTextAlign = TextAnchor.MiddleCenter;
                fb.style.fontSize = art * 0.34f;
                fb.style.unityFontStyleAndWeight = FontStyle.Bold;
                fb.style.color = pillarCol;
                artFrame.Add(fb);
            }
            artCol.Add(artFrame);
            _professionSkillHoverModal.Add(artCol);

            _professionSkillHoverModal.style.display = DisplayStyle.Flex;
            RuntimeEnglishTextTranslator.ApplyToVisualTree(_professionSkillHoverModal, GameSettingsManager.CurrentLanguage);
        }

        private void HideProfessionSkillHoverModal()
        {
            if (_professionSkillHoverModal != null)
                _professionSkillHoverModal.style.display = DisplayStyle.None;
        }

        private static Button MakeCompactRotateButton(string text, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.AddToClassList("pd-btn-secondary");
            btn.style.height = 26;
            btn.style.paddingLeft = 10;
            btn.style.paddingRight = 10;
            btn.style.marginLeft = 4;
            btn.style.marginRight = 4;
            btn.style.fontSize = 11;
            return btn;
        }

        // =========================================================================
        // COLUNA DIREITA: CONSOLE DARK SCI-FI DE RADAR HOLOGRÁFICO & ATRIBUTOS BASE
        // =========================================================================
        private VisualElement BuildProfessionRightRadarColumn(
            ArcanaProfessionProfile prof,
            ArcanaClassDefinition def,
            Color pillarCol)
        {
            _professionRadarStatBars.Clear();
            _professionRadarStartTime = Time.unscaledTime;

            var col = new VisualElement { name = "profession_detail_right_radar_col" };
            col.AddToClassList("pd-radar-panel");
            col.style.flexGrow = 0.98f;
            col.style.flexShrink = 1;
            col.style.flexBasis = 0;
            col.style.minWidth = 308;

            if (_professionRadarSciFiSheet == null)
                _professionRadarSciFiSheet = Resources.Load<StyleSheet>("UI/ProfessionRadarSciFi");
            if (_professionRadarSciFiSheet != null && !col.styleSheets.Contains(_professionRadarSciFiSheet))
                col.styleSheets.Add(_professionRadarSciFiSheet);

            // Paleta Dark Sci-Fi energética por Pilar (Ordem = Âmbar Solar, Equilíbrio = Ciano Hiper, Caos = Carmesim Plasma)
            Color radarCol = prof.Group == ArcanaProfessionGroup.Ordem
                ? CosmicTheme.Hex(0xFFB84D)
                : (prof.Group == ArcanaProfessionGroup.Equilibrio ? CosmicTheme.Hex(0x36E8FF) : CosmicTheme.Hex(0xFF3E78));
            Color secondaryCol = prof.Group == ArcanaProfessionGroup.Ordem
                ? CosmicTheme.Hex(0x4EE8FF)
                : (prof.Group == ArcanaProfessionGroup.Equilibrio ? CosmicTheme.Hex(0x6496FF) : CosmicTheme.Hex(0xB852FF));

            // Camada de fundo Dark Sci-Fi animada a 60 FPS (chassi chanfrado, scanline vertical, pulsos percorrendo a borda)
            var chassisLayer = new VisualElement { name = "profession_radar_scifi_chassis", pickingMode = PickingMode.Ignore };
            chassisLayer.AddToClassList("pd-radar-chassis-layer");
            chassisLayer.generateVisualContent += ctx =>
                PaintSciFiRadarChassis(ctx.painter2D, chassisLayer.contentRect, radarCol, secondaryCol, Time.unscaledTime);
            col.Add(chassisLayer);
            _professionRadarChassisLayer = chassisLayer;

            // ---------------- Cabeçalho Estruturado (sem sobreposição!) ----------------
            var header = new VisualElement { name = "profession_radar_header" };
            header.AddToClassList("pd-radar-header");
            header.style.borderBottomColor = new Color(radarCol.r, radarCol.g, radarCol.b, 0.28f);

            var eyebrowRow = new VisualElement();
            eyebrowRow.AddToClassList("pd-radar-eyebrow-row");
            eyebrowRow.style.borderTopColor = new Color(radarCol.r, radarCol.g, radarCol.b, 0.42f);
            eyebrowRow.style.borderBottomColor = new Color(radarCol.r, radarCol.g, radarCol.b, 0.42f);
            eyebrowRow.style.borderLeftColor = new Color(radarCol.r, radarCol.g, radarCol.b, 0.42f);
            eyebrowRow.style.borderRightColor = new Color(radarCol.r, radarCol.g, radarCol.b, 0.42f);

            var pulseDot = new VisualElement { name = "profession_radar_pulse_dot", pickingMode = PickingMode.Ignore };
            pulseDot.AddToClassList("pd-radar-pulse-dot");
            pulseDot.style.backgroundColor = radarCol;
            _professionRadarPulseDot = pulseDot;
            eyebrowRow.Add(pulseDot);

            var eyebrow = new Label("TELEMETRIA ARCANA · MATRIZ HOLOGRÁFICA");
            eyebrow.AddToClassList("pd-radar-eyebrow");
            eyebrow.style.color = Color.Lerp(radarCol, Color.white, 0.45f);
            ApplyReadableTextShadow(eyebrow);
            eyebrowRow.Add(eyebrow);
            header.Add(eyebrowRow);

            var topTitle = new Label($"✦  {prof.PillarSubtitlePt}  ✦");
            topTitle.AddToClassList("pd-radar-title");
            topTitle.style.color = Color.Lerp(radarCol, Color.white, 0.68f);
            topTitle.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 0f),
                blurRadius = 10f,
                color = new Color(radarCol.r, radarCol.g, radarCol.b, 0.72f)
            };
            header.Add(topTitle);

            var subCap = new Label($"ATRIBUTOS PADRÃO · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}");
            subCap.AddToClassList("pd-radar-subcap");
            subCap.style.color = CosmicTheme.Hex(0xB8D4F0);
            ApplyReadableTextShadow(subCap);
            header.Add(subCap);

            col.Add(header);

            // ---------------- Roda Radar Hexagonal Viva (6 Eixos + Varredura 360° + Pulso) ----------------
            var radarBox = new VisualElement { name = "profession_hex_radar_wheel" };
            radarBox.AddToClassList("pd-radar-wheel-box");

            float[] values =
            {
                prof.RadarAttack / 100f,
                prof.RadarDefense / 100f,
                prof.RadarMobility / 100f,
                prof.RadarControl / 100f,
                prof.RadarEnergy / 100f,
                prof.RadarDifficulty / 100f
            };

            var radarCanvas = new VisualElement { name = "profession_radar_canvas", pickingMode = PickingMode.Ignore };
            radarCanvas.AddToClassList("pd-radar-canvas");
            radarCanvas.generateVisualContent += ctx =>
            {
                float now = Time.unscaledTime;
                float intro = Mathf.Clamp01((now - _professionRadarStartTime) / 0.42f);
                float easedIntro = 1f - Mathf.Pow(1f - intro, 3f);
                PaintHexagonalRadarWheel(ctx.painter2D, radarCanvas.contentRect, values, radarCol, secondaryCol, now, easedIntro);
            };
            radarBox.Add(radarCanvas);
            _professionRadarCanvas = radarCanvas;

            // 6 badges de telemetria perfeitamente enquadrados ao redor do hexágono (rótulo + pontuação real 0–100)
            AddRadarVertexBadge(radarBox, "Ataque",      Mathf.RoundToInt(prof.RadarAttack),     radarCol, 0);
            AddRadarVertexBadge(radarBox, "Defesa",      Mathf.RoundToInt(prof.RadarDefense),    radarCol, 1);
            AddRadarVertexBadge(radarBox, "Mobilidade",  Mathf.RoundToInt(prof.RadarMobility),   radarCol, 2);
            AddRadarVertexBadge(radarBox, "Controle",    Mathf.RoundToInt(prof.RadarControl),    radarCol, 3);
            AddRadarVertexBadge(radarBox, "Energia",     Mathf.RoundToInt(prof.RadarEnergy),     radarCol, 4);
            AddRadarVertexBadge(radarBox, "Dificuldade", Mathf.RoundToInt(prof.RadarDifficulty), radarCol, 5);

            col.Add(radarBox);

            // ---------------- Grade 2×3 de Atributos Base com Barras de Energia Vivas ----------------
            var statsGrid = new VisualElement { name = "profession_default_stats_grid" };
            statsGrid.AddToClassList("pd-radar-stats-grid");
            statsGrid.style.borderTopColor = new Color(radarCol.r, radarCol.g, radarCol.b, 0.28f);

            statsGrid.Add(CreateDefaultStatPill("Vida Base",   prof.DefaultMaxHp.ToString(), prof.DefaultMaxHp / 290f, CosmicTheme.Life,             0));
            statsGrid.Add(CreateDefaultStatPill("Mana Base",   prof.DefaultMaxMp.ToString(), prof.DefaultMaxMp / 135f, CosmicTheme.Cyan,             1));
            statsGrid.Add(CreateDefaultStatPill("Ataque Base", prof.DefaultAtk.ToString(),   prof.DefaultAtk / 58f,    CosmicTheme.Gold,             2));
            statsGrid.Add(CreateDefaultStatPill("Magia Base",  prof.DefaultMag.ToString(),   prof.DefaultMag / 54f,    CosmicTheme.Hex(0xB878FF),    3));
            statsGrid.Add(CreateDefaultStatPill("Defesa Base", prof.DefaultDef.ToString(),   prof.DefaultDef / 34f,    CosmicTheme.Hex(0x6CD0FF),    4));
            statsGrid.Add(CreateDefaultStatPill("Velocidade",  prof.DefaultSpeed.ToString(), prof.DefaultSpeed / 20f,  EmeraldGlow,                  5));
            col.Add(statsGrid);

            // ---------------- Rodapé de Telemetria Limpo (sem invadir nenhuma borda!) ----------------
            var footer = new VisualElement { name = "profession_radar_footer" };
            footer.AddToClassList("pd-radar-footer");
            footer.style.borderLeftColor = radarCol;

            var scalingNote = new Label("Quanto mais avançada e difícil de desbloquear a profissão, maiores os atributos padrão concedidos ao herói.");
            scalingNote.AddToClassList("pd-radar-footer-text");
            ApplyReadableTextShadow(scalingNote);
            footer.Add(scalingNote);
            col.Add(footer);

            return col;
        }

        private static void AddRadarVertexBadge(VisualElement parent, string text, int score, Color accent, int slotIndex)
        {
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("pd-radar-vertex-badge");
            Color border = new Color(accent.r, accent.g, accent.b, 0.34f);
            SetBorderColor(badge.style, border);

            var nameLbl = new Label(text);
            nameLbl.AddToClassList("pd-radar-vertex-name");
            ApplyReadableTextShadow(nameLbl);

            var valLbl = new Label(Mathf.Clamp(score, 0, 100).ToString());
            valLbl.AddToClassList("pd-radar-vertex-val");
            valLbl.style.color = Color.Lerp(accent, Color.white, 0.32f);
            valLbl.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 6f,
                color = new Color(accent.r, accent.g, accent.b, 0.65f)
            };

            badge.Add(nameLbl);
            badge.Add(valLbl);

            // Posicionamento matemático nos 6 setores sem nunca cortar ou invadir as bordas
            switch (slotIndex)
            {
                case 0: // Topo (Ataque)
                    badge.style.top = 0;
                    badge.style.left = Length.Percent(35);
                    badge.style.right = Length.Percent(35);
                    badge.style.flexDirection = FlexDirection.Row;
                    badge.style.justifyContent = Justify.Center;
                    nameLbl.style.marginRight = 5;
                    break;
                case 1: // Superior-Direito (Defesa)
                    badge.style.right = 0;
                    badge.style.top = Length.Percent(17);
                    badge.style.alignItems = Align.FlexEnd;
                    break;
                case 2: // Inferior-Direito (Mobilidade)
                    badge.style.right = 0;
                    badge.style.bottom = Length.Percent(17);
                    badge.style.alignItems = Align.FlexEnd;
                    break;
                case 3: // Base (Controle)
                    badge.style.bottom = 0;
                    badge.style.left = Length.Percent(34);
                    badge.style.right = Length.Percent(34);
                    badge.style.flexDirection = FlexDirection.Row;
                    badge.style.justifyContent = Justify.Center;
                    nameLbl.style.marginRight = 5;
                    break;
                case 4: // Inferior-Esquerdo (Energia)
                    badge.style.left = 0;
                    badge.style.bottom = Length.Percent(17);
                    badge.style.alignItems = Align.FlexStart;
                    break;
                default: // Superior-Esquerdo (Dificuldade)
                    badge.style.left = 0;
                    badge.style.top = Length.Percent(17);
                    badge.style.alignItems = Align.FlexStart;
                    break;
            }

            parent.Add(badge);
        }

        private VisualElement CreateDefaultStatPill(string label, string value, float normalizedFill, Color accent, int index)
        {
            var card = new VisualElement { name = $"profession_stat_card_{index}" };
            card.AddToClassList("pd-radar-stat-card");
            card.style.borderLeftColor = accent;
            card.style.borderTopColor = new Color(accent.r, accent.g, accent.b, 0.24f);
            card.style.borderRightColor = new Color(accent.r, accent.g, accent.b, 0.24f);
            card.style.borderBottomColor = new Color(accent.r, accent.g, accent.b, 0.24f);

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.AddToClassList("pd-radar-stat-top");

            var l = new Label(label) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("pd-radar-stat-label");
            ApplyReadableTextShadow(l);

            var v = new Label(value) { pickingMode = PickingMode.Ignore };
            v.AddToClassList("pd-radar-stat-value");
            v.style.color = Color.Lerp(accent, Color.white, 0.18f);
            v.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 7f,
                color = new Color(accent.r, accent.g, accent.b, 0.60f)
            };

            topRow.Add(l);
            topRow.Add(v);
            card.Add(topRow);

            // Barra de energia animada Dark Sci-Fi (pulso plasma + ponta incandescente)
            float clampedFill = Mathf.Clamp(normalizedFill, 0.18f, 1.0f);
            var barTrack = new VisualElement { name = $"profession_stat_bar_{index}", pickingMode = PickingMode.Ignore };
            barTrack.AddToClassList("pd-radar-stat-bar-track");
            barTrack.generateVisualContent += ctx =>
                PaintSciFiStatEnergyBar(ctx.painter2D, barTrack.contentRect, clampedFill, accent, Time.unscaledTime, index);
            card.Add(barTrack);
            _professionRadarStatBars.Add(barTrack);

            return card;
        }

        private static void PaintSciFiStatEnergyBar(Painter2D p, Rect rect, float fill01, Color accent, float time, int index)
        {
            if (rect.width < 8f || rect.height < 1f) return;
            float w = rect.width;
            float h = rect.height;
            float fillW = Mathf.Clamp(w * fill01, 6f, w);

            // Fundo segmentado escuro
            p.fillColor = new Color(accent.r, accent.g, accent.b, 0.12f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(w, 0f));
            p.LineTo(new Vector2(w, h));
            p.LineTo(new Vector2(0f, h));
            p.ClosePath();
            p.Fill();

            // Núcleo preenchido com leve pulso de energia
            float pulse = 0.84f + 0.16f * Mathf.Sin(time * 3.1f + index * 0.85f);
            p.fillColor = new Color(accent.r * pulse, accent.g * pulse, accent.b * pulse, 0.92f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f));
            p.LineTo(new Vector2(fillW, 0f));
            p.LineTo(new Vector2(fillW, h));
            p.LineTo(new Vector2(0f, h));
            p.ClosePath();
            p.Fill();

            // Feixe de plasma viajando dentro da barra preenchida
            float phase = Mathf.Repeat(time * 0.55f + index * 0.17f, 1.35f);
            if (phase < 1.0f)
            {
                float sx = phase * fillW;
                float sw = Mathf.Min(26f, fillW * 0.45f);
                float x0 = Mathf.Max(0f, sx - sw);
                float x1 = Mathf.Min(fillW, sx);
                if (x1 > x0 + 1f)
                {
                    p.fillColor = new Color(1f, 1f, 1f, 0.52f * (1f - Mathf.Abs(phase - 0.5f) * 1.4f));
                    p.BeginPath();
                    p.MoveTo(new Vector2(x0, 0f));
                    p.LineTo(new Vector2(x1, 0f));
                    p.LineTo(new Vector2(x1, h));
                    p.LineTo(new Vector2(x0, h));
                    p.ClosePath();
                    p.Fill();
                }
            }

            // Ponta incandescente da energia
            p.fillColor = new Color(1f, 0.98f, 0.95f, 0.96f);
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Max(0f, fillW - 2.5f), 0f));
            p.LineTo(new Vector2(fillW, 0f));
            p.LineTo(new Vector2(fillW, h));
            p.LineTo(new Vector2(Mathf.Max(0f, fillW - 2.5f), h));
            p.ClosePath();
            p.Fill();
        }

        private static void PaintSciFiRadarChassis(Painter2D p, Rect rect, Color accent, Color secondary, float time)
        {
            if (rect.width < 40f || rect.height < 40f) return;
            float w = rect.width;
            float h = rect.height;
            float ch = 15f; // chanfro octogonal Dark Sci-Fi
            float pad = 2f;

            // 8 vértices do chassi chanfrado
            Vector2[] frame =
            {
                new Vector2(pad + ch, pad),
                new Vector2(w - pad - ch, pad),
                new Vector2(w - pad, pad + ch),
                new Vector2(w - pad, h - pad - ch),
                new Vector2(w - pad - ch, h - pad),
                new Vector2(pad + ch, h - pad),
                new Vector2(pad, h - pad - ch),
                new Vector2(pad, pad + ch),
            };

            // 1) Fundo escuro obsidiana chanfrado
            p.fillColor = new Color(0.016f, 0.024f, 0.055f, 0.95f);
            p.BeginPath();
            for (int i = 0; i < frame.Length; i++)
                if (i == 0) p.MoveTo(frame[i]); else p.LineTo(frame[i]);
            p.ClosePath();
            p.Fill();

            // 2) Micro-grade horizontal sci-fi sutil
            p.lineWidth = 0.7f;
            p.strokeColor = new Color(secondary.r, secondary.g, secondary.b, 0.042f);
            for (float y = 20f; y < h - 16f; y += 16f)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(10f, y));
                p.LineTo(new Vector2(w - 10f, y));
                p.Stroke();
            }

            // 3) Halo energético ambiente respirando atrás da zona do radar
            float breathe = 0.5f + 0.5f * Mathf.Sin(time * 2.1f);
            Vector2 glowCenter = new Vector2(w * 0.5f, h * 0.40f);
            float baseGlowR = Mathf.Min(w, h) * 0.36f;
            for (int g = 3; g >= 1; g--)
            {
                float r = baseGlowR * (0.45f + g * 0.25f) * (0.96f + 0.05f * breathe);
                p.fillColor = new Color(accent.r, accent.g, accent.b, (0.022f + 0.012f * breathe) * (4 - g));
                p.BeginPath();
                p.Arc(glowCenter, r, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // 4) Varredura holográfica vertical contínua (scanline Dark Sci-Fi)
            float scanT = Mathf.Repeat(time * 0.26f, 1.0f);
            float scanY = Mathf.Lerp(14f, h - 14f, scanT);
            float scanAlpha = Mathf.Sin(scanT * Mathf.PI);
            for (int s = 1; s <= 3; s++)
            {
                float bandH = s * 9f;
                p.fillColor = new Color(secondary.r, secondary.g, secondary.b, 0.032f * scanAlpha * (4 - s));
                p.BeginPath();
                p.MoveTo(new Vector2(8f, Mathf.Max(8f, scanY - bandH)));
                p.LineTo(new Vector2(w - 8f, Mathf.Max(8f, scanY - bandH)));
                p.LineTo(new Vector2(w - 8f, scanY));
                p.LineTo(new Vector2(8f, scanY));
                p.ClosePath();
                p.Fill();
            }
            p.lineWidth = 1.2f;
            p.strokeColor = new Color(Color.Lerp(secondary, Color.white, 0.45f).r, Color.Lerp(secondary, Color.white, 0.45f).g, Color.Lerp(secondary, Color.white, 0.45f).b, 0.36f * scanAlpha);
            p.BeginPath();
            p.MoveTo(new Vector2(10f, scanY));
            p.LineTo(new Vector2(w - 10f, scanY));
            p.Stroke();

            // 5) Borda externa chanfrada com bloom duplo
            p.lineWidth = 4.2f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.16f + 0.08f * breathe);
            p.BeginPath();
            for (int i = 0; i < frame.Length; i++)
                if (i == 0) p.MoveTo(frame[i]); else p.LineTo(frame[i]);
            p.ClosePath();
            p.Stroke();

            p.lineWidth = 1.35f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.62f + 0.18f * breathe);
            p.BeginPath();
            for (int i = 0; i < frame.Length; i++)
                if (i == 0) p.MoveTo(frame[i]); else p.LineTo(frame[i]);
            p.ClosePath();
            p.Stroke();

            // 6) Dois pulsos energéticos percorrendo todo o perímetro chanfrado em sentidos opostos
            PaintPerimeterEnergyPulse(p, frame, Mathf.Repeat(time * 0.22f, 1f), accent);
            PaintPerimeterEnergyPulse(p, frame, Mathf.Repeat(1f - time * 0.17f + 0.5f, 1f), secondary);

            // 7) 4 Garras táticas neon nos cantos (L-brackets pulsantes)
            float bPulse = 0.72f + 0.28f * Mathf.Sin(time * 2.8f);
            Color bracketCol = Color.Lerp(accent, Color.white, 0.28f);
            bracketCol.a = bPulse;
            p.lineWidth = 2.4f;
            p.strokeColor = bracketCol;
            float arm = 22f;
            // Topo-Esquerdo
            p.BeginPath(); p.MoveTo(new Vector2(pad, pad + ch + arm)); p.LineTo(frame[7]); p.LineTo(frame[0]); p.LineTo(new Vector2(pad + ch + arm, pad)); p.Stroke();
            // Topo-Direito
            p.BeginPath(); p.MoveTo(new Vector2(w - pad - ch - arm, pad)); p.LineTo(frame[1]); p.LineTo(frame[2]); p.LineTo(new Vector2(w - pad, pad + ch + arm)); p.Stroke();
            // Base-Direita
            p.BeginPath(); p.MoveTo(new Vector2(w - pad, h - pad - ch - arm)); p.LineTo(frame[3]); p.LineTo(frame[4]); p.LineTo(new Vector2(w - pad - ch - arm, h - pad)); p.Stroke();
            // Base-Esquerda
            p.BeginPath(); p.MoveTo(new Vector2(pad + ch + arm, h - pad)); p.LineTo(frame[5]); p.LineTo(frame[6]); p.LineTo(new Vector2(pad, h - pad - ch - arm)); p.Stroke();
        }

        private static void PaintPerimeterEnergyPulse(Painter2D p, Vector2[] poly, float t01, Color col)
        {
            int n = poly.Length;
            float totalLen = 0f;
            var segLen = new float[n];
            for (int i = 0; i < n; i++)
            {
                segLen[i] = Vector2.Distance(poly[i], poly[(i + 1) % n]);
                totalLen += segLen[i];
            }
            if (totalLen < 1f) return;

            Vector2 SampleAt(float norm)
            {
                float dist = Mathf.Repeat(norm, 1f) * totalLen;
                for (int i = 0; i < n; i++)
                {
                    if (dist <= segLen[i] || i == n - 1)
                    {
                        float k = segLen[i] > 1e-4f ? Mathf.Clamp01(dist / segLen[i]) : 0f;
                        return Vector2.Lerp(poly[i], poly[(i + 1) % n], k);
                    }
                    dist -= segLen[i];
                }
                return poly[0];
            }

            const int steps = 8;
            const float trailFrac = 0.085f;
            for (int s = 0; s < steps; s++)
            {
                float k0 = (float)s / steps;
                float k1 = (float)(s + 1) / steps;
                Vector2 a = SampleAt(t01 - trailFrac * (1f - k0));
                Vector2 b = SampleAt(t01 - trailFrac * (1f - k1));
                float alpha = k1 * k1 * 0.90f;
                p.lineWidth = 1.6f + k1 * 2.0f;
                p.strokeColor = Color.Lerp(new Color(col.r, col.g, col.b, alpha), new Color(1f, 1f, 1f, alpha), k1 * 0.55f);
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(b);
                p.Stroke();
            }

            Vector2 head = SampleAt(t01);
            p.fillColor = new Color(1f, 0.99f, 0.96f, 0.95f);
            p.BeginPath();
            p.Arc(head, 2.5f, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void PaintHexagonalRadarWheel(
            Painter2D p,
            Rect rect,
            float[] vals,
            Color accent,
            Color secondary,
            float time,
            float introScale)
        {
            if (rect.width < 40f || rect.height < 40f || vals == null || vals.Length < 6) return;
            Vector2 c = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float maxR = Mathf.Min(rect.width * 0.275f, rect.height * 0.335f);
            float breathe = 0.5f + 0.5f * Mathf.Sin(time * 2.5f);

            // 1) Anel tático circular externo com marcações de bússola e 2 arcos holográficos contra-rotativos
            float outerRingR = maxR * 1.15f;
            p.lineWidth = 1.0f;
            p.strokeColor = new Color(secondary.r, secondary.g, secondary.b, 0.18f);
            p.BeginPath();
            p.Arc(c, outerRingR, 0f, 360f);
            p.Stroke();

            // 36 micro-traços táticos no anel externo
            for (int tick = 0; tick < 36; tick++)
            {
                float ang = tick * 10f * Mathf.Deg2Rad;
                bool major = tick % 6 == 0;
                float r0 = outerRingR - (major ? 4.5f : 2.2f);
                float r1 = outerRingR + (major ? 2.5f : 0.8f);
                p.lineWidth = major ? 1.4f : 0.7f;
                p.strokeColor = major
                    ? new Color(accent.r, accent.g, accent.b, 0.52f)
                    : new Color(secondary.r, secondary.g, secondary.b, 0.22f);
                p.BeginPath();
                p.MoveTo(c + new Vector2(Mathf.Cos(ang) * r0, Mathf.Sin(ang) * r0));
                p.LineTo(c + new Vector2(Mathf.Cos(ang) * r1, Mathf.Sin(ang) * r1));
                p.Stroke();
            }

            // 3 arcos neon girando no sentido horário + 2 arcos internos contra-horário
            float rotCw = (time * 18f) % 360f;
            p.lineWidth = 2.0f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.50f + 0.22f * breathe);
            for (int a = 0; a < 3; a++)
            {
                float start = rotCw + a * 120f;
                p.BeginPath();
                p.Arc(c, outerRingR + 3.5f, start, start + 34f);
                p.Stroke();
            }
            float rotCcw = (360f - (time * 26f) % 360f) % 360f;
            p.lineWidth = 1.2f;
            p.strokeColor = new Color(secondary.r, secondary.g, secondary.b, 0.45f);
            for (int a = 0; a < 2; a++)
            {
                float start = rotCcw + a * 180f;
                p.BeginPath();
                p.Arc(c, outerRingR - 3.5f, start, start + 48f);
                p.Stroke();
            }

            // 2) 4 teias hexagonais concêntricas Dark Sci-Fi
            for (int ring = 1; ring <= 4; ring++)
            {
                float r = maxR * (ring / 4f);
                p.lineWidth = ring == 4 ? 1.5f : 0.9f;
                p.strokeColor = ring == 4
                    ? new Color(accent.r, accent.g, accent.b, 0.48f)
                    : new Color(secondary.r, secondary.g, secondary.b, 0.22f);
                p.BeginPath();
                for (int i = 0; i < 6; i++)
                {
                    float ang = (-90f + i * 60f) * Mathf.Deg2Rad;
                    Vector2 pt = c + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.ClosePath();
                p.Stroke();
            }

            // 3) Onda de pulso hexagonal expandindo continuamente do núcleo até a borda
            float waveT = Mathf.Repeat(time * 0.44f, 1.0f);
            float waveR = maxR * (0.12f + 0.88f * waveT);
            float waveA = (1f - waveT) * (1f - waveT) * 0.72f;
            if (waveA > 0.02f)
            {
                p.lineWidth = 2.2f * (1f - waveT * 0.5f);
                p.strokeColor = new Color(secondary.r, secondary.g, secondary.b, waveA);
                p.BeginPath();
                for (int i = 0; i < 6; i++)
                {
                    float ang = (-90f + i * 60f) * Mathf.Deg2Rad;
                    Vector2 pt = c + new Vector2(Mathf.Cos(ang) * waveR, Mathf.Sin(ang) * waveR);
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.ClosePath();
                p.Stroke();
            }

            // 4) 6 eixos radiais do núcleo aos vértices
            p.lineWidth = 0.95f;
            p.strokeColor = new Color(secondary.r, secondary.g, secondary.b, 0.26f);
            for (int i = 0; i < 6; i++)
            {
                float ang = (-90f + i * 60f) * Mathf.Deg2Rad;
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(Mathf.Cos(ang) * maxR, Mathf.Sin(ang) * maxR));
                p.Stroke();
            }

            // 5) Feixe de varredura holográfica 360° (radar scanner vivo!)
            float sweepDeg = (-90f + time * 68f) % 360f;
            const int sweepSlices = 6;
            const float sweepArc = 42f;
            for (int s = 0; s < sweepSlices; s++)
            {
                float f0 = (float)s / sweepSlices;
                float f1 = (float)(s + 1) / sweepSlices;
                float a0 = (sweepDeg - sweepArc * (1f - f0)) * Mathf.Deg2Rad;
                float a1 = (sweepDeg - sweepArc * (1f - f1)) * Mathf.Deg2Rad;
                p.fillColor = new Color(secondary.r, secondary.g, secondary.b, 0.024f + 0.095f * f1 * f1);
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(Mathf.Cos(a0) * maxR, Mathf.Sin(a0) * maxR));
                p.LineTo(c + new Vector2(Mathf.Cos(a1) * maxR, Mathf.Sin(a1) * maxR));
                p.ClosePath();
                p.Fill();
            }
            float sweepRad = sweepDeg * Mathf.Deg2Rad;
            p.lineWidth = 1.6f;
            p.strokeColor = new Color(1f, 1f, 1f, 0.65f);
            p.BeginPath();
            p.MoveTo(c);
            p.LineTo(c + new Vector2(Mathf.Cos(sweepRad) * maxR, Mathf.Sin(sweepRad) * maxR));
            p.Stroke();

            // 6) Núcleo reator central pulsante
            for (int g = 3; g >= 1; g--)
            {
                p.fillColor = new Color(accent.r, accent.g, accent.b, (0.08f + 0.05f * breathe) * (4 - g));
                p.BeginPath();
                p.Arc(c, maxR * (0.09f + g * 0.09f) * (0.94f + 0.08f * breathe), 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // 7) Polígono vivo de atributos (respiração sutil + abertura animada + brilho de plasma)
            var pts = new Vector2[6];
            float liveScale = Mathf.Lerp(0.18f, 1f, introScale) * (0.985f + 0.024f * Mathf.Sin(time * 3.0f));
            for (int i = 0; i < 6; i++)
            {
                float ang = (-90f + i * 60f) * Mathf.Deg2Rad;
                float microBreath = 1f + 0.015f * Mathf.Sin(time * 3.4f + i * 1.05f);
                float r = maxR * Mathf.Clamp(vals[i], 0.14f, 1.0f) * liveScale * microBreath;
                pts[i] = c + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
            }

            // Preenchimento de plasma translúcido + camada interna mais quente
            p.fillColor = new Color(accent.r, accent.g, accent.b, 0.24f + 0.08f * breathe);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
                if (i == 0) p.MoveTo(pts[i]); else p.LineTo(pts[i]);
            p.ClosePath();
            p.Fill();

            p.fillColor = new Color(secondary.r, secondary.g, secondary.b, 0.12f + 0.05f * breathe);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
            {
                Vector2 inner = Vector2.Lerp(c, pts[i], 0.62f);
                if (i == 0) p.MoveTo(inner); else p.LineTo(inner);
            }
            p.ClosePath();
            p.Fill();

            // Contorno triplo incandescente (bloom largo + aura neon + filamento branco quente)
            p.lineWidth = 7.2f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.18f + 0.10f * breathe);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
                if (i == 0) p.MoveTo(pts[i]); else p.LineTo(pts[i]);
            p.ClosePath();
            p.Stroke();

            p.lineWidth = 3.2f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.58f + 0.22f * breathe);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
                if (i == 0) p.MoveTo(pts[i]); else p.LineTo(pts[i]);
            p.ClosePath();
            p.Stroke();

            p.lineWidth = 1.65f;
            p.strokeColor = Color.Lerp(accent, Color.white, 0.52f);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
                if (i == 0) p.MoveTo(pts[i]); else p.LineTo(pts[i]);
            p.ClosePath();
            p.Stroke();

            // 8) Faíscas de energia correndo ao longo das 6 arestas do polígono
            for (int i = 0; i < 6; i++)
            {
                float sparkT = Mathf.Repeat(time * 0.65f + i * 0.166f, 1.0f);
                Vector2 sp = Vector2.Lerp(pts[i], pts[(i + 1) % 6], sparkT);
                p.fillColor = new Color(secondary.r, secondary.g, secondary.b, 0.55f);
                p.BeginPath();
                p.Arc(sp, 3.6f, 0f, 360f);
                p.ClosePath();
                p.Fill();
                p.fillColor = new Color(1f, 1f, 1f, 0.96f);
                p.BeginPath();
                p.Arc(sp, 1.6f, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // 9) Nós reatores nos 6 vértices — brilham e pulsam mais forte quando o feixe do radar passa por cima!
            for (int i = 0; i < 6; i++)
            {
                float vDeg = (-90f + i * 60f + 360f) % 360f;
                float sDegNorm = (sweepDeg + 360f) % 360f;
                float angDiff = Mathf.Abs(Mathf.DeltaAngle(sDegNorm, vDeg));
                float sweepHit = Mathf.Clamp01(1f - angDiff / 36f);
                float nodePulse = 0.5f + 0.5f * Mathf.Sin(time * 4.0f + i * 0.9f);

                // Anel de choque ao passar o scanner
                if (sweepHit > 0.05f)
                {
                    p.lineWidth = 1.6f;
                    p.strokeColor = new Color(1f, 1f, 1f, sweepHit * 0.85f);
                    p.BeginPath();
                    p.Arc(pts[i], 5.5f + (1f - sweepHit) * 7.5f, 0f, 360f);
                    p.ClosePath();
                    p.Stroke();
                }

                // Halo energético
                p.fillColor = new Color(accent.r, accent.g, accent.b, 0.36f + 0.25f * nodePulse + 0.35f * sweepHit);
                p.BeginPath();
                p.Arc(pts[i], 5.8f + 1.4f * nodePulse + 2.2f * sweepHit, 0f, 360f);
                p.ClosePath();
                p.Fill();

                // Núcleo branco incandescente
                p.fillColor = new Color(1f, 0.99f, 0.95f, 1f);
                p.BeginPath();
                p.Arc(pts[i], 2.7f + 0.9f * sweepHit, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // 10) Ponto central do núcleo reator
            p.fillColor = new Color(1f, 1f, 1f, 0.72f + 0.25f * breathe);
            p.BeginPath();
            p.Arc(c, 2.4f + 0.6f * breathe, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void PaintMiniPadlock(Painter2D p, Rect r)
        {
            float cx = r.width * 0.5f;
            float cy = r.height * 0.5f;
            p.fillColor = new Color(0.04f, 0.06f, 0.12f, 1f);
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), r.width * 0.48f, 0f, 360f);
            p.ClosePath();
            p.Fill();

            p.lineWidth = 1.4f;
            p.strokeColor = new Color(0.86f, 0.72f, 0.40f, 0.90f);
            p.BeginPath();
            p.Arc(new Vector2(cx, cy - 1.5f), 2.8f, 180f, 360f);
            p.Stroke();

            p.fillColor = new Color(0.86f, 0.72f, 0.40f, 0.92f);
            p.BeginPath();
            p.MoveTo(new Vector2(cx - 3.6f, cy - 0.5f));
            p.LineTo(new Vector2(cx + 3.6f, cy - 0.5f));
            p.LineTo(new Vector2(cx + 3.6f, cy + 4.8f));
            p.LineTo(new Vector2(cx - 3.6f, cy + 4.8f));
            p.ClosePath();
            p.Fill();
        }

        private static VisualElement CreateProfessionPanelCard(Color accent, string name, bool withLoreFrame)
        {
            var card = CosmicUi.Panel(accent, name);
            // Camada escura de sombra interna para máxima legibilidade de todos os textos sobre o fundo cósmico
            card.Add(CreateDarkCardShadowScrim(0.90f, 8f));
            var loreFrameTex = withLoreFrame ? Resources.Load<Texture2D>(ProfArtRoot + "frame_lore_panel") : null;
            if (loreFrameTex != null)
            {
                var frameEl = new VisualElement { pickingMode = PickingMode.Ignore };
                frameEl.style.position = Position.Absolute;
                frameEl.style.left = 0; frameEl.style.top = 0; frameEl.style.right = 0; frameEl.style.bottom = 0;
                frameEl.style.backgroundImage = new StyleBackground(loreFrameTex);
                frameEl.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                frameEl.style.opacity = 0.88f;
                card.Add(frameEl);
                CosmicUi.SetPadding(card, 18, 18);
            }
            else
            {
                CosmicUi.SetPadding(card, 12, 14);
            }
            return card;
        }

        /// <summary>
        /// Resgata a Provação concluída (ou desbloqueia a classe quando todos os requisitos estiverem completos)
        /// direto do painel de Profissões, fechando o popup de bloqueio e revelando a câmara 3D imediatamente.
        /// </summary>
        public bool TryClaimOrUnlockProfession(string classId)
        {
            if (string.IsNullOrEmpty(classId)) return false;
            var def = AetherChroniclesCatalog.GetClass(classId);
            if (def == null) return false;

            var sideQuests = GetActiveSideQuestsState();
            int chapter = GetCurrentStoryChapterIndex();
            bool devOverride = DevModeController.IsDevModeEnabled;
            var eval = ArcanaProfessionCatalog.EvaluateUnlock(classId, sideQuests, _unit, chapter, devOverride);

            if (eval.IsUnlocked)
            {
                _unlockPopupClassId = "";
                OpenProfessionDetail(classId);
                return true;
            }

            if (!eval.CanClaimUnlock)
            {
                string reason = !string.IsNullOrEmpty(eval.BlockingReasonPt)
                    ? eval.BlockingReasonPt
                    : "Conclua todos os requisitos antes de desbloquear esta classe.";
                _feedback?.ShowToast(reason, CombatFeedbackStyle.NormalDamage, 2.2f);
                return false;
            }

            var session = ResolveSession();
            if (eval.TrialQuest != null && eval.TrialStatus == SideQuestStatus.ReadyToClaim)
            {
                if (session != null)
                {
                    var res = session.ClaimSideQuest(eval.TrialQuest.QuestId);
                    if (!res.Ok)
                    {
                        _feedback?.ShowToast(res.Message, CombatFeedbackStyle.NormalDamage, 2.2f);
                        return false;
                    }
                }
                else if (sideQuests != null)
                {
                    var entry = sideQuests.AcceptedQuests.Find(a => string.Equals(a.QuestId, eval.TrialQuest.QuestId, StringComparison.OrdinalIgnoreCase));
                    if (entry != null) entry.Completed = true;
                    if (!sideQuests.CompletedQuestIds.Contains(eval.TrialQuest.QuestId))
                        sideQuests.CompletedQuestIds.Add(eval.TrialQuest.QuestId);
                    sideQuests.UnlockClass(classId);
                }
            }
            else if (session != null && session.SideQuests != null)
            {
                session.SideQuests.UnlockClass(classId);
                session.NotifyStateChanged();
            }
            else if (sideQuests != null)
            {
                sideQuests.UnlockClass(classId);
            }

            _unlockPopupClassId = "";
            _professionUnlockPopupOverlay = null;
            ClearProfessionSilhouetteAuraTarget();
            _feedback?.ShowToast($"✦ Classe desbloqueada: {def.Name}!", CombatFeedbackStyle.AchievementToast, 2.4f);
            OpenProfessionDetail(classId);
            return true;
        }

        private void AcceptProfessionTrialQuest(SideQuestDefinition trial)
        {
            if (trial == null) return;
            var session = ResolveSession();
            if (session != null)
            {
                var res = session.AcceptSideQuest(trial.QuestId);
                _feedback?.ShowToast(
                    res.Ok ? $"Provação aceita: {trial.Title}!" : res.Message,
                    res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                RefreshActiveTabContent();
                return;
            }

            var sideQuests = GetActiveSideQuestsState();
            if (sideQuests != null)
            {
                bool accepted = SideQuestCatalog.AcceptQuest(sideQuests, trial.QuestId, GetCurrentStoryChapterIndex(), out string msg);
                _feedback?.ShowToast(
                    accepted ? $"Provação aceita: {trial.Title}!" : msg,
                    accepted ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                RefreshActiveTabContent();
            }
            else
            {
                _feedback?.ShowToast($"Procure {trial.GiverName} para iniciar: {trial.ObjectiveSummary}", CombatFeedbackStyle.AchievementToast, 2.2f);
            }
        }

        private void TrackProfessionTrialQuest(SideQuestDefinition trial)
        {
            if (trial == null) return;
            var session = ResolveSession();
            if (session != null)
            {
                var res = session.TrackSideQuest(trial.QuestId);
                _feedback?.ShowToast(
                    res.Ok ? $"Rastreando Provação: {trial.Title}" : res.Message,
                    res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
            }
            else
            {
                _feedback?.ShowToast($"Objetivo da Provação: {trial.ObjectiveSummary}", CombatFeedbackStyle.AchievementToast, 2.2f);
            }
        }

        public bool ActivateProfessionForHero(string classId)
        {
            if (_unit == null || string.IsNullOrEmpty(classId)) return false;
            if (!string.Equals(_unit.ArcanaClassId, classId, StringComparison.OrdinalIgnoreCase) &&
                _unit.GetLongestActiveCooldown(out string cdSkillId, out float cdRem))
            {
                string cdStr = CombatUnitState.FormatCooldownDuration(cdRem);
                var skDef = JobCatalog.GetSkill(cdSkillId);
                string skName = skDef != null && !string.IsNullOrEmpty(skDef.Name) ? skDef.Name : cdSkillId;
                _feedback?.ShowToast(
                    $"Não é possível trocar de classe enquanto '{skName}' estiver em recarga ({cdStr})!",
                    CombatFeedbackStyle.NormalDamage,
                    2.8f);
                return false;
            }
            var eval = ArcanaProfessionCatalog.EvaluateUnlock(
                classId, GetActiveSideQuestsState(), _unit, GetCurrentStoryChapterIndex(), DevModeController.IsDevModeEnabled);
            if (!eval.IsUnlocked) return false;

            string previousClassId = !string.IsNullOrWhiteSpace(_unit.ArcanaClassId)
                ? _unit.ArcanaClassId
                : ClassSkillBarAndCooldownSystem.ProtagonistClassId;

            if (!ArcanaProfessionCatalog.ApplyProfessionToUnit(_unit, classId))
                return false;

            var session = ResolveSession();
            if (session != null)
            {
                session.SideQuests?.UnlockClass(classId);
                if (session.Party != null && session.Party.Leader != null &&
                    PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(_unit))
                    session.Party.Leader.ArcanaClassId = classId;
                session.NotifyStateChanged();
            }

            var def = AetherChroniclesCatalog.GetClass(classId);
            string className = def != null ? def.Name : classId;
            _feedback?.ShowToast($"Classe alterada com sucesso: {className}!", CombatFeedbackStyle.AchievementToast, 2.2f);
            RefreshHeroInfo();
            RefreshHeaderResourceIndicators();
            TriggerPedestalEnergyPulse(EquipmentSlot.Weapon);
            if (IsOpen && _activeTab == CharacterModalTab.Professions)
                RefreshActiveTabContent();
            if (IsOpen)
                ShowProfessionActivatedModal(previousClassId, classId);
            return true;
        }

        /// <summary>
        /// Modal Cósmico AAA "CLASSE ALTERADA COM SUCESSO" com explosão volumétrica de luz (24 god-rays,
        /// corona supernova, astrolábio dos 22 Arcanos, tripla onda de choque, feixes anamórficos e cometas)
        /// renderizada dinamicamente ATRÁS do modal a 60 FPS.
        /// </summary>
        public void ShowProfessionActivatedModal(string previousClassId, string newClassId)
        {
            CloseProfessionActivatedModal();
            if (_overlay == null || string.IsNullOrEmpty(newClassId)) return;

            var prevDef = AetherChroniclesCatalog.GetClass(previousClassId);
            var prevLeg = prevDef == null ? AetherChroniclesCatalog.GetLegendary(previousClassId) : null;
            var prevProf = ArcanaProfessionCatalog.GetProfile(previousClassId);
            var newDef = AetherChroniclesCatalog.GetClass(newClassId);
            var newProf = ArcanaProfessionCatalog.GetProfile(newClassId);

            string prevName = prevDef != null && !string.IsNullOrEmpty(prevDef.Name)
                ? prevDef.Name
                : (prevLeg != null && !string.IsNullOrEmpty(prevLeg.Name) ? prevLeg.Name : (previousClassId ?? "Sucateiro"));
            string newName = newDef != null && !string.IsNullOrEmpty(newDef.Name) ? newDef.Name : newClassId;
            string prevArcana = prevDef != null
                ? $"ARCANO {ArcanaProfessionCatalog.ToRomanArcana(prevDef.ArcanaNumber)}"
                : (prevLeg != null ? "TIER BASE · ÚNICO" : "CLASSE ANTERIOR");
            string newArcana = newDef != null ? $"ARCANO {ArcanaProfessionCatalog.ToRomanArcana(newDef.ArcanaNumber)}" : "NOVA CLASSE";
            string heroName = _unit != null && !string.IsNullOrWhiteSpace(_unit.Name) ? _unit.Name : "Herói";

            Color pillarCol = newProf != null ? GetProfessionGroupColor(newProf.Group) : CosmicTheme.Cyan;
            Color goldCol = CosmicTheme.Hex(0xFFE9A8);
            _professionActivatedStartTime = Time.unscaledTime;
            _professionActivatedPillarColor = pillarCol;

            var backdrop = new VisualElement { name = "profession_activated_modal_overlay" };
            backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            backdrop.pickingMode = PickingMode.Position;
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.008f, 0.012f, 0.036f, 0.86f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.overflow = Overflow.Hidden;
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    CloseProfessionActivatedModal();
                    evt.StopPropagation();
                }
            });

            // CAMADA 0 (ATRÁS DO MODAL): Explosão Cósmica de Luz AAA Fullscreen (60 FPS Painter2D)
            var explosionBg = new VisualElement
            {
                name = "profession_activated_cosmic_explosion_bg",
                pickingMode = PickingMode.Ignore
            };
            explosionBg.style.position = Position.Absolute;
            explosionBg.style.left = 0; explosionBg.style.right = 0;
            explosionBg.style.top = 0; explosionBg.style.bottom = 0;
            explosionBg.generateVisualContent += ctx =>
            {
                Rect r = explosionBg.contentRect;
                if (r.width < 32f || r.height < 32f) return;
                float elapsed = Mathf.Max(0f, Time.unscaledTime - _professionActivatedStartTime);
                NextGenUpgradeCssVfx.PaintCosmicClassAscensionBackdrop(
                    ctx.painter2D,
                    r,
                    elapsed,
                    _professionActivatedPillarColor,
                    CosmicTheme.Gold);
            };
            backdrop.Add(explosionBg);
            _professionActivatedExplosionLayer = explosionBg;

            // CAMADA 1: Modal Central Cósmico Glassmorphism
            var modal = CreateProfessionPanelCard(CosmicTheme.Gold, "profession_activated_modal_card", withLoreFrame: true);
            modal.AddToClassList(CosmicThemeApplier.SkipClass);
            modal.AddToClassList("pd-cosmic-ascension-card");
            modal.pickingMode = PickingMode.Position;
            modal.style.position = Position.Relative;
            modal.style.width = 720;
            modal.style.maxWidth = Length.Percent(92);
            modal.style.flexDirection = FlexDirection.Column;
            modal.style.alignItems = Align.Center;
            modal.style.borderTopWidth = 3f;
            modal.style.borderBottomWidth = 2.5f;
            modal.style.borderLeftWidth = 1.8f;
            modal.style.borderRightWidth = 1.8f;
            modal.style.borderTopColor = new Color(1.00f, 0.96f, 0.80f, 1f);
            modal.style.borderBottomColor = CosmicTheme.Gold;
            modal.style.borderLeftColor = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.82f);
            modal.style.borderRightColor = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.82f);
            SetBorderRadius(modal.style, 16f);
            CosmicUi.SetPadding(modal, 24, 30);
            _professionActivatedCard = modal;

            // Reflexo especular diagonal (CSS Sheen) deslizando suavemente sobre o card cósmico
            var cardSheen = new VisualElement
            {
                name = "profession_activated_card_sheen",
                pickingMode = PickingMode.Ignore
            };
            cardSheen.style.position = Position.Absolute;
            cardSheen.style.left = 0; cardSheen.style.right = 0;
            cardSheen.style.top = 0; cardSheen.style.bottom = 0;
            cardSheen.style.overflow = Overflow.Hidden;
            SetBorderRadius(cardSheen.style, 15f);
            cardSheen.generateVisualContent += ctx =>
            {
                Rect r = cardSheen.contentRect;
                if (r.width < 24f || r.height < 24f) return;
                float elapsed = Mathf.Max(0f, Time.unscaledTime - _professionActivatedStartTime);
                if (elapsed >= 0.14f && elapsed <= 0.88f)
                {
                    float u = (elapsed - 0.14f) / 0.74f;
                    NextGenUpgradeCssVfx.PaintButtonSpecularSheen(ctx.painter2D, r, u, CosmicTheme.Gold, 1.25f);
                    return;
                }
                float ambientCycle = ((elapsed - 0.88f) * 0.24f) % 1f;
                if (elapsed > 1.2f && ambientCycle >= 0f && ambientCycle < 0.28f)
                {
                    NextGenUpgradeCssVfx.PaintButtonSpecularSheen(ctx.painter2D, r, ambientCycle / 0.28f, _professionActivatedPillarColor, 0.52f);
                }
            };
            modal.Add(cardSheen);
            _professionActivatedCardSheen = cardSheen;

            // Pílula celestial superior
            var crestPill = new VisualElement { pickingMode = PickingMode.Ignore };
            crestPill.style.paddingLeft = 18; crestPill.style.paddingRight = 18;
            crestPill.style.paddingTop = 4; crestPill.style.paddingBottom = 4;
            crestPill.style.marginBottom = 10;
            crestPill.style.backgroundColor = new Color(0.055f, 0.105f, 0.210f, 0.94f);
            SetBorderWidth(crestPill.style, 1.2f);
            SetBorderColor(crestPill.style, new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.82f));
            SetBorderRadius(crestPill.style, 99f);

            var crestLbl = new Label("✦  ASCENSÃO DOS 22 ARCANOS  ✦") { pickingMode = PickingMode.Ignore };
            crestLbl.style.fontSize = 10.5f;
            crestLbl.style.letterSpacing = 2.2f;
            crestLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            crestLbl.style.color = CosmicTheme.Cyan;
            ApplyReadableTextShadow(crestLbl);
            crestPill.Add(crestLbl);
            modal.Add(crestPill);

            // Proclamação Cósmica Principal: CLASSE ALTERADA COM SUCESSO
            var kickerLbl = new Label("CLASSE ALTERADA COM SUCESSO")
            {
                name = "profession_activated_kicker",
                pickingMode = PickingMode.Ignore
            };
            kickerLbl.style.fontSize = 25f;
            kickerLbl.style.letterSpacing = 1.8f;
            kickerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            kickerLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            kickerLbl.style.color = new Color(1.00f, 0.96f, 0.80f, 1f);
            kickerLbl.style.marginBottom = 6;
            kickerLbl.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 14f,
                color = new Color(1.00f, 0.80f, 0.28f, 0.78f)
            };
            modal.Add(kickerLbl);

            // Ornamento divisório celestial (─── ✦ ───)
            var dividerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            dividerRow.style.width = Length.Percent(78);
            dividerRow.style.flexDirection = FlexDirection.Row;
            dividerRow.style.alignItems = Align.Center;
            dividerRow.style.justifyContent = Justify.Center;
            dividerRow.style.marginBottom = 8;

            VisualElement MakeCelestialLine(Color c)
            {
                var ln = new VisualElement { pickingMode = PickingMode.Ignore };
                ln.style.flexGrow = 1;
                ln.style.height = 1.5f;
                ln.style.backgroundColor = c;
                return ln;
            }
            dividerRow.Add(MakeCelestialLine(new Color(CosmicTheme.Gold.r, CosmicTheme.Gold.g, CosmicTheme.Gold.b, 0.55f)));
            var starDiv = new Label("  ✦  ") { pickingMode = PickingMode.Ignore };
            starDiv.style.fontSize = 12f;
            starDiv.style.color = CosmicTheme.Gold;
            dividerRow.Add(starDiv);
            dividerRow.Add(MakeCelestialLine(new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.65f)));
            modal.Add(dividerRow);

            // Título da nova classe arcana + linhagem
            var titleLbl = new Label($"{newName.ToUpperInvariant()} — {newArcana}")
            {
                name = "profession_activated_title",
                pickingMode = PickingMode.Ignore
            };
            titleLbl.style.fontSize = 19.5f;
            titleLbl.style.letterSpacing = 1.2f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleLbl.style.color = goldCol;
            titleLbl.style.marginBottom = 3;
            titleLbl.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 10f,
                color = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.55f)
            };
            modal.Add(titleLbl);

            var session = ResolveSession();
            bool isFemaleHero = session != null && session.Journey != null && session.Journey.HeroIsFemale;
            bool isFemaleUnit = PlanetDiscover.Core.Story.PartyLeaderSwitchRules.ResolveUnitIsFemale(_unit, isFemaleHero);
            SkillTreeSystem.ResolveCharacterBaseTier(_unit, isFemaleUnit, out _, out _, out string baseTierTitlePt, out string baseTierSubPt);

            string subText = newProf != null
                ? $"TIER BASE MANTIDA: {baseTierTitlePt}  ·  {newProf.RoleTitlePt} ({ArcanaProfessionCatalog.GroupTitlePt(newProf.Group)} · Grau {newProf.UnlockTier})"
                : $"TIER BASE MANTIDA: {baseTierTitlePt} ({baseTierSubPt})";
            var subLbl = new Label(subText) { pickingMode = PickingMode.Ignore };
            subLbl.style.fontSize = 12.2f;
            subLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            subLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            subLbl.style.color = pillarCol;
            subLbl.style.whiteSpace = WhiteSpace.Normal;
            subLbl.style.marginBottom = 16;
            ApplyReadableTextShadow(subLbl);
            modal.Add(subLbl);

            // Bloco central AAA: Classe Anterior (X)  »  Nova Classe Ativa (Y)
            var transitionRow = new VisualElement { name = "profession_activated_transition_row", pickingMode = PickingMode.Ignore };
            transitionRow.style.width = Length.Percent(100);
            transitionRow.style.flexDirection = FlexDirection.Row;
            transitionRow.style.alignItems = Align.Stretch;
            transitionRow.style.justifyContent = Justify.SpaceBetween;
            transitionRow.style.marginBottom = 14;

            VisualElement BuildProfessionTransitionCard(string tagText, string clsId, string clsName, string arcanaTag, string roleTag, bool isNew)
            {
                var cardBox = new VisualElement { pickingMode = PickingMode.Ignore };
                cardBox.style.flexGrow = 1;
                cardBox.style.flexBasis = 0;
                cardBox.style.flexDirection = FlexDirection.Row;
                cardBox.style.alignItems = Align.Center;
                cardBox.style.paddingLeft = 14; cardBox.style.paddingRight = 14;
                cardBox.style.paddingTop = 12; cardBox.style.paddingBottom = 12;
                cardBox.style.backgroundColor = isNew
                    ? new Color(0.082f, 0.092f, 0.052f, 0.96f)
                    : new Color(0.026f, 0.044f, 0.090f, 0.94f);
                SetBorderWidth(cardBox.style, isNew ? 1.8f : 1.2f);
                SetBorderColor(cardBox.style, isNew
                    ? new Color(CosmicTheme.Gold.r, CosmicTheme.Gold.g, CosmicTheme.Gold.b, 0.96f)
                    : new Color(0.38f, 0.52f, 0.72f, 0.45f));
                if (isNew)
                {
                    cardBox.style.borderTopWidth = 2.4f;
                    cardBox.style.borderTopColor = new Color(1.00f, 0.96f, 0.76f, 1f);
                }
                SetBorderRadius(cardBox.style, 11f);

                // Retrato da classe
                var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
                thumb.style.width = 66; thumb.style.height = 66;
                thumb.style.flexShrink = 0;
                thumb.style.marginRight = 12;
                thumb.style.overflow = Overflow.Hidden;
                thumb.style.backgroundColor = new Color(0.02f, 0.035f, 0.075f, 1f);
                SetBorderWidth(thumb.style, isNew ? 1.8f : 1.3f);
                SetBorderColor(thumb.style, isNew ? CosmicTheme.Gold : new Color(0.40f, 0.54f, 0.72f, 0.55f));
                SetBorderRadius(thumb.style, 9f);
                thumb.style.position = Position.Relative;
                var tex = LoadProfessionCardTexture(clsId);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    img.style.position = Position.Absolute;
                    img.style.left = 0; img.style.right = 0;
                    img.style.top = -14;
                    img.style.height = 132;
                    thumb.Add(img);
                }
                cardBox.Add(thumb);

                var info = new VisualElement { pickingMode = PickingMode.Ignore };
                info.style.flexDirection = FlexDirection.Column;
                info.style.flexGrow = 1;
                info.style.flexShrink = 1;
                info.style.minWidth = 0;

                var tag = new Label(tagText) { pickingMode = PickingMode.Ignore };
                tag.style.fontSize = 9.5f;
                tag.style.letterSpacing = 1.1f;
                tag.style.unityFontStyleAndWeight = FontStyle.Bold;
                tag.style.color = isNew ? CosmicTheme.Gold : new Color(0.62f, 0.74f, 0.88f, 0.90f);
                tag.style.marginBottom = 3;
                info.Add(tag);

                var nameLbl = new Label(clsName) { pickingMode = PickingMode.Ignore };
                nameLbl.style.fontSize = 16.5f;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = isNew ? goldCol : new Color(0.84f, 0.90f, 0.96f, 0.92f);
                nameLbl.style.whiteSpace = WhiteSpace.Normal;
                ApplyReadableTextShadow(nameLbl);
                info.Add(nameLbl);

                var metaLbl = new Label(arcanaTag) { pickingMode = PickingMode.Ignore };
                metaLbl.style.fontSize = 10.5f;
                metaLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                metaLbl.style.color = isNew ? pillarCol : new Color(0.56f, 0.68f, 0.82f, 0.85f);
                metaLbl.style.marginTop = 2;
                info.Add(metaLbl);

                if (!string.IsNullOrEmpty(roleTag))
                {
                    var rLbl = new Label(roleTag) { pickingMode = PickingMode.Ignore };
                    rLbl.style.fontSize = 10.5f;
                    rLbl.style.color = new Color(0.74f, 0.84f, 0.94f, 0.85f);
                    rLbl.style.whiteSpace = WhiteSpace.Normal;
                    rLbl.style.marginTop = 1;
                    info.Add(rLbl);
                }

                cardBox.Add(info);
                return cardBox;
            }

            var prevCard = BuildProfessionTransitionCard(
                "CLASSE ANTERIOR",
                previousClassId,
                prevName,
                prevArcana,
                prevProf != null ? prevProf.RoleTitlePt : "",
                isNew: false);
            prevCard.name = "profession_activated_previous_card";

            var arrowBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            arrowBadge.style.width = 50;
            arrowBadge.style.height = 50;
            arrowBadge.style.alignSelf = Align.Center;
            arrowBadge.style.alignItems = Align.Center;
            arrowBadge.style.justifyContent = Justify.Center;
            arrowBadge.style.flexShrink = 0;
            arrowBadge.style.marginLeft = 12;
            arrowBadge.style.marginRight = 12;
            arrowBadge.style.backgroundColor = new Color(0.14f, 0.11f, 0.04f, 0.98f);
            SetBorderWidth(arrowBadge.style, 2.0f);
            SetBorderColor(arrowBadge.style, CosmicTheme.Gold);
            SetBorderRadius(arrowBadge.style, 25f);
            _professionActivatedArrowBadge = arrowBadge;

            var arrowLbl = new Label("»") { pickingMode = PickingMode.Ignore };
            arrowLbl.style.fontSize = 27f;
            arrowLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            arrowLbl.style.color = new Color(1.00f, 0.94f, 0.66f, 1f);
            arrowLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            arrowLbl.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 10f,
                color = new Color(1.00f, 0.80f, 0.25f, 0.80f)
            };
            arrowBadge.Add(arrowLbl);

            var nextCard = BuildProfessionTransitionCard(
                "★  NOVA CLASSE ATIVA",
                newClassId,
                newName,
                newArcana,
                newProf != null ? newProf.RoleTitlePt : "",
                isNew: true);
            nextCard.name = "profession_activated_new_card";

            transitionRow.Add(prevCard);
            transitionRow.Add(arrowBadge);
            transitionRow.Add(nextCard);
            modal.Add(transitionRow);

            // Faixa cósmica de atributos base sincronizados da nova classe
            if (newProf != null)
            {
                var statsRow = new VisualElement { name = "profession_activated_stats_strip", pickingMode = PickingMode.Ignore };
                statsRow.style.width = Length.Percent(100);
                statsRow.style.flexDirection = FlexDirection.Row;
                statsRow.style.justifyContent = Justify.SpaceBetween;
                statsRow.style.marginBottom = 14;

                void AddStatChip(string label, int val, Color accent, bool isLast = false)
                {
                    var chip = new VisualElement { pickingMode = PickingMode.Ignore };
                    chip.AddToClassList("pd-cosmic-stat-chip");
                    if (!isLast) chip.style.marginRight = 6;
                    var kLbl = new Label(label) { pickingMode = PickingMode.Ignore };
                    kLbl.style.fontSize = 9.5f;
                    kLbl.style.letterSpacing = 1.0f;
                    kLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    kLbl.style.color = new Color(0.66f, 0.78f, 0.92f, 0.92f);
                    var vLbl = new Label(val.ToString()) { pickingMode = PickingMode.Ignore };
                    vLbl.style.fontSize = 14.5f;
                    vLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    vLbl.style.color = accent;
                    chip.Add(kLbl);
                    chip.Add(vLbl);
                    statsRow.Add(chip);
                }

                AddStatChip("VIDA", newProf.DefaultMaxHp, new Color(1.00f, 0.44f, 0.56f, 1f));
                AddStatChip("MANA", newProf.DefaultMaxMp, new Color(0.36f, 0.86f, 1.00f, 1f));
                AddStatChip("ATAQUE", newProf.DefaultAtk, new Color(1.00f, 0.80f, 0.36f, 1f));
                AddStatChip("MAGIA", newProf.DefaultMag, new Color(0.76f, 0.56f, 1.00f, 1f));
                AddStatChip("DEFESA", newProf.DefaultDef, new Color(0.46f, 0.94f, 0.74f, 1f));
                AddStatChip("VELOC.", newProf.DefaultSpeed, new Color(0.68f, 0.92f, 1.00f, 1f), isLast: true);
                modal.Add(statsRow);
            }

            // Caixa de resumo organizado (texto elegante e claro)
            var summaryBox = new VisualElement { name = "profession_activated_summary_box", pickingMode = PickingMode.Ignore };
            summaryBox.style.width = Length.Percent(100);
            summaryBox.style.backgroundColor = new Color(0.018f, 0.032f, 0.072f, 0.94f);
            SetBorderWidth(summaryBox.style, 1f);
            SetBorderColor(summaryBox.style, new Color(0.32f, 0.62f, 0.90f, 0.44f));
            SetBorderRadius(summaryBox.style, 10f);
            summaryBox.style.paddingLeft = 18; summaryBox.style.paddingRight = 18;
            summaryBox.style.paddingTop = 12; summaryBox.style.paddingBottom = 12;
            summaryBox.style.marginBottom = 18;

            var summaryLead = new Label($"A convergência estelar de {heroName} foi selada: {prevName}  »  {newName}.")
            {
                name = "profession_activated_summary_text",
                pickingMode = PickingMode.Ignore
            };
            summaryLead.style.fontSize = 13.5f;
            summaryLead.style.unityFontStyleAndWeight = FontStyle.Bold;
            summaryLead.style.color = Color.white;
            summaryLead.style.whiteSpace = WhiteSpace.Normal;
            summaryLead.style.marginBottom = 6;
            ApplyReadableTextShadow(summaryLead);
            summaryBox.Add(summaryLead);

            void AddHighlightLine(string text, Color accent)
            {
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.FlexStart;
                row.style.marginBottom = 4;

                var dot = new Label("✦ ") { pickingMode = PickingMode.Ignore };
                dot.style.fontSize = 12f;
                dot.style.unityFontStyleAndWeight = FontStyle.Bold;
                dot.style.color = accent;
                dot.style.flexShrink = 0;

                var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
                lbl.style.fontSize = 12f;
                lbl.style.color = new Color(0.84f, 0.91f, 0.98f, 1f);
                lbl.style.whiteSpace = WhiteSpace.Normal;
                lbl.style.flexShrink = 1;

                row.Add(dot);
                row.Add(lbl);
                summaryBox.Add(row);
            }

            AddHighlightLine("Atributos base da linhagem, árvore de magias e habilidades ativas foram sincronizados imediatamente.", EmeraldGlow);
            if (newDef != null && newDef.AllowedEquipment != null && newDef.AllowedEquipment.Length > 0)
                AddHighlightLine("Armamentos e trajes compatíveis: " + string.Join(" · ", newDef.AllowedEquipment) + ".", CosmicTheme.Gold);

            modal.Add(summaryBox);

            // Botão principal dourado Tailwind acetinado
            var okBtn = new Button(CloseProfessionActivatedModal)
            {
                name = "profession_activated_continue_btn",
                text = "✦  CONTINUAR  [Enter / Esc]"
            };
            okBtn.AddToClassList("pd-tw-btn");
            okBtn.AddToClassList("pd-tw-btn-gold");
            okBtn.style.height = 46;
            okBtn.style.minWidth = 264;
            okBtn.style.paddingLeft = 28;
            okBtn.style.paddingRight = 28;
            okBtn.style.fontSize = 14.5f;
            modal.Add(okBtn);

            backdrop.Add(modal);
            _professionActivatedOverlay = backdrop;
            _overlay.Add(backdrop);
            backdrop.BringToFront();
            UpdateProfessionActivatedCosmicVfx();
        }
    }
}
