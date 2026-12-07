# Menus não pausam o mundo (t536u)

Pedido do Mayke: "Ao abrir qualquer menu, shop etc., o mundo não deve parar, tudo continua, os bichos te batem etc."
Estilo ARPG online (Diablo): abrir loja/inventário não pausa nada.

## Onde estava a pausa (achados)
- `Time.timeScale = 0`: **só** na Pausa Tática [Z] (`KharDunWorldCombatController.GenesisBoss.cs`). Nenhum menu mexia no timeScale.
- `AudioListener.pause`: não é usado (só `= false` no vídeo de cutscene).
- **A pausa real** era um `return` antecipado no `KharDunSceneRuntimeController.Update` quando `IsAnyNonPartyModalOpen || PartyUiInputGate.IsBlocking || tutorialOwnsInput`:
  nada de `_worldCombat.Tick` (IA, combate, spawns, projéteis, status, cooldowns, respawn), movimento nem câmera.
- `PartyCompanionDirector.LateUpdate` congelava o parceiro com qualquer modal.
- `GameplayUiRuntime.IsBlockingWorld()` agrupava ficha/bestiário/diário/configurações como "bloqueia o mundo".
- `UIInputGateState` tratava todo menu como modal duro (travava também Espaço/skills/poção).

## Regra nova (`MenuWorldRules`, pura e testada)
| Tela | Mundo | Input de jogo |
|---|---|---|
| Loja/mercador, saves, loot do baú, ficha/inventário/herói/skills, bestiário, diário/mapa | **roda** | ponteiro e Enter/F são do menu; **hotbar 1–8/Espaço/poção seguem** (campo de texto focado e rebind já bloqueiam via `GameInputBindings.WasPressed`) |
| Configurações, menu de Atalhos, caixa de diálogo da party, painel da IA do parceiro | **roda** | tudo travado (rebind / navegação por teclado) |
| **Exceções que CONGELAM** | | |
| Vídeo de cutscene, dilema em câmera lenta (tem o próprio timeScale), loading/transição de mapa | congela | travado |
| Encontro roteirizado do Valerius (fade, balões, convite de entrada), Enigma dos 4 Pilares | congela | travado |
| Tutorial bloqueante ("Pular tutorial?", tutorial da IA do parceiro) | congela | travado |
| Pausa Tática [Z] explícita (Khar-Dûn e Vael-Mora) e "Pausa" do modo arena legado (Espaço/V) | pausa (explícita) | só mira/fila |

Não existe um menu "Pausar" no Esc: Esc abre Configurações, que agora **não** pausa.

## Comportamento com menu aberto
- Herói continua alvo: toma dano, morre. Ao cair, `CloseGameplayMenus()` fecha loja, saves, baú e painéis exclusivos.
- Cutscene/loading que começa com menu aberto fecha o menu antes de congelar.
- Herói ignora WASD, giro/zoom de câmera por teclado e cliques no mundo; o auto-approach de alvo (auto-ataque) continua andando.
- Se a Pausa Tática [Z] estava ativa quando um menu abre, ela termina (mundo volta a andar).
- Cutscene por proximidade (`TickValeriusIntroTrigger`) não dispara com menu aberto.
- Animações de UI usam `unscaledDeltaTime`: sem mudança.
- Nave-Mãe e Vael-Mora não têm monstros nem simulação hostil: sem mudança (modais só travam o input).

## Arquivos
`MenuWorldRules.cs`, `KharDunSceneRuntimeController.MenuWorld.cs`, `KharDunWorldCombatController.MenuWorld.cs` (novos);
`KharDunSceneRuntimeController.cs` (Update + UpdateHeroAndCamera), `Input/UIInputBlocker.cs` (portão "mole"),
`Input/GameplayUiRuntime.cs`, `Party/PartyCompanionDirector.cs`; testes `MenuNoPauseTests.cs`.

## Espaço não é submit da UI
Com menu aberto e um botão focado, o Input System padrão tratava Espaço como Submit (ativa o botão) *e* como ataque.
A UI agora confirma só com Enter / NumpadEnter, clique ou F nos painéis (`UiSubmitKeyRules` + `UguiEventSystemBootstrap`).
Espaço continua atacando (hotbar/combate), inclusive com botão focado, e não fecha popups da ficha.
Exceções congeladas (balão do Valerius, Enigma dos 4 Pilares) ainda podem avançar com Espaço: o mundo e o combate estão parados, então não há disparo duplo.
