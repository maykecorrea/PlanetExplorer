---
title: Multi-agentes no mesmo repositorio Git - Planet Discover
versao: 1.0
---

# Varios agentes no mesmo repositorio sem um apagar o trabalho do outro

Este documento e para **qualquer agente de IA (ou pessoa)** que vai mexer no repositorio `maykecorrea/PlanetExplorer` ao mesmo tempo que outros agentes. Leia inteiro antes de comecar. As regras sao obrigatorias.

---

## 1. O problema e a solucao

**O problema.** Dois agentes editam o mesmo arquivo ao mesmo tempo, cada um na sua copia. Quando os dois enviam, aparece um conflito. Se o segundo agente resolve o conflito do jeito errado ("fico com a minha versao") ou usa `git push --force`, **o trabalho do primeiro some**.

O Git nunca guarda "duas versoes" escondidas do mesmo arquivo. O perigo real e:
- conflito resolvido mal;
- force-push;
- dois agentes trabalhando direto na `main`.

**A solucao tem 4 camadas.** Cada camada pega o que a anterior deixou passar:

| Camada | O que faz | Onde |
|---|---|---|
| 1. Isolamento | Cada agente tem um branch proprio (`agent/<nome>/<tarefa>`) e uma pasta propria (worktree). Ninguem trabalha na `main`. | `agent.sh start` |
| 2. Reserva (lock) | Antes de editar um arquivo compartilhado, o agente reserva o arquivo. Se outro agente ja reservou, recebe `OCUPADO`. As reservas ficam no branch `agent-locks` do GitHub; o push e atomico, entao so um agente ganha. | `agent.sh claim` |
| 3. Travas automaticas | Os hooks `pre-commit` e `pre-push` bloqueiam: commit na `main`, commit de arquivo reservado por outro, arquivo quente sem reserva, push na `main` e force-push em branch alheio. | `tools/agent/hooks/` |
| 4. Integracao controlada | Entrada na `main` so por Pull Request. O CI reprova PR que mexe em arquivo reservado por outro. Um integrador faz merge de um PR por vez. | `.github/workflows/agent-locks-check.yml` |

```mermaid
flowchart LR
    A["start: branch + worktree"] --> B["sync: atualiza com a main"]
    B --> C{"claim do arquivo"}
    C -- "OK" --> D["edita + commit pequeno"]
    C -- "OCUPADO (rc 2)" --> E["outra tarefa ou --wait"]
    E --> C
    D --> F["sync de novo"]
    F -- "conflito (rc 3)" --> G["junta AS DUAS versoes"]
    G --> F
    F -- "ok" --> H["finish: push + Pull Request"]
    H --> I["CI verifica reservas"]
    I --> J["integrador faz merge"]
    J --> K["done: libera reservas e remove worktree"]
```

---

## 2. Regras de ouro (decore)

1. **Nunca trabalhe na `main`.** Sempre `agent.sh start`.
2. **Reserve antes de editar** arquivo que outro agente possa tocar. Arquivo quente: reserva obrigatoria.
3. **`OCUPADO` significa NAO EDITE.** Escolha outra tarefa ou espere.
4. **`sync` com frequencia:** no inicio, a cada ~1 hora e antes de entregar.
5. **Em conflito, junte as duas versoes.** Proibido apagar o codigo do outro agente.
6. **Entrega so por Pull Request** (`agent.sh finish`).
7. **Proibido:**
   - `git push --force` em branch que nao e seu;
   - push direto na `main`;
   - `AGENT_SKIP_HOOKS=1`;
   - `git commit --no-verify`.
8. **Depois do merge, rode `agent.sh done`.** Reserva esquecida trava os outros.
9. **Commits pequenos, com prefixo:** `[seu-nome] o que mudou`.
10. **Prefira criar arquivo novo** (classe `partial`) a crescer arquivo gigante compartilhado.

---

## 3. Configuracao (uma vez por maquina/clone)

```bash
cd PlanetExplorer                 # clone principal
git checkout main && git pull
bash tools/agent/agent.sh setup   # instala hooks, cria branch agent-locks, ajusta o git
bash tools/agent/agent.sh doctor  # deve mostrar hooks OK e reservas OK
```

O `setup` configura:
- `core.hooksPath=tools/agent/hooks`, para que os hooks venham junto com o repositorio;
- `pull.rebase=true` e `rebase.autoStash=true`;
- `rerere.enabled=true`, para que o Git lembre como voce resolveu um conflito;
- `merge.conflictStyle=zdiff3`, que mostra tambem a versao original no conflito;
- `push.default=current`;
- o Unity Smart Merge, se o `UnityYAMLMerge` existir na maquina;
- `.agent-id` adicionado ao exclude local.

