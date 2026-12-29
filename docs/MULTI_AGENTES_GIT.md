---
title: Multi-agentes no mesmo repositorio Git - Planet Discover
versao: 3.0 (nome e tarefa automaticos + merge automatico)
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
| 1. Isolamento | Cada agente escolhe um nome unico (e lembra) e cada tarefa vira um branch proprio (`agent/<nome>/<tarefa>`). Ninguem trabalha na `main`. | `agent.sh task` |
| 2. Reserva (lock) | Antes de editar um arquivo compartilhado, o agente reserva o arquivo. Se outro agente ja reservou, recebe `OCUPADO`. As reservas ficam no branch `agent-locks` do GitHub; o push e atomico, entao so um agente ganha. | `agent.sh claim` |
| 3. Travas automaticas | Os hooks `pre-commit` e `pre-push` bloqueiam: commit na `main`, commit de arquivo reservado por outro, arquivo quente sem reserva, push na `main` e force-push em branch alheio. | `tools/agent/hooks/` |
| 4. Integracao AUTOMATICA | Entrada na `main` so por Pull Request. O CI reprova PR que mexe em arquivo reservado por outro. A **fila de merge automatico** junta sozinha, um por vez, todo PR aprovado e sem conflito, libera as reservas e dispara o build. Ninguem precisa olhar. | `.github/workflows/agent-locks-check.yml` + `tools/agent/ci-merge-queue.sh` |

```mermaid
flowchart LR
    A["task: nome + branch automaticos"] --> B["sync: atualiza com a main"]
    B --> C{"claim do arquivo"}
    C -- "OK" --> D["edita + commit pequeno"]
    C -- "OCUPADO (rc 2)" --> E["outra tarefa ou --wait"]
    E --> C
    D --> F["sync de novo"]
    F -- "conflito (rc 3)" --> G["junta AS DUAS versoes"]
    G --> F
    F -- "ok" --> H["land: push + Pull Request"]
    H --> I["CI verifica reservas"]
    I -- "verde e sem conflito" --> J["merge AUTOMATICO na main + reservas liberadas + build"]
    I -- "reprovado ou conflito" --> D
    J --> K["land termina sozinho: volta para a main limpa"]
```

---

## 2. Regras de ouro (decore)

1. **Nunca trabalhe na `main`.** Toda tarefa comeca com `agent.sh task "descricao"`.
2. **Reserve antes de editar** arquivo que outro agente possa tocar. Arquivo quente: reserva obrigatoria.
3. **`OCUPADO` significa NAO EDITE.** Escolha outra tarefa ou espere.
4. **`sync` com frequencia:** no inicio, a cada ~1 hora e antes de entregar.
5. **Em conflito, junte as duas versoes.** Proibido apagar o codigo do outro agente.
6. **Entrega so por Pull Request:** `agent.sh land` (abre o PR, espera o merge automatico e limpa tudo).
7. **Proibido:**
   - `git push --force` em branch que nao e seu;
   - push direto na `main`;
   - `AGENT_SKIP_HOOKS=1`;
   - `git commit --no-verify`.
8. **Nao largue tarefa no meio.** O `land` libera as reservas sozinho apos o merge; se a tarefa for cancelada, rode `agent.sh abandon`.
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
**Jeito recomendado (cada agente na sua VM, ex.: cada conversa do Antigravity):**
```bash
bash tools/agent/agent.sh task "Corrigir camera do Khar Dun"
# [agent] OK AGENTE: vega | TAREFA: corrigir-camera-do-khar-dun | BRANCH: agent/vega/corrigir-camera-do-khar-dun
```
- **Nome do agente automatico:** na primeira vez o agente ganha um nome livre (ex.: `vega`, `orion`), registrado no GitHub (`agents/<nome>.agent` no branch `agent-locks`, push atomico: dois agentes nunca ficam com o mesmo nome) e salvo em `~/.planet-agent-name`. Nas proximas tarefas ele reutiliza o mesmo nome. `agent.sh name` mostra o nome.
- **Nome da tarefa automatico:** vem da descricao (sem acento, minusculas, ate ~40 letras). Se ja existir um branch com esse nome, vira `-2`, `-3`... nada e sobrescrito.
- Se a tarefa anterior ja entrou na `main`, o `task` limpa sozinho. Se ainda nao entrou, sai com **4** (entregue com `land` primeiro). Tarefa cancelada: `agent.sh abandon`.

