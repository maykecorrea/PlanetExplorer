using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>Como a peça colide no mapa (o colisor é criado na apresentação, nunca vem do prefab).</summary>
    public enum VmPieceCollider { None = 0, Trunk = 1, Box = 2, WalkableMesh = 3, RaisedDeck = 4, RootRamp = 5, WalkableArch = 6 }

    /// <summary>Em qual camada temporal do Templo a peça existe (Ambas = sempre).</summary>
    public enum VmTimeLayerMask { Ambas = 0, Passado = 1, Presente = 2 }

    /// <summary>Peça 3D do Mayke (pasta "ASSET" do Drive de 06/12/2026), já otimizada (LOD0/LOD1) em Resources/Models/VaelMora/Map.</summary>
    public sealed class VmMapPiece
    {
        public string Id;          // nome do prefab (Resources/Models/VaelMora/Map/<Id>)
        public string SourcePt;    // de onde veio na pasta do Mayke
        public VmPieceCollider Collider;
        public float TrunkRadius;  // só Trunk (m, antes da escala)
    }

    public struct VmPlacement
    {
        public string Piece;
        public string Chunk;
        public VmVec2 Pos;
        /// <summary>Altura: se <see cref="AbsoluteY"/> é falso, é deslocamento a partir do chão (raycast).</summary>
        public float Y;
        public bool AbsoluteY;
        public float Yaw, Pitch, Roll;
        public float ScaleX, ScaleY, ScaleZ;
        public VmPieceCollider Collider;
        public VmTimeLayerMask Layer;
    }

    public sealed class VmMapAnchor
    {
        public string Id;
        public VmVec2 Pos;
        public float Y;
        public float Yaw;
        public string TargetPt;
    }

    public sealed class VmMapChunk
    {
        public string Id;
        public VmVec2 Center;
        public float Radius;
    }

    /// <summary>
    /// Plano de set dressing da fase 3 (Vael-Mora) com os modelos do Mayke, por cima do layout canônico
    /// (<see cref="VaelMoraLayout"/>, mundo aberto 1000×1000 m com 10 habitats). Determinístico (semente fixa), C# puro e testável.
    /// A apresentação (VaelMoraMapDresser) instancia por chunks com orçamento por quadro e liga/desliga por distância.
    /// </summary>
    public static class VaelMoraMapPlan
    {
        public const string ResourceDir = "Models/VaelMora/Map/";
        public const float StreamInRadius = 260f;
        public const float StreamOutRadius = 310f;
        /// <summary>Folga mínima entre uma peça sólida e a linha dourada (caminho principal) de cada território.</summary>
        public const float PathClearance = 4.5f;

        public static readonly VmMapPiece[] Pieces =
        {
            P("vm_glass_tree_a", "ARVORE CRYSTAL 2", VmPieceCollider.Trunk, 0.55f),
            P("vm_glass_tree_b", "arvore crystal", VmPieceCollider.Trunk, 0.5f),
            P("vm_root_walkway", "PONTEVERDE", VmPieceCollider.RaisedDeck),
            P("vm_root_arch_bridge", "ponte verde", VmPieceCollider.WalkableArch),
            P("vm_marble_bridge", "PONTE", VmPieceCollider.WalkableMesh),
            P("vm_broken_bridge", "ponte quebrada", VmPieceCollider.None),
            P("vm_green_stairs", "ESCADAVERDE", VmPieceCollider.RootRamp),
            P("vm_ruined_building", "CONSTRUÇÕES DESTRUIDAS", VmPieceCollider.Box),
            P("vm_slime_castle", "casteloslime", VmPieceCollider.None),
            P("vm_temple_arch", "contrução.glb", VmPieceCollider.None),
            P("vm_prism_pedestal", "Pedestal de Prisma Secundário.glb", VmPieceCollider.Box),
            P("vm_scanner_outpost", "Posto Avançado de Escaneamento (Scanner Outpost).glb", VmPieceCollider.Box),
            P("vm_crystal_mineral", "crystal mineral.glb", VmPieceCollider.Box),
            P("vm_drone_robo", "ROBO", VmPieceCollider.None),
            P("vm_debris_01", "destroços do templo/1", VmPieceCollider.Box),
            P("vm_debris_02", "destroços do templo/2", VmPieceCollider.Box),
            P("vm_debris_03", "destroços do templo/3", VmPieceCollider.Box),
            P("vm_debris_04", "destroços do templo/4", VmPieceCollider.Box),
            P("vm_debris_05", "destroços do templo/5", VmPieceCollider.Box),
            P("vm_debris_06", "destroços do templo/6", VmPieceCollider.Box),
            P("vm_debris_07", "destroços do templo/7", VmPieceCollider.Box),
            P("vm_debris_08", "destroços do templo/8", VmPieceCollider.Box),
            P("vm_debris_09", "destroços do templo/9", VmPieceCollider.Box),
            P("vm_debris_10", "destroços do templo/10", VmPieceCollider.Box),
            P("vm_debris_11", "destroços do templo/11", VmPieceCollider.Box),
            P("vm_debris_12", "destroços do templo/12", VmPieceCollider.Box),
            P("vm_debris_13", "destroços do templo/13", VmPieceCollider.Box),
            P("vm_debris_14", "destroços do templo/14", VmPieceCollider.Box),
            P("vm_debris_15", "destroços do templo/15", VmPieceCollider.Box),
            P("vm_debris_16", "destroços do templo/16", VmPieceCollider.Box),
            P("vm_debris_17", "destroços do templo/17", VmPieceCollider.Box),
            // Covil da Serpente — peças oficiais (TOCA DA SERPENTE)
            // Nota de inspeção 3D: vm_serpent_altar.fbx é a parede de canto 90° com cabeça de serpente rugindo,
            // e vm_serpent_wall_corner.fbx é o altar circular escalonado com duas serpentes enroladas!
            P("vm_serpent_altar", "TOCA DA SERPENTE/PAREDE DE CANTO 90° SERPENTE", VmPieceCollider.Box),
            P("vm_serpent_ribs", "TOCA DA SERPENTE/COSTELAS DE SERPENTE", VmPieceCollider.Box),
            P("vm_serpent_skull", "TOCA DA SERPENTE/CRANIO SERPENTE", VmPieceCollider.Box),
            P("vm_serpent_wall_arch", "TOCA DA SERPENTE/PAREDE COM FURO NO MEIO", VmPieceCollider.Box),
            P("vm_serpent_wall_straight", "TOCA DA SERPENTE/PAREDE SERPENTE", VmPieceCollider.Box),
            P("vm_serpent_wall_corner", "TOCA DA SERPENTE/ALTAR CIRCULAR SERPENTE", VmPieceCollider.None),
            P("vm_serpent_pillar", "TOCA DA SERPENTE/PILAR SERPENTE", VmPieceCollider.Box),
            P("vm_serpent_wall_tall", "TOCA DA SERPENTE/parede fina grande", VmPieceCollider.Box),
            P("vm_serpent_wall_broken", "TOCA DA SERPENTE/parede", VmPieceCollider.Box),
            // Portão de Luz — 3 encaixes de chave (fechaduras)
            P("vm_gate_lock_tree", "fechaduras/ARVORE", VmPieceCollider.None),
            P("vm_gate_lock_serpent", "fechaduras/serpente", VmPieceCollider.None),
            P("vm_gate_lock_glob", "fechaduras/GLOB", VmPieceCollider.None),
        };

        /// <summary>Slots do registro (<see cref="VaelMoraAssetSlots"/>) que passam a apontar para arte do Mayke (prefab com o nome do slot).</summary>
        public static readonly Dictionary<string, string> SlotArt = new Dictionary<string, string>
        {
            { "arvore_vidro_a", "vm_glass_tree_a" }, { "arvore_vidro_b", "vm_glass_tree_b" },
            { "scanner_outpost", "vm_scanner_outpost" }, { "cristal_ciano_nodulo", "vm_crystal_mineral" },
            { "pilar_anu_quebrado", "vm_debris_08" }, { "bloco_caido_cobertura", "vm_debris_03" },
            { "pedestal_prisma_secundario", "vm_prism_pedestal" }, { "templo_pedestal_prisma", "vm_prism_pedestal" },
            { "drone_engolido_pelo_vidro", "vm_drone_robo" }, { "portao_de_luz_arco", "vm_temple_arch" },
        };

        private static readonly string[] Debris =
        {
            "vm_debris_01", "vm_debris_02", "vm_debris_03", "vm_debris_04", "vm_debris_06", "vm_debris_07",
            "vm_debris_09", "vm_debris_10", "vm_debris_11", "vm_debris_12", "vm_debris_13", "vm_debris_14",
            "vm_debris_15", "vm_debris_16", "vm_debris_17"
        };

        public static VmMapPiece GetPiece(string id)
        {
            foreach (var p in Pieces) if (p.Id == id) return p;
            return null;
        }

        // 12 chunks alinhados com os centros reais de VaelMoraLayout (1000x1000 m): 9 centrais + 3 habitats costeiros externos
        public static readonly VmMapChunk[] Chunks =
        {
            C("margem",          500f, 124f, 165f),
            C("bosque",          316f, 504f, 125f),
            C("clareira_acesso", 200f, 516f,  45f),
            C("clareira",        110f, 524f,  95f),
            C("ruinas",          704f, 504f, 170f),
            C("templo",          500f, 864f,  95f),
            C("covil",           856f, 796f, 185f),
            C("abismo",          810f, 200f, 120f),
            C("portao",          500f, 500f, 145f),
            C("atol",            165f, 165f, 150f),
            C("fiorde",          165f, 845f, 155f),
            C("delta",           890f,  95f, 115f),
        };

        /// <summary>Entradas/âncoras para as áreas de boss no mundo 1000×1000 m (ver MAP_NOTES.md).</summary>
        public static readonly VmMapAnchor[] Anchors =
        {
            A("Entrance_ClareiraArvore", 142f, 522f, 0f, 270f, "Clareira Ancestral (Árvore) — arena em VaelMoraLayout.GiantTreeArena (110,524), feat/phase3-tree-boss"),
            A("Entrance_CovilSerpente",  818f, 718f, 0f,  29f, "Covil da Serpente — altar VaelMoraLayout.SerpentAltar (840,760), feat/phase3-tree-boss"),
            A("Entrance_AbismoGlob",     756f, 252f, 0f, 135f, "Mergulho do Abismo (AbyssDivePoint) → Labirinto 2D → câmara/arena 2D do Glob, feat/phase3-tree-boss"),
            A("Entrance_TemploPendulo",  500f, 828f, 0f,   0f, "Pórtico do Templo do Pêndulo (TemplePortico)"),
            A("Entrance_ArenaVael",      500f, 508f, 0.3f, 0f, "Portão de Luz (3 chaves) → salão circular de Vael (500,0,1280), vestíbulo ArenaCheckpointLocal (0,0,-45.8), feat/phase3-arena"),
            A("Hook_TunelSecreto_Ruinas", 778f, 594f, 0f, 340f, "Boca do túnel subterrâneo de flanco — lado Ruínas; lógica do túnel ainda não existe"),
            A("Hook_TunelSecreto_Templo", 576f, 892f, 0f, 250f, "Saída do túnel de flanco — lado leste do Templo"),
            A("Spawn_Margem",            500f, 116f, 0f,   0f, "Chegada (VaelMoraLayout.PlayerSpawn)"),
        };

        private static List<VmPlacement> _cache;

        public static IReadOnlyList<VmPlacement> Placements => _cache ?? (_cache = Build());

        public static List<VmPlacement> Build()
        {
            var L = new List<VmPlacement>(520);
            var rng = new Random(3003);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var center = VaelMoraLayout.Center; // (500, 500)

            // ---------------- Portão de Luz: 4 pontes de mármore (ponte PONTE do Mayke, convés arqueado caminhável)
            foreach (var id in new[] { "ponte_norte", "ponte_sul", "ponte_leste", "ponte_oeste" })
            {
                var r = VaelMoraLayout.GetRoute(id); var m = Mid(r.Shape.A, r.Shape.B);
                float len = r.Shape.Length + 2f * VaelMoraLayout.BridgeHalfWidth;
                Add(L, "vm_marble_bridge", "portao", m, -0.4f, true, YawOf(r.Shape.A, r.Shape.B), sx: 0.62f, sy: 0.85f, sz: len / 34f);
            }
            for (int i = 0; i < 4; i++) // colunas do mármore partidas nas diagonais da ilha central
            {
                double a = Math.PI / 4 + i * Math.PI / 2;
                Add(L, i % 2 == 0 ? "vm_debris_08" : "vm_debris_05", "portao",
                    new VmVec2(center.X + (float)Math.Cos(a) * 14.5f, center.Z + (float)Math.Sin(a) * 14.5f),
                    -0.15f, true, i * 90f + 20f, 1.15f);
            }

            // ---------------- 1 Margem dos Destroços (centrada em 500, 124 — cenário AAA de chegada)
            var margemCenter = new VmVec2(500f, 124f);
            VmVec2[] cry =
            {
                V(442,  82), V(448,  88), V(558,  96), V(566,  86), V(576,  60), V(426,  52),
                V(434,  58), V(542, 136), V(456, 122), V(586, 114), V(418,  80), V(598,  84),
                V(476,  78), V(524,  80), V(464,  98), V(538, 102), V(478, 134), V(524, 134)
            };
            for (int i = 0; i < cry.Length; i++)
                if (FreeGround(cry[i], 4.5f)) Add(L, "vm_crystal_mineral", "margem", cry[i], 0f, false, i * 53f, R(0.9f, 1.85f));

            VmVec2[] deb =
            {
                V(468, 108), V(480, 116), V(546,  70), V(558,  52), V(448,  70), V(528, 114),
                V(458,  42), V(582,  48), V(426, 102), V(574, 138), V(474,  64), V(526,  64),
                V(472,  92), V(528,  92), V(458,  76), V(544,  78), V(482, 152), V(518, 152),
                V(452, 118), V(548, 118)
            };
            for (int i = 0; i < deb.Length; i++)
                if (FreeGround(deb[i], 4.5f)) Add(L, Debris[i % Debris.Length], "margem", deb[i], -0.18f, false, i * 71f, R(1.15f, 1.95f), pitch: R(-7f, 7f), roll: R(-9f, 9f));

            // Ruínas monumentais e estruturas de posto antigo cercando a clareira de pouso (sempre livres da linha dourada e dentro do chunk margem)
            var mRuins = new (string piece, VmVec2 pos, float yaw, float scale)[]
            {
                ("vm_ruined_building", V(458,  98),  34f, 1.15f),
                ("vm_ruined_building", V(546, 100), 218f, 1.12f),
                ("vm_ruined_building", V(446, 138),  62f, 1.05f),
                ("vm_ruined_building", V(556, 138), 245f, 1.08f),
                ("vm_temple_arch",     V(500, 140),   0f, 0.88f),
                ("vm_temple_arch",     V(500, 196),   0f, 0.94f),
                ("vm_debris_05",       V(482, 100),  25f, 1.45f),
                ("vm_debris_08",       V(518, 100), 205f, 1.45f),
                ("vm_debris_05",       V(478,  52),  12f, 1.50f),
                ("vm_debris_08",       V(522,  52), 192f, 1.50f),
            };
            for (int i = 0; i < mRuins.Length; i++)
            {
                var r = mRuins[i];
                var pieceInfo = GetPiece(r.piece);
                bool solid = pieceInfo != null && (pieceInfo.Collider == VmPieceCollider.Box || pieceInfo.Collider == VmPieceCollider.Trunk);
                if (!solid || FreeGround(r.pos, 5.2f))
                    Add(L, r.piece, "margem", r.pos, -0.12f, false, r.yaw, r.scale);
            }

            VmVec2[] mtree =
            {
                V(414, 114), V(584, 142), V(442, 154), V(558, 158), V(406,  62),
                V(600,  58), V(438,  80), V(566,  78), V(456, 168), V(544, 172)
            };
            for (int i = 0; i < mtree.Length; i++)
                if (FreeGround(mtree[i], 5.5f)) Add(L, i % 2 == 0 ? "vm_glass_tree_b" : "vm_glass_tree_a", "margem", mtree[i], 0f, false, i * 67f, R(0.68f, 0.96f));

            // Colunas que guiam da Margem pelo corredor sul até o encontro com Aurelia e a Ponte Sul
            foreach (float z in new[] { 210f, 250f })
                for (int s = -1; s <= 1; s += 2)
                {
                    var cp = V(500f + s * 9.5f, z);
                    if (FreeGround(cp, 3.5f))
                        Add(L, z < 230f ? "vm_debris_05" : "vm_debris_08", "margem", cp, 0f, false, z + s * 30f, 1.35f);
                }
            foreach (float z in new[] { 382f, 408f })
                for (int s = -1; s <= 1; s += 2)
                {
                    var cp = V(500f + s * 9.5f, z);
                    if (FreeGround(cp, 3.5f))
                        Add(L, z < 395f ? "vm_debris_05" : "vm_debris_08", "portao", cp, 0f, false, z + s * 30f, 1.35f);
                }

            // Dressing rico adicional da Margem (RNG isolado para manter determinismo das demais zonas)
            {
                var mRng = new Random(4004);
                float MR(float a, float b) => a + (float)mRng.NextDouble() * (b - a);
                VmVec2[] keepClear =
                {
                    VaelMoraLayout.PlayerSpawn, VaelMoraLayout.LandingShip, VaelMoraLayout.RestPoint,
                    VaelMoraLayout.ScannerOutpost, VaelMoraLayout.AureliaEncounterSpot,
                    V(468, 166), // shrine_vm_margem
                    V(454, 108), V(548, 118), V(582,  82), V(426,  66), V(482, 138), V(524, 148)
                };
                float[] keepRadii = { 12f, 18f, 9f, 9f, 11f, 7f, 4.5f, 4.5f, 4.5f, 4.5f, 4.5f, 4.5f };
                var placedMargem = new List<VmVec2>(112);
                for (int i = 0; i < L.Count; i++) if (L[i].Chunk == "margem") placedMargem.Add(L[i].Pos);

                bool CanPlaceMargem(VmVec2 p, float groundMargin, float minGap)
                {
                    if (VmVec2.Distance(p, margemCenter) > 142f) return false;
                    if (!FreeGround(p, groundMargin)) return false;
                    for (int k = 0; k < keepClear.Length; k++)
                        if (VmVec2.Distance(p, keepClear[k]) < keepRadii[k]) return false;
                    for (int k = 0; k < placedMargem.Count; k++)
                        if (VmVec2.Distance(p, placedMargem[k]) < minGap) return false;
                    return true;
                }

                // 1) Estruturas em ruínas nos flancos da praça inicial
                (VmVec2 pos, float yaw, float sc)[] margemBuildings =
                {
                    (V(446, 174),  32f, 0.88f),
                    (V(554, 176), 218f, 0.90f),
                    (V(426,  92),  78f, 0.82f),
                    (V(576, 104), 286f, 0.84f),
                    (V(464, 218),  14f, 0.78f),
                    (V(538, 218), 192f, 0.78f),
                };
                foreach (var b in margemBuildings)
                {
                    if (!CanPlaceMargem(b.pos, 5.5f, 10f)) continue;
                    placedMargem.Add(b.pos);
                    Add(L, "vm_ruined_building", "margem", b.pos, -0.25f, false, b.yaw, b.sc);
                }

                // 2) Arcos monumentais de pedra (Collider=None — emolduram a avenida central sem travar passagem)
                (VmVec2 pos, float yaw, float sc)[] margemArches =
                {
                    (V(500, 158),   0f, 1.05f),
                    (V(500, 226),   0f, 1.15f),
                    (V(468, 134),  35f, 0.88f),
                    (V(532, 136), 145f, 0.88f),
                };
                foreach (var ar in margemArches)
                {
                    if (VmVec2.Distance(ar.pos, margemCenter) <= 145f && !VaelMoraLayout.IsAcidWater(ar.pos))
                        Add(L, "vm_temple_arch", "margem", ar.pos, 0f, false, ar.yaw, ar.sc);
                }

                // 3) Paredes quebradas e colunas emoldurando a alameda da Margem
                (VmVec2 pos, float yaw, bool wall, float sc)[] margemWalls =
                {
                    (V(482, 152),  86f, true, 1.25f), (V(482, 174),  94f, true, 1.30f),
                    (V(518, 152),  92f, true, 1.25f), (V(518, 176),  84f, true, 1.30f),
                    (V(480, 206),  78f, true, 1.22f), (V(520, 206), 102f, true, 1.22f),
                    (V(454, 128),  25f, true, 1.20f), (V(464, 146),  52f, true, 1.15f),
                    (V(546, 128), 155f, true, 1.20f), (V(536, 148), 128f, true, 1.15f),
                    (V(456,  94),  12f, true, 1.18f), (V(544,  92), 168f, true, 1.18f),
                    (V(440, 192),  64f, true, 1.28f), (V(560, 192), 116f, true, 1.28f),
                    (V(488, 130),  15f, false, 1.25f), (V(512, 130), 195f, false, 1.25f),
                    (V(488, 166),  40f, false, 1.30f), (V(512, 166), 220f, false, 1.30f),
                    (V(478, 190),  75f, false, 1.18f), (V(522, 190), 255f, false, 1.18f),
                };
                for (int i = 0; i < margemWalls.Length; i++)
                {
                    var mw = margemWalls[i];
                    if (!CanPlaceMargem(mw.pos, 4.2f, 5.2f)) continue;
                    placedMargem.Add(mw.pos);
                    string piece = mw.wall
                        ? (i % 2 == 0 ? "vm_debris_06" : "vm_debris_07")
                        : (i % 2 == 0 ? "vm_debris_05" : "vm_debris_08");
                    Add(L, piece, "margem", mw.pos, -0.18f, false, mw.yaw, mw.sc);
                }

                // 4) Árvores adicionais espalhadas por toda a Margem (380..620, 38..248)
                int treesAdded = 0;
                for (int tries = 0; tries < 600 && treesAdded < 40; tries++)
                {
                    float x = MR(380f, 620f);
                    float z = MR(38f, 248f);
                    var p = new VmVec2(x, z);
                    if (!CanPlaceMargem(p, 4.5f, 8.2f)) continue;
                    placedMargem.Add(p);
                    treesAdded++;
                    Add(L, mRng.NextDouble() < 0.52 ? "vm_glass_tree_a" : "vm_glass_tree_b", "margem", p, 0f, false, MR(0f, 360f), MR(0.75f, 1.24f));
                }

                // 5) Pedras, rochas quebradas e aglomerados de cristais
                string[] safeRocks = { "vm_debris_01", "vm_debris_02", "vm_debris_03", "vm_debris_04", "vm_debris_10", "vm_debris_15", "vm_debris_17" };
                int rocksAdded = 0;
                for (int tries = 0; tries < 480 && rocksAdded < 34; tries++)
                {
                    float x = MR(385f, 615f);
                    float z = MR(40f, 244f);
                    var p = new VmVec2(x, z);
                    if (!CanPlaceMargem(p, 3.8f, 5.0f)) continue;
                    placedMargem.Add(p);
                    rocksAdded++;
                    bool isCrystal = rocksAdded % 4 == 0;
                    string piece = isCrystal ? "vm_crystal_mineral" : safeRocks[rocksAdded % safeRocks.Length];
                    Add(L, piece, "margem", p, isCrystal ? 0f : -0.22f, false, MR(0f, 360f), MR(0.95f, 1.75f),
                        pitch: isCrystal ? 0f : MR(-10f, 10f), roll: isCrystal ? 0f : MR(-12f, 12f));
                }
            }

            // ---------------- 2 Bosque de Vidro (centrado em 316, 504 + trilha elevada de raízes em Z≈508)
            var z2 = VaelMoraLayout.GetZone(VaelMoraZone.BosqueDeVidro);
            var trees = new List<VmVec2>();
            for (int tries = 0; tries < 1000 && trees.Count < 60; tries++)
            {
                double a = rng.NextDouble() * Math.PI * 2;
                float rr = (float)Math.Sqrt(rng.NextDouble()) * (z2.Radius + 18f);
                var p = new VmVec2(z2.Center.X + (float)Math.Cos(a) * rr, z2.Center.Z + (float)Math.Sin(a) * rr);
                if (!FreeGround(p, 3.8f) || NearRoute("flanco_raizes_bosque", p, 5.5f)) continue;
                if (Math.Abs(p.Z - RootTrailCorridorZ) < 6.5f && p.X > 240f && p.X < 395f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.GlassForestSwallowedDrone) < 8.5f) continue;
                if (VmVec2.Distance(p, V(282f, 548f)) < 7.5f) continue; // shrine_vm_bosque
                bool close = false;
                foreach (var q in trees) if (VmVec2.Distance(p, q) < 8.0f) { close = true; break; }
                if (close) continue;
                trees.Add(p);
                Add(L, rng.NextDouble() < 0.55 ? "vm_glass_tree_a" : "vm_glass_tree_b", "bosque", p, 0f, false, R(0f, 360f), R(0.78f, 1.32f));
            }
            // Trilha Elevada de Raízes: dois tabuleiros (sul/norte) com vão no corredor z=508; rampas de raízes (ESCADAVERDE)
            // descem do tabuleiro ao chão nas duas pontas externas e nas duas bordas do vão.
            var trail = VaelMoraLayout.GetRoute("flanco_raizes_bosque").Shape;
            float tLen = trail.Length, tCross = RootTrailCrossingS();
            var tDir = new VmVec2((trail.B.X - trail.A.X) / tLen, (trail.B.Z - trail.A.Z) / tLen);
            var tSpans = new[] { (0f, tCross - RootTrailGapHalf), (tCross + RootTrailGapHalf, tLen) };
            foreach (var (ts0, ts1) in tSpans)
            {
                int tSeg = (int)Math.Ceiling((ts1 - ts0) / 13.2f);
                for (int i = 0; i < tSeg; i++)
                {
                    float ts = ts0 + (i + 0.5f) * (ts1 - ts0) / tSeg;
                    Add(L, "vm_root_walkway", "bosque", trail.A + tDir * ts, RootDeckY, false, YawOf(trail.A, trail.B), sx: 1f, sy: 1f, sz: (ts1 - ts0) / tSeg / 14f * 1.04f);
                }
                // rampa: ponta alta (local +Z, virada para o tabuleiro) encosta na borda dele, ponta baixa (local -Z) no chão, para fora
                AddRamp(L, trail.A + tDir * ts0, tDir * -1f);
                AddRamp(L, trail.A + tDir * ts1, tDir);
            }
            Add(L, "vm_glass_tree_a", "bosque", VaelMoraLayout.GlassForestSwallowedDrone, 0f, false, 40f, 1.1f);
            for (int i = 0; i < 12; i++)
            {
                var p = new VmVec2(R(242f, 388f), R(420f, 588f));
                if (!FreeGround(p, 3.2f) || NearRoute("flanco_raizes_bosque", p, 4.5f)) continue;
                Add(L, "vm_crystal_mineral", "bosque", p, 0f, false, R(0f, 360f), R(0.65f, 1.35f));
            }

            // ---------------- Clareira: ponte colossal de raízes sobre a ravina x=200 (ponte verde do Mayke)
            var rb = VaelMoraLayout.GetRoute("ponte_raizes_clareira").Shape;
            Add(L, "vm_root_arch_bridge", "clareira_acesso", Mid(rb.A, rb.B), -0.6f, true, YawOf(rb.A, rb.B), sx: 0.72f, sy: 0.55f, sz: 1f);

            // ---------------- 3 Ruínas Afundadas (centradas em 704, 504)
            var ruinsCenter = new VmVec2(704f, 504f);
            var covilCenter = new VmVec2(856f, 796f);
            var rBld = new (VmVec2 pos, float yaw, float sc)[]
            {
                (V(662, 558), 200f, 1.08f),
                (V(764, 444),  20f, 0.94f),
                (V(756, 556), 120f, 0.80f),
            };
            foreach (var b in rBld)
                if (FreeGround(b.pos, 5.2f)) Add(L, "vm_ruined_building", "ruinas", b.pos, 0f, false, b.yaw, b.sc);
            Add(L, "vm_temple_arch", "ruinas", VaelMoraLayout.RuinsHouseCheckpoint, 0f, false, 90f, 1.15f);
            Add(L, "vm_broken_bridge", "ruinas", V(636, 588), -2.4f, true, 135f, sx: 0.55f, sy: 0.8f, sz: 1f);
            var ped = VaelMoraLayout.RuinsPrismPedestal;
            for (int i = 0; i < 4; i++)
            {
                double a = Math.PI / 4 + i * Math.PI / 2;
                var colPos = new VmVec2(ped.X + (float)Math.Cos(a) * 10.5f, ped.Z + (float)Math.Sin(a) * 10.5f);
                if (FreeGround(colPos, 3.5f))
                    Add(L, i == 2 ? "vm_debris_08" : "vm_debris_05", "ruinas", colPos, 0f, false, i * 90f, 1.25f);
            }
            VmVec2[] rdeb =
            {
                V(672, 446), V(718, 504), V(688, 566), V(738, 470), V(646, 534), V(752, 496),
                V(664, 488), V(700, 428), V(778, 486), V(704, 554), V(682, 524), V(650, 464)
            };
            for (int i = 0; i < rdeb.Length; i++)
                if (FreeGround(rdeb[i], 3.8f) && VmVec2.Distance(rdeb[i], V(724f, 532f)) > 6f)
                    Add(L, Debris[(i * 2 + 1) % Debris.Length], "ruinas", rdeb[i], -0.25f, false, i * 47f, R(1.2f, 2.1f), pitch: R(-12f, 12f), roll: R(-14f, 14f));
            for (int i = 0; i < 6; i++)
            {
                var cp = V(644f + i * 26f, 428f + (i % 2) * 144f);
                if (FreeGround(cp, 3.0f)) Add(L, "vm_crystal_mineral", "ruinas", cp, 0f, false, i * 70f, R(0.75f, 1.25f));
            }
            if (FreeGround(V(788, 514), 4.0f)) Add(L, "vm_glass_tree_b", "ruinas", V(788, 514), 0f, false, 30f, 0.85f);
            if (FreeGround(V(678, 584), 4.0f)) Add(L, "vm_glass_tree_a", "ruinas", V(678, 584), 0f, false, 210f, 0.78f);

            // ---------------- Clareira Ancestral (centrada em 110, 524): anel de árvores de vidro + cristais na borda
            // O centro (r < 26: árvore-chefe, canais ácidos, platôs) fica 100% desobstruído, com a entrada leste livre.
            var cl = VaelMoraLayout.GiantTreeArena;
            for (int i = 0; i < 24; i++)
            {
                float ang = i * 360f / 24f + R(-5f, 5f);
                if (Math.Abs(DeltaAngle(ang, 0f)) < 26f) continue; // chegada pela ponte de raízes
                float rr = R(34f, 46f); double a = ang * Math.PI / 180.0;
                var p = new VmVec2(cl.X + (float)Math.Cos(a) * rr, cl.Z + (float)Math.Sin(a) * rr);
                if (!FreeGround(p, 3.5f)) continue;
                Add(L, i % 3 == 0 ? "vm_glass_tree_b" : "vm_glass_tree_a", "clareira", p, 0f, false, R(0f, 360f), R(0.95f, 1.35f));
            }
            for (int i = 0; i < 16; i++)
            {
                float ang = i * 360f / 16f + 12f;
                if (Math.Abs(DeltaAngle(ang, 0f)) < 16f) continue;
                double a = ang * Math.PI / 180.0; float rr = R(27.5f, 31f);
                var p = new VmVec2(cl.X + (float)Math.Cos(a) * rr, cl.Z + (float)Math.Sin(a) * rr);
                if (!FreeGround(p, 1.8f)) continue;
                Add(L, "vm_crystal_mineral", "clareira", p, 0f, false, R(0f, 360f), R(1.1f, 1.9f), pitch: R(-10f, 10f), roll: R(-10f, 10f));
            }

            // ---------------- 4 Templo do Pêndulo (centrado em 500, 864): pórticos de mármore por fora das paredes octogonais
            var c = VaelMoraLayout.TempleHallCenter; float hr = VaelMoraLayout.TempleHallRadius;
            float wallSide = 2f * hr * (float)Math.Tan(Math.PI / 8);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4 + Math.PI / 8; float ang = (float)(a * 180.0 / Math.PI);
                bool south = Math.Abs(DeltaAngle(ang, 270f)) < 25f, east = Math.Abs(DeltaAngle(ang, 0f)) < 25f;
                var dir = new VmVec2((float)Math.Cos(a), (float)Math.Sin(a)); var tan = new VmVec2(-dir.Z, dir.X);
                float yaw = (float)(Math.Atan2(dir.X, dir.Z) * 180.0 / Math.PI);
                var wall = c + dir * (hr + 1.6f);
                if (south || east)
                {
                    Add(L, "vm_temple_arch", "templo", wall, 0f, false, yaw, sx: 0.98f, sy: 1.2f, sz: 0.55f);
                    for (int s2 = -1; s2 <= 1; s2 += 2) Add(L, "vm_temple_arch", "templo", wall + tan * (s2 * wallSide * 0.36f), 0f, false, yaw, sx: 0.76f, sy: 1.2f, sz: 0.55f);
                }
                else for (int s2 = -1; s2 <= 1; s2 += 2) Add(L, "vm_temple_arch", "templo", wall + tan * (s2 * wallSide * 0.25f), 0f, false, yaw, sx: 1.3f, sy: 1.2f, sz: 0.55f);
                double av = i * Math.PI / 4;
                var vtx = new VmVec2(c.X + (float)Math.Cos(av) * (hr / (float)Math.Cos(Math.PI / 8) + 1.2f), c.Z + (float)Math.Sin(av) * (hr / (float)Math.Cos(Math.PI / 8) + 1.2f));
                Add(L, "vm_debris_08", "templo", vtx, 0f, false, i * 45f, sx: 2.4f, sy: 3.4f, sz: 2.4f);
            }
            for (int i = 0; i < 10; i++) // escombros do teto só no Presente
            {
                double a = R(0f, (float)(Math.PI * 2)); float rr = R(22f, 31f);
                var p = new VmVec2(c.X + (float)Math.Cos(a) * rr, c.Z + (float)Math.Sin(a) * rr);
                if (Math.Abs(p.X - c.X) < 5f && p.Z < c.Z) continue;
                AddL(L, Debris[i % Debris.Length], "templo", p, 0f, false, R(0f, 360f), R(1f, 1.6f), VmTimeLayerMask.Presente, R(-15f, 15f), R(-20f, 20f));
            }
            for (int i = 0; i < 8; i++) // colunas inteiras no Passado / tocos no Presente
            {
                double a = i * Math.PI / 4; var p = new VmVec2(c.X + (float)Math.Cos(a) * 30.5f, c.Z + (float)Math.Sin(a) * 30.5f);
                if (Math.Abs(DeltaAngle((float)(a * 180 / Math.PI), 270f)) < 10f) continue;
                AddL(L, "vm_debris_05", "templo", p, 0f, false, i * 45f, 1.6f, VmTimeLayerMask.Passado);
                AddL(L, "vm_debris_08", "templo", p, 0f, false, i * 45f, 1.1f, VmTimeLayerMask.Presente);
            }

            // ---------------- Covil: caminho silencioso exterior (Passagem Partida Ruínas -> Covil)
            var pass = VaelMoraLayout.GetRoute("passagem_ruinas_covil").Shape;
            for (int i = 0; i < 8; i++)
            {
                float t = 0.08f + i * 0.12f; var p = Lerp(pass.A, pass.B, t);
                var n = Normal(pass.A, pass.B); float side = i % 2 == 0 ? 1f : -1f;
                var pA = p + n * (side * (pass.HalfWidth + 4.0f));
                var pB = p + n * (-side * (pass.HalfWidth + 5.5f));
                string chA = VmVec2.Distance(pA, ruinsCenter) < VmVec2.Distance(pA, covilCenter) ? "ruinas" : "covil";
                string chB = VmVec2.Distance(pB, ruinsCenter) < VmVec2.Distance(pB, covilCenter) ? "ruinas" : "covil";
                if (!VaelMoraLayout.IsInsideSerpentSanctuary(pA, 2f) && FreeGround(pA, 2.5f))
                    Add(L, i % 3 == 0 ? "vm_debris_05" : "vm_debris_08", chA, pA, 0f, false, i * 60f, R(1.1f, 1.5f));
                if (!VaelMoraLayout.IsInsideSerpentSanctuary(pB, 2f) && FreeGround(pB, 2.5f))
                    Add(L, Debris[(i + 3) % Debris.Length], chB, pB, -0.3f, false, i * 33f, R(1f, 1.6f), pitch: R(-10f, 10f), roll: R(-15f, 15f));
            }
            for (int i = 0; i < 18; i++) // lajes partidas da Passagem Partida até a soleira do Portal Sul da Caverna
            {
                float t = (i + 0.5f) / 18f; var n = Normal(pass.A, pass.B);
                for (int k = -1; k <= 1; k += 2)
                {
                    if ((i * 7 + k * 3) % 9 == 0) continue;
                    var p = Lerp(pass.A, pass.B, t) + n * (k * 2.2f + R(-0.4f, 0.4f));
                    if (VaelMoraLayout.IsInsideSerpentSanctuary(p, -2f)) continue;
                    string chSlab = VmVec2.Distance(p, ruinsCenter) < VmVec2.Distance(p, covilCenter) ? "ruinas" : "covil";
                    Add(L, i % 3 == 0 ? "vm_debris_01" : "vm_debris_02", chSlab, p, 0.08f, false, YawOf(pass.A, pass.B) + R(-7f, 7f), sx: 2.0f, sy: 3.2f, sz: 0.42f, pitch: -90f, roll: R(-3f, 3f));
                    var v = L[L.Count - 1]; v.Collider = VmPieceCollider.None; L[L.Count - 1] = v;
                }
            }

            // ---------------- Covil da Serpente — Grande Caverna Subterrânea Colossal (relativa a SerpentAltar 840,760)
            var al = VaelMoraLayout.SerpentAltar;
            float baseYaw = YawOf(al, VaelMoraLayout.SerpentBodyBase);
            VmVec2 SL(float lx, float lz) => VaelMoraLayout.SerpentLocalToWorld(lx, lz);

            // 1) ALTAR CENTRAL REAL
            Add(L, "vm_serpent_wall_corner", "covil", SL(0f, 0f), 1.35f, false, baseYaw + 180f, 1.05f);

            // 2) 4 BASTIÕES DE CANTO 90° MONUMENTAIS
            Add(L, "vm_serpent_altar", "covil", SL(-56f, -74f), -0.10f, false, baseYaw + 180f, sx: 3.4f, sy: 4.9f, sz: 3.4f);
            Add(L, "vm_serpent_altar", "covil", SL( 56f, -74f), -0.10f, false, baseYaw + 90f,  sx: 3.4f, sy: 4.9f, sz: 3.4f);
            Add(L, "vm_serpent_altar", "covil", SL(-56f,  38f), -0.10f, false, baseYaw - 90f,  sx: 3.4f, sy: 4.9f, sz: 3.4f);
            Add(L, "vm_serpent_altar", "covil", SL( 56f,  38f), -0.10f, false, baseYaw,        sx: 3.4f, sy: 4.9f, sz: 3.4f);

            // 3) FACHADA INTERNA SUL GIGANTE DA CAVERNA (lz = -74)
            Add(L, "vm_serpent_wall_straight", "covil", SL(-45.5f, -74f), -0.10f, false, baseYaw,        sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(-33.5f, -74f), -0.10f, false, baseYaw,        sx: 3.2f, sy: 5.6f, sz: 3.0f);
            Add(L, "vm_serpent_wall_broken",   "covil", SL(-22.5f, -74f), -0.10f, false, baseYaw,        sx: 3.0f, sy: 4.8f, sz: 2.8f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(-15.0f, -74f), -0.10f, false, baseYaw,        sx: 2.9f, sy: 5.8f, sz: 3.1f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL( 15.0f, -74f), -0.10f, false, baseYaw + 180f, sx: 2.9f, sy: 5.8f, sz: 3.1f);
            Add(L, "vm_serpent_wall_broken",   "covil", SL( 22.5f, -74f), -0.10f, false, baseYaw,        sx: 3.0f, sy: 4.8f, sz: 2.8f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL( 33.5f, -74f), -0.10f, false, baseYaw,        sx: 3.2f, sy: 5.6f, sz: 3.0f);
            Add(L, "vm_serpent_wall_straight", "covil", SL( 45.5f, -74f), -0.10f, false, baseYaw,        sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_pillar",        "covil", SL(-12.2f, -72.0f), -0.05f, false, baseYaw + 15f, sx: 2.8f, sy: 4.2f, sz: 2.8f);
            Add(L, "vm_serpent_pillar",        "covil", SL( 12.2f, -72.0f), -0.05f, false, baseYaw - 15f, sx: 2.8f, sy: 4.2f, sz: 2.8f);
            Add(L, "vm_serpent_skull",         "covil", SL(-18.5f, -68.0f), -0.05f, false, baseYaw - 22f, 2.35f);
            Add(L, "vm_serpent_skull",         "covil", SL( 18.5f, -68.0f), -0.05f, false, baseYaw + 22f, 2.35f);

            // 4) MURALHA LESTE GIGANTE INTERNA DA CAVERNA (lx = +56)
            Add(L, "vm_serpent_wall_straight", "covil", SL(56f, -60.0f), -0.10f, false, baseYaw + 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_arch",     "covil", SL(56f, -45.5f), -0.10f, false, baseYaw + 90f, sx: 3.2f, sy: 5.0f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(56f, -31.0f), -0.10f, false, baseYaw + 90f, sx: 3.5f, sy: 5.8f, sz: 3.2f);
            Add(L, "vm_serpent_wall_straight", "covil", SL(56f, -16.5f), -0.10f, false, baseYaw + 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_arch",     "covil", SL(56f,  -2.0f), -0.10f, false, baseYaw + 90f, sx: 3.2f, sy: 5.0f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(56f,  12.5f), -0.10f, false, baseYaw + 90f, sx: 3.5f, sy: 5.8f, sz: 3.2f);
            Add(L, "vm_serpent_wall_straight", "covil", SL(56f,  26.5f), -0.10f, false, baseYaw + 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);

            // 5) MURALHA OESTE GIGANTE INTERNA DA CAVERNA (lx = -56)
            Add(L, "vm_serpent_wall_straight", "covil", SL(-56f, -60.0f), -0.10f, false, baseYaw - 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_arch",     "covil", SL(-56f, -45.5f), -0.10f, false, baseYaw - 90f, sx: 3.2f, sy: 5.0f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(-56f, -31.0f), -0.10f, false, baseYaw - 90f, sx: 3.5f, sy: 5.8f, sz: 3.2f);
            Add(L, "vm_serpent_wall_straight", "covil", SL(-56f, -16.5f), -0.10f, false, baseYaw - 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(-56f,  -2.5f), -0.10f, false, baseYaw - 90f, sx: 3.4f, sy: 5.6f, sz: 3.1f);
            Add(L, "vm_serpent_pillar",        "covil", SL(-56f,   6.5f), -0.05f, false, baseYaw - 90f, sx: 2.8f, sy: 4.5f, sz: 2.8f);
            Add(L, "vm_serpent_pillar",        "covil", SL(-56f,  25.5f), -0.05f, false, baseYaw - 90f, sx: 2.8f, sy: 4.5f, sz: 2.8f);
            Add(L, "vm_serpent_wall_straight", "covil", SL(-56f,  31.5f), -0.10f, false, baseYaw - 90f, sx: 2.5f, sy: 5.0f, sz: 2.8f);

            // 6) COLUNATA SUBTERRÂNEA MONUMENTAL
            foreach (float lz in new[] { -58f, -44f, -30f, -16f, -2f, 8f, 28f })
            {
                Add(L, "vm_serpent_pillar", "covil", SL(-36.5f, lz), -0.05f, false, baseYaw + 90f, sx: 2.4f, sy: 3.9f, sz: 2.4f);
                Add(L, "vm_serpent_pillar", "covil", SL( 36.5f, lz), -0.05f, false, baseYaw - 90f, sx: 2.4f, sy: 3.9f, sz: 2.4f);
            }
            foreach (float lz in new[] { -54f, -38f, -22f })
            {
                Add(L, "vm_serpent_pillar", "covil", SL(-18.5f, lz), -0.05f, false, baseYaw + 18f, sx: 2.15f, sy: 3.4f, sz: 2.15f);
                Add(L, "vm_serpent_pillar", "covil", SL( 18.5f, lz), -0.05f, false, baseYaw - 18f, sx: 2.15f, sy: 3.4f, sz: 2.15f);
            }

            // 7) ABSIDE COLOSSAL DO TRONO DA SERPENTE
            Add(L, "vm_serpent_wall_tall",   "covil", SL(-56f, 49f), -0.10f, false, baseYaw - 78f, sx: 3.5f, sy: 5.8f, sz: 3.4f);
            Add(L, "vm_serpent_wall_tall",   "covil", SL( 56f, 49f), -0.10f, false, baseYaw + 78f, sx: 3.5f, sy: 5.8f, sz: 3.4f);
            Add(L, "vm_serpent_wall_broken", "covil", SL(-58f, 64f), -0.10f, false, baseYaw - 86f, sx: 3.4f, sy: 5.2f, sz: 3.2f);
            Add(L, "vm_serpent_wall_broken", "covil", SL( 58f, 64f), -0.10f, false, baseYaw + 86f, sx: 3.4f, sy: 5.2f, sz: 3.2f);
            Add(L, "vm_serpent_ribs", "covil", SL(-50f,  46f), -0.20f, false, baseYaw - 18f, sx: 3.2f, sy: 4.4f, sz: 3.2f);
            Add(L, "vm_serpent_ribs", "covil", SL( 50f,  46f), -0.20f, false, baseYaw + 18f, sx: 3.2f, sy: 4.4f, sz: 3.2f);
            Add(L, "vm_serpent_ribs", "covil", SL(-54f,  62f), -0.20f, false, baseYaw - 10f, sx: 3.5f, sy: 4.8f, sz: 3.5f);
            Add(L, "vm_serpent_ribs", "covil", SL( 54f,  62f), -0.20f, false, baseYaw + 10f, sx: 3.5f, sy: 4.8f, sz: 3.5f);
            Add(L, "vm_serpent_ribs", "covil", SL(-48f, -50f), -0.20f, false, baseYaw + 8f,  sx: 2.8f, sy: 3.9f, sz: 2.8f);
            Add(L, "vm_serpent_ribs", "covil", SL( 48f, -50f), -0.20f, false, baseYaw - 8f,  sx: 2.8f, sy: 3.9f, sz: 2.8f);
            Add(L, "vm_serpent_ribs", "covil", SL(-48f, -24f), -0.20f, false, baseYaw + 6f,  sx: 2.8f, sy: 3.9f, sz: 2.8f);
            Add(L, "vm_serpent_ribs", "covil", SL( 48f, -24f), -0.20f, false, baseYaw - 6f,  sx: 2.8f, sy: 3.9f, sz: 2.8f);
            Add(L, "vm_serpent_skull", "covil", SL(-36f, 34f), -0.05f, false, baseYaw - 35f, 2.55f);
            Add(L, "vm_serpent_skull", "covil", SL( 36f, 34f), -0.05f, false, baseYaw + 35f, 2.55f);
            Add(L, "vm_serpent_skull", "covil", SL(-24f, -44f), -0.05f, false, baseYaw - 28f, 2.05f);
            Add(L, "vm_serpent_skull", "covil", SL( 24f, -44f), -0.05f, false, baseYaw + 28f, 2.05f);

            // ---------------- Abismo Submerso (lagoa centrada em 810, 200): castelo do Glob meio afundado + cristais na margem
            var lag = VaelMoraLayout.AbyssLagoonCenter; var dive = VaelMoraLayout.AbyssDivePoint;
            var castle = new VmVec2(lag.X + 24f, lag.Z - 18f);
            Add(L, "vm_slime_castle", "abismo", castle, -3.2f, true, YawOf(castle, dive), 1.45f);
            for (int i = 0; i < 8; i++)
            {
                double a = 2.0 + i * 0.30;
                var p = new VmVec2(lag.X + (float)Math.Cos(a) * (VaelMoraLayout.AbyssLagoonRadius + 6f), lag.Z + (float)Math.Sin(a) * (VaelMoraLayout.AbyssLagoonRadius + 6f));
                if (!FreeGround(p, 2.5f)) continue;
                Add(L, "vm_crystal_mineral", "abismo", p, 0f, false, i * 61f, R(0.95f, 1.7f));
            }

            // ---------------- 3 Habitats Costeiros Externos (Atol 165,165 · Fiorde 165,845 · Delta 890,95)
            // Atol dos Cristais Cantantes (sudoeste)
            var atolCenter = new VmVec2(165f, 165f);
            var atolRng = new Random(7101);
            float AR(float a, float b) => a + (float)atolRng.NextDouble() * (b - a);
            for (int i = 0; i < 14; i++)
            {
                double a = atolRng.NextDouble() * Math.PI * 2;
                float rr = AR(18f, 118f);
                var p = new VmVec2(atolCenter.X + (float)Math.Cos(a) * rr, atolCenter.Z + (float)Math.Sin(a) * rr);
                if (VmVec2.Distance(p, V(160f, 160f)) < 10f || !FreeGround(p, 4.0f)) continue;
                Add(L, i % 3 == 0 ? "vm_crystal_mineral" : (i % 2 == 0 ? "vm_glass_tree_b" : Debris[i % Debris.Length]),
                    "atol", p, 0f, false, AR(0f, 360f), AR(0.85f, 1.65f));
            }
            Add(L, "vm_temple_arch", "atol", V(148f, 182f), 0f, false, 45f, 0.92f);

            // Fiorde Nebuloso do Pêndulo (noroeste)
            var fiordeCenter = new VmVec2(165f, 845f);
            var fiordeRng = new Random(7202);
            float FR(float a, float b) => a + (float)fiordeRng.NextDouble() * (b - a);
            for (int i = 0; i < 16; i++)
            {
                double a = fiordeRng.NextDouble() * Math.PI * 2;
                float rr = FR(18f, 120f);
                var p = new VmVec2(fiordeCenter.X + (float)Math.Cos(a) * rr, fiordeCenter.Z + (float)Math.Sin(a) * rr);
                if (VmVec2.Distance(p, V(168f, 842f)) < 10f || !FreeGround(p, 4.0f)) continue;
                Add(L, i % 3 == 0 ? "vm_debris_08" : (i % 2 == 0 ? "vm_glass_tree_a" : "vm_crystal_mineral"),
                    "fiorde", p, 0f, false, FR(0f, 360f), FR(0.90f, 1.55f));
            }
            Add(L, "vm_temple_arch", "fiorde", V(148f, 822f), 0f, false, 130f, 1.05f);

            // Delta Bioluminescente Ácido (sudeste)
            var deltaCenter = new VmVec2(890f, 95f);
            var deltaRng = new Random(7303);
            float DR(float a, float b) => a + (float)deltaRng.NextDouble() * (b - a);
            for (int i = 0; i < 12; i++)
            {
                double a = deltaRng.NextDouble() * Math.PI * 2;
                float rr = DR(16f, 82f);
                var p = new VmVec2(deltaCenter.X + (float)Math.Cos(a) * rr, deltaCenter.Z + (float)Math.Sin(a) * rr);
                if (VmVec2.Distance(p, V(882f, 96f)) < 10f || !FreeGround(p, 4.0f)) continue;
                Add(L, i % 2 == 0 ? "vm_crystal_mineral" : Debris[(i * 3) % Debris.Length],
                    "delta", p, 0f, false, DR(0f, 360f), DR(0.85f, 1.55f));
            }

            // Templo: o enigma Passado/Presente usa colisores próprios (PastSolids/PresentFloors) — o dressing ali é só visual.
            for (int i = 0; i < L.Count; i++) if (L[i].Chunk == "templo") { var v = L[i]; v.Collider = VmPieceCollider.None; L[i] = v; }
            return L;
        }

        // ------------------------------------------------------------------ regras usadas pelo plano e pelos testes
        /// <summary>Terra firme fora da água/ravina, dentro do mapa, longe de pontes e da linha dourada.</summary>
        public static bool FreeGround(VmVec2 p, float margin)
        {
            if (!VaelMoraLayout.IsInsideMap(p) || p.X < 22f || p.Z < 22f || p.X > VaelMoraLayout.Size - 22f || p.Z > VaelMoraLayout.Size - 22f) return false;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    var q = new VmVec2(p.X + dx * margin, p.Z + dz * margin);
                    if (VaelMoraLayout.IsAcidWater(q) || VaelMoraLayout.ClearingChasm.Contains(q)) return false;
                }
            return DistanceToGoldenPaths(p) > PathClearance;
        }

        public static float DistanceToGoldenPaths(VmVec2 p)
        {
            float best = float.MaxValue;
            foreach (VaelMoraGuardian g in new[] { VaelMoraGuardian.GiganteArvore, VaelMoraGuardian.SerpenteTresCabecas, VaelMoraGuardian.SlimeCosmico })
            {
                var line = VaelMoraLayout.GoldenLineFor(g);
                for (int i = 0; i + 1 < line.Length; i++) best = Math.Min(best, new VmCapsule("g", line[i], line[i + 1], 0f).DistanceTo(p));
            }
            return best;
        }

        private static bool NearRoute(string id, VmVec2 p, float d) { var r = VaelMoraLayout.GetRoute(id); return r != null && r.Shape.DistanceTo(p) < r.Shape.HalfWidth + d; }

        public static VmMapChunk GetChunk(string id) { foreach (var c in Chunks) if (c.Id == id) return c; return null; }

        // ------------------------------------------------------------------ helpers
        private static VmMapPiece P(string id, string src, VmPieceCollider col, float trunk = 0f) => new VmMapPiece { Id = id, SourcePt = src, Collider = col, TrunkRadius = trunk };
        private static VmMapChunk C(string id, float x, float z, float r) => new VmMapChunk { Id = id, Center = new VmVec2(x, z), Radius = r };
        private static VmMapAnchor A(string id, float x, float z, float y, float yaw, string t) => new VmMapAnchor { Id = id, Pos = new VmVec2(x, z), Y = y, Yaw = yaw, TargetPt = t };
        private static VmVec2 V(float x, float z) => new VmVec2(x, z);
        private static VmVec2 Mid(VmVec2 a, VmVec2 b) => new VmVec2((a.X + b.X) * 0.5f, (a.Z + b.Z) * 0.5f);
        /// <summary>Altura do pé do tabuleiro (vm_root_walkway) acima do chão; o piso do tabuleiro fica em ≈ +3,05 local.</summary>
        public const float RootDeckY = 0.4f, RootDeckLocalTop = 3.05f;
        /// <summary>Corredor que cruza a trilha (z) e meio-vão (m, ao longo da trilha) deixado aberto no chão (centro de flanco_raizes_bosque em 1000×1000 m).</summary>
        public const float RootTrailCorridorZ = 508f, RootTrailGapHalf = 12f;
        /// <summary>Rampa de raízes (vm_green_stairs reparada, 3,4 × 9 m): escala vertical, afundamento e meio-comprimento.</summary>
        public const float RampScaleY = 1.2f, RampSinkY = -1.63f, RampHalfLen = 4.5f, RampHighOffset = 4.0f;

        /// <summary>Distância (m) ao longo da trilha de raízes onde ela cruza o corredor z=508.</summary>
        public static float RootTrailCrossingS()
        {
            var t = VaelMoraLayout.GetRoute("flanco_raizes_bosque").Shape;
            return (RootTrailCorridorZ - t.A.Z) / (t.B.Z - t.A.Z) * t.Length;
        }

        private static void AddRamp(List<VmPlacement> l, VmVec2 deckEnd, VmVec2 outward) =>
            Add(l, "vm_green_stairs", "bosque", deckEnd + outward * RampHighOffset, RampSinkY, false, YawOf(outward, new VmVec2(0f, 0f)), sx: 1f, sy: RampScaleY, sz: 1f);

        private static VmVec2 Lerp(VmVec2 a, VmVec2 b, float t) => new VmVec2(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);
        private static VmVec2 Normal(VmVec2 a, VmVec2 b) { var d = b - a; float l = Math.Max(1e-4f, d.Length); return new VmVec2(-d.Z / l, d.X / l); }
        /// <summary>Yaw Unity (graus, 0 = +Z, horário) apontando de a para b.</summary>
        public static float YawOf(VmVec2 a, VmVec2 b) => (float)(Math.Atan2(b.X - a.X, b.Z - a.Z) * 180.0 / Math.PI);
        private static float DeltaAngle(float a, float b) { float d = (b - a) % 360f; if (d > 180f) d -= 360f; if (d < -180f) d += 360f; return d; }

        // Atenção: Add(..., yaw, a, b, c) com 3 floats posicionais cai NESTE overload (escala uniforme a, pitch b, roll c).
        // Para escala por eixo use args nomeados (sx:, sy:, sz:) — o teste MapPlan_NonUniformScaleCallSites confere.
        private static void Add(List<VmPlacement> l, string piece, string chunk, VmVec2 p, float y, bool abs, float yaw, float s, float pitch = 0f, float roll = 0f) =>
            Add(l, piece, chunk, p, y, abs, yaw, s, s, s, pitch, roll);

        private static void Add(List<VmPlacement> l, string piece, string chunk, VmVec2 p, float y, bool abs, float yaw, float sx, float sy, float sz, float pitch = 0f, float roll = 0f) =>
            l.Add(new VmPlacement { Piece = piece, Chunk = chunk, Pos = p, Y = y, AbsoluteY = abs, Yaw = yaw, Pitch = pitch, Roll = roll, ScaleX = sx, ScaleY = sy, ScaleZ = sz, Collider = GetPiece(piece).Collider, Layer = VmTimeLayerMask.Ambas });

        private static void AddL(List<VmPlacement> l, string piece, string chunk, VmVec2 p, float y, bool abs, float yaw, float s, VmTimeLayerMask layer, float pitch = 0f, float roll = 0f)
        {
            Add(l, piece, chunk, p, y, abs, yaw, s, pitch, roll);
            var v = l[l.Count - 1]; v.Layer = layer; l[l.Count - 1] = v;
        }
    }
}
