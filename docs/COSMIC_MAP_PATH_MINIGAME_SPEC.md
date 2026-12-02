# Spec — Minigame "Caminho do Mapa Cósmico" (Evento Especial de Baús 5%)

> **Status:** Registrado em memória / Aguardando vídeo de desbloqueio do planeta enviado pelo diretor para iniciar a implementação.
> **Referência visual:** `media_1796211271085_721c96ca.png` (grade vertical 4 colunas × 8 fileiras, progresso de baixo para cima com contador de tentativas no topo).

---

## 1. Gatilho do Evento
- **Onde acontece:** ao abrir qualquer **Baú do Tesouro** (`TreasureChestSystem` / `GameSession.TryOpenTreasureChest`).
- **Chance de disparo:** **5%** (`0.05`) por baú aberto (enquanto o jogador ainda não tiver completado `5/5` pedaços do Mapa Cósmico ativo).
- **Fluxo:** após o loot normal do baú (ou em sequência imediata ao fechar o modal de loot), abre o modal temático **Cosmic Obsidian/Gold AAA** do minigame **Caminho do Mapa Cósmico**.

---

## 2. Regras do Minigame (4 Caminhos · 2 Certos · 2 Errados)
- **Tabuleiro:** **4 colunas** por fileira, subindo de baixo para cima até o topo (ex.: **8 fileiras**, conforme referência).
- **Distribuição por fileira:** exatamente **2 casas corretas (seguras)** e **2 casas erradas (armadilha/erro)** sorteadas de forma aleatória em cada fileira.
- **Tentativas:** limite de tentativas exibido no topo (ex.: `5/5` tentativas, configurável em constante de `Core`).
- **Ao clicar em uma casa CERTA:**
  - Revela o marcador de caminho seguro naquela casa (seta/runa cósmica luminosa) e libera a fileira imediatamente acima para a próxima escolha.
- **Ao clicar em uma casa ERRADA:**
  - Consome `1` tentativa e **revela a fileira de erros** (mostra onde estão os erros daquela fileira), permitindo tentar novamente naquela fileira enquanto restarem tentativas.
  - Se as tentativas chegarem a `0`, o minigame encerra sem conceder o pedaço do mapa (o jogador poderá tentar novamente quando outro baú disparar os 5%).
- **Vitória:** ao acertar a fileira do **topo**, o jogador vence o minigame e recebe **+1 Pedaço do Mapa Cósmico**.

---

## 3. Progressão dos 5 Pedaços & Evento de Desbloqueio do Planeta
- **Meta:** juntar **5 pedaços** (`0/5 → 5/5`) do Mapa Cósmico (persistido no `SaveRepository`).
- **Ao coletar o 5º pedaço (`5/5`):**
  1. Dispara automaticamente o **Evento Especial de Planeta Desbloqueado**.
  2. Toca o **vídeo cinematográfico** (arquivo a ser fornecido pelo diretor → `StreamingAssets/Videos/...` via `CutsceneVideoOverlayController`).
  3. **Logo após o vídeo terminar**, exibe um **modal/texto narrativo** explicando o que aconteceu e confirmando que a localização do planeta secreto foi revelada no Mapa Estelar.
  4. Desbloqueia permanentemente o **Planeta Secreto** no `StarGalaxySystem` / Mapa Estelar.

---

## 4. Decisão Oficial — Recompensa do Planeta Secreto
- **Planeta Secreto (`planet_secret_aether` — *"Santuário do Éter"*):** modelo 3D esculpido em `Resources/Models/Planets/planet_secret_aether.fbx` + kit compartilhado em `Resources/Textures/Planets/SecretPlanet/`. **REGRA OBRIGATÓRIA:** as mesmas 7 texturas usadas no exterior orbital DEVEM ser reutilizadas na construção do interior do planeta — detalhes em [SECRET_PLANET_EXTERIOR_INTERIOR_RULE.md](SECRET_PLANET_EXTERIOR_INTERIOR_RULE.md).
- **Recompensa definida pelo diretor:** a **Classe Especial Secreta `Arconte do Éter` (`arconte_eter`)** — Mago Espiritual-Cósmico-Científico do Universo (`SpecialCosmicMageClassSystem.cs`), já implementada no Core/Backend/Presentation:
  - **Passiva 1 (Sintonia Vital Planetária):** integra a força vital do planeta atual, dando `+35%` de resistência natural ao ambiente/elementos do planeta em que está.
  - **Passiva 2 / Aura (`Presságio`):** todos os monstros próximos no mapa (raio `11,5 m`, inclusive Chefes) recebem o debuff **Presságio** (`-25%` Defesa Física e `-25%` Defesa Mágica; `-15%` em Chefes).
  - **3 Magias AoE:** `1` de Chão (`eter_campo_gravidade`, CD `14s`) + `2` de Chain (`eter_corrente_astral` 5 alvos CD `16s`, `eter_cadeia_entropia` 6 alvos + Presságio CD `24s`).
  - **1 Magia Suprema Single-Target:** `eter_meteoro_dual` (*Meteoro de Luz e Escuridão*, CD **`300s` = `5 minutos`**, acerta apenas o `1` inimigo marcado).
  - **Trava Anti-Exploit:** impossível retirar um personagem do grupo ou trocar sua classe enquanto qualquer magia estiver em cooldown.

---

## 5. Arquitetura Prevista (quando o vídeo chegar)
1. **`Core` (C# puro, zero Unity):** `CosmicMapPathMinigameSystem.cs` (estado do tabuleiro `4×8`, sorteio 2 certos / 2 errados por fileira, revelação de erros na fileira, contagem de tentativas, progresso `0..5` pedaços e estado de planeta desbloqueado).
2. **`Backend`:** integração no `GameSession.cs` (rolagem `5%` em `TryOpenTreasureChest`, coleta do pedaço, evento de conclusão `5/5`) + persistência no `SaveRepository.cs`.
3. **`Presentation`:**
   - `CosmicMapPathMinigameOverlay.cs` (UI AAA estilo Cosmic Obsidian/Gold, grid `4×8` interativo, animações de acerto/erro, contador de pedaços `X/5`).
   - Vídeo em `Game/Assets/StreamingAssets/Videos/...` tocado via `CutsceneVideoOverlayController` ao atingir `5/5`, seguido do modal narrativo explicativo + desbloqueio no Mapa Estelar.
4. **`Tests/EditMode`:** testes determinísticos cobrindo chance `5%`, exatamente `2` certos + `2` errados por fileira, revelação de erros ao errar, progresso até o topo, `5/5` disparando vídeo + texto + desbloqueio e persistência em save.
