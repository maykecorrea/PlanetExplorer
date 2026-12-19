using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Quests;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Layout AAA Full-Screen Monumental de Seleção de Classe em Constelação Cósmica (22 Arcanos — ORDEM / EQUILÍBRIO / CAOS):
    /// - Reaproveita 100% das artes oficiais já existentes (Cards/card_{id}.png e Silhouettes/silhouette_{id}.png)
    ///   recortadas em medalhões circulares amplos (114px–164px) com molduras metálicas exclusivas por pilar;
    /// - Expande o palco dedicado (1260px–1340px) dentro de ScrollView vertical suave com barra dedicada de filtros/legenda
    ///   ACIMA do palco (zero sobreposição com G1 · SUCATEIRO ou qualquer outro nó);
    /// - Conecta todas as 22 classes pelas 40 arestas reais de pré-requisitos de <see cref="AetherChroniclesCatalog"/>
    ///   avaliadas em tempo real via <see cref="ArcanaProfessionConstellationRules"/>;
    /// - Ilumina dinamicamente cada conexão concluída na cor vibrante do pilar (gradiente cromático em 12 segmentos para
    ///   sinergias entre pilares + glow volumétrico + âncoras luminosas no aro + partículas de fótons 60 FPS);
    /// - Foco inteligente no hover e por filtro de pilar: destaca toda a cadeia de pré-requisitos e evoluções da classe sob o cursor,
    ///   exibe pílulas de progresso ("✓ NV. X/Y") nos nós conectados e abre um tooltip flutuante de sinergia.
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

        // Métricas monumentais da Constelação Full-Screen (single source of truth p/ runtime e testes EditMode)
        public const float ConstellationMinMedallionDiameter = 114f;
        public const float ConstellationMaxBaseMedallionDiameter = 142f;
        public const float ConstellationMinStageHeight = 1260f;
        public const float ConstellationMaxStageHeight = 1340f;
        public const float ConstellationDefaultStageWidth = 1840f;
        public const float ConstellationPillarHeaderClearance = 74f;
        public const float ConstellationLegendReservedHeight = 40f;

        /// <summary>Geometria calculada de um nó da Constelação Monumental para posicionamento em UI e validação automatizada.</summary>
        public readonly struct ConstellationNodeLayoutRect
        {
            public readonly string ClassId;
            public readonly string DisplayName;
            public readonly ArcanaProfessionGroup Group;
            public readonly int UnlockTier;
            public readonly float CenterX;
            public readonly float CenterY;
            public readonly float RingDiameter;
            public readonly float PortraitDiameter;
            public readonly float BoundsLeft;
            public readonly float BoundsTop;
            public readonly float BoundsRight;
            public readonly float BoundsBottom;
            public readonly bool IsApex;
            public readonly bool IsStarter;

            public ConstellationNodeLayoutRect(
                string classId,
                string displayName,
                ArcanaProfessionGroup group,
                int unlockTier,
                float centerX,
                float centerY,
                float ringDiameter,
                float portraitDiameter,
                float boundsLeft,
                float boundsTop,
                float boundsRight,
                float boundsBottom,
                bool isApex,
                bool isStarter)
            {
                ClassId = classId;
                DisplayName = displayName;
                Group = group;
                UnlockTier = unlockTier;
                CenterX = centerX;
                CenterY = centerY;
                RingDiameter = ringDiameter;
                PortraitDiameter = portraitDiameter;
                BoundsLeft = boundsLeft;
                BoundsTop = boundsTop;
                BoundsRight = boundsRight;
                BoundsBottom = boundsBottom;
                IsApex = isApex;
                IsStarter = isStarter;
            }
        }

        private readonly struct MonumentalNodeSpec
        {
            public readonly float NormX;
            public readonly float NormY;
            public readonly float Scale;

            public MonumentalNodeSpec(float normX, float normY, float scale)
            {
                NormX = normX;
                NormY = normY;
                Scale = scale;
            }
        }

        // Coordenadas calibradas matematicamente p/ 0 sobreposições (medalhão + placa 12px + chip [ATIVO]/PRONTO) de 1220px a 2560px+
        private static readonly Dictionary<string, MonumentalNodeSpec> MonumentalNodeSpecs =
            new Dictionary<string, MonumentalNodeSpec>(StringComparer.OrdinalIgnoreCase)
            {
                // ── PILAR I: ORDEM (Ouro Solar — esquerda, 8 Arcanos) ──
                ["nucleo_primordial"]  = new MonumentalNodeSpec(0.172f, 0.123f, 1.18f),
                ["ronin_cristal"]      = new MonumentalNodeSpec(0.088f, 0.312f, 1.05f),
                ["lancador_orbital"]   = new MonumentalNodeSpec(0.258f, 0.312f, 1.05f),
                ["cibermonge"]         = new MonumentalNodeSpec(0.138f, 0.504f, 1.00f),
                ["luminar"]            = new MonumentalNodeSpec(0.282f, 0.504f, 1.00f),
                ["vanguarda"]          = new MonumentalNodeSpec(0.072f, 0.702f, 1.00f),
                ["emissario"]          = new MonumentalNodeSpec(0.246f, 0.702f, 1.00f),
                ["sucateiro"]          = new MonumentalNodeSpec(0.165f, 0.884f, 1.18f),

                // ── PILAR II: EQUILÍBRIO (Ciano Astral — centro, 7 Arcanos em diamante simétrico) ──
                ["holografico"]        = new MonumentalNodeSpec(0.500f, 0.123f, 1.18f),
                ["oraculo_quantico"]   = new MonumentalNodeSpec(0.500f, 0.286f, 1.08f),
                ["cronomante_estelar"] = new MonumentalNodeSpec(0.500f, 0.446f, 1.04f),
                ["sintetizador"]       = new MonumentalNodeSpec(0.500f, 0.602f, 1.00f),
                ["psionico"]           = new MonumentalNodeSpec(0.376f, 0.740f, 1.00f),
                ["terraformador"]      = new MonumentalNodeSpec(0.620f, 0.740f, 1.00f),
                ["bio_alquimista"]     = new MonumentalNodeSpec(0.500f, 0.884f, 1.18f),

                // ── PILAR III: CAOS (Carmesim Cósmico — direita, 7 Arcanos) ──
                ["cavaleiro_vazio"]    = new MonumentalNodeSpec(0.830f, 0.123f, 1.18f),
                ["invocador_cosmico"]  = new MonumentalNodeSpec(0.830f, 0.310f, 1.08f),
                ["arcanista_plasma"]   = new MonumentalNodeSpec(0.730f, 0.496f, 1.04f),
                ["espectro_fase"]      = new MonumentalNodeSpec(0.912f, 0.496f, 1.04f),
                ["tecela_neon"]        = new MonumentalNodeSpec(0.830f, 0.680f, 1.04f),
                ["atirador_fotons"]    = new MonumentalNodeSpec(0.742f, 0.878f, 1.02f),
                ["saqueador"]          = new MonumentalNodeSpec(0.908f, 0.878f, 1.02f)
            };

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
            public VisualElement CrestBadge;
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
        private readonly List<Label> _constellationTierWatermarks = new List<Label>(5);
        private readonly Dictionary<string, Button> _constellationFilterButtons =
            new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private ArcanaProfessionGroup? _constellationPillarFilter;
        private string _constellationHoveredClassId = "";
        private float _constellationLastStageW;
        private float _constellationLastStageH;

        private static readonly Color OrdemConstColor = CosmicTheme.Hex(0xF6C95E);
        private static readonly Color EquilibrioConstColor = CosmicTheme.Hex(0x49EEDB);
        private static readonly Color CaosConstColor = CosmicTheme.Hex(0xFF4B84);

        /// <summary>Altura dedicada do palco da Constelação (1260px–1340px) para que G1..G5 respirem sem aperto.</summary>
        public static float ComputeConstellationStageHeight(float stageWidth)
        {
            float safeW = stageWidth > 120f ? stageWidth : ConstellationDefaultStageWidth;
            return Mathf.Clamp(1300f + (safeW - 1800f) * 0.04f, ConstellationMinStageHeight, ConstellationMaxStageHeight);
        }

        /// <summary>Diâmetro base dos medalhões principais (114px–142px; Ápices e Iniciais chegam a 134px–167px).</summary>
        public static float ComputeConstellationBaseRingDiameter(float stageWidth, float stageHeight)
        {
            float safeW = stageWidth > 120f ? stageWidth : ConstellationDefaultStageWidth;
            float safeH = stageHeight > 120f ? stageHeight : ComputeConstellationStageHeight(safeW);
            return Mathf.Clamp(
                Mathf.Min(safeW * 0.072f, safeH * 0.104f),
                ConstellationMinMedallionDiameter,
                ConstellationMaxBaseMedallionDiameter);
        }

        /// <summary>Resolve coordenadas normalizadas e escala de apresentação da Constelação Monumental para qualquer Arcano.</summary>
        public static void ResolveMonumentalNodeCoordinates(
            ArcanaConstellationNode node,
            out float normX,
            out float normY,
            out float nodeScale)
        {
            if (node != null && !string.IsNullOrEmpty(node.ClassId) &&
                MonumentalNodeSpecs.TryGetValue(node.ClassId, out var spec))
            {
                normX = spec.NormX;
                normY = spec.NormY;
                nodeScale = spec.Scale;
                return;
            }

            normX = node != null ? node.NormX : 0.5f;
            normY = node != null ? node.NormY : 0.5f;
            nodeScale = node != null ? Mathf.Max(1.0f, node.NodeScale) : 1.0f;
        }

        /// <summary>Offset vertical ideal da placa de nome abaixo do aro metálico de cada pilar (respeitando margem alpha do PNG).</summary>
        public static float GetConstellationLabelOffsetBelowRing(ArcanaProfessionGroup group, float ringSize)
        {
            switch (group)
            {
                case ArcanaProfessionGroup.Equilibrio: return ringSize - 12f;
                case ArcanaProfessionGroup.Caos: return ringSize - 2f;
                default: return ringSize - 10f;
            }
        }

        /// <summary>
        /// Calcula a geometria exata (centros, diâmetros de medalhão/retrato e bounding boxes com placa + selo)
        /// de todos os 22 Arcanos para uma largura/altura do palco. Usado em runtime e nos testes EditMode.
        /// </summary>
        public static List<ConstellationNodeLayoutRect> ComputeMonumentalConstellationLayout(
            ArcanaConstellationSnapshot snapshot,
            float stageWidth,
            float stageHeight)
        {
            var results = new List<ConstellationNodeLayoutRect>(22);
            if (snapshot == null || snapshot.Nodes == null)
                return results;

            float safeW = stageWidth > 120f ? stageWidth : ConstellationDefaultStageWidth;
            float safeH = stageHeight > 120f ? stageHeight : ComputeConstellationStageHeight(safeW);
            float baseRing = ComputeConstellationBaseRingDiameter(safeW, safeH);

            for (int i = 0; i < snapshot.Nodes.Count; i++)
            {
                var node = snapshot.Nodes[i];
                ResolveMonumentalNodeCoordinates(node, out float nx, out float ny, out float sc);
                float cx = nx * safeW;
                float cy = ny * safeH;
                float ringSize = baseRing * sc;
                float portraitSize = ringSize * 0.575f;

                string disp = node.DisplayName ?? node.ClassId ?? "";
                float estLabelW = Mathf.Max(ringSize * 0.92f, (disp.Length + 5) * 8.4f + 24f);
                float boxW = Mathf.Max(ringSize, estLabelW);
                float top = cy - ringSize * 0.5f;
                float bottom = cy + ringSize * 0.5f + 52f;
                float left = cx - boxW * 0.5f;
                float right = cx + boxW * 0.5f;

                results.Add(new ConstellationNodeLayoutRect(
                    node.ClassId,
                    disp,
                    node.Group,
                    node.UnlockTier,
                    cx,
                    cy,
                    ringSize,
                    portraitSize,
                    left,
                    top,
                    right,
                    bottom,
                    node.IsApex,
                    node.IsStarter));
            }

            return results;
        }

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
            DetachProfessionsFullscreenOverlayIfNeeded(resetExpandedFlag: true);
            ClearProfessionConstellationVfxStateOnly();
        }

        private void ClearProfessionConstellationVfxStateOnly()
        {
            _constellationStage = null;
            _constellationLinesCanvas = null;
            _constellationTooltip = null;
            _constellationSnapshot = null;
            _constellationNodeVisuals.Clear();
            _constellationNodeById.Clear();
            _constellationTierWatermarks.Clear();
            _constellationFilterButtons.Clear();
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

                bool filteredOut = _constellationPillarFilter.HasValue && nv.Data.Group != _constellationPillarFilter.Value;
                float angle = (nv.HaloBaseRotation + t * nv.HaloSpinDegPerSec) % 360f;
                nv.HaloEl.style.rotate = new Rotate(Angle.Degrees(angle));

                float pulseBase = nv.Data.IsActive ? 1.04f : (nv.Data.IsApex ? 1.0f : 0.96f);
                float amp = nv.Data.IsActive ? 0.055f : 0.032f;
                float sc = pulseBase + amp * Mathf.Sin(t * 2.1f + i * 0.9f);
                nv.HaloEl.style.scale = new Scale(new Vector3(sc, sc, 1f));

                float opBase = nv.Data.IsActive
                    ? 0.95f
                    : (nv.Data.IsUnlocked
                        ? 0.80f
                        : (nv.Data.Readiness == ArcanaUnlockReadiness.ReadyToClaim
                            ? 0.84f
                            : (nv.Data.Readiness == ArcanaUnlockReadiness.TrialAvailable ? 0.48f : 0.30f)));
                float filterMult = filteredOut ? 0.18f : 1.0f;
                nv.HaloEl.style.opacity = Mathf.Clamp01((opBase + 0.12f * Mathf.Sin(t * 2.8f + i * 1.3f)) * filterMult);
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
            Action<string> onClickClass,
            out VisualElement dedicatedLegendBar)
        {
            ClearProfessionConstellationVfxStateOnly();
            _constellationSnapshot = ArcanaProfessionConstellationRules.BuildSnapshot(_unit, sideQuests, chapter, devOverride);

            // Barra dedicada de filtros de pilar + legenda (posicionada ACIMA da constelação — NUNCA cobre nós!)
            dedicatedLegendBar = BuildConstellationLegendBar(_constellationSnapshot);

            var stage = new VisualElement { name = "professions_constellation_stage" };
            EnsureProfessionConstellationStylesheet(stage);
            float initialStageH = ComputeConstellationStageHeight(ConstellationDefaultStageWidth);
            stage.style.minHeight = ConstellationMinStageHeight;
            stage.style.height = initialStageH;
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

            // Camada 1: Canvas Painter2D (estrelas cintilantes + 40 conexões reais de pré-requisitos + fótons 60 FPS + auras)
            var linesCanvas = new VisualElement { name = "professions_constellation_lines_canvas", pickingMode = PickingMode.Ignore };
            linesCanvas.AddToClassList("pd-const-canvas-layer");
            linesCanvas.generateVisualContent += DrawConstellationEnergyNetwork;
            _constellationLinesCanvas = linesCanvas;
            stage.Add(linesCanvas);

            // Camada 1.5: Marcas sutis de camada evolutiva (G5 Ápice -> G1 Origem) na margem esquerda
            BuildConstellationTierWatermarks(stage);

            // Camada 2: Halos sagrados rotativos atrás de Apex / Ativo / Prontos
            var halosLayer = new VisualElement { name = "professions_constellation_halos_layer", pickingMode = PickingMode.Ignore };
            halosLayer.AddToClassList("pd-const-canvas-layer");
            stage.Add(halosLayer);

            // Camada 3: 22 medalhões circulares interativos monumentais
            var nodesLayer = new VisualElement { name = "professions_constellation_nodes_layer" };
            nodesLayer.AddToClassList("pd-const-canvas-layer");
            stage.Add(nodesLayer);

            // Cabeçalhos dos 3 Pilares (ORDEM | EQUILÍBRIO | CAOS) com contagem dinâmica no topo do palco
            stage.Add(BuildConstellationPillarHeaders(_constellationSnapshot));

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

            // Posiciona inicialmente em resolução Full-HD e recalcula perfeitamente a cada GeometryChangedEvent
            LayoutConstellationNodes(ConstellationDefaultStageWidth, initialStageH);
            stage.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float w = evt.newRect.width;
                float h = evt.newRect.height;
                if (w <= 120f || h <= 120f) return;

                float desiredH = ComputeConstellationStageHeight(w);
                if (Mathf.Abs(h - desiredH) > 2f)
                    stage.style.height = desiredH;

                float effectiveH = Mathf.Max(h, desiredH);
                if (Mathf.Abs(w - _constellationLastStageW) > 1f || Mathf.Abs(effectiveH - _constellationLastStageH) > 1f)
                {
                    LayoutConstellationNodes(w, effectiveH);
                    _constellationLinesCanvas?.MarkDirtyRepaint();
                }
            });

            SyncConstellationFilterButtonStates();
            RefreshConstellationFocusVisuals();
            return stage;
        }

        private void BuildConstellationTierWatermarks(VisualElement stage)
        {
            string[] labels = { "G5", "G4", "G3", "G2", "G1" };
            for (int i = 0; i < labels.Length; i++)
            {
                var lbl = new Label(labels[i]) { pickingMode = PickingMode.Ignore };
                lbl.AddToClassList("pd-const-tier-watermark");
                stage.Add(lbl);
                _constellationTierWatermarks.Add(lbl);
            }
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
                title.style.textShadow = CosmicUi.Glow(col, 10f, 0.62f);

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
            var bar = new VisualElement { name = "professions_constellation_legend" };

            int ordemTotal = 0, eqTotal = 0, caosTotal = 0;
            for (int i = 0; i < snapshot.Nodes.Count; i++)
            {
                switch (snapshot.Nodes[i].Group)
                {
                    case ArcanaProfessionGroup.Ordem: ordemTotal++; break;
                    case ArcanaProfessionGroup.Equilibrio: eqTotal++; break;
                    case ArcanaProfessionGroup.Caos: caosTotal++; break;
                }
            }

            // Esquerda: Filtros interativos de Pilar (foco instantâneo sem esconder nada nem sobrepor nós)
            var filterGroup = new VisualElement { name = "professions_constellation_filter_group" };
            filterGroup.AddToClassList("pd-const-filter-group");

            Button MakeFilterBtn(string key, string text, string pillarCss, ArcanaProfessionGroup? targetGroup)
            {
                var btn = new Button(() =>
                {
                    if (targetGroup.HasValue && _constellationPillarFilter.HasValue && _constellationPillarFilter.Value == targetGroup.Value)
                        _constellationPillarFilter = null;
                    else
                        _constellationPillarFilter = targetGroup;
                    SyncConstellationFilterButtonStates();
                    RefreshConstellationFocusVisuals();
                    _constellationLinesCanvas?.MarkDirtyRepaint();
                })
                {
                    name = "professions_filter_" + key,
                    text = text
                };
                btn.AddToClassList("pd-const-filter-btn");
                if (!string.IsNullOrEmpty(pillarCss))
                    btn.AddToClassList(pillarCss);
                _constellationFilterButtons[key] = btn;
                return btn;
            }

            filterGroup.Add(MakeFilterBtn("all", $"TODOS ({snapshot.Nodes.Count})", "", null));
            filterGroup.Add(MakeFilterBtn("ordem", $"✦ ORDEM ({ordemTotal})", "pd-const-filter-btn--ordem", ArcanaProfessionGroup.Ordem));
            filterGroup.Add(MakeFilterBtn("equilibrio", $"◈ EQUILÍBRIO ({eqTotal})", "pd-const-filter-btn--equilibrio", ArcanaProfessionGroup.Equilibrio));
            filterGroup.Add(MakeFilterBtn("caos", $"❖ CAOS ({caosTotal})", "pd-const-filter-btn--caos", ArcanaProfessionGroup.Caos));
            bar.Add(filterGroup);

            // Direita: Legenda limpa das 40 conexões luminosas + indicador de rolagem
            var legendGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            legendGroup.AddToClassList("pd-const-legend-group");

            var doneDot = new VisualElement { pickingMode = PickingMode.Ignore };
            doneDot.AddToClassList("pd-const-legend-dot");
            doneDot.style.backgroundColor = EquilibrioConstColor;
            var doneLbl = new Label("REQUISITO CUMPRIDO (LINHA ACESA)") { pickingMode = PickingMode.Ignore };
            doneLbl.AddToClassList("pd-const-legend-text");

            var pendDot = new VisualElement { pickingMode = PickingMode.Ignore };
            pendDot.AddToClassList("pd-const-legend-dot");
            pendDot.style.backgroundColor = new Color(0.55f, 0.64f, 0.78f, 0.65f);
            var pendLbl = new Label("PENDENTE") { pickingMode = PickingMode.Ignore };
            pendLbl.AddToClassList("pd-const-legend-text");

            var countLbl = new Label($"✦ {snapshot.SatisfiedEdgeCount}/{snapshot.Edges.Count} VÍNCULOS ATIVOS") { pickingMode = PickingMode.Ignore };
            countLbl.AddToClassList("pd-const-legend-counter");

            var scrollHint = new Label("↕ ROLE PARA EXPLORAR") { pickingMode = PickingMode.Ignore };
            scrollHint.AddToClassList("pd-const-scroll-hint");

            legendGroup.Add(doneDot);
            legendGroup.Add(doneLbl);
            legendGroup.Add(pendDot);
            legendGroup.Add(pendLbl);
            legendGroup.Add(countLbl);
            legendGroup.Add(scrollHint);
            bar.Add(legendGroup);

            return bar;
        }

        private void SyncConstellationFilterButtonStates()
        {
            foreach (var kv in _constellationFilterButtons)
            {
                bool active = false;
                if (!_constellationPillarFilter.HasValue && kv.Key == "all")
                    active = true;
                else if (_constellationPillarFilter.HasValue)
                    active = string.Equals(kv.Key, _constellationPillarFilter.Value.ToString(), StringComparison.OrdinalIgnoreCase);

                if (active)
                    kv.Value.AddToClassList("pd-const-filter-btn--active");
                else
                    kv.Value.RemoveFromClassList("pd-const-filter-btn--active");
            }
        }

        private ConstellationNodeVisual CreateConstellationNodeVisual(
            ArcanaConstellationNode nodeData,
            VisualElement halosLayer,
            Action<string> onHoverClass,
            Action<string> onClickClass)
        {
            Color pillarCol = GetConstellationPillarColor(nodeData.Group);
            bool canClaimUnlock = nodeData.Readiness == ArcanaUnlockReadiness.ReadyToClaim;
            bool trialAvailable = nodeData.Readiness == ArcanaUnlockReadiness.TrialAvailable;
            bool trialInProgress = nodeData.Readiness == ArcanaUnlockReadiness.TrialInProgress;
            Color amberCol = CosmicTheme.Hex(0xFFB84D);

            var nv = new ConstellationNodeVisual
            {
                Data = nodeData
            };

            // Halo orbital rotativo atrás dos Apex (G5/G4 Supremo), da classe ATIVA e de classes prontas p/ desbloqueio ou provação
            if (nodeData.IsApex || nodeData.IsActive || canClaimUnlock || trialAvailable)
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
                    halo.style.opacity = nodeData.IsActive
                        ? 0.95f
                        : (nodeData.IsUnlocked ? 0.78f : (canClaimUnlock ? 0.84f : (trialAvailable ? 0.48f : 0.30f)));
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
                    float topOffset = artTex.height * (nodeData.IsUnlocked ? 0.032f : 0.022f);
                    artImg.sourceRect = new Rect(0f, topOffset, side, side);
                }
                if (!nodeData.IsUnlocked)
                {
                    artImg.tintColor = canClaimUnlock
                        ? new Color(0.97f, 1.0f, 0.96f, 0.98f)
                        : ((trialAvailable || trialInProgress)
                            ? new Color(0.88f, 0.93f, 1.0f, 0.94f)
                            : new Color(0.76f, 0.80f, 0.88f, 0.86f));
                }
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
            ringEl.style.opacity = nodeData.IsUnlocked
                ? 1.0f
                : (canClaimUnlock ? 0.98f : ((trialAvailable || trialInProgress) ? 0.90f : 0.72f));
            nv.RingOverlay = ringEl;
            medBox.Add(ringEl);

            // Selo superior no aro (★ Ativo | ✦ Desbloquear | ◆ Provação Disponível | Cadeado vetorial para Bloqueado / Em Provação)
            if (nodeData.IsActive || !nodeData.IsUnlocked)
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
                else if (canClaimUnlock)
                {
                    SetBorderColor(crest.style, EmeraldGlow);
                    var readyLbl = new Label("✦") { pickingMode = PickingMode.Ignore };
                    readyLbl.AddToClassList("pd-const-crest-glyph");
                    readyLbl.style.color = EmeraldGlow;
                    crest.Add(readyLbl);
                }
                else if (trialAvailable)
                {
                    SetBorderColor(crest.style, EquilibrioConstColor);
                    var trialLbl = new Label("◆") { pickingMode = PickingMode.Ignore };
                    trialLbl.AddToClassList("pd-const-crest-glyph");
                    trialLbl.style.color = EquilibrioConstColor;
                    crest.Add(trialLbl);
                }
                else
                {
                    Color lockTint = trialInProgress ? amberCol : pillarCol;
                    SetBorderColor(crest.style, new Color(lockTint.r, lockTint.g, lockTint.b, trialInProgress ? 0.82f : 0.56f));
                    var lockCanvas = new VisualElement { pickingMode = PickingMode.Ignore };
                    lockCanvas.style.width = 14;
                    lockCanvas.style.height = 14;
                    lockCanvas.generateVisualContent += ctx => DrawVectorPadlockIcon(ctx, lockTint);
                    crest.Add(lockCanvas);
                }
                medBox.Add(crest);
                nv.CrestBadge = crest;
            }

            // Pílula dinâmica de pré-requisito (aparece automaticamente sobre nós relacionados no hover!)
            var reqPill = new Label("") { pickingMode = PickingMode.Ignore };
            reqPill.AddToClassList("pd-const-req-pill");
            nv.ReqPill = reqPill;
            medBox.Add(reqPill);

            root.Add(medBox);

            // Placa de nome nítida AAA abaixo do medalhão (G{tier} · NOME sem quebra no meio da palavra)
            var labelStack = new VisualElement { pickingMode = PickingMode.Ignore };
            labelStack.AddToClassList("pd-const-label-stack");
            nv.LabelStack = labelStack;

            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("pd-const-nameplate");
            if (nodeData.IsActive)
            {
                plate.style.backgroundColor = new Color(0.15f, 0.11f, 0.04f, 0.96f);
                SetBorderColor(plate.style, new Color(1.0f, 0.85f, 0.38f, 0.92f));
            }
            else if (nodeData.IsUnlocked)
            {
                SetBorderColor(plate.style, new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.62f));
            }
            else if (canClaimUnlock)
            {
                SetBorderColor(plate.style, new Color(EmeraldGlow.r, EmeraldGlow.g, EmeraldGlow.b, 0.78f));
            }
            else if (trialAvailable)
            {
                SetBorderColor(plate.style, new Color(EquilibrioConstColor.r, EquilibrioConstColor.g, EquilibrioConstColor.b, 0.58f));
            }
            else if (trialInProgress)
            {
                SetBorderColor(plate.style, new Color(amberCol.r, amberCol.g, amberCol.b, 0.62f));
            }
            nv.Nameplate = plate;

            var tierLbl = new Label($"G{nodeData.UnlockTier} ·") { pickingMode = PickingMode.Ignore };
            tierLbl.AddToClassList("pd-const-tier-tag");
            tierLbl.style.color = nodeData.IsUnlocked ? pillarCol : new Color(pillarCol.r, pillarCol.g, pillarCol.b, 0.78f);

            var nameLbl = new Label(nodeData.DisplayName.ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("pd-const-name-lbl");
            nameLbl.style.color = nodeData.IsActive
                ? CosmicTheme.Hex(0xFFF5C8)
                : (nodeData.IsUnlocked ? CosmicTheme.Hex(0xF6FAFF) : CosmicTheme.Hex(0xCAD8EC));
            ApplyReadableTextShadow(nameLbl);

            plate.Add(tierLbl);
            plate.Add(nameLbl);
            labelStack.Add(plate);

            if (nodeData.IsActive)
            {
                var activeChip = new Label("[ATIVO]") { name = "profession_chip_active_" + nodeData.ClassId, pickingMode = PickingMode.Ignore };
                activeChip.AddToClassList("pd-const-state-chip");
                activeChip.style.color = CosmicTheme.Hex(0x120D03);
                activeChip.style.backgroundColor = CosmicTheme.Hex(0xF6C95E);
                labelStack.Add(activeChip);
            }
            else if (canClaimUnlock)
            {
                var claimChip = new Label("✦ DESBLOQUEAR") { name = "profession_chip_ready_" + nodeData.ClassId, pickingMode = PickingMode.Ignore };
                claimChip.AddToClassList("pd-const-state-chip");
                claimChip.style.color = CosmicTheme.Hex(0x031814);
                claimChip.style.backgroundColor = EmeraldGlow;
                labelStack.Add(claimChip);
            }
            else if (trialInProgress)
            {
                var ev = nodeData.UnlockEvaluation;
                string progTxt = ev != null && ev.TrialRequired > 0
                    ? $"PROVAÇÃO {ev.TrialProgress}/{ev.TrialRequired}"
                    : "EM PROVAÇÃO";
                var progChip = new Label(progTxt) { name = "profession_chip_trial_progress_" + nodeData.ClassId, pickingMode = PickingMode.Ignore };
                progChip.AddToClassList("pd-const-state-chip");
                progChip.style.color = CosmicTheme.Hex(0xFFE09E);
                progChip.style.backgroundColor = new Color(0.24f, 0.14f, 0.03f, 0.96f);
                SetBorderWidth(progChip.style, 1f);
                SetBorderColor(progChip.style, amberCol);
                labelStack.Add(progChip);
            }
            else if (trialAvailable)
            {
                var trialChip = new Label("PROVAÇÃO") { name = "profession_chip_trial_available_" + nodeData.ClassId, pickingMode = PickingMode.Ignore };
                trialChip.AddToClassList("pd-const-state-chip");
                trialChip.style.color = CosmicTheme.Hex(0xB8FAFF);
                trialChip.style.backgroundColor = new Color(0.05f, 0.18f, 0.24f, 0.96f);
                SetBorderWidth(trialChip.style, 1f);
                SetBorderColor(trialChip.style, EquilibrioConstColor);
                labelStack.Add(trialChip);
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

            if (_constellationSnapshot == null) return;

            var layoutRects = ComputeMonumentalConstellationLayout(_constellationSnapshot, stageW, stageH);
            for (int i = 0; i < layoutRects.Count; i++)
            {
                var lr = layoutRects[i];
                if (!_constellationNodeById.TryGetValue(lr.ClassId, out var nv))
                    continue;

                float cx = lr.CenterX;
                float cy = lr.CenterY;
                float ringSize = lr.RingDiameter;
                float portraitSize = lr.PortraitDiameter;
                float portraitOff = (ringSize - portraitSize) * 0.5f;

                nv.ScreenCenter = new Vector2(cx, cy);
                nv.RingDiameter = ringSize;

                nv.Root.style.left = cx - ringSize * 0.5f;
                nv.Root.style.top = cy - ringSize * 0.5f;
                nv.Root.style.width = ringSize;
                nv.Root.style.height = ringSize + 44f;

                nv.MedallionBox.style.width = ringSize;
                nv.MedallionBox.style.height = ringSize;

                nv.PortraitClip.style.left = portraitOff;
                nv.PortraitClip.style.top = portraitOff;
                nv.PortraitClip.style.width = portraitSize;
                nv.PortraitClip.style.height = portraitSize;
                SetBorderRadius(nv.PortraitClip.style, portraitSize * 0.5f);

                nv.LabelStack.style.top = GetConstellationLabelOffsetBelowRing(nv.Data.Group, ringSize);

                if (nv.CrestBadge != null)
                {
                    nv.CrestBadge.style.top = nv.Data.Group == ArcanaProfessionGroup.Equilibrio
                        ? ringSize * 0.08f
                        : (nv.Data.Group == ArcanaProfessionGroup.Ordem ? ringSize * 0.04f : -2f);
                }

                if (nv.HaloEl != null)
                {
                    float haloSize = ringSize * (nv.Data.IsActive ? 1.56f : 1.46f);
                    nv.HaloEl.style.width = haloSize;
                    nv.HaloEl.style.height = haloSize;
                    nv.HaloEl.style.left = cx - haloSize * 0.5f;
                    nv.HaloEl.style.top = cy - haloSize * 0.5f;
                }
            }

            // Posiciona as 5 linhas/marcas sutis de camada evolutiva (G5 -> G1)
            float[] watermarkNormY = { 0.123f, 0.300f, 0.480f, 0.700f, 0.884f };
            for (int i = 0; i < _constellationTierWatermarks.Count && i < watermarkNormY.Length; i++)
            {
                _constellationTierWatermarks[i].style.top = watermarkNormY[i] * stageH - 8f;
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
                bool matchesPillarFilter = !_constellationPillarFilter.HasValue || nv.Data.Group == _constellationPillarFilter.Value;
                bool isRelevant = hasHover
                    ? (isHovered || isPrereq || isEvolution)
                    : matchesPillarFilter;

                float scale = isHovered ? 1.09f : ((isPrereq || isEvolution) ? 1.04f : (isSelected ? 1.025f : 1.0f));
                nv.MedallionBox.style.scale = new Scale(new Vector3(scale, scale, 1f));
                nv.Root.style.opacity = isRelevant ? 1.0f : (hasHover ? 0.36f : 0.28f);

                if (nv.RingOverlay != null)
                {
                    float baseRingOp = nv.Data.IsUnlocked
                        ? 1.0f
                        : (nv.Data.Readiness == ArcanaUnlockReadiness.ReadyToClaim
                            ? 0.98f
                            : ((nv.Data.Readiness == ArcanaUnlockReadiness.TrialAvailable || nv.Data.Readiness == ArcanaUnlockReadiness.TrialInProgress) ? 0.90f : 0.72f));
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
                            nv.ReqPill.style.backgroundColor = new Color(0.24f, 0.13f, 0.05f, 0.96f);
                            SetBorderColor(nv.ReqPill.style, CosmicTheme.Hex(0xFFAE52));
                        }
                    }
                    else if (isEvolution)
                    {
                        nv.ReqPill.style.display = DisplayStyle.Flex;
                        nv.ReqPill.text = "▲ EVOLUÇÃO";
                        nv.ReqPill.style.color = CosmicTheme.Hex(0xCCF7FF);
                        nv.ReqPill.style.backgroundColor = new Color(0.05f, 0.17f, 0.24f, 0.95f);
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
            SetBorderColor(_constellationTooltip.style, new Color(col.r, col.g, col.b, 0.78f));

            string statusTag;
            if (node.IsActive) statusTag = "ATIVO";
            else if (node.IsUnlocked) statusTag = "DESBLOQUEADO";
            else
            {
                switch (node.Readiness)
                {
                    case ArcanaUnlockReadiness.ReadyToClaim: statusTag = "PRONTA P/ DESBLOQUEAR"; break;
                    case ArcanaUnlockReadiness.TrialInProgress: statusTag = "PROVAÇÃO EM ANDAMENTO"; break;
                    case ArcanaUnlockReadiness.TrialAvailable: statusTag = "PROVAÇÃO DISPONÍVEL"; break;
                    default: statusTag = "BLOQUEADO"; break;
                }
            }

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

            int extraTipLines = 0;
            if (!node.IsUnlocked && node.UnlockEvaluation != null)
            {
                var ev = node.UnlockEvaluation;
                if (ev.TrialQuest != null && ev.TrialQuest.RequiredStoryChapter > 0)
                {
                    var chLbl = new Label((ev.ChapterRequirementMet ? "✓ " : "✕ ") + $"História Principal: Capítulo {ev.TrialQuest.RequiredStoryChapter}")
                    {
                        pickingMode = PickingMode.Ignore
                    };
                    chLbl.AddToClassList("pd-const-tip-req-line");
                    chLbl.style.color = ev.ChapterRequirementMet ? EmeraldGlow : CosmicTheme.Hex(0xFF9C72);
                    _constellationTipReqsContainer.Add(chLbl);
                    extraTipLines++;
                }

                if (ev.TrialQuest != null)
                {
                    var tq = ev.TrialQuest;
                    bool trialDone = ev.TrialStatus == SideQuestStatus.Completed || ev.TrialStatus == SideQuestStatus.ReadyToClaim;
                    string trialPrefix = trialDone
                        ? "✓ "
                        : (ev.TrialStatus == SideQuestStatus.Active ? "◎ " : (ev.TrialStatus == SideQuestStatus.Available ? "◆ " : "✕ "));
                    string trialSuffix = ev.TrialStatus == SideQuestStatus.ReadyToClaim
                        ? $" ({ev.TrialProgress}/{ev.TrialRequired} — Pronta p/ Resgate!)"
                        : $" ({ev.TrialProgress}/{ev.TrialRequired})";
                    var trialLbl = new Label(trialPrefix + $"Provação: {tq.Title}{trialSuffix}")
                    {
                        pickingMode = PickingMode.Ignore
                    };
                    trialLbl.AddToClassList("pd-const-tip-req-line");
                    trialLbl.style.color = trialDone
                        ? EmeraldGlow
                        : (ev.TrialStatus == SideQuestStatus.Active
                            ? CosmicTheme.Hex(0xFFB84D)
                            : (ev.TrialStatus == SideQuestStatus.Available ? EquilibrioConstColor : CosmicTheme.Hex(0xFF9C72)));
                    _constellationTipReqsContainer.Add(trialLbl);
                    extraTipLines++;
                }

                if (node.Readiness == ArcanaUnlockReadiness.Locked && !string.IsNullOrEmpty(ev.BlockingReasonPt))
                {
                    var blockLbl = new Label($"⚠ {ev.BlockingReasonPt}") { pickingMode = PickingMode.Ignore };
                    blockLbl.AddToClassList("pd-const-tip-req-line");
                    blockLbl.style.color = CosmicTheme.Hex(0xFFB078);
                    _constellationTipReqsContainer.Add(blockLbl);
                    extraTipLines++;
                }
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

            if (node.IsUnlocked)
                _constellationTipHint.text = "Clique para inspecionar em 3D e ativar esta classe";
            else if (node.Readiness == ArcanaUnlockReadiness.ReadyToClaim)
                _constellationTipHint.text = "Clique para resgatar e desbloquear esta classe agora!";
            else if (node.Readiness == ArcanaUnlockReadiness.TrialAvailable)
                _constellationTipHint.text = "Clique para aceitar a Provação de Desbloqueio";
            else if (node.Readiness == ArcanaUnlockReadiness.TrialInProgress)
                _constellationTipHint.text = "Clique para acompanhar a Provação em andamento";
            else
                _constellationTipHint.text = "Clique para ver os requisitos pendentes";

            // Posicionamento inteligente dentro do palco monumental (nunca cobre cabeçalho nem sai da tela!)
            float sw = _constellationLastStageW > 120f ? _constellationLastStageW : ConstellationDefaultStageWidth;
            float sh = _constellationLastStageH > 120f ? _constellationLastStageH : ComputeConstellationStageHeight(sw);
            float tipW = 316f;
            float estTipH = 166f + (incoming.Count + extraTipLines) * 20f + (outgoing.Count > 0 ? 24f : 0f);

            float x = nv.ScreenCenter.x + nv.RingDiameter * 0.58f + 16f;
            if (x + tipW > sw - 16f)
                x = nv.ScreenCenter.x - nv.RingDiameter * 0.58f - tipW - 16f;
            x = Mathf.Clamp(x, 14f, Mathf.Max(14f, sw - tipW - 14f));

            float y = nv.ScreenCenter.y - estTipH * 0.45f;
            y = Mathf.Clamp(y, ConstellationPillarHeaderClearance, Mathf.Max(ConstellationPillarHeaderClearance, sh - estTipH - 18f));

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
        // RENDERIZAÇÃO PAINTER2D 60 FPS: 40 CONEXÕES COLORIDAS + FÓTONS + GEOMETRIA SAGRADA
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

            // 1. Campo estelar vivo, divisórias de pilares e linhas sutis de horizonte G1..G5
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
            float[] divX = { w * 0.342f, w * 0.658f };
            p.lineWidth = 1.1f;
            p.strokeColor = new Color(0.78f, 0.86f, 0.98f, 0.09f);
            for (int d = 0; d < divX.Length; d++)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(divX[d], 68f));
                p.LineTo(new Vector2(divX[d], h - 22f));
                p.Stroke();
            }

            // Horizontes tênues das 5 camadas (G5 Ápice -> G1 Origem) para leitura espacial imediata
            float[] tierNormY = { 0.123f, 0.300f, 0.480f, 0.700f, 0.884f };
            p.lineWidth = 0.8f;
            p.strokeColor = new Color(0.84f, 0.76f, 0.56f, 0.055f);
            for (int ti = 0; ti < tierNormY.Length; ti++)
            {
                float ty = tierNormY[ti] * h;
                p.BeginPath();
                p.MoveTo(new Vector2(96f, ty));
                p.LineTo(new Vector2(w - 22f, ty));
                p.Stroke();
            }

            // Anéis astrolábio cósmicos sutis atrás dos 3 ápices para profundidade AAA
            float[] pillarCenterX = { w * 0.172f, w * 0.500f, w * 0.830f };
            Color[] pillarCols = { OrdemConstColor, EquilibrioConstColor, CaosConstColor };
            for (int g = 0; g < 3; g++)
            {
                p.lineWidth = 0.9f;
                p.strokeColor = new Color(pillarCols[g].r, pillarCols[g].g, pillarCols[g].b, 0.065f);
                p.BeginPath();
                p.Arc(new Vector2(pillarCenterX[g], h * 0.123f), 118f, 0f, 360f);
                p.Stroke();
            }

            // 56 micro-estrelas cintilantes determinísticas distribuídas por toda a altura monumental
            for (int s = 0; s < 56; s++)
            {
                float sx = ((s * 73.137f + 19.3f) % 97.0f) / 97.0f * w;
                float sy = 72f + (((s * 41.719f + 11.7f) % 89.0f) / 89.0f) * (h - 98f);
                float twinkle = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(t * (1.35f + (s % 5) * 0.35f) + s * 2.1f));
                Color sc = sx < w * 0.342f
                    ? OrdemConstColor
                    : (sx < w * 0.658f ? EquilibrioConstColor : CaosConstColor);
                float rad = (s % 4 == 0) ? 2.15f : 1.25f;
                p.fillColor = new Color(sc.r, sc.g, sc.b, twinkle * 0.56f);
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

            bool matchesPillarFilter = !_constellationPillarFilter.HasValue
                || edge.FromGroup == _constellationPillarFilter.Value
                || edge.ToGroup == _constellationPillarFilter.Value;

            Color srcCol = GetConstellationPillarColor(edge.FromGroup);
            Color dstCol = GetConstellationPillarColor(edge.ToGroup);

            if (edge.IsSatisfied)
            {
                // CONEXÃO CONCLUÍDA -> LINHA COLORIDA VIBRANTE + GLOW VOLUMÉTRICO + ÂNCORAS NO ARO + FÓTONS 60 FPS!
                float filterMult = (!hasFocus && !matchesPillarFilter) ? 0.22f : 1.0f;
                float dimFactor = (hasFocus ? (isFocusedEdge ? 1.28f : 0.24f) : (edge.IsCrossPillar ? 0.84f : 1.0f)) * filterMult;
                float pulse = 0.88f + 0.12f * Mathf.Sin(t * 2.6f + edgeOrdinal * 0.7f);

                // Passagem 1: Halo volumétrico externo
                DrawColoredQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y, srcCol, dstCol,
                    edge.IsCrossPillar, width: isFocusedEdge ? 9.8f : 7.2f, alpha: Mathf.Clamp01(0.21f * dimFactor * pulse));

                // Passagem 2: Filamento colorido principal
                DrawColoredQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y, srcCol, dstCol,
                    edge.IsCrossPillar, width: isFocusedEdge ? 3.85f : 2.75f, alpha: Mathf.Clamp01(0.84f * dimFactor));

                // Passagem 3: Núcleo incandescente branco-dourado/ciano
                Color brightCore = Color.Lerp(srcCol, Color.white, 0.60f);
                Color brightCoreEnd = Color.Lerp(dstCol, Color.white, 0.60f);
                DrawColoredQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y, brightCore, brightCoreEnd,
                    edge.IsCrossPillar, width: isFocusedEdge ? 1.55f : 1.15f, alpha: Mathf.Clamp01(0.92f * dimFactor));

                // Centelhas luminosas na saída/entrada do raio dos medalhões conectados
                if (!hasFocus || isFocusedEdge)
                {
                    DrawEdgeRimFlare(p, p0, new Vector2(cx, cy), fromNv.RingDiameter * 0.40f, srcCol, 0.78f * dimFactor);
                    DrawEdgeRimFlare(p, p1, new Vector2(cx, cy), toNv.RingDiameter * 0.40f, dstCol, 0.78f * dimFactor);
                }

                // Partículas de fótons viajando do pré-requisito concluído -> classe destino!
                if ((!hasFocus && matchesPillarFilter) || isFocusedEdge)
                {
                    int photonCount = isFocusedEdge ? 3 : (edge.IsCrossPillar ? 2 : 2);
                    float speed = isFocusedEdge ? 0.46f : 0.27f;
                    for (int k = 0; k < photonCount; k++)
                    {
                        float u = ((t * speed) + (edgeOrdinal * 0.173f) + (k / (float)photonCount)) % 1.0f;
                        ArcanaProfessionConstellationRules.EvalQuadraticBezier(p0.x, p0.y, cx, cy, p1.x, p1.y, u, out float fx, out float fy);
                        Color pCol = Color.Lerp(srcCol, dstCol, u);
                        float fadeEnds = Mathf.Sin(u * Mathf.PI);

                        // Cauda suave do fóton
                        float uTrail = Mathf.Max(0f, u - 0.048f);
                        ArcanaProfessionConstellationRules.EvalQuadraticBezier(p0.x, p0.y, cx, cy, p1.x, p1.y, uTrail, out float tx, out float ty);
                        p.lineWidth = isFocusedEdge ? 3.5f : 2.6f;
                        p.strokeColor = new Color(pCol.r, pCol.g, pCol.b, 0.60f * fadeEnds);
                        p.BeginPath();
                        p.MoveTo(new Vector2(tx, ty));
                        p.LineTo(new Vector2(fx, fy));
                        p.Stroke();

                        // Halo do fóton
                        p.fillColor = new Color(pCol.r, pCol.g, pCol.b, 0.46f * fadeEnds);
                        p.BeginPath();
                        p.Arc(new Vector2(fx, fy), isFocusedEdge ? 5.8f : 4.3f, 0f, 360f);
                        p.ClosePath();
                        p.Fill();

                        // Centro brilhante branco
                        p.fillColor = new Color(1f, 1f, 1f, 0.96f * fadeEnds);
                        p.BeginPath();
                        p.Arc(new Vector2(fx, fy), isFocusedEdge ? 2.3f : 1.75f, 0f, 360f);
                        p.ClosePath();
                        p.Fill();
                    }
                }
            }
            else
            {
                // CONEXÃO PENDENTE (requisito ainda não concluído)
                if ((hasFocus && !isFocusedEdge) || (!hasFocus && !matchesPillarFilter))
                {
                    DrawDashedQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y,
                        new Color(0.58f, 0.68f, 0.82f, 0.06f), width: 1.0f, dashCount: 10, phaseOffset: 0f);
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
                        new Color(pendingCol.r, pendingCol.g, pendingCol.b, 0.62f),
                        width: 2.3f, dashCount: 16, phaseOffset: (t * 0.45f) % 1f);

                    if (progress > 0.02f)
                    {
                        DrawPartialQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y, progress,
                            new Color(srcCol.r, srcCol.g, srcCol.b, 0.90f), width: 3.1f);
                    }
                }
                else
                {
                    // Estado idle: conexões intra-pilar finas e elegantes; conexões entre pilares tracejadas sutis
                    if (edge.IsCrossPillar)
                    {
                        DrawDashedQuadraticCurve(p, p0.x, p0.y, cx, cy, p1.x, p1.y,
                            new Color(0.64f, 0.75f, 0.90f, 0.19f), width: 1.25f, dashCount: 16, phaseOffset: 0f);
                    }
                    else
                    {
                        p.lineWidth = 1.45f;
                        p.strokeColor = new Color(0.68f, 0.78f, 0.92f, 0.30f);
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
                    p.fillColor = new Color(arrowCol.r, arrowCol.g, arrowCol.b, 0.94f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(ax, ay) + dir * 6.5f);
                    p.LineTo(new Vector2(ax, ay) - dir * 4.5f + perp * 4.8f);
                    p.LineTo(new Vector2(ax, ay) - dir * 4.5f - perp * 4.8f);
                    p.ClosePath();
                    p.Fill();
                }
            }
        }

        private static void DrawEdgeRimFlare(Painter2D p, Vector2 center, Vector2 toward, float radius, Color col, float alpha)
        {
            Vector2 dir = toward - center;
            if (dir.sqrMagnitude < 1f) return;
            dir.Normalize();
            Vector2 pt = center + dir * radius;

            p.fillColor = new Color(col.r, col.g, col.b, Mathf.Clamp01(alpha * 0.45f));
            p.BeginPath();
            p.Arc(pt, 5.2f, 0f, 360f);
            p.ClosePath();
            p.Fill();

            p.fillColor = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha * 0.90f));
            p.BeginPath();
            p.Arc(pt, 2.0f, 0f, 360f);
            p.ClosePath();
            p.Fill();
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

            // Gradiente cromático suave de 12 segmentos para sinergias entre pilares (ex.: Ciano -> Ouro / Carmesim)
            const int Segments = 12;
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
            const int Steps = 12;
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
                bool canClaim = d.Readiness == ArcanaUnlockReadiness.ReadyToClaim;
                bool trialAvail = d.Readiness == ArcanaUnlockReadiness.TrialAvailable;
                bool trialProg = d.Readiness == ArcanaUnlockReadiness.TrialInProgress;
                if (!d.IsActive && !isFocused && !canClaim && !trialAvail && !trialProg) continue;
                if (_constellationPillarFilter.HasValue && d.Group != _constellationPillarFilter.Value && !isFocused) continue;

                Color col = d.IsActive
                    ? CosmicTheme.Gold
                    : (canClaim
                        ? EmeraldGlow
                        : (trialProg
                            ? CosmicTheme.Hex(0xFFB84D)
                            : (trialAvail ? EquilibrioConstColor : GetConstellationPillarColor(d.Group))));
                Vector2 c = nv.ScreenCenter;
                float r = nv.RingDiameter * 0.43f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.8f + i);

                // Anel luminoso pulsante ao redor do medalhão monumental
                float baseAlpha = (d.IsActive || canClaim || isFocused) ? 0.38f : 0.22f;
                float pulseAlpha = (d.IsActive || canClaim || isFocused) ? 0.36f : 0.22f;
                p.lineWidth = d.IsActive ? 2.8f : (canClaim ? 2.4f : 1.8f);
                p.strokeColor = new Color(col.r, col.g, col.b, baseAlpha + pulseAlpha * pulse);
                p.BeginPath();
                p.Arc(c, r + 4.5f + pulse * 4.0f, 0f, 360f);
                p.Stroke();

                // Pequenos filamentos elétricos orbitando o nó ATIVO (efeito AAA de ressonância cósmica)
                if (d.IsActive)
                {
                    for (int a = 0; a < 3; a++)
                    {
                        float startAng = (t * 85f + a * 120f) % 360f;
                        p.lineWidth = 2.0f;
                        p.strokeColor = new Color(1f, 0.94f, 0.72f, 0.78f);
                        p.BeginPath();
                        p.Arc(c, r + 10.0f, startAng, startAng + 42f);
                        p.Stroke();
                    }
                }
            }
        }

        private static void DrawVectorPadlockIcon(MeshGenerationContext ctx, Color tint)
        {
            var p = ctx.painter2D;
            Color c = Color.Lerp(tint, new Color(0.86f, 0.91f, 0.98f, 1f), 0.65f);
            // Arco superior do cadeado (escalado p/ 14x14)
            p.lineWidth = 1.7f;
            p.strokeColor = c;
            p.BeginPath();
            p.Arc(new Vector2(7f, 5.4f), 2.9f, 180f, 360f);
            p.Stroke();
            // Corpo do cadeado
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(3.0f, 6.0f));
            p.LineTo(new Vector2(11.0f, 6.0f));
            p.LineTo(new Vector2(11.0f, 12.2f));
            p.LineTo(new Vector2(3.0f, 12.2f));
            p.ClosePath();
            p.Fill();
            // Fechadura central escura
            p.fillColor = new Color(0.05f, 0.08f, 0.14f, 1f);
            p.BeginPath();
            p.Arc(new Vector2(7f, 9.0f), 1.2f, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }
    }
}
