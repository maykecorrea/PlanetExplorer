# Nota de merge: feat/party-join × feat/meditating-npc (Valerius Korr)

**Decisão (Mayke): existe UM diálogo só no encontro com Valerius — a caixa emoldurada do
feat/party-join (`PartyDialogueBoxPanel`).** O diálogo em balões do feat/meditating-npc
(`SpeechBalloonDialogueOverlay`) fica desligado quando a party está na cena.

## Fluxo depois do merge

1. Gatilho do meditating-npc (herói a ~5 m do platô do morro, ou F no `Socket_Personagem_Leste`)
   → vídeo `StreamingAssets/Cutscenes/valerius_korr_intro.mp4` (tocado, pulado, com erro ou ausente).
2. `OnValeriusIntroCompleted` → `StartValeriusEncounterDialogue()`. Com
   `PartyOwnsEncounterDialogue` (`_party != null` e alguém inscrito em `ValeriusPartyJoinRequested`)
   **não abre balões**: marca `valerius_korr_encounter_dialogue` (a retomada pelos balões não volta) e
   chama `FinishValeriusEncounterScene` → `ValeriusEncounterSceneCompleted` → `BeginValeriusPartyJoin`
   → `ValeriusPartyJoinRequested`.
3. `PartyCompanionDirector` (inscrito por reflexão no `Bind`) → `ContinueAfterExternalCutscene()` →
   caixa de diálogo emoldurada com as falas canônicas do Cap. I → modal "entrou no grupo" (rosto 3D)
   → Valerius segue o herói (+ Controle da IA / tutorial).
4. Sem diretor da party na cena (ex.: testes/capturas do meditating), os balões continuam como antes.

## Conflitos e resolução (`KharDunSceneRuntimeController.cs`)

- `Update`/`modalBlocking`: fica a versão do party-join (roteador de atalhos do tab-hotkeys +
  `IsAnyNonPartyModalOpen || PartyUiInputGate.IsBlocking`); `_balloonDialogue.IsActive` do meditating
  entra em `IsAnyNonPartyModalOpen`.
- `TryInteractNearest` / `Socket_Personagem_Leste`: fica a do meditating (vídeo → cena → entrada).
  Save antigo "recrutado pelo toast" sem ter visto o modal: chama `_party.ContinueAfterExternalCutscene()`
  antes do aviso "Valerius Korr já está no grupo." (mostra diálogo/modal 1×).
- `StartValeriusEncounterDialogue`: guarda `PartyOwnsEncounterDialogue` no começo (passo 2).
- Não tocamos no morro/pose/escadaria (`ValeriusMeditationHill`, `MeditationPoseDriver`).

## Roda uma vez só

- Vídeo: flag `valerius_korr_intro` (Played/Skipped) e `ShouldTriggerIntro` recusa com Valerius recrutado.
- Diálogo/modal: `PartyJoinFlow.Begin` recusa com o fluxo rodando ou com membro + modal visto;
  `ValeriusEncounterDialogueSeen` não repete as falas; `AddPartyMember` marca `ValeriusKorrRecruited`,
  então `BeginValeriusPartyJoin` e `ShouldPlayEncounterDialogue` também param.
- Verificado no ensaio (ramo local `trial/party-join-x-meditating`, sem push) com
  `PlanetDiscover.Editor.PartyMeditatingFlowOnceCheck.RunBatch`: gatilho → 1 pedido de entrada,
  0 balões, diálogo 1×, modal 1×; gatilho/socket/retomada de novo não repetem nada.

## Efeito colateral conhecido

`ValeriusMeditationCaptureRunner` (capturas 08–10 dos balões) não gera mais essas imagens com a party
na cena — esperado, os balões estão desligados de propósito.