> Windows: rode os comandos no **Git Bash**. Linux/macOS: terminal normal. Requer git 2.30+. `gh` (GitHub CLI) e opcional, mas abre o PR sozinho.

---

## 4. Fluxo diario do agente

### 4.1 Comecar uma tarefa
```bash
bash tools/agent/agent.sh start <seu-nome> <tarefa>
# exemplo:
bash tools/agent/agent.sh start agente-ui inventario-filtros
cd ../PlanetExplorer-wt/agente-ui-inventario-filtros
```
Isso cria o branch `agent/agente-ui/inventario-filtros` a partir da `main` atual e uma pasta so sua. **Trabalhe somente nessa pasta.**

Nomes: letras minusculas, numeros, `-` e `_`. Use sempre o **mesmo nome de agente**.

### 4.2 Reservar antes de editar
```bash
bash tools/agent/agent.sh claim Game/Assets/Scripts/Presentation/UI/InventoryPanel.cs
bash tools/agent/agent.sh claim Game/Assets/Scripts/Presentation/UI/Inventario/   # pasta inteira (termina com /)
bash tools/agent/agent.sh claim GUIA_DA_BIBLIOTECA.md --ttl 1                     # prazo curto: 1 hora
```

Possiveis respostas:
- `OK reservado`: pode editar.
- `OCUPADO` (codigo de saida **2**): outro agente esta com o arquivo, e a saida mostra quem, a tarefa e quanto tempo falta.
  - **Nao edite.**
  - Faca outra parte da tarefa.
  - Ou espere com `claim <arquivo> --wait 30`, que tenta por ate 30 minutos.
- Reserva de **pasta** bloqueia todos os arquivos dentro dela. Reserva de arquivo dentro de uma pasta reservada por outro tambem da `OCUPADO`.

As reservas valem **8 horas** por padrao. Para estender: `agent.sh renew`.

### 4.3 Editar e commitar
```bash
git add <arquivos>
git commit -m "[agente-ui] filtro por raridade no inventario"
```
O `pre-commit` confere automaticamente:
- que voce nao esta na `main`;
- que nenhum arquivo do commit esta reservado por outro agente (inclui apagar e renomear);
- que todo arquivo quente do commit foi reservado por voce.

Se bloquear, a mensagem diz exatamente o que fazer.

### 4.4 Atualizar com a main (sync)
```bash
bash tools/agent/agent.sh sync
```
Faz `fetch` e `rebase` do seu branch em cima da `main` mais nova. Se der conflito, para com **codigo 3** e mostra o protocolo (secao 7).

### 4.5 Entregar
```bash
bash tools/agent/agent.sh finish          # sync + check + push + abre Pull Request (com gh)
bash tools/agent/agent.sh finish --no-pr  # so envia o branch; abra o PR no site
```
**Nao libere as reservas agora.** Elas protegem o seu PR ate o merge.

### 4.6 Depois do merge
```bash
bash tools/agent/agent.sh done
```
O `done` confere que o branch entrou na `main`, depois libera todas as suas reservas, remove o worktree e apaga o branch local. Para a proxima tarefa, use `start` de novo.

---

## 5. Referencia de comandos

| Comando | O que faz | Codigo de saida |
|---|---|---|
| `setup` | Instala hooks, cria `agent-locks`, configura o git | 0 / 1 |
| `doctor` | Diagnostico (hooks, reservas, branch atual, gh) | 0 ok / 1 problema |
| `start <agente> <tarefa>` | Branch `agent/<agente>/<tarefa>` + worktree em `../PlanetExplorer-wt/` | 0 / 1 |
| `claim <caminho>... [--ttl H] [--wait M]` | Reserva arquivos/pastas | 0 ok / **2 ocupado** |
| `release <caminho>... \| --all` | Libera reservas suas | 0 / 1 |
| `renew [--ttl H]` | Renova o prazo de todas as suas reservas | 0 / 1 |
| `status [--mine]` | Lista reservas (todas ou so as suas) | 0 |
| `who <caminho>` | Quem reservou; avisa se o arquivo e quente | 0 |
| `hot` | Mostra a lista de arquivos quentes | 0 |
| `sync` | Rebase na `main` atual | 0 / **3 conflito** |
| `check [--staged\|--branch]` | Confere se voce tocou em algo reservado por outro | 0 / 1 |
| `finish [--no-pr]` | sync + check + push + PR | 0 / 1 / 3 |
| `done` | Apos merge: libera reservas e remove o worktree | 0 / 1 |
| `steal <caminho>` | Toma reserva **expirada** de outro agente | 0 / 1 |
| `unlock-force <caminho>` | So o integrador (`AGENT_ROLE=integrator`): remove qualquer reserva | 0 / 1 |

