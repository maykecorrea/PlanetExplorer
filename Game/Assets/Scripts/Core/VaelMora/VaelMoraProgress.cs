using System;
using System.Collections.Generic;
using System.Text;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>Resultado de pisar no ácido do rio (portão rígido do Abismo).</summary>
    public enum AcidContactResult
    {
        Seguro = 0,          // fora do ácido
        ImuneAoAcido = 1,    // Pele de Névoa ativa: pode andar/mergulhar
        MorteInstantanea = 2 // sem a magia da Serpente
    }

    /// <summary>Modificadores da luta do Guardião do Cristal, derivados da tabela de consequências (§5 do doc).</summary>
    public sealed class CrystalGuardianFightModifiers
    {
        public readonly List<string> CombatDropItemIds = new List<string>();
        /// <summary>Gigante convencido: raízes surgem na arena (cobertura viva) + pulsos ocasionais de cura.</summary>
        public bool LivingRootCoverAndHealPulses;
        /// <summary>Serpente convencida: recarga das habilidades temporais do Anel reduzida.</summary>
        public float RingTemporalCooldownMultiplier = 1f;
        /// <summary>Slime convencido: onda ácida controlada dissolve periodicamente o escudo do Guardião.</summary>
        public bool PeriodicAcidWaveDissolvesShield;
        public float AcidWaveIntervalSeconds;
    }

    /// <summary>
    /// Estado de progressão de Vael-Mora (C# puro, serializável e testável).
    /// Progressão livre: o único portão rígido é o Abismo Submerso (exige a Imunidade Ácida da Serpente).
    /// </summary>
    [Serializable]
    public sealed class VaelMoraProgress
    {
        public const float RingCooldownMultiplierWithSerpentPeace = 0.7f;
        public const float SlimeAcidWaveInterval = 18f;

        public bool ArrivalCutsceneSeen;
        public bool AureliaRecruited;
        public bool ScannerOutpostActivated;
        public int CyanCrystalsCollected;
        public bool RingAwakened;            // pulso do Anel ao cruzar o pórtico do Salão Octogonal
        public bool FirstTimeShiftSeen;
        public bool TempleSolved;
        public bool HasMemoriaIntactaAnu;
        public bool EastBridgeShortcutOpen;
        public bool GoldenPathsRevealed;
        public bool HasAcidImmunity;
        public bool RuinsPrismsSolved;
        public bool RuinsPrismRelicOpened;
        public bool GateArrivalDialogueSeen;
        public bool GateOpened;
        public bool EnteredCrystalGuardianArena;
        public bool VaelDefeated;
        public bool Chapter02Completed;
        public bool DestinyCrystalClaimed;
        public bool HasCristalDaGeneseViva;  // vem de Khar-Dûn (feat/boss-genese) via inventário
        public bool AbyssWallBroken;         // parede de cristal rachada do Abismo já foi quebrada
        public GuardianOutcome GiganteArvore;
        public GuardianOutcome Serpente;
        public GuardianOutcome Slime;
        public readonly HashSet<string> KeysInserted = new HashSet<string>();
        public readonly HashSet<string> InscriptionsRead = new HashSet<string>();
        public readonly HashSet<string> OpenedChestIds = new HashSet<string>();
        public readonly HashSet<string> SeenDialogueIds = new HashSet<string>();
        public readonly List<string> GrantedItemIds = new List<string>();
        public string LastAnchorId = "";

        public event Action<string> ItemGranted;

        public GuardianOutcome GetOutcome(VaelMoraGuardian g)
        {
            switch (g)
            {
                case VaelMoraGuardian.GiganteArvore: return GiganteArvore;
                case VaelMoraGuardian.SerpenteTresCabecas: return Serpente;
                default: return Slime;
            }
        }

        public bool HasKey(VaelMoraGuardian g) => GetOutcome(g) != GuardianOutcome.Unresolved;
        public int KeysOwned => (HasKey(VaelMoraGuardian.GiganteArvore) ? 1 : 0) + (HasKey(VaelMoraGuardian.SerpenteTresCabecas) ? 1 : 0) + (HasKey(VaelMoraGuardian.SlimeCosmico) ? 1 : 0);
        /// <summary>Linha dourada do território acende quando a chave daquele guardião foi conquistada.</summary>
        public bool IsGoldenLineLit(VaelMoraGuardian g) => HasKey(g);

        /// <summary>Resolve um guardião (uma única vez). Entrega a chave + drop (combate) e, na Serpente, a Imunidade Ácida.</summary>
        public bool ResolveGuardian(VaelMoraGuardian g, GuardianOutcome outcome)
        {
            if (outcome == GuardianOutcome.Unresolved || HasKey(g)) return false;
            switch (g)
            {
                case VaelMoraGuardian.GiganteArvore: GiganteArvore = outcome; break;
                case VaelMoraGuardian.SerpenteTresCabecas: Serpente = outcome; HasAcidImmunity = true; break;
                default: Slime = outcome; break;
            }
            Grant(VaelMoraIds.KeyItemFor(g));
            if (outcome == GuardianOutcome.VencidoEmCombate) Grant(VaelMoraIds.CombatDropFor(g));
            return true;
        }

        public void Grant(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            GrantedItemIds.Add(itemId);
            ItemGranted?.Invoke(itemId);
        }

        /// <summary>Scanner Outpost: ativa marcadores e revela rotas ocultas (só uma vez).</summary>
        public bool ActivateScanner()
        {
            if (ScannerOutpostActivated) return false;
            ScannerOutpostActivated = true;
            return true;
        }

        public bool IsRouteVisibleOnMap(VmRoute r)
        {
            if (r == null) return false;
            if (r.Kind == VmRouteKind.AtalhoLesteDoTemplo) return EastBridgeShortcutOpen;
            return !r.HiddenUntilScanner || ScannerOutpostActivated;
        }

        /// <summary>Chamado quando a Sala dos Dois Tempos termina (§2 "O Que Muda Quando o Enigma Termina").</summary>
        public void ApplyTempleSolved()
        {
            if (TempleSolved) return;
            TempleSolved = true;
            HasMemoriaIntactaAnu = true;
            EastBridgeShortcutOpen = true;
            GoldenPathsRevealed = true;
            Grant(VaelMoraIds.MemoriaIntactaAnuItemId);
        }

        public AcidContactResult EvaluateAcidContact(bool isInAcid)
        {
            if (!isInAcid) return AcidContactResult.Seguro;
            return HasAcidImmunity ? AcidContactResult.ImuneAoAcido : AcidContactResult.MorteInstantanea;
        }

        /// <summary>Portão rígido do mapa: mergulhar no Abismo exige a Imunidade Ácida.</summary>
        public bool CanDiveIntoAbyss => HasAcidImmunity;

        public bool TryInsertKey(VaelMoraGuardian g)
        {
            if (!HasKey(g)) return false;
            return KeysInserted.Add(VaelMoraIds.KeyItemFor(g));
        }

        public bool CanOpenGate => KeysInserted.Count >= 3;

        public bool TryOpenGate()
        {
            if (!CanOpenGate || GateOpened) return false;
            GateOpened = true;
            return true;
        }

        public bool MarkChestOpened(string chestId) => !string.IsNullOrEmpty(chestId) && OpenedChestIds.Add(chestId);
        public bool IsChestOpened(string chestId) => OpenedChestIds.Contains(chestId);

        /// <summary>Marca a derrota de Vael / Guardião do Cristal e a conclusão do Capítulo II (Vael-Mora).</summary>
        public bool MarkVaelDefeated()
        {
            bool newlyDefeated = !VaelDefeated;
            VaelDefeated = true;
            Chapter02Completed = true;
            DestinyCrystalClaimed = true;
            return newlyDefeated;
        }

        /// <summary>
        /// Resumo cronológico único da etapa ativa em Vael-Mora (Capítulo II), compartilhado entre
        /// o HUD lateral, o Diário de Missões e a cena 3D de Vael-Mora.
        /// </summary>
        public string GetChronologicalObjectiveSummaryPt()
        {
            if (Chapter02Completed || VaelDefeated)
                return "Capítulo II concluído! Retorne à Nave-Mãe e fale com o Anão na Sala de Máquinas (Deck 2).";
            if (!ScannerOutpostActivated)
                return "Ative o Posto de Scanner na margem de Vael-Mora para mapear o território.";
            if (!AureliaRecruited)
                return "Encontre e recrute Angelica Solis antes da Ponte Sul de Vael-Mora.";
            if (!GateArrivalDialogueSeen && KeysOwned == 0 && !GateOpened)
                return "Avance até o Portão de Luz central para descobrir o selo das 3 Chaves.";
            if (KeysOwned < 3)
            {
                if (!HasKey(VaelMoraGuardian.GiganteArvore) || !HasKey(VaelMoraGuardian.SerpenteTresCabecas))
                    return $"Conquiste as 3 Chaves dos Guardiões ({KeysOwned}/3) — enfrente o Gigante Árvore e a Serpente Tricéfala.";
                if (!HasKey(VaelMoraGuardian.SlimeCosmico))
                    return $"Conquiste a 3ª Chave ({KeysOwned}/3) — mergulhe no Abismo Submerso contra o Slime Cósmico.";
                return $"Conquiste as 3 Chaves dos Guardiões ({KeysOwned}/3) para abrir o Portão de Luz.";
            }
            if (!GateOpened)
                return "Insira as 3 Chaves dos Guardiões no Portão de Luz central.";
            return "Atravesse o Portão de Luz aberto e enfrente Vael, o Guardião do Cristal!";
        }

        public string GetChronologicalStepTitlePt()
        {
            if (Chapter02Completed || VaelDefeated) return "Vael-Mora Concluída — Fragmento 2/7 Obtido";
            if (!ScannerOutpostActivated) return "Ative o Posto de Scanner em Vael-Mora";
            if (!AureliaRecruited) return "Encontre e Recrute Angelica Solis";
            if (!GateArrivalDialogueSeen && KeysOwned == 0 && !GateOpened) return "Alcance o Portão de Luz Central";
            if (KeysOwned < 3) return $"Conquiste as 3 Chaves dos Guardiões ({KeysOwned}/3)";
            if (!GateOpened) return "Insira as 3 Chaves no Portão de Luz";
            return "Enfrente Vael, o Guardião do Cristal";
        }

        public CrystalGuardianFightModifiers BuildCrystalGuardianModifiers()
        {
            var m = new CrystalGuardianFightModifiers();
            if (GiganteArvore == GuardianOutcome.VencidoEmCombate) m.CombatDropItemIds.Add(VaelMoraIds.NucleoCascaDeVidroItemId);
            if (GiganteArvore == GuardianOutcome.ConvencidoEmPaz) m.LivingRootCoverAndHealPulses = true;
            if (Serpente == GuardianOutcome.VencidoEmCombate) m.CombatDropItemIds.Add(VaelMoraIds.EscamaTrifasicaItemId);
            if (Serpente == GuardianOutcome.ConvencidoEmPaz) m.RingTemporalCooldownMultiplier = RingCooldownMultiplierWithSerpentPeace;
            if (Slime == GuardianOutcome.VencidoEmCombate) m.CombatDropItemIds.Add(VaelMoraIds.AmostraPlasmaEstelarItemId);
            if (Slime == GuardianOutcome.ConvencidoEmPaz) { m.PeriodicAcidWaveDissolvesShield = true; m.AcidWaveIntervalSeconds = SlimeAcidWaveInterval; }
            return m;
        }

        // ---------------- Save (linha simples k=v;… — sem depender do formato do GameSession) ----------------
        public string ToSaveString()
        {
            var sb = new StringBuilder();
            void B(string k, bool v) { if (v) sb.Append(k).Append("=1;"); }
            B("arr", ArrivalCutsceneSeen); B("aur", AureliaRecruited); B("scn", ScannerOutpostActivated); B("ring", RingAwakened); B("fts", FirstTimeShiftSeen);
            B("tmp", TempleSolved); B("mem", HasMemoriaIntactaAnu); B("eb", EastBridgeShortcutOpen); B("gp", GoldenPathsRevealed);
            B("imm", HasAcidImmunity); B("prisms", RuinsPrismsSolved); B("prism", RuinsPrismRelicOpened); B("gatearr", GateArrivalDialogueSeen); B("gate", GateOpened); B("cga", EnteredCrystalGuardianArena);
            B("vael", VaelDefeated); B("ch2", Chapter02Completed); B("dc2", DestinyCrystalClaimed); B("gen", HasCristalDaGeneseViva); B("abw", AbyssWallBroken);
            sb.Append("cc=").Append(CyanCrystalsCollected).Append(';');
            sb.Append("g0=").Append((int)GiganteArvore).Append(";g1=").Append((int)Serpente).Append(";g2=").Append((int)Slime).Append(';');
            sb.Append("anchor=").Append(LastAnchorId ?? "").Append(';');
            sb.Append("keys=").Append(string.Join(",", KeysInserted)).Append(';');
            sb.Append("insc=").Append(string.Join(",", InscriptionsRead)).Append(';');
            sb.Append("chests=").Append(string.Join(",", OpenedChestIds)).Append(';');
            sb.Append("seen=").Append(string.Join(",", SeenDialogueIds)).Append(';');
            sb.Append("items=").Append(string.Join(",", GrantedItemIds)).Append(';');
            return sb.ToString();
        }

        public static VaelMoraProgress FromSaveString(string s)
        {
            var p = new VaelMoraProgress();
            if (string.IsNullOrEmpty(s)) return p;
            foreach (var part in s.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq), v = part.Substring(eq + 1);
                bool on = v == "1";
                switch (k)
                {
                    case "arr": p.ArrivalCutsceneSeen = on; break;
                    case "aur": p.AureliaRecruited = on; break;
                    case "scn": p.ScannerOutpostActivated = on; break;
                    case "ring": p.RingAwakened = on; break;
                    case "fts": p.FirstTimeShiftSeen = on; break;
                    case "tmp": p.TempleSolved = on; break;
                    case "mem": p.HasMemoriaIntactaAnu = on; break;
                    case "eb": p.EastBridgeShortcutOpen = on; break;
                    case "gp": p.GoldenPathsRevealed = on; break;
                    case "imm": p.HasAcidImmunity = on; break;
                    case "prisms": p.RuinsPrismsSolved = on; break;
                    case "prism": p.RuinsPrismRelicOpened = on; break;
                    case "gatearr": p.GateArrivalDialogueSeen = on; break;
                    case "gate": p.GateOpened = on; break;
                    case "cga": p.EnteredCrystalGuardianArena = on; break;
                    case "vael": p.VaelDefeated = on; break;
                    case "ch2": p.Chapter02Completed = on; break;
                    case "dc2": p.DestinyCrystalClaimed = on; break;
                    case "gen": p.HasCristalDaGeneseViva = on; break;
                    case "abw": p.AbyssWallBroken = on; break;
                    case "cc": int.TryParse(v, out p.CyanCrystalsCollected); break;
                    case "g0": p.GiganteArvore = ParseOutcome(v); break;
                    case "g1": p.Serpente = ParseOutcome(v); break;
                    case "g2": p.Slime = ParseOutcome(v); break;
                    case "anchor": p.LastAnchorId = v; break;
                    case "keys": AddCsv(p.KeysInserted, v); break;
                    case "insc": AddCsv(p.InscriptionsRead, v); break;
                    case "chests": AddCsv(p.OpenedChestIds, v); break;
                    case "seen": AddCsv(p.SeenDialogueIds, v); break;
                    case "items":
                        if (!string.IsNullOrEmpty(v))
                            foreach (var x in v.Split(','))
                                if (x.Length > 0 && !p.GrantedItemIds.Contains(x)) p.GrantedItemIds.Add(x);
                        break;
                }
            }
            return p;
        }

        private static GuardianOutcome ParseOutcome(string v) => int.TryParse(v, out int i) && i >= 0 && i <= 2 ? (GuardianOutcome)i : GuardianOutcome.Unresolved;
        private static void AddCsv(HashSet<string> set, string v)
        {
            if (string.IsNullOrEmpty(v)) return;
            foreach (var x in v.Split(',')) if (x.Length > 0) set.Add(x);
        }
    }
}
