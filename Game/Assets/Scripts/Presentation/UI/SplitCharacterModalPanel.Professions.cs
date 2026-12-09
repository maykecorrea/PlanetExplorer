using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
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
    /// - Cards verticais 3D:  Resources/Textures/UI/Professions/Cards/card_{classId}.png  (fallback: Portraits/{classId})
    /// - Fundo câmara 3D:     Resources/Textures/UI/Professions/bg_profession_chamber.png (fallback: bg_classes_sanctuary)
    /// - Pedestal central:    Resources/Textures/UI/Professions/pedestal_profession_holo.png (fallback: bg_hero_pedestal_sidebar)
    /// - Molduras de pilar:   Resources/Textures/UI/Professions/frame_card_{ordem|equilibrio|caos}.png
    /// - Moldura do radar:    Resources/Textures/UI/Professions/frame_radar_panel.png
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private const string ProfArtRoot = "Textures/UI/Professions/";
        private const string ProfCardsArtRoot = "Textures/UI/Professions/Cards/";
        private static readonly Color EmeraldGlow = CosmicTheme.Hex(0x4EE69E);

        private string _selectedMuralClassId = "vanguarda";
        private string _inspectingProfessionClassId = "";
        private string _unlockPopupClassId = "";
        private VisualElement _professionUnlockPopupOverlay;
        private VisualElement _professionActivatedOverlay;
        private VisualElement _professionSkillHoverModal;
        private Image _professionDetail3DImage;
        private bool _isDraggingProfessionStage;
        private float _lastProfessionDragX;
        private float _lastProfessionDragY;
        private static Texture2D _fallbackProfessionsTabIcon;

        public string InspectingProfessionClassId => _inspectingProfessionClassId;
        public string UnlockPopupProfessionClassId => _unlockPopupClassId;
        public bool IsProfessionUnlockPopupOpen => !string.IsNullOrEmpty(_unlockPopupClassId) && _professionUnlockPopupOverlay != null;
        public bool IsProfessionActivatedModalOpen => _professionActivatedOverlay != null && _professionActivatedOverlay.parent != null;

        public void CloseProfessionActivatedModal()
        {
            if (_professionActivatedOverlay != null)
            {
                _professionActivatedOverlay.RemoveFromHierarchy();
                _professionActivatedOverlay = null;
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

        private static Texture2D LoadProfessionCardTexture(string classId)
        {
            if (string.IsNullOrEmpty(classId)) return null;
            // 1) Arte vertical personalizada gerada no Google Flow baseada no 3D
            var custom = Resources.Load<Texture2D>(ProfCardsArtRoot + "card_" + classId);
            if (custom != null) return custom;
            // 2) Fallback automático para o retrato oficial já existente em Resources/Textures/UI/Portraits/
            return Resources.Load<Texture2D>("Textures/UI/Portraits/" + classId);
        }

        private void BuildProfessionsView(VisualElement host)
        {
            host.style.paddingTop = 4;
            host.style.paddingBottom = 4;
            host.style.paddingLeft = 6;
            host.style.paddingRight = 6;

            if (!string.IsNullOrEmpty(_inspectingProfessionClassId) &&
                ArcanaProfessionCatalog.GetProfile(_inspectingProfessionClassId) != null)
            {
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
            bar.style.height = 42;
            bar.style.flexShrink = 0;
            bar.style.marginBottom = 8;
            bar.style.paddingLeft = 6;
            bar.style.paddingRight = 6;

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
            container.style.flexDirection = FlexDirection.Column;
            container.style.flexGrow = 1;
            container.style.flexShrink = 1;
            container.style.minHeight = 0;
            container.style.position = Position.Relative;
            container.style.overflow = Overflow.Hidden;
            CosmicSkin.Attach(container, CosmicSurface.Panel, CosmicTheme.Cyan).Chamfer = 12f;
            SetPadding(container.style, 10f);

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

            // Badge esquerda: Profissão ativa atual | Badge direita: X / 22 DESBLOQUEADAS
            string activeClassName = "Herdeiro de ANU";
            if (_unit != null && !string.IsNullOrEmpty(_unit.ArcanaClassId))
            {
                var curDef = AetherChroniclesCatalog.GetClass(_unit.ArcanaClassId);
                if (curDef != null) activeClassName = curDef.Name;
            }
            var activeChip = CosmicUi.Badge($"ATUAL: {activeClassName.ToUpperInvariant()}", CosmicTheme.Gold, out _, size: 11);
            var countChip = CosmicUi.Badge($"{unlockedCount} / {allProfiles.Count} DESBLOQUEADAS", CosmicTheme.Cyan, out _, size: 11);

            container.Add(BuildProfessionsStandardHeader(activeChip, countChip));

            // Referências dinâmicas da barra inferior (atualizam no hover instantaneamente sem reconstruir)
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
                if (footerNameLbl != null)
                    footerNameLbl.text = $"{d.Name.ToUpperInvariant()} — ARCANO {ArcanaProfessionCatalog.ToRomanArcana(d.ArcanaNumber)}";
                if (footerRoleLbl != null)
                    footerRoleLbl.text = $"{p.RoleTitlePt} · {ArcanaProfessionCatalog.TierLabelPt(p.UnlockTier)}";
                if (footerStatusLbl != null)
                {
                    bool isCur = _unit != null && string.Equals(_unit.ArcanaClassId, classId, StringComparison.OrdinalIgnoreCase);
                    footerStatusLbl.text = isCur ? "ATIVA" : (ev.IsUnlocked ? "DESBLOQUEADA" : "BLOQUEADA");
                    footerStatusLbl.style.color = isCur ? CosmicTheme.Gold : (ev.IsUnlocked ? EmeraldGlow : CosmicTheme.Hex(0xFF9C72));
                }
                if (footerHpFill != null)
                    footerHpFill.style.width = Length.Percent(Mathf.Clamp01(p.DefaultMaxHp / 290f) * 100f);
                if (footerDefFill != null)
                    footerDefFill.style.width = Length.Percent(Mathf.Clamp01(p.DefaultDef / 34f) * 100f);
                if (footerPowFill != null)
                    footerPowFill.style.width = Length.Percent(Mathf.Clamp01(Mathf.Max(p.DefaultAtk, p.DefaultMag) / 58f) * 100f);
                if (footerActionBtn != null)
                    footerActionBtn.text = ev.IsUnlocked ? "INSPECIONAR E CONFIRMAR" : "VER COMO DESBLOQUEAR";
            };

            // Corpo do Mural: 3 pilares lado a lado (ORDEM | EQUILÍBRIO | CAOS) ocupando 100% da largura
            var pillarsRow = new VisualElement { name = "professions_pillars_row" };
            pillarsRow.style.flexDirection = FlexDirection.Row;
            pillarsRow.style.alignItems = Align.Stretch;
            pillarsRow.style.flexGrow = 1;
            pillarsRow.style.flexShrink = 1;
            pillarsRow.style.minHeight = 0;
            pillarsRow.style.marginBottom = 10;

            var groups = new[] { ArcanaProfessionGroup.Ordem, ArcanaProfessionGroup.Equilibrio, ArcanaProfessionGroup.Caos };
            for (int g = 0; g < groups.Length; g++)
            {
                var grp = groups[g];
                var grpList = ArcanaProfessionCatalog.GetByGroup(grp);
                Color grpCol = GetProfessionGroupColor(grp);

                var col = new VisualElement { name = "professions_pillar_" + grp.ToString().ToLowerInvariant() };
                col.style.flexDirection = FlexDirection.Column;
                col.style.flexGrow = grpList.Count; // proporcional ao nº de cards (8 / 7 / 7)
                col.style.flexShrink = 1;
                col.style.flexBasis = 0;
                col.style.minWidth = 0;
                col.style.minHeight = 0;
                if (g < groups.Length - 1)
                    col.style.marginRight = 14;

                var grpHeader = new Label(ArcanaProfessionCatalog.GroupTitlePt(grp));
                grpHeader.style.fontSize = 15;
                grpHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
                grpHeader.style.letterSpacing = 2.4f;
                grpHeader.style.color = grpCol;
                grpHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
                grpHeader.style.marginBottom = 6;
                grpHeader.style.textShadow = CosmicUi.Glow(grpCol, 6f, 0.5f);
                col.Add(grpHeader);

                // 2 fileiras de fatias verticais altas (4+4 para Ordem; 4+3 para Equilíbrio e Caos)
                int splitIdx = Mathf.CeilToInt(grpList.Count * 0.5f);
                for (int rowIdx = 0; rowIdx < 2; rowIdx++)
                {
                    var cardRow = new VisualElement();
                    cardRow.style.flexDirection = FlexDirection.Row;
                    cardRow.style.alignItems = Align.Stretch;
                    cardRow.style.justifyContent = Justify.Center;
                    cardRow.style.flexGrow = 1;
                    cardRow.style.flexShrink = 1;
                    cardRow.style.minHeight = 0;
                    if (rowIdx == 0) cardRow.style.marginBottom = 8;

                    int start = rowIdx == 0 ? 0 : splitIdx;
                    int end = rowIdx == 0 ? splitIdx : grpList.Count;
                    for (int idx = start; idx < end; idx++)
                    {
                        var prof = grpList[idx];
                        var eval = ArcanaProfessionCatalog.EvaluateUnlock(prof.ClassId, sideQuests, _unit, chapter, devOverride);
                        bool isSelected = string.Equals(_selectedMuralClassId, prof.ClassId, StringComparison.OrdinalIgnoreCase);
                        bool isActive = _unit != null && string.Equals(_unit.ArcanaClassId, prof.ClassId, StringComparison.OrdinalIgnoreCase);

                        var card = BuildProfessionVerticalBannerCard(
                            prof, eval, grpCol, isSelected, isActive,
                            onHover: cid =>
                            {
                                _selectedMuralClassId = cid;
                                refreshFooter(cid);
                            },
                            onClick: cid =>
                            {
                                var clickEval = ArcanaProfessionCatalog.EvaluateUnlock(cid, sideQuests, _unit, chapter, devOverride);
                                if (clickEval.IsUnlocked)
                                    OpenProfessionDetail(cid);
                                else
                                    ShowProfessionUnlockModal(cid);
                            });
                        if (idx < end - 1) card.style.marginRight = 6;
                        cardRow.Add(card);
                    }
                    col.Add(cardRow);
                }

                pillarsRow.Add(col);
            }
            container.Add(pillarsRow);

            // Barra inferior do Mural (Print 3): Nome + Arcano + Função + Vida/Escudo/Poder + Botão CONFIRMAR/INSPECIONAR
            var footer = new VisualElement { name = "professions_mural_footer" };
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.alignItems = Align.Center;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.height = 68;
            footer.style.flexShrink = 0;
            footer.style.paddingLeft = 18;
            footer.style.paddingRight = 18;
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
            container.Add(footer);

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
                }
            }

            host.Add(container);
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
            Color pillarCol = GetProfessionGroupColor(prof.Group);

            var backdrop = new VisualElement { name = "profession_unlock_popup_overlay" };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.01f, 0.015f, 0.035f, 0.80f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                    CloseProfessionUnlockModal();
            });

            var modal = CreateProfessionPanelCard(CosmicTheme.Hex(0xFFB35C), "profession_unlock_popup_card", withLoreFrame: true);
            modal.style.width = 620;
            modal.style.maxWidth = Length.Percent(88);
            modal.style.maxHeight = Length.Percent(88);
            modal.style.flexDirection = FlexDirection.Column;
            CosmicUi.SetPadding(modal, 22, 26);

            // Cabeçalho: Nome da Classe + Pilar + Botão Fechar
            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 8;

            var titleStack = new VisualElement();
            titleStack.style.flexDirection = FlexDirection.Column;
            var kicker = new Label($"{ArcanaProfessionCatalog.GroupTitlePt(prof.Group)}  ·  {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)} (GRAU {prof.UnlockTier})");
            kicker.style.fontSize = 11.5f;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.letterSpacing = 1.4f;
            kicker.style.color = pillarCol;
            ApplyReadableTextShadow(kicker);

            var classHeader = new Label($"{def.Name.ToUpperInvariant()} — ARCANO {ArcanaProfessionCatalog.ToRomanArcana(def.ArcanaNumber)}");
            classHeader.style.fontSize = 20;
            classHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            classHeader.style.letterSpacing = 1.4f;
            classHeader.style.color = CosmicTheme.Hex(0xFFE7A4);
            ApplyReadableTextShadow(classHeader);

            titleStack.Add(kicker);
            titleStack.Add(classHeader);

            var closeBtn = new Button(CloseProfessionUnlockModal) { text = "FECHAR [ESC]" };
            closeBtn.AddToClassList("pd-btn-secondary");
            closeBtn.style.height = 32;
            closeBtn.style.paddingLeft = 12;
            closeBtn.style.paddingRight = 12;
            closeBtn.style.fontSize = 11.5f;

            topRow.Add(titleStack);
            topRow.Add(closeBtn);
            modal.Add(topRow);

            // Breve resumo & equipamentos compatíveis
            var roleLbl = new Label($"{prof.RoleTitlePt} — {def.CosmicOrigin}");
            roleLbl.style.fontSize = 12.5f;
            roleLbl.style.color = CosmicTheme.Hex(0xD2E0F4);
            roleLbl.style.whiteSpace = WhiteSpace.Normal;
            roleLbl.style.marginBottom = 10;
            ApplyReadableTextShadow(roleLbl);
            modal.Add(roleLbl);

            // Bloco Principal: COMO DESBLOQUEAR ESTA PROFISSÃO
            var reqBox = new VisualElement { name = "profession_unlock_popup_requirements" };
            reqBox.style.backgroundColor = new Color(0.02f, 0.03f, 0.07f, 0.92f);
            SetBorderWidth(reqBox.style, 1.2f);
            SetBorderColor(reqBox.style, new Color(1f, 0.70f, 0.36f, 0.45f));
            SetBorderRadius(reqBox.style, 8f);
            CosmicUi.SetPadding(reqBox, 14, 16);
            reqBox.style.marginBottom = 14;

            var lockTitle = new Label("COMO DESBLOQUEAR ESTA PROFISSÃO");
            lockTitle.style.fontSize = 13.5f;
            lockTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            lockTitle.style.letterSpacing = 1.2f;
            lockTitle.style.color = CosmicTheme.Hex(0xFFB37A);
            lockTitle.style.marginBottom = 8;
            ApplyReadableTextShadow(lockTitle);
            reqBox.Add(lockTitle);

            if (eval.TrialQuest != null)
            {
                var qDesc = new Label(eval.TrialQuest.Description);
                qDesc.style.fontSize = 12.5f;
                qDesc.style.color = CosmicTheme.Hex(0xE8F0FC);
                qDesc.style.whiteSpace = WhiteSpace.Normal;
                qDesc.style.marginBottom = 8;
                ApplyReadableTextShadow(qDesc);
                reqBox.Add(qDesc);

                float pct = eval.TrialRequired > 0 ? Mathf.Clamp01((float)eval.TrialProgress / eval.TrialRequired) : 0f;
                var progTrack = new VisualElement();
                progTrack.style.height = 8;
                progTrack.style.width = Length.Percent(100);
                progTrack.style.backgroundColor = new Color(0.06f, 0.09f, 0.16f, 0.95f);
                SetBorderRadius(progTrack.style, 4f);
                progTrack.style.overflow = Overflow.Hidden;
                progTrack.style.marginBottom = 10;
                var progFill = new VisualElement();
                progFill.style.height = Length.Percent(100);
                progFill.style.width = Length.Percent(pct * 100f);
                progFill.style.backgroundColor = CosmicTheme.Hex(0xFFB35C);
                progTrack.Add(progFill);
                reqBox.Add(progTrack);
            }

            for (int i = 0; i < eval.Requirements.Count; i++)
            {
                var req = eval.Requirements[i];
                var rRow = new VisualElement();
                rRow.style.flexDirection = FlexDirection.Row;
                rRow.style.alignItems = Align.FlexStart;
                rRow.style.marginBottom = 7;

                var mark = new Label(req.Satisfied ? "✓" : "✕");
                mark.style.fontSize = 14;
                mark.style.unityFontStyleAndWeight = FontStyle.Bold;
                mark.style.color = req.Satisfied ? EmeraldGlow : CosmicTheme.Hex(0xFF8A65);
                mark.style.marginRight = 8;
                mark.style.flexShrink = 0;
                ApplyReadableTextShadow(mark);

                var txt = new Label(req.LabelPt);
                txt.style.fontSize = 13;
                txt.style.color = req.Satisfied ? CosmicTheme.Hex(0xA8F0C4) : CosmicTheme.Hex(0xF0F5FF);
                txt.style.whiteSpace = WhiteSpace.Normal;
                txt.style.flexShrink = 1;
                ApplyReadableTextShadow(txt);

                rRow.Add(mark);
                rRow.Add(txt);
                reqBox.Add(rRow);
            }
            modal.Add(reqBox);

            // Rodapé de ações: Aceitar Provação (se disponível) + Ver Prévia 3D
            var footerBtns = new VisualElement();
            footerBtns.style.flexDirection = FlexDirection.Row;
            footerBtns.style.justifyContent = Justify.FlexEnd;
            footerBtns.style.alignItems = Align.Center;

            if (eval.TrialQuest != null && eval.TrialStatus == SideQuestStatus.Available)
            {
                var acceptBtn = new Button(() =>
                {
                    var session = ResolveSession();
                    if (session != null && session.SideQuests != null)
                    {
                        bool accepted = SideQuestCatalog.AcceptQuest(
                            session.SideQuests, eval.TrialQuest.QuestId, GetCurrentStoryChapterIndex(), out string msg);
                        _feedback?.ShowToast(
                            accepted ? $"Provação aceita: {eval.TrialQuest.Title}!" : msg,
                            accepted ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                        RefreshActiveTabContent();
                    }
                    else
                    {
                        _feedback?.ShowToast($"Procure {eval.TrialQuest.GiverName} para iniciar: {eval.TrialQuest.ObjectiveSummary}", CombatFeedbackStyle.AchievementToast, 2.2f);
                    }
                })
                {
                    name = "profession_popup_accept_trial_btn",
                    text = "ACEITAR PROVAÇÃO DE DESBLOQUEIO"
                };
                acceptBtn.style.height = 40;
                acceptBtn.style.paddingLeft = 18;
                acceptBtn.style.paddingRight = 18;
                acceptBtn.style.marginRight = 10;
                acceptBtn.style.fontSize = 12.5f;
                acceptBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
                acceptBtn.style.color = CosmicTheme.Hex(0xFFF3D4);
                acceptBtn.style.backgroundColor = new Color(0.32f, 0.16f, 0.05f, 0.96f);
                SetBorderWidth(acceptBtn.style, 1.5f);
                SetBorderColor(acceptBtn.style, CosmicTheme.Hex(0xFFB35C));
                SetBorderRadius(acceptBtn.style, 6f);
                footerBtns.Add(acceptBtn);
            }

            var preview3DBtn = new Button(() => OpenProfessionDetail(classId))
            {
                name = "profession_popup_preview_3d_btn",
                text = "VER PRÉVIA 3D"
            };
            preview3DBtn.style.height = 40;
            preview3DBtn.style.paddingLeft = 18;
            preview3DBtn.style.paddingRight = 18;
            preview3DBtn.style.fontSize = 12.5f;
            preview3DBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            preview3DBtn.style.color = CosmicTheme.Hex(0xDDF4FF);
            preview3DBtn.style.backgroundColor = new Color(0.06f, 0.16f, 0.28f, 0.94f);
            SetBorderWidth(preview3DBtn.style, 1.4f);
            SetBorderColor(preview3DBtn.style, CosmicTheme.Cyan);
            SetBorderRadius(preview3DBtn.style, 6f);
            footerBtns.Add(preview3DBtn);

            modal.Add(footerBtns);
            backdrop.Add(modal);
            return backdrop;
        }

        private VisualElement BuildProfessionVerticalBannerCard(
            ArcanaProfessionProfile prof,
            ArcanaUnlockEvaluation eval,
            Color pillarColor,
            bool isSelected,
            bool isActive,
            Action<string> onHover,
            Action<string> onClick)
        {
            var def = AetherChroniclesCatalog.GetClass(prof.ClassId);
            string displayName = def != null ? def.Name.ToUpperInvariant() : prof.ClassId.ToUpperInvariant();

            var card = new VisualElement { name = "profession_card_" + prof.ClassId };
            card.style.flexGrow = 1;
            card.style.flexShrink = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 64;
            card.style.minHeight = 130;
            card.style.position = Position.Relative;
            card.style.overflow = Overflow.Hidden;
            card.style.backgroundColor = new Color(0.03f, 0.05f, 0.11f, 0.96f);
            SetBorderRadius(card.style, 6f);
            string framePath = ProfArtRoot + "frame_card_" + prof.Group.ToString().ToLowerInvariant();
            var frameTex = Resources.Load<Texture2D>(framePath);
            bool hasCustomFrame = frameTex != null;

            Color baseBorder = isActive || isSelected
                ? CosmicTheme.Gold
                : new Color(pillarColor.r, pillarColor.g, pillarColor.b, eval.IsUnlocked ? 0.68f : 0.30f);
            SetBorderWidth(card.style, hasCustomFrame ? 0f : (isActive || isSelected ? 2.2f : 1.2f));
            SetBorderColor(card.style, baseBorder);
            card.pickingMode = PickingMode.Position;
            card.tooltip = $"{displayName} (Arcano {ArcanaProfessionCatalog.ToRomanArcana(def != null ? def.ArcanaNumber : 0)}) — {(eval.IsUnlocked ? "Desbloqueada · Clique para inspecionar e equipar" : "Bloqueada · Clique para ver requisitos de desbloqueio")}";

            // Arte vertical personalizada (Flow) ou retrato oficial
            var tex = LoadProfessionCardTexture(prof.ClassId);
            if (tex != null)
            {
                var art = new VisualElement { pickingMode = PickingMode.Ignore };
                art.style.position = Position.Absolute;
                float inset = hasCustomFrame ? 3f : 0f;
                art.style.left = inset; art.style.top = inset; art.style.right = inset; art.style.bottom = inset;
                art.style.backgroundImage = new StyleBackground(tex);
                art.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                art.style.opacity = eval.IsUnlocked ? 0.98f : 0.44f;
                card.Add(art);
            }

            // Vinheta inferior escura para leitura cristalina do nome
            var shade = new VisualElement { pickingMode = PickingMode.Ignore };
            shade.style.position = Position.Absolute;
            shade.style.left = hasCustomFrame ? 3f : 0f;
            shade.style.right = hasCustomFrame ? 3f : 0f;
            shade.style.bottom = hasCustomFrame ? 3f : 0f;
            shade.style.height = Length.Percent(42);
            shade.generateVisualContent += ctx =>
            {
                Rect r = shade.contentRect;
                if (r.width < 2f || r.height < 2f) return;
                var p = ctx.painter2D;
                for (int s = 0; s < 5; s++)
                {
                    float y0 = r.height * (s / 5f);
                    float y1 = r.height * ((s + 1) / 5f);
                    float alpha = s >= 3 ? 1f : Mathf.Pow((s + 1) / 5f, 1.4f) * 0.90f;   // faixa do nome: 100% opaca
                    p.fillColor = new Color(0.015f, 0.025f, 0.06f, alpha);
                    p.BeginPath();
                    p.MoveTo(new Vector2(0, y0));
                    p.LineTo(new Vector2(r.width, y0));
                    p.LineTo(new Vector2(r.width, y1));
                    p.LineTo(new Vector2(0, y1));
                    p.ClosePath();
                    p.Fill();
                }
            };
            card.Add(shade);

            // Moldura personalizada opcional do pilar (Flow — oca e transparente ao redor)
            if (hasCustomFrame)
            {
                var frameEl = new VisualElement { pickingMode = PickingMode.Ignore };
                frameEl.style.position = Position.Absolute;
                frameEl.style.left = 0; frameEl.style.top = 0; frameEl.style.right = 0; frameEl.style.bottom = 0;
                frameEl.style.backgroundImage = new StyleBackground(frameTex);
                frameEl.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                frameEl.style.opacity = eval.IsUnlocked ? 0.98f : 0.62f;
                card.Add(frameEl);
            }

            // Rim dourado discreto para destaque de seleção / hover sem conflitar com a moldura Flow
            var focusRim = new VisualElement { pickingMode = PickingMode.Ignore };
            focusRim.style.position = Position.Absolute;
            focusRim.style.left = 1; focusRim.style.top = 1; focusRim.style.right = 1; focusRim.style.bottom = 1;
            SetBorderRadius(focusRim.style, 5f);
            SetBorderColor(focusRim.style, CosmicTheme.Gold);
            SetBorderWidth(focusRim.style, isActive || isSelected ? 2f : 0f);
            focusRim.style.opacity = isActive || isSelected ? 0.92f : 0f;
            card.Add(focusRim);

            // Topo: Selo de Grau (T1..T5) + Estado (ATIVA ou cadeado)
            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.style.position = Position.Absolute;
            float safeX = hasCustomFrame ? 10f : 4f;
            float safeTop = hasCustomFrame ? 10f : 4f;
            topRow.style.left = safeX; topRow.style.right = safeX; topRow.style.top = safeTop;
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;

            var tierPill = new Label($"G{prof.UnlockTier}");
            tierPill.style.fontSize = 9;
            tierPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            tierPill.style.color = prof.UnlockTier >= 4 ? CosmicTheme.Hex(0xFFE99A) : CosmicTheme.TextTitle;
            tierPill.style.backgroundColor = new Color(0.02f, 0.04f, 0.10f, 0.84f);
            tierPill.style.paddingLeft = 4; tierPill.style.paddingRight = 4;
            tierPill.style.paddingTop = 1; tierPill.style.paddingBottom = 1;
            SetBorderRadius(tierPill.style, 3f);
            SetBorderWidth(tierPill.style, 1f);
            SetBorderColor(tierPill.style, new Color(pillarColor.r, pillarColor.g, pillarColor.b, 0.55f));
            topRow.Add(tierPill);

            if (isActive)
            {
                var actPill = new Label("★");
                actPill.style.fontSize = 11;
                actPill.style.color = CosmicTheme.Gold;
                actPill.style.backgroundColor = new Color(0.18f, 0.13f, 0.02f, 0.90f);
                actPill.style.paddingLeft = 4; actPill.style.paddingRight = 4;
                SetBorderRadius(actPill.style, 3f);
                topRow.Add(actPill);
            }
            else if (!eval.IsUnlocked)
            {
                var lockIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                lockIcon.style.width = 16;
                lockIcon.style.height = 16;
                lockIcon.generateVisualContent += ctx => PaintMiniPadlock(ctx.painter2D, lockIcon.contentRect);
                topRow.Add(lockIcon);
            }
            card.Add(topRow);

            // Rodapé do card: Nome da classe
            var nameLbl = new Label(displayName);
            nameLbl.pickingMode = PickingMode.Ignore;
            nameLbl.style.position = Position.Absolute;
            nameLbl.style.left = hasCustomFrame ? 9f : 3f;
            nameLbl.style.right = hasCustomFrame ? 9f : 3f;
            nameLbl.style.bottom = hasCustomFrame ? 11f : 5f;
            nameLbl.style.fontSize = 10.5f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            nameLbl.style.color = isActive || isSelected ? CosmicTheme.Hex(0xFFF0B5) : (eval.IsUnlocked ? Color.white : CosmicTheme.Hex(0xA6B4C8));
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            nameLbl.style.overflow = Overflow.Hidden;
            card.Add(nameLbl);

            card.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!hasCustomFrame)
                {
                    SetBorderColor(card.style, CosmicTheme.Gold);
                    SetBorderWidth(card.style, 2.2f);
                }
                SetBorderWidth(focusRim.style, 2f);
                focusRim.style.opacity = 0.96f;
                onHover?.Invoke(prof.ClassId);
            });
            card.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (!hasCustomFrame)
                {
                    SetBorderColor(card.style, baseBorder);
                    SetBorderWidth(card.style, isActive || isSelected ? 2.2f : 1.2f);
                }
                SetBorderWidth(focusRim.style, isActive || isSelected ? 2f : 0f);
                focusRim.style.opacity = isActive || isSelected ? 0.92f : 0f;
            });
            card.RegisterCallback<ClickEvent>(evt =>
            {
                onClick?.Invoke(prof.ClassId);
                evt.StopPropagation();
            });

            return card;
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

            // Carrega o modelo 3D REAL desta classe no palco dedicado
            PreviewClassOnHeroStage(classId);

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

            string statusText = isCurrentActive
                ? "PROFISSÃO ATIVA"
                : (eval.IsUnlocked ? $"DESBLOQUEADA · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}" : $"BLOQUEADA · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}");
            Color statusCol = isCurrentActive ? CosmicTheme.Gold : (eval.IsUnlocked ? EmeraldGlow : CosmicTheme.Hex(0xFF8A65));
            var statusChip = CosmicUi.Badge(statusText, statusCol, out _, size: 11);

            root.Add(BuildProfessionsStandardHeader(backBtn, statusChip));

            // Corpo Principal em 3 Colunas: [Esquerda: Lore & Desbloqueio/Ativar] | [Centro: 3D em Pé + 5 Habilidades] | [Direita: Roda Radar Hexagonal]
            var body = new VisualElement { name = "profession_detail_body" };
            body.style.flexDirection = FlexDirection.Row;
            body.style.alignItems = Align.Stretch;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;

            _professionSkillHoverModal = BuildProfessionSkillHoverModalHost(pillarCol);

            body.Add(BuildProfessionLeftColumn(prof, def, eval, pillarCol, isCurrentActive));
            body.Add(BuildProfessionCenter3DColumn(prof, def, pillarCol));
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
                var lockCard = CreateProfessionPanelCard(CosmicTheme.Hex(0xFF8A5B), "profession_unlock_requirements_card", withLoreFrame: true);
                lockCard.style.marginBottom = 10;

                var lockHeader = new Label("COMO DESBLOQUEAR ESTA PROFISSÃO");
                lockHeader.style.fontSize = 13;
                lockHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
                lockHeader.style.letterSpacing = 1.2f;
                lockHeader.style.color = CosmicTheme.Hex(0xFFB37A);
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
                    progFill.style.backgroundColor = CosmicTheme.Hex(0xFFB35C);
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

                // Botão para aceitar a Provação diretamente se estiver disponível
                if (eval.TrialQuest != null && eval.TrialStatus == SideQuestStatus.Available)
                {
                    var acceptBtn = new Button(() =>
                    {
                        var session = ResolveSession();
                        if (session != null && session.SideQuests != null)
                        {
                            bool accepted = SideQuestCatalog.AcceptQuest(
                                session.SideQuests, eval.TrialQuest.QuestId, GetCurrentStoryChapterIndex(), out string msg);
                            _feedback?.ShowToast(
                                accepted ? $"Provação aceita: {eval.TrialQuest.Title}!" : msg,
                                accepted ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.0f);
                            RefreshActiveTabContent();
                        }
                        else
                        {
                            _feedback?.ShowToast($"Procure {eval.TrialQuest.GiverName} para iniciar: {eval.TrialQuest.ObjectiveSummary}", CombatFeedbackStyle.AchievementToast, 2.2f);
                        }
                    })
                    {
                        name = "profession_accept_trial_btn",
                        text = "ACEITAR PROVAÇÃO DE DESBLOQUEIO"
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
            var actionBtn = new Button(() =>
            {
                if (!eval.IsUnlocked)
                {
                    _feedback?.ShowToast("Conclua os requisitos listados acima para desbloquear esta profissão.", CombatFeedbackStyle.NormalDamage, 1.8f);
                    return;
                }
                if (isCurrentActive) return;
                ActivateProfessionForHero(prof.ClassId);
            })
            {
                name = "profession_activate_btn",
                text = isCurrentActive
                    ? "★  PROFISSÃO ATIVA"
                    : (eval.IsUnlocked ? "ATIVAR ESTA PROFISSÃO" : "BLOQUEADA — VER REQUISITOS")
            };
            actionBtn.style.height = 46;
            actionBtn.style.flexShrink = 0;
            actionBtn.style.marginTop = 8;
            actionBtn.style.fontSize = 14;
            actionBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            actionBtn.style.letterSpacing = 1.4f;
            SetBorderRadius(actionBtn.style, 7f);
            SetBorderWidth(actionBtn.style, 1.6f);
            if (isCurrentActive)
            {
                actionBtn.style.color = CosmicTheme.Hex(0xFFE7A4);
                actionBtn.style.backgroundColor = new Color(0.18f, 0.14f, 0.05f, 0.90f);
                SetBorderColor(actionBtn.style, CosmicTheme.Gold);
            }
            else if (eval.IsUnlocked)
            {
                actionBtn.style.color = Color.white;
                actionBtn.style.backgroundColor = new Color(0.08f, 0.28f, 0.34f, 0.96f);
                SetBorderColor(actionBtn.style, CosmicTheme.Cyan);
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
            Color pillarCol)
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

            // Palco 3D central (personagem em pé no centro sobre pedestal holográfico!)
            var stageHost = new VisualElement { name = "profession_3d_stage_host" };
            stageHost.style.flexGrow = 1;
            stageHost.style.flexShrink = 1;
            stageHost.style.minHeight = 240;
            stageHost.style.width = Length.Percent(100);
            stageHost.style.position = Position.Relative;
            stageHost.style.alignItems = Align.Center;
            stageHost.style.justifyContent = Justify.Center;
            stageHost.style.overflow = Overflow.Hidden;
            stageHost.tooltip = "Arraste para girar o modelo 3D da profissão";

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
                ringEl.style.opacity = 0.48f;
                stageBox.Add(ringEl);
            }

            // 2) Pedestal holográfico: o centro do disco superior da arte fica exatamente sob os pés do modelo 3D
            //    e o disco é bem mais largo que a base do herói.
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
            _professionDetail3DImage.scaleMode = ScaleMode.StretchToFill; // a caixa já tem a proporção exata do RT
            _professionDetail3DImage.pickingMode = PickingMode.Ignore;
            _professionDetail3DImage.style.position = Position.Absolute;
            _professionDetail3DImage.style.left = 0; _professionDetail3DImage.style.right = 0;
            _professionDetail3DImage.style.top = 0; _professionDetail3DImage.style.bottom = 0;
            if (_heroStage != null && _heroStage.StageTexture != null)
                _professionDetail3DImage.image = _heroStage.StageTexture;
            stageBox.Add(_professionDetail3DImage);

            stageHost.RegisterCallback<GeometryChangedEvent>(_ => LayoutProfessionStageBox(stageHost, stageBox));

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

            // Botões discretos de rotação na base do palco 3D
            var rotBar = new VisualElement();
            rotBar.style.position = Position.Absolute;
            rotBar.style.bottom = 6;
            rotBar.style.flexDirection = FlexDirection.Row;
            rotBar.style.alignItems = Align.Center;
            rotBar.style.justifyContent = Justify.Center;
            rotBar.Add(MakeCompactRotateButton("◂ Girar", () => _heroStage?.RotateCharacter(-22f)));
            rotBar.Add(MakeCompactRotateButton("↺ Frente", () => _heroStage?.ResetCameraOrbit()));
            rotBar.Add(MakeCompactRotateButton("Girar ▸", () => _heroStage?.RotateCharacter(22f)));
            stageHost.Add(rotBar);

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
        // COLUNA DIREITA: RODA RADAR HEXAGONAL DE ATRIBUTOS DEFAULT (Print 5!)
        // =========================================================================
        private VisualElement BuildProfessionRightRadarColumn(
            ArcanaProfessionProfile prof,
            ArcanaClassDefinition def,
            Color pillarCol)
        {
            var col = new VisualElement { name = "profession_detail_right_radar_col" };
            col.style.flexDirection = FlexDirection.Column;
            col.style.alignItems = Align.Stretch;
            col.style.justifyContent = Justify.SpaceBetween;
            col.style.flexGrow = 0.96f;
            col.style.flexShrink = 1;
            col.style.flexBasis = 0;
            col.style.minWidth = 290;
            col.style.overflow = Overflow.Hidden;

            var radarFrameTex = Resources.Load<Texture2D>(ProfArtRoot + "frame_radar_panel");
            bool hasRadarFrame = radarFrameTex != null;
            if (hasRadarFrame)
            {
                // Sem nenhum painel/borda externa atrás: mantém APENAS o modal com a moldura de pedra esculpida!
                col.style.backgroundColor = Color.clear;
                SetBorderWidth(col.style, 0f);
                col.style.paddingTop = 22;
                col.style.paddingBottom = 18;
                col.style.paddingLeft = 22;
                col.style.paddingRight = 22;

                // Sombra interna contida estritamente dentro da janela vazada da pedra (nunca vaza fora da moldura)
                var innerScrim = new VisualElement { pickingMode = PickingMode.Ignore };
                innerScrim.style.position = Position.Absolute;
                innerScrim.style.left = Length.Percent(12);
                innerScrim.style.right = Length.Percent(12);
                innerScrim.style.top = Length.Percent(12);
                innerScrim.style.bottom = Length.Percent(9);
                innerScrim.style.backgroundColor = new Color(0.012f, 0.018f, 0.044f, 0.78f);
                SetBorderRadius(innerScrim.style, 4f);
                col.Add(innerScrim);

                var frameBg = new VisualElement { pickingMode = PickingMode.Ignore };
                frameBg.style.position = Position.Absolute;
                frameBg.style.left = 0; frameBg.style.top = 0; frameBg.style.right = 0; frameBg.style.bottom = 0;
                frameBg.style.backgroundImage = new StyleBackground(radarFrameTex);
                frameBg.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                frameBg.style.opacity = 1.0f;
                col.Add(frameBg);
            }
            else
            {
                CosmicSkin.Attach(col, CosmicSurface.Panel, pillarCol).Chamfer = 10f;
                col.Add(CreateDarkCardShadowScrim(0.86f, 8f));
                CosmicUi.SetPadding(col, 14, 14);
            }

            // Topo ornamentado (igual ao Print 5: ✦ GUARDIÃO DO EQUILÍBRIO ✦)
            var topTitle = new Label($"✦  {prof.PillarSubtitlePt}  ✦");
            topTitle.style.fontSize = 14;
            topTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            topTitle.style.letterSpacing = 1.6f;
            topTitle.style.color = CosmicTheme.Hex(0xF5D992);
            topTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            topTitle.style.marginBottom = hasRadarFrame ? 24 : 4;
            ApplyReadableTextShadow(topTitle);
            col.Add(topTitle);

            var subCap = new Label($"ATRIBUTOS PADRÃO · {ArcanaProfessionCatalog.TierLabelPt(prof.UnlockTier)}");
            subCap.style.fontSize = 10.5f;
            subCap.style.color = CosmicTheme.Hex(0xC8D8EC);
            subCap.style.unityTextAlign = TextAnchor.MiddleCenter;
            subCap.style.marginBottom = 6;
            ApplyReadableTextShadow(subCap);
            col.Add(subCap);

            // Roda Radar Hexagonal (6 eixos: Ataque, Defesa, Mobilidade, Controle, Energia, Dificuldade)
            var radarBox = new VisualElement { name = "profession_hex_radar_wheel" };
            radarBox.style.position = Position.Relative;
            radarBox.style.flexGrow = 1;
            radarBox.style.minHeight = 230;
            radarBox.style.maxHeight = 285;
            radarBox.style.width = Length.Percent(100);
            radarBox.style.marginBottom = 8;

            float[] values =
            {
                prof.RadarAttack / 100f,
                prof.RadarDefense / 100f,
                prof.RadarMobility / 100f,
                prof.RadarControl / 100f,
                prof.RadarEnergy / 100f,
                prof.RadarDifficulty / 100f
            };
            Color radarCol = prof.Group == ArcanaProfessionGroup.Ordem
                ? CosmicTheme.Hex(0xF5B942)
                : (prof.Group == ArcanaProfessionGroup.Equilibrio ? CosmicTheme.Hex(0x42DCE8) : CosmicTheme.Hex(0xF26478));

            var radarCanvas = new VisualElement { name = "profession_radar_canvas", pickingMode = PickingMode.Ignore };
            radarCanvas.style.position = Position.Absolute;
            radarCanvas.style.left = 0; radarCanvas.style.top = 0; radarCanvas.style.right = 0; radarCanvas.style.bottom = 0;
            radarCanvas.generateVisualContent += ctx => PaintHexagonalRadarWheel(ctx.painter2D, radarCanvas.contentRect, values, radarCol);
            radarBox.Add(radarCanvas);

            // 6 rótulos posicionados ao redor dos vértices do hexágono (100% PT-BR, idênticos ao Print 5!)
            AddRadarVertexLabel(radarBox, "Ataque",     50f,  3f, TextAnchor.UpperCenter);
            AddRadarVertexLabel(radarBox, "Defesa",     89f, 25f, TextAnchor.MiddleLeft);
            AddRadarVertexLabel(radarBox, "Mobilidade", 89f, 72f, TextAnchor.MiddleLeft);
            AddRadarVertexLabel(radarBox, "Controle",   50f, 94f, TextAnchor.LowerCenter);
            AddRadarVertexLabel(radarBox, "Energia",    11f, 72f, TextAnchor.MiddleRight);
            AddRadarVertexLabel(radarBox, "Dificuldade",11f, 25f, TextAnchor.MiddleRight);

            col.Add(radarBox);

            // Tabela limpa dos 6 Atributos Default reais da profissão (escalando conforme dificuldade/grau)
            var statsGrid = new VisualElement { name = "profession_default_stats_grid" };
            statsGrid.style.flexDirection = FlexDirection.Row;
            statsGrid.style.flexWrap = Wrap.Wrap;
            statsGrid.style.justifyContent = Justify.SpaceBetween;
            statsGrid.style.paddingTop = 8;
            statsGrid.style.borderTopWidth = 1f;
            statsGrid.style.borderTopColor = new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.30f);

            statsGrid.Add(CreateDefaultStatPill("Vida Base", prof.DefaultMaxHp.ToString(), CosmicTheme.Life));
            statsGrid.Add(CreateDefaultStatPill("Mana Base", prof.DefaultMaxMp.ToString(), CosmicTheme.Cyan));
            statsGrid.Add(CreateDefaultStatPill("Ataque Base", prof.DefaultAtk.ToString(), CosmicTheme.Gold));
            statsGrid.Add(CreateDefaultStatPill("Magia Base", prof.DefaultMag.ToString(), CosmicTheme.Violet));
            statsGrid.Add(CreateDefaultStatPill("Defesa Base", prof.DefaultDef.ToString(), CosmicTheme.Hex(0x88D0FF)));
            statsGrid.Add(CreateDefaultStatPill("Velocidade", prof.DefaultSpeed.ToString(), EmeraldGlow));
            col.Add(statsGrid);

            var scalingNote = new Label("Quanto mais avançada e difícil de desbloquear a profissão, maiores os atributos padrão concedidos ao herói.");
            scalingNote.style.fontSize = 10.5f;
            scalingNote.style.color = CosmicTheme.Hex(0xC2D4EA);
            scalingNote.style.unityTextAlign = TextAnchor.MiddleCenter;
            scalingNote.style.whiteSpace = WhiteSpace.Normal;
            scalingNote.style.marginTop = 6;
            ApplyReadableTextShadow(scalingNote);
            col.Add(scalingNote);

            return col;
        }

        private static void AddRadarVertexLabel(VisualElement parent, string text, float pctX, float pctY, TextAnchor align)
        {
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.style.position = Position.Absolute;
            lbl.style.fontSize = 11.5f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = CosmicTheme.Hex(0xE8F0FC);
            lbl.style.unityTextAlign = align;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            ApplyReadableTextShadow(lbl);

            if (align == TextAnchor.UpperCenter || align == TextAnchor.LowerCenter)
            {
                lbl.style.left = Length.Percent(20);
                lbl.style.right = Length.Percent(20);
                if (align == TextAnchor.UpperCenter) lbl.style.top = 2;
                else lbl.style.bottom = 2;
            }
            else if (align == TextAnchor.MiddleLeft)
            {
                lbl.style.left = Length.Percent(pctX - 10f);
                lbl.style.top = Length.Percent(pctY - 4f);
            }
            else
            {
                lbl.style.right = Length.Percent(100f - pctX - 10f);
                lbl.style.top = Length.Percent(pctY - 4f);
            }
            parent.Add(lbl);
        }

        private static VisualElement CreateDefaultStatPill(string label, string value, Color accent)
        {
            var pill = new VisualElement();
            pill.style.width = Length.Percent(48);
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.justifyContent = Justify.SpaceBetween;
            pill.style.alignItems = Align.Center;
            pill.style.paddingLeft = 8;
            pill.style.paddingRight = 8;
            pill.style.paddingTop = 5;
            pill.style.paddingBottom = 5;
            pill.style.marginBottom = 5;
            pill.style.backgroundColor = new Color(0.03f, 0.055f, 0.12f, 0.85f);
            SetBorderWidth(pill.style, 1f);
            SetBorderColor(pill.style, new Color(accent.r, accent.g, accent.b, 0.32f));
            SetBorderRadius(pill.style, 5f);

            var l = new Label(label);
            l.style.fontSize = 11;
            l.style.color = CosmicTheme.Hex(0xD2E0F4);
            ApplyReadableTextShadow(l);

            var v = new Label(value);
            v.style.fontSize = 13;
            v.style.unityFontStyleAndWeight = FontStyle.Bold;
            v.style.color = accent;
            ApplyReadableTextShadow(v);

            pill.Add(l);
            pill.Add(v);
            return pill;
        }

        private static void PaintHexagonalRadarWheel(Painter2D p, Rect rect, float[] vals, Color accent)
        {
            if (rect.width < 40f || rect.height < 40f || vals == null || vals.Length < 6) return;
            Vector2 c = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float maxR = Mathf.Min(rect.width * 0.31f, rect.height * 0.36f);

            // 4 teias hexagonais concêntricas
            for (int ring = 1; ring <= 4; ring++)
            {
                float r = maxR * (ring / 4f);
                p.lineWidth = ring == 4 ? 1.4f : 0.9f;
                p.strokeColor = new Color(accent.r, accent.g, accent.b, ring == 4 ? 0.50f : 0.24f);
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

            // 6 eixos radiais do centro aos vértices
            p.lineWidth = 0.9f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.25f);
            for (int i = 0; i < 6; i++)
            {
                float ang = (-90f + i * 60f) * Mathf.Deg2Rad;
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(Mathf.Cos(ang) * maxR, Mathf.Sin(ang) * maxR));
                p.Stroke();
            }

            // Brilho central difuso
            for (int g = 3; g >= 1; g--)
            {
                p.fillColor = new Color(accent.r, accent.g, accent.b, 0.06f * (4 - g));
                p.BeginPath();
                p.Arc(c, maxR * 0.22f * g, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // Polígono preenchido com os 6 valores da classe
            var pts = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float ang = (-90f + i * 60f) * Mathf.Deg2Rad;
                float r = maxR * Mathf.Clamp(vals[i], 0.12f, 1.0f);
                pts[i] = c + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
            }

            p.fillColor = new Color(accent.r, accent.g, accent.b, 0.28f);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
            {
                if (i == 0) p.MoveTo(pts[i]); else p.LineTo(pts[i]);
            }
            p.ClosePath();
            p.Fill();

            // Contorno brilhante duplo (halo + linha nítida)
            p.lineWidth = 4.2f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.35f);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
            {
                if (i == 0) p.MoveTo(pts[i]); else p.LineTo(pts[i]);
            }
            p.ClosePath();
            p.Stroke();

            p.lineWidth = 1.9f;
            p.strokeColor = Color.Lerp(accent, Color.white, 0.35f);
            p.BeginPath();
            for (int i = 0; i < 6; i++)
            {
                if (i == 0) p.MoveTo(pts[i]); else p.LineTo(pts[i]);
            }
            p.ClosePath();
            p.Stroke();

            // Pontos luminosos nos 6 vértices
            for (int i = 0; i < 6; i++)
            {
                p.fillColor = new Color(accent.r, accent.g, accent.b, 0.45f);
                p.BeginPath();
                p.Arc(pts[i], 5.5f, 0f, 360f);
                p.ClosePath();
                p.Fill();

                p.fillColor = new Color(1f, 0.98f, 0.90f, 0.98f);
                p.BeginPath();
                p.Arc(pts[i], 2.6f, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }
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
            if (session != null && session.Party != null && session.Party.Leader != null)
                session.Party.Leader.ArcanaClassId = classId;

            var def = AetherChroniclesCatalog.GetClass(classId);
            string className = def != null ? def.Name : classId;
            _feedback?.ShowToast($"Profissão ativada: {className}!", CombatFeedbackStyle.AchievementToast, 2.0f);
            RefreshHeroInfo();
            RefreshHeaderResourceIndicators();
            if (IsOpen && _activeTab == CharacterModalTab.Professions)
                RefreshActiveTabContent();
            if (IsOpen)
                ShowProfessionActivatedModal(previousClassId, classId);
            return true;
        }

        /// <summary>
        /// Modal AAA exibido ao ativar uma profissão: mostra a transição visual e organizada
        /// "Profissão Anterior (X) » Nova Profissão Ativa (Y)" com retratos das classes, linhagem e resumo dos benefícios.
        /// </summary>
        public void ShowProfessionActivatedModal(string previousClassId, string newClassId)
        {
            CloseProfessionActivatedModal();
            if (_overlay == null || string.IsNullOrEmpty(newClassId)) return;

            var prevDef = AetherChroniclesCatalog.GetClass(previousClassId);
            var prevProf = ArcanaProfessionCatalog.GetProfile(previousClassId);
            var newDef = AetherChroniclesCatalog.GetClass(newClassId);
            var newProf = ArcanaProfessionCatalog.GetProfile(newClassId);

            string prevName = prevDef != null && !string.IsNullOrEmpty(prevDef.Name) ? prevDef.Name : (previousClassId ?? "Sucateiro");
            string newName = newDef != null && !string.IsNullOrEmpty(newDef.Name) ? newDef.Name : newClassId;
            string prevArcana = prevDef != null ? $"ARCANO {ArcanaProfessionCatalog.ToRomanArcana(prevDef.ArcanaNumber)}" : "CLASSE ANTERIOR";
            string newArcana = newDef != null ? $"ARCANO {ArcanaProfessionCatalog.ToRomanArcana(newDef.ArcanaNumber)}" : "NOVA CLASSE";
            string heroName = _unit != null && !string.IsNullOrWhiteSpace(_unit.Name) ? _unit.Name : "Herói";

            Color pillarCol = newProf != null ? GetProfessionGroupColor(newProf.Group) : CosmicTheme.Cyan;
            Color goldCol = CosmicTheme.Hex(0xFFE7A4);

            var backdrop = new VisualElement { name = "profession_activated_modal_overlay" };
            backdrop.AddToClassList(CosmicThemeApplier.SkipClass);
            backdrop.pickingMode = PickingMode.Position;
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.012f, 0.020f, 0.050f, 0.84f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    CloseProfessionActivatedModal();
                    evt.StopPropagation();
                }
            });

            var modal = CreateProfessionPanelCard(CosmicTheme.Gold, "profession_activated_modal_card", withLoreFrame: true);
            modal.AddToClassList(CosmicThemeApplier.SkipClass);
            modal.pickingMode = PickingMode.Position;
            modal.style.width = 680;
            modal.style.maxWidth = Length.Percent(92);
            modal.style.flexDirection = FlexDirection.Column;
            modal.style.alignItems = Align.Center;
            modal.style.borderTopWidth = 3f;
            modal.style.borderTopColor = CosmicTheme.Gold;
            SetBorderRadius(modal.style, 14f);
            CosmicUi.SetPadding(modal, 26, 30);

            PDDesignSystem.AttachSoftModalBacklight(backdrop, modal, CosmicTheme.Gold, pillarCol);

            // Faixa superior de confirmação
            var kickerPill = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerPill.style.paddingLeft = 16; kickerPill.style.paddingRight = 16;
            kickerPill.style.paddingTop = 4; kickerPill.style.paddingBottom = 4;
            kickerPill.style.marginBottom = 10;
            kickerPill.style.backgroundColor = new Color(0.05f, 0.14f, 0.18f, 0.94f);
            SetBorderWidth(kickerPill.style, 1f);
            SetBorderColor(kickerPill.style, new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.72f));
            SetBorderRadius(kickerPill.style, 99f);

            var kickerLbl = new Label("✦  PROFISSÃO ATIVADA COM SUCESSO  ✦")
            {
                name = "profession_activated_kicker",
                pickingMode = PickingMode.Ignore
            };
            kickerLbl.style.fontSize = 11.5f;
            kickerLbl.style.letterSpacing = 1.8f;
            kickerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            kickerLbl.style.color = CosmicTheme.Cyan;
            ApplyReadableTextShadow(kickerLbl);
            kickerPill.Add(kickerLbl);
            modal.Add(kickerPill);

            // Título principal da nova profissão
            var titleLbl = new Label($"{newName.ToUpperInvariant()} — {newArcana}")
            {
                name = "profession_activated_title",
                pickingMode = PickingMode.Ignore
            };
            titleLbl.style.fontSize = 23f;
            titleLbl.style.letterSpacing = 1.2f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            titleLbl.style.color = goldCol;
            titleLbl.style.marginBottom = 4;
            titleLbl.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 10f,
                color = new Color(1.00f, 0.78f, 0.28f, 0.48f)
            };
            modal.Add(titleLbl);

            string subText = newProf != null
                ? $"{newProf.RoleTitlePt}  ·  {ArcanaProfessionCatalog.GroupTitlePt(newProf.Group)} (Grau {newProf.UnlockTier})"
                : "Nova linhagem arcana canalizada";
            var subLbl = new Label(subText) { pickingMode = PickingMode.Ignore };
            subLbl.style.fontSize = 13f;
            subLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            subLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            subLbl.style.color = pillarCol;
            subLbl.style.marginBottom = 18;
            ApplyReadableTextShadow(subLbl);
            modal.Add(subLbl);

            // Bloco central AAA: Profissão Atual (X)  >>  Profissão Escolhida (Y)
            var transitionRow = new VisualElement { name = "profession_activated_transition_row", pickingMode = PickingMode.Ignore };
            transitionRow.style.width = Length.Percent(100);
            transitionRow.style.flexDirection = FlexDirection.Row;
            transitionRow.style.alignItems = Align.Stretch;
            transitionRow.style.justifyContent = Justify.SpaceBetween;
            transitionRow.style.marginBottom = 18;

            VisualElement BuildProfessionTransitionCard(string tagText, string clsId, string clsName, string arcanaTag, string roleTag, bool isNew)
            {
                var cardBox = new VisualElement { pickingMode = PickingMode.Ignore };
                cardBox.style.flexGrow = 1;
                cardBox.style.flexBasis = 0;
                cardBox.style.flexDirection = FlexDirection.Row;
                cardBox.style.alignItems = Align.Center;
                cardBox.style.paddingLeft = 14; cardBox.style.paddingRight = 14;
                cardBox.style.paddingTop = 14; cardBox.style.paddingBottom = 14;
                cardBox.style.backgroundColor = isNew
                    ? new Color(0.085f, 0.095f, 0.045f, 0.96f)
                    : new Color(0.032f, 0.052f, 0.100f, 0.94f);
                SetBorderWidth(cardBox.style, isNew ? 1.8f : 1.2f);
                SetBorderColor(cardBox.style, isNew
                    ? new Color(CosmicTheme.Gold.r, CosmicTheme.Gold.g, CosmicTheme.Gold.b, 0.92f)
                    : new Color(0.38f, 0.52f, 0.72f, 0.45f));
                SetBorderRadius(cardBox.style, 10f);

                // Retrato da classe
                var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
                thumb.style.width = 66; thumb.style.height = 66;
                thumb.style.flexShrink = 0;
                thumb.style.marginRight = 12;
                thumb.style.overflow = Overflow.Hidden;
                thumb.style.backgroundColor = new Color(0.02f, 0.035f, 0.075f, 1f);
                SetBorderWidth(thumb.style, 1.4f);
                SetBorderColor(thumb.style, isNew ? CosmicTheme.Gold : new Color(0.40f, 0.54f, 0.72f, 0.55f));
                SetBorderRadius(thumb.style, 8f);
                var tex = LoadProfessionCardTexture(clsId);
                if (tex != null)
                {
                    var img = new Image { image = tex, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
                    img.style.width = Length.Percent(100); img.style.height = Length.Percent(100);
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
                "PROFISSÃO ANTERIOR",
                previousClassId,
                prevName,
                prevArcana,
                prevProf != null ? prevProf.RoleTitlePt : "",
                isNew: false);
            prevCard.name = "profession_activated_previous_card";

            var arrowBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            arrowBadge.style.width = 48;
            arrowBadge.style.height = 48;
            arrowBadge.style.alignSelf = Align.Center;
            arrowBadge.style.alignItems = Align.Center;
            arrowBadge.style.justifyContent = Justify.Center;
            arrowBadge.style.flexShrink = 0;
            arrowBadge.style.marginLeft = 12;
            arrowBadge.style.marginRight = 12;
            arrowBadge.style.backgroundColor = new Color(0.12f, 0.10f, 0.04f, 0.96f);
            SetBorderWidth(arrowBadge.style, 1.6f);
            SetBorderColor(arrowBadge.style, CosmicTheme.Gold);
            SetBorderRadius(arrowBadge.style, 24f);

            var arrowLbl = new Label("»") { pickingMode = PickingMode.Ignore };
            arrowLbl.style.fontSize = 26f;
            arrowLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            arrowLbl.style.color = CosmicTheme.Gold;
            arrowLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            arrowBadge.Add(arrowLbl);

            var nextCard = BuildProfessionTransitionCard(
                "★  NOVA PROFISSÃO ATIVA",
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

            // Caixa de resumo organizado (texto elegante e claro)
            var summaryBox = new VisualElement { name = "profession_activated_summary_box", pickingMode = PickingMode.Ignore };
            summaryBox.style.width = Length.Percent(100);
            summaryBox.style.backgroundColor = new Color(0.020f, 0.036f, 0.078f, 0.92f);
            SetBorderWidth(summaryBox.style, 1f);
            SetBorderColor(summaryBox.style, new Color(0.30f, 0.58f, 0.86f, 0.40f));
            SetBorderRadius(summaryBox.style, 10f);
            summaryBox.style.paddingLeft = 18; summaryBox.style.paddingRight = 18;
            summaryBox.style.paddingTop = 14; summaryBox.style.paddingBottom = 14;
            summaryBox.style.marginBottom = 20;

            var summaryLead = new Label($"A troca de profissão de {heroName} foi concluída: {prevName}  »  {newName}.")
            {
                name = "profession_activated_summary_text",
                pickingMode = PickingMode.Ignore
            };
            summaryLead.style.fontSize = 13.5f;
            summaryLead.style.unityFontStyleAndWeight = FontStyle.Bold;
            summaryLead.style.color = Color.white;
            summaryLead.style.whiteSpace = WhiteSpace.Normal;
            summaryLead.style.marginBottom = 8;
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

            AddHighlightLine("Atributos base da linhagem, árvore de magias e habilidades ativas foram atualizados imediatamente.", EmeraldGlow);
            if (newDef != null && newDef.AllowedEquipment != null && newDef.AllowedEquipment.Length > 0)
                AddHighlightLine("Armamentos e trajes compatíveis: " + string.Join(" · ", newDef.AllowedEquipment) + ".", CosmicTheme.Gold);

            modal.Add(summaryBox);

            // Botão principal dourado
            var okBtn = PDDesignSystem.CreateButton("CONTINUAR  [Enter / Esc]", PDButtonStyle.Gold, CloseProfessionActivatedModal, height: 44f);
            okBtn.name = "profession_activated_continue_btn";
            okBtn.style.minWidth = 240;
            okBtn.style.paddingLeft = 24;
            okBtn.style.paddingRight = 24;
            okBtn.style.fontSize = 14f;
            modal.Add(okBtn);

            backdrop.Add(modal);
            _professionActivatedOverlay = backdrop;
            _overlay.Add(backdrop);
            backdrop.BringToFront();
        }
    }
}
