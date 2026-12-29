#!/usr/bin/env bash
# =============================================================================
# ci-merge-queue.sh - Fila de merge AUTOMATICO dos PRs dos agentes (GitHub Actions)
#
# Varre os PRs abertos para a main cujo branch e agent/<agente>/<tarefa> e, do
# mais antigo para o mais novo, faz o merge (squash) de cada um que:
#   - nao e rascunho (draft) e nao tem a etiqueta "hold";
#   - passou no check "Reservas de arquivos" e nao tem nenhum check reprovado;
#   - nao conflita com a main.
# Depois do merge: apaga o branch remoto, libera as reservas daquele branch e
# dispara o build (Windows/Portal) se o PR mexeu em Game/ ou Portal/.
# PR em conflito recebe um comentario pedindo "agent.sh sync" ao agente.
# Se o GitHub recusar o merge (ex.: PR altera .github/workflows), o PR recebe a
# etiqueta "precisa-merge-manual" e um comentario.
#
# Variaveis: GH_TOKEN, GITHUB_REPOSITORY (do Actions). Desligar tudo: variavel do
# repositorio AGENT_AUTO_MERGE=false (Settings > Secrets and variables > Variables).
# =============================================================================
set -u
REPO="${GITHUB_REPOSITORY:?rode dentro do GitHub Actions}"
BASE="${AGENT_MAIN_BRANCH:-main}"
CHECK_NAME="${AGENT_LOCK_CHECK_NAME:-Reservas de arquivos}"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

if [ "${AGENT_AUTO_MERGE:-true}" = "false" ]; then
  echo "Merge automatico DESLIGADO (AGENT_AUTO_MERGE=false)."; exit 0
fi

git config --global user.name  "agent-merge-bot"
git config --global user.email "agent-merge-bot@users.noreply.github.com"

# Clone minusculo so do branch de reservas (o checkout do job e esparso e nao serve
# para mexer nas reservas). Criado sob demanda no primeiro merge.
LOCKREPO=""
release_locks() {
  if [ -z "$LOCKREPO" ]; then
    LOCKREPO="$(mktemp -d)/locks"
    git clone -q --filter=blob:none --no-checkout --single-branch --branch agent-locks \
      "https://x-access-token:${GH_TOKEN}@github.com/${REPO}.git" "$LOCKREPO" || { LOCKREPO=""; return 1; }
  fi
  ( cd "$LOCKREPO" && bash "$HERE/agent.sh" ci-release "$1" )
}

ensure_label() { gh label create "$1" --repo "$REPO" --color "$2" --description "$3" --force >/dev/null 2>&1 || true; }
ensure_label "precisa-merge-manual" "B60205" "Merge automatico falhou; o dono do repo precisa juntar"
ensure_label "hold" "FBCA04" "Nao fazer merge automatico deste PR"

# comenta so 1x por commit (marcador escondido no texto)
comment_once() {
  local n="$1" marker="$2" body="$3"
  if gh pr view "$n" --repo "$REPO" --json comments -q '.comments[].body' 2>/dev/null | grep -qF "$marker"; then return 0; fi
  gh pr comment "$n" --repo "$REPO" --body "$body
$marker" >/dev/null || true
}

build_game=0; build_portal=0; merged=0
mapfile -t PRS < <(gh pr list --repo "$REPO" --base "$BASE" --state open --limit 100 \
  --json number,headRefName,isDraft,labels,createdAt,isCrossRepository \
  --jq 'sort_by(.createdAt) | .[]
        | select(.headRefName | startswith("agent/"))
        | select(.isDraft | not)
        | select(.isCrossRepository | not)
        | select(([.labels[].name] | index("hold")) | not)
        | "\(.number) \(.headRefName)"')

echo "PRs de agentes na fila: ${#PRS[@]}"
for item in "${PRS[@]}"; do
  n="${item%% *}"; br="${item#* }"
  echo "---- PR #$n ($br)"
  info="$(gh pr view "$n" --repo "$REPO" --json mergeable,statusCheckRollup,headRefOid,title,labels)" || continue
  if jq -e '[.labels[].name] | index("precisa-merge-manual")' >/dev/null <<<"$info"; then echo "aguardando merge manual"; continue; fi
  lock="$(jq -r --arg c "$CHECK_NAME" '[.statusCheckRollup[] | select(.name==$c)] | last | (.conclusion // .status // "NONE")' <<<"$info")"
  failing="$(jq '[.statusCheckRollup[] | select(.conclusion=="FAILURE" or .conclusion=="TIMED_OUT" or .conclusion=="ACTION_REQUIRED")] | length' <<<"$info")"
  sha="$(jq -r .headRefOid <<<"$info")"
  title="$(jq -r .title <<<"$info")"
  if [ "$lock" != "SUCCESS" ]; then echo "check '$CHECK_NAME' = $lock (aguardando)"; continue; fi
  if [ "$failing" != "0" ]; then echo "ha check reprovado; nao faz merge"; continue; fi

  mergeable="$(jq -r .mergeable <<<"$info")"
  if [ "$mergeable" = "UNKNOWN" ]; then sleep 5; mergeable="$(gh pr view "$n" --repo "$REPO" --json mergeable -q .mergeable)"; fi
  if [ "$mergeable" = "CONFLICTING" ]; then
    echo "conflito com a main"
    comment_once "$n" "<!-- agent-merge-queue:conflict:$sha -->" \
"**Conflito com a main.** O merge automatico nao pode juntar este PR.
Agente: rode \`tools/agent/agent.sh sync\`, resolva juntando AS DUAS versoes (nunca apague o trabalho do outro agente) e depois \`tools/agent/agent.sh land\`."
    continue
  fi
  if [ "$mergeable" != "MERGEABLE" ]; then echo "mergeable=$mergeable (tenta na proxima rodada)"; continue; fi

  files="$(gh pr view "$n" --repo "$REPO" --json files -q '.files[].path' 2>/dev/null || true)"
  if out="$(gh api -X PUT "repos/$REPO/pulls/$n/merge" -f merge_method=squash -f sha="$sha" \
            -f commit_title="$title (#$n)" 2>&1)"; then
    echo "MERGE OK"
    merged=$((merged+1))
    gh api -X DELETE "repos/$REPO/git/refs/heads/$br" >/dev/null 2>&1 || true
    release_locks "$br" || echo "::warning::nao consegui liberar as reservas de $br"
    grep -qE '^(Game/|Portal/scripts/)' <<<"$files" && build_game=1
    grep -qE '^Portal/' <<<"$files" && build_portal=1
  else
    echo "::warning::merge do PR #$n recusado: $out"
    gh pr edit "$n" --repo "$REPO" --add-label "precisa-merge-manual" >/dev/null 2>&1 || true
    comment_once "$n" "<!-- agent-merge-queue:failed:$sha -->" \
"**Merge automatico recusado pelo GitHub.** O dono do repositorio precisa fazer o merge deste PR manualmente.
Motivo mais comum: o PR altera arquivos em \`.github/workflows/\` (o robo do Actions nao tem permissao para isso).
Resposta do GitHub: \`$(printf '%s' "$out" | tr '\n' ' ' | cut -c1-300)\`"
  fi
done

# O merge feito pelo robo nao dispara workflows de "push"; dispara os builds aqui.
if [ $build_game -eq 1 ]; then gh workflow run build-windows.yml --repo "$REPO" --ref "$BASE" && echo "build Windows disparado"; fi
if [ $build_portal -eq 1 ]; then gh workflow run build-portal.yml --repo "$REPO" --ref "$BASE" && echo "build Portal disparado"; fi
echo "Merges feitos nesta rodada: $merged"