Variaveis de ambiente:

| Variavel | Uso |
|---|---|
| `AGENT_NAME` | Nome do agente quando nao ha `.agent-id` (por exemplo, no clone principal) |
| `AGENT_ROLE=integrator` | Libera commit e push na `main`. **So o integrador.** |
| `AGENT_LOCK_TTL_HOURS` | Prazo padrao das reservas (padrao 8) |
| `AGENT_WORKTREE_BASE` | Muda a pasta onde os worktrees sao criados |
| `AGENT_SKIP_HOOKS=1` | Desliga os hooks. **Proibido para agentes.** So para emergencia humana. Mesmo assim, o CI do PR pega a violacao. |

---

## 6. Arquivos quentes e divisao por area

**Arquivo quente** e um arquivo que muitos agentes editam. A lista fica em `tools/agent/hot-files.txt` e foi montada a partir dos arquivos mais alterados nos ultimos 300 commits. Para commitar um arquivo quente e preciso ter reservado:

| Arquivo / padrao | Por que e quente |
|---|---|
| `GUIA_DA_BIBLIOTECA.md` | 54 alteracoes em 300 commits. Todo agente registra arquivo novo aqui. Reserve com `--ttl 1`, edite so a sua secao e libere logo. |
| `AGENTS.md`, `docs/INTERACTABLE_VISUAL_GUARD.md` | Regras do projeto |
| `Game/Assets/Scripts/Backend/GameSession*.cs` | Sessao e save, usado por tudo (22 alteracoes) |
| `Game/Assets/Scripts/Presentation/KharDun*Controller*.cs` | Controladores de cena gigantes (31 e 32 alteracoes) |
| `Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController*.cs` | Modo nave (19 alteracoes por arquivo) |
| `Game/Assets/Scripts/Presentation/UI/SplitCharacterModalPanel*.cs` | Ficha do personagem (20 alteracoes) |
| `Game/Assets/Scenes/*.unity` | Cenas Unity: o merge quase sempre quebra |
| `Game/ProjectSettings/*`, `Game/Packages/manifest.json`, `packages-lock.json` | Configuracao global |
| `.github/workflows/*`, `.gitattributes`, `.gitignore`, `tools/agent/*` | Infraestrutura |

**Divida o trabalho por area.** Use as areas do `GUIA_DA_BIBLIOTECA.md` e de a cada agente uma area por vez:

| Agente | Area (secao do GUIA) | Pode reservar pasta inteira |
|---|---|---|
| agente-ui | Frontend > UI / UX | `Game/Assets/Scripts/Presentation/UI/<subpasta da tela>/` |
| agente-cenas | Frontend > Cenas, Mapas & Exploracao | 1 cena `.unity` por vez + o controlador dela |
| agente-3d | Frontend > Personagens, 3D, Animacao & Armas | pasta de modelos/prefabs do personagem |
| agente-combate | Frontend > Combate, Bosses & VFX / Backend > Core Combate | arquivos de combate/boss |
| agente-audio | Frontend > Audio, Videos & Input | pasta de audio |
| agente-backend | Backend > Sessao, Conta, Save / Core | `GameSession*.cs` (quente) |
| agente-server | Backend > Servidor API / VPS | `Server/` |
| agente-portal | Portal Launcher | `Portal/` |

Para mudar a lista de quentes: `claim tools/agent/hot-files.txt` e depois Pull Request.

---

## 7. Protocolo de conflito (obrigatorio)

Quando o `sync` para com `CONFLITO NO REBASE`:

1. Veja os arquivos em conflito: `git status`.
2. Em cada arquivo, procure os marcadores:
   ```
   <<<<<<< (versao da main - trabalho de OUTRO agente)
   ||||||| (versao original, antes dos dois)
   =======
   >>>>>>> (seu commit)
   ```
3. **Junte as duas mudancas.**
   - Se cada lado adicionou algo diferente, fique com os dois.
   - Se os dois mudaram a mesma linha, escreva uma versao que faca as duas coisas.
4. **Nunca** resolva escolhendo um lado so (`git checkout --ours` ou `--theirs`) sem ler. **Nunca** apague o codigo do outro agente.
5. Se nao entender o codigo do outro, pare com `git rebase --abort` e avise o integrador, dizendo o arquivo e os dois PRs.
6. Depois de resolver:
   ```bash
   git add <arquivo>
   git rebase --continue
   ```
