using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.CoracaoAnu
{
    public enum CoracaoAnuDilemmaChoice
    {
        None = 0,
        ShortcutStaticControl = 1,   // Atalho da Estase (1.0x, +1200 SOB, Cicatriz Orbital)
        CompassionOpenHand = 2,      // Provação da Borboleta (3.0x Horda, +320 Pó, Asas Borboleta Cósmica)
        ThirdWayThreeVisions = 3     // Terceira Via — Síntese das Três Visões (requer enigma resolvido, 1.6x)
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) do <b>Capítulo X (Coração de ANU)</b> e do <b>Epílogo (Porto Livre)</b>.
    /// </summary>
    [Serializable]
    public sealed class CoracaoAnuProgress
    {
        public bool IntroSeen;
        public bool AllTenHeroesAssembled;

        // Batalha Final em 3 Planos — A Síntese das Três Visões
        public bool PastPlaneCleared;    // Loops Mortais (Rhea / Dante / Darian)
        public bool PresentPlaneCleared; // Noite Eterna (Korr / Nyra / Selene & Noxian)
        public bool FuturePlaneCleared;  // Sentença Fixa (Lucien / Kieran)

        public CoracaoAnuDilemmaChoice DilemmaChoice = CoracaoAnuDilemmaChoice.None;
        public bool MalakorDefeated;
        public bool ButterflyAwakened;
        public string EpilogueMonumentId = "";
        public bool Chapter10Completed;
        public bool EpilogueCompleted;

        public HashSet<string> OpenedChests { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedCheckpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool HasOpenedChest(string chestId) =>
            !string.IsNullOrWhiteSpace(chestId) && OpenedChests.Contains(chestId.Trim());

        public bool MarkChestOpened(string chestId) =>
            !string.IsNullOrWhiteSpace(chestId) && OpenedChests.Add(chestId.Trim());

        public bool ThreeVisionsSolved => PastPlaneCleared && PresentPlaneCleared && FuturePlaneCleared;
        public bool CanChooseThirdWay => ThreeVisionsSolved;

        public bool IsFreeWillSaved =>
            DilemmaChoice == CoracaoAnuDilemmaChoice.CompassionOpenHand ||
            DilemmaChoice == CoracaoAnuDilemmaChoice.ThirdWayThreeVisions;

        public float BossHpMultiplier => DilemmaChoice == CoracaoAnuDilemmaChoice.CompassionOpenHand ? 1.85f : 1.0f;
        public int BossAtkBonus => DilemmaChoice == CoracaoAnuDilemmaChoice.CompassionOpenHand ? 15 : 0;

        public int ExtraHordeCount => DilemmaChoice == CoracaoAnuDilemmaChoice.CompassionOpenHand ? 7
            : (DilemmaChoice == CoracaoAnuDilemmaChoice.ThirdWayThreeVisions ? 2 : 0);

        public const int TotalProgressSteps = 6;

        public int ProgressStepCount
        {
            get
            {
                int steps = 0;
                if (AllTenHeroesAssembled) steps++;
                if (ThreeVisionsSolved) steps++;
                if (DilemmaChoice != CoracaoAnuDilemmaChoice.None) steps++;
                if (MalakorDefeated) steps++;
                if (ButterflyAwakened || Chapter10Completed) steps++;
                if (EpilogueCompleted) steps++;
                return steps;
            }
        }

        public string GetChronologicalObjectiveSummaryPt()
        {
            if (EpilogueCompleted)
                return "Crônicas de ANU concluídas! Bem-vindo ao Pós-Jogo das 22 Supremas Divindades no Porto Livre.";
            if (Chapter10Completed || ButterflyAwakened)
                return "Epílogo — Porto Livre de ANU: celebre com a tripulação e os sobreviventes para concluir as Crônicas!";
            if (MalakorDefeated)
                return "O Momento da Borboleta: abra os dedos, desperte o pólen luminoso e escolha o Monumento do Epílogo.";
            if (!AllTenHeroesAssembled)
                return "Reúna os 10 Heróis Unidos no Salão Flutuante do Coração de ANU.";
            if (!ThreeVisionsSolved)
                return "Purifique os 3 Planos de Malakor (Passado, Presente e Futuro) na Síntese das Três Visões.";
            if (DilemmaChoice == CoracaoAnuDilemmaChoice.None)
                return "Decida o destino do Livre-Arbítrio da Galáxia diante do Trono da Convergência.";
            return "Enfrente Arquiteto Malakor (Golpe da Convergência) com os 10 heróis!";
        }

        public string GetChronologicalObjectiveSummaryEn()
        {
            if (EpilogueCompleted)
                return "Chronicles of ANU complete! Welcome to the Post-Game of the 22 Supreme Deities at the Free Port.";
            if (Chapter10Completed || ButterflyAwakened)
                return "Epilogue — Free Port of ANU: celebrate with your crew and saved anchors to complete the Chronicles!";
            if (MalakorDefeated)
                return "Moment of the Butterfly: open your fingers, release the luminous pollen, and pick your Epilogue Monument.";
            if (!AllTenHeroesAssembled)
                return "Gather all 10 United Heroes in the Floating Hall of the Heart of ANU.";
            if (!ThreeVisionsSolved)
                return "Clear all 3 planes of Malakor (Past, Present, and Future) in the Synthesis of Three Visions.";
            if (DilemmaChoice == CoracaoAnuDilemmaChoice.None)
                return "Decide the fate of Galactic Free Will at the Throne of Convergence.";
            return "Face Architect Malakor (Convergence Strike) alongside all 10 heroes!";
        }

        public string ToSaveString()
        {
            var sb = new StringBuilder(224);
            sb.Append("v1");
            sb.Append("|intro=").Append(IntroSeen ? "1" : "0");
            sb.Append("|ten=").Append(AllTenHeroesAssembled ? "1" : "0");
            sb.Append("|past=").Append(PastPlaneCleared ? "1" : "0");
            sb.Append("|pres=").Append(PresentPlaneCleared ? "1" : "0");
            sb.Append("|fut=").Append(FuturePlaneCleared ? "1" : "0");
            sb.Append("|dil=").Append((int)DilemmaChoice);
            sb.Append("|boss=").Append(MalakorDefeated ? "1" : "0");
            sb.Append("|but=").Append(ButterflyAwakened ? "1" : "0");
            sb.Append("|mon=").Append(EpilogueMonumentId ?? "");
            sb.Append("|c10=").Append(Chapter10Completed ? "1" : "0");
            sb.Append("|epi=").Append(EpilogueCompleted ? "1" : "0");
            sb.Append("|chests=").Append(string.Join(",", OpenedChests));
            sb.Append("|cps=").Append(string.Join(",", ActivatedCheckpoints));
            return sb.ToString();
        }

        public static CoracaoAnuProgress FromSaveString(string raw)
        {
            var p = new CoracaoAnuProgress();
            if (string.IsNullOrWhiteSpace(raw)) return p;
            var parts = raw.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq <= 0) continue;
                string k = parts[i].Substring(0, eq).Trim();
                string v = parts[i].Substring(eq + 1).Trim();
                switch (k)
                {
                    case "intro": p.IntroSeen = v == "1"; break;
                    case "ten": p.AllTenHeroesAssembled = v == "1"; break;
                    case "past": p.PastPlaneCleared = v == "1"; break;
                    case "pres": p.PresentPlaneCleared = v == "1"; break;
                    case "fut": p.FuturePlaneCleared = v == "1"; break;
                    case "dil":
                        if (int.TryParse(v, out int d) && d >= 0 && d <= 3)
                            p.DilemmaChoice = (CoracaoAnuDilemmaChoice)d;
                        break;
                    case "boss": p.MalakorDefeated = v == "1"; break;
                    case "but": p.ButterflyAwakened = v == "1"; break;
                    case "mon": p.EpilogueMonumentId = v; break;
                    case "c10": p.Chapter10Completed = v == "1"; break;
                    case "epi": p.EpilogueCompleted = v == "1"; break;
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
