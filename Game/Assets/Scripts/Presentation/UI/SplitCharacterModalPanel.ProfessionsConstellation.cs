using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Quests;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Layout AAA de Seleção de Classe em Constelação Cósmica (22 Arcanos — ORDEM / EQUILÍBRIO / CAOS):
    /// - Reaproveita 100% das artes oficiais já existentes (Cards/card_{id}.png e Silhouettes/silhouette_{id}.png)
    ///   recortadas em medalhões circulares com molduras metálicas exclusivas por pilar;
    /// - Conecta as classes exatamente pelos pré-requisitos reais de <see cref="AetherChroniclesCatalog"/>
    ///   avaliados em tempo real via <see cref="ArcanaProfessionConstellationRules"/>;
    /// - Ilumina dinamicamente cada conexão concluída na cor vibrante do pilar (com gradiente cromático em
    ///   sinergias entre pilares + partículas de fótons viajando em 60 FPS ao longo da curva de Bézier);
    /// - Foco inteligente no hover: destaca toda a cadeia de pré-requisitos e evoluções da classe sob o cursor,
    ///   exibe pílulas de progresso (ex.: "NV. 2/2 ✓") nos nós conectados e abre um tooltip flutuante de sinergia.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string ProfConstellationStylesheetResource = "UI/ProfessionConstellation";
        public const string ProfConstellationBackdropResource = "Textures/UI/Professions/Constellation/bg_arcana_constellation_sanctum";
        public const string ProfConstellationRingOrdemResource = "Textures/UI/Professions/Constellation/ring_node_ordem";
        public const string ProfConstellationRingEquilibrioResource = "Textures/UI/Professions/Constellation/ring_node_equilibrio";
        public const string ProfConstellationRingCaosResource = "Textures/UI/Professions/Constellation/ring_node_caos";
        public const string ProfConstellationHaloOrdemResource = "Textures/UI/Professions/Constellation/halo_apex_ordem";
        public const string ProfConstellationHaloEquilibrioResource = "Textures/UI/Professions/Constellation/halo_apex_equilibrio";
        public const string ProfConstellationHaloCaosResource = "Textures/UI/Professions/Constellation/halo_apex_caos";

        private static StyleSheet _professionConstellationSheet;

        private sealed class ConstellationNodeVisual
        {
            public ArcanaConstellationNode Data;
            public VisualElement Root;
            public VisualElement MedallionBox;
            public VisualElement PortraitClip;
            public VisualElement RingOverlay;
            public VisualElement LabelStack;
            public VisualElement Nameplate;
            public Label ReqPill;
            public VisualElement HaloEl;
            public float HaloBaseRotation;
            public float HaloSpinDegPerSec;
            public Vector2 ScreenCenter;
            public float RingDiameter;
        }

        private VisualElement _constellationStage;
        private VisualElement _constellationLinesCanvas;
        private VisualElement _constellationTooltip;
        private VisualElement _constellationTipAccent;
        private Label _constellationTipKicker;
        private Label _constellationTipTitle;
        private Label _constellationTipRole;
        private VisualElement _constellationTipReqsContainer;
        private Label _constellationTipEvolves;
        private Label _constellationTipHint;
        private ArcanaConstellationSnapshot _constellationSnapshot;
        private readonly List<ConstellationNodeVisual> _constellationNodeVisuals = new List<ConstellationNodeVisual>(22);
        private readonly Dictionary<string, ConstellationNodeVisual> _constellationNodeById =
            new Dictionary<string, ConstellationNodeVisual>(StringComparer.OrdinalIgnoreCase);
        private string _constellationHoveredClassId = "";
        private float _constellationLastStageW;
        private float _constellationLastStageH;

        private static readonly Color OrdemConstColor = CosmicTheme.Hex(0xF6C95E);
        private static readonly Color EquilibrioConstColor = CosmicTheme.Hex(0x49EEDB);
        private static readonly Color CaosConstColor = CosmicTheme.Hex(0xFF4B84);

        private static Color GetConstellationPillarColor(ArcanaProfessionGroup group)
        {
            switch (group)
            {
                case ArcanaProfessionGroup.Ordem: return OrdemConstColor;
                case ArcanaProfessionGroup.Equilibrio: return EquilibrioConstColor;
                case ArcanaProfessionGroup.Caos: return CaosConstColor;
                default: return OrdemConstColor;
            }
        }

        private static Texture2D LoadConstellationRingTexture(ArcanaProfessionGroup group)
        {
            switch (group)
            {
                case ArcanaProfessionGroup.Ordem: return Resources.Load<Texture2D>(ProfConstellationRingOrdemResource);
                case ArcanaProfessionGroup.Equilibrio: return Resources.Load<Texture2D>(ProfConstellationRingEquilibrioResource);
                case ArcanaProfessionGroup.Caos: return Resources.Load<Texture2D>(ProfConstellationRingCaosResource);
                default: return Resources.Load<Texture2D>(ProfConstellationRingOrdemResource);
            }
        }

        private static Texture2D LoadConstellationHaloTexture(ArcanaProfessionGroup group)
        {
            switch (group)
            {
                case ArcanaProfessionGroup.Ordem: return Resources.Load<Texture2D>(ProfConstellationHaloOrdemResource);
                case ArcanaProfessionGroup.Equilibrio: return Resources.Load<Texture2D>(ProfConstellationHaloEquilibrioResource);
                case ArcanaProfessionGroup.Caos: return Resources.Load<Texture2D>(ProfConstellationHaloCaosResource);
                default: return Resources.Load<Texture2D>(ProfConstellationHaloOrdemResource);
            }
        }

        private static void EnsureProfessionConstellationStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_professionConstellationSheet == null)
                _professionConstellationSheet = Resources.Load<StyleSheet>(ProfConstellationStylesheetResource);
            if (_professionConstellationSheet != null && !target.styleSheets.Contains(_professionConstellationSheet))
                target.styleSheets.Add(_professionConstellationSheet);
        }

        private void ClearProfessionConstellationVfx()
        {
            _constellationStage = null;
            _constellationLinesCanvas = null;
            _constellationTooltip = null;
            _constellationSnapshot = null;
            _constellationNodeVisuals.Clear();
            _constellationNodeById.Clear();
            _constellationHoveredClassId = "";
            _constellationLastStageW = 0f;
            _constellationLastStageH = 0f;
        }

        private void UpdateProfessionConstellationVfx()
        {
            if (_activeTab != CharacterModalTab.Professions || !string.IsNullOrEmpty(_inspectingProfessionClassId))
                return;
            if (IsProfessionUnlockPopupOpen)
                return;
            if (_constellationStage == null || _constellationStage.panel == null)
                return;

            float t = Time.unscaledTime;

            // Rotação celestial contínua e respiração suave dos halos atrás dos Apex / Ativo / Prontos
            for (int i = 0; i < _constellationNodeVisuals.Count; i++)
            {
                var nv = _constellationNodeVisuals[i];
                if (nv.HaloEl == null || nv.HaloEl.panel == null) continue;

                float angle = (nv.HaloBaseRotation + t * nv.HaloSpinDegPerSec) % 360f;
                nv.HaloEl.style.rotate = new Rotate(Angle.Degrees(angle));

                float pulseBase = nv.Data.IsActive ? 1.04f : (nv.Data.IsApex ? 1.0f : 0.96f);
                float amp = nv.Data.IsActive ? 0.055f : 0.032f;
                float sc = pulseBase + amp * Mathf.Sin(t * 2.1f + i * 0.9f);
                nv.HaloEl.style.scale = new Scale(new Vector3(sc, sc, 1f));

                float opBase = nv.Data.IsActive ? 0.94f : (nv.Data.IsUnlocked ? 0.78f : (nv.Data.AllPrereqsSatisfied ? 0.68f : 0.34f));
                nv.HaloEl.style.opacity = Mathf.Clamp01(opBase + 0.12f * Mathf.Sin(t * 2.8f + i * 1.3f));
            }

            // Redesenha linhas energéticas vivas + fótons viajando ao longo das conexões concluídas (60 FPS)
            if (_constellationLinesCanvas != null && _constellationLinesCanvas.panel != null)
                _constellationLinesCanvas.MarkDirtyRepaint();
        }

        private VisualElement BuildProfessionsConstellationStage(
            SideQuestProgressState sideQuests,
            int chapter,
            bool devOverride,
            Action<string> onHoverClass,
            Action<string> onClickClass)
        {
            ClearProfessionConstellationVfx();
            _constellationSnapshot = ArcanaProfessionConstellationRules.BuildSnapshot(_unit, sideQuests, chapter, devOverride);

            var stage = new VisualElement { name = "professions_constellation_stage" };
            EnsureProfessionConstellationStylesheet(stage);
            _constellationStage = stage;

            // Camada 0: Fundo cósmico nebulosa 3-pilares + astrolábio gravado
            var bgArt = new VisualElement { name = "professions_constellation_bg", pickingMode = PickingMode.Ignore };
            bgArt.AddToClassList("pd-const-bg");
            var bgTex = Resources.Load<Texture2D>(ProfConstellationBackdropResource);
            if (bgTex != null)
                bgArt.style.backgroundImage = new StyleBackground(bgTex);
            stage.Add(bgArt);

            var topScrim = new VisualElement { pickingMode = PickingMode.Ignore };
            topScrim.AddToClassList("pd-const-vignette-top");
            stage.Add(topScrim);

            var bottomScrim = new VisualElement { pickingMode = PickingMode.Ignore };
            bottomScrim.AddToClassList("pd-const-vignette-bottom");
            stage.Add(bottomScrim);

            // Camada 1: Canvas Painter2D (estrelas cintilantes + 42 conexões reais de pré-requisitos + fótons 60 FPS + auras)
            var linesCanvas = new VisualElement { name = "professions_constellation_lines_canvas", pickingMode = PickingMode.Ignore };
            linesCanvas.AddToClassList("pd-const-canvas-layer");
            linesCanvas.generateVisualContent += DrawConstellationEnergyNetwork;
            _constellationLinesCanvas = linesCanvas;
            stage.Add(linesCanvas);

            // Camada 2: Halos sagrados rotativos atrás de Apex / Ativo / Prontos
            var halosLayer = new VisualElement { name = "professions_constellation_halos_layer", pickingMode = PickingMode.Ignore };
            halosLayer.AddToClassList("pd-const-canvas-layer");
            stage.Add(halosLayer);

            // Camada 3: 22 medalhões circulares interativos
            var nodesLayer = new VisualElement { name = "professions_constellation_nodes_layer" };
            nodesLayer.AddToClassList("pd-const-canvas-layer");
            stage.Add(nodesLayer);

            // Cabeçalhos dos 3 Pilares (ORDEM | EQUILÍBRIO | CAOS) com contagem dinâmica
            stage.Add(BuildConstellationPillarHeaders(_constellationSnapshot));

            // Legenda viva de conexões concluídas vs pendentes
            stage.Add(BuildConstellationLegendBar(_constellationSnapshot));

            // Cria os 22 nós circulares reutilizando Cards/card_{id}.png e Silhouettes/silhouette_{id}.png
            for (int i = 0; i < _constellationSnapshot.Nodes.Count; i++)
            {
                var nodeData = _constellationSnapshot.Nodes[i];
                var nv = CreateConstellationNodeVisual(nodeData, halosLayer, onHoverClass, onClickClass);
                _constellationNodeVisuals.Add(nv);
                _constellationNodeById[nodeData.ClassId] = nv;
                nodesLayer.Add(nv.Root);
            }

            // Camada 4: Tooltip flutuante inteligente de Sinergia & Pré-Requisitos
            _constellationTooltip = BuildConstellationTooltipElement();
            stage.Add(_constellationTooltip);

            // Posiciona inicialmente em resolução padrão e recalcula perfeitamente a cada GeometryChangedEvent
            LayoutConstellationNodes(1220f, 595f);
            stage.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float w = evt.newRect.width;
                float h = evt.newRect.height;
                if (w > 120f && h > 120f && (Mathf.Abs(w - _constellationLastStageW) > 1f || Mathf.Abs(h - _constellationLastStageH) > 1f))
                {
                    LayoutConstellationNodes(w, h);
                    _constellationLinesCanvas?.MarkDirtyRepaint();
                }
            });

            RefreshConstellationFocusVisuals();
            return stage;
        }

        private VisualElement BuildConstellationPillarHeaders(ArcanaConstellationSnapshot snapshot)
        {
            var row = new VisualElement { name = "professions_constellation_pillar_headers", pickingMode = PickingMode.Ignore };
            row.AddToClassList("pd-const-pillar-headers");

            var groups = new[] { ArcanaProfessionGroup.Ordem, ArcanaProfessionGroup.Equilibrio, ArcanaProfessionGroup.Caos };
            for (int g = 0; g < groups.Length; g++)
            {
                var grp = groups[g];
                int total = 0;
                int unlocked = 0;
                for (int i = 0; i < snapshot.Nodes.Count; i++)
                {
                    if (snapshot.Nodes[i].Group != grp) continue;
                    total++;
                    if (snapshot.Nodes[i].IsUnlocked) unlocked++;
                }

                Color col = GetConstellationPillarColor(grp);
                var slot = new VisualElement { name = "professions_pillar_" + grp.ToString().ToLowerInvariant(), pickingMode = PickingMode.Ignore };
                slot.AddToClassList("pd-const-pillar-hdr-slot");

                var title = new Label(ArcanaProfessionCatalog.GroupTitlePt(grp)) { pickingMode = PickingMode.Ignore };
                title.AddToClassList("pd-const-pillar-title");
                title.style.color = col;
                title.style.textShadow = CosmicUi.Glow(col, 9f, 0.58f);

                var sub = new Label($"{unlocked}/{total} ARCANOS DESBLOQUEADOS") { pickingMode = PickingMode.Ignore };
                sub.AddToClassList("pd-const-pillar-sub");
                ApplyReadableTextShadow(sub);

                slot.Add(title);
                slot.Add(sub);
                row.Add(slot);
            }

            return row;
        }

        private VisualElement BuildConstellationLegendBar(ArcanaConstellationSnapshot snapshot)
        {
            var bar = new VisualElement { name = "professions_constellation_legend", pickingMode = PickingMode.Ignore };
            bar.AddToClassList("pd-const-legend-bar");

            var doneDot = new VisualElement { pickingMode = PickingMode.Ignore };
            doneDot.AddToClassList("pd-const-legend-dot");
            doneDot.style.backgroundColor = EquilibrioConstColor;
            var doneLbl = new Label("REQUISITO CUMPRIDO (LINHA ACESA)") { pickingMode = PickingMode.Ignore };
            doneLbl.AddToClassList("pd-const-legend-text");

            var pendDot = new VisualElement { pickingMode = PickingMode.Ignore };
            pendDot.AddToClassList("pd-const-legend-dot");
            pendDot.style.backgroundColor = new Color(0.55f, 0.64f, 0.78f, 0.58f);
            var pendLbl = new Label("PENDENTE") { pickingMode = PickingMode.Ignore };
            pendLbl.AddToClassList("pd-const-legend-text");

            var countLbl = new Label($"✦ {snapshot.SatisfiedEdgeCount}/{snapshot.Edges.Count} VÍNCULOS ATIVOS") { pickingMode = PickingMode.Ignore };
            countLbl.AddToClassList("pd-const-legend-counter");

            bar.Add(doneDot);
            bar.Add(doneLbl);
            bar.Add(pendDot);
            bar.Add(pendLbl);
            bar.Add(countLbl);
            return bar;
        }

        private ConstellationNodeVisual CreateConstellationNodeVisual(
            ArcanaConstellationNode nodeData,
            VisualElement halosLayer,
            Action<string> onHoverClass,
            Action<string> onClickClass)
        {
            Color pillarCol = GetConstellationPillarColor(nodeData.Group);
            bool readyToAwaken = !nodeData.IsUnlocked && nodeData.AllPrereqsSatisfied && nodeData.TotalPrereqCount > 0;

            var nv = new ConstellationNodeVisual
            {
                Data = nodeData
            };

            // Halo orbital rotativo atrás dos Apex (G5/G4 Supremo), da classe ATIVA e de classes Prontas para despertar
            if (nodeData.IsApex || nodeData.IsActive || readyToAwaken)
            {
                var haloTex = LoadConstellationHaloTexture(nodeData.Group);
                if (haloTex != null)
                {
                    var halo = new VisualElement
                    {
                        name = "profession_const_halo_" + nodeData.ClassId,
                        pickingMode = PickingMode.Ignore
                    };
                    halo.AddToClassList("pd-const-halo");
                    halo.style.backgroundImage = new StyleBackground(haloTex);
                    halo.style.opacity = nodeData.IsActive ? 0.94f : (nodeData.IsUnlocked ? 0.76f : 0.36f);
                    halosLayer.Add(halo);
                    nv.HaloEl = halo;
                    nv.HaloBaseRotation = (nodeData.ArcanaNumber * 37f) % 360f;
                    nv.HaloSpinDegPerSec = nodeData.Group == ArcanaProfessionGroup.Caos ? -7.5f : (nodeData.Group == ArcanaProfessionGroup.Equilibrio ? 6.0f : 4.2f);
                }
            }

            // Raiz interativa do nó — mantém exatamente name = "profession_card_{classId}" para contrato de testes!
            var root = new VisualElement { name = "profession_card_" + nodeData.ClassId };
            root.AddToClassList("pd-const-node");
            nv.Root = root;

            var medBox = new VisualElement { pickingMode = PickingMode.Ignore };
            medBox.AddToClassList("pd-const-medallion-box");
            nv.MedallionBox = medBox;

            // Retrato circular recortado da arte oficial já existente (card_{id} se desbloqueada, silhouette_{id} se bloqueada)
            var portraitClip = new VisualElement { pickingMode = PickingMode.Ignore };
            portraitClip.AddToClassList("pd-const-portrait-clip");
            nv.PortraitClip = portraitClip;

            var artTex = LoadProfessionCardTexture(nodeData.ClassId, nodeData.IsUnlocked);
            if (artTex != null)
            {
                var artImg = new Image
                {
                    name = nodeData.IsUnlocked ? "profession_card_art_revealed" : "profession_card_art_silhouette",
                    image = artTex,
                    scaleMode = ScaleMode.ScaleAndCrop,
                    pickingMode = PickingMode.Ignore
                };
                artImg.AddToClassList("pd-const-portrait-img");
                // Enquadra busto/rosto no terço superior das artes verticais (512x918 cards / 768x1024 silhuetas)
                if (artTex.height > artTex.width)
                {
                    float side = artTex.width;
                    float topOffset = artTex.height * (nodeData.IsUnlocked ? 0.035f : 0.025f);
                    artImg.sourceRect = new Rect(0f, topOffset, side, side);
                }
                if (!nodeData.IsUnlocked)
                    artImg.tintColor = readyToAwaken ? new Color(0.95f, 0.92f, 1.0f, 0.96f) : new Color(0.76f, 0.80f, 0.88f, 0.88f);
                portraitClip.Add(artImg);
            }

            if (!nodeData.IsUnlocked)
            {
                var veil = new VisualElement { pickingMode = PickingMode.Ignore };
                veil.AddToClassList("pd-const-portrait-locked-veil");
                portraitClip.Add(veil);
            }
            medBox.Add(portraitClip);

            // Moldura metálica circular exclusiva do pilar (alpha limpo para o retrato brilhar no centro)
            var ringEl = new VisualElement
            {
                name = "profession_const_ring_" + nodeData.ClassId,
                pickingMode = PickingMode.Ignore
            };
            ringEl.AddToClassList("pd-const-ring-overlay");
            var ringTex = LoadConstellationRingTexture(nodeData.Group);
            if (ringTex != null)
                ringEl.style.backgroundImage = new StyleBackground(ringTex);
            ringEl.style.opacity = nodeData.IsUnlocked ? 1.0f : (readyToAwaken ? 0.94f : 0.72f);
            nv.RingOverlay = ringEl;
            medBox.Add(ringEl);

            // Selo superior no aro (★ Ativo | ✦ Pronto | Cadeado vetorial para Bloqueado)
            if (nodeData.IsActive || readyToAwaken || !nodeData.IsUnlocked)
            {
                var crest = new VisualElement { pickingMode = PickingMode.Ignore };
                crest.AddToClassList("pd-const-crest-badge");
                if (nodeData.IsActive)
                {
                    SetBorderColor(crest.style, CosmicTheme.Gold);
                    var starLbl = new Label("★") { pickingMode = PickingMode.Ignore };
                    starLbl.AddToClassList("pd-const-crest-glyph");
                    starLbl.style.color = CosmicTheme.Hex(0xFFE68A);
                    crest.Add(starLbl);
                }
                else if (readyToAwaken)
                {
                    SetBorderColor(crest.style, EmeraldGlow);
                    var readyLbl = new Label("✦") { pickingMode = PickingMode.Ignore };
                    readyLbl.AddToClassList("pd-const-crest-glyph");
                    readyLbl.style.color = EmeraldGlow;
                    crest.Add(readyLbl);
                }
                else
                {
                    SetBorderColor(crest.style, new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.48f));
                    var lockCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
                    lockCanvas.style.width = 12;
                    lockCanvas.style.height = 12;
                    lockCanvas.generateVisualContent += ctx => DrawVectorPadlockIcon(ctx, pillarCol);
                    crest.Add(lockCanvas);
                }
                medBox.Add(crest);
            }

            // Pílula dinâmica de pré-requisito (aparece automaticamente sobre nós relacionados no hover!)
            var reqPill = new Label("") { pickingMode = PickingMode.Ignore };
            reqPill.AddToClassList("pd-const-req-pill");
            nv.ReqPill = reqPill;
            medBox.Add(reqPill);

            root.Add(medBox);

            // Placa de nome nítida abaixo do medalhão (G{tier} · NOME sem quebra no meio da palavra)
            var labelStack = new VisualElement { pickingMode = PickingMode.Ignore };
            labelStack.AddToClassList("pd-const-label-stack");
            nv.LabelStack = labelStack;

            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("pd-const-nameplate");
            if (nodeData.IsActive)
            {
                plate.style.backgroundColor = new Color(0.14f, 0.11f, 0.04f, 0.94f);
                SetBorderColor(plate.style, new Color(1.0f, 0.84f, 0.36f, 0.85f));
            }
            else if (nodeData.IsUnlocked)
            {
                SetBorderColor(plate.style, new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.52f));
            }
            nv.Nameplate = plate;

            var tierLbl = new Label($"G{nodeData.UnlockTier} ·") { pickingMode = PickingMode.Ignore };
            tierLbl.AddToClassList("pd-const-tier-tag");
            tierLbl.style.color = nodeData.IsUnlocked ? pillarCol : new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.68f);

            var nameLbl = new Label(nodeData.DisplayName.ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("pd-const-name-lbl");
            nameLbl.style.color = nodeData.IsActive
                ? CosmicTheme.Hex(0xFFF3C4)
                : (nodeData.IsUnlocked ? CosmicTheme.Hex(0xF0F6FF) : CosmicTheme.Hex(0xB2C2DA));
            ApplyReadableTextShadow(nameLbl);

            plate.Add(tierLbl);
            plate.Add(nameLbl);
            labelStack.Add(plate);

            if (nodeData.IsActive)
            {
                var activeChip = new Label("[ATIVO]") { pickingMode = PickingMode.Ignore };
                activeChip.AddToClassList("pd-const-state-chip");
                activeChip.style.color = CosmicTheme.Hex(0x120D03);
                activeChip.style.backgroundColor = CosmicTheme.Hex(0xF6C95E);
                labelStack.Add(activeChip);
            }
            else if (readyToAwaken)
            {
                var awakenChip = new Label("PRONTO") { pickingMode = PickingMode.Ignore };
                awakenChip.AddToClassList("pd-const-state-chip");
                awakenChip.style.color = CosmicTheme.Hex(0x031814);
                awakenChip.style.backgroundColor = EmeraldGlow;
                labelStack.Add(awakenChip);
            }

            root.Add(labelStack);

            // Interação inteligente: hover ilumina toda a árvore de sinergias + tooltip; clique abre 3D ou ritual de desbloqueio
            string capturedId = nodeData.ClassId;
            root.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _constellationHoveredClassId = capturedId;
                _selectedMuralClassId = capturedId;
                onHoverClass?.Invoke(capturedId);
                RefreshConstellationFocusVisuals();
                ShowConstellationTooltipFor(nv);
                _constellationLinesCanvas?.MarkDirtyRepaint();
            });
            root.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (string.Equals(_constellationHoveredClassId, capturedId, StringComparison.OrdinalIgnoreCase))
                {
                    _constellationHoveredClassId = "";
                    HideConstellationTooltip();
                    RefreshConstellationFocusVisuals();
                    _constellationLinesCanvas?.MarkDirtyRepaint();
                }
            });
            root.RegisterCallback<ClickEvent>(_ =>
            {
                _selectedMuralClassId = capturedId;
                onClickClass?.Invoke(capturedId);
            });

            return nv;
        }

        private void LayoutConstellationNodes(float stageW, float stageH)
        {
            _constellationLastStageW = stageW;
            _constellationLastStageH = stageH;

            // Escala proporcional mantendo folga generosa em 1080p, 1440p ou telas menores
            float baseRing = Mathf.Clamp(Mathf.Min(stageW * 0.068f, stageH * 0.136f), 58f, 84f);

            for (int i = 0; i < _constellationNodeVisuals.Count; i++)
            {
                var nv = _constellationNodeVisuals[i];
                float cx = nv.Data.NormX * stageW;
                float cy = nv.Data.NormY * stageH;
                float ringSize = baseRing * nv.Data.NodeScale;
                // O retrato circular ocupa 56% do anel (encaixa exato sob o aro interno normalizado em 50.5%, zero fresta!)
                float portraitSize = ringSize * 0.565f;
                float portraitOff = (ringSize - portraitSize) * 0.5f;

                nv.ScreenCenter = new Vector2(cx, cy);
                nv.RingDiameter = ringSize;

                nv.Root.style.left = cx - ringSize * 0.5f;
                nv.Root.style.top = cy - ringSize * 0.5f;
                nv.Root.style.width = ringSize;
                nv.Root.style.height = ringSize + 28f;

                nv.MedallionBox.style.width = ringSize;
                nv.MedallionBox.style.height = ringSize;

                nv.PortraitClip.style.left = portraitOff;
                nv.PortraitClip.style.top = portraitOff;
                nv.PortraitClip.style.width = portraitSize;
                nv.PortraitClip.style.height = portraitSize;
                SetBorderRadius(nv.PortraitClip.style, portraitSize * 0.5f);

                nv.LabelStack.style.top = ringSize - 7f;

                if (nv.HaloEl != null)
                {
                    float haloSize = ringSize * (nv.Data.IsActive ? 1.66f : 1.54f);
                    nv.HaloEl.style.width = haloSize;
                    nv.HaloEl.style.height = haloSize;
                    nv.HaloEl.style.left = cx - haloSize * 0.5f;
                    nv.HaloEl.style.top = cy - haloSize * 0.5f;
                }
            }
        }

        private void RefreshConstellationFocusVisuals()
        {
            if (_constellationSnapshot == null) return;

            string focusId = !string.IsNullOrEmpty(_constellationHoveredClassId) ? _constellationHoveredClassId : "";
            bool hasHover = !string.IsNullOrEmpty(focusId);

            // Mapa de nós pré-requisitos e evoluções diretas do nó focado no hover
            var prereqEdgesByFrom = new Dictionary<string, ArcanaConstellationEdge>(StringComparer.OrdinalIgnoreCase);
            var outgoingToIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (hasHover)
            {
                var incoming = _constellationSnapshot.GetIncomingEdges(focusId);
                for (int i = 0; i < incoming.Count; i++)
                    prereqEdgesByFrom[incoming[i].FromClassId] = incoming[i];

                var outgoing = _constellationSnapshot.GetOutgoingEdges(focusId);
                for (int i = 0; i < outgoing.Count; i++)
                    outgoingToIds.Add(outgoing[i].ToClassId);
            }

            for (int i = 0; i < _constellationNodeVisuals.Count; i++)
            {
                var nv = _constellationNodeVisuals[i];
                string cid = nv.Data.ClassId;
                bool isHovered = hasHover && string.Equals(cid, focusId, StringComparison.OrdinalIgnoreCase);
                bool isSelected = string.Equals(cid, _selectedMuralClassId, StringComparison.OrdinalIgnoreCase);
                ArcanaConstellationEdge reqEdge = null;
                bool isPrereq = hasHover && prereqEdgesByFrom.TryGetValue(cid, out reqEdge);
                bool isEvolution = hasHover && outgoingToIds.Contains(cid);
                bool isRelevant = !hasHover || isHovered || isPrereq || isEvolution;

                float scale = isHovered ? 1.11f : ((isPrereq || isEvolution) ? 1.04f : (isSelected ? 1.03f : 1.0f));
                nv.MedallionBox.style.scale = new Scale(new Vector3(scale, scale, 1f));
                nv.Root.style.opacity = isRelevant ? 1.0f : 0.42f;

                if (nv.RingOverlay != null)
                {
                    float baseRingOp = nv.Data.IsUnlocked ? 1.0f : (nv.Data.AllPrereqsSatisfied ? 0.94f : 0.72f);
                    nv.RingOverlay.style.opacity = (isHovered || isPrereq) ? 1.0f : baseRingOp;
                }

                // Exibe pílula inteligente de requisito sobre cada classe pré-requisito ao passar o mouse no destino!
                if (nv.ReqPill != null)
                {
                    if (isPrereq && reqEdge != null)
                    {
                        nv.ReqPill.style.display = DisplayStyle.Flex;
                        if (reqEdge.IsSatisfied)
                        {
                            nv.ReqPill.text = $"✓ NV. {Mathf.Max(reqEdge.CurrentLevel, reqEdge.RequiredLevel)}/{reqEdge.RequiredLevel}";
                            nv.ReqPill.style.color = CosmicTheme.Hex(0x041B14);
                            nv.ReqPill.style.backgroundColor = EmeraldGlow;
                            SetBorderColor(nv.ReqPill.style, CosmicTheme.Hex(0xB8FFE0));
                        }
                        else
                        {
                            nv.ReqPill.text = $"REQ. NV. {reqEdge.CurrentLevel}/{reqEdge.RequiredLevel}";
                            nv.ReqPill.style.color = CosmicTheme.Hex(0xFFE6A8);
                            nv.ReqPill.style.backgroundColor = new Color(0.24f, 0.13f, 0.05f, 0.94f);
                            SetBorderColor(nv.ReqPill.style, CosmicTheme.Hex(0xFFAE52));
                        }
                    }
                    else if (isEvolution)
                    {
                        nv.ReqPill.style.display = DisplayStyle.Flex;
                        nv.ReqPill.text = "▲ EVOLUÇÃO";
                        nv.ReqPill.style.color = CosmicTheme.Hex(0xCCF7FF);
                        nv.ReqPill.style.backgroundColor = new Color(0.05f, 0.17f, 0.24f, 0.92f);
                        SetBorderColor(nv.ReqPill.style, EquilibrioConstColor);
                    }
                    else
                    {
                        nv.ReqPill.style.display = DisplayStyle.None;
                    }
                }
            }
        }

        private VisualElement BuildConstellationTooltipElement()
        {
            var tip = new VisualElement
            {
                name = "professions_constellation_tooltip",
                pickingMode = PickingMode.Ignore
            };

            _constellationTipAccent = new VisualElement { pickingMode = PickingMode.Ignore };
            _constellationTipAccent.AddToClassList("pd-const-tip-accent");
            tip.Add(_constellationTipAccent);

            _constellationTipKicker = new Label("") { pickingMode = PickingMode.Ignore };
            _constellationTipKicker.AddToClassList("pd-const-tip-kicker");
            tip.Add(_constellationTipKicker);

            _constellationTipTitle = new Label("") { pickingMode = PickingMode.Ignore };
            _constellationTipTitle.AddToClassList("pd-const-tip-title");
            ApplyReadableTextShadow(_constellationTipTitle);
            tip.Add(_constellationTipTitle);

            _constellationTipRole = new Label("") { pickingMode = PickingMode.Ignore };
            _constellationTipRole.AddToClassList("pd-const-tip-role");
            tip.Add(_constellationTipRole);

            var div = new VisualElement { pickingMode = PickingMode.Ignore };
            div.AddToClassList("pd-const-tip-divider");
            tip.Add(div);

            var secHdr = new Label("CONEXÕES & REQUISITOS") { pickingMode = PickingMode.Ignore };
            secHdr.AddToClassList("pd-const-tip-sec-hdr");
            tip.Add(secHdr);

            _constellationTipReqsContainer = new VisualElement { pickingMode = PickingMode.Ignore };
            tip.Add(_constellationTipReqsContainer);

            _constellationTipEvolves = new Label("") { pickingMode = PickingMode.Ignore };
            _constellationTipEvolves.AddToClassList("pd-const-tip-evolves");
            tip.Add(_constellationTipEvolves);

            _constellationTipHint = new Label("") { pickingMode = PickingMode.Ignore };
            _constellationTipHint.AddToClassList("pd-const-tip-hint");
            tip.Add(_constellationTipHint);

            return tip;
        }

        private void ShowConstellationTooltipFor(ConstellationNodeVisual nv)
        {
            if (_constellationTooltip == null || nv == null || _constellationSnapshot == null) return;
            var node = nv.Data;
            var prof = ArcanaProfessionCatalog.GetProfile(node.ClassId);
            Color col = GetConstellationPillarColor(node.Group);

            _constellationTipAccent.style.backgroundColor = col;
            SetBorderColor(_constellationTooltip.style, new Color(col.r, col.g, col.b, 0.72f));

            string statusTag = node.IsActive
                ? "ATIVO"
                : (node.IsUnlocked ? "DESBLOQUEADO" : (node.AllPrereqsSatisfied ? "PRONTO P/ PROVAÇÃO" : "BLOQUEADO"));

            _constellationTipKicker.text = $"{ArcanaProfessionCatalog.GroupTitlePt(node.Group)} · ARCANO {ArcanaProfessionCatalog.ToRomanArcana(node.ArcanaNumber)} · G{node.UnlockTier} · {statusTag}";
            _constellationTipKicker.style.color = col;
            _constellationTipTitle.text = node.DisplayName.ToUpperInvariant();
            _constellationTipRole.text = prof != null
                ? $"{prof.RoleTitlePt} ({ArcanaProfessionCatalog.TierLabelPt(node.UnlockTier)})"
                : ArcanaProfessionCatalog.TierLabelPt(node.UnlockTier);

            _constellationTipReqsContainer.Clear();
            var incoming = _constellationSnapshot.GetIncomingEdges(node.ClassId);
            if (incoming.Count == 0)
            {
                var starterLbl = new Label("✓ Classe Inicial — Desbloqueada desde o início da jornada") { pickingMode = PickingMode.Ignore };
                starterLbl.AddToClassList("pd-const-tip-req-line");
                starterLbl.style.color = EmeraldGlow;
                _constellationTipReqsContainer.Add(starterLbl);
            }
            else
            {
                for (int i = 0; i < incoming.Count; i++)
                {
                    var e = incoming[i];
                    var fromNode = _constellationSnapshot.GetNode(e.FromClassId);
                    string fromName = fromNode != null ? fromNode.DisplayName : e.FromClassId;
                    string prefix = e.IsSatisfied ? "✓ " : "○ ";
                    string txt = e.IsSatisfied
                        ? $"{prefix}{fromName} Nv. {Mathf.Max(e.CurrentLevel, e.RequiredLevel)}/{e.RequiredLevel} (Concluído)"
                        : $"{prefix}{fromName} Nv. {e.CurrentLevel}/{e.RequiredLevel}";
                    var line = new Label(txt) { pickingMode = PickingMode.Ignore };
                    line.AddToClassList("pd-const-tip-req-line");
                    line.style.color = e.IsSatisfied ? EmeraldGlow : CosmicTheme.Hex(0xFFD094);
                    _constellationTipReqsContainer.Add(line);
                }
            }

            // Mostra também se há Provação de Desbloqueio pendente
            if (!node.IsUnlocked && node.UnlockEvaluation != null && node.UnlockEvaluation.TrialQuest != null)
            {
                var tq = node.UnlockEvaluation.TrialQuest;
                bool trialDone = node.UnlockEvaluation.TrialStatus == SideQuestStatus.Completed;
                var trialLbl = new Label((trialDone ? "✓ " : "◆ ") + $"Provação: {tq.Title} ({node.UnlockEvaluation.TrialProgress}/{node.UnlockEvaluation.TrialRequired})")
                {
                    pickingMode = PickingMode.Ignore
                };
                trialLbl.AddToClassList("pd-const-tip-req-line");
                trialLbl.style.color = trialDone ? EmeraldGlow : CosmicTheme.Hex(0xA6C4E8);
                _constellationTipReqsContainer.Add(trialLbl);
            }

            // Lista classes que evoluem a partir desta
            var outgoing = _constellationSnapshot.GetOutgoingEdges(node.ClassId);
            if (outgoing.Count > 0)
            {
                var names = new List<string>(outgoing.Count);
                for (int i = 0; i < outgoing.Count; i++)
                {
                    var dst = _constellationSnapshot.GetNode(outgoing[i].ToClassId);
                    if (dst != null) names.Add(dst.DisplayName);
                }
                _constellationTipEvolves.text = "▲ Evolui para: " + string.Join(", ", names);
                _constellationTipEvolves.style.display = DisplayStyle.Flex;
            }
            else
            {
                _constellationTipEvolves.style.display = DisplayStyle.None;
            }

            _constellationTipHint.text = node.IsUnlocked
                ? "Clique para inspecionar em 3D e ativar esta classe"
                : "Clique para abrir o Ritual de Desbloqueio completo";

            // Posicionamento inteligente (nunca sai da tela!)
            float sw = _constellationLastStageW > 100f ? _constellationLastStageW : 1220f;
            float sh = _constellationLastStageH > 100f ? _constellationLastStageH : 595f;
            float tipW = 286f;
            float estTipH = 148f + incoming.Count * 18f + (outgoing.Count > 0 ? 22f : 0f);

            float x = nv.ScreenCenter.x + nv.RingDiameter * 0.62f + 12f;
            if (x + tipW > sw - 14f)
                x = nv.ScreenCenter.x - nv.RingDiameter * 0.62f - tipW - 12f;
            x = Mathf.Clamp(x, 12f, Mathf.Max(12f, sw - tipW - 12f));

            float y = nv.ScreenCenter.y - estTipH * 0.45f;
            y = Mathf.Clamp(y, 56f, Mathf.Max(56f, sh - estTipH - 14f));

            _constellationTooltip.style.left = x;
            _constellationTooltip.style.top = y;
            _constellationTooltip.style.display = DisplayStyle.Flex;
        }

        private void HideConstellationTooltip()
        {
            if (_constellationTooltip != null)
                _constellationTooltip.style.display = DisplayStyle.None;
        }

        // =========================================================================
        // RENDERIZAÇÃO PAINTER2D 60 FPS: CONEXÕES COLORIDAS + FÓTONS + GEOMETRIA SAGRADA
        // =========================================================================
        private void DrawConstellationEnergyNetwork(MeshGenerationContext ctx)
        {
            if (_constellationSnapshot == null || _constellationLinesCanvas == null) return;
            Rect rect = _constellationLinesCanvas.contentRect;
            if (rect.width < 40f || rect.height < 40f) return;

            var p = ctx.painter2D;
            float t = Time.unscaledTime;
            string focusId = _constellationHoveredClassId;
            bool hasFocus = !string.IsNullOrEmpty(focusId);

            // 1. Campo estelar vivo e sutis anéis celestiais por pilar
            DrawConstellationAmbientGeometry(p, rect, t);

            // 2. Passagem A: Arestas NÃO cumpridas (linhas prateadas/tracejadas discretas ou progresso parcial no foco)
            var edges = _constellationSnapshot.Edges;
            for (int i = 0; i < edges.Count; i++)
            {
                var edge = edges[i];
                if (edge.IsSatisfied) continue;
                DrawSingleConstellationEdge(p, edge, i, t, focusId, hasFocus);
            }

            // 3. Passagem B: Arestas CUMPRIDAS (coloridas na cor do pilar + gradiente cross-pilar + glow volumétrico + fótons 60 FPS!)
            for (int i = 0; i < edges.Count; i++)
            {
                var edge = edges[i];
                if (!edge.IsSatisfied) continue;
                DrawSingleConstellationEdge(p, edge, i, t, focusId, hasFocus);
            }

            // 4. Passagem C: Auras elétricas vivas no nó ATIVO e anéis pulsantes nos nós prontos / focados
            DrawConstellationNodeAuras(p, t, focusId);
        }

        private static void DrawConstellationAmbientGeometry(Painter2D p, Rect rect, float t)
        {
            float w = rect.width;
            float h = rect.height;

            // Divisórias verticais tênues entre os 3 reinos cósmicos (ORDEM | EQUILÍBRIO | CAOS)
            float[] divX = { w * 0.348f, w * 0.652f };
            p.lineWidth = 1.0f;
            p.strokeColor = new Color(0.75f, 0.84f, 0.98f, 0.08f);
            for (int d = 0; d < divX.Length; d++)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(divX[d], 54f));
                p.LineTo(new Vector2(divX[d], h - 22f));
                p.Stroke();
            }

            // 36 micro-estrelas cintilantes determinísticas sobre os 3 pilares
            for (int s = 0; s < 36; s++)
            {
                float sx = ((s * 73.137f + 19.3f) % 97.0f) / 97.0f * w;
                float sy = 56f + (((s * 41.719f + 11.7f) % 89.0f) / 89.0f) * (h - 86f);
                float twinkle = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(t * (1.4f + (s % 5) * 0.35f) + s * 2.1f));
                Color sc = sx < w * 0.35f
                    ? OrdemConstColor
                    : (sx < w * 0.65f ? EquilibrioConstColor : CaosConstColor);
                float rad = (s % 4 == 0) ? 1.85f : 1.15f;
                p.fillColor = new Color(sc.r, sc.g, sc.b, twinkle * 0.52f);
                p.BeginPath();
                p.Arc(new Vector2(sx, sy), rad, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }
        }

        private void DrawSingleConstellationEdge(
            Painter2D p,
            ArcanaConstellationEdge edge,
            int edgeOrdinal,
            float t,
            string focusId,
            bool hasFocus)
        {
            if (!_constellationNodeById.TryGetValue(edge.FromClassId, out var fromNv) ||
                !_constellationNodeById.TryGetValue(edge.ToClassId, out var toNv))
                return;

            Vector2 p0 = fromNv.ScreenCenter;
            Vector2 p1 = toNv.ScreenCenter;
            ArcanaProfessionConstellationRules.ComputeBezierControlPoint(
                p0.x, p0.y, p1.x, p1.y, edge.IsCrossPillar, edgeOrdinal, out float cx, out float cy);

            bool isIncomingToFocus = hasFocus && string.Equals(edge.ToClassId, focusId, StringComparison.OrdinalIgnoreCase);
            bool isOutgoingFromFocus = hasFocus && string.Equals(edge.FromClassId, focusId, StringComparison.OrdinalIgnoreCase);
            bool isFocusedEdge = isIncomingToFocus || isOutgoingFromFocus;

            Color srcCol = GetConstellationPillarColor(edge.FromGroup);
            Color dstCol = GetConstellationPillarColor(edge.ToGroup);

            if (edge.IsSatisfied)
            {
                // CONEXÃO CONCLUÍDA -> LINHA COLORIDA VIBRANTE + GLOW VOLUMÉTRICO + FÓTONS VIAJANDO!
                float dimFactor = hasFocus ? (isFocusedEdge ? 1.25f : 0.28f) : (edge.IsCrossPillar ? 0.78f : 0.96f);
                float pulse = 0.88f + 0.12f * Mathf.Sin(t * 2.6f + edgeOrdinal * 0.7f);

                // Passagem 1: Halo volumétrico externo
                DrawColoredQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y, srcCol, dstCol,
                    edge.IsCrossPillar, width: isFocusedEdge ? 8.5f : 6.2f, alpha: Mathf.Clamp01(0.18f * dimFactor * pulse));

                // Passagem 2: Filamento colorido principal
                DrawColoredQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y, srcCol, dstCol,
                    edge.IsCrossPillar, width: isFocusedEdge ? 3.4f : 2.35f, alpha: Mathf.Clamp01(0.76f * dimFactor));

                // Passagem 3: Núcleo incandescente branco-dourado/ciano
                Color brightCore = Color.Lerp(srcCol, Color.white, 0.58f);
                Color brightCoreEnd = Color.Lerp(dstCol, Color.white, 0.58f);
                DrawColoredQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y, brightCore, brightCoreEnd,
                    edge.IsCrossPillar, width: isFocusedEdge ? 1.35f : 1.0f, alpha: Mathf.Clamp01(0.88f * dimFactor));

                // Partículas de fótons viajando do pré-requisito concluído -> classe destino!
                if (!hasFocus || isFocusedEdge)
                {
                    int photonCount = isFocusedEdge ? 3 : (edge.IsCrossPillar ? 1 : 2);
                    float speed = isFocusedEdge ? 0.48f : 0.28f;
                    for (int k = 0; k < photonCount; k++)
                    {
                        float u = ((t * speed) + (edgeOrdinal * 0.173f) + (k / (float)photonCount)) % 1.0f;
                        ArcanaProfessionConstellationRules.EvalQuadraticBezier(p0.x, p0.y, cx, cy, p1.x, p1.y, u, out float fx, out float fy);
                        Color pCol = Color.Lerp(srcCol, dstCol, u);
                        float fadeEnds = Mathf.Sin(u * Mathf.PI);

                        // Cauda suave do fóton
                        float uTrail = Mathf.Max(0f, u - 0.045f);
                        ArcanaProfessionConstellationRules.EvalQuadraticBezier(p0.x, p0.y, cx, cy, p1.x, p1.y, uTrail, out float tx, out float ty);
                        p.lineWidth = isFocusedEdge ? 3.2f : 2.3f;
                        p.strokeColor = new Color(pCol.r, pCol.g, pCol.b, 0.55f * fadeEnds);
                        p.BeginPath();
                        p.MoveTo(new Vector2(tx, ty));
                        p.LineTo(new Vector2(fx, fy));
                        p.Stroke();

                        // Halo do fóton
                        p.fillColor = new Color(pCol.r, pCol.g, pCol.b, 0.42f * fadeEnds);
                        p.BeginPath();
                        p.Arc(new Vector2(fx, fy), isFocusedEdge ? 5.2f : 3.8f, 0f, 360f);
                        p.ClosePath();
                        p.Fill();

                        // Centro brilhante branco
                        p.fillColor = new Color(1f, 1f, 1f, 0.94f * fadeEnds);
                        p.BeginPath();
                        p.Arc(new Vector2(fx, fy), isFocusedEdge ? 2.1f : 1.55f, 0f, 360f);
                        p.ClosePath();
                        p.Fill();
                    }
                }
            }
            else
            {
                // CONEXÃO PENDENTE (requisito ainda não concluído)
                if (hasFocus && !isFocusedEdge)
                {
                    // Suaviza arestas não relacionadas no hover para limpeza visual absoluta
                    DrawDashedQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y,
                        new Color(0.58f, 0.68f, 0.82f, 0.07f), width: 1.0f, dashCount: 10, phaseOffset: 0f);
                    return;
                }

                if (isFocusedEdge)
                {
                    // No hover: mostra linha tracejada animada + barra de progresso parcial fluindo pela curva!
                    float progress = edge.ProgressRatio;
                    Color pendingCol = isIncomingToFocus
                        ? Color.Lerp(srcCol, CosmicTheme.Hex(0xFFD18A), 0.42f)
                        : Color.Lerp(dstCol, CosmicTheme.Hex(0xA6D8FF), 0.35f);

                    DrawDashedQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y,
                        new Color(pendingCol.r, pendingCol.g, pendingCol.b, 0.56f),
                        width: 2.0f, dashCount: 14, phaseOffset: (t * 0.45f) % 1f);

                    if (progress > 0.02f)
                    {
                        DrawPartialQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y, progress,
                            new Color(srcCol.r, srcCol.g, srcCol.b, 0.88f), width: 2.8f);
                    }
                }
                else
                {
                    // Estado idle: conexões intra-pilar finas e elegantes; conexões entre pilares tracejadas sutis
                    if (edge.IsCrossPillar)
                    {
                        DrawDashedQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y,
                            new Color(0.62f, 0.72f, 0.88f, 0.16f), width: 1.1f, dashCount: 14, phaseOffset: 0f);
                    }
                    else
                    {
                        p.lineWidth = 1.25f;
                        p.strokeColor = new Color(0.64f, 0.74f, 0.88f, 0.25f);
                        p.BeginPath();
                        p.MoveTo(p0);
                        p.QuadraticCurveTo(new Vector2(cx, cy), p1);
                        p.Stroke();
                    }
                }
            }

            // Seta direcional sutil no meio da curva quando a aresta está em foco no hover
            if (isFocusedEdge)
            {
                ArcanaProfessionConstellationRules.EvalQuadraticBezier(p0.x, p0.y, cx, cy, p1.x, p1.y, 0.54f, out float ax, out float ay);
                ArcanaProfessionConstellationRules.EvalQuadraticBezier(p0.x, p0.y, cx, cy, p1.x, p1.y, 0.50f, out float bx, out float by);
                Vector2 dir = new Vector2(ax - bx, ay - by);
                if (dir.sqrMagnitude > 0.001f)
                {
                    dir.Normalize();
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    Color arrowCol = edge.IsSatisfied ? Color.Lerp(srcCol, dstCol, 0.5f) : CosmicTheme.Hex(0xFFD68A);
                    p.fillColor = new Color(arrowCol.r, arrowCol.g, arrowCol.b, 0.92f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(ax, ay) + dir * 5.5f);
                    p.LineTo(new Vector2(ax, ay) - dir * 4.0f + perp * 4.2f);
                    p.LineTo(new Vector2(ax, ay) - dir * 4.0f - perp * 4.2f);
                    p.ClosePath();
                    p.Fill();
                }
            }
        }

        private static void DrawColoredQuadraticCurve(
            Painter2D p,
            float x0, float y0,
            float cx, float cy,
            float x1, float y1,
            Color srcCol, Color dstCol,
            bool gradientBlend,
            float width,
            float alpha)
        {
            p.lineWidth = width;
            if (!gradientBlend)
            {
                p.strokeColor = new Color(srcCol.r, srcCol.g, srcCol.b, alpha);
                p.BeginPath();
                p.MoveTo(new Vector2(x0, y0));
                p.QuadraticCurveTo(new Vector2(cx, cy), new Vector2(x1, y1));
                p.Stroke();
                return;
            }

            // Gradiente cromático suave de 8 segmentos para sinergias entre pilares (ex.: Ciano -> Ouro)
            const int Segments = 8;
            float prevX = x0;
            float prevY = y0;
            for (int s = 1; s <= Segments; s++)
            {
                float u = s / (float)Segments;
                ArcanaProfessionConstellationRules.EvalQuadraticBezier(x0, y0, cx, cy, x1, y1, u, out float nx, out float ny);
                Color segCol = Color.Lerp(srcCol, dstCol, (s - 0.5f) / Segments);
                p.strokeColor = new Color(segCol.r, segCol.g, segCol.b, alpha);
                p.BeginPath();
                p.MoveTo(new Vector2(prevX, prevY));
                p.LineTo(new Vector2(nx, ny));
                p.Stroke();
                prevX = nx;
                prevY = ny;
            }
        }

        private static void DrawDashedQuadraticCurve(
            Painter2D p,
            float x0, float y0,
            float cx, float cy,
            float x1, float y1,
            Color col,
            float width,
            int dashCount,
            float phaseOffset)
        {
            p.lineWidth = width;
            p.strokeColor = col;
            float step = 1f / dashCount;
            for (int d = 0; d < dashCount; d++)
            {
                float u0 = Mathf.Clamp01(d * step + phaseOffset * step * 0.45f);
                float u1 = Mathf.Clamp01(u0 + step * 0.52f);
                if (u1 - u0 < 0.01f) continue;
                ArcanaProfessionConstellationRules.EvalQuadraticBezier(x0, y0, cx, cy, x1, y1, u0, out float sx, out float sy);
                ArcanaProfessionConstellationRules.EvalQuadraticBezier(x0, y0, cx, cy, x1, y1, u1, out float ex, out float ey);
                p.BeginPath();
                p.MoveTo(new Vector2(sx, sy));
                p.LineTo(new Vector2(ex, ey));
                p.Stroke();
            }
        }

        private static void DrawPartialQuadraticCurve(
            Painter2D p,
            float x0, float y0,
            float cx, float cy,
            float x1, float y1,
            float fraction,
            Color col,
            float width)
        {
            const int Steps = 10;
            p.lineWidth = width;
            p.strokeColor = col;
            p.BeginPath();
            p.MoveTo(new Vector2(x0, y0));
            for (int i = 1; i <= Steps; i++)
            {
                float u = fraction * (i / (float)Steps);
                ArcanaProfessionConstellationRules.EvalQuadraticBezier(x0, y0, cx, cy, x1, y1, u, out float px, out float py);
                p.LineTo(new Vector2(px, py));
            }
            p.Stroke();
        }

        private void DrawConstellationNodeAuras(Painter2D p, float t, string focusId)
        {
            for (int i = 0; i < _constellationNodeVisuals.Count; i++)
            {
                var nv = _constellationNodeVisuals[i];
                var d = nv.Data;
                bool isFocused = !string.IsNullOrEmpty(focusId) && string.Equals(d.ClassId, focusId, StringComparison.OrdinalIgnoreCase);
                bool ready = !d.IsUnlocked && d.AllPrereqsSatisfied && d.TotalPrereqCount > 0;
                if (!d.IsActive && !isFocused && !ready) continue;

                Color col = d.IsActive ? CosmicTheme.Gold : (ready ? EmeraldGlow : GetConstellationPillarColor(d.Group));
                Vector2 c = nv.ScreenCenter;
                float r = nv.RingDiameter * 0.44f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.8f + i);

                // Anel luminoso pulsante ao redor do medalhão
                p.lineWidth = d.IsActive ? 2.4f : 1.8f;
                p.strokeColor = new Color(col.r, col.g, col.b, 0.35f + 0.35f * pulse);
                p.BeginPath();
                p.Arc(c, r + 4f + pulse * 3.5f, 0f, 360f);
                p.Stroke();

                // Pequenos filamentos elétricos orbitando o nó ATIVO (efeito AAA de ressonância cósmica)
                if (d.IsActive)
                {
                    for (int a = 0; a < 3; a++)
                    {
                        float startAng = (t * 85f + a * 120f) % 360f;
                        p.lineWidth = 1.6f;
                        p.strokeColor = new Color(1f, 0.94f, 0.72f, 0.72f);
                        p.BeginPath();
                        p.Arc(c, r + 8.5f, startAng, startAng + 38f);
                        p.Stroke();
                    }
                }
            }
        }

        private static void DrawVectorPadlockIcon(MeshGenerationContext ctx, Color tint)
        {
            var p = ctx.painter2D;
            Color c = Color.Lerp(tint, new Color(0.84f, 0.89f, 0.96f, 1f), 0.65f);
            // Arco superior do cadeado
            p.lineWidth = 1.5f;
            p.strokeColor = c;
            p.BeginPath();
            p.Arc(new Vector2(6f, 4.8f), 2.5f, 180f, 360f);
            p.Stroke();
            // Corpo do cadeado
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(2.6f, 5.2f));
            p.LineTo(new Vector2(9.4f, 5.2f));
            p.LineTo(new Vector2(9.4f, 10.6f));
            p.LineTo(new Vector2(2.6f, 10.6f));
            p.ClosePath();
            p.Fill();
            // Fechadura central escura
            p.fillColor = new Color(0.05f, 0.08f, 0.14f, 1f);
            p.BeginPath();
            p.Arc(new Vector2(6f, 7.8f), 1.0f, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }
    }
}
