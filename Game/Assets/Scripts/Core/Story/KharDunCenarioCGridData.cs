using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Story
{
    public enum KharDunCenarioCTileKind
    {
        CavernRock = 0,         // Parede/rocha profunda da caverna (não-andável, altura 4..7)
        EntryPortal = 1,        // Entrada Leste (chegada pelo Portal Oculto do Cenário B)
        CidadeDoKoor = 2,       // Zona segura "Cidade do Koor" (Abrigo das Crias/Feridos + O Anão Comerciante)
        Corridor = 3,           // Corredores subterrâneos do loop superior, inferior e atalho sul
        EncounterArena = 4,     // Arenas táticas dos 5 encontros comuns (triângulos E1..E5)
        ChestPocket = 5,        // Bolsos dos 2 baús (Norte e Sul)
        MiniBossArena = 6,      // Arena da Estrela (Portão Oeste antes da câmara do BOSS)
        BossArena = 7,          // Grande Câmara Vertical do BOSS a Oeste (Colosso Subterrâneo)
        MagmaRift = 8,          // Fenda de Magma na borda oeste/sudoeste (para onde rola o fragmento de cristal!)
        CollapsingGallery = 9   // Galeria lateral que começa a desabar durante o tremor (ameaça a Cidade do Koor)
    }

    public enum KharDunCenarioCSocketCategory
    {
        EntryPortal = 0,
        PlayerSpawn = 1,
        PartnerSpawn = 2,
        DwarfMerchantNpc = 3,
        KorrShelter = 4,
        Checkpoint = 5,
        EncounterEnemy = 6,
        TreasureChest = 7,
        MiniBoss = 8,
        FinalBoss = 9,
        MagmaRiftCrystal = 10,
        CollapsingGalleryTrigger = 11
    }

    public sealed class KharDunCenarioCSocketDef
    {
        public string Name;
        public KharDunCenarioCSocketCategory Category;
        public int GridX;
        public int GridY;
        public float YawDegrees;
        public int SuggestedEnemyLevel;
        public string SuggestedAssetId;
        public string Notes;
    }

    /// <summary>
    /// Planta mestre determinística 60×44 do Cenário C de Khar-Dûn ("Cidade do Koor & Covil do Colosso Subterrâneo"):
    /// - 1 tile = 1,6 m | 1 degrau = 0,45 m | Mapa total = 96,0 m × 70,4 m.
    /// - Eixo X = oeste -> leste (0..59). Eixo Y = norte -> sul (0..43).
    /// - Segue fielmente o esboço do Mayke e o texto narrativo do 3º e último mapa da 1ª fase:
    ///   * Leste (direita): Portal de entrada vindo do Cenário B -> bifurcação para Cidade do Koor (sul) e cavernas (noroeste).
    ///   * Sudeste (área vermelha): "Cidade do Koor" — zona segura com o Abrigo das Crias e Feridos da Tribo de Korr
    ///     e "O Anão" (1º NPC comerciante: compra/vende itens, 5× Poção de Vida e 5× Poção de Mana por +50% do preço!).
    ///   * Centro: Loop Superior e Loop Inferior contornando o grande pilar rochoso central, com 5 encontros (triângulos E1..E5)
    ///     e 2 baús (quadrados Norte e Sul), além do atalho diagonal conectando a Cidade do Koor ao cruzamento sul (E5).
    ///   * Oeste (portão): Mini-Chefe (estrela) guardando a entrada da câmara final.
    ///   * Extremo Oeste (vertical): Grande arena "BOSS" do Colosso Subterrâneo (Lv. 6), com a Fenda de Magma
    ///     (fragmento de cristal do núcleo da nave) e a Galeria Lateral Desabando rumo ao abrigo de Korr!
    /// </summary>
    public sealed class KharDunCenarioCGridData
    {
        public const int Width = 60;
        public const int Height = 44;
        public const float TileSizeMeters = 1.6f;
        public const float HeightStepMeters = 0.45f;

        /// <summary>Contagem de tiles BossArena na planta original (x 4..10, y 9..36 + ligação). Usada nos testes de expansão.</summary>
        public const int LegacyBossArenaTileCount = 201;

        // Portão de 1 tile entre o vestíbulo e a câmara (barreira fecha aqui).
        public const int GateMinX = 16;
        public const int GateMaxX = 16;
        public const int GateMinY = 16;
        public const int GateMaxY = 19;

        // Segundo acesso à câmara: a boca da Galeria Lateral (x=16, y=34..37). Sem fechá-la, a barreira do
        // portão principal seria contornável pelo corredor da galeria (e a luta teria duas portas abertas).
        public const int GateBMinX = 16;
        public const int GateBMaxX = 16;
        public const int GateBMinY = 34;
        public const int GateBMaxY = 37;

        /// <summary>Quantidade de acessos à câmara que a barreira de luta sela.</summary>
        public const int BossArenaGateCount = 2;

        /// <summary>Retângulo (em tiles) do acesso <paramref name="index"/> (0 = portão do vestíbulo, 1 = boca da galeria).</summary>
        public static void GetBossArenaGate(int index, out int minX, out int minY, out int maxX, out int maxY)
        {
            if (index == 0) { minX = GateMinX; minY = GateMinY; maxX = GateMaxX; maxY = GateMaxY; }
            else { minX = GateBMinX; minY = GateBMinY; maxX = GateBMaxX; maxY = GateBMaxY; }
        }

        public static bool IsAnyBossArenaGateTile(int gx, int gy)
        {
            for (int i = 0; i < BossArenaGateCount; i++)
            {
                GetBossArenaGate(i, out var x0, out var y0, out var x1, out var y1);
                if (gx >= x0 && gx <= x1 && gy >= y0 && gy <= y1) return true;
            }
            return false;
        }

        public const int MinEnemyLevel = 4;
        public const int MaxNormalEnemyLevel = 5;
        public const int BossEnemyLevel = 6;

        public readonly KharDunCenarioCTileKind[,] Kinds = new KharDunCenarioCTileKind[Width, Height];
        public readonly int[,] ElevationSteps = new int[Width, Height];
        public readonly bool[,] Walkable = new bool[Width, Height];
        public readonly List<KharDunCenarioCSocketDef> Sockets = new List<KharDunCenarioCSocketDef>();

        public static float GridToWorldX(float gx) => (gx + 0.5f) * TileSizeMeters;
        public static float GridToWorldZ(float gy) => ((Height - 1) - gy + 0.5f) * TileSizeMeters;
        public static float StepToWorldY(int step) => step * HeightStepMeters;

        public float GetWorldYAt(int gx, int gy)
        {
            gx = Math.Max(0, Math.Min(Width - 1, gx));
            gy = Math.Max(0, Math.Min(Height - 1, gy));
            return StepToWorldY(ElevationSteps[gx, gy]);
        }

        public static KharDunCenarioCGridData Build()
        {
            var g = new KharDunCenarioCGridData();
            g.GenerateLayout();
            g.RegisterAllSockets();
            return g;
        }

        private void GenerateLayout()
        {
            // 0. Base inteira = rocha profunda não-andável (altura 5..7)
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                Kinds[x, y] = KharDunCenarioCTileKind.CavernRock;
                bool border = x <= 1 || x >= Width - 2 || y <= 1 || y >= Height - 2;
                ElevationSteps[x, y] = border ? 7 : 5 + ((x * 7 + y * 13) % 2);
                Walkable[x, y] = false;
            }

            // 1. Entrada Leste (Portal vindo do Cenário B): x 49..56, y 15..20
            CarveRect(49, 15, 56, 20, KharDunCenarioCTileKind.EntryPortal, 1);

            // 2. Bifurcação logo após a entrada: x 43..49, y 14..21
            CarveRect(43, 14, 49, 21, KharDunCenarioCTileKind.Corridor, 1);

            // 2a. Acesso Sul da bifurcação para a "Cidade do Koor" (curva sudeste do esboço)
            CarvePath(45, 20, 43, 27, 2, KharDunCenarioCTileKind.Corridor, 1);

            // 3. "Cidade do Koor" (área segura vermelha no sudeste: x 27..47, y 26..39)
            CarveRect(27, 27, 46, 38, KharDunCenarioCTileKind.CidadeDoKoor, 1);
            CarveRect(33, 25, 44, 27, KharDunCenarioCTileKind.CidadeDoKoor, 1); // curva superior da área vermelha
            // Plataforma levemente elevada da barraca do Anão & abrigo das crias
            CarveRect(34, 30, 41, 35, KharDunCenarioCTileKind.CidadeDoKoor, 2);

            // 4. Corredor Nordeste saindo da bifurcação para Oeste (E1 e E2)
            CarvePath(44, 16, 39, 14, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(36, 11, 42, 17, 1, 2); // Encontro E1 (triângulo leste)

            CarvePath(36, 14, 33, 13, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(30, 10, 36, 16, 1, 2); // Encontro E2 (triângulo bifurcação do loop)

            // 5. Loop Superior (Norte do pilar rochoso central)
            CarvePath(31, 11, 26, 9, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(23, 6, 29, 12, 1, 2); // Encontro E3 (triângulo topo)
            CarvePath(23, 9, 20, 14, 2, KharDunCenarioCTileKind.Corridor, 1);

            // 5a. Baú Norte (quadrado acima do loop superior: x 19..23, y 3..7)
            CarveRect(19, 3, 23, 7, KharDunCenarioCTileKind.ChestPocket, 2);
            CarveRect(20, 7, 22, 9, KharDunCenarioCTileKind.Corridor, 1);

            // 6. Loop Inferior (Sul do pilar rochoso central)
            CarvePath(32, 15, 29, 22, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(25, 19, 31, 25, 1, 2); // Encontro E4 (triângulo curva inferior direita)
            CarvePath(26, 23, 22, 24, 2, KharDunCenarioCTileKind.Corridor, 1);
            CarveArena(18, 21, 25, 28, 1, 2); // Encontro E5 (triângulo cruzamento sul)

            // 6a. Passagem diagonal ligando Cruzamento Sul (E5) à Cidade do Koor (igual ao esboço!)
            CarvePath(23, 26, 29, 31, 2, KharDunCenarioCTileKind.Corridor, 1);

            // 6b. Corredor Sul sem saída para o Baú Sul (quadrado inferior: x 18..22, y 28..37)
            CarveRect(18, 28, 21, 37, KharDunCenarioCTileKind.Corridor, 1);
            CarveRect(19, 33, 23, 36, KharDunCenarioCTileKind.ChestPocket, 2);

            // 6c. Subida do Cruzamento Sul (E5) para o vestíbulo do Mini-Chefe (leste da arena ampliada)
            CarvePath(19, 22, 20, 20, 2, KharDunCenarioCTileKind.Corridor, 1);

            // 7. Vestíbulo do Mini-Chefe (estrela), FORA da câmara do Boss, a leste da entrada.
            CarveRect(17, 13, 22, 20, KharDunCenarioCTileKind.MiniBossArena, 1);
            CarveRect(18, 15, 21, 18, KharDunCenarioCTileKind.MiniBossArena, 2);

            // 8. Grande Câmara do BOSS ampliada ao máximo do setor oeste (x 1..15, y 1..42).
            CarveRect(1, 1, 15, 42, KharDunCenarioCTileKind.BossArena, 1);
            CarveRect(4, 15, 13, 27, KharDunCenarioCTileKind.BossArena, 2); // plataforma central ampliada
            CarveRect(3, 5, 9, 12, KharDunCenarioCTileKind.BossArena, 0);   // degraus tático norte
            CarveRect(3, 30, 9, 38, KharDunCenarioCTileKind.BossArena, 0);  // degraus tático sul

            // Portão de 1 tile (x=16, y=16..19) entre vestíbulo e câmara — aqui fecha a barreira.
            CarveRect(GateMinX, GateMinY, GateMaxX, GateMaxY, KharDunCenarioCTileKind.MiniBossArena, 1);

            // 9. Fenda de Magma na borda oeste extrema (pit estreito x=1, liberando mais área útil de combate)
            CarveRect(1, 32, 1, 38, KharDunCenarioCTileKind.MagmaRift, -3, walkable: false);

            // 10. Galeria Lateral Desabando (leste/sudeste da arena, rumo ao abrigo de Korr — fora da luta)
            CarvePath(16, 35, 26, 35, 1, KharDunCenarioCTileKind.CollapsingGallery, 1);
            CarveRect(16, 34, 21, 37, KharDunCenarioCTileKind.CollapsingGallery, 1);
            // O raio do CarvePath vazava 1 tile da galeria para dentro da câmara (x=15): devolve à arena,
            // para que a boca da galeria seja exatamente a coluna x=16 (GateB) e a barreira a sele de ponta a ponta.
            CarveRect(GateBMinX - 1, GateBMinY, GateBMinX - 1, GateBMaxY, KharDunCenarioCTileKind.BossArena, 1);
        }

        private void CarveRect(int x0, int y0, int x1, int y1, KharDunCenarioCTileKind kind, int elev, bool walkable = true)
        {
            for (int x = Math.Max(1, x0); x <= Math.Min(Width - 2, x1); x++)
            for (int y = Math.Max(1, y0); y <= Math.Min(Height - 2, y1); y++)
            {
                Kinds[x, y] = kind;
                ElevationSteps[x, y] = elev;
                Walkable[x, y] = walkable;
            }
        }

        private void CarveArena(int x0, int y0, int x1, int y1, int baseElev, int highElev)
        {
            CarveRect(x0, y0, x1, y1, KharDunCenarioCTileKind.EncounterArena, baseElev);
            int mx = (x0 + x1) / 2;
            int my = (y0 + y1) / 2;
            CarveRect(mx - 1, my - 1, mx + 1, my, KharDunCenarioCTileKind.EncounterArena, highElev);
        }

        private void CarvePath(int x0, int y0, int x1, int y1, int halfWidth, KharDunCenarioCTileKind kind, int elev)
        {
            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            if (steps == 0)
            {
                CarveRect(x0 - halfWidth, y0 - halfWidth, x0 + halfWidth, y0 + halfWidth, kind, elev);
                return;
            }

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int cx = (int)Math.Round(x0 + (x1 - x0) * t);
                int cy = (int)Math.Round(y0 + (y1 - y0) * t);
                CarveRect(cx - halfWidth, cy - halfWidth, cx + halfWidth, cy + halfWidth, kind, elev);
            }
        }

        private void RegisterAllSockets()
        {
            // Entrada Leste (vindo do Portal Oculto do Cenário B)
            AddSocket("Socket_EntryPortal_FromCenarioB", KharDunCenarioCSocketCategory.EntryPortal, 55, 17, -90f, 0,
                "cave_entrance_arch_khardun", "Chegada do Portal Oculto do Cenário B.");
            AddSocket("Socket_PlayerSpawn_CenarioC", KharDunCenarioCSocketCategory.PlayerSpawn, 52, 17, -90f, 0,
                "Hero_Spawn", "Ponto inicial do herói no Cenário C.");
            AddSocket("Socket_PartnerSpawn_CenarioC", KharDunCenarioCSocketCategory.PartnerSpawn, 51, 19, -90f, 0,
                "Partner_01_Spawn", "1º parceiro já integrado ao grupo na Cidade do Koor.");

            // Cidade do Koor (Zona Segura — O Anão Comerciante + Abrigo + Checkpoint)
            AddSocket("Socket_NPC_DwarfMerchant", KharDunCenarioCSocketCategory.DwarfMerchantNpc, 37, 32, 0f, 0,
                "npc_koor_dwarf_merchant", "O Anão: 1º NPC que compra e vende itens. Estoque limitado: 5× Poção de Vida + 5× Poção de Mana (+50% mais caro!).");
            AddSocket("Socket_Checkpoint_CidadeKoor", KharDunCenarioCSocketCategory.Checkpoint, 42, 30, 0f, 0,
                "checkpoint_crystal_cube", "Checkpoint da Cidade do Koor — salva progresso e restaura HP/MP.");
            AddSocket("Socket_KorrShelter_CriasEFeridos", KharDunCenarioCSocketCategory.KorrShelter, 32, 35, -90f, 0,
                "camp_shelter_cube", "Abrigo das crias e feridos da tribo de Korr — ameaçado pelo desabamento quando o Colosso desperta.");

            // 5 Encontros Comuns (Triângulos E1..E5 — Lv. 4..5)
            AddEncounterGroup("E1", 39, 14, 4);
            AddEncounterGroup("E2", 33, 13, 4);
            AddEncounterGroup("E3", 26, 9, 5);
            AddEncounterGroup("E4", 28, 22, 4);
            AddEncounterGroup("E5", 21, 24, 5);

            // 2 Baús do Tesouro (Quadrados Norte e Sul).
            // Yaw automático: a frente (fechadura/abertura) olha para o lado andável voltado à câmera (sem ficar invertido).
            AddSocket("Socket_Chest_C_North", KharDunCenarioCSocketCategory.TreasureChest, 21, 5, ChestYaw(21, 5), 0,
                "chest_cube", "Baú Norte no bolso acima do loop superior (abre 1 vez). Frente para o sul.");
            AddSocket("Socket_Chest_C_South", KharDunCenarioCSocketCategory.TreasureChest, 21, 34, ChestYaw(21, 34), 0,
                "chest_cube", "Baú Sul abaixo do cruzamento E5 (abre 1 vez). Frente para o sul/câmera.");

            // GENERAL (Estrela no Portão Oeste — Lv. 5): Colosso de Pedra da Crosta (luta bem mais hard + drops superiores!)
            AddSocket("Socket_MiniBoss_C_Gate", KharDunCenarioCSocketCategory.MiniBoss, 20, 17, 90f, 5,
                "monster_colosso_pedra_general", "GENERAL (Patente General · Lv. 5): Colosso de Pedra da Crosta guardando o acesso oeste para a Câmara do BOSS (drops melhores, não renasce).");

            // GENERAL DA CAVERNA (Loop Superior — Lv. 5): Escaravelho Ósseo da Crosta (mob da caverna mais forte que os comuns, patente General!)
            AddSocket("Socket_MiniBoss_C_Scarab", KharDunCenarioCSocketCategory.MiniBoss, 26, 9, 135f, 5,
                "monster_escaravelho_general", "GENERAL (Patente General · Lv. 5): Escaravelho Ósseo da Crosta guardando o loop superior das galerias da caverna (mais forte que os monstros tradicionais + drops de General).");

            // Portão / Entrada do BOSS — Auto-Checkpoint obrigatório ao entrar no Boss (não sobrescreve os 4 slots manuais!)
            AddSocket("Socket_Checkpoint_BossEntry", KharDunCenarioCSocketCategory.Checkpoint, 18, 16, -90f, 0,
                "checkpoint_boss_entry_auto", "Auto-Checkpoint FORA da câmara do BOSS (vestíbulo da entrada). Se morrer no Boss ou estourar os 7s da decisão, renasce aqui — nunca dentro da luta.");

            // Câmara Vertical do BOSS ÚNICO (Extremo Oeste) — centro da arena ampliada
            AddSocket("Socket_Boss_ColossoSubterraneo", KharDunCenarioCSocketCategory.FinalBoss, 8, 21, 90f, BossEnemyLevel,
                "boss_colosso_caranguejo_cosmico", "BOSS ÚNICO DA 1ª FASE (Lv. 6): Colosso Caranguejo Cósmico das Espadas (meio biológico, meio cristal).");
            AddSocket("Socket_MagmaRift_CrystalDrop", KharDunCenarioCSocketCategory.MagmaRiftCrystal, 2, 32, 90f, 0,
                "cristal_destino_02", "Fenda de Magma: para onde rola o fragmento de cristal indispensável para o núcleo da nave.");
            AddSocket("Socket_CollapsingGallery_Korr", KharDunCenarioCSocketCategory.CollapsingGalleryTrigger, 18, 35, 90f, 0,
                "collapsing_gallery_trigger", "Galeria lateral que começa a desabar durante o tremor — ligada ao abrigo das crias e feridos da tribo de Korr!");
        }

        private void AddEncounterGroup(string tag, int cx, int cy, int baseLevel)
        {
            AddSocket($"Socket_Encounter_{tag}_Enemy_01", KharDunCenarioCSocketCategory.EncounterEnemy, cx - 1, cy, 90f, baseLevel,
                "monster_devorador_crosta", $"Encontro {tag} — inimigo 1 (Lv.{baseLevel}).");
            AddSocket($"Socket_Encounter_{tag}_Enemy_02", KharDunCenarioCSocketCategory.EncounterEnemy, cx + 1, cy - 1, 90f, baseLevel,
                "khardun_scout_strong", $"Encontro {tag} — inimigo 2 (Lv.{baseLevel}).");
            AddSocket($"Socket_Encounter_{tag}_Enemy_03", KharDunCenarioCSocketCategory.EncounterEnemy, cx + 1, cy + 1, 90f, Math.Min(MaxNormalEnemyLevel, baseLevel + 1),
                "monster_besta_crosta", $"Encontro {tag} — inimigo 3 (Lv.{Math.Min(MaxNormalEnemyLevel, baseLevel + 1)}).");
        }

        private float ChestYaw(int gx, int gy)
            => TreasureChestApproachFacing.ComputeYawDegrees(Walkable, Width, Height, gx, gy);

                private void AddSocket(string name, KharDunCenarioCSocketCategory cat, int gx, int gy, float yaw, int enemyLv, string assetId, string notes)
        {
            Sockets.Add(new KharDunCenarioCSocketDef
            {
                Name = name,
                Category = cat,
                GridX = gx,
                GridY = gy,
                YawDegrees = yaw,
                SuggestedEnemyLevel = enemyLv,
                SuggestedAssetId = assetId,
                Notes = notes
            });
        }

        public bool IsReachable(int startX, int startY, int goalX, int goalY)
        {
            if (startX < 0 || startX >= Width || startY < 0 || startY >= Height) return false;
            if (goalX < 0 || goalX >= Width || goalY < 0 || goalY >= Height) return false;
            if (!Walkable[startX, startY] || !Walkable[goalX, goalY]) return false;

            var visited = new bool[Width, Height];
            var q = new Queue<(int x, int y)>();
            visited[startX, startY] = true;
            q.Enqueue((startX, startY));
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                if (x == goalX && y == goalY) return true;
                for (int i = 0; i < 4; i++)
                {
                    int nx = x + dx[i];
                    int ny = y + dy[i];
                    if (nx < 0 || nx >= Width || ny < 0 || ny >= Height) continue;
                    if (visited[nx, ny] || !Walkable[nx, ny]) continue;
                    visited[nx, ny] = true;
                    q.Enqueue((nx, ny));
                }
            }
            return false;
        }

        public KharDunCenarioCSocketDef FindSocket(string name)
        {
            for (int i = 0; i < Sockets.Count; i++)
                if (Sockets[i] != null && string.Equals(Sockets[i].Name, name, StringComparison.Ordinal))
                    return Sockets[i];
            return null;
        }

        public bool InBounds(int gx, int gy) => gx >= 0 && gy >= 0 && gx < Width && gy < Height;

        public bool IsBossArenaTile(int gx, int gy) =>
            InBounds(gx, gy) && Kinds[gx, gy] == KharDunCenarioCTileKind.BossArena;

        public bool IsBossArenaGateTile(int gx, int gy) => IsAnyBossArenaGateTile(gx, gy);

        /// <summary>Célula da luta (chão da câmara ou a fenda de magma do bolso oeste). O portão e o vestíbulo ficam de fora.</summary>
        public bool IsBossFightCell(int gx, int gy)
        {
            if (!InBounds(gx, gy)) return false;
            var k = Kinds[gx, gy];
            if (k == KharDunCenarioCTileKind.BossArena) return true;
            return k == KharDunCenarioCTileKind.MagmaRift && gx <= 15;
        }

        public int CountTiles(KharDunCenarioCTileKind kind)
        {
            int n = 0;
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (Kinds[x, y] == kind) n++;
            return n;
        }

        public void GetBossArenaCellBounds(out int minX, out int minY, out int maxX, out int maxY)
        {
            minX = Width; minY = Height; maxX = -1; maxY = -1;
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                if (!IsBossArenaTile(x, y)) continue;
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
            }
        }

        /// <summary>AABB mundo da câmara (apenas tiles BossArena), para clamp da IA, câmera e telegraphs.</summary>
        public void GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ)
        {
            GetBossArenaCellBounds(out int gx0, out int gy0, out int gx1, out int gy1);
            minX = GridToWorldX(gx0) - TileSizeMeters * 0.5f;
            maxX = GridToWorldX(gx1) + TileSizeMeters * 0.5f;
            // Y de grid cresce para o sul; Z mundo é invertido.
            float zAtGy0 = GridToWorldZ(gy0);
            float zAtGy1 = GridToWorldZ(gy1);
            minZ = Math.Min(zAtGy0, zAtGy1) - TileSizeMeters * 0.5f;
            maxZ = Math.Max(zAtGy0, zAtGy1) + TileSizeMeters * 0.5f;
        }

        public static bool TryWorldToCell(float wx, float wz, out int gx, out int gy)
        {
            gx = (int)Math.Floor(wx / TileSizeMeters);
            gy = (Height - 1) - (int)Math.Floor(wz / TileSizeMeters);
            return gx >= 0 && gy >= 0 && gx < Width && gy < Height;
        }

        /// <summary>Tile que, na planta antiga, já era chão (não precisa de piso gerado em runtime).</summary>
        public static bool WasLegacyWestWalkable(int x, int y)
        {
            // Câmara antiga x 4..10, y 9..36 + ligação 9..11, 12..16
            if (x >= 4 && x <= 10 && y >= 9 && y <= 36) return true;
            if (x >= 9 && x <= 11 && y >= 12 && y <= 16) return true;
            // Mini-chefe antigo x 10..16, y 10..17
            if (x >= 10 && x <= 16 && y >= 10 && y <= 17) return true;
            // Galeria antiga
            if (x >= 10 && x <= 16 && y >= 33 && y <= 37) return true;
            return false;
        }
    }
}