**Manual, escolhendo nomes (cada agente na sua VM) - `start --here`:**
```bash
bash tools/agent/agent.sh start agente-ui inventario-filtros --here
```
O proprio clone passa para o branch `agent/agente-ui/inventario-filtros` (criado a partir da `main` atual). Nao duplica o checkout de ~13 GB.

**Varios agentes na MESMA maquina - sem `--here`:**
```bash
bash tools/agent/agent.sh start agente-ui inventario-filtros
cd ../PlanetExplorer-wt/agente-ui-inventario-filtros
```
Cria uma pasta so sua (worktree). **Trabalhe somente nessa pasta.**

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

### 4.5 Entregar (tudo automatico)
```bash
bash tools/agent/agent.sh land
```
O `land` faz tudo sozinho:
1. `sync` + `check` + push + abre o Pull Request;
2. espera o CI e a **fila de merge automatico** juntarem o PR na `main` (sem humano);
3. apos o merge: libera as reservas, apaga o branch e volta para a `main` atualizada.

Se algo impedir o merge, o `land` para e diz o que fazer:

| Saida | Significado | O agente faz |
|---|---|---|
| 0 | Entrou na `main` e foi limpo | Pode comecar a proxima (`task "..."`) |
| 1 | CI reprovou (reserva alheia, arquivo quente sem claim, marcador de conflito) | Corrige, commita e roda `land` de novo |
| 3 | Conflito com a `main` | `sync`, junta as duas versoes, commita e roda `land` de novo |
| 5 | Demorou mais que 60 min | Roda `land` de novo depois (ou `land --timeout 120`) |
| 6 | PR precisa de merge manual (ex.: mexeu em `.github/workflows/`) | Avisa o dono do repo e segue: o proximo `task` deixa esse PR aberto esperando |

Comandos manuais (se nao tiver `gh`): `finish` (push + PR) e, depois do merge, `done`.

---

## 5. Referencia de comandos

| Comando | O que faz | Codigo de saida |
|---|---|---|
| `setup` | Instala hooks, cria `agent-locks`, configura o git | 0 / 1 |
| `doctor` | Diagnostico (hooks, reservas, branch atual, gh) | 0 ok / 1 problema |
| `name [--new \| <nome>]` | Mostra o nome permanente do agente (cria um nome unico na 1a vez) | 0 / **2 nome de outro** |
| `task "<descricao>"` | **Recomendado.** Nome do agente + nome da tarefa automaticos; branch no proprio clone | 0 / 1 / **4 tarefa ativa** |
| `abandon` | Desiste da tarefa: fecha o PR, libera reservas, volta para a `main` (branch local mantido) | 0 / 1 |
| `start <agente> <tarefa> [--here]` | Branch `agent/<agente>/<tarefa>`. Padrao: worktree em `../PlanetExplorer-wt/`. `--here`: usa o proprio clone | 0 / 1 |
| `claim <caminho>... [--ttl H] [--wait M]` | Reserva arquivos/pastas | 0 ok / **2 ocupado** |
| `release <caminho>... \| --all` | Libera reservas suas | 0 / 1 |
| `renew [--ttl H]` | Renova o prazo de todas as suas reservas | 0 / 1 |
| `status [--mine]` | Lista reservas (todas ou so as suas) | 0 |
| `who <caminho>` | Quem reservou; avisa se o arquivo e quente | 0 |
| `hot` | Mostra a lista de arquivos quentes | 0 |
| `sync` | Rebase na `main` atual | 0 / **3 conflito** |
| `check [--staged\|--branch]` | Confere se voce tocou em algo reservado por outro | 0 / 1 |
| `land [--timeout MIN]` | **Recomendado.** finish + espera o merge automatico + done | 0 / 1 / 3 / 5 / 6 |
| `finish [--no-pr]` | sync + check + push + PR | 0 / 1 / 3 |
| `done` | Apos merge: libera reservas e remove o worktree (no `--here` volta para a `main`) | 0 / 1 |
| `steal <caminho>` | Toma reserva **expirada** de outro agente | 0 / 1 |
| `unlock-force <caminho>` | So o integrador (`AGENT_ROLE=integrator`): remove qualquer reserva | 0 / 1 |

Variaveis de ambiente:

| Variavel | Uso |
|---|---|
| `AGENT_NAME` | Forca o nome do agente (senao: `.agent-id` da tarefa ou o nome permanente) |
| `AGENT_NAME_FILE` | Onde fica o nome permanente (padrao `~/.planet-agent-name`) |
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
7. Compile e rode os testes. So depois disso, `agent.sh land`.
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

## 9. Merge automatico (ninguem precisa olhar)

O workflow `.github/workflows/agent-locks-check.yml` tem dois trabalhos:

1. **Reservas de arquivos** (em todo PR): reprova PR com arquivo reservado por outro agente, arquivo quente sem reserva ou marcador de conflito.
2. **Fila de merge automatico** (logo apos o check verde e tambem a cada 10 minutos): pega os PRs abertos de branches `agent/...`, do mais antigo para o mais novo, e para cada um:
   - pula se for rascunho (draft) ou tiver a etiqueta `hold`;
   - pula se algum check reprovou ou ainda esta rodando;
   - se conflita com a `main`: comenta no PR pedindo `agent.sh sync` (o `land` do agente ve e resolve);
   - senao: **merge squash**, apaga o branch, libera as reservas daquele branch e dispara o build Windows (se mexeu em `Game/`) / Portal (se mexeu em `Portal/`).

O que continua manual (raro):
- PR que altera `.github/workflows/`: o GitHub nao deixa o robo juntar. O PR ganha a etiqueta `precisa-merge-manual` e um comentario; o dono do repo clica em Merge.
- Segurar um PR especifico: coloque a etiqueta `hold` (ou deixe como draft).
- Desligar o merge automatico inteiro: no GitHub, Settings > Secrets and variables > Actions > Variables, crie `AGENT_AUTO_MERGE` = `false`.
- Reserva abandonada por agente que travou: `AGENT_ROLE=integrator bash tools/agent/agent.sh unlock-force <caminho>`.

> [!WARNING]
> O merge automatico confia nas travas de reserva e no conflito do Git, mas **nao compila o Unity antes** (o build Windows roda depois do merge, na `main`). Se o build da `main` quebrar, reverta o commit do PR (`git revert`) e avise o agente.

Opcional (admin): `bash tools/agent/setup-github-protection.sh` protege a `main` no GitHub.

---

## 10. Emergencias

| Situacao | O que fazer |
|---|---|
| Reserva de agente que sumiu/travou | Se expirou, `agent.sh steal <caminho>`. Se ainda vale, o dono do repo roda `unlock-force`. |
| Rebase virou bagunca | `git rebase --abort` volta ao estado anterior. Depois `agent.sh sync` de novo, com calma. |
| Commitei na main sem querer (local) | `git branch agent/<eu>/<tarefa>` (salva o commit), depois `git reset --hard origin/main` na main e continue no branch novo. |
| Alguem apagou trabalho na main | Integrador: `git reflog` / historico do PR para achar o commit, e `git revert` do merge ruim. Nada se perde no Git enquanto houver um commit. |
| Sem internet | Os hooks usam a ultima copia conhecida das reservas e avisam. `claim`, `finish` e `land` precisam de rede. |
| Erro "agente sem nome" | Voce esta fora do worktree. `cd` para a pasta do `start`, ou `export AGENT_NAME=<nome>`. |
| Preciso mexer em arquivo reservado por outro | Combine com o dono, espere com `claim --wait 60` ou peca ao integrador. Nunca contorne. |

---

## 11. Perguntas frequentes

**Dois agentes podem ganhar o mesmo nome?** Nao. O nome e registrado no branch `agent-locks` com push atomico; se dois tentarem o mesmo nome ao mesmo tempo, o segundo pega outro. Se varios agentes dividem a MESMA maquina, cada um deve usar `export AGENT_NAME_FILE=~/.nome-<algo>` diferente (ou `start` sem `--here`).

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

Cole o bloco abaixo **uma vez** no inicio da conversa de cada agente. Nao precisa preencher nada: o agente escolhe o proprio nome (e lembra) e gera o nome de cada tarefa sozinho. Depois e so mandar as tarefas, uma por mensagem ou varias juntas.

