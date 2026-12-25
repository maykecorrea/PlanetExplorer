using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.FendaDestrocos
{
    public enum FendaDestrocosDilemmaChoice
    {
        None = 0,
        ShortcutPragmatic = 1,       // Atalho Pragmático (1.0x inimigos, +550 SOB, sacrifica Piloto-Batedora Vex)
        CompassionExtendedHand = 2,  // Provação da Mão Estendida (2.8x Horda Brutal, +175 Pó, salva Vex)
        ThirdWayPhaseAnchors = 3     // Terceira Via — Âncoras de Fase (requer enigma resolvido, 1.6x, salva Vex)
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) da <b>7ª Fase — Fenda dos Destroços (Capítulo VII)</b>.
    /// </summary>
    [Serializable]
    public sealed class FendaDestrocosProgress
    {
        public bool IntroSeen;
        public bool KieranRecruited;
        public bool MetVex;

        // Puzzle integrado: Âncoras na Realidade Partida (3 faróis de salto entre Plano A e Plano B)
        public bool BeaconAlphaAnchored;
        public bool BeaconBetaAnchored;
        public bool BeaconGammaAnchored;

        // Dilema Moral: A Passarela sobre o Abismo (Piloto-Batedora Vex)
        public FendaDestrocosDilemmaChoice DilemmaChoice = FendaDestrocosDilemmaChoice.None;

        // Abordagem do Cruzador Sombrio & conclusão
        public bool CruiserAirlockOpened;
        public bool RiftEncountersClearedCount_Flag;
        public int RiftBattlesWon;
        public bool CommanderBossDefeated;
        public bool EclipseMapClaimed;
        public bool Chapter07Completed;

        public HashSet<string> OpenedChests { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedCheckpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int AnchoredBeaconsCount =>
            (BeaconAlphaAnchored ? 1 : 0) +
            (BeaconBetaAnchored ? 1 : 0) +
            (BeaconGammaAnchored ? 1 : 0);

        public bool RealityAnchorsSolved =>
            BeaconAlphaAnchored && BeaconBetaAnchored && BeaconGammaAnchored;

        public bool CanChooseThirdWay => RealityAnchorsSolved;

        public bool CanOpenCruiserAirlock =>
            RealityAnchorsSolved || DilemmaChoice != FendaDestrocosDilemmaChoice.None;

        public bool IsVexSaved =>
            DilemmaChoice == FendaDestrocosDilemmaChoice.CompassionExtendedHand ||
            DilemmaChoice == FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors;

        public float BossHpMultiplier => DilemmaChoice == FendaDestrocosDilemmaChoice.CompassionExtendedHand ? 1.75f : 1.0f;

        public int ExtraHordeCount => DilemmaChoice == FendaDestrocosDilemmaChoice.CompassionExtendedHand ? 6
            : (DilemmaChoice == FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors ? 2 : 0);

        public const int TotalProgressSteps = 6;

        public int ProgressStepCount
        {
            get
            {
                int steps = 0;
                if (KieranRecruited) steps++;
                if (RealityAnchorsSolved) steps++;
                if (DilemmaChoice != FendaDestrocosDilemmaChoice.None) steps++;
                if (RiftBattlesWon >= 2 || RiftEncountersClearedCount_Flag) steps++;
                if (CommanderBossDefeated) steps++;
                if (EclipseMapClaimed || Chapter07Completed) steps++;
                return steps;
            }
        }

        public string GetChronologicalObjectiveSummaryPt()
        {
            if (Chapter07Completed || EclipseMapClaimed)
                return "Capítulo VII concluído! Mapa do Santuário do Eclipse obtido — avance para o Ato VIII do Cosmos.";
            if (CommanderBossDefeated)
                return "Recolha o Mapa do Santuário do Eclipse no console do Cruzador Sombrio [F].";
            if (!KieranRecruited)
                return "Encontre Kieran Ashvale entre os cascos da Fenda dos Destroços para recrutá-lo.";
            if (!RealityAnchorsSolved && DilemmaChoice == FendaDestrocosDilemmaChoice.None)
                return $"Religue os 3 Faróis de Salto da Realidade Partida ({AnchoredBeaconsCount}/3) ou alcance o rebocador de Vex.";
            if (DilemmaChoice == FendaDestrocosDilemmaChoice.None)
                return "Faróis ancorados! Decida na Passarela sobre o Abismo o destino da Piloto-Batedora Vex.";
            if (RiftBattlesWon < 2 && !RiftEncountersClearedCount_Flag)
                return $"Vença os encontros de abordagem na Fenda ({Math.Min(RiftBattlesWon, 2)}/2).";
            return "Derrote o Comandante do Cruzador Sombrio (Lv. 82) para escapar com o Mapa do Eclipse.";
        }

        public string GetChronologicalObjectiveSummaryEn()
        {
            if (Chapter07Completed || EclipseMapClaimed)
                return "Chapter VII complete! Sanctuary of Eclipse map secured — advance to Cosmic Act VIII.";
            if (CommanderBossDefeated)
                return "Claim the Sanctuary of Eclipse Map at the Dark Cruiser bridge console [F].";
            if (!KieranRecruited)
                return "Find Kieran Ashvale among the shattered hulls of the Debris Rift to recruit him.";
            if (!RealityAnchorsSolved && DilemmaChoice == FendaDestrocosDilemmaChoice.None)
                return $"Restore the 3 Split-Reality Jump Beacons ({AnchoredBeaconsCount}/3) or reach Vex's tugboat.";
            if (DilemmaChoice == FendaDestrocosDilemmaChoice.None)
                return "Beacons anchored! Decide Scout Pilot Vex's fate at the Abyssal Catwalk.";
            if (RiftBattlesWon < 2 && !RiftEncountersClearedCount_Flag)
                return $"Clear the Rift boarding skirmishes ({Math.Min(RiftBattlesWon, 2)}/2).";
            return "Defeat the Dark Cruiser Commander (Lv. 82) to escape with the Eclipse Map.";
        }

        public string ToSaveString()
        {
            var sb = new StringBuilder(224);
            sb.Append("v1");
            sb.Append("|intro=").Append(IntroSeen ? "1" : "0");
            sb.Append("|kieran=").Append(KieranRecruited ? "1" : "0");
            sb.Append("|vex=").Append(MetVex ? "1" : "0");
            sb.Append("|ba=").Append(BeaconAlphaAnchored ? "1" : "0");
            sb.Append("|bb=").Append(BeaconBetaAnchored ? "1" : "0");
            sb.Append("|bg=").Append(BeaconGammaAnchored ? "1" : "0");
            sb.Append("|dil=").Append((int)DilemmaChoice);
            sb.Append("|lock=").Append(CruiserAirlockOpened ? "1" : "0");
            sb.Append("|wins=").Append(Math.Max(0, RiftBattlesWon));
            sb.Append("|rf=").Append(RiftEncountersClearedCount_Flag ? "1" : "0");
            sb.Append("|boss=").Append(CommanderBossDefeated ? "1" : "0");
            sb.Append("|map=").Append(EclipseMapClaimed ? "1" : "0");
            sb.Append("|done=").Append(Chapter07Completed ? "1" : "0");
            sb.Append("|chests=").Append(string.Join(",", OpenedChests));
            sb.Append("|cps=").Append(string.Join(",", ActivatedCheckpoints));
            return sb.ToString();
        }

        public static FendaDestrocosProgress FromSaveString(string raw)
        {
            var p = new FendaDestrocosProgress();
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
                    case "kieran": p.KieranRecruited = v == "1"; break;
                    case "vex": p.MetVex = v == "1"; break;
                    case "ba": p.BeaconAlphaAnchored = v == "1"; break;
                    case "bb": p.BeaconBetaAnchored = v == "1"; break;
                    case "bg": p.BeaconGammaAnchored = v == "1"; break;
                    case "dil":
                        if (int.TryParse(v, out int d) && d >= 0 && d <= 3)
                            p.DilemmaChoice = (FendaDestrocosDilemmaChoice)d;
                        break;
                    case "lock": p.CruiserAirlockOpened = v == "1"; break;
                    case "wins":
                        if (int.TryParse(v, out int w) && w >= 0) p.RiftBattlesWon = w;
                        break;
                    case "rf": p.RiftEncountersClearedCount_Flag = v == "1"; break;
                    case "boss": p.CommanderBossDefeated = v == "1"; break;
                    case "map": p.EclipseMapClaimed = v == "1"; break;
                    case "done": p.Chapter07Completed = v == "1"; break;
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