7. Compile e rode os testes. So depois disso, `agent.sh finish`.
8. Se aparecerem marcadores esquecidos (`<<<<<<<`), o CI reprova o PR.

Binario (png, fbx, wav e outros) nao tem merge: em conflito, sobra escolher uma versao inteira. Por isso binario compartilhado so se edita com reserva.

---

## 8. Regras especificas do Unity

- **Cena (`.unity`): um agente por cena**, sempre com `claim`. Ja e arquivo quente.
- **Prefab, material, `.asset`:** reserve antes se outro agente puder estar usando.
- **Smart Merge:** o `.gitattributes` marca os arquivos YAML do Unity com `merge=unityyamlmerge`. O `setup` configura o driver se achar o `UnityYAMLMerge` do Unity instalado. Sem ele (por exemplo, em VM Linux), o Git usa merge de texto normal, e por isso a reserva continua obrigatoria.
- **`.meta`:** sempre commitar o `.meta` junto com o arquivo. Nunca apagar `.meta` de arquivo que outro agente criou.
- **Prefira criar a dividir:** em vez de 3 agentes na mesma cena, coloque cada coisa em um prefab separado e deixe so um agente ligar os prefabs na cena.
- **Fim de linha:** o repositorio ja tem arquivos CRLF (principalmente `.meta`). **Nao rode** "normalizar fim de linha" (`git add --renormalize`) num PR comum.
- **As regras de sempre do AGENTS.md continuam valendo:**
  - consultar o GUIA;
  - todo interagivel "[F]" precisa de modelo 3D;
  - zero emoji ou glifo Unicode em texto de UI.

---

## 9. O agente integrador (fila de merge)

Um unico agente (ou pessoa) faz o papel de **integrador**:

1. Pega os PRs **um de cada vez**, do mais antigo para o mais novo.
2. Confere que o CI "Reservas de arquivos" esta verde.
3. Se o PR ficou para tras da `main`, pede ao autor `agent.sh sync` + `finish`, ou atualiza o PR pelo botao "Update branch".
4. Faz o merge (squash ou merge commit) e roda build/testes da `main`.
5. Avisa o autor para rodar `agent.sh done`.
6. Resolve reservas abandonadas com `AGENT_ROLE=integrator agent.sh unlock-force <caminho>`.

Opcional (admin do GitHub): `bash tools/agent/setup-github-protection.sh` protege a `main`. Com isso o GitHub exige PR, exige o check verde, exige branch atualizado e proibe force-push.

---

## 10. Emergencias

| Situacao | O que fazer |
|---|---|
| Reserva de agente que sumiu/travou | Se expirou, `agent.sh steal <caminho>`. Se ainda vale, peca ao integrador o `unlock-force`. |
| Rebase virou bagunca | `git rebase --abort` volta ao estado anterior. Depois `agent.sh sync` de novo, com calma. |
| Commitei na main sem querer (local) | `git branch agent/<eu>/<tarefa>` (salva o commit), depois `git reset --hard origin/main` na main e continue no branch novo. |
| Alguem apagou trabalho na main | Integrador: `git reflog` / historico do PR para achar o commit, e `git revert` do merge ruim. Nada se perde no Git enquanto houver um commit. |
| Sem internet | Os hooks usam a ultima copia conhecida das reservas e avisam. `claim` e `finish` precisam de rede. |
| Erro "agente sem nome" | Voce esta fora do worktree. `cd` para a pasta do `start`, ou `export AGENT_NAME=<nome>`. |
| Preciso mexer em arquivo reservado por outro | Combine com o dono, espere com `claim --wait 60` ou peca ao integrador. Nunca contorne. |

---

## 11. Perguntas frequentes

**E se dois agentes reservarem o mesmo arquivo no mesmo segundo?** So um ganha. O push no branch `agent-locks` e atomico, entao o segundo recebe "rejeitado", tenta de novo, ve a reserva do primeiro e recebe `OCUPADO`. Isso foi testado com dois agentes em paralelo.

**Preciso reservar arquivo novo que so eu criei?** Nao e obrigatorio, porque ninguem mais conhece o arquivo. Mas se for criar numa pasta que outro agente reservou, o commit sera bloqueado.

**Posso reservar muitas coisas "por garantia"?** Nao. Reserve so o que vai editar nesta tarefa. Reserva demais trava o time.

