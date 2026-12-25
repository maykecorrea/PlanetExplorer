using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.MarDeNevoa
{
    public enum MarDeNevoaDilemmaChoice
    {
        None = 0,
        ShortcutCalmRift = 1,       // Atalho da Fenda Calma (1.0x, +900 SOB, sacrifica 180 refugiados)
        CompassionFullTide = 2,     // Provação da Maré Inteira (3.0x Horda Brutal, +240 Pó, salva 180 refugiados)
        ThirdWayGravitySextant = 3  // Terceira Via — Sextante da Maré (requer enigma resolvido, 1.6x, salva comboio)
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) da <b>9ª Fase — Mar de Névoa Ômega (Capítulo IX)</b>.
    /// </summary>
    [Serializable]
    public sealed class MarDeNevoaProgress
    {
        public bool IntroSeen;
        public bool DarianRecruited;
        public bool FreightersContacted;

        // Enigma: O Sextante da Maré Gravitacional
        public bool CurrentAlphaAligned;
        public bool CurrentBetaAligned;
        public bool CurrentGammaAligned;
        public bool ConvoyMaskedByEclipse;

        // Dilema Moral: Os Três Cargueiros (180 Refugiados do Setor Sul)
        public MarDeNevoaDilemmaChoice DilemmaChoice = MarDeNevoaDilemmaChoice.None;

        public bool DreadnoughtBossDefeated;
        public bool LivingSextantClaimed;
        public int FreightersEscortedSafe; // 0..3
        public bool Chapter09Completed;

        public HashSet<string> OpenedChests { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedCheckpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool GravitySextantSolved => CurrentAlphaAligned && CurrentBetaAligned && CurrentGammaAligned && ConvoyMaskedByEclipse;
        public bool CanChooseThirdWay => GravitySextantSolved;

        public bool AreRefugeesSaved =>
            DilemmaChoice == MarDeNevoaDilemmaChoice.CompassionFullTide ||
            DilemmaChoice == MarDeNevoaDilemmaChoice.ThirdWayGravitySextant;

        public float BossHpMultiplier => DilemmaChoice == MarDeNevoaDilemmaChoice.CompassionFullTide ? 1.85f : 1.0f;

        public int ExtraHordeCount => DilemmaChoice == MarDeNevoaDilemmaChoice.CompassionFullTide ? 7
            : (DilemmaChoice == MarDeNevoaDilemmaChoice.ThirdWayGravitySextant ? 2 : 0);

        public const int TotalProgressSteps = 5;

        public int ProgressStepCount
        {
            get
            {
                int steps = 0;
                if (DarianRecruited) steps++;
                if (GravitySextantSolved) steps++;
                if (DilemmaChoice != MarDeNevoaDilemmaChoice.None) steps++;
                if (DreadnoughtBossDefeated) steps++;
                if (LivingSextantClaimed || Chapter09Completed) steps++;
                return steps;
            }
        }

        public string GetChronologicalObjectiveSummaryPt()
        {
            if (Chapter09Completed || LivingSextantClaimed)
                return "Capítulo IX concluído! Sextante Vivo ativo — conduza os 10 heróis ao Coração Estilhaçado de ANU (Cap. X).";
            if (DreadnoughtBossDefeated)
                return "Reivindique o Sextante Vivo na ponte da fragata Maré-Sem-Mapa [F].";
            if (!DarianRecruited)
                return "Aborde a fragata Maré-Sem-Mapa para recrutar Darian Locke (9/9).";
            if (!GravitySextantSolved && DilemmaChoice == MarDeNevoaDilemmaChoice.None)
                return "Alinhe as 3 correntes iônicas e mascare os 3 cargueiros civis com o eclipse.";
            if (DilemmaChoice == MarDeNevoaDilemmaChoice.None)
                return "Decida: Fenda Calma (abandona comboio) ou Maré Inteira (salva 180 refugiados).";
            return "Derrote o Capitão do Encouraçado Imperial (Lv. 92) e escolte os cargueiros.";
        }

        public string GetChronologicalObjectiveSummaryEn()
        {
            if (Chapter09Completed || LivingSextantClaimed)
                return "Chapter IX complete! Living Sextant active — lead all 10 heroes to the Shattered Heart of ANU (Ch. X).";
            if (DreadnoughtBossDefeated)
                return "Claim the Living Sextant on the bridge of the Unmapped Tide frigate [F].";
            if (!DarianRecruited)
                return "Board the Unmapped Tide frigate to recruit Darian Locke (9/9).";
            if (!GravitySextantSolved && DilemmaChoice == MarDeNevoaDilemmaChoice.None)
                return "Align all 3 ionic currents and mask the 3 civilian freighters with the eclipse.";
            if (DilemmaChoice == MarDeNevoaDilemmaChoice.None)
                return "Decide: Calm Rift shortcut or Full Tide defense to save the 180 refugees.";
            return "Defeat the Imperial Dreadnought Captain (Lv. 92) and clear the convoy path.";
        }

        public string ToSaveString()
        {
            var sb = new StringBuilder(224);
            sb.Append("v1");
            sb.Append("|intro=").Append(IntroSeen ? "1" : "0");
            sb.Append("|darian=").Append(DarianRecruited ? "1" : "0");
            sb.Append("|fr=").Append(FreightersContacted ? "1" : "0");
            sb.Append("|ca=").Append(CurrentAlphaAligned ? "1" : "0");
            sb.Append("|cb=").Append(CurrentBetaAligned ? "1" : "0");
            sb.Append("|cg=").Append(CurrentGammaAligned ? "1" : "0");
            sb.Append("|mask=").Append(ConvoyMaskedByEclipse ? "1" : "0");
            sb.Append("|dil=").Append((int)DilemmaChoice);
            sb.Append("|boss=").Append(DreadnoughtBossDefeated ? "1" : "0");
            sb.Append("|sex=").Append(LivingSextantClaimed ? "1" : "0");
            sb.Append("|esc=").Append(Math.Max(0, Math.Min(3, FreightersEscortedSafe)));
            sb.Append("|done=").Append(Chapter09Completed ? "1" : "0");
            sb.Append("|chests=").Append(string.Join(",", OpenedChests));
            sb.Append("|cps=").Append(string.Join(",", ActivatedCheckpoints));
            return sb.ToString();
        }

        public static MarDeNevoaProgress FromSaveString(string raw)
        {
            var p = new MarDeNevoaProgress();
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
                    case "darian": p.DarianRecruited = v == "1"; break;
                    case "fr": p.FreightersContacted = v == "1"; break;
                    case "ca": p.CurrentAlphaAligned = v == "1"; break;
                    case "cb": p.CurrentBetaAligned = v == "1"; break;
                    case "cg": p.CurrentGammaAligned = v == "1"; break;
                    case "mask": p.ConvoyMaskedByEclipse = v == "1"; break;
                    case "dil":
                        if (int.TryParse(v, out int d) && d >= 0 && d <= 3)
                            p.DilemmaChoice = (MarDeNevoaDilemmaChoice)d;
                        break;
                    case "boss": p.DreadnoughtBossDefeated = v == "1"; break;
                    case "sex": p.LivingSextantClaimed = v == "1"; break;
                    case "esc":
                        if (int.TryParse(v, out int e)) p.FreightersEscortedSafe = Math.Max(0, Math.Min(3, e));
                        break;
                    case "done": p.Chapter09Completed = v == "1"; break;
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
