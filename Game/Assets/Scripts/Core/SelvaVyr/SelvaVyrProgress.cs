using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.SelvaVyr
{
    public enum SelvaVyrDilemmaChoice
    {
        None = 0,
        ShortcutDirectHunt = 1,          // Atalho da Caçada Direta (1.0x inimigos, +450 SOB, sacrifica Cria Albina)
        CompassionFragileLife = 2,       // Provação da Vida Frágil (Horda Brutal, +155 Pó, salva Cria Albina)
        ThirdWayContainmentSpores = 3    // Terceira Via — Esporos de Contenção (requer Respiração da Copa-Mãe, salva Cria Albina)
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) de progresso cronológico da <b>6ª Fase — Selva Venenosa de Vyr (Capítulo VI)</b>.
    /// Serializado em <c>GameSession.SelvaVyrProgressSerialized</c> e persistido pelo <c>SaveRepository</c>.
    /// </summary>
    [Serializable]
    public sealed class SelvaVyrProgress
    {
        public bool IntroSeen;
        public bool NyraRecruited;
        public bool MetCriaAlbina;

        // Puzzle integrado: A Respiração da Copa-Mãe (3 Flores-Mãe)
        public bool MotherFlowerAlphaPollinated;
        public bool MotherFlowerBetaPollinated;
        public bool MotherFlowerGammaPollinated;

        // Dilema Moral do Berçário Dracônico (Cria Albina da Copa-Mãe sob ameaça da Draga Incendiária)
        public SelvaVyrDilemmaChoice DilemmaChoice = SelvaVyrDilemmaChoice.None;

        // Santuário da Draga Alquímica & Chefes
        public bool DredgeBarrierOpened;
        public bool SovereignMiniBossDefeated;
        public bool AlchemistBossDefeated;
        public bool CrystalClaimed;
        public bool Chapter06Completed;

        public HashSet<string> OpenedChests { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedCheckpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int MotherFlowersPollinatedCount =>
            (MotherFlowerAlphaPollinated ? 1 : 0) +
            (MotherFlowerBetaPollinated ? 1 : 0) +
            (MotherFlowerGammaPollinated ? 1 : 0);

        public bool CanopyBreathSolved =>
            MotherFlowerAlphaPollinated && MotherFlowerBetaPollinated && MotherFlowerGammaPollinated;

        public bool CanChooseThirdWay => CanopyBreathSolved;

        public bool CanOpenDredgeBarrier =>
            CanopyBreathSolved || DilemmaChoice != SelvaVyrDilemmaChoice.None;

        public bool IsCriaAlbinaSaved =>
            DilemmaChoice == SelvaVyrDilemmaChoice.CompassionFragileLife ||
            DilemmaChoice == SelvaVyrDilemmaChoice.ThirdWayContainmentSpores;

        public float BossHpMultiplier => DilemmaChoice == SelvaVyrDilemmaChoice.CompassionFragileLife ? 1.80f : 1.0f;

        public float HordeEnemyMultiplier => DilemmaChoice == SelvaVyrDilemmaChoice.CompassionFragileLife ? 3.0f
            : (DilemmaChoice == SelvaVyrDilemmaChoice.ThirdWayContainmentSpores ? 1.6f : 1.0f);

        public int ExtraHordeCount => DilemmaChoice == SelvaVyrDilemmaChoice.CompassionFragileLife ? 7
            : (DilemmaChoice == SelvaVyrDilemmaChoice.ThirdWayContainmentSpores ? 2 : 0);

        public int ProgressStepCount
        {
            get
            {
                int steps = 0;
                if (NyraRecruited) steps++;
                if (CanopyBreathSolved) steps++;
                if (DilemmaChoice != SelvaVyrDilemmaChoice.None) steps++;
                if (SovereignMiniBossDefeated) steps++;
                if (AlchemistBossDefeated) steps++;
                if (CrystalClaimed || Chapter06Completed) steps++;
                return steps;
            }
        }

        public const int TotalProgressSteps = 6;

        public string GetChronologicalObjectiveSummaryPt()
        {
            if (Chapter06Completed || CrystalClaimed)
                return "Capítulo VI concluído! Pulso do 7º Fragmento sentido na Fenda dos Destroços (Cap. VII) — retorne à Nave-Mãe.";
            if (AlchemistBossDefeated)
                return "Recolha o Fragmento 6/7 — Cristal da Vida no altar do Santuário da Draga [F].";
            if (DredgeBarrierOpened)
                return "Invada a Arena da Draga Incendiária (Norte) e derrote o Alquimista Corrompido da Ordem (Lv. 78).";
            if (!NyraRecruited)
                return "Fale com Nyra Astria [F] no Pântano de Esporos (06a) para recrutá-la e despertar a Copa-Mãe.";
            if (!CanopyBreathSolved && DilemmaChoice == SelvaVyrDilemmaChoice.None)
                return $"Polinize as 3 Flores-Mãe da Respiração da Copa-Mãe ({MotherFlowersPollinatedCount}/3) em 06a/06b ou ajude a Cria Albina em 06c (Leste).";
            if (DilemmaChoice == SelvaVyrDilemmaChoice.None)
                return "Respiração da Copa-Mãe restaurada! Fale com a Cria Albina no Berçário Dracônico (06c Leste) para ativar os Esporos de Contenção.";
            if (!SovereignMiniBossDefeated)
                return "Derrote a Soberana Bioluminescente de Vyr (Lv. 75) em 06c ou siga ao Norte para destravar a Barreira de Esporos [F].";
            return "Siga ao Norte e destrave a Barreira de Esporos / Comporta Alquímica [F] para enfrentar o Alquimista Corrompido.";
        }

        public string GetChronologicalObjectiveSummaryEn()
        {
            if (Chapter06Completed || CrystalClaimed)
                return "Chapter VI complete! Pulse of the final fragment detected in the Debris Rift (Ch. VII) — return to the Mothership.";
            if (AlchemistBossDefeated)
                return "Claim Fragment 6/7 — Crystal of Life at the North Dredge Sanctuary altar [F].";
            if (DredgeBarrierOpened)
                return "Enter the Incendiary Dredge Arena (North) and defeat the Corrupted Order Alchemist (Lv. 78).";
            if (!NyraRecruited)
                return "Speak with Nyra Astria [F] in the Spore Swamp (06a) to recruit her and awaken the Mother-Canopy.";
            if (!CanopyBreathSolved && DilemmaChoice == SelvaVyrDilemmaChoice.None)
                return $"Pollinate the 3 Mother-Flowers ({MotherFlowersPollinatedCount}/3) across 06a/06b, or aid the Albino Hatchling in 06c (East).";
            if (DilemmaChoice == SelvaVyrDilemmaChoice.None)
                return "Mother-Canopy Breath restored! Visit the Albino Hatchling in the Draconic Nursery (06c East) for the Third Way.";
            if (!SovereignMiniBossDefeated)
                return "Defeat the Bioluminescent Sovereign of Vyr (Lv. 75) in 06c or head North to unlock the Spore Barrier [F].";
            return "Head North and unlock the Alchemical Spore Barrier [F] to confront the Corrupted Alchemist.";
        }

        /// <summary>Retorna (WorldX, WorldZ, ShortLabel) do próximo alvo cronológico no Minimapa (2000x2000m).</summary>
        public (float x, float z, string label) GetNextObjectiveWaypoint()
        {
            if (Chapter06Completed || CrystalClaimed)
                return (-320f, -396f, "EXTRAÇÃO");
            if (AlchemistBossDefeated)
                return (60f, 412f, "CRISTAL 6");
            if (DredgeBarrierOpened)
                return (60f, 370f, "ALQUIMISTA");
            if (!NyraRecruited)
                return (-300f, -350f, "NYRA");
            if (!MotherFlowerAlphaPollinated)
                return (-276f, -330f, "FLOR ALFA");
            if (!MotherFlowerBetaPollinated)
                return (-354f, -4f, "FLOR BETA");
            if (!MotherFlowerGammaPollinated)
                return (-362f, 86f, "FLOR GAMA");
            if (DilemmaChoice == SelvaVyrDilemmaChoice.None)
                return (344f, 72f, "CRIA ALBINA");
            if (!SovereignMiniBossDefeated)
                return (358f, 122f, "SOBERANA");
            return (60f, 308f, "BARREIRA");
        }

        public string ToSaveString()
        {
            var sb = new StringBuilder(224);
            sb.Append("v1");
            sb.Append("|intro=").Append(IntroSeen ? "1" : "0");
            sb.Append("|nyra=").Append(NyraRecruited ? "1" : "0");
            sb.Append("|cria=").Append(MetCriaAlbina ? "1" : "0");
            sb.Append("|fa=").Append(MotherFlowerAlphaPollinated ? "1" : "0");
            sb.Append("|fb=").Append(MotherFlowerBetaPollinated ? "1" : "0");
            sb.Append("|fg=").Append(MotherFlowerGammaPollinated ? "1" : "0");
            sb.Append("|dil=").Append((int)DilemmaChoice);
            sb.Append("|bar=").Append(DredgeBarrierOpened ? "1" : "0");
            sb.Append("|sov=").Append(SovereignMiniBossDefeated ? "1" : "0");
            sb.Append("|alq=").Append(AlchemistBossDefeated ? "1" : "0");
            sb.Append("|crys=").Append(CrystalClaimed ? "1" : "0");
            sb.Append("|done=").Append(Chapter06Completed ? "1" : "0");
            sb.Append("|chests=").Append(string.Join(",", OpenedChests));
            sb.Append("|cps=").Append(string.Join(",", ActivatedCheckpoints));
            return sb.ToString();
        }

        public static SelvaVyrProgress FromSaveString(string raw)
        {
            var p = new SelvaVyrProgress();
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
                    case "nyra": p.NyraRecruited = v == "1"; break;
                    case "cria": p.MetCriaAlbina = v == "1"; break;
                    case "fa": p.MotherFlowerAlphaPollinated = v == "1"; break;
                    case "fb": p.MotherFlowerBetaPollinated = v == "1"; break;
                    case "fg": p.MotherFlowerGammaPollinated = v == "1"; break;
                    case "dil":
                        if (int.TryParse(v, out int d) && d >= 0 && d <= 3)
                            p.DilemmaChoice = (SelvaVyrDilemmaChoice)d;
                        break;
                    case "bar": p.DredgeBarrierOpened = v == "1"; break;
                    case "sov": p.SovereignMiniBossDefeated = v == "1"; break;
                    case "alq": p.AlchemistBossDefeated = v == "1"; break;
                    case "crys": p.CrystalClaimed = v == "1"; break;
                    case "done": p.Chapter06Completed = v == "1"; break;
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