**Dois agentes podem mexer em arquivos diferentes da mesma pasta?** Sim. So nao funciona se um deles reservou a pasta inteira.

**O que o CI faz?** Em todo PR para a `main`:
- confere que o PR nao altera arquivo reservado por outro agente;
- confere que todo arquivo quente alterado esta reservado pelo autor;
- confere que nao sobrou marcador de conflito.

Se alguem burlar os hooks locais, o CI pega.

**E PR de humano (branch fora do padrao `agent/...`)?** O CI ainda bloqueia arquivo reservado por agente. Para arquivo quente, so gera aviso.

---

## 12. PROMPT PARA COLAR EM CADA AGENTE

Copie o bloco abaixo e troque `<NOME>` e `<TAREFA>`:

```text
Voce vai trabalhar no repositorio PlanetExplorer junto com OUTROS agentes ao mesmo tempo.
Siga OBRIGATORIAMENTE o protocolo de docs/MULTI_AGENTES_GIT.md. Resumo:

SEU NOME DE AGENTE: <NOME>        SUA TAREFA: <TAREFA>

1. No clone principal: bash tools/agent/agent.sh doctor  (se falhar: bash tools/agent/agent.sh setup)
2. bash tools/agent/agent.sh start <NOME> <TAREFA>
   e depois cd ../PlanetExplorer-wt/<NOME>-<TAREFA>  (trabalhe SO nessa pasta, nunca na main)
3. Consulte GUIA_DA_BIBLIOTECA.md para achar os arquivos.
4. ANTES de editar qualquer arquivo existente que outro agente possa tocar:
   bash tools/agent/agent.sh claim <arquivo-ou-pasta/>
   - Se responder OCUPADO (exit 2): NAO edite esse arquivo. Faca outra parte ou use --wait 30.
   - Arquivos de tools/agent/hot-files.txt exigem claim (o commit e bloqueado sem ela).
5. Commits pequenos: git commit -m "[<NOME>] descricao"
6. Rode bash tools/agent/agent.sh sync no inicio, a cada hora e antes de entregar.
   Em conflito: junte AS DUAS versoes; nunca apague o trabalho de outro agente.
   Se nao entender o codigo do outro: git rebase --abort e me avise.
7. Entregue com: bash tools/agent/agent.sh finish   (abre Pull Request; NAO libere as reservas)
8. Depois que eu disser que o PR entrou: bash tools/agent/agent.sh done
PROIBIDO: push na main, git push --force em branch alheio, --no-verify, AGENT_SKIP_HOOKS=1,
editar arquivo reservado por outro, desligar ou alterar os hooks.
Continue cumprindo as regras do AGENTS.md (GUIA, visual 3D nos interagiveis [F], zero emoji na UI).
Ao terminar, responda com: branch, link do PR, arquivos alterados e reservas usadas.
```

### Prompt para o agente INTEGRADOR

```text
Voce e o INTEGRADOR do repositorio PlanetExplorer. So voce faz merge na main.
1. Liste os PRs abertos (gh pr list). Processe UM por vez, do mais antigo para o mais novo.
2. So faca merge se o check "Reservas de arquivos" estiver verde e o PR estiver atualizado com a main.
   Se estiver desatualizado: peca ao autor "agent.sh sync + finish" ou use Update branch.
3. Depois de cada merge, rode build/testes da main. Se quebrar, reverta (git revert) e avise o autor.
4. Avise o autor para rodar "agent.sh done".
5. Reservas abandonadas: AGENT_ROLE=integrator bash tools/agent/agent.sh unlock-force <caminho>
6. Nunca use force-push na main.
```

---

## 13. Arquivos do kit

| Arquivo | Funcao |
|---|---|
| `tools/agent/agent.sh` | A ferramenta (todos os comandos) |
| `tools/agent/hooks/pre-commit` | Trava de commit |
| `tools/agent/hooks/pre-push` | Trava de push |
| `tools/agent/hot-files.txt` | Lista de arquivos quentes |
| `tools/agent/setup-github-protection.sh` | (Opcional, admin) protecao da main no GitHub |
| `tools/agent/test/e2e_test.sh` | Teste automatico do kit (41 verificacoes) |
| `.github/workflows/agent-locks-check.yml` | CI que verifica reservas em todo PR |
| `.github/pull_request_template.md` | Checklist do PR |
| `.gitattributes` | Smart Merge do Unity + binarios (sem mexer em fim de linha) |
| `docs/MULTI_AGENTES_GIT.md` | Este documento |
| `AGENTS_MULTIAGENTE_REGRAS.md` | Bloco para colar no fim do `AGENTS.md` |
