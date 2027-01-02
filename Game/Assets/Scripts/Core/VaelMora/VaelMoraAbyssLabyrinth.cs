using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    public enum AbyssCell
    {
        Rocha = 0, Agua = 1, Entrada = 2, CorrenteTermal = 3, ParedeQuebravel = 4, BolsaoSecreto = 5,
        CorrenteDescendente = 6, SaidaParaBoss = 7
    }

    public enum AbyssMarkerKind { BauDeReliquia = 0, AncoraDeLuz = 1, ArcoDeAnu = 2, Cristal = 3, SlimeAcidoComum = 4, SlimeEspinhoCristal = 5, SlimeDivisorMeduso = 6, CriaturaDaFossa = 7 }

    public sealed class AbyssMarker
    {
        public AbyssMarkerKind Kind;
        public int Col, Row;
        public string Id;
    }

    public sealed class AbyssChestDef
    {
        public string Id;
        public string NamePt, NameEn, PurposePt;
        public string[] RewardItemIds;
    }

    /// <summary>
    /// "Labirinto do Abismo Ácido" (Pass 2) — Metroidvania 2.5D, esquerda → direita, grade modular 4×4 m.
    /// Linha 0 = topo. Legenda: # rocha (colisor de caixa liso) · . água · E entrada (poço de mergulho) · T corrente termal (sobe)
    /// · W parede de cristal quebrável · S bolsão secreto (névoa até quebrar a parede) · D corrente descendente (rota secreta, mão única)
    /// · B túnel para a Câmara do Boss · C baú de relíquia · A Âncora de Luz · R arco de ANU (cobertura) · x cristal
    /// · 1 Slime Ácido Comum · 2 Slime Espinho-Cristal (teto/parede) · 3 Slime Divisor/Meduso (elite) · 4 Criatura da Fossa (Fossa Baixa).
    /// </summary>
    public static class VaelMoraAbyssLabyrinth
    {
        public const float CellSize = 4f;
        public static readonly string[] Map =
        {
            "############################################################",
            "##EE########################################################",
            "##..############################################SSSSS#######",
            "##..######................2....................WSSSSS#######",
            "##..######........1...........R...........1....WSSSSS#######",
            "##..######....x...............R.........x......WSSCSS#######",
            "##..################TT##############TT##############D#######",
            "##..################TT##############TT##############D#######",
            "##..##........................2................#####D#######",
            "##..##..........R.....1...........R...3........#####D#######",
            "##..##.C........R.........A.......R............#####D#######",
            "##..########..##########################..##..######D......#",
            "##..########..##########################..##..#######.....B#",
            "##....................2................................#####",
            "##..............1.......x..............................#####",
            "##.......x.........x.................................C.#####",
            "############################........########################",
            "############################.1..4.1.########################",
            "############################...C....########################",
            "############################################################",
        };

        public static int Width => Map[0].Length;
        public static int Height => Map.Length;

        public static readonly AbyssChestDef[] Chests =
        {
            new AbyssChestDef { Id = "vm_abyss_chest_ruinas", NamePt = "Baú das Ruínas Afundadas", NameEn = "Sunken Ruins Chest", PurposePt = "Upgrade de arma + cura", RewardItemIds = new[] { "ore_meteor", "pot_heal_t2" } },
            new AbyssChestDef { Id = "vm_abyss_chest_fossa", NamePt = "Baú da Fossa Baixa", NameEn = "Low Trench Chest", PurposePt = "Relíquia ofensiva (guardada por patrulha dupla)", RewardItemIds = new[] { "ore_meteor", VaelMoraIds.CristalCianoItemId } },
            new AbyssChestDef { Id = "vm_abyss_chest_secreto", NamePt = "Baú Secreto do Topo", NameEn = "Secret Top Chest", PurposePt = "Amuleto raro (velocidade de nado / recarga do Anel)", RewardItemIds = new[] { VaelMoraIds.AmuletoCorrenteAbissalItemId } },
            new AbyssChestDef { Id = "vm_abyss_chest_preboss", NamePt = "Baú Pré-Boss", NameEn = "Pre-Boss Chest", PurposePt = "Suprimentos de recuperação", RewardItemIds = new[] { "pot_heal_t2", "pot_heal_t2", "pot_mana" } },
        };

        public static char CharAt(int col, int row) => (row < 0 || row >= Height || col < 0 || col >= Width) ? '#' : Map[row][col];

        public static AbyssCell CellAt(int col, int row)
        {
            switch (CharAt(col, row))
            {
                case '#': return AbyssCell.Rocha;
                case 'E': return AbyssCell.Entrada;
                case 'T': return AbyssCell.CorrenteTermal;
                case 'W': return AbyssCell.ParedeQuebravel;
                case 'S': return AbyssCell.BolsaoSecreto;
                case 'D': return AbyssCell.CorrenteDescendente;
                case 'B': return AbyssCell.SaidaParaBoss;
                default: return AbyssCell.Agua;
            }
        }

        public static bool IsSolid(int col, int row, bool wallBroken) =>
            CellAt(col, row) == AbyssCell.Rocha || (!wallBroken && CellAt(col, row) == AbyssCell.ParedeQuebravel);

        /// <summary>Plano de jogo: X = coluna*4 (para a direita), Y = −linha*4 (para baixo). Centro da célula.</summary>
        public static void CellCenter(int col, int row, out float x, out float y) { x = (col + 0.5f) * CellSize; y = -(row + 0.5f) * CellSize; }

        public static void WorldToCell(float x, float y, out int col, out int row)
        {
            col = (int)Math.Floor(x / CellSize);
            row = (int)Math.Floor(-y / CellSize);
        }

        public static bool IsSolidAt(float x, float y, bool wallBroken)
        {
            WorldToCell(x, y, out int c, out int r);
            return IsSolid(c, r, wallBroken);
        }

        /// <summary>Força ambiente (correntes) num ponto do plano.</summary>
        public static void CurrentForceAt(float x, float y, out float fx, out float fy)
        {
            WorldToCell(x, y, out int c, out int r);
            fx = 0f; fy = 0f;
            var cell = CellAt(c, r);
            if (cell == AbyssCell.CorrenteTermal) fy = Aquatic2DParams.ThermalForce;
            else if (cell == AbyssCell.CorrenteDescendente) fy = -Aquatic2DParams.ThermalForce;
        }

        public static List<AbyssMarker> Markers()
        {
            var list = new List<AbyssMarker>();
            int slime = 0;
            for (int r = 0; r < Height; r++)
                for (int c = 0; c < Width; c++)
                {
                    char ch = Map[r][c];
                    AbyssMarkerKind k; string id = null;
                    switch (ch)
                    {
                        case 'C': k = AbyssMarkerKind.BauDeReliquia; id = null; break;
                        case 'A': k = AbyssMarkerKind.AncoraDeLuz; id = "vm_abyss_anchor"; break;
                        case 'R': k = AbyssMarkerKind.ArcoDeAnu; id = $"arch_{c}_{r}"; break;
                        case 'x': k = AbyssMarkerKind.Cristal; id = $"crys_{c}_{r}"; break;
                        case '1': k = AbyssMarkerKind.SlimeAcidoComum; id = $"slime1_{slime++}"; break;
                        case '2': k = AbyssMarkerKind.SlimeEspinhoCristal; id = $"slime2_{slime++}"; break;
                        case '3': k = AbyssMarkerKind.SlimeDivisorMeduso; id = $"slime3_{slime++}"; break;
                        case '4': k = AbyssMarkerKind.CriaturaDaFossa; id = $"fossa_{slime++}"; break;
                        default: continue;
                    }
                    list.Add(new AbyssMarker { Kind = k, Col = c, Row = r, Id = id });
                }
            // Baús na ordem dos propósitos: Ruínas (meio-esq.), Fossa baixa, Secreto (topo), Pré-boss
            var chests = list.FindAll(m => m.Kind == AbyssMarkerKind.BauDeReliquia);
            foreach (var m in chests)
            {
                if (CellAt(m.Col, m.Row) == AbyssCell.BolsaoSecreto || (m.Col > 0 && Map[m.Row][m.Col - 1] == 'S')) m.Id = Chests[2].Id;
                else if (m.Row >= 16) m.Id = Chests[1].Id;
                else if (m.Col >= 50) m.Id = Chests[3].Id;
                else m.Id = Chests[0].Id;
            }
            return list;
        }

        public static void EntrancePoint(out float x, out float y) { CellCenter(2, 2, out x, out y); x += CellSize * 0.5f; }
        public static void BossExitPoint(out float x, out float y) => CellCenter(58, 12, out x, out y);
        public static bool IsAtBossExit(float x, float y) { WorldToCell(x, y, out int c, out int r); return CellAt(c, r) == AbyssCell.SaidaParaBoss; }
        public static bool IsInSecretPocket(float x, float y) { WorldToCell(x, y, out int c, out int r); return CellAt(c, r) == AbyssCell.BolsaoSecreto; }

        /// <summary>BFS no plano (correntes descendentes são mão única). Usado nos testes de alcançabilidade.</summary>
        public static bool IsReachable(int c0, int r0, int c1, int r1, bool wallBroken)
        {
            var seen = new HashSet<long>();
            var q = new Queue<(int c, int r)>();
            q.Enqueue((c0, r0)); seen.Add(((long)r0 << 32) | (uint)c0);
            int[] dc = { 1, -1, 0, 0 }, dr = { 0, 0, 1, -1 };
            while (q.Count > 0)
            {
                var (c, r) = q.Dequeue();
                if (c == c1 && r == r1) return true;
                for (int i = 0; i < 4; i++)
                {
                    int nc = c + dc[i], nr = r + dr[i];
                    if (IsSolid(nc, nr, wallBroken)) continue;
                    bool up = nr < r;
                    if (up && (CellAt(nc, nr) == AbyssCell.CorrenteDescendente || CellAt(c, r) == AbyssCell.CorrenteDescendente)) continue;
                    long key = ((long)nr << 32) | (uint)nc;
                    if (seen.Add(key)) q.Enqueue((nc, nr));
                }
            }
            return false;
        }
    }
}