```text
Voce e um agente que trabalha no repositorio PlanetExplorer JUNTO com outros agentes ao mesmo tempo.
Eu vou te mandar tarefas (uma ou varias). Para CADA tarefa siga este protocolo.
Guia completo: docs/MULTI_AGENTES_GIT.md. Seu nome e o nome da tarefa sao AUTOMATICOS: nao me pergunte.

PREPARO (so na 1a vez nesta conversa)
  cd na pasta do clone do PlanetExplorer
  git checkout main && git pull
  bash tools/agent/agent.sh setup
  bash tools/agent/agent.sh name
  -> o nome impresso e o SEU NOME. Ele fica salvo na maquina e registrado no GitHub
     (nenhum outro agente pode usar). Nunca invente outro. Esqueceu? rode "agent.sh name" de novo.

PARA CADA TAREFA QUE EU MANDAR
  1. bash tools/agent/agent.sh task "<resumo da tarefa em ate 8 palavras>"
     -> cria o branch agent/<seu-nome>/<nome-da-tarefa> a partir da main atual.
     -> comece a resposta com:  Agente <seu-nome> | tarefa <nome-da-tarefa>
     -> saida 4 = voce ainda tem tarefa nao entregue: entregue ela (passo 6) e repita o passo 1.
  2. Consulte GUIA_DA_BIBLIOTECA.md para achar os arquivos.
  3. ANTES de editar arquivo que ja existe: bash tools/agent/agent.sh claim <arquivo-ou-pasta/>
     -> OCUPADO (saida 2) = outro agente esta nele. NAO edite. Faca outra parte ou use --wait 30.
     -> arquivos de tools/agent/hot-files.txt exigem claim (o commit e bloqueado sem ela).
  4. Commits pequenos: git commit -m "[<seu-nome>] o que mudou"
  5. bash tools/agent/agent.sh sync de vez em quando e antes de entregar.
     Conflito: junte AS DUAS versoes; nunca apague o trabalho de outro agente.
  6. Entregue: bash tools/agent/agent.sh land
     (abre o PR, espera o MERGE AUTOMATICO e limpa tudo; leva alguns minutos, aguarde)
     - 0 = entregue
     - 1 = CI reprovou: corrija, commit, land de novo
     - 3 = conflito: sync, junte as duas versoes, commit, land de novo
     - 5 = demorou: land de novo
     - 6 = precisa merge manual: me avise e siga para a proxima tarefa
  7. Responda:  Agente <seu-nome> | tarefa <nome-da-tarefa> | ENTREGUE
     + link do PR + arquivos alterados + resumo do que mudou.

VARIAS TAREFAS NA MESMA MENSAGEM: uma por vez, na ordem, cada uma com seu proprio task e land.
TAREFA QUE EU CANCELAR: bash tools/agent/agent.sh abandon
AJUDANTES (/swarm): todos trabalham no SEU branch, cada ajudante com arquivos exclusivos;
so voce (agente principal) roda task, claim e land.

PROIBIDO: trabalhar ou dar push na main, git push --force, --no-verify, AGENT_SKIP_HOOKS=1,
editar arquivo reservado por outro agente, mexer em tools/agent/ ou nos hooks.
Continue cumprindo o AGENTS.md (GUIA, visual 3D nos interagiveis [F], zero emoji na UI).
```

### Integrador

Nao precisa mais: a fila de merge automatico faz esse papel. So intervenha quando um PR ganhar a etiqueta `precisa-merge-manual` (o GitHub tambem manda e-mail/notificacao).

---

## 13. Arquivos do kit

| Arquivo | Funcao |
|---|---|
| `tools/agent/agent.sh` | A ferramenta (todos os comandos) |
| `tools/agent/hooks/pre-commit` | Trava de commit |
| `tools/agent/hooks/pre-push` | Trava de push |
| `tools/agent/hot-files.txt` | Lista de arquivos quentes |
| `tools/agent/ci-merge-queue.sh` | Fila de merge automatico (roda no GitHub Actions) |
| `tools/agent/setup-github-protection.sh` | (Opcional, admin) protecao da main no GitHub |
| `tools/agent/test/e2e_test.sh` | Teste automatico do kit |
| `.github/workflows/agent-locks-check.yml` | CI que verifica reservas em todo PR + merge automatico |
| `.github/pull_request_template.md` | Checklist do PR |
| `.gitattributes` | Smart Merge do Unity + binarios (sem mexer em fim de linha) |
| `docs/MULTI_AGENTES_GIT.md` | Este documento |
| `AGENTS_MULTIAGENTE_REGRAS.md` | Bloco para colar no fim do `AGENTS.md` |
> Teste ao vivo v3 (29/12/2026): agente escolheu o proprio nome, gerou o nome da tarefa e entregou com `land`.
