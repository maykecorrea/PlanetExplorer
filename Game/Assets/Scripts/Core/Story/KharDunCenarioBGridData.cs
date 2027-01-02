using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    public enum KharDunCenarioBTileKind
    {
        CavernWall = 0,       // Parede rochosa da caverna (não-andável, altura 5..7)
        AbyssPrecipice = 1,   // PRECIPÍCIO oval profundo entre o anel externo e a ilha central (não-andável!)
        EntryStairs = 2,      // Escada de entrada a Leste (vinda do Cenário A)
        TabletPlaza = 3,      // Plataforma da Placa "SÍMBOLOS DOS PILARES"
        OuterRing = 4,        // Anel externo oval andável (onde ficam os 4 Pilares do Enigma; sem monstros fixos — guerra no erro: Lv. 8..13)
        PillarPad = 5,        // Base elevada de cada um dos 4 Pilares do Enigma
        CrystalBridge = 6,    // Ponte de Cristal (inativa antes do enigma; materializa-se ao resolver!)
        CentralIsland = 7,    // Ilha central cercada pelo precipício (onde flutua o Cristal no pedestal)
        PortalAlcove = 8      // Alcova oeste do Portal Oculto (abre com luz forte ao pegar o Cristal -> Cenário C!)
    }

    public enum KharDunCenarioBSocketCategory
    {
        PlayerSpawn = 0,
        EntryStairs = 1,
        InscriptionTablet = 2,
        PuzzlePillar = 3,
        CrystalBridge = 4,
        CrystalPedestal = 5,
        HiddenPortal = 6,
        PortalTrigger = 7,
        CavernEncounterEnemy = 8,
        AmbushStoneMonster = 9,
        Checkpoint = 10
    }

    public sealed class KharDunCenarioBSocketDef
    {
        public string Name;
        public KharDunCenarioBSocketCategory Category;
        public int GridX;
        public int GridY;
        public float YawDegrees;
        public int SuggestedEnemyLevel; // Cenário B: 0 fixo (puro puzzle; guerra no erro = Lv. 8..13 via MapDepthLevelRules)
        public string SuggestedAssetId;
        public string Notes;
    }

    /// <summary>
    /// Planta mestre determinística 48×32 do Cenário B de Khar-Dûn ("A Caverna dos 4 Pilares"):
    /// - 1 tile = 1,6 m | 1 degrau = 0,45 m | Mapa total = 76,8 m × 51,2 m.
    /// - Eixo X = oeste -> leste (0..47). Eixo Y = norte -> sul (0..31).
    /// - Segue fielmente o esboço do Mayke:
    ///   * Leste (direita): Escada de entrada -> Placa "SÍMBOLOS DOS PILARES".
    ///   * Anel externo oval andável com os 4 Pilares do Enigma (NE, SE, NW, SW; sem monstros fixos — guerra no erro: Lv. 8..13).
    ///   * PRECIPÍCIO oval profundo cercando a Ilha Central (atravessável apenas pela Ponte de Cristal).
    ///   * Ilha Central com o Cristal flutuando sobre o pedestal (cristal_destino_01).
    ///   * Extremo Oeste (esquerda): Portal oculto que abre com efeito de luz bem forte ao pegar o Cristal -> Cenário C!
    /// </summary>
    public sealed class KharDunCenarioBGridData
    {
        public const int Width = 48;
        public const int Height = 32;
        public const float TileSizeMeters = 1.6f;
        public const float HeightStepMeters = 0.45f;

        public const int MinEnemyLevel = 0;
        public const int MaxEnemyLevel = 0;
        public const bool HasMonsters = false; // O Mapa das Torres (Cenário B) é PURO PUZZLE — ZERO monstros!

        public readonly KharDunCenarioBTileKind[,] Kinds = new KharDunCenarioBTileKind[Width, Height];
        public readonly int[,] ElevationSteps = new int[Width, Height];
        public readonly bool[,] WalkableBase = new bool[Width, Height]; // Antes da ponte de cristal materializar
        public readonly List<KharDunCenarioBSocketDef> Sockets = new List<KharDunCenarioBSocketDef>();

        public static float GridToWorldX(float gx) => (gx + 0.5f) * TileSizeMeters;
        public static float GridToWorldZ(float gy) => ((Height - 1) - gy + 0.5f) * TileSizeMeters;
        public static float StepToWorldY(int step) => step * HeightStepMeters;

        public float GetWorldYAt(int gx, int gy)
        {
            gx = Math.Max(0, Math.Min(Width - 1, gx));
            gy = Math.Max(0, Math.Min(Height - 1, gy));
            return StepToWorldY(ElevationSteps[gx, gy]);
        }

        public bool IsWalkable(int gx, int gy, bool bridgeMaterialized)
        {
            if (gx < 0 || gx >= Width || gy < 0 || gy >= Height) return false;
            if (Kinds[gx, gy] == KharDunCenarioBTileKind.CrystalBridge)
                return bridgeMaterialized;
            return WalkableBase[gx, gy];
        }

        public static KharDunCenarioBGridData Build()
        {
            var g = new KharDunCenarioBGridData();
            g.GenerateLayout();
            g.RegisterAllSockets();
            return g;
        }

        private void GenerateLayout()
        {
            const float cx = 20.5f;
            const float cy = 15.5f;

            for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
            {
                float dx = x - cx;
                float dy = y - cy;

                float rOuter = (dx * dx) / (16.2f * 16.2f) + (dy * dy) / (12.8f * 12.8f);
                float rAbyss = (dx * dx) / (11.6f * 11.6f) + (dy * dy) / (8.2f * 8.2f);
                float rIsland = (dx * dx) / (8.0f * 8.0f) + (dy * dy) / (5.2f * 5.2f);

                if (rIsland <= 1.0f)
                {
                    Kinds[x, y] = KharDunCenarioBTileKind.CentralIsland;
                    float pdx = x - 16.0f;
                    float pdy = y - 15.5f;
                    ElevationSteps[x, y] = (pdx * pdx + pdy * pdy <= 7.5f) ? 2 : 1;
                    WalkableBase[x, y] = true;
                }
                else if (rAbyss <= 1.0f)
                {
                    Kinds[x, y] = KharDunCenarioBTileKind.AbyssPrecipice;
                    ElevationSteps[x, y] = -7;
                    WalkableBase[x, y] = false;
                }
                else if (rOuter <= 1.0f)
                {
                    Kinds[x, y] = KharDunCenarioBTileKind.OuterRing;
                    ElevationSteps[x, y] = 1;
                    WalkableBase[x, y] = true;
                }
                else
                {
                    Kinds[x, y] = KharDunCenarioBTileKind.CavernWall;
                    bool border = x <= 1 || x >= Width - 2 || y <= 1 || y >= Height - 2;
                    ElevationSteps[x, y] = border ? 7 : 5 + ((x * 5 + y * 11) % 2);
                    WalkableBase[x, y] = false;
                }
            }

            // 1. Escada de entrada a Leste (direita do esboço): x 36..45, y 13..18
            for (int x = 36; x <= 45; x++)
            for (int y = 13; y <= 18; y++)
            {
                Kinds[x, y] = KharDunCenarioBTileKind.EntryStairs;
                WalkableBase[x, y] = true;
                if (x >= 44) ElevationSteps[x, y] = 4;
                else if (x >= 42) ElevationSteps[x, y] = 3;
                else if (x >= 40) ElevationSteps[x, y] = 2;
                else ElevationSteps[x, y] = 1;
            }

            // 2. Praça da Placa "SÍMBOLOS DOS PILARES" (x 32..36, y 12..19)
            for (int x = 32; x <= 36; x++)
            for (int y = 12; y <= 19; y++)
            {
                Kinds[x, y] = KharDunCenarioBTileKind.TabletPlaza;
                ElevationSteps[x, y] = 1;
                WalkableBase[x, y] = true;
            }

            // 3. Ponte de Cristal (as 2 linhas verdes no esboço: liga a Placa dos Símbolos à Ilha Central sobre o Precipício!)
            for (int x = 28; x <= 32; x++)
            for (int y = 14; y <= 17; y++)
            {
                if (Kinds[x, y] == KharDunCenarioBTileKind.AbyssPrecipice)
                {
                    Kinds[x, y] = KharDunCenarioBTileKind.CrystalBridge;
                    ElevationSteps[x, y] = 1;
                    WalkableBase[x, y] = false;
                }
            }

            // 4. Bases elevadas dos 4 Pilares do Enigma (NE, SE, NW, SW no anel externo)
            (int px, int py)[] pillarCenters = { (30, 5), (30, 26), (10, 6), (10, 25) };
            foreach (var (px, py) in pillarCenters)
            {
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int tx = px + dx, ty = py + dy;
                    if (tx >= 2 && tx < Width - 2 && ty >= 2 && ty < Height - 2)
                    {
                        Kinds[tx, ty] = KharDunCenarioBTileKind.PillarPad;
                        ElevationSteps[tx, ty] = 2;
                        WalkableBase[tx, ty] = true;
                    }
                }
            }

            // 5. Alcova Oeste do Portal Oculto (x 3..6, y 12..19)
            for (int x = 3; x <= 6; x++)
            for (int y = 12; y <= 19; y++)
            {
                Kinds[x, y] = KharDunCenarioBTileKind.PortalAlcove;
                ElevationSteps[x, y] = (x <= 4) ? 2 : 1;
                WalkableBase[x, y] = true;
            }
        }

        private void AddSocket(string name, KharDunCenarioBSocketCategory cat, int gx, int gy, float yawDeg = 0f, string notes = "", int enemyLv = 0, string assetId = "")
        {
            Sockets.Add(new KharDunCenarioBSocketDef
            {
                Name = name, Category = cat, GridX = gx, GridY = gy, YawDegrees = yawDeg,
                SuggestedEnemyLevel = enemyLv, SuggestedAssetId = assetId, Notes = notes
            });
        }

        private void RegisterAllSockets()
        {
            AddSocket("Socket_EntryStairs_CenarioB", KharDunCenarioBSocketCategory.EntryStairs, 43, 15, 270f, "Escada descendo da entrada da caverna (Cenário A)");
            AddSocket("Socket_PlayerSpawn_B", KharDunCenarioBSocketCategory.PlayerSpawn, 40, 15, 270f, "Spawn do herói + 1º parceiro na entrada do Cenário B");
            AddSocket("Socket_Checkpoint_CenarioB_Entry", KharDunCenarioBSocketCategory.Checkpoint, 37, 13, 270f, "Checkpoint de entrada da caverna");

            AddSocket("Socket_FloorInscription_Tablet", KharDunCenarioBSocketCategory.InscriptionTablet, 34, 15, 270f, "floor_inscription_tablet — pista dos símbolos dos 4 pilares", 0, "floor_inscription_tablet");

            AddSocket("Socket_PuzzlePillar_NE", KharDunCenarioBSocketCategory.PuzzlePillar, 30, 5, 225f, "Pilar do Enigma Nordeste (4 lados)", 0, "cavern_light_pillar_4sides");
            AddSocket("Socket_PuzzlePillar_SE", KharDunCenarioBSocketCategory.PuzzlePillar, 30, 26, 315f, "Pilar do Enigma Sudeste (4 lados)", 0, "cavern_light_pillar_4sides");
            AddSocket("Socket_PuzzlePillar_NW", KharDunCenarioBSocketCategory.PuzzlePillar, 10, 6, 135f, "Pilar do Enigma Noroeste (4 lados)", 0, "cavern_light_pillar_4sides");
            AddSocket("Socket_PuzzlePillar_SW", KharDunCenarioBSocketCategory.PuzzlePillar, 10, 25, 45f, "Pilar do Enigma Sudoeste (4 lados)", 0, "cavern_light_pillar_4sides");

            AddSocket("Socket_CrystalBridge", KharDunCenarioBSocketCategory.CrystalBridge, 30, 15, 270f, "cavern_crystal_bridge — materializa ao resolver o enigma", 0, "cavern_crystal_bridge");
            AddSocket("Socket_CrystalPedestal", KharDunCenarioBSocketCategory.CrystalPedestal, 16, 15, 90f, "Pedestal central com cristal_destino_01 flutuando!", 0, "cristal_destino_01");

            AddSocket("Socket_Portal_ToCenarioC", KharDunCenarioBSocketCategory.HiddenPortal, 4, 15, 90f, "Portal oculto: ativa com luz intensa ao pegar o Cristal -> 3º mapa (Colosso/Fenda de Magma)");
            AddSocket("Trigger_ToCenarioC", KharDunCenarioBSocketCategory.PortalTrigger, 4, 15, 90f, "Trigger de transição para Scene_KharDun_CenarioC (ativo após pegar o Cristal)");
            // REGRA DO DIRETOR: "O MAPA DAS TORRES NÃO TEM BIXO" — Cenário B é 100% Enigma dos 4 Pilares, Ponte de Cristal, Cristal Flutuante e Portal Oculto!
        }

        public bool[,] ComputeReachableFromSpawn(bool bridgeMaterialized, int maxStepDelta = 1)
        {
            var reached = new bool[Width, Height];
            var spawn = Sockets.Find(s => s.Name == "Socket_PlayerSpawn_B");
            if (spawn == null || !IsWalkable(spawn.GridX, spawn.GridY, bridgeMaterialized)) return reached;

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
                    if (reached[nx, ny] || !IsWalkable(nx, ny, bridgeMaterialized)) continue;
                    if (Math.Abs(ElevationSteps[nx, ny] - ch) > maxStepDelta) continue;
                    reached[nx, ny] = true;
                    q.Enqueue((nx, ny));
                }
            }
            return reached;
        }
    }
}
