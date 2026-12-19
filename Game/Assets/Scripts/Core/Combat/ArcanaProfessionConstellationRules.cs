using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Quests;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Nó individual da Constelação Cósmica dos 22 Arcanos (3 pilares: ORDEM / EQUILÍBRIO / CAOS),
    /// com coordenadas normalizadas [0..1] (Y cresce de cima=0 para baixo=1, alinhado ao UI Toolkit).
    /// </summary>
    public sealed class ArcanaConstellationNode
    {
        public string ClassId;
        public string DisplayName;
        public int ArcanaNumber;
        public ArcanaProfessionGroup Group;
        public int UnlockTier; // 1 (Inicial) .. 5 (Suprema)
        public float NormX;
        public float NormY;
        public float NodeScale;
        public bool IsStarter;
        public bool IsApex;

        // Estado dinâmico avaliado para o herói atual
        public bool IsUnlocked;
        public bool IsActive;
        public bool AllPrereqsSatisfied;
        public ArcanaUnlockReadiness Readiness;
        public int CurrentMasteryLevel;
        public int SatisfiedPrereqCount;
        public int TotalPrereqCount;
        public ArcanaUnlockEvaluation UnlockEvaluation;
    }

    /// <summary>
    /// Aresta real de pré-requisito da Constelação: conecta a classe pré-requisito (FromClassId)
    /// até a classe de destino (ToClassId), indicando em tempo real se o requisito foi cumprido
    /// (IsSatisfied == true -> linha acende na cor do pilar com partículas de energia!).
    /// </summary>
    public sealed class ArcanaConstellationEdge
    {
        public string FromClassId;
        public string ToClassId;
        public int RequiredLevel;
        public int CurrentLevel;
        public ArcanaProfessionGroup FromGroup;
        public ArcanaProfessionGroup ToGroup;
        public bool IsCrossPillar;
        public bool IsSatisfied;
        public bool IsTargetUnlocked;
        public bool IsTargetActive;

        /// <summary>Progresso normalizado [0..1] do requisito desta conexão.</summary>
        public float ProgressRatio =>
            IsSatisfied ? 1f : (RequiredLevel > 0 ? Math.Max(0f, Math.Min(1f, (float)CurrentLevel / RequiredLevel)) : 0f);
    }

    /// <summary>
    /// Snapshot completo da Constelação dos 22 Arcanos pronta para renderização 60 FPS
    /// (nós, 42 arestas reais de pré-requisitos, consultas de foco/hover e curvaturas Bezier).
    /// </summary>
    public sealed class ArcanaConstellationSnapshot
    {
        public readonly List<ArcanaConstellationNode> Nodes = new List<ArcanaConstellationNode>(22);
        public readonly List<ArcanaConstellationEdge> Edges = new List<ArcanaConstellationEdge>(48);
        private readonly Dictionary<string, ArcanaConstellationNode> _nodeById =
            new Dictionary<string, ArcanaConstellationNode>(StringComparer.OrdinalIgnoreCase);

        public int UnlockedCount;
        public int SatisfiedEdgeCount;

        internal void AddNode(ArcanaConstellationNode node)
        {
            Nodes.Add(node);
            _nodeById[node.ClassId] = node;
        }

        public ArcanaConstellationNode GetNode(string classId)
        {
            if (string.IsNullOrEmpty(classId)) return null;
            return _nodeById.TryGetValue(classId, out var node) ? node : null;
        }

        public List<ArcanaConstellationEdge> GetIncomingEdges(string classId)
        {
            var result = new List<ArcanaConstellationEdge>();
            if (string.IsNullOrEmpty(classId)) return result;
            for (int i = 0; i < Edges.Count; i++)
            {
                if (string.Equals(Edges[i].ToClassId, classId, StringComparison.OrdinalIgnoreCase))
                    result.Add(Edges[i]);
            }
            return result;
        }

        public List<ArcanaConstellationEdge> GetOutgoingEdges(string classId)
        {
            var result = new List<ArcanaConstellationEdge>();
            if (string.IsNullOrEmpty(classId)) return result;
            for (int i = 0; i < Edges.Count; i++)
            {
                if (string.Equals(Edges[i].FromClassId, classId, StringComparison.OrdinalIgnoreCase))
                    result.Add(Edges[i]);
            }
            return result;
        }

        public bool IsEdgeConnectedTo(ArcanaConstellationEdge edge, string classId)
        {
            if (edge == null || string.IsNullOrEmpty(classId)) return false;
            return string.Equals(edge.FromClassId, classId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(edge.ToClassId, classId, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Motor puro C# da Constelação de Classes — 22 Arcanos (ORDEM / EQUILÍBRIO / CAOS):
    /// - Define posições celestes balanceadas de G1 (base) até G5/Suprema (topo) sem sobreposição;
    /// - Constrói 100% das conexões a partir dos pré-requisitos reais de <see cref="AetherChroniclesCatalog"/>;
    /// - Avalia dinamicamente quais conexões foram cumpridas pelo jogador via <see cref="ArcanaProfessionCatalog"/>
    ///   para iluminar cada linha de ligação na cor do pilar correspondente;
    /// - Calcula curvas quadráticas de Bézier limpas que evitam colisões visuais entre pilares.
    /// </summary>
    public static class ArcanaProfessionConstellationRules
    {
        private readonly struct NodeLayoutSpec
        {
            public readonly string ClassId;
            public readonly float NormX;
            public readonly float NormY;
            public readonly float NodeScale;
            public readonly bool IsStarter;
            public readonly bool IsApex;

            public NodeLayoutSpec(string classId, float normX, float normY, float nodeScale, bool isStarter = false, bool isApex = false)
            {
                ClassId = classId;
                NormX = normX;
                NormY = normY;
                NodeScale = nodeScale;
                IsStarter = isStarter;
                IsApex = isApex;
            }
        }

        // Mapa estelar oficial dos 22 Arcanos (G1 na base -> G5/Suprema no ápice, 3 pilares)
        private static readonly NodeLayoutSpec[] LayoutSpecs =
        {
            // ── PILAR I: ORDEM (Ouro Solar — esquerda, 8 Arcanos) ──
            new NodeLayoutSpec("sucateiro",          0.178f, 0.828f, 1.22f, isStarter: true),
            new NodeLayoutSpec("vanguarda",          0.062f, 0.640f, 1.00f),
            new NodeLayoutSpec("cibermonge",         0.144f, 0.585f, 1.00f),
            new NodeLayoutSpec("emissario",          0.224f, 0.645f, 1.00f),
            new NodeLayoutSpec("luminar",            0.298f, 0.605f, 1.00f),
            new NodeLayoutSpec("ronin_cristal",      0.108f, 0.395f, 1.04f),
            new NodeLayoutSpec("lancador_orbital",   0.252f, 0.395f, 1.04f),
            new NodeLayoutSpec("nucleo_primordial",  0.178f, 0.188f, 1.22f, isApex: true),

            // ── PILAR II: EQUILÍBRIO (Ciano Astral — centro, 7 Arcanos) ──
            new NodeLayoutSpec("bio_alquimista",     0.500f, 0.828f, 1.22f, isStarter: true),
            new NodeLayoutSpec("psionico",           0.402f, 0.560f, 1.00f),
            new NodeLayoutSpec("sintetizador",       0.500f, 0.668f, 1.00f),
            new NodeLayoutSpec("terraformador",      0.598f, 0.560f, 1.00f),
            new NodeLayoutSpec("cronomante_estelar", 0.500f, 0.495f, 1.04f),
            new NodeLayoutSpec("oraculo_quantico",   0.500f, 0.338f, 1.08f),
            new NodeLayoutSpec("holografico",        0.500f, 0.180f, 1.22f, isApex: true),

            // ── PILAR III: CAOS (Carmesim Cósmico — direita, 7 Arcanos) ──
            new NodeLayoutSpec("atirador_fotons",    0.758f, 0.778f, 1.02f),
            new NodeLayoutSpec("saqueador",          0.886f, 0.778f, 1.02f),
            new NodeLayoutSpec("arcanista_plasma",   0.710f, 0.565f, 1.00f),
            new NodeLayoutSpec("tecela_neon",        0.822f, 0.600f, 1.00f),
            new NodeLayoutSpec("espectro_fase",      0.930f, 0.565f, 1.00f),
            new NodeLayoutSpec("invocador_cosmico",  0.822f, 0.382f, 1.08f),
            new NodeLayoutSpec("cavaleiro_vazio",    0.822f, 0.188f, 1.22f, isApex: true),
        };

        private static readonly Dictionary<string, NodeLayoutSpec> _specById = BuildSpecMap();

        private static Dictionary<string, NodeLayoutSpec> BuildSpecMap()
        {
            var map = new Dictionary<string, NodeLayoutSpec>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < LayoutSpecs.Length; i++)
                map[LayoutSpecs[i].ClassId] = LayoutSpecs[i];
            return map;
        }

        /// <summary>
        /// Constrói o grafo vivo da Constelação para o herói atual, avaliando cada um dos 22 nós
        /// e todas as 42 arestas reais de pré-requisitos definidas no catálogo oficial.
        /// </summary>
        public static ArcanaConstellationSnapshot BuildSnapshot(
            CombatUnitState unit,
            SideQuestProgressState sideQuests,
            int currentChapterIndex = 0,
            bool devOverride = false)
        {
            var snapshot = new ArcanaConstellationSnapshot();
            var profiles = ArcanaProfessionCatalog.AllProfiles;

            // 1. Cria e avalia todos os 22 nós
            for (int i = 0; i < profiles.Count; i++)
            {
                var prof = profiles[i];
                var def = AetherChroniclesCatalog.GetClass(prof.ClassId);
                if (def == null) continue;

                NodeLayoutSpec spec = _specById.TryGetValue(prof.ClassId, out var found)
                    ? found
                    : new NodeLayoutSpec(prof.ClassId, 0.5f, 0.5f, 1f);

                var eval = ArcanaProfessionCatalog.EvaluateUnlock(prof.ClassId, sideQuests, unit, currentChapterIndex, devOverride);
                bool isActive = unit != null && string.Equals(unit.ArcanaClassId, prof.ClassId, StringComparison.OrdinalIgnoreCase);
                int curMastery = ArcanaProfessionCatalog.GetUnitClassLevel(unit, prof.ClassId, def, sideQuests);

                var node = new ArcanaConstellationNode
                {
                    ClassId = prof.ClassId,
                    DisplayName = def.Name,
                    ArcanaNumber = def.ArcanaNumber,
                    Group = prof.Group,
                    UnlockTier = prof.UnlockTier,
                    NormX = spec.NormX,
                    NormY = spec.NormY,
                    NodeScale = spec.NodeScale,
                    IsStarter = spec.IsStarter,
                    IsApex = spec.IsApex,
                    IsUnlocked = eval != null && eval.IsUnlocked,
                    IsActive = isActive,
                    Readiness = eval != null ? eval.Readiness : ArcanaUnlockReadiness.Locked,
                    CurrentMasteryLevel = curMastery,
                    UnlockEvaluation = eval
                };

                if (node.IsUnlocked)
                    snapshot.UnlockedCount++;

                snapshot.AddNode(node);
            }

            // 2. Constrói todas as arestas reais de pré-requisitos (exact match com AetherChroniclesCatalog!)
            for (int i = 0; i < snapshot.Nodes.Count; i++)
            {
                var targetNode = snapshot.Nodes[i];
                var targetDef = AetherChroniclesCatalog.GetClass(targetNode.ClassId);
                if (targetDef == null || targetDef.Prerequisites == null || targetDef.Prerequisites.Count == 0)
                {
                    targetNode.TotalPrereqCount = 0;
                    targetNode.SatisfiedPrereqCount = 0;
                    targetNode.AllPrereqsSatisfied = true;
                    continue;
                }

                int totalPrereqs = 0;
                int satisfiedPrereqs = 0;
                bool targetUnlockedReal = targetNode.IsUnlocked;

                for (int r = 0; r < targetDef.Prerequisites.Count; r++)
                {
                    var req = targetDef.Prerequisites[r];
                    var fromNode = snapshot.GetNode(req.ClassId);
                    var fromDef = AetherChroniclesCatalog.GetClass(req.ClassId);
                    if (fromNode == null || fromDef == null) continue;

                    totalPrereqs++;
                    int curLv = ArcanaProfessionCatalog.GetUnitClassLevel(unit, req.ClassId, fromDef, sideQuests);
                    bool satisfied = targetUnlockedReal || curLv >= req.RequiredLevel;
                    if (satisfied)
                    {
                        satisfiedPrereqs++;
                        snapshot.SatisfiedEdgeCount++;
                    }

                    snapshot.Edges.Add(new ArcanaConstellationEdge
                    {
                        FromClassId = fromNode.ClassId,
                        ToClassId = targetNode.ClassId,
                        RequiredLevel = req.RequiredLevel,
                        CurrentLevel = curLv,
                        FromGroup = fromNode.Group,
                        ToGroup = targetNode.Group,
                        IsCrossPillar = fromNode.Group != targetNode.Group,
                        IsSatisfied = satisfied,
                        IsTargetUnlocked = targetNode.IsUnlocked,
                        IsTargetActive = targetNode.IsActive
                    });
                }

                targetNode.TotalPrereqCount = totalPrereqs;
                targetNode.SatisfiedPrereqCount = satisfiedPrereqs;
                targetNode.AllPrereqsSatisfied = totalPrereqs == 0 || satisfiedPrereqs >= totalPrereqs;
            }

            return snapshot;
        }

        /// <summary>
        /// Calcula um ponto de controle quadrático de Bézier (x, y) elegante em coordenadas de tela
        /// para uma aresta da Constelação, curvando suavemente arestas longas ou entre pilares
        /// para evitar sobreposição com outros medalhões.
        /// </summary>
        public static void ComputeBezierControlPoint(
            float x0, float y0,
            float x1, float y1,
            bool isCrossPillar,
            int edgeOrdinal,
            out float cx, out float cy)
        {
            float mx = (x0 + x1) * 0.5f;
            float my = (y0 + y1) * 0.5f;
            float dx = x1 - x0;
            float dy = y1 - y0;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1f)
            {
                cx = mx;
                cy = my;
                return;
            }

            // Vetor perpendicular normalizado
            float nx = -dy / len;
            float ny = dx / len;

            // Arestas entre pilares recebem arco celestial elegante; arestas locais intra-pilar ficam mais diretas
            float curvature;
            if (isCrossPillar)
            {
                // Direciona o arco suavemente para cima (ou alterna por índice para separar feixes paralelos)
                float sign = ny < 0f ? 1f : -1f;
                if (Math.Abs(ny) < 0.25f)
                    sign = (edgeOrdinal % 2 == 0) ? 1f : -1f;
                float bandJitter = 0.85f + (edgeOrdinal % 3) * 0.14f;
                curvature = Math.Min(92f, len * 0.17f) * sign * bandJitter;
            }
            else
            {
                // Arestas verticais longas dentro do mesmo pilar curvam levemente para fora da espinha central
                float sign = (edgeOrdinal % 2 == 0) ? 1f : -1f;
                float factor = len > 240f ? 0.12f : 0.055f;
                curvature = Math.Min(48f, len * factor) * sign;
            }

            cx = mx + nx * curvature;
            cy = my + ny * curvature;
        }

        /// <summary>Avalia um ponto (x, y) em uma curva quadrática de Bézier para t em [0..1].</summary>
        public static void EvalQuadraticBezier(
            float x0, float y0,
            float cx, float cy,
            float x1, float y1,
            float t,
            out float px, out float py)
        {
            float u = 1f - t;
            px = u * u * x0 + 2f * u * t * cx + t * t * x1;
            py = u * u * y0 + 2f * u * t * cy + t * t * y1;
        }
    }
}
