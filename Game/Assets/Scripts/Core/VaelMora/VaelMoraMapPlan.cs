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
    /// (<see cref="VaelMoraLayout"/>, blueprint 500×500 do Mayke). Determinístico (semente fixa), C# puro e testável.
    /// A apresentação (VaelMoraMapDresser) instancia por chunks com orçamento por quadro e liga/desliga por distância.
    /// </summary>
    public static class VaelMoraMapPlan
    {
        public const string ResourceDir = "Models/VaelMora/Map/";
        public const float StreamInRadius = 190f;
        public const float StreamOutRadius = 225f;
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

        public static readonly VmMapChunk[] Chunks =
        {
            C("margem", 250f, 100f, 95f), C("bosque", 150f, 254f, 70f), C("clareira_acesso", 100f, 258f, 30f), C("clareira", 55f, 262f, 50f),
            C("ruinas", 350f, 262f, 70f), C("templo", 250f, 432f, 52f), C("covil", 426f, 392f, 125f),
            C("abismo", 410f, 100f, 70f), C("portao", 250f, 250f, 60f),
        };

        /// <summary>Entradas/âncoras para as áreas de boss que já existem em outros branches (ver MAP_NOTES.md).</summary>
        public static readonly VmMapAnchor[] Anchors =
        {
            A("Entrance_ClareiraArvore", 84f, 260f, 0f, 270f, "Clareira Ancestral (Árvore) — arena em VaelMoraLayout.GiantTreeArena (55,262), feat/phase3-tree-boss"),
            A("Entrance_CovilSerpente", 412f, 360f, 0f, 30f, "Covil da Serpente — altar VaelMoraLayout.SerpentAltar (420,380), feat/phase3-tree-boss"),
            A("Entrance_AbismoGlob", 372f, 132f, 0f, 135f, "Mergulho do Abismo (AbyssDivePoint) → Labirinto 2D → câmara/arena 2D do Glob, feat/phase3-tree-boss"),
            A("Entrance_TemploPendulo", 250f, 396f, 0f, 0f, "Pórtico do Templo do Pêndulo (TemplePortico)"),
            A("Entrance_ArenaVael", 250f, 254f, 0.3f, 0f, "Portão de Luz (3 chaves) → salão circular de Vael (250,0,640), vestíbulo ArenaCheckpointLocal (0,0,-45.8), feat/phase3-arena"),
            A("Hook_TunelSecreto_Ruinas", 386f, 300f, 0f, 340f, "Boca do túnel subterrâneo de flanco (blueprint) — lado Ruínas; lógica do túnel ainda não existe"),
            A("Hook_TunelSecreto_Templo", 286f, 452f, 0f, 250f, "Saída do túnel de flanco — lado leste do Templo"),
            A("Spawn_Margem", 250f, 58f, 0f, 0f, "Chegada (VaelMoraLayout.PlayerSpawn)"),
        };

        private static List<VmPlacement> _cache;

        public static IReadOnlyList<VmPlacement> Placements => _cache ?? (_cache = Build());

        public static List<VmPlacement> Build()
        {
            var L = new List<VmPlacement>(400);
            var rng = new Random(3003);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // ---------------- Portão de Luz: 4 pontes de mármore (ponte PONTE do Mayke, convés arqueado caminhável)
            foreach (var id in new[] { "ponte_norte", "ponte_sul", "ponte_leste", "ponte_oeste" })
            {
                var r = VaelMoraLayout.GetRoute(id); var m = Mid(r.Shape.A, r.Shape.B);
                float len = r.Shape.Length + 2f * VaelMoraLayout.BridgeHalfWidth;
                Add(L, "vm_marble_bridge", "portao", m, -0.4f, true, YawOf(r.Shape.A, r.Shape.B), sx: 0.62f, sy: 0.85f, sz: len / 34f);
            }
            for (int i = 0; i < 4; i++) // colunas do mármore partidas nas diagonais da ilha
            {
                double a = Math.PI / 4 + i * Math.PI / 2;
                Add(L, i % 2 == 0 ? "vm_debris_08" : "vm_debris_05", "portao", new VmVec2(250f + (float)Math.Cos(a) * 11.5f, 250f + (float)Math.Sin(a) * 11.5f), -0.15f, true, i * 90f + 20f, 1.15f);
            }

            // ---------------- 1 Margem dos Destroços (cenário AAA de chegada: ruínas, muralhas, arcos, destroços, cristais e árvores periféricas)
            VmVec2[] cry = { V(200, 70), V(204, 75), V(300, 82), V(306, 76), V(314, 52), V(190, 40), V(196, 45), V(284, 112), V(214, 104), V(322, 94), V(178, 66), V(330, 70),
                             V(231, 66), V(269, 68), V(220, 82), V(282, 84), V(233, 108), V(268, 108) };
            for (int i = 0; i < cry.Length; i++)
                if (FreeGround(cry[i], 4.5f)) Add(L, "vm_crystal_mineral", "margem", cry[i], 0f, false, i * 53f, R(0.9f, 1.85f));

            VmVec2[] deb = { V(222, 90), V(233, 97), V(288, 58), V(297, 40), V(206, 58), V(270, 96), V(214, 30), V(318, 36), V(186, 86), V(312, 112),
                             V(229, 54), V(271, 54), V(227, 78), V(273, 78), V(216, 64), V(286, 66), V(236, 126), V(265, 126), V(210, 98), V(292, 98) };
            for (int i = 0; i < deb.Length; i++)
                if (FreeGround(deb[i], 4.5f)) Add(L, Debris[i % Debris.Length], "margem", deb[i], -0.18f, false, i * 71f, R(1.15f, 1.95f), pitch: R(-7f, 7f), roll: R(-9f, 9f));

            // Ruínas monumentais e estruturas de posto antigo cercando a clareira de pouso (sempre livres da linha dourada e dentro do chunk margem)
            var mRuins = new (string piece, VmVec2 pos, float yaw, float scale)[]
            {
                ("vm_ruined_building", V(214, 80), 34f, 1.15f),
                ("vm_ruined_building", V(288, 82), 218f, 1.12f),
                ("vm_ruined_building", V(206, 112), 62f, 1.05f),
                ("vm_ruined_building", V(296, 112), 245f, 1.08f),
                ("vm_temple_arch",     V(250, 108), 0f,  0.88f),
                ("vm_temple_arch",     V(250, 146), 0f,  0.94f),
                ("vm_debris_05",       V(235, 84), 25f,  1.45f),
                ("vm_debris_08",       V(265, 84), 205f, 1.45f),
                ("vm_debris_05",       V(232, 42), 12f,  1.50f),
                ("vm_debris_08",       V(268, 42), 192f, 1.50f),
            };
            for (int i = 0; i < mRuins.Length; i++)
            {
                var r = mRuins[i];
                var pieceInfo = GetPiece(r.piece);
                bool solid = pieceInfo != null && (pieceInfo.Collider == VmPieceCollider.Box || pieceInfo.Collider == VmPieceCollider.Trunk);
                if (!solid || FreeGround(r.pos, 5.2f))
                    Add(L, r.piece, "margem", r.pos, -0.12f, false, r.yaw, r.scale);
            }

            VmVec2[] mtree = { V(176, 96), V(318, 116), V(200, 124), V(300, 128), V(168, 50), V(334, 46),
                               V(196, 66), V(306, 64), V(212, 134), V(288, 136) };
            for (int i = 0; i < mtree.Length; i++)
                if (FreeGround(mtree[i], 5.5f)) Add(L, i % 2 == 0 ? "vm_glass_tree_b" : "vm_glass_tree_a", "margem", mtree[i], 0f, false, i * 67f, R(0.68f, 0.96f));
            // colunas que guiam do acampamento até a Ponte Sul
            foreach (float z in new[] { 150f, 178f })
                for (int s = -1; s <= 1; s += 2) Add(L, z < 160f ? "vm_debris_05" : "vm_debris_08", "margem", V(250f + s * 9f, z), 0f, false, z + s * 30f, 1.3f);

            // Dressing rico adicional da Margem (RNG isolado para manter 100% do determinismo das demais zonas)
            {
                var mRng = new Random(4004);
                float MR(float a, float b) => a + (float)mRng.NextDouble() * (b - a);
                var margemCenter = new VmVec2(250f, 100f);
                VmVec2[] keepClear =
                {
                    VaelMoraLayout.PlayerSpawn, VaelMoraLayout.LandingShip, VaelMoraLayout.RestPoint,
                    VaelMoraLayout.ScannerOutpost, VaelMoraLayout.AureliaEncounterSpot,
                    V(210, 88), V(292, 96), V(318, 64), V(186, 52), V(236, 112), V(270, 120)
                };
                float[] keepRadii = { 11f, 16f, 8.5f, 8.5f, 10f, 4.5f, 4.5f, 4.5f, 4.5f, 4.5f, 4.5f };
                var placedMargem = new List<VmVec2>(96);
                for (int i = 0; i < L.Count; i++) if (L[i].Chunk == "margem") placedMargem.Add(L[i].Pos);

                bool CanPlaceMargem(VmVec2 p, float groundMargin, float minGap)
                {
                    if (VmVec2.Distance(p, margemCenter) > 89f) return false;
                    if (!FreeGround(p, groundMargin)) return false;
                    for (int k = 0; k < keepClear.Length; k++)
                        if (VmVec2.Distance(p, keepClear[k]) < keepRadii[k]) return false;
                    for (int k = 0; k < placedMargem.Count; k++)
                        if (VmVec2.Distance(p, placedMargem[k]) < minGap) return false;
                    return true;
                }

                // 1) Estruturas em ruínas (prédios antigos com paredes) nos flancos da praça inicial
                (VmVec2 pos, float yaw, float sc)[] margemBuildings =
                {
                    (V(208, 134), 32f, 0.85f),
                    (V(292, 136), 218f, 0.88f),
                    (V(192, 74), 78f, 0.80f),
                    (V(310, 84), 286f, 0.82f),
                    (V(222, 166), 14f, 0.72f),
                    (V(278, 166), 192f, 0.72f),
                };
                foreach (var b in margemBuildings)
                {
                    if (!CanPlaceMargem(b.pos, 5.5f, 9.5f)) continue;
                    placedMargem.Add(b.pos);
                    Add(L, "vm_ruined_building", "margem", b.pos, -0.25f, false, b.yaw, b.sc);
                }

                // 2) Arcos monumentais de pedra (Collider=None — emolduram a avenida central e acessos sem travar passagem)
                (VmVec2 pos, float yaw, float sc)[] margemArches =
                {
                    (V(250, 122), 0f, 1.05f),
                    (V(250, 164), 0f, 1.12f),
                    (V(224, 108), 35f, 0.88f),
                    (V(276, 110), 145f, 0.88f),
                };
                foreach (var ar in margemArches)
                {
                    if (VmVec2.Distance(ar.pos, margemCenter) <= 89f && !VaelMoraLayout.IsAcidWater(ar.pos))
                        Add(L, "vm_temple_arch", "margem", ar.pos, 0f, false, ar.yaw, ar.sc);
                }

                // 3) Paredes quebradas (vm_debris_06 / vm_debris_07, ~4.4m cada) e colunas (vm_debris_05 / vm_debris_08)
                (VmVec2 pos, float yaw, bool wall, float sc)[] margemWalls =
                {
                    // Paredes laterais ao longo do corredor inicial até a Ponte Sul
                    (V(235, 118), 86f, true, 1.25f), (V(235, 134), 94f, true, 1.30f),
                    (V(265, 118), 92f, true, 1.25f), (V(265, 136), 84f, true, 1.30f),
                    (V(234, 158), 78f, true, 1.22f), (V(266, 158), 102f, true, 1.22f),
                    // Muros quebrados formando abrigo/ruína nos flancos leste/oeste
                    (V(212, 102), 25f, true, 1.20f), (V(220, 114), 52f, true, 1.15f),
                    (V(288, 102), 155f, true, 1.20f), (V(280, 116), 128f, true, 1.15f),
                    (V(214, 78), 12f, true, 1.18f), (V(286, 76), 168f, true, 1.18f),
                    (V(202, 148), 64f, true, 1.28f), (V(298, 148), 116f, true, 1.28f),
                    // Colunas adicionais emoldurando a alameda
                    (V(240, 104), 15f, false, 1.25f), (V(260, 104), 195f, false, 1.25f),
                    (V(241, 128), 40f, false, 1.30f), (V(259, 128), 220f, false, 1.30f),
                    (V(232, 146), 75f, false, 1.18f), (V(268, 146), 255f, false, 1.18f),
                };
                for (int i = 0; i < margemWalls.Length; i++)
                {
                    var mw = margemWalls[i];
                    if (!CanPlaceMargem(mw.pos, 4.2f, 4.8f)) continue;
                    placedMargem.Add(mw.pos);
                    string piece = mw.wall
                        ? (i % 2 == 0 ? "vm_debris_06" : "vm_debris_07")
                        : (i % 2 == 0 ? "vm_debris_05" : "vm_debris_08");
                    Add(L, piece, "margem", mw.pos, -0.18f, false, mw.yaw, mw.sc);
                }

                // 4) Árvores adicionais espalhadas por toda a Margem (incluindo o pátio norte Z=100..182 antes da Ponte Sul)
                int treesAdded = 0;
                for (int tries = 0; tries < 520 && treesAdded < 34; tries++)
                {
                    float x = MR(168f, 332f);
                    float z = MR(34f, 182f);
                    var p = new VmVec2(x, z);
                    if (!CanPlaceMargem(p, 4.2f, 7.2f)) continue;
                    placedMargem.Add(p);
                    treesAdded++;
                    Add(L, mRng.NextDouble() < 0.52 ? "vm_glass_tree_a" : "vm_glass_tree_b", "margem", p, 0f, false, MR(0f, 360f), MR(0.72f, 1.18f));
                }

                // 5) Pedras, rochas quebradas e aglomerados de cristais (apenas peças com Footprint registrado em VaelMoraMobObstacles)
                string[] safeRocks = { "vm_debris_01", "vm_debris_02", "vm_debris_03", "vm_debris_04", "vm_debris_10", "vm_debris_15", "vm_debris_17" };
                int rocksAdded = 0;
                for (int tries = 0; tries < 420 && rocksAdded < 30; tries++)
                {
                    float x = MR(172f, 328f);
                    float z = MR(38f, 180f);
                    var p = new VmVec2(x, z);
                    if (!CanPlaceMargem(p, 3.8f, 4.4f)) continue;
                    placedMargem.Add(p);
                    rocksAdded++;
                    bool isCrystal = rocksAdded % 4 == 0;
                    string piece = isCrystal ? "vm_crystal_mineral" : safeRocks[rocksAdded % safeRocks.Length];
                    Add(L, piece, "margem", p, isCrystal ? 0f : -0.22f, false, MR(0f, 360f), MR(0.95f, 1.75f),
                        pitch: isCrystal ? 0f : MR(-10f, 10f), roll: isCrystal ? 0f : MR(-12f, 12f));
                }
            }

            // ---------------- 2 Bosque de Vidro (+ floresta densa, trilha elevada de raízes, drone engolido)
            var z2 = VaelMoraLayout.GetZone(VaelMoraZone.BosqueDeVidro);
            var trees = new List<VmVec2>();
            for (int tries = 0; tries < 900 && trees.Count < 52; tries++)
            {
                double a = rng.NextDouble() * Math.PI * 2; float rr = (float)Math.Sqrt(rng.NextDouble()) * (z2.Radius + 12f);
                var p = new VmVec2(z2.Center.X + (float)Math.Cos(a) * rr, z2.Center.Z + (float)Math.Sin(a) * rr);
                if (!FreeGround(p, 3.5f) || NearRoute("flanco_raizes_bosque", p, 5f) || Math.Abs(p.Z - 255f) < 6f && p.X > 112f && p.X < 206f) continue;
                if (VmVec2.Distance(p, VaelMoraLayout.GlassForestSwallowedDrone) < 8f) continue;
                bool close = false; foreach (var q in trees) if (VmVec2.Distance(p, q) < 7.5f) { close = true; break; }
                if (close) continue;
                trees.Add(p);
                Add(L, rng.NextDouble() < 0.55 ? "vm_glass_tree_a" : "vm_glass_tree_b", "bosque", p, 0f, false, R(0f, 360f), R(0.75f, 1.25f));
            }
            // Trilha Elevada de Raízes: dois tabuleiros (sul/norte) com vão no corredor z≈255; rampas de raízes (ESCADAVERDE)
            // descem do tabuleiro ao chão nas duas pontas externas e nas duas bordas do vão — herói e mobs cruzam o corredor
            // pelo chão, ou sobem a rampa e andam por cima; nunca atravessam (colisores RaisedDeck/RootRamp no dresser).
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
            for (int i = 0; i < 9; i++)
            {
                var p = new VmVec2(R(116f, 198f), R(210f, 300f));
                if (!FreeGround(p, 3f)) continue;
                Add(L, "vm_crystal_mineral", "bosque", p, 0f, false, R(0f, 360f), R(0.6f, 1.3f));
            }

            // ---------------- Clareira: ponte colossal de raízes sobre a ravina (ponte verde do Mayke)
            var rb = VaelMoraLayout.GetRoute("ponte_raizes_clareira").Shape;
            Add(L, "vm_root_arch_bridge", "clareira_acesso", Mid(rb.A, rb.B), -0.6f, true, YawOf(rb.A, rb.B), sx: 0.72f, sy: 0.55f, sz: 1f);

            // ---------------- 3 Ruínas Afundadas
            Add(L, "vm_ruined_building", "ruinas", V(326, 294), 0f, false, 200f, 1.05f);
            Add(L, "vm_ruined_building", "ruinas", V(394, 224), 0f, false, 20f, 0.9f);
            Add(L, "vm_ruined_building", "ruinas", V(388, 298), -0.5f, false, 120f, 0.75f);
            Add(L, "vm_temple_arch", "ruinas", VaelMoraLayout.RuinsHouseCheckpoint, 0f, false, 90f, 1.15f);
            Add(L, "vm_broken_bridge", "ruinas", V(318, 322), -2.4f, true, 135f, sx: 0.55f, sy: 0.8f, sz: 1f);
            var ped = VaelMoraLayout.RuinsPrismPedestal;
            for (int i = 0; i < 4; i++)
            {
                double a = Math.PI / 4 + i * Math.PI / 2;
                Add(L, i == 2 ? "vm_debris_08" : "vm_debris_05", "ruinas", new VmVec2(ped.X + (float)Math.Cos(a) * 9f, ped.Z + (float)Math.Sin(a) * 9f), 0f, false, i * 90f, 1.25f);
            }
            VmVec2[] rdeb = { V(338, 226), V(362, 262), V(346, 300), V(372, 244), V(318, 274), V(384, 260), V(330, 252), V(356, 212), V(398, 248), V(352, 286), V(342, 270), V(320, 236) };
            for (int i = 0; i < rdeb.Length; i++) Add(L, Debris[(i * 2 + 1) % Debris.Length], "ruinas", rdeb[i], -0.25f, false, i * 47f, R(1.2f, 2.1f), pitch: R(-12f, 12f), roll: R(-14f, 14f));
            for (int i = 0; i < 5; i++) Add(L, "vm_crystal_mineral", "ruinas", V(312 + i * 19, 214 + (i % 2) * 88), 0f, false, i * 70f, R(0.7f, 1.2f));
            Add(L, "vm_glass_tree_b", "ruinas", V(404, 270), 0f, false, 30f, 0.8f);
            Add(L, "vm_glass_tree_a", "ruinas", V(338, 314), 0f, false, 210f, 0.7f);

            // ---------------- Clareira Ancestral (ref. clareira_arvore_base.jpg): anel de árvores de vidro escuras + cristais na borda.
            // O centro (r < 26: árvore-chefe, canais ácidos, platôs) é do feat/phase3-tree-boss; aqui só a moldura, com a entrada leste livre.
            var cl = new VmVec2(55f, 262f);
            for (int i = 0; i < 22; i++)
            {
                float ang = i * 360f / 22f + R(-5f, 5f);
                if (Math.Abs(DeltaAngle(ang, 0f)) < 24f) continue; // chegada pela ponte de raízes
                float rr = R(31f, 40f); double a = ang * Math.PI / 180.0;
                var p = new VmVec2(cl.X + (float)Math.Cos(a) * rr, cl.Z + (float)Math.Sin(a) * rr);
                if (!FreeGround(p, 3f)) continue;
                Add(L, i % 3 == 0 ? "vm_glass_tree_b" : "vm_glass_tree_a", "clareira", p, 0f, false, R(0f, 360f), R(0.95f, 1.3f));
            }
            for (int i = 0; i < 14; i++)
            {
                float ang = i * 360f / 14f + 12f; if (Math.Abs(DeltaAngle(ang, 0f)) < 14f) continue;
                double a = ang * Math.PI / 180.0; float rr = R(26.5f, 29f);
                var p = new VmVec2(cl.X + (float)Math.Cos(a) * rr, cl.Z + (float)Math.Sin(a) * rr);
                if (!FreeGround(p, 1.5f)) continue;
                Add(L, "vm_crystal_mineral", "clareira", p, 0f, false, R(0f, 360f), R(1.1f, 1.9f), pitch: R(-10f, 10f), roll: R(-10f, 10f));
            }

            // ---------------- 4 Templo do Pêndulo: pórticos de mármore (contrução) por fora das paredes octogonais
            var c = VaelMoraLayout.TempleHallCenter; float hr = VaelMoraLayout.TempleHallRadius;
            float wallSide = 2f * hr * (float)Math.Tan(Math.PI / 8);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4 + Math.PI / 8; float ang = (float)(a * 180.0 / Math.PI);
                bool south = Math.Abs(DeltaAngle(ang, 270f)) < 25f, east = Math.Abs(DeltaAngle(ang, 0f)) < 25f;
                var dir = new VmVec2((float)Math.Cos(a), (float)Math.Sin(a)); var tan = new VmVec2(-dir.Z, dir.X);
                float yaw = (float)(Math.Atan2(dir.X, dir.Z) * 180.0 / Math.PI);
                var wall = c + dir * (hr + 1.6f); // fachada sobre a linha da parede (colisor do greybox continua)
                if (south || east)
                {
                    Add(L, "vm_temple_arch", "templo", wall, 0f, false, yaw, sx: 0.98f, sy: 1.2f, sz: 0.55f); // pórtico: o vão do arco é a passagem
                    for (int s2 = -1; s2 <= 1; s2 += 2) Add(L, "vm_temple_arch", "templo", wall + tan * (s2 * wallSide * 0.36f), 0f, false, yaw, sx: 0.76f, sy: 1.2f, sz: 0.55f);
                }
                else for (int s2 = -1; s2 <= 1; s2 += 2) Add(L, "vm_temple_arch", "templo", wall + tan * (s2 * wallSide * 0.25f), 0f, false, yaw, sx: 1.3f, sy: 1.2f, sz: 0.55f);
                // coluna monumental em cada vértice do octógono (esconde as emendas)
                double av = i * Math.PI / 4; var vtx = new VmVec2(c.X + (float)Math.Cos(av) * (hr / (float)Math.Cos(Math.PI / 8) + 1.2f), c.Z + (float)Math.Sin(av) * (hr / (float)Math.Cos(Math.PI / 8) + 1.2f));
                Add(L, "vm_debris_08", "templo", vtx, 0f, false, i * 45f, sx: 2.4f, sy: 3.4f, sz: 2.4f);
            }
            for (int i = 0; i < 10; i++) // escombros do teto só no Presente, no anel do salão (fora do fosso e da ponte)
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

            // ---------------- Covil: caminho silencioso exterior (sem mobs perto do covil — só ruína e silêncio até o portal da caverna)
            var pass = VaelMoraLayout.GetRoute("passagem_ruinas_covil").Shape;
            for (int i = 0; i < 6; i++)
            {
                float t = 0.1f + i * 0.16f; var p = Lerp(pass.A, pass.B, t);
                var n = Normal(pass.A, pass.B); float side = i % 2 == 0 ? 1f : -1f;
                var pA = p + n * (side * (pass.HalfWidth + 3.5f));
                var pB = p + n * (-side * (pass.HalfWidth + 5f));
                if (!VaelMoraLayout.IsInsideSerpentSanctuary(pA, 2f))
                    Add(L, i % 3 == 0 ? "vm_debris_05" : "vm_debris_08", "covil", pA, 0f, false, i * 60f, R(1.1f, 1.5f));
                if (!VaelMoraLayout.IsInsideSerpentSanctuary(pB, 2f))
                    Add(L, Debris[(i + 3) % Debris.Length], "covil", pB, -0.3f, false, i * 33f, R(1f, 1.6f), pitch: R(-10f, 10f), roll: R(-15f, 15f));
            }

            for (int i = 0; i < 18; i++) // lajes partidas da Passagem Partida até a soleira do Portal Sul da Caverna
            {
                float t = (i + 0.5f) / 18f; var n = Normal(pass.A, pass.B);
                for (int k = -1; k <= 1; k += 2)
                {
                    if ((i * 7 + k * 3) % 9 == 0) continue; // falhas na passagem
                    var p = Lerp(pass.A, pass.B, t) + n * (k * 2.2f + R(-0.4f, 0.4f));
                    if (VaelMoraLayout.IsInsideSerpentSanctuary(p, -2f)) continue; // dentro da caverna vale o piso pavimentado do santuário
                    Add(L, i % 3 == 0 ? "vm_debris_01" : "vm_debris_02", "covil", p, 0.08f, false, YawOf(pass.A, pass.B) + R(-7f, 7f), 2.0f, 3.2f, 0.42f, -90f, R(-3f, 3f));
                    var v = L[L.Count - 1]; v.Collider = VmPieceCollider.None; L[L.Count - 1] = v; // piso visual: o convés do greybox é o chão
                }
            }

            // ---------------- Covil da Serpente — Grande Caverna Subterrânea Colossal (112×112 m salão + abside) + Muralhas Gigantescas (AAA)
            // Origem = Altar de Julgamento (420,380); +Z local = rumo ao Trono da Serpente (468,468); +X local = leste do salão.
            // Todas as muralhas gigantes (24–35 m de altura!), 4 bastiões colossais 90°, colunata dupla de 20 pilares, crânios,
            // costelas fósseis e Altar Gêmeo ficam 100% DENTRO da Grande Caverna rochosa (abóbada de 138 m com claraboia e raios de luz).
            var al = VaelMoraLayout.SerpentAltar;
            float baseYaw = YawOf(al, VaelMoraLayout.SerpentBodyBase);       // ~28,6°
            VmVec2 SL(float lx, float lz) => VaelMoraLayout.SerpentLocalToWorld(lx, lz);

            // 1) ALTAR CENTRAL REAL (vm_serpent_wall_corner.fbx = altar circular escalonado com duas serpentes!)
            Add(L, "vm_serpent_wall_corner", "covil", SL(0f, 0f), 1.35f, false, baseYaw + 180f, 1.05f);

            // 2) 4 BASTIÕES DE CANTO 90° MONUMENTAIS (escala vertical gigantesca sy = 4,8 → ~21 m de altura encaixados na rocha!)
            Add(L, "vm_serpent_altar", "covil", SL(-56f, -74f), -0.10f, false, baseYaw + 180f, sx: 3.4f, sy: 4.9f, sz: 3.4f); // Canto Sudoeste
            Add(L, "vm_serpent_altar", "covil", SL( 56f, -74f), -0.10f, false, baseYaw + 90f,  sx: 3.4f, sy: 4.9f, sz: 3.4f); // Canto Sudeste
            Add(L, "vm_serpent_altar", "covil", SL(-56f,  38f), -0.10f, false, baseYaw - 90f,  sx: 3.4f, sy: 4.9f, sz: 3.4f); // Canto Noroeste
            Add(L, "vm_serpent_altar", "covil", SL( 56f,  38f), -0.10f, false, baseYaw,        sx: 3.4f, sy: 4.9f, sz: 3.4f); // Canto Nordeste

            // 3) FACHADA INTERNA SUL GIGANTE DA CAVERNA (lz = -74): Muralhas altas de ~28–34 m + Portal Sul aberto de 22 m (lx ∈ [-11, +11])!
            Add(L, "vm_serpent_wall_straight", "covil", SL(-45.5f, -74f), -0.10f, false, baseYaw,        sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(-33.5f, -74f), -0.10f, false, baseYaw,        sx: 3.2f, sy: 5.6f, sz: 3.0f);
            Add(L, "vm_serpent_wall_broken",   "covil", SL(-22.5f, -74f), -0.10f, false, baseYaw,        sx: 3.0f, sy: 4.8f, sz: 2.8f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(-15.0f, -74f), -0.10f, false, baseYaw,        sx: 2.9f, sy: 5.8f, sz: 3.1f); // Torre esquerda do Portal
            Add(L, "vm_serpent_wall_tall",     "covil", SL( 15.0f, -74f), -0.10f, false, baseYaw + 180f, sx: 2.9f, sy: 5.8f, sz: 3.1f); // Torre direita do Portal
            Add(L, "vm_serpent_wall_broken",   "covil", SL( 22.5f, -74f), -0.10f, false, baseYaw,        sx: 3.0f, sy: 4.8f, sz: 2.8f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL( 33.5f, -74f), -0.10f, false, baseYaw,        sx: 3.2f, sy: 5.6f, sz: 3.0f);
            Add(L, "vm_serpent_wall_straight", "covil", SL( 45.5f, -74f), -0.10f, false, baseYaw,        sx: 3.4f, sy: 5.2f, sz: 3.0f);
            // Pilares colossais (~22 m) e crânios gigantes guardando o vestíbulo interno da caverna
            Add(L, "vm_serpent_pillar",        "covil", SL(-12.2f, -72.0f), -0.05f, false, baseYaw + 15f, sx: 2.8f, sy: 4.2f, sz: 2.8f);
            Add(L, "vm_serpent_pillar",        "covil", SL( 12.2f, -72.0f), -0.05f, false, baseYaw - 15f, sx: 2.8f, sy: 4.2f, sz: 2.8f);
            Add(L, "vm_serpent_skull",         "covil", SL(-18.5f, -68.0f), -0.05f, false, baseYaw - 22f, 2.35f);
            Add(L, "vm_serpent_skull",         "covil", SL( 18.5f, -68.0f), -0.05f, false, baseYaw + 22f, 2.35f);

            // 4) MURALHA LESTE GIGANTE INTERNA DA CAVERNA (lx = +56, lz = -62..+26): muralhas de 26–35 m encostadas no paredão rochoso!
            Add(L, "vm_serpent_wall_straight", "covil", SL(56f, -60.0f), -0.10f, false, baseYaw + 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_arch",     "covil", SL(56f, -45.5f), -0.10f, false, baseYaw + 90f, sx: 3.2f, sy: 5.0f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(56f, -31.0f), -0.10f, false, baseYaw + 90f, sx: 3.5f, sy: 5.8f, sz: 3.2f);
            Add(L, "vm_serpent_wall_straight", "covil", SL(56f, -16.5f), -0.10f, false, baseYaw + 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_arch",     "covil", SL(56f,  -2.0f), -0.10f, false, baseYaw + 90f, sx: 3.2f, sy: 5.0f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(56f,  12.5f), -0.10f, false, baseYaw + 90f, sx: 3.5f, sy: 5.8f, sz: 3.2f);
            Add(L, "vm_serpent_wall_straight", "covil", SL(56f,  26.5f), -0.10f, false, baseYaw + 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);

            // 5) MURALHA OESTE GIGANTE INTERNA DA CAVERNA (lx = -56) com Grande Pórtico Oeste aberto em lz ∈ [+6, +26] para o túnel da ponte do Templo!
            Add(L, "vm_serpent_wall_straight", "covil", SL(-56f, -60.0f), -0.10f, false, baseYaw - 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_arch",     "covil", SL(-56f, -45.5f), -0.10f, false, baseYaw - 90f, sx: 3.2f, sy: 5.0f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(-56f, -31.0f), -0.10f, false, baseYaw - 90f, sx: 3.5f, sy: 5.8f, sz: 3.2f);
            Add(L, "vm_serpent_wall_straight", "covil", SL(-56f, -16.5f), -0.10f, false, baseYaw - 90f, sx: 3.4f, sy: 5.2f, sz: 3.0f);
            Add(L, "vm_serpent_wall_tall",     "covil", SL(-56f,  -2.5f), -0.10f, false, baseYaw - 90f, sx: 3.4f, sy: 5.6f, sz: 3.1f);
            // Pilares colossais emoldurando o pórtico do Atalho do Templo (ponte cruza em lz ≈ +15)
            Add(L, "vm_serpent_pillar",        "covil", SL(-56f,   6.5f), -0.05f, false, baseYaw - 90f, sx: 2.8f, sy: 4.5f, sz: 2.8f);
            Add(L, "vm_serpent_pillar",        "covil", SL(-56f,  25.5f), -0.05f, false, baseYaw - 90f, sx: 2.8f, sy: 4.5f, sz: 2.8f);
            Add(L, "vm_serpent_wall_straight", "covil", SL(-56f,  31.5f), -0.10f, false, baseYaw - 90f, sx: 2.5f, sy: 5.0f, sz: 2.8f);

            // 6) COLUNATA SUBTERRÂNEA MONUMENTAL (20 pilares altíssimos de 18–21 m criando naves laterais para emboscadas dos aracnídeos!)
            foreach (float lz in new[] { -58f, -44f, -30f, -16f, -2f, 8f, 28f })
            {
                Add(L, "vm_serpent_pillar", "covil", SL(-36.5f, lz), -0.05f, false, baseYaw + 90f, sx: 2.4f, sy: 3.9f, sz: 2.4f);
                Add(L, "vm_serpent_pillar", "covil", SL( 36.5f, lz), -0.05f, false, baseYaw - 90f, sx: 2.4f, sy: 3.9f, sz: 2.4f);
            }
            // Pilares internos da galeria de entrada (criam ritmo de dungeon até o Altar!)
            foreach (float lz in new[] { -54f, -38f, -22f })
            {
                Add(L, "vm_serpent_pillar", "covil", SL(-18.5f, lz), -0.05f, false, baseYaw + 18f, sx: 2.15f, sy: 3.4f, sz: 2.15f);
                Add(L, "vm_serpent_pillar", "covil", SL( 18.5f, lz), -0.05f, false, baseYaw - 18f, sx: 2.15f, sy: 3.4f, sz: 2.15f);
            }

            // 7) ABSIDE COLOSSAL DO TRONO DA SERPENTE DENTRO DA CAVERNA (lz = +38..+72, muralhas altíssimas abraçando o boss!)
            Add(L, "vm_serpent_wall_tall",   "covil", SL(-56f, 49f), -0.10f, false, baseYaw - 78f, sx: 3.5f, sy: 5.8f, sz: 3.4f);
            Add(L, "vm_serpent_wall_tall",   "covil", SL( 56f, 49f), -0.10f, false, baseYaw + 78f, sx: 3.5f, sy: 5.8f, sz: 3.4f);
            Add(L, "vm_serpent_wall_broken", "covil", SL(-58f, 64f), -0.10f, false, baseYaw - 86f, sx: 3.4f, sy: 5.2f, sz: 3.2f);
            Add(L, "vm_serpent_wall_broken", "covil", SL( 58f, 64f), -0.10f, false, baseYaw + 86f, sx: 3.4f, sy: 5.2f, sz: 3.2f);
            // Costelas fósseis colossais formando arcos subterrâneos nas naves e ao redor do trono
            Add(L, "vm_serpent_ribs", "covil", SL(-50f,  46f), -0.20f, false, baseYaw - 18f, sx: 3.2f, sy: 4.4f, sz: 3.2f);
            Add(L, "vm_serpent_ribs", "covil", SL( 50f,  46f), -0.20f, false, baseYaw + 18f, sx: 3.2f, sy: 4.4f, sz: 3.2f);
            Add(L, "vm_serpent_ribs", "covil", SL(-54f,  62f), -0.20f, false, baseYaw - 10f, sx: 3.5f, sy: 4.8f, sz: 3.5f);
            Add(L, "vm_serpent_ribs", "covil", SL( 54f,  62f), -0.20f, false, baseYaw + 10f, sx: 3.5f, sy: 4.8f, sz: 3.5f);
            Add(L, "vm_serpent_ribs", "covil", SL(-48f, -50f), -0.20f, false, baseYaw + 8f,  sx: 2.8f, sy: 3.9f, sz: 2.8f);
            Add(L, "vm_serpent_ribs", "covil", SL( 48f, -50f), -0.20f, false, baseYaw - 8f,  sx: 2.8f, sy: 3.9f, sz: 2.8f);
            Add(L, "vm_serpent_ribs", "covil", SL(-48f, -24f), -0.20f, false, baseYaw + 6f,  sx: 2.8f, sy: 3.9f, sz: 2.8f);
            Add(L, "vm_serpent_ribs", "covil", SL( 48f, -24f), -0.20f, false, baseYaw - 6f,  sx: 2.8f, sy: 3.9f, sz: 2.8f);
            // Crânios ancestrais monumentais marcando os portais e o acesso ao Trono da Serpente
            Add(L, "vm_serpent_skull", "covil", SL(-36f, 34f), -0.05f, false, baseYaw - 35f, 2.55f);
            Add(L, "vm_serpent_skull", "covil", SL( 36f, 34f), -0.05f, false, baseYaw + 35f, 2.55f);
            Add(L, "vm_serpent_skull", "covil", SL(-24f, -44f), -0.05f, false, baseYaw - 28f, 2.05f);
            Add(L, "vm_serpent_skull", "covil", SL( 24f, -44f), -0.05f, false, baseYaw + 28f, 2.05f);

            // ---------------- Abismo Submerso: castelo do Glob meio afundado na lagoa (casteloslime) + cristais no píer
            var lag = VaelMoraLayout.AbyssLagoonCenter; var dive = VaelMoraLayout.AbyssDivePoint;
            var castle = new VmVec2(lag.X + 20f, lag.Z - 16f);
            Add(L, "vm_slime_castle", "abismo", castle, -3.2f, true, YawOf(castle, dive), 1.45f);
            for (int i = 0; i < 6; i++)
            {
                double a = 2.2 + i * 0.32; var p = new VmVec2(lag.X + (float)Math.Cos(a) * (VaelMoraLayout.AbyssLagoonRadius + 5f), lag.Z + (float)Math.Sin(a) * (VaelMoraLayout.AbyssLagoonRadius + 5f));
                if (!FreeGround(p, 2f)) continue;
                Add(L, "vm_crystal_mineral", "abismo", p, 0f, false, i * 61f, R(0.9f, 1.6f));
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
        /// <summary>Corredor que cruza a trilha (z) e meio-vão (m, ao longo da trilha) deixado aberto no chão.</summary>
        public const float RootTrailCorridorZ = 255f, RootTrailGapHalf = 12f;
        /// <summary>Rampa de raízes (vm_green_stairs reparada, 3,4 × 9 m): escala vertical, afundamento e meio-comprimento.</summary>
        public const float RampScaleY = 1.2f, RampSinkY = -1.63f, RampHalfLen = 4.5f, RampHighOffset = 4.0f;

        /// <summary>Distância (m) ao longo da trilha de raízes onde ela cruza o corredor z=255.</summary>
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
