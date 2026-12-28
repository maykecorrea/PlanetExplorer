using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.MiragemDeVidro
{
    public enum MiragemDilemmaChoice
    {
        None = 0,
        ShortcutCauterize = 1,       // Atalho da Cauterização (1.0x inimigos, +300 XP, sacrifica Noviço Elien)
        CompassionBlindSpot = 2,     // Provação do Ponto Cego (Horda Brutal, Boss 1.50x HP, +140 Pó, salva Elien)
        ThirdWaySynapticCut = 3      // Terceira Via — Corte Sináptico (requer Xadrez Invertido 3/3, +115 Pó, salva Elien)
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) de progresso cronológico da <b>5ª Fase — Miragem de Vidro (Capítulo V)</b>.
    /// Serializado em <c>GameSession.MiragemProgressSerialized</c> e persistido pelo <c>SaveRepository</c>.
    /// </summary>
    [Serializable]
    public sealed class MiragemProgress
    {
        public bool IntroSeen;
        public bool LucienRecruited;
        public bool MetElien;

        // Enigma integrado: O Xadrez da Causalidade Invertida (3 Peças/Casas Proféticas)
        public bool ChessRookInverted;
        public bool ChessBishopInverted;
        public bool ChessKingInverted;

        // Dilema Moral do Noviço Cego Elien
        public MiragemDilemmaChoice DilemmaChoice = MiragemDilemmaChoice.None;

        // Labirinto Psíquico & Chefes
        public bool LabyrinthSealOpened;
        public bool SphinxMiniBossDefeated;
        public bool ParasiteBossDefeated;
        public bool CrystalClaimed;
        public bool Chapter05Completed;

        public HashSet<string> OpenedChests { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedCheckpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int ChessPiecesInvertedCount =>
            (ChessRookInverted ? 1 : 0) +
            (ChessBishopInverted ? 1 : 0) +
            (ChessKingInverted ? 1 : 0);

        public bool ChessPuzzleSolved => ChessRookInverted && ChessBishopInverted && ChessKingInverted;

        public bool CanChooseThirdWay => ChessPuzzleSolved;

        public bool CanOpenLabyrinthSeal =>
            ChessPuzzleSolved || DilemmaChoice != MiragemDilemmaChoice.None;

        public bool IsElienSaved =>
            DilemmaChoice == MiragemDilemmaChoice.CompassionBlindSpot ||
            DilemmaChoice == MiragemDilemmaChoice.ThirdWaySynapticCut;

        public float BossHpMultiplier => DilemmaChoice == MiragemDilemmaChoice.CompassionBlindSpot ? 1.50f : 1.0f;

        public float HordeEnemyMultiplier => DilemmaChoice == MiragemDilemmaChoice.CompassionBlindSpot ? 3.0f
            : (DilemmaChoice == MiragemDilemmaChoice.ThirdWaySynapticCut ? 1.6f : 1.0f);

        public int ExtraHordeCount => DilemmaChoice == MiragemDilemmaChoice.CompassionBlindSpot ? 7
            : (DilemmaChoice == MiragemDilemmaChoice.ThirdWaySynapticCut ? 2 : 0);

        public int ProgressStepCount
        {
            get
            {
                int steps = 0;
                if (LucienRecruited) steps++;
                if (ChessPuzzleSolved) steps++;
                if (DilemmaChoice != MiragemDilemmaChoice.None) steps++;
                if (SphinxMiniBossDefeated) steps++;
                if (ParasiteBossDefeated) steps++;
                if (CrystalClaimed || Chapter05Completed) steps++;
                return steps;
            }
        }

        public const int TotalProgressSteps = 6;

        public string GetChronologicalObjectiveSummaryPt()
        {
            if (Chapter05Completed || CrystalClaimed)
                return "Capítulo V concluído! Raiz biológica rastreada até a Selva Venenosa de Vyr (Cap. VI) — retorne à Nave-Mãe.";
            if (ParasiteBossDefeated)
                return "Recolha o Fragmento 5/7 — Cristal do Futuro no altar do Oráculo Silencioso (NE) [F].";
            if (LabyrinthSealOpened)
                return "Avance à Arena do Oráculo Silencioso (NE) e derrote o Parasita Psíquico da Noite Eterna (Lv. 68).";
            if (!LucienRecruited)
                return "Fale com Lucien Vey [F] no Atracadouro das Correntes (05a SO) para recrutá-lo e mapear o mosteiro.";
            if (!ChessPuzzleSolved && DilemmaChoice == MiragemDilemmaChoice.None)
                return $"Inverta as 3 Peças do Xadrez da Causalidade ({ChessPiecesInvertedCount}/3) no Tabuleiro Monumental (Norte) ou fale com o Noviço Cego Elien (Oeste).";
            if (DilemmaChoice == MiragemDilemmaChoice.None)
                return "Tabuleiro invertido! Fale com o Noviço Cego Elien no Claustro Branco (Oeste) para realizar o Corte Sináptico (Terceira Via).";
            if (!SphinxMiniBossDefeated)
                return "Atravesse a Cripta Branca (Leste) contra a Esfinge de Vidro (Lv. 65) ou abra o Selo do Ponto Cego (NE) [F].";
            return "Siga a Nordeste e abra o Selo do Ponto Cego do Labirinto Psíquico (NE) [F].";
        }

        public string GetChronologicalObjectiveSummaryEn()
        {
            if (Chapter05Completed || CrystalClaimed)
                return "Chapter V complete! Biological root traced to the Venomous Jungle of Vyr (Ch. VI) — return to the Mothership.";
            if (ParasiteBossDefeated)
                return "Claim Fragment 5/7 — Future Crystal at the Silent Oracle altar (NE) [F].";
            if (LabyrinthSealOpened)
                return "Enter the Silent Oracle Arena (NE) and defeat the Psychic Parasite of Eternal Night (Lv. 68).";
            if (!LucienRecruited)
                return "Speak with Lucien Vey [F] on the Chain Bridge Pier (05a SW) to recruit him and chart the monastery.";
            if (!ChessPuzzleSolved && DilemmaChoice == MiragemDilemmaChoice.None)
                return $"Invert the 3 Causal Chessboard Pieces ({ChessPiecesInvertedCount}/3) on the Monumental Chessboard (North) or speak with Blind Novice Elien (West).";
            if (DilemmaChoice == MiragemDilemmaChoice.None)
                return "Chessboard inverted! Speak with Blind Novice Elien in the White Cloister (West) to perform the Synaptic Cut (Third Way).";
            if (!SphinxMiniBossDefeated)
                return "Challenge the Mirage Glass Sphinx (Lv. 65) in the White Crypt (East) or unlock the Blind-Spot Seal (NE) [F].";
            return "Head Northeast and unlock the Blind-Spot Seal of the Psychic Labyrinth (NE) [F].";
        }

        /// <summary>Retorna (WorldX, WorldZ, ShortLabel) do próximo alvo cronológico no Minimapa (1000x1000m).</summary>
        public (float x, float z, string label) GetNextObjectiveWaypoint()
        {
            if (Chapter05Completed || CrystalClaimed)
                return (-340f, -384f, "EXTRAÇÃO");
            if (ParasiteBossDefeated)
                return (354f, 354f, "CRISTAL 5");
            if (LabyrinthSealOpened)
                return (320f, 320f, "PARASITA");
            if (!LucienRecruited)
                return (-320f, -332f, "LUCIEN");
            if (!ChessRookInverted)
                return (-82f, 316f, "TORRE");
            if (!ChessBishopInverted)
                return (-38f, 316f, "BISPO");
            if (!ChessKingInverted)
                return (-60f, 368f, "REI INV.");
            if (DilemmaChoice == MiragemDilemmaChoice.None)
                return (-336f, 92f, "ELIEN");
            if (!SphinxMiniBossDefeated)
                return (346f, -58f, "ESFINGE");
            return (270f, 270f, "SELO NE");
        }

        public string ToSaveString()
        {
            var sb = new StringBuilder(208);
            sb.Append("v1");
            sb.Append("|intro=").Append(IntroSeen ? "1" : "0");
            sb.Append("|lucien=").Append(LucienRecruited ? "1" : "0");
            sb.Append("|elien=").Append(MetElien ? "1" : "0");
            sb.Append("|rook=").Append(ChessRookInverted ? "1" : "0");
            sb.Append("|bishop=").Append(ChessBishopInverted ? "1" : "0");
            sb.Append("|king=").Append(ChessKingInverted ? "1" : "0");
            sb.Append("|dil=").Append((int)DilemmaChoice);
            sb.Append("|seal=").Append(LabyrinthSealOpened ? "1" : "0");
            sb.Append("|sphinx=").Append(SphinxMiniBossDefeated ? "1" : "0");
            sb.Append("|parasite=").Append(ParasiteBossDefeated ? "1" : "0");
            sb.Append("|crys=").Append(CrystalClaimed ? "1" : "0");
            sb.Append("|done=").Append(Chapter05Completed ? "1" : "0");
            sb.Append("|chests=").Append(string.Join(",", OpenedChests));
            sb.Append("|cps=").Append(string.Join(",", ActivatedCheckpoints));
            return sb.ToString();
        }

        public static MiragemProgress FromSaveString(string raw)
        {
            var p = new MiragemProgress();
            if (string.IsNullOrWhiteSpace(raw)) return p;
            var parts = raw.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                string kv = parts[i];
                int eq = kv.IndexOf('=');
                if (eq <= 0) continue;
                string k = kv.Substring(0, eq).Trim();
                string v = kv.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "intro": p.IntroSeen = v == "1"; break;
                    case "lucien": p.LucienRecruited = v == "1"; break;
                    case "elien": p.MetElien = v == "1"; break;
                    case "rook": p.ChessRookInverted = v == "1"; break;
                    case "bishop": p.ChessBishopInverted = v == "1"; break;
                    case "king": p.ChessKingInverted = v == "1"; break;
                    case "dil":
                        if (int.TryParse(v, out int d) && d >= 0 && d <= 3)
                            p.DilemmaChoice = (MiragemDilemmaChoice)d;
                        break;
                    case "seal": p.LabyrinthSealOpened = v == "1"; break;
                    case "sphinx": p.SphinxMiniBossDefeated = v == "1"; break;
                    case "parasite": p.ParasiteBossDefeated = v == "1"; break;
                    case "crys": p.CrystalClaimed = v == "1"; break;
                    case "done": p.Chapter05Completed = v == "1"; break;
                    case "chests":
                        if (!string.IsNullOrWhiteSpace(v))
                            foreach (var id in v.Split(','))
                                if (!string.IsNullOrWhiteSpace(id)) p.OpenedChests.Add(id.Trim());
                        break;
                    case "cps":
                        if (!string.IsNullOrWhiteSpace(v))
                            foreach (var id in v.Split(','))
                                if (!string.IsNullOrWhiteSpace(id)) p.ActivatedCheckpoints.Add(id.Trim());
                        break;
                }
            }
            return p;
        }
    }
}
