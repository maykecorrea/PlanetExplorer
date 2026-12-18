using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.NoZero
{
    public enum NoZeroDilemmaChoice
    {
        None = 0,
        ShortcutBruteCut = 1,             // Atalho do Corte Bruto (1.0x inimigos, +240 JP, sacrifica Solenne)
        CompassionBrokenSymphony = 2,     // Provação da Sinfonia Quebrada (Horda Brutal, +125 Pó, salva Solenne)
        ThirdWaySurgicalDissonance = 3    // Terceira Via — Dissonância Cirúrgica (requer Sinfonia 3/3, +105 Pó, salva Solenne)
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) de progresso cronológico da <b>4ª Fase — Nó-Zero (Capítulo IV)</b>.
    /// Serializado em <c>GameSession.NoZeroProgressSerialized</c> e persistido pelo <c>SaveRepository</c>.
    /// </summary>
    [Serializable]
    public sealed class NoZeroProgress
    {
        public bool IntroSeen;
        public bool RheaRecruited;
        public bool MetSolenne;

        // Enigma integrado: A Sinfonia dos Três Tempos (3 Torres de Frequência)
        public bool FrequencyLowTuned;
        public bool FrequencyMidTuned;
        public bool FrequencyHighTuned;

        // Dilema Moral da Avenida dos Reflexos (Violinista Solenne)
        public NoZeroDilemmaChoice DilemmaChoice = NoZeroDilemmaChoice.None;

        // Torre do Metrônomo & Chefes
        public bool MetronomeGateOpened;
        public bool PaladinMiniBossDefeated;
        public bool SentinelBossDefeated;
        public bool CrystalClaimed;
        public bool Chapter04Completed;

        public HashSet<string> OpenedChests { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedCheckpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int FrequenciesTunedCount =>
            (FrequencyLowTuned ? 1 : 0) +
            (FrequencyMidTuned ? 1 : 0) +
            (FrequencyHighTuned ? 1 : 0);

        public bool SymphonySolved => FrequencyLowTuned && FrequencyMidTuned && FrequencyHighTuned;

        public bool CanChooseThirdWay => SymphonySolved;

        public bool CanOpenMetronomeGate =>
            SymphonySolved || DilemmaChoice != NoZeroDilemmaChoice.None;

        public bool IsSolenneSaved =>
            DilemmaChoice == NoZeroDilemmaChoice.CompassionBrokenSymphony ||
            DilemmaChoice == NoZeroDilemmaChoice.ThirdWaySurgicalDissonance;

        public float BossHpMultiplier => DilemmaChoice == NoZeroDilemmaChoice.CompassionBrokenSymphony ? 1.50f : 1.0f;

        public int ExtraHordeCount => DilemmaChoice == NoZeroDilemmaChoice.CompassionBrokenSymphony ? 4
            : (DilemmaChoice == NoZeroDilemmaChoice.ThirdWaySurgicalDissonance ? 2 : 0);

        public int ProgressStepCount
        {
            get
            {
                int steps = 0;
                if (RheaRecruited) steps++;
                if (SymphonySolved) steps++;
                if (DilemmaChoice != NoZeroDilemmaChoice.None) steps++;
                if (PaladinMiniBossDefeated) steps++;
                if (SentinelBossDefeated) steps++;
                if (CrystalClaimed || Chapter04Completed) steps++;
                return steps;
            }
        }

        public const int TotalProgressSteps = 6;

        public string GetChronologicalObjectiveSummaryPt()
        {
            if (Chapter04Completed || CrystalClaimed)
                return "Capítulo IV concluído! Coordenadas de Miragem de Vidro (Cap. V) extraídas — retorne à Nave-Mãe.";
            if (SentinelBossDefeated)
                return "Recolha o Fragmento 4/7 — Cristal do Passado no Altar do Pêndulo Temporal [F].";
            if (MetronomeGateOpened)
                return "Avance à Arena do Pêndulo Temporal (Norte) e derrote a Sentinela do Ontem (Lv. 44).";
            if (!RheaRecruited)
                return "Fale com Rhea Voss [F] na Praça dos 11 Minutos (04a) para recrutá-la e quebrar o loop.";
            if (!SymphonySolved && DilemmaChoice == NoZeroDilemmaChoice.None)
                return $"Sintonize as 3 Torres de Frequência ({FrequenciesTunedCount}/3: Grave/Média a Oeste, Aguda a Leste) ou fale com a Violinista Solenne (Oeste).";
            if (DilemmaChoice == NoZeroDilemmaChoice.None)
                return "Sinfonia dos Três Tempos completa! Fale com a Violinista Solenne (Oeste) para a Dissonância Cirúrgica (Terceira Via).";
            if (!PaladinMiniBossDefeated)
                return "Derrote o Paladino Abissal Alado (Lv. 42) na Bastilha dos Servidores (Leste) ou destrave a Barreira de Fase ao Norte [F].";
            return "Siga ao Norte e atravesse a Barreira de Fase do Metrônomo [F] para enfrentar a Sentinela do Ontem.";
        }

        public string GetChronologicalObjectiveSummaryEn()
        {
            if (Chapter04Completed || CrystalClaimed)
                return "Chapter IV complete! Glass Mirage (Ch. V) coordinates extracted — return to the Mothership.";
            if (SentinelBossDefeated)
                return "Claim Fragment 4/7 — Crystal of the Past at the Temporal Pendulum Altar [F].";
            if (MetronomeGateOpened)
                return "Enter the Temporal Pendulum Arena (North) and defeat the Sentinel of Yesterday (Lv. 44).";
            if (!RheaRecruited)
                return "Speak with Rhea Voss [F] in the 11-Minute Plaza (04a) to recruit her and break the loop.";
            if (!SymphonySolved && DilemmaChoice == NoZeroDilemmaChoice.None)
                return $"Tune the 3 Frequency Towers ({FrequenciesTunedCount}/3: Low/Mid West, High East) or meet Violinist Solenne (West).";
            if (DilemmaChoice == NoZeroDilemmaChoice.None)
                return "Symphony of Three Times complete! Meet Violinist Solenne (West) to execute Surgical Dissonance (Third Way).";
            if (!PaladinMiniBossDefeated)
                return "Defeat the Winged Abyssal Paladin (Lv. 42) in the Server Bastion (East) or unlock the Metronome Phase Gate North [F].";
            return "Head North and unlock the Metronome Phase Barrier [F] to confront the Sentinel of Yesterday.";
        }

        /// <summary>Retorna (WorldX, WorldZ, ShortLabel) do próximo alvo cronológico no Minimapa.</summary>
        public (float x, float z, string label) GetNextObjectiveWaypoint()
        {
            if (Chapter04Completed || CrystalClaimed)
                return (0f, -174f, "EXTRAÇÃO");
            if (SentinelBossDefeated)
                return (0f, 178f, "CRISTAL 4");
            if (MetronomeGateOpened)
                return (0f, 156f, "SENTINELA");
            if (!RheaRecruited)
                return (14f, -142f, "RHEA VOSS");
            if (!FrequencyLowTuned)
                return (-126f, -42f, "FREQ. GRAVE");
            if (!FrequencyMidTuned)
                return (-126f, 44f, "FREQ. MÉDIA");
            if (!FrequencyHighTuned)
                return (152f, 42f, "FREQ. AGUDA");
            if (DilemmaChoice == NoZeroDilemmaChoice.None)
                return (-140f, 6f, "SOLENNE");
            if (!PaladinMiniBossDefeated)
                return (138f, 0f, "PALADINO");
            return (0f, 76f, "BARREIRA");
        }

        public string ToSaveString()
        {
            var sb = new StringBuilder(192);
            sb.Append("v1");
            sb.Append("|intro=").Append(IntroSeen ? "1" : "0");
            sb.Append("|rhea=").Append(RheaRecruited ? "1" : "0");
            sb.Append("|sol=").Append(MetSolenne ? "1" : "0");
            sb.Append("|fl=").Append(FrequencyLowTuned ? "1" : "0");
            sb.Append("|fm=").Append(FrequencyMidTuned ? "1" : "0");
            sb.Append("|fh=").Append(FrequencyHighTuned ? "1" : "0");
            sb.Append("|dil=").Append((int)DilemmaChoice);
            sb.Append("|gate=").Append(MetronomeGateOpened ? "1" : "0");
            sb.Append("|pal=").Append(PaladinMiniBossDefeated ? "1" : "0");
            sb.Append("|sent=").Append(SentinelBossDefeated ? "1" : "0");
            sb.Append("|crys=").Append(CrystalClaimed ? "1" : "0");
            sb.Append("|done=").Append(Chapter04Completed ? "1" : "0");
            sb.Append("|chests=").Append(string.Join(",", OpenedChests));
            sb.Append("|cps=").Append(string.Join(",", ActivatedCheckpoints));
            return sb.ToString();
        }

        public static NoZeroProgress FromSaveString(string raw)
        {
            var p = new NoZeroProgress();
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
                    case "rhea": p.RheaRecruited = v == "1"; break;
                    case "sol": p.MetSolenne = v == "1"; break;
                    case "fl": p.FrequencyLowTuned = v == "1"; break;
                    case "fm": p.FrequencyMidTuned = v == "1"; break;
                    case "fh": p.FrequencyHighTuned = v == "1"; break;
                    case "dil":
                        if (int.TryParse(v, out int d) && d >= 0 && d <= 3)
                            p.DilemmaChoice = (NoZeroDilemmaChoice)d;
                        break;
                    case "gate": p.MetronomeGateOpened = v == "1"; break;
                    case "pal": p.PaladinMiniBossDefeated = v == "1"; break;
                    case "sent": p.SentinelBossDefeated = v == "1"; break;
                    case "crys": p.CrystalClaimed = v == "1"; break;
                    case "done": p.Chapter04Completed = v == "1"; break;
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
