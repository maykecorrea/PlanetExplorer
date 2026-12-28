using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.FerrumIX
{
    public enum FerrumIXDilemmaChoice
    {
        None = 0,
        ShortcutExtract = 1,          // Atalho Rápido (1.0x inimigos, +350 SOB, sacrifica Dra. Neda)
        CompassionBrutalHorde = 2,    // Provação Termodinâmica (Horda Brutal, +110 Pó, salva Cúpula Sul)
        ThirdWayKineticBypass = 3     // Terceira Via — Bypass Cinético (requer Malha de Pressão, salva Dra. Neda)
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) de progresso cronológico da <b>3ª Fase — Ferrum-IX (Capítulo III)</b>.
    /// Serializado em <c>GameSession.FerrumIXProgressSerialized</c> e persistido pelo <c>SaveRepository</c>.
    /// </summary>
    [Serializable]
    public sealed class FerrumIXProgress
    {
        public bool IntroSeen;
        public bool DanteRecruited;
        public bool MetDoctorNeda;

        // Puzzle integrado: A Malha de Pressão (3 Manômetros)
        public bool ManometerAlphaEqualized;
        public bool ManometerBetaEqualized;
        public bool ManometerGammaEqualized;

        // Dilema Moral da Cúpula Sul (Dra. Neda & 400 Operários)
        public FerrumIXDilemmaChoice DilemmaChoice = FerrumIXDilemmaChoice.None;

        // Núcleo da Refinaria & Chefes
        public bool RefineryGateOpened;
        public bool SiegeWalkerDefeated;
        public bool KargosDefeated;
        public bool KineticCrystalClaimed;
        public bool Chapter03Completed;

        public HashSet<string> OpenedChests { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedCheckpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int ManometersEqualizedCount =>
            (ManometerAlphaEqualized ? 1 : 0) +
            (ManometerBetaEqualized ? 1 : 0) +
            (ManometerGammaEqualized ? 1 : 0);

        public bool PressureGridSolved => ManometerAlphaEqualized && ManometerBetaEqualized && ManometerGammaEqualized;

        public bool CanChooseThirdWay => PressureGridSolved;

        public bool CanOpenRefineryGate =>
            PressureGridSolved || DilemmaChoice != FerrumIXDilemmaChoice.None;

        public bool IsSouthDomeSaved =>
            DilemmaChoice == FerrumIXDilemmaChoice.CompassionBrutalHorde ||
            DilemmaChoice == FerrumIXDilemmaChoice.ThirdWayKineticBypass;

        public float BossHpMultiplier => DilemmaChoice == FerrumIXDilemmaChoice.CompassionBrutalHorde ? 1.45f : 1.0f;
        public float HordeEnemyMultiplier => DilemmaChoice == FerrumIXDilemmaChoice.CompassionBrutalHorde ? 2.8f
            : (DilemmaChoice == FerrumIXDilemmaChoice.ThirdWayKineticBypass ? 1.6f : 1.0f);
        public int ExtraHordeCount => DilemmaChoice == FerrumIXDilemmaChoice.CompassionBrutalHorde ? 6
            : (DilemmaChoice == FerrumIXDilemmaChoice.ThirdWayKineticBypass ? 2 : 0);

        public int ProgressStepCount
        {
            get
            {
                int steps = 0;
                if (DanteRecruited) steps++;
                if (PressureGridSolved) steps++;
                if (DilemmaChoice != FerrumIXDilemmaChoice.None) steps++;
                if (SiegeWalkerDefeated) steps++;
                if (KargosDefeated) steps++;
                if (KineticCrystalClaimed || Chapter03Completed) steps++;
                return steps;
            }
        }

        public const int TotalProgressSteps = 6;

        public string GetChronologicalObjectiveSummaryPt()
        {
            if (Chapter03Completed || KineticCrystalClaimed)
                return "Capítulo III concluído! Telemetria de Nó-Zero (Cap. IV) extraída — retorne à Nave-Mãe.";
            if (KargosDefeated)
                return "Recolha o Fragmento 3/7 — Cristal Cinético no pedestal da Caldeira do Núcleo (SE) [F].";
            if (SiegeWalkerDefeated)
                return "Avance à Caldeira do Núcleo (SE) e derrote o General Blindado Kargos (Lv. 34).";
            if (RefineryGateOpened)
                return "Atravesse o Portão Blindado da Refinaria e destrua o Andarilho de Cerco de Ferrum-IX.";
            if (!DanteRecruited)
                return "Fale com Dante Ferros [F] na Plataforma da Fumaça (03a NO) para recrutá-lo e mapear a refinaria.";
            if (!PressureGridSolved && DilemmaChoice == FerrumIXDilemmaChoice.None)
                return $"Equalize os 3 Manômetros da Malha de Pressão ({ManometersEqualizedCount}/3) a Nordeste ou fale com Dra. Neda na Cúpula Sul (SO).";
            if (DilemmaChoice == FerrumIXDilemmaChoice.None)
                return "Malha de Pressão equalizada! Fale com Dra. Neda na Cúpula Sul (SO) para ativar o Bypass Cinético (Terceira Via).";
            return "Siga ao Sudeste e destrave o Portão Blindado da Refinaria [F].";
        }

        public string GetChronologicalObjectiveSummaryEn()
        {
            if (Chapter03Completed || KineticCrystalClaimed)
                return "Chapter III complete! Node-Zero (Ch. IV) telemetry extracted — return to the Mothership.";
            if (KargosDefeated)
                return "Claim Fragment 3/7 — Kinetic Crystal at the Furnace Core pedestal (SE) [F].";
            if (SiegeWalkerDefeated)
                return "Enter the Furnace Core Arena (SE) and defeat Armored General Kargos (Lv. 34).";
            if (RefineryGateOpened)
                return "Cross the Refinery Blast Gate and destroy the Ferrum-IX Siege Walker.";
            if (!DanteRecruited)
                return "Speak with Dante Ferros [F] on the Smoke Platform (03a NW) to recruit him.";
            if (!PressureGridSolved && DilemmaChoice == FerrumIXDilemmaChoice.None)
                return $"Equalize the 3 Pressure Grid Manometers ({ManometersEqualizedCount}/3) NE, or meet Dr. Neda in the South Dome (SW).";
            if (DilemmaChoice == FerrumIXDilemmaChoice.None)
                return "Pressure Grid equalized! Meet Dr. Neda at the South Dome (SW) to trigger the Kinetic Bypass (Third Way).";
            return "Head Southeast and unlock the Refinery Blast Gate [F].";
        }

        /// <summary>Retorna (WorldX, WorldZ, ShortLabel) do próximo alvo cronológico no Minimapa (1000x1000m).</summary>
        public (float x, float z, string label) GetNextObjectiveWaypoint()
        {
            if (Chapter03Completed || KineticCrystalClaimed)
                return (-392f, 368f, "EXTRAÇÃO");
            if (KargosDefeated)
                return (322f, -214f, "CRISTAL 3");
            if (SiegeWalkerDefeated)
                return (290f, -240f, "KARGOS");
            if (RefineryGateOpened)
                return (186f, -304f, "ANDARILHO");
            if (!DanteRecruited)
                return (-332f, 326f, "DANTE");
            if (!ManometerAlphaEqualized)
                return (252f, 290f, "MANÔM. A");
            if (!ManometerBetaEqualized)
                return (348f, 286f, "MANÔM. B");
            if (!ManometerGammaEqualized)
                return (324f, 210f, "MANÔM. G");
            if (DilemmaChoice == FerrumIXDilemmaChoice.None)
                return (-320f, -262f, "DRA. NEDA");
            return (228f, -276f, "PORTÃO");
        }

        public string ToSaveString()
        {
            var sb = new StringBuilder(192);
            sb.Append("v1");
            sb.Append("|intro=").Append(IntroSeen ? "1" : "0");
            sb.Append("|dante=").Append(DanteRecruited ? "1" : "0");
            sb.Append("|neda=").Append(MetDoctorNeda ? "1" : "0");
            sb.Append("|ma=").Append(ManometerAlphaEqualized ? "1" : "0");
            sb.Append("|mb=").Append(ManometerBetaEqualized ? "1" : "0");
            sb.Append("|mg=").Append(ManometerGammaEqualized ? "1" : "0");
            sb.Append("|dil=").Append((int)DilemmaChoice);
            sb.Append("|gate=").Append(RefineryGateOpened ? "1" : "0");
            sb.Append("|walker=").Append(SiegeWalkerDefeated ? "1" : "0");
            sb.Append("|kargos=").Append(KargosDefeated ? "1" : "0");
            sb.Append("|crys=").Append(KineticCrystalClaimed ? "1" : "0");
            sb.Append("|done=").Append(Chapter03Completed ? "1" : "0");
            sb.Append("|chests=").Append(string.Join(",", OpenedChests));
            sb.Append("|cps=").Append(string.Join(",", ActivatedCheckpoints));
            return sb.ToString();
        }

        public static FerrumIXProgress FromSaveString(string raw)
        {
            var p = new FerrumIXProgress();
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
                    case "dante": p.DanteRecruited = v == "1"; break;
                    case "neda": p.MetDoctorNeda = v == "1"; break;
                    case "ma": p.ManometerAlphaEqualized = v == "1"; break;
                    case "mb": p.ManometerBetaEqualized = v == "1"; break;
                    case "mg": p.ManometerGammaEqualized = v == "1"; break;
                    case "dil":
                        if (int.TryParse(v, out int d) && d >= 0 && d <= 3)
                            p.DilemmaChoice = (FerrumIXDilemmaChoice)d;
                        break;
                    case "gate": p.RefineryGateOpened = v == "1"; break;
                    case "walker": p.SiegeWalkerDefeated = v == "1"; break;
                    case "kargos": p.KargosDefeated = v == "1"; break;
                    case "crys": p.KineticCrystalClaimed = v == "1"; break;
                    case "done": p.Chapter03Completed = v == "1"; break;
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
