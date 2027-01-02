using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Estado unificado e serializável da Trilogia Completa da 1ª Fase (Khar-Dûn: Cenário A -> B -> C),
    /// substituindo o antigo layout de apenas Socket_Battle1 / Socket_Battle2 (Seção 9):
    /// - Cenário A: 7 encontros (C1, M1..M3, B1..B3), 3 mini-chefes (C, M, B), 2 baús (C, M), recrutamento de Valerius Korr.
    /// - Cenário B: Placa dos Símbolos, 4 Pilares do Enigma (NE/SE/NW/SW), Ponte de Cristal, Cristal Flutuante, Portal Oculto.
    /// - Cenário C: 5 encontros (E1..E5), 2 baús (Norte/Sul), Mini-Chefe Portão Oeste, BOSS Colosso Subterrâneo,
    ///              Dilema 7s (Salvar Cidade do Koor com retorno pela entrada vs Ir Direto) e conclusão da Fase 1!
    /// Persistido em todos os 4 slots independentes de Save via SaveRepository.
    /// </summary>
    [Serializable]
    public sealed class Chapter01TrilogyProgressState
    {
        public Chapter01MapId ActiveMap = Chapter01MapId.Map1_KharDunSurface;
        public bool ValeriusKorrRecruited;
        public bool ValeriusLeapOfFaithCompleted;
        public bool CenarioBCaveUnlocked;

        // Cenário B — Enigma dos 4 Pilares, Ponte de Cristal e Portal Oculto
        public bool CenarioBTabletRead;
        public int[] CenarioBPillarFaces = { 2, 0, 3, 1 }; // Ordem correta: { 0, 1, 2, 3 } = ArcC, DiamondPrism, DestinyArrow, JaggedC
        public bool CenarioBCrystalBridgeMaterialized;
        public bool CenarioBFloatingCrystalCollected;
        public bool CenarioBHiddenPortalActive;
        public int CenarioBStoneAmbushCount;

        // Cenário B — Modal dos 4 símbolos (F no pilar → "Qual você quer ativar?"). Ver KharDunPillarPuzzle.
        // -1 = pilar apagado; 0..3 = CavernPillarSymbol escolhido (fica aceso no save).
        public int[] CenarioBPillarChosenSymbols = { -1, -1, -1, -1 };
        public int CenarioBPillarWrongAttempts;      // erros acumulados (não voltam no rewind da morte)
        public bool CenarioBPillarPuzzleSolved;      // verde → roxo+azul, ponte liberada
        public bool CenarioBPillarSolvedByPartner;   // Valerius: "Deixa que eu resolvo." (após 2 erros)
        public bool CenarioBPillarWarActive;         // combinação errada: 20 monstros das trevas no mapa

        // 1ª derrota de encontros comuns e Generais (recompensa/objetivo, gravada 1×; os monstros renascem no mapa) e Baús abertos (abrem 1×!)
        public List<string> ClearedEncounterIds = new List<string>();
        public List<string> DefeatedMiniBossIds = new List<string>();
        public List<string> OpenedChestSocketIds = new List<string>();
        public List<string> ActivatedCheckpointIds = new List<string>();
        // Vídeos de história já vistos (ou pulados) neste save — ex.: "valerius_korr_intro" (toca 1× só)
        public List<string> WatchedCutsceneIds = new List<string>();

        // Conclusão da 1ª Fase (Cenário C)
        public bool KoorDwarfShopTutorialCompleted;
        public bool Phase1Completed;
        public string ActiveObjectiveText = "Explore a Cratera da Nave, fortaleça-se nos 3 caminhos (Lv. 1–7) e encontre Valerius Korr na Entrada da Caverna a Leste.";

        public const string CenarioCTalkToDwarfObjectiveText =
            "Cenário C: Converse com O Anão na Cidade do Koor para conhecer a Loja e se equipar antes do Boss.";
        public const string CenarioCBossObjectiveText =
            "Cenário C: Atravesse as cavernas da Cidade do Koor (Lv. 8–13) e enfrente o Colosso Subterrâneo (BOSS Lv. 15) a Oeste!";

        public bool IsEncounterCleared(string encounterId) =>
            !string.IsNullOrEmpty(encounterId) && ClearedEncounterIds.Contains(encounterId);

        public bool IsMiniBossDefeated(string miniBossId) =>
            !string.IsNullOrEmpty(miniBossId) && DefeatedMiniBossIds.Contains(miniBossId);

        public bool IsChestOpened(string chestSocketId)
        {
            if (string.IsNullOrWhiteSpace(chestSocketId) || OpenedChestSocketIds == null) return false;
            string normalized = chestSocketId.Trim();
            for (int i = 0; i < OpenedChestSocketIds.Count; i++)
            {
                string existing = OpenedChestSocketIds[i];
                if (!string.IsNullOrWhiteSpace(existing)
                    && string.Equals(existing.Trim(), normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool MarkEncounterCleared(string encounterId)
        {
            if (string.IsNullOrEmpty(encounterId) || ClearedEncounterIds.Contains(encounterId)) return false;
            ClearedEncounterIds.Add(encounterId);
            return true;
        }

        public bool MarkMiniBossDefeated(string miniBossId)
        {
            if (string.IsNullOrEmpty(miniBossId) || DefeatedMiniBossIds.Contains(miniBossId)) return false;
            DefeatedMiniBossIds.Add(miniBossId);
            return true;
        }

        public bool TryOpenChestOnce(string chestSocketId)
        {
            if (string.IsNullOrWhiteSpace(chestSocketId)) return false;
            string normalized = chestSocketId.Trim();
            if (OpenedChestSocketIds == null) OpenedChestSocketIds = new List<string>();
            if (IsChestOpened(normalized)) return false;
            OpenedChestSocketIds.Add(normalized);
            return true;
        }

        public void MarkCheckpointActivated(string checkpointId)
        {
            if (!string.IsNullOrEmpty(checkpointId) && !ActivatedCheckpointIds.Contains(checkpointId))
                ActivatedCheckpointIds.Add(checkpointId);
        }

        public bool HasWatchedCutscene(string cutsceneId) =>
            !string.IsNullOrEmpty(cutsceneId) && WatchedCutsceneIds != null && WatchedCutsceneIds.Contains(cutsceneId);

        public bool MarkCutsceneWatched(string cutsceneId)
        {
            if (string.IsNullOrEmpty(cutsceneId)) return false;
            if (WatchedCutsceneIds == null) WatchedCutsceneIds = new List<string>();
            if (WatchedCutsceneIds.Contains(cutsceneId)) return false;
            WatchedCutsceneIds.Add(cutsceneId);
            return true;
        }

        public void RecruitValeriusKorrAtEastGate()
        {
            ValeriusKorrRecruited = true;
            CenarioBCaveUnlocked = true;
            // A notícia "entrou no grupo (1º Parceiro)" agora é o modal de entrada na party; aqui fica só o objetivo.
            ActiveObjectiveText = ValeriusLeapOfFaithCompleted ? ValeriusNextObjectiveText : ValeriusLeapOfFaithObjectiveText;
        }

        public bool CompleteValeriusLeapOfFaith()
        {
            bool firstTime = !ValeriusLeapOfFaithCompleted;
            ValeriusLeapOfFaithCompleted = true;
            bool valeriusRecruited = ValeriusKorrRecruited || IsPartyMember(PartyCompanionIds.ValeriusKorr);
            if (!CenarioBCaveUnlocked && valeriusRecruited)
                CenarioBCaveUnlocked = true;
            if (valeriusRecruited && !Phase1Completed && ActiveMap == Chapter01MapId.Map1_KharDunSurface)
                ActiveObjectiveText = ValeriusNextObjectiveText;
            return firstTime;
        }

        public bool EnterCenarioB()
        {
            if (!CenarioBCaveUnlocked && (ValeriusKorrRecruited || IsPartyMember(PartyCompanionIds.ValeriusKorr)))
                CenarioBCaveUnlocked = true;
            if (!CenarioBCaveUnlocked) return false;
            ActiveMap = Chapter01MapId.Map2_KharDunCavern;
            ValeriusLeapOfFaithCompleted = true;
            ActiveObjectiveText = "Cenário B: Leia a Placa 'SÍMBOLOS DOS PILARES' — ative na ordem para desbloquear o caminho (Ponte de Cristal).";
            return true;
        }

        public void InspectCenarioBTablet()
        {
            CenarioBTabletRead = true;
            ActiveObjectiveText = "Ative na ordem para desbloquear o caminho (1º NE → 2º SE → 3º NW → 4º SW): [C] → [◇] → [^^] → [C*].";
        }

        public int RotateCenarioBPillar(int pillarIndex0To3)
        {
            EnsurePillarArray();
            if (pillarIndex0To3 < 0 || pillarIndex0To3 > 3) return 0;
            CenarioBPillarFaces[pillarIndex0To3] = (CenarioBPillarFaces[pillarIndex0To3] + 1) % 4;
            return CenarioBPillarFaces[pillarIndex0To3];
        }

        /// <summary>
        /// Verifica se os 4 Pilares estão alinhados na sequência exata (0=C, 1=◇, 2=^^, 3=C*; 1º NE → 2º SE → 3º NW → 4º SW, conforme KharDunPillarPuzzleData).
        /// Se sim, materializa a Ponte de Cristal; se errado, dispara emboscada de Monstros de Pedra do teto!
        /// </summary>
        public bool VerifyCenarioBPillars(out bool triggeredStoneAmbush)
        {
            EnsurePillarArray();
            bool solved =
                CenarioBPillarFaces[0] == (int)CavernPillarSymbol.ArcC &&
                CenarioBPillarFaces[1] == (int)CavernPillarSymbol.DiamondPrism &&
                CenarioBPillarFaces[2] == (int)CavernPillarSymbol.DestinyArrow &&
                CenarioBPillarFaces[3] == (int)CavernPillarSymbol.JaggedC;

            if (solved)
            {
                triggeredStoneAmbush = false;
                CenarioBPillarPuzzleSolved = true;
                CenarioBCrystalBridgeMaterialized = true;
                ActiveObjectiveText = "Ponte de Cristal materializada sobre o Precipício! Atravesse até a Ilha Central e pegue o Cristal Flutuante.";
                return true;
            }

            triggeredStoneAmbush = true;
            CenarioBStoneAmbushCount++;
            ActiveObjectiveText = "Sequência incorreta! Monstros de Pedra caíram do teto — derrote-os e ative na ordem para desbloquear o caminho ([C] → [◇] → [^^] → [C*]).";
            return false;
        }

        public bool CollectCenarioBFloatingCrystal()
        {
            if (!CenarioBCrystalBridgeMaterialized) return false;
            CenarioBFloatingCrystalCollected = true;
            CenarioBHiddenPortalActive = true;
            ActiveObjectiveText = "Cristal coletado! O Portal Oculto a Oeste abriu com luz intensa — atravesse para o Cenário C (Cidade do Koor)!";
            return true;
        }

        public bool EnterCenarioC()
        {
            if (!CenarioBHiddenPortalActive) return false;
            ActiveMap = Chapter01MapId.Map3_KharDunCenarioC;
            ActiveObjectiveText = KoorDwarfShopTutorialCompleted
                ? CenarioCBossObjectiveText
                : CenarioCTalkToDwarfObjectiveText;
            return true;
        }

        public bool CompleteKoorDwarfShopTutorial()
        {
            bool firstTime = !KoorDwarfShopTutorialCompleted;
            KoorDwarfShopTutorialCompleted = true;
            if (!Phase1Completed && ActiveMap == Chapter01MapId.Map3_KharDunCenarioC)
                ActiveObjectiveText = CenarioCBossObjectiveText;
            return firstTime;
        }

        public void UpdateObjectiveAfterCenarioCDilemma(KharDunCenarioCBossDilemmaState dilemma)
        {
            if (dilemma == null) return;
            if (dilemma.PendingReturnToCrashedShip)
            {
                ActiveObjectiveText = !dilemma.KorrCityAbandoned
                    ? "Você escapou do desabamento! Volte pelos mapas até a Nave Acidentada na Cratera (Cenário A) para falar com O Anão e consertar a nave!"
                    : "Você saiu da caverna! Siga até a Nave Acidentada na Cratera para partir.";
                return;
            }
            if (dilemma.Phase == CenarioCBossSequencePhase.CavernCollapsingToDoor)
            {
                ActiveObjectiveText = "A caverna está desmoronando! Corra até a porta de saída ao sul da câmara do Boss!";
                return;
            }
            if (dilemma.ChosenOption == CenarioCDilemmaChoice.SaveCidadeDoKoor && dilemma.AwaitingDwarfEvacuationTalk)
            {
                ActiveObjectiveText = "A SAÍDA À FRENTE DESABOU! Corra de volta à Vila de Koor e converse com O Anão para salvar todos!";
                return;
            }
            if (dilemma.ChosenOption == CenarioCDilemmaChoice.SaveCidadeDoKoor && dilemma.EvacuationCountdownActive)
            {
                ActiveObjectiveText = "EVACUAÇÃO EM ANDAMENTO! Volte pelo caminho original até a entrada da caverna em menos de 2 minutos (02:00)!";
                return;
            }
            if (dilemma.ChosenOption == CenarioCDilemmaChoice.SaveCidadeDoKoor && dilemma.MustBacktrackThroughEntry && !dilemma.BacktrackEscapeCompleted)
            {
                ActiveObjectiveText = "A SAÍDA DIRETA DESABOU! Ajude Korr a evacuar a Cidade do Koor e volte TODO o caminho até o Portal de Entrada a Leste!";
            }
            else if (dilemma.ChosenOption == CenarioCDilemmaChoice.AbandonCityGoDirect)
            {
                Phase1Completed = true;
                ActiveObjectiveText = "FASE 1 CONCLUÍDA! Você escapou direto com o cristal (cicatriz permanente com Korr gravada no Save).";
            }
        }

        public bool CompleteBacktrackAndFinishPhase1(KharDunCenarioCBossDilemmaState dilemma)
        {
            if (dilemma == null || !dilemma.MustBacktrackThroughEntry) return false;
            dilemma.OnCompletedBacktrackToEntry();
            Phase1Completed = true;
            ActiveObjectiveText = "FASE 1 CONCLUÍDA! Cidade do Koor salva e retorno concluído — LEALDADE DE VALERIUS KORR CONQUISTADA!";
            return true;
        }

        private void EnsurePillarArray()
        {
            if (CenarioBPillarFaces == null || CenarioBPillarFaces.Length != 4)
                CenarioBPillarFaces = new[] { 2, 0, 3, 1 };
        }

        // ==================== PARTY (1º Parceiro) — entrada, IA e tutorial (feat/party-join) ====================
        /// <summary>Diálogo do encontro (Chapter01KharDunState.BuildValeriusEncounterDialogue) já foi visto/pulado.</summary>
        public bool ValeriusEncounterDialogueSeen;
        /// <summary>O modal "entrou no grupo" já foi fechado uma vez.</summary>
        public bool ValeriusJoinModalSeen;
        /// <summary>Tutorial curto do Controle da IA já foi concluído ou pulado.</summary>
        public bool PartnerAiTutorialSeen;
        /// <summary>Membros da party além do herói (ids de PartyCompanionIds).</summary>
        public List<string> PartyMemberIds = new List<string>();
        /// <summary>Configuração da IA do parceiro primário (mantida sincronizada com PartyMemberAiList).</summary>
        public PartnerAiSettings PartnerAi = new PartnerAiSettings();
        /// <summary>Formação tática 3D do grupo ativo (Cunha, Arco, Falange ou Losango).</summary>
        public PartyFormationKind PartyFormation = PartyFormationKind.VanguardWedge;
        /// <summary>Perfis individuais de IA por membro do grupo (persistidos no save).</summary>
        public List<PartnerAiSettings> PartyMemberAiList = new List<PartnerAiSettings>();

        public static string NormalizePartyAiMemberId(string memberId)
        {
            if (string.IsNullOrWhiteSpace(memberId)) return PartyCompanionIds.ValeriusKorr;
            string trimmed = memberId.Trim();
            if (string.Equals(trimmed, "party_valerius", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, PartyCompanionIds.ValeriusLegendaryId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "valerius", StringComparison.OrdinalIgnoreCase))
            {
                return PartyCompanionIds.ValeriusKorr;
            }
            return trimmed;
        }

        public bool HasSeenPartyDialogue(string memberId)
        {
            string norm = NormalizePartyAiMemberId(memberId);
            if (string.Equals(norm, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase))
                return ValeriusEncounterDialogueSeen;
            return HasWatchedCutscene("party_dialogue_seen:" + norm);
        }

        public bool MarkPartyDialogueSeen(string memberId)
        {
            string norm = NormalizePartyAiMemberId(memberId);
            if (string.Equals(norm, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase))
            {
                bool changed = !ValeriusEncounterDialogueSeen;
                ValeriusEncounterDialogueSeen = true;
                return changed;
            }
            return MarkCutsceneWatched("party_dialogue_seen:" + norm);
        }

        public bool HasSeenPartyJoinModal(string memberId)
        {
            string norm = NormalizePartyAiMemberId(memberId);
            if (string.Equals(norm, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase))
                return ValeriusJoinModalSeen;
            return HasWatchedCutscene("party_join_modal_seen:" + norm);
        }

        public bool MarkPartyJoinModalSeen(string memberId)
        {
            string norm = NormalizePartyAiMemberId(memberId);
            if (string.Equals(norm, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase))
            {
                bool changed = !ValeriusJoinModalSeen;
                ValeriusJoinModalSeen = true;
                return changed;
            }
            return MarkCutsceneWatched("party_join_modal_seen:" + norm);
        }

        /// <summary>Retorna (ou cria) o perfil de IA persistido do membro informado. O parceiro primário usa a instância <see cref="PartnerAi"/>.</summary>
        public PartnerAiSettings GetOrCreateMemberAi(string memberId)
        {
            EnsurePartyData();
            string norm = NormalizePartyAiMemberId(memberId);
            if (string.Equals(norm, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase))
                return PartnerAi;

            for (int i = 0; i < PartyMemberAiList.Count; i++)
            {
                var entry = PartyMemberAiList[i];
                if (entry != null && string.Equals(NormalizePartyAiMemberId(entry.MemberId), norm, StringComparison.OrdinalIgnoreCase))
                {
                    entry.MemberId = norm;
                    entry.Sanitize();
                    return entry;
                }
            }

            var created = new PartnerAiSettings
            {
                MemberId = norm,
                Mode = PartnerAi != null ? PartnerAi.Mode : PartnerAiMode.Aggressive,
                Target = PartnerAi != null ? PartnerAi.Target : PartnerTargetPolicy.AssistHero,
                Skill = PartnerAi != null ? PartnerAi.Skill : PartnerSkillPolicy.Auto,
                PotionThresholdPercent = PartnerAi != null ? PartnerAi.PotionThresholdPercent : 35,
                KeepDistance = PartnerAi != null ? PartnerAi.KeepDistance : PartnerKeepDistance.Medium
            };
            created.Sanitize();
            PartyMemberAiList.Add(created);
            return created;
        }

        /// <summary>Aplica uma ordem tática global de modo de IA para todos os companheiros do grupo.</summary>
        public void ApplyModeToAllMembers(PartnerAiMode mode)
        {
            EnsurePartyData();
            PartnerAi.Mode = mode;
            for (int i = 0; i < PartyMemberAiList.Count; i++)
            {
                if (PartyMemberAiList[i] != null)
                    PartyMemberAiList[i].Mode = mode;
            }
        }

        public bool IsPartyMember(string memberId)
        {
            if (string.IsNullOrEmpty(memberId)) return false;
            if (PartyMemberIds != null && PartyMemberIds.Contains(memberId)) return true;
            // Saves anteriores à lista: o recrutamento de Valerius já valia como membro.
            return memberId == PartyCompanionIds.ValeriusKorr && ValeriusKorrRecruited;
        }

        /// <summary>Entra na party (idempotente). Mantém o objetivo em texto limpo para o rastreador de missões.</summary>
        public bool AddPartyMember(string memberId)
        {
            if (string.IsNullOrEmpty(memberId)) return false;
            EnsurePartyData();
            bool added = !PartyMemberIds.Contains(memberId);
            if (added) PartyMemberIds.Add(memberId);
            if (memberId == PartyCompanionIds.ValeriusKorr && !ValeriusKorrRecruited)
                RecruitValeriusKorrAtEastGate();
            return added;
        }

        public const string DefaultCrateraObjectiveText =
            "Explore a Cratera da Nave, fortaleça-se nos 3 caminhos (Lv. 1–7) e encontre Valerius Korr na Entrada da Caverna a Leste.";

        public const string ValeriusLeapOfFaithObjectiveText =
            "Execute o Salto da Fé [F] na borda do Pico de Valerius Korr para descer ao vale e seguir até a Entrada da Caverna.";

        public const string ValeriusNextObjectiveText = "Atravesse a Entrada da Caverna com Valerius Korr até o Cenário B (Lv. 8–13).";

        public bool NeedsValeriusLeapOfFaith =>
            (ValeriusKorrRecruited || IsPartyMember(PartyCompanionIds.ValeriusKorr))
            && !ValeriusLeapOfFaithCompleted
            && !Phase1Completed
            && ActiveMap == Chapter01MapId.Map1_KharDunSurface
            && !CenarioBTabletRead
            && !CenarioBPillarPuzzleSolved
            && !CenarioBCrystalBridgeMaterialized
            && !CenarioBFloatingCrystalCollected
            && !CenarioBHiddenPortalActive;

        public const string CenarioBTabletObjectiveText =
            "Cenário B: Leia a Placa 'SÍMBOLOS DOS PILARES' — ative na ordem para desbloquear o caminho (Ponte de Cristal).";

        public const string CenarioBPillarsObjectiveText =
            "Ative na ordem para desbloquear o caminho (1º NE → 2º SE → 3º NW → 4º SW): [C] → [◇] → [^^] → [C*].";

        public const string CenarioBCrystalObjectiveText =
            "Ponte de Cristal materializada sobre o Precipício! Atravesse até a Ilha Central e pegue o Cristal Flutuante.";

        public const string CenarioBPortalObjectiveText =
            "Cristal coletado! O Portal Oculto a Oeste abriu com luz intensa — atravesse para o Cenário C (Cidade do Koor)!";

        /// <summary>
        /// Reconcilia em ordem cronológica estrita os marcos da Fase 1 (Cenário A → B → C → Dilema → Retorno à Nave)
        /// e corrige <see cref="ActiveObjectiveText"/> caso um save antigo ou transição tenha ficado preso em etapa anterior.
        /// </summary>
        public void ReconcileChronologicalState(KharDunCenarioCBossDilemmaState dilemma = null, bool journeyChapter01Completed = false)
        {
            EnsurePartyData();

            bool completedByDilemma = dilemma != null &&
                ((dilemma.ChosenOption == CenarioCDilemmaChoice.AbandonCityGoDirect && !dilemma.PendingReturnToCrashedShip && dilemma.Phase == CenarioCBossSequencePhase.DecisionResolved) ||
                 (dilemma.BacktrackEscapeCompleted && !dilemma.PendingReturnToCrashedShip));

            bool pendingReturn = dilemma != null && dilemma.PendingReturnToCrashedShip;
            if (journeyChapter01Completed || (!pendingReturn && (Phase1Completed || completedByDilemma)))
            {
                Phase1Completed = true;
                ValeriusKorrRecruited = true;
                ValeriusLeapOfFaithCompleted = true;
                CenarioBCaveUnlocked = true;
                CenarioBCrystalBridgeMaterialized = true;
                CenarioBFloatingCrystalCollected = true;
                CenarioBHiddenPortalActive = true;
                EnsurePartyData();
                return;
            }

            // Propagação monotônica para frente dos pré-requisitos da trilogia
            if (ActiveMap == Chapter01MapId.Map3_KharDunCenarioC)
            {
                CenarioBHiddenPortalActive = true;
                CenarioBFloatingCrystalCollected = true;
                CenarioBCrystalBridgeMaterialized = true;
                CenarioBPillarPuzzleSolved = true;
                CenarioBCaveUnlocked = true;
                ValeriusLeapOfFaithCompleted = true;
                ValeriusKorrRecruited = true;
            }
            else if (CenarioBHiddenPortalActive || CenarioBFloatingCrystalCollected)
            {
                CenarioBHiddenPortalActive = true;
                CenarioBFloatingCrystalCollected = true;
                CenarioBCrystalBridgeMaterialized = true;
                CenarioBPillarPuzzleSolved = true;
                CenarioBCaveUnlocked = true;
                ValeriusLeapOfFaithCompleted = true;
            }
            else if (CenarioBCrystalBridgeMaterialized || CenarioBPillarPuzzleSolved)
            {
                CenarioBCrystalBridgeMaterialized = true;
                CenarioBPillarPuzzleSolved = true;
                CenarioBCaveUnlocked = true;
                ValeriusLeapOfFaithCompleted = true;
            }
            else if (ActiveMap == Chapter01MapId.Map2_KharDunCavern)
            {
                CenarioBCaveUnlocked = true;
                ValeriusLeapOfFaithCompleted = true;
            }

            if (CenarioBTabletRead)
            {
                ValeriusLeapOfFaithCompleted = true;
            }

            if (ValeriusKorrRecruited || IsPartyMember(PartyCompanionIds.ValeriusKorr))
            {
                ValeriusKorrRecruited = true;
                CenarioBCaveUnlocked = true;
            }

            // Dilema pós-boss / desabamento / retorno à nave sempre tem precedência sobre objetivos anteriores
            if (dilemma != null &&
                (dilemma.PendingReturnToCrashedShip ||
                 dilemma.Phase == CenarioCBossSequencePhase.CavernCollapsingToDoor ||
                 dilemma.AwaitingDwarfEvacuationTalk ||
                 dilemma.EvacuationCountdownActive ||
                 (dilemma.ChosenOption == CenarioCDilemmaChoice.SaveCidadeDoKoor && dilemma.MustBacktrackThroughEntry && !dilemma.BacktrackEscapeCompleted)))
            {
                UpdateObjectiveAfterCenarioCDilemma(dilemma);
                return;
            }

            // Atualiza ActiveObjectiveText conforme a etapa cronológica mais avançada da Fase 1
            if (ActiveMap == Chapter01MapId.Map3_KharDunCenarioC)
            {
                ActiveObjectiveText = KoorDwarfShopTutorialCompleted
                    ? CenarioCBossObjectiveText
                    : CenarioCTalkToDwarfObjectiveText;
            }
            else if (CenarioBHiddenPortalActive || CenarioBFloatingCrystalCollected)
            {
                ActiveObjectiveText = CenarioBPortalObjectiveText;
            }
            else if (CenarioBCrystalBridgeMaterialized || CenarioBPillarPuzzleSolved)
            {
                ActiveObjectiveText = CenarioBCrystalObjectiveText;
            }
            else if (ActiveMap == Chapter01MapId.Map2_KharDunCavern)
            {
                if (!CenarioBPillarWarActive)
                    ActiveObjectiveText = CenarioBTabletRead ? CenarioBPillarsObjectiveText : CenarioBTabletObjectiveText;
            }
            else if (ValeriusKorrRecruited || CenarioBCaveUnlocked)
            {
                ActiveObjectiveText = NeedsValeriusLeapOfFaith
                    ? ValeriusLeapOfFaithObjectiveText
                    : ValeriusNextObjectiveText;
            }
            else if (string.IsNullOrWhiteSpace(ActiveObjectiveText))
            {
                ActiveObjectiveText = DefaultCrateraObjectiveText;
            }
        }

        /// <summary>Normaliza dados de party vindos de saves antigos (campos nulos, recrutado sem lista).</summary>
        public void EnsurePartyData()
        {
            if (PartyMemberIds == null) PartyMemberIds = new List<string>();
            if (PartnerAi == null) PartnerAi = new PartnerAiSettings();
            PartnerAi.Sanitize();
            if (!Enum.IsDefined(typeof(PartyFormationKind), PartyFormation))
                PartyFormation = PartyFormationKind.VanguardWedge;
            if (PartyMemberAiList == null) PartyMemberAiList = new List<PartnerAiSettings>();
            for (int i = PartyMemberAiList.Count - 1; i >= 0; i--)
            {
                if (PartyMemberAiList[i] == null) { PartyMemberAiList.RemoveAt(i); continue; }
                PartyMemberAiList[i].Sanitize();
            }
            if (ValeriusKorrRecruited && !PartyMemberIds.Contains(PartyCompanionIds.ValeriusKorr))
                PartyMemberIds.Add(PartyCompanionIds.ValeriusKorr);
            if ((ValeriusKorrRecruited || PartyMemberIds.Contains(PartyCompanionIds.ValeriusKorr)) && !CenarioBCaveUnlocked)
                CenarioBCaveUnlocked = true;
        }
    }
}
