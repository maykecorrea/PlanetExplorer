using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Story
{
    public enum KharDunTileKind
    {
        CliffRock = 0,       // Massa de rocha / penhasco não-andável (altura 3..6 degraus)
        WestCrater = 1,      // Zona oeste da nave caída
        WestCamp = 2,        // Acampamento seguro (14 dias)
        Bifurcation = 3,     // Separação dos 3 caminhos (x 12..16, y 18..24)
        PathNorth = 4,       // Caminho de cima
        PathMid = 5,         // Caminho do meio
        PathSouth = 6,       // Caminho de baixo
        ArenaEncounter = 7,  // Arena de encontro comum (triângulo, 10x8)
        ArenaMiniBoss = 8,   // Arena de mini-chefe (estrela, 10x8)
        ChestPocket = 9,     // Bolso sem saída do baú (quadrado)
        EastJunction = 10,   // Junção leste (x 58..63, y 17..25)
        EastCaveArea = 11,   // Área entrada da caverna (x 62..71, y 6..19)
        EastPersonagem = 12  // Área do Personagem leste (x 62..71, y 21..33)
    }

    public enum KharDunBiomeZone
    {
        DefaultDunes = 0,
        CrashSite = 1,
        Oasis = 2,              // Oásis da Miragem (água, palmeiras, pedras) — Sapos Autômatos & Ave Relojoeira
        HostileGarden = 3,      // Jardim Hostil (flora/raízes) — Planta Carnívora & Escorpião de Cristal
        SporeGrove = 4,         // Clareira de Esporos (gruta úmida) — Golem-Cogumelo
        CrystalSpires = 5,      // Pináculos de Cristal (platô circular) — Vespa Mecânica & Dragãozinho de Cristal
        CosmicRuins = 6,        // Praça do Obelisco Cósmico (ruínas circulares) — Olho Cósmico & Cavaleiro Espectral
        BrokenBastion = 7,      // Bastião Quebrado (fortaleza arruinada) — Juggernaut Blindado
        Quarry = 8,             // Pedreira do General (pedra cortada, blocos, andaimes) — General Dragão de 3 Cabeças Lv. 7
        EastCavernApproach = 9  // Aproximação Leste (Entrada da Caverna & Pico de Valerius)
    }

    public enum KharDunSocketCategory
    {
        PlayerSpawn = 0,
        CrashedShip = 1,
        CampProp = 2,
        Wreckage = 3,
        EncounterEnemy = 4,
        MiniBoss = 5,
        Chest = 6,
        Checkpoint = 7,
        CaveEntrance = 8,
        CaveTrigger = 9,
        PersonagemLeste = 10
    }

    public sealed class KharDunSocketDef
    {
        public string Name;
        public KharDunSocketCategory Category;
        public int GridX;
        public int GridY;
        public float YawDegrees;
        public int SuggestedEnemyLevel; // Cenário A = Lv. 1..7 (por profundidade) | Cenário B = Lv. 8..13 (Guerra dos Pilares)
        public string SuggestedEnemyAssetId;
        public string Notes;
    }

    public sealed class KharDunArenaBounds
    {
        public string ArenaId;
        public bool IsMiniBoss;
        public int MinX, MaxX, MinY, MaxY;
        public int MinEnemyLevel;
        public int MaxEnemyLevel;
    }

    /// <summary>
    /// Planta mestre determinística 72×44 do Cenário A de Khar-Dûn ("A Cratera da Nave"):
    /// - 1 tile = 3,2 m (v2 ampliada; era 1,6 m) | 1 degrau de altura = 0,45 m | Mapa total = 230,4 m × 140,8 m.
    /// - Eixo X = oeste -> leste (0..71). Eixo Y = norte -> sul (0..43).
    /// - Progressão de nível por profundidade (MapDepthLevelRules): Cenário A = Lv. 1..7 (quanto mais para dentro, maior o nível) | Cenário B = Lv. 8..13.
    /// - Alturas andáveis: 0..3 (com >= 2 níveis táticos em TODA arena).
    /// - Massas de rocha entre caminhos: não-andáveis, altura 3..6 degraus.
    /// </summary>
    public sealed class KharDunCenarioAGridData
    {
        public const int Width = 72;
        public const int Height = 44;
        /// <summary>Zona A v2 (deserto seco ampliado): tile de 3,2 m = 4× a área andável da planta 72×44 original (1,6 m).
        /// O alcance de skills NÃO depende disto (ver SkillDeliveryRules.TileMeters = 1,6 m).</summary>
        public const float TileSizeMeters = 3.2f;
        public const float HeightStepMeters = 0.45f;

        // Faixas oficiais de nível vinculadas por cenário e escaladas por profundidade (MapDepthLevelRules)
        public const int CenarioAMinEnemyLevel = MapDepthLevelRules.CenarioAMinLevel; // 1
        public const int CenarioAMaxEnemyLevel = MapDepthLevelRules.CenarioAMaxLevel; // 7
        public const int CenarioBMinEnemyLevel = MapDepthLevelRules.CenarioBMinLevel; // 8
        public const int CenarioBMaxEnemyLevel = MapDepthLevelRules.CenarioBMaxLevel; // 13

        public readonly KharDunTileKind[,] Kinds = new KharDunTileKind[Width, Height];
        public readonly int[,] ElevationSteps = new int[Width, Height];
        public readonly bool[,] Walkable = new bool[Width, Height];
        public readonly KharDunBiomeZone[,] Biomes = new KharDunBiomeZone[Width, Height];
        public readonly bool[,] WaterTiles = new bool[Width, Height];
        public readonly List<KharDunSocketDef> Sockets = new List<KharDunSocketDef>();
        public readonly List<KharDunArenaBounds> Arenas = new List<KharDunArenaBounds>();

        public static float GridToWorldX(float gx) => (gx + 0.5f) * TileSizeMeters;
        public static float GridToWorldZ(float gy) => ((Height - 1) - gy + 0.5f) * TileSizeMeters;
        public static float StepToWorldY(int step) => step * HeightStepMeters;

        public float GetWorldYAt(int gx, int gy)
        {
            gx = Math.Max(0, Math.Min(Width - 1, gx));
            gy = Math.Max(0, Math.Min(Height - 1, gy));
            return StepToWorldY(ElevationSteps[gx, gy]);
        }

        public static KharDunCenarioAGridData Build()
        {
            var g = new KharDunCenarioAGridData();
            g.GenerateLayout();
            g.GenerateRockCliffsAndWalls();
            g.CarveValeriusMeditationHill();
            g.RegisterAllSockets();
            g.RegisterZoneAMonsterPacks();
            return g;
        }

        private void FillWalkable(int x0, int x1, int y0, int y1, KharDunTileKind kind, int elev)
        {
            x0 = Math.Max(1, x0); x1 = Math.Min(Width - 2, x1);
            y0 = Math.Max(1, y0); y1 = Math.Min(Height - 2, y1);
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                Kinds[x, y] = kind;
                ElevationSteps[x, y] = elev;
                Walkable[x, y] = true;
            }
        }


        private void FillCircleWalkable(int cx, int cy, float radius, KharDunTileKind kind, int elev, KharDunBiomeZone biome = KharDunBiomeZone.DefaultDunes)
        {
            int r = (int)Math.Ceiling(radius);
            float r2 = radius * radius;
            for (int x = Math.Max(1, cx - r); x <= Math.Min(Width - 2, cx + r); x++)
            for (int y = Math.Max(1, cy - r); y <= Math.Min(Height - 2, cy + r); y++)
            {
                float dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy <= r2)
                {
                    Kinds[x, y] = kind;
                    ElevationSteps[x, y] = elev;
                    Walkable[x, y] = true;
                    Biomes[x, y] = biome;
                }
            }
        }

        private void PaintBiomeRect(int x0, int x1, int y0, int y1, KharDunBiomeZone biome)
        {
            x0 = Math.Max(0, x0); x1 = Math.Min(Width - 1, x1);
            y0 = Math.Max(0, y0); y1 = Math.Min(Height - 1, y1);
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                Biomes[x, y] = biome;
        }

        private void PaintBiomeCircle(int cx, int cy, float radius, KharDunBiomeZone biome)
        {
            int r = (int)Math.Ceiling(radius);
            float r2 = radius * radius;
            for (int x = Math.Max(0, cx - r); x <= Math.Min(Width - 1, cx + r); x++)
            for (int y = Math.Max(0, cy - r); y <= Math.Min(Height - 1, cy + r); y++)
            {
                float dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy <= r2) Biomes[x, y] = biome;
            }
        }

        private void FillCurvedTrail(int x0, int y0, int x1, int y1, float bendX, float bendY, float halfWidth, KharDunTileKind kind, int elev, KharDunBiomeZone biome)
        {
            int steps = Math.Max(20, (Math.Abs(x1 - x0) + Math.Abs(y1 - y0)) * 3);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = 1f - t;
                float px = u * u * x0 + 2f * u * t * bendX + t * t * x1;
                float py = u * u * y0 + 2f * u * t * bendY + t * t * y1;
                FillCircleWalkable((int)Math.Round(px), (int)Math.Round(py), halfWidth, kind, elev, biome);
            }
        }

        private void CarveCircularLayoutAndBiomes()
        {
            // Pinta biomas base das zonas de história
            PaintBiomeRect(0, 15, 10, 34, KharDunBiomeZone.CrashSite);
            PaintBiomeRect(58, 71, 5, 34, KharDunBiomeZone.EastCavernApproach);

            // 1) OÁSIS DA MIRAGEM (Norte-Oeste: bacia circular ampla com lagoa turquesa rasa + margens de palmeiras)
            FillCircleWalkable(24, 7, 6.2f, KharDunTileKind.PathNorth, 1, KharDunBiomeZone.Oasis);
            FillCircleWalkable(24, 7, 3.6f, KharDunTileKind.PathNorth, 0, KharDunBiomeZone.Oasis);
            for (int x = 21; x <= 27; x++)
            for (int y = 5; y <= 9; y++)
            {
                float d2 = (x - 24f) * (x - 24f) + (y - 7f) * (y - 7f);
                if (d2 <= 8.5f) WaterTiles[x, y] = true; // água rasa andável do oásis
            }
            PaintBiomeCircle(24, 7, 8.5f, KharDunBiomeZone.Oasis);

            // 2) JARDIM HOSTIL (Oeste-Centro: clareira circular de transição com trilha curva subindo ao Oásis)
            FillCircleWalkable(21, 18, 5.2f, KharDunTileKind.PathMid, 1, KharDunBiomeZone.HostileGarden);
            FillCurvedTrail(15, 16, 20, 9, 14.5f, 11.5f, 2.2f, KharDunTileKind.PathNorth, 1, KharDunBiomeZone.HostileGarden);
            PaintBiomeCircle(21, 17, 7.2f, KharDunBiomeZone.HostileGarden);

            // 3) CLAREIRA DE ESPOROS (Sudoeste: bacia circular de cogumelos e raízes)
            FillCircleWalkable(21, 35, 6.0f, KharDunTileKind.PathSouth, 1, KharDunBiomeZone.SporeGrove);
            FillCurvedTrail(15, 25, 19, 34, 13.5f, 30.0f, 2.2f, KharDunTileKind.PathSouth, 1, KharDunBiomeZone.SporeGrove);
            PaintBiomeCircle(21, 35, 8.0f, KharDunBiomeZone.SporeGrove);

            // 4) PINÁCULOS DE CRISTAL (Centro: platô circular com conexões diagonais Norte<->Centro e Centro<->Sul)
            FillCircleWalkable(35, 21, 6.2f, KharDunTileKind.PathMid, 1, KharDunBiomeZone.CrystalSpires);
            // Conexão curva Centro <-> Sul passando por x=25..26 (mantém bloco de rocha em (32,29) intocado!)
            FillCurvedTrail(26, 23, 25, 34, 24.5f, 28.5f, 2.0f, KharDunTileKind.PathMid, 1, KharDunBiomeZone.CrystalSpires);
            PaintBiomeCircle(35, 21, 7.5f, KharDunBiomeZone.CrystalSpires);

            // 5) PRAÇA DO OBELISCO CÓSMICO (Centro-Norte & Centro-Leste: 2 praças circulares conectadas)
            FillCircleWalkable(43, 8, 5.8f, KharDunTileKind.PathNorth, 1, KharDunBiomeZone.CosmicRuins);
            FillCircleWalkable(49, 20, 5.5f, KharDunTileKind.PathMid, 2, KharDunBiomeZone.CosmicRuins);
            // Trilha curva ligando Praça Norte (43,8) à Praça Leste (49,20) — mantém bloco de rocha em (28,13) intocado!
            FillCurvedTrail(44, 10, 48, 18, 46.5f, 14.0f, 2.2f, KharDunTileKind.PathNorth, 1, KharDunBiomeZone.CosmicRuins);
            PaintBiomeCircle(45, 13, 8.5f, KharDunBiomeZone.CosmicRuins);

            // 6) BASTIÃO QUEBRADO (Sul-Centro: arena circular fortificada antes da Pedreira)
            FillCircleWalkable(39, 37, 5.6f, KharDunTileKind.PathSouth, 1, KharDunBiomeZone.BrokenBastion);
            PaintBiomeCircle(39, 37, 7.2f, KharDunBiomeZone.BrokenBastion);

            // 7) PEDREIRA DO GENERAL (Extremo Sul-Leste: grande arena circular escavada em degraus para o Dragão de 3 Cabeças Lv. 7!)
            FillCircleWalkable(53, 36, 6.8f, KharDunTileKind.ArenaMiniBoss, 1, KharDunBiomeZone.Quarry);
            FillCircleWalkable(53, 36, 4.2f, KharDunTileKind.ArenaMiniBoss, 2, KharDunBiomeZone.Quarry);
            // Rampa suave da Pedreira rumo à Junção Leste
            FillCurvedTrail(56, 33, 59, 24, 58.5f, 28.5f, 2.3f, KharDunTileKind.PathSouth, 2, KharDunBiomeZone.Quarry);
            PaintBiomeCircle(53, 36, 9.0f, KharDunBiomeZone.Quarry);

            RestoreArenaTacticalElevation();

            // Re-garante as duas massas de rocha de referência (28,13) e (32,29) como penhasco não-andável
            Walkable[28, 13] = false; Kinds[28, 13] = KharDunTileKind.CliffRock; ElevationSteps[28, 13] = 5;
            Walkable[32, 29] = false; Kinds[32, 29] = KharDunTileKind.CliffRock; ElevationSteps[32, 29] = 5;
        }

        private void RestoreArenaTacticalElevation()
        {
            RaiseTacticalPlatform(15, 20, 3, 6, 2);
            RaiseTacticalPlatform(35, 42, 1, 4, 2);
            RaiseTacticalPlatform(37, 41, 1, 2, 3);
            RaiseTacticalPlatform(22, 26, 17, 19, 2);
            RaiseTacticalPlatform(32, 36, 22, 24, 2);
            RaiseTacticalPlatform(41, 46, 17, 19, 2);
            RaiseTacticalPlatform(45, 47, 18, 23, 2);
            RaiseTacticalPlatform(51, 55, 17, 19, 3);
            RaiseTacticalPlatform(14, 17, 30, 34, 2);
            RaiseTacticalPlatform(27, 31, 38, 42, 0);
            RaiseTacticalPlatform(37, 42, 34, 36, 2);
            RaiseTacticalPlatform(52, 57, 35, 41, 2);
            RaiseTacticalPlatform(54, 57, 39, 42, 3);
            // Transições suaves de 1 degrau (0,45 m): remove paredões invisíveis em cima de rampas contínuas do terreno.
            // MiniBoss_B / Pedreira SE (53,42)->(54,42) e leste (58,39..40)->(57,39..40), MiniBoss_M oeste (50,17..18)->(51,17..18) e C1 (21,6)->(20,6).
            RaiseTacticalPlatform(53, 53, 42, 42, 2);
            RaiseTacticalPlatform(58, 58, 39, 40, 2);
            RaiseTacticalPlatform(50, 50, 17, 18, 2);
            RaiseTacticalPlatform(21, 21, 6, 6, 1);
        }

        private void RaiseTacticalPlatform(int x0, int x1, int y0, int y1, int elev)
        {
            x0 = Math.Max(1, x0); x1 = Math.Min(Width - 2, x1);
            y0 = Math.Max(1, y0); y1 = Math.Min(Height - 2, y1);
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                if (!Walkable[x, y]) continue;
                ElevationSteps[x, y] = elev;
            }
        }

        private void RegisterArena(string id, bool isMiniBoss, int x0, int x1, int y0, int y1, int baseElev, int minLv = 1, int maxLv = 2)
        {
            FillWalkable(x0, x1, y0, y1, isMiniBoss ? KharDunTileKind.ArenaMiniBoss : KharDunTileKind.ArenaEncounter, baseElev);
            Arenas.Add(new KharDunArenaBounds
            {
                ArenaId = id, IsMiniBoss = isMiniBoss,
                MinX = x0, MaxX = x1, MinY = y0, MaxY = y1,
                MinEnemyLevel = minLv, MaxEnemyLevel = maxLv
            });
        }

        private void GenerateLayout()
        {
            // Inicializa tudo como massa de rocha não-andável
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                Kinds[x, y] = KharDunTileKind.CliffRock;
                ElevationSteps[x, y] = 5;
                Walkable[x, y] = false;
            }

            // ==================== 3.1 ZONA OESTE: NAVE & ACAMPAMENTO (x 0..14) ====================
            // Cratera da nave caída (x 1..13, y 11..22) — nível 0 no fundo da cratera, borda nível 1
            FillWalkable(1, 13, 11, 22, KharDunTileKind.WestCrater, 0);
            RaiseTacticalPlatform(10, 13, 18, 22, 1); // Borda suave saindo do PlayerSpawn para a bifurcação

            // Acampamento ao sul da nave (x 1..11, y 23..33) — nível 1 seguro
            FillWalkable(1, 11, 23, 33, KharDunTileKind.WestCamp, 1);
            RaiseTacticalPlatform(1, 10, 22, 23, 1); // Passagem suave nível 0->1 entre cratera e acampamento

            // Bifurcação dos 3 caminhos (x 12..16, y 18..24) — nível 1
            FillWalkable(12, 16, 18, 24, KharDunTileKind.Bifurcation, 1);

            // ==================== 3.2 CAMINHO DE CIMA (NORTE) ====================
            // Subida da bifurcação até y 3..9 (largura 5 tiles: x 13..17)
            FillWalkable(13, 17, 10, 18, KharDunTileKind.PathNorth, 1);

            // Encontro C1 (triângulo): arena em x 15..25, y 3..11 (11×9 tiles, níveis 1 e 2) — Lv. 1..2
            RegisterArena("C1", false, 15, 25, 3, 11, 1, 1, 2);
            RaiseTacticalPlatform(15, 20, 3, 6, 2); // Plataforma alta tática noroeste (+1 degrau)

            // Corredor norte C1 -> Mini Chefe C (largura 6 tiles: y 3..8)
            FillWalkable(25, 34, 3, 8, KharDunTileKind.PathNorth, 1);

            // Mini Chefe C (estrela): arena em x 33..43, y 1..9 (11×9 tiles, níveis 1, 2 e 3) — Lv. 4 (General)
            RegisterArena("MiniBoss_C", true, 33, 43, 1, 9, 1, 4, 4);
            RaiseTacticalPlatform(35, 42, 1, 4, 2);
            RaiseTacticalPlatform(37, 41, 1, 2, 3); // Platô de destaque do Mini Chefe C

            // Baú C (quadrado): bolso sem saída que desce do corredor em x 34..38, y 9..15
            FillWalkable(34, 38, 9, 15, KharDunTileKind.ChestPocket, 1);
            RaiseTacticalPlatform(35, 37, 13, 15, 2); // Degrau do altar do Baú C

            // Corredor leste após Mini Chefe C até x 58 (y 3..8, largura 6 tiles) + Checkpoint C em (52, 6)
            FillWalkable(43, 59, 3, 8, KharDunTileKind.PathNorth, 1);
            RaiseTacticalPlatform(50, 59, 3, 8, 2); // Sobe suavemente para nível 2 rumo ao Checkpoint C e Junção

            // Descida do caminho norte até a junção (x 56..61, y 8..18, largura 6 tiles)
            FillWalkable(56, 61, 8, 18, KharDunTileKind.PathNorth, 2);

            // ==================== 3.3 CAMINHO DO MEIO (CENTRAL — RETO E DIFÍCIL) ====================
            // Corredor reto x 14..60 em y 18..23 (largura 6 tiles)
            FillWalkable(14, 60, 18, 23, KharDunTileKind.PathMid, 1);

            // Encontro M1: arena x 20..28, y 17..24 (9×8 tiles, níveis 1 e 2) — Lv. 1
            RegisterArena("M1", false, 20, 28, 17, 24, 1, 1, 1);
            RaiseTacticalPlatform(22, 26, 17, 19, 2);

            // Encontro M2: arena x 30..38, y 17..24 (9×8 tiles, níveis 1 e 2) — Lv. 2
            RegisterArena("M2", false, 30, 38, 17, 24, 1, 2, 2);
            RaiseTacticalPlatform(32, 36, 22, 24, 2);

            // Encontro M3: arena x 39..47, y 17..24 (9×8 tiles, níveis 1 e 2) — Lv. 3
            RegisterArena("M3", false, 39, 47, 17, 24, 1, 3, 3);
            RaiseTacticalPlatform(41, 46, 17, 19, 2);
            RaiseTacticalPlatform(45, 47, 18, 23, 2); // Transição suave para nível 2 do Mini Chefe M

            // Mini Chefe M: arena x 48..56, y 17..24 (9×8 tiles, níveis 2 e 3) — Lv. 5 (General)
            RegisterArena("MiniBoss_M", true, 48, 56, 17, 24, 2, 5, 5);
            RaiseTacticalPlatform(51, 55, 17, 19, 3); // Elevação tática do Mini Chefe M

            // Baú M (quadrado): bolso sem saída que desce do corredor em x 50..53, y 23..29
            FillWalkable(50, 53, 24, 29, KharDunTileKind.ChestPocket, 2);
            RaiseTacticalPlatform(50, 53, 27, 29, 1); // Pequena depressão do baú M (1 degrau abaixo)

            // Conexão final do meio à junção (x 56..60, y 18..23, nível 2)
            FillWalkable(57, 60, 18, 23, KharDunTileKind.PathMid, 2);

            // ==================== 3.4 CAMINHO DE BAIXO (SUL) ====================
            // Descida da bifurcação (x 13..18, y 24..28)
            FillWalkable(13, 18, 24, 28, KharDunTileKind.PathSouth, 1);

            // Encontro B1: arena na descida em x 14..22, y 27..35 (9×9 tiles, níveis 1 e 2) — Lv. 1
            RegisterArena("B1", false, 14, 22, 27, 35, 1, 1, 1);
            RaiseTacticalPlatform(14, 17, 30, 34, 2);

            // Curva para leste (x 16..26, y 35..40, largura 6 tiles)
            FillWalkable(16, 26, 35, 40, KharDunTileKind.PathSouth, 1);

            // Encontro B2: arena em x 25..33, y 34..42 (9×9 tiles, níveis 0 e 1) — Lv. 2
            RegisterArena("B2", false, 25, 33, 34, 42, 1, 2, 2);
            RaiseTacticalPlatform(27, 31, 38, 42, 0); // Cratera rasa sul (desnível tático 0 vs 1!)

            // Passagem B2 -> B3 (x 33..36, y 35..41)
            FillWalkable(33, 36, 35, 41, KharDunTileKind.PathSouth, 1);

            // Encontro B3: arena em x 35..43, y 34..42 (9×9 tiles, níveis 1 e 2) — Lv. 3
            RegisterArena("B3", false, 35, 43, 34, 42, 1, 3, 3);
            RaiseTacticalPlatform(37, 42, 34, 36, 2);

            // Trecho do Checkpoint B (x 43..49, y 35..41, largura 6 tiles) — Checkpoint B em (47, 38)
            FillWalkable(43, 49, 35, 41, KharDunTileKind.PathSouth, 1);

            // Mini Chefe B: arena em x 49..57, y 34..42 (9×9 tiles, níveis 1, 2 e 3) — Lv. 5 (General)
            RegisterArena("MiniBoss_B", true, 49, 57, 34, 42, 1, 5, 5);
            RaiseTacticalPlatform(52, 57, 35, 41, 2);
            RaiseTacticalPlatform(54, 57, 39, 42, 3); // Topo rochoso do Mini Chefe B

            // Subida do sul até a junção (x 56..61, y 24..37, largura 6 tiles, nível 2)
            FillWalkable(56, 61, 24, 36, KharDunTileKind.PathSouth, 2);

            // ==================== 3.5 JUNÇÃO & ZONA LESTE (x 58..71) ====================
            // Junção dos 3 caminhos em x 58..63, y 17..25 (nível 2) — Checkpoint Junção em (60, 21)
            FillWalkable(58, 63, 17, 25, KharDunTileKind.EastJunction, 2);

            // Entrada da Caverna (nordeste): x 62..70, y 6..19 (conectada à junção, sobe para nível 3 no arco!)
            FillWalkable(62, 70, 6, 19, KharDunTileKind.EastCaveArea, 2);
            RaiseTacticalPlatform(64, 70, 6, 13, 3); // Patamar elevado do arco cave_entrance_arch_khardun

            // Área "Personagem" (sudeste): x 62..70, y 21..33 (colada na entrada da caverna e junção!)
            FillWalkable(62, 70, 21, 33, KharDunTileKind.EastPersonagem, 2);
            RaiseTacticalPlatform(64, 69, 25, 31, 1); // Pequena clareira rebaixada ao redor do Personagem Leste
            CarveCircularLayoutAndBiomes();
        }

        private void GenerateRockCliffsAndWalls()
        {
            // Calcula distância até o tile andável mais próximo para esculpir massas de rocha de 3 a 6 degraus
            // (bordas = 3..4 degraus; miolo entre caminhos e muralha externa = 5..6 degraus para fechar a visão!)
            int[,] dist = new int[Width, Height];
            var q = new Queue<(int x, int y)>();
            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                if (Walkable[x, y])
                {
                    dist[x, y] = 0;
                    q.Enqueue((x, y));
                }
                else
                {
                    dist[x, y] = 99;
                }
            }

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (q.Count > 0)
            {
                var (cx, cy) = q.Dequeue();
                int nd = dist[cx, cy] + 1;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d], ny = cy + dy[d];
                    if (nx < 0 || nx >= Width || ny < 0 || ny >= Height) continue;
                    if (dist[nx, ny] > nd)
                    {
                        dist[nx, ny] = nd;
                        q.Enqueue((nx, ny));
                    }
                }
            }

            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                if (Walkable[x, y]) continue;
                bool isOuterBorder = x == 0 || x == Width - 1 || y == 0 || y == Height - 1;
                int d = dist[x, y];
                int h = isOuterBorder ? 6 : Math.Min(6, Math.Max(3, 2 + d));
                // Pequena variação natural determinística entre 3 e 6 degraus
                if (!isOuterBorder && d >= 2)
                    h = Math.Min(6, Math.Max(4, h + (((x * 7 + y * 13) % 3) == 0 ? 1 : 0)));
                ElevationSteps[x, y] = h;
            }
        }

        // ==================== PICO DA MEDITAÇÃO DE VALERIUS KORR (Personagem Leste) ====================
        // Pico rochoso orgânico no canto sudeste da clareira (x 64..70, y 23..33), encostado nas paredes de rocha do leste
        // (x 71) e do sul (y 34). Platô pequeno e natural no nível 14 (6,3 m) com Valerius meditando em (66, 27); o topo de
        // rocha atrás dele sobe a ~8,4 m. Acesso por uma trilha sinuosa de lajes, 1 degrau do grid (0,45 m) por tile:
        // sobe pela face sul (y 32, oeste → leste), vira para o norte pela face leste (x 69) e entra no platô por (68, 28).
        // O resto do retângulo é rocha não-andável; a coluna x 63 e as linhas 21–22 continuam livres em volta.
        public const int MeditationHillMinX = 64, MeditationHillMaxX = 70, MeditationHillMinY = 23, MeditationHillMaxY = 33;
        public const int MeditationPlateauMinX = 65, MeditationPlateauMaxX = 68, MeditationPlateauMinY = 26, MeditationPlateauMaxY = 28;
        public const int MeditationPlateauElevation = 14;

        /// <summary>Células andáveis do platô (forma irregular dentro do retângulo 65..68 × 26..28).</summary>
        public static readonly (int x, int y)[] MeditationPlateauCells =
        {
            (65, 26), (66, 26), (67, 26),
            (65, 27), (66, 27), (67, 27),
            (66, 28), (67, 28), (68, 28)
        };

        /// <summary>Trilha em ordem de subida (x, y, degrau). A 1ª encosta no chão da clareira; a última encosta no platô.</summary>
        public static readonly (int x, int y, int elev)[] MeditationStairCells =
        {
            (63, 32, 3), (64, 32, 4), (65, 32, 5), (66, 32, 6), (67, 32, 7), (68, 32, 8),
            (69, 32, 9), (69, 31, 10), (69, 30, 11), (69, 29, 12), (68, 29, 13)
        };

        /// <summary>
        /// Faixa externa paralela que triplica a largura útil da ponte/passagem lateral (2 tiles = 6,4 m andáveis),
        /// evitando bloqueio de movimento, quedas de parceiro e travamento com o Caranguejo/A*.
        /// </summary>
        public static readonly (int x, int y, int elev)[] MeditationStairShoulderCells =
        {
            (63, 33, 3), (64, 33, 4), (65, 33, 5), (66, 33, 6), (67, 33, 7), (68, 33, 8),
            (69, 33, 9), (70, 33, 9), (70, 32, 9),
            (70, 31, 10), (70, 30, 11), (70, 29, 12),
            (69, 28, 13)
        };

        public static bool IsMeditationStairCell(int x, int y)
        {
            foreach (var c in MeditationStairCells) if (c.x == x && c.y == y) return true;
            foreach (var c in MeditationStairShoulderCells) if (c.x == x && c.y == y) return true;
            return false;
        }

        public static bool IsMeditationPlateauCell(int x, int y)
        {
            foreach (var c in MeditationPlateauCells) if (c.x == x && c.y == y) return true;
            return false;
        }

        private void CarveValeriusMeditationHill()
        {
            for (int x = MeditationHillMinX; x <= MeditationHillMaxX; x++)
            for (int y = MeditationHillMinY; y <= MeditationHillMaxY; y++)
            {
                Kinds[x, y] = KharDunTileKind.CliffRock;
                Walkable[x, y] = false;
                // Bloco de rocha do dresser fica SEMPRE abaixo da superfície esculpida em runtime (saia baixa nas bordas)
                bool edge = x == MeditationHillMinX || y == MeditationHillMinY || y == MeditationHillMaxY;
                ElevationSteps[x, y] = edge ? 1 : 3;
            }
            foreach (var c in MeditationPlateauCells)
            {
                Kinds[c.x, c.y] = KharDunTileKind.EastPersonagem;
                Walkable[c.x, c.y] = true;
                ElevationSteps[c.x, c.y] = MeditationPlateauElevation;
            }
            foreach (var c in MeditationStairCells)
            {
                Kinds[c.x, c.y] = KharDunTileKind.EastPersonagem;
                Walkable[c.x, c.y] = true;
                ElevationSteps[c.x, c.y] = c.elev;
            }
            foreach (var c in MeditationStairShoulderCells)
            {
                Kinds[c.x, c.y] = KharDunTileKind.EastPersonagem;
                Walkable[c.x, c.y] = true;
                ElevationSteps[c.x, c.y] = c.elev;
            }
        }

        private float ChestYaw(int gx, int gy)
            => TreasureChestApproachFacing.ComputeYawDegrees(Walkable, Width, Height, gx, gy);

        private void AddSocket(string name, KharDunSocketCategory cat, int gx, int gy, float yawDeg = 0f, string notes = "", int enemyLv = 0, string enemyAsset = "")
        {
            Sockets.Add(new KharDunSocketDef
            {
                Name = name, Category = cat, GridX = gx, GridY = gy, YawDegrees = yawDeg,
                SuggestedEnemyLevel = enemyLv, SuggestedEnemyAssetId = enemyAsset, Notes = notes
            });
        }

        private void RegisterAllSockets()
        {
            // 3.1 Zona Oeste: Nave, Spawn, Acampamento & Destroços 01..08
            AddSocket("Socket_CrashedShip", KharDunSocketCategory.CrashedShip, 6, 16, 118f, "crashed_ship_anu inclinada e meio enterrada");
            AddSocket("Socket_PlayerSpawn", KharDunSocketCategory.PlayerSpawn, 11, 21, 90f, "Início do jogador ao lado da nave");
            AddSocket("Socket_Camp_Shelter", KharDunSocketCategory.CampProp, 4, 26, 35f, "Abrigo improvisado de 14 dias");
            AddSocket("Socket_Camp_Hearth", KharDunSocketCategory.CampProp, 7, 28, 0f, "Fogueira de cristais (sem fogo!)");
            AddSocket("Socket_Camp_Supplies", KharDunSocketCategory.CampProp, 9, 31, -25f, "Caixas e suprimentos do acampamento");

            AddSocket("Socket_Wreckage_01", KharDunSocketCategory.Wreckage, 2, 12, 15f, "Asa quebrada");
            AddSocket("Socket_Wreckage_02", KharDunSocketCategory.Wreckage, 10, 13, 62f, "Cápsula do reator");
            AddSocket("Socket_Wreckage_03", KharDunSocketCategory.Wreckage, 12, 15, 110f, "Porta de embarque");
            AddSocket("Socket_Wreckage_04", KharDunSocketCategory.Wreckage, 3, 20, -40f, "Mastro de sensor");
            AddSocket("Socket_Wreckage_05", KharDunSocketCategory.Wreckage, 8, 22, 85f, "Cabine partida");
            AddSocket("Socket_Wreckage_06", KharDunSocketCategory.Wreckage, 2, 30, 145f, "Placa de fuselagem");
            AddSocket("Socket_Wreckage_07", KharDunSocketCategory.Wreckage, 11, 26, -15f, "Estabilizador lateral");
            AddSocket("Socket_Wreckage_08", KharDunSocketCategory.Wreckage, 12, 19, 30f, "Destroço na saída da cratera");

            // 3.2 Caminho de Cima (Norte) — Progressão por profundidade: Lv. 1..7
            AddEncounterSocket("Socket_Encounter_C1_Enemy_01", 19, 6, 225f, "Batedor C1 #1", "khardun_scout_weak");
            AddEncounterSocket("Socket_Encounter_C1_Enemy_02", 22, 5, 240f, "Batedor C1 #2", "khardun_scout_weak");
            AddEncounterSocket("Socket_Encounter_C1_Enemy_03", 21, 9, 270f, "Batedor C1 #3", "khardun_scout_strong");
            AddSocket("Socket_Chest_C", KharDunSocketCategory.Chest, 36, 14, ChestYaw(36, 14), "Baú C (bolso sem saída sul do caminho norte)");
            AddMiniBossSocket("Socket_MiniBoss_C", 38, 4, 245f, "Mini Chefe C · Guardião do Oásis", "monster_garca_mecanica");
            AddSocket("Socket_Checkpoint_C", KharDunSocketCategory.Checkpoint, 52, 6, 180f, "Checkpoint Norte");

            // 3.3 Caminho do Meio (Central) — 3 encontros progressivos Lv. 1 → Lv. 2..3 → Lv. 3..4 → Mini Chefe Lv. 6
            AddEncounterSocket("Socket_Encounter_M1_Enemy_01", 23, 19, 270f, "Batedor M1 #1", "khardun_scout_weak");
            AddEncounterSocket("Socket_Encounter_M1_Enemy_02", 25, 21, 270f, "Batedor M1 #2", "khardun_scout_weak");
            AddEncounterSocket("Socket_Encounter_M1_Enemy_03", 24, 23, 270f, "Batedor M1 #3", "khardun_scout_weak");

            AddEncounterSocket("Socket_Encounter_M2_Enemy_01", 33, 19, 270f, "Batedor M2 #1", "khardun_scout_weak");
            AddEncounterSocket("Socket_Encounter_M2_Enemy_02", 35, 21, 270f, "Batedor M2 #2", "khardun_scout_strong");
            AddEncounterSocket("Socket_Encounter_M2_Enemy_03", 34, 23, 270f, "Batedor M2 #3", "khardun_scout_weak");

            AddEncounterSocket("Socket_Encounter_M3_Enemy_01", 42, 19, 270f, "Batedor M3 #1", "khardun_scout_strong");
            AddEncounterSocket("Socket_Encounter_M3_Enemy_02", 44, 21, 270f, "Batedor M3 #2", "monster_devorador_crosta");
            AddEncounterSocket("Socket_Encounter_M3_Enemy_03", 43, 23, 270f, "Batedor M3 #3", "khardun_scout_strong");

            AddMiniBossSocket("Socket_MiniBoss_M", 52, 20, 270f, "Mini Chefe M · Arauto do Obelisco", "monster_cavaleiro_espectral");
            AddSocket("Socket_Chest_M", KharDunSocketCategory.Chest, 51, 28, ChestYaw(51, 28), "Baú M (bolso sem saída sul do caminho central)");

            // 3.4 Caminho de Baixo (Sul) — Progressão por profundidade: Lv. 1 → Lv. 2..3 → Lv. 3..4 → Mini Chefe Lv. 6
            AddEncounterSocket("Socket_Encounter_B1_Enemy_01", 17, 30, 330f, "Batedor B1 #1", "khardun_scout_weak");
            AddEncounterSocket("Socket_Encounter_B1_Enemy_02", 20, 31, 315f, "Batedor B1 #2", "khardun_scout_weak");
            AddEncounterSocket("Socket_Encounter_B1_Enemy_03", 18, 33, 0f, "Batedor B1 #3", "khardun_scout_weak");

            AddEncounterSocket("Socket_Encounter_B2_Enemy_01", 28, 36, 270f, "Batedor B2 #1", "khardun_scout_weak");
            AddEncounterSocket("Socket_Encounter_B2_Enemy_02", 30, 38, 270f, "Batedor B2 #2", "khardun_scout_strong");
            AddEncounterSocket("Socket_Encounter_B2_Enemy_03", 29, 40, 270f, "Batedor B2 #3", "khardun_scout_weak");

            AddEncounterSocket("Socket_Encounter_B3_Enemy_01", 38, 36, 270f, "Batedor B3 #1", "khardun_scout_strong");
            AddEncounterSocket("Socket_Encounter_B3_Enemy_02", 40, 38, 270f, "Batedor B3 #2", "monster_devorador_crosta");
            AddEncounterSocket("Socket_Encounter_B3_Enemy_03", 39, 40, 270f, "Batedor B3 #3", "khardun_scout_strong");

            AddSocket("Socket_Checkpoint_B", KharDunSocketCategory.Checkpoint, 47, 38, 0f, "Checkpoint Sul");
            AddMiniBossSocket("Socket_MiniBoss_B", 53, 38, 270f, "Mini Chefe B · Besta da Crosta", "monster_besta_crosta");
            // GENERAL DA PEDREIRA — Dragão/Hidra de 3 Cabeças (Nível 7, bem forte, 2 skills + hit normal)
            AddSocket("Socket_General_Pedreira_Dragao3Cabecas", KharDunSocketCategory.MiniBoss, 53, 37, 270f, "General da Pedreira · Dragão de 3 Cabeças (Lv. 7)", MapDepthLevelRules.CenarioAGeneralDragonLevel, "monster_dragao_tres_cabecas");

            // 3.5 Junção & Zona Leste
            AddSocket("Socket_Checkpoint_Juncao", KharDunSocketCategory.Checkpoint, 60, 21, 270f, "Checkpoint da Junção (alfinete preto)");
            AddSocket("Socket_CaveEntrance_Arch", KharDunSocketCategory.CaveEntrance, 67, 10, 225f, "cave_entrance_arch_khardun no fundo nordeste");
            AddSocket("Trigger_ToCenarioB", KharDunSocketCategory.CaveTrigger, 67, 10, 225f, "Trigger de transição para o Cenário B (Caverna)");
            AddSocket("Socket_Personagem_Leste", KharDunSocketCategory.PersonagemLeste, 66, 27, 290f, "Área do Personagem Leste (a definir com Mayke)");
        }

        private void AddEncounterSocket(string name, int gx, int gy, float yawDeg, string label, string enemyAsset)
        {
            int lv = MapDepthLevelRules.ComputeKharDunCenarioALevel(gx, gy, isMiniBoss: false);
            AddSocket(name, KharDunSocketCategory.EncounterEnemy, gx, gy, yawDeg, $"{label} (Lv.{lv})", lv, enemyAsset);
        }

        private void AddMiniBossSocket(string name, int gx, int gy, float yawDeg, string label, string enemyAsset)
        {
            int lv = MapDepthLevelRules.ComputeKharDunCenarioALevel(gx, gy, isMiniBoss: true);
            AddSocket(name, KharDunSocketCategory.MiniBoss, gx, gy, yawDeg, $"{label} (Lv.{lv})", lv, enemyAsset);
        }

        // ==================== Zona A v2: bandos de monstros espalhados pelo mapa ampliado ====================
        /// <summary>Bando (3–6) ou monstro solto da Zona A v2. Sockets "Socket_Encounter_Z*" usam o mesmo fluxo dos encontros
        /// (renascem no load com o nascimento das trevas, nível vindo do grid por profundidade, caranguejo = monster_devorador_crosta).</summary>
        public sealed class ZoneAPackDef
        {
            public string Id; public int CenterX, CenterY, Count, MinLv, MaxLv; public string[] Assets; public bool Loose;
        }

        public const string ZoneAPackPrefix = "Socket_Encounter_Z";

        public static readonly ZoneAPackDef[] ZoneAPacks =
        {
            // OÁSIS DA MIRAGEM (Norte-Oeste): Sapos Autômatos + Ave Relojoeira (Garça Mecânica) — Lv. 2 (calculado por profundidade; MinLv/MaxLv legados)
            new ZoneAPackDef { Id = "N1", CenterX = 24, CenterY = 11, Count = 4, MinLv = 2, MaxLv = 3, Assets = new[] { "monster_sapo_automato", "monster_garca_mecanica", "monster_sapo_automato", "monster_garca_mecanica" } },
            // PRAÇA DO OBELISCO CÓSMICO (Centro-Norte): Olho Cósmico + Cavaleiro Espectral — Lv. 4 (calculado por profundidade; MinLv/MaxLv legados)
            new ZoneAPackDef { Id = "N2", CenterX = 43, CenterY = 8,  Count = 5, MinLv = 4, MaxLv = 5, Assets = new[] { "monster_olho_cosmico", "monster_cavaleiro_espectral", "monster_olho_cosmico", "monster_cavaleiro_espectral" } },
            new ZoneAPackDef { Id = "N3", CenterX = 57, CenterY = 11, Count = 4, MinLv = 5, MaxLv = 6, Assets = new[] { "monster_cavaleiro_espectral", "monster_olho_cosmico", "monster_escorpiao_cristal" } },
            // JARDIM HOSTIL & CLAREIRA DE ESPOROS (Oeste/Sudoeste): Planta Carnívora + Golem-Cogumelo + Escorpião — Lv. 1..2 (calculado por profundidade; MinLv/MaxLv legados)
            new ZoneAPackDef { Id = "S1", CenterX = 19, CenterY = 26, Count = 3, MinLv = 1, MaxLv = 2, Assets = new[] { "monster_planta_carnivora", "monster_escorpiao_cristal", "monster_planta_carnivora" } },
            new ZoneAPackDef { Id = "S2", CenterX = 21, CenterY = 36, Count = 4, MinLv = 2, MaxLv = 3, Assets = new[] { "monster_golem_cogumelo", "monster_planta_carnivora", "monster_golem_cogumelo" } },
            // PINÁCULOS DE CRISTAL & BASTIÃO QUEBRADO (Centro/Sul-Leste): Vespa Mecânica, Dragãozinho, Juggernaut — Lv. 3..4 (calculado por profundidade; MinLv/MaxLv legados)
            new ZoneAPackDef { Id = "E1", CenterX = 35, CenterY = 21, Count = 5, MinLv = 3, MaxLv = 4, Assets = new[] { "monster_vespa_mecanica", "monster_dragaozinho_cristal", "monster_vespa_mecanica", "monster_dragaozinho_cristal" } },
            new ZoneAPackDef { Id = "E2", CenterX = 39, CenterY = 37, Count = 4, MinLv = 5, MaxLv = 6, Assets = new[] { "monster_juggernaut_blindado", "monster_escorpiao_cristal", "monster_juggernaut_blindado" } },
            // BOCA DA CAVERNA / APROXIMAÇÃO LESTE: Guardas de Elite — Lv. 6..7 (calculado por profundidade; MinLv/MaxLv legados)
            new ZoneAPackDef { Id = "K1", CenterX = 65, CenterY = 16, Count = 6, MinLv = 6, MaxLv = 7, Assets = new[] { "monster_juggernaut_blindado", "monster_cavaleiro_espectral", "monster_dragaozinho_cristal", "monster_escorpiao_cristal" } },
            // SOLTOS (1 por região/bioma; MinLv/MaxLv legados — nível real vem de MapDepthLevelRules.ComputeKharDunCenarioALevel)
            new ZoneAPackDef { Id = "L1", CenterX = 21, CenterY = 17, Count = 1, MinLv = 1, MaxLv = 2, Assets = new[] { "monster_planta_carnivora" }, Loose = true },
            new ZoneAPackDef { Id = "L2", CenterX = 50, CenterY = 20, Count = 1, MinLv = 5, MaxLv = 5, Assets = new[] { "monster_olho_cosmico" }, Loose = true },
            new ZoneAPackDef { Id = "L3", CenterX = 23, CenterY = 4,  Count = 1, MinLv = 2, MaxLv = 3, Assets = new[] { "monster_garca_mecanica" }, Loose = true },
            new ZoneAPackDef { Id = "L4", CenterX = 20, CenterY = 39, Count = 1, MinLv = 2, MaxLv = 3, Assets = new[] { "monster_golem_cogumelo" }, Loose = true },
            new ZoneAPackDef { Id = "L5", CenterX = 33, CenterY = 37, Count = 1, MinLv = 4, MaxLv = 4, Assets = new[] { "monster_escorpiao_cristal" }, Loose = true },
            new ZoneAPackDef { Id = "L6", CenterX = 69, CenterY = 16, Count = 1, MinLv = 6, MaxLv = 7, Assets = new[] { "monster_dragaozinho_cristal" }, Loose = true },
            // ==================== Expansão 2x de inimigos comuns da Fase 1 (+62 monstros em 13 novos bandos -> total 124) ====================
            // Caminho Norte, bordas secas do Oásis e Ruínas Cósmicas Norte (N4..N6)
            new ZoneAPackDef { Id = "N4", CenterX = 16, CenterY = 6,  Count = 5, MinLv = 1, MaxLv = 2, Assets = new[] { "monster_sapo_automato", "monster_garca_mecanica", "monster_sapo_automato", "monster_garca_mecanica" } },
            new ZoneAPackDef { Id = "N5", CenterX = 30, CenterY = 5,  Count = 5, MinLv = 3, MaxLv = 3, Assets = new[] { "monster_garca_mecanica", "monster_sapo_automato", "monster_vespa_mecanica" } },
            new ZoneAPackDef { Id = "N6", CenterX = 46, CenterY = 6,  Count = 4, MinLv = 4, MaxLv = 4, Assets = new[] { "monster_olho_cosmico", "monster_cavaleiro_espectral", "monster_olho_cosmico" } },
            // Jardim Hostil, Clareira de Esporos e ligação Centro-Sul (S3..S5)
            new ZoneAPackDef { Id = "S3", CenterX = 18, CenterY = 14, Count = 5, MinLv = 1, MaxLv = 1, Assets = new[] { "monster_planta_carnivora", "monster_escorpiao_cristal", "monster_planta_carnivora" } },
            new ZoneAPackDef { Id = "S4", CenterX = 24, CenterY = 34, Count = 5, MinLv = 2, MaxLv = 2, Assets = new[] { "monster_golem_cogumelo", "monster_planta_carnivora", "monster_escorpiao_cristal" } },
            new ZoneAPackDef { Id = "S5", CenterX = 24, CenterY = 28, Count = 5, MinLv = 1, MaxLv = 2, Assets = new[] { "monster_golem_cogumelo", "monster_escorpiao_cristal", "monster_planta_carnivora" } },
            // Caminho do Meio, Pináculos de Cristal e Ruínas Cósmicas Leste (E3..E5)
            new ZoneAPackDef { Id = "E3", CenterX = 29, CenterY = 21, Count = 5, MinLv = 2, MaxLv = 2, Assets = new[] { "monster_vespa_mecanica", "monster_dragaozinho_cristal", "monster_escorpiao_cristal" } },
            new ZoneAPackDef { Id = "E4", CenterX = 39, CenterY = 21, Count = 5, MinLv = 3, MaxLv = 3, Assets = new[] { "monster_dragaozinho_cristal", "monster_vespa_mecanica", "monster_olho_cosmico" } },
            new ZoneAPackDef { Id = "E5", CenterX = 46, CenterY = 15, Count = 5, MinLv = 4, MaxLv = 4, Assets = new[] { "monster_olho_cosmico", "monster_cavaleiro_espectral", "monster_juggernaut_blindado" } },
            // Aproximação da Pedreira do General e rampa Sudeste (Q1..Q2)
            new ZoneAPackDef { Id = "Q1", CenterX = 58, CenterY = 30, Count = 4, MinLv = 5, MaxLv = 6, Assets = new[] { "monster_juggernaut_blindado", "monster_escorpiao_cristal", "monster_dragaozinho_cristal" } },
            new ZoneAPackDef { Id = "Q2", CenterX = 58, CenterY = 36, Count = 4, MinLv = 5, MaxLv = 6, Assets = new[] { "monster_juggernaut_blindado", "monster_cavaleiro_espectral", "monster_escorpiao_cristal" } },
            // Aproximação Leste (Descida Nordeste e flanco da Boca da Caverna, fora do Pico de Valerius) (K2..K3)
            new ZoneAPackDef { Id = "K2", CenterX = 59, CenterY = 13, Count = 5, MinLv = 5, MaxLv = 6, Assets = new[] { "monster_cavaleiro_espectral", "monster_juggernaut_blindado", "monster_dragaozinho_cristal" } },
            new ZoneAPackDef { Id = "K3", CenterX = 68, CenterY = 19, Count = 5, MinLv = 7, MaxLv = 7, Assets = new[] { "monster_dragaozinho_cristal", "monster_cavaleiro_espectral", "monster_olho_cosmico" } },
        };

        private void RegisterZoneAMonsterPacks()
        {
            var taken = new HashSet<(int, int)>();
            foreach (var s in Sockets) taken.Add((s.GridX, s.GridY));
            // anel de busca determinístico em volta do centro (o centro primeiro)
            var ring = new List<(int dx, int dy)>();
            for (int r = 0; r <= 4; r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r) ring.Add((dx, dy));
            foreach (var pk in ZoneAPacks)
            {
                int placed = 0;
                for (int i = 0; i < ring.Count && placed < pk.Count; i++)
                {
                    // espaça 1 tile (3,2 m) entre membros: pula vizinhos já usados
                    int x = pk.CenterX + ring[i].dx, y = pk.CenterY + ring[i].dy;
                    if (x < 1 || y < 1 || x >= Width - 1 || y >= Height - 1 || !Walkable[x, y] || WaterTiles[x, y]) continue;
                    if (taken.Contains((x, y))) continue;
                    if (placed > 0 && ((ring[i].dx + ring[i].dy) & 1) != 0) continue; // tabuleiro: ninguém colado
                    int lv = MapDepthLevelRules.ComputeKharDunCenarioALevel(x, y, isMiniBoss: false);
                    string asset = pk.Assets[placed % pk.Assets.Length];
                    float yaw = (placed * 137f + pk.CenterX * 31f) % 360f;
                    string name = $"{ZoneAPackPrefix}{pk.Id}_Enemy_{placed + 1:00}";
                    AddSocket(name, KharDunSocketCategory.EncounterEnemy, x, y, yaw,
                        (pk.Loose ? "Solto" : "Bando") + $" Zona A v2 {pk.Id} (Lv.{lv})", lv, asset);
                    taken.Add((x, y));
                    placed++;
                }
            }
        }

        public bool[,] ComputeReachableFromSpawn(int maxStepDelta = 1)
        {
            var reached = new bool[Width, Height];
            var spawn = Sockets.Find(s => s.Name == "Socket_PlayerSpawn");
            if (spawn == null || !Walkable[spawn.GridX, spawn.GridY]) return reached;

            var q = new Queue<(int x, int y)>();
            reached[spawn.GridX, spawn.GridY] = true;
            q.Enqueue((spawn.GridX, spawn.GridY));

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (q.Count > 0)
            {
                var (cx, cy) = q.Dequeue();
                int ch = ElevationSteps[cx, cy];
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d], ny = cy + dy[d];
                    if (nx < 0 || nx >= Width || ny < 0 || ny >= Height) continue;
                    if (reached[nx, ny] || !Walkable[nx, ny]) continue;
                    if (Math.Abs(ElevationSteps[nx, ny] - ch) > maxStepDelta) continue;
                    reached[nx, ny] = true;
                    q.Enqueue((nx, ny));
                }
            }
            return reached;
        }
    }
}
