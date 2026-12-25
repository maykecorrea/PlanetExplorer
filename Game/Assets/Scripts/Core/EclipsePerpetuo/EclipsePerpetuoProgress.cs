using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.EclipsePerpetuo
{
    public enum EclipsePerpetuoDilemmaChoice
    {
        None = 0,
        ShortcutPurePolarity = 1,   // Atalho da Polaridade Pura (1.0x inimigos, +380 XP, sacrifica Guardiã Irmã Orla)
        CompassionFullEclipse = 2,  // Provação do Eclipse Inteiro (3.0x Horda Brutal, +200 Pó, salva Irmã Orla)
        ThirdWayStablePenumbra = 3  // Terceira Via — Penumbra Estável (requer enigma resolvido, 1.6x, salva Irmã Orla)
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) da <b>8ª Fase — Santuário do Eclipse Perpétuo (Capítulo VIII)</b>.
    /// </summary>
    [Serializable]
    public sealed class EclipsePerpetuoProgress
    {
        public bool IntroSeen;
        public bool TwinsRecruited;
        public bool MetIrmaOrla;

        // Enigma: A Balança do Terceiro Equilíbrio (Luz + Sombra -> Penumbra Estável)
        public bool SolarReflectorsAligned;
        public bool ShadowAnchorsLocked;
        public bool StablePenumbraCreated;

        // Dilema Moral: O Motor da Penumbra (Irmã Orla)
        public EclipsePerpetuoDilemmaChoice DilemmaChoice = EclipsePerpetuoDilemmaChoice.None;

        public bool VanguardBossDefeated;
        public bool Fragment7ALightClaimed;
        public bool Fragment7BShadowClaimed;
        public bool Chapter08Completed;

        public HashSet<string> OpenedChests { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedCheckpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool BalanceEnigmaSolved => SolarReflectorsAligned && ShadowAnchorsLocked && StablePenumbraCreated;
        public bool CanChooseThirdWay => BalanceEnigmaSolved;
        public bool PolarityCrystalClaimed => Fragment7ALightClaimed && Fragment7BShadowClaimed;

        public bool IsIrmaOrlaSaved =>
            DilemmaChoice == EclipsePerpetuoDilemmaChoice.CompassionFullEclipse ||
            DilemmaChoice == EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra;

        public float BossHpMultiplier => DilemmaChoice == EclipsePerpetuoDilemmaChoice.CompassionFullEclipse ? 1.85f : 1.0f;

        public int ExtraHordeCount => DilemmaChoice == EclipsePerpetuoDilemmaChoice.CompassionFullEclipse ? 7
            : (DilemmaChoice == EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra ? 2 : 0);

        public const int TotalProgressSteps = 6;

        public int ProgressStepCount
        {
            get
            {
                int steps = 0;
                if (TwinsRecruited) steps++;
                if (SolarReflectorsAligned && ShadowAnchorsLocked) steps++;
                if (StablePenumbraCreated) steps++;
                if (DilemmaChoice != EclipsePerpetuoDilemmaChoice.None) steps++;
                if (VanguardBossDefeated) steps++;
                if (PolarityCrystalClaimed || Chapter08Completed) steps++;
                return steps;
            }
        }

        public string GetChronologicalObjectiveSummaryPt()
        {
            if (Chapter08Completed || PolarityCrystalClaimed)
                return "Capítulo VIII concluído! Espada do Destino completa (7/7) — siga para o Mar de Névoa Ômega (Cap. IX).";
            if (VanguardBossDefeated)
                return "Funda os Fragmentos 7A (Luz) e 7B (Sombra) no Altar Central da Penumbra [F].";
            if (!TwinsRecruited)
                return "Encontre Selene & Noxian Vaelor nos degraus do Santuário do Eclipse.";
            if (!BalanceEnigmaSolved && DilemmaChoice == EclipsePerpetuoDilemmaChoice.None)
                return "Harmonize a Balança do Terceiro Equilíbrio (Refletores Solares + Âncoras de Sombra -> Penumbra Estável).";
            if (DilemmaChoice == EclipsePerpetuoDilemmaChoice.None)
                return "Decida o destino da Guardiã Irmã Orla diante do Motor da Penumbra.";
            return "Derrote a Vanguarda Bicéfala do Eclipse (Lv. 88) para unir os Fragmentos 7A e 7B.";
        }

        public string GetChronologicalObjectiveSummaryEn()
        {
            if (Chapter08Completed || PolarityCrystalClaimed)
                return "Chapter VIII complete! Sword of Destiny complete (7/7) — advance to the Omega Mist Sea (Ch. IX).";
            if (VanguardBossDefeated)
                return "Fuse Fragments 7A (Light) and 7B (Shadow) at the Central Penumbra Altar [F].";
            if (!TwinsRecruited)
                return "Meet Selene & Noxian Vaelor on the steps of the Eclipse Sanctuary.";
            if (!BalanceEnigmaSolved && DilemmaChoice == EclipsePerpetuoDilemmaChoice.None)
                return "Balance the Scale of the Third Equilibrium (Solar Reflectors + Shadow Anchors -> Stable Penumbra).";
            if (DilemmaChoice == EclipsePerpetuoDilemmaChoice.None)
                return "Decide Guardian Sister Orla's fate before the Penumbra Engine.";
            return "Defeat the Bicephalous Vanguard of the Eclipse (Lv. 88) to claim Fragments 7A & 7B.";
        }

        public string ToSaveString()
        {
            var sb = new StringBuilder(224);
            sb.Append("v1");
            sb.Append("|intro=").Append(IntroSeen ? "1" : "0");
            sb.Append("|twins=").Append(TwinsRecruited ? "1" : "0");
            sb.Append("|orla=").Append(MetIrmaOrla ? "1" : "0");
            sb.Append("|sol=").Append(SolarReflectorsAligned ? "1" : "0");
            sb.Append("|shd=").Append(ShadowAnchorsLocked ? "1" : "0");
            sb.Append("|pen=").Append(StablePenumbraCreated ? "1" : "0");
            sb.Append("|dil=").Append((int)DilemmaChoice);
            sb.Append("|boss=").Append(VanguardBossDefeated ? "1" : "0");
            sb.Append("|f7a=").Append(Fragment7ALightClaimed ? "1" : "0");
            sb.Append("|f7b=").Append(Fragment7BShadowClaimed ? "1" : "0");
            sb.Append("|done=").Append(Chapter08Completed ? "1" : "0");
            sb.Append("|chests=").Append(string.Join(",", OpenedChests));
            sb.Append("|cps=").Append(string.Join(",", ActivatedCheckpoints));
            return sb.ToString();
        }

        public static EclipsePerpetuoProgress FromSaveString(string raw)
        {
            var p = new EclipsePerpetuoProgress();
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
                    case "twins": p.TwinsRecruited = v == "1"; break;
                    case "orla": p.MetIrmaOrla = v == "1"; break;
                    case "sol": p.SolarReflectorsAligned = v == "1"; break;
                    case "shd": p.ShadowAnchorsLocked = v == "1"; break;
                    case "pen": p.StablePenumbraCreated = v == "1"; break;
                    case "dil":
                        if (int.TryParse(v, out int d) && d >= 0 && d <= 3)
                            p.DilemmaChoice = (EclipsePerpetuoDilemmaChoice)d;
                        break;
                    case "boss": p.VanguardBossDefeated = v == "1"; break;
                    case "f7a": p.Fragment7ALightClaimed = v == "1"; break;
                    case "f7b": p.Fragment7BShadowClaimed = v == "1"; break;
                    case "done": p.Chapter08Completed = v == "1"; break;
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
