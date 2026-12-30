#!/usr/bin/env bash
# =============================================================================
# agent.sh - Coordenacao de varios agentes no mesmo repositorio Git
# Planet Discover / PlanetExplorer
#
# Ideia central:
#   1. Cada agente trabalha em um BRANCH + WORKTREE proprios (nunca na main).
#   2. Antes de editar arquivo compartilhado, o agente RESERVA (claim) o arquivo.
#      As reservas ficam num branch separado "agent-locks" no GitHub.
#      O push do GitHub e atomico: se dois agentes reservarem ao mesmo tempo,
#      so um consegue; o outro recebe "ocupado".
#   3. Hooks (pre-commit / pre-push) e o CI bloqueiam commit/push de arquivo
#      reservado por outro agente, push direto na main e force-push perigoso.
#   4. A integracao na main e feita por Pull Request (agente integrador).
#
# Uso rapido (rode "agent.sh help" para tudo):
#   tools/agent/agent.sh setup                      # 1x por clone
#   tools/agent/agent.sh task "descricao"           # nome + tarefa automaticos
#   tools/agent/agent.sh start <agente> <tarefa>    # cria branch + worktree
#   tools/agent/agent.sh claim <arquivo|pasta/>...  # reserva
#   tools/agent/agent.sh sync                       # rebase na main atual
#   tools/agent/agent.sh finish                     # push + PR
#   tools/agent/agent.sh done                       # apos merge: libera tudo
#
# Requisitos: bash, git >= 2.30. Opcional: gh (GitHub CLI) para abrir PR.
# Funciona em Linux, macOS e Git Bash (Windows).
# =============================================================================
set -u

LOCK_BRANCH="${AGENT_LOCK_BRANCH:-agent-locks}"
MAIN_BRANCH="${AGENT_MAIN_BRANCH:-main}"
REMOTE="${AGENT_REMOTE:-origin}"
DEFAULT_TTL_HOURS="${AGENT_LOCK_TTL_HOURS:-8}"
BRANCH_PREFIX="agent"
ID_FILE=".agent-id"
ZERO_SHA="0000000000000000000000000000000000000000"

# ---------------------------------------------------------------- utilidades --
c_red=$'\033[31m'; c_grn=$'\033[32m'; c_ylw=$'\033[33m'; c_cya=$'\033[36m'; c_off=$'\033[0m'
[ -t 2 ] || { c_red=""; c_grn=""; c_ylw=""; c_cya=""; c_off=""; }
info() { printf '%s[agent]%s %s\n' "$c_cya" "$c_off" "$*"; }
ok()   { printf '%s[agent] OK%s %s\n' "$c_grn" "$c_off" "$*"; }
warn() { printf '%s[agent] AVISO%s %s\n' "$c_ylw" "$c_off" "$*" >&2; }
die()  { printf '%s[agent] ERRO%s %s\n' "$c_red" "$c_off" "$*" >&2; exit 1; }

now_epoch() { date -u +%s; }
now_iso()   { date -u +%Y-%m-%dT%H:%M:%SZ; }
is_int()    { case "$1" in ''|*[!0-9]*) return 1 ;; *) return 0 ;; esac; }

repo_root()  { git rev-parse --show-toplevel 2>/dev/null || die "rode dentro do repositorio"; }
common_dir() { local d; d="$(git rev-parse --git-common-dir)"; (cd "$d" && pwd); }
main_worktree() { git worktree list --porcelain | sed -n '1s/^worktree //p'; }

# Git "limpo": dentro de hooks o Git exporta GIT_INDEX_FILE/GIT_DIR. Qualquer
# comando que mexa no worktree de reservas precisa rodar SEM essas variaveis,
# senao estragaria o index do commit em andamento.
cgit() { ( unset GIT_DIR GIT_WORK_TREE GIT_INDEX_FILE GIT_PREFIX GIT_COMMON_DIR GIT_OBJECT_DIRECTORY; git -c core.hooksPath=/dev/null "$@" ); }

# Nome seguro para agente/tarefa (minusculas, numeros, - e _)
sanitize() { printf '%s' "$1" | tr '[:upper:]' '[:lower:]' | tr -c 'a-z0-9_-' '-' | sed 's/--*/-/g; s/^-//; s/-$//'; }

# Hash estavel do caminho -> nome do arquivo de reserva
path_hash() {
  if command -v sha1sum >/dev/null 2>&1; then printf '%s' "$1" | sha1sum | cut -c1-16
  else printf '%s' "$1" | shasum | cut -c1-16; fi
}

# Normaliza caminho relativo a raiz do repo; pastas terminam com "/"
norm_path() {
  local p="$1" root rel pre
  root="$(repo_root)"
  p="${p#./}"
  if [ -d "$p" ] && [[ "$p" != */ ]]; then p="$p/"; fi
  case "$p" in
    "$root"/*) rel="${p#"$root"/}" ;;
    /*) die "caminho fora do repositorio: $p" ;;
    *)  pre="$(git rev-parse --show-prefix)"; rel="${pre}${p}" ;;
  esac
  printf '%s' "$rel"
}

# Nome permanente do agente nesta maquina/VM (criado por "agent.sh name" ou "agent.sh task")
NAME_FILE="${AGENT_NAME_FILE:-$HOME/.planet-agent-name}"
AGENT_NAME_POOL="orion vega lyra nova atlas draco hydra pulsar quasar sirius rigel altair deneb polaris castor pollux antares spica capella electra titan juno kepler hubble sagan halley cetus perseus phoenix aquila cygnus carina mira zenith nebula cosmo aurora helix photon andromeda"
saved_name()  { [ -f "$NAME_FILE" ] && sed -n 's/^agent=//p' "$NAME_FILE" | head -1; }
saved_token() { [ -f "$NAME_FILE" ] && sed -n 's/^token=//p' "$NAME_FILE" | head -1; }
rand_hex() { od -An -N"$1" -tx1 /dev/urandom | tr -d ' \n'; }

# Quem sou eu? AGENT_NAME > .agent-id na raiz do worktree > nome permanente da VM
agent_name() {
  if [ -n "${AGENT_NAME:-}" ]; then sanitize "$AGENT_NAME"; return; fi
  local f; f="$(repo_root)/$ID_FILE"
  if [ -f "$f" ]; then sed -n 's/^agent=//p' "$f" | head -1; return; fi
  saved_name || true
}
agent_task() {
  local f; f="$(repo_root)/$ID_FILE"
  if [ -f "$f" ]; then sed -n 's/^task=//p' "$f" | head -1; fi
}
agent_desc() {
  local f; f="$(repo_root)/$ID_FILE"
  if [ -f "$f" ]; then sed -n 's/^desc=//p' "$f" | head -1; fi
}

# "Corrigir câmera do Khar Dun" -> "corrigir-camera-do-khar-dun" (max ~40 letras)
slugify() {
  local s
  s="$(printf '%s' "$1" | iconv -f utf-8 -t ascii//TRANSLIT 2>/dev/null || printf '%s' "$1")"
  s="$(sanitize "$s" | tr '_' '-' | sed 's/--*/-/g; s/^-//; s/-$//')"
  if [ ${#s} -gt 40 ]; then s="${s:0:41}"; s="${s%-*}"; fi
  s="${s%-}"
  [ -n "$s" ] || s="tarefa-$(date -u +%m%d%H%M)"
  printf '%s' "$s"
}
require_agent() {
  local a; a="$(agent_name)"
  [ -n "$a" ] || die "agente sem nome. Use 'agent.sh start <agente> <tarefa>' ou exporte AGENT_NAME=<nome>."
  printf '%s' "$a"
}
current_branch() { git symbolic-ref --short -q HEAD || echo "(detached)"; }

# ------------------------------------------------- mutex local (multi-worktree)
MUTEX_DIR=""
mutex_acquire() {
  MUTEX_DIR="$(common_dir)/agent-locks.mutex"
  local i=0
  while ! mkdir "$MUTEX_DIR" 2>/dev/null; do
    i=$((i+1))
    # mutex orfao (> ~60s) e removido
    if [ $i -gt 60 ]; then rm -rf "$MUTEX_DIR"; i=0; fi
    sleep 1
  done
  trap 'rm -rf "$MUTEX_DIR"' EXIT INT TERM
}
mutex_release() { if [ -n "$MUTEX_DIR" ]; then rm -rf "$MUTEX_DIR"; MUTEX_DIR=""; fi; trap - EXIT INT TERM; }

# ---------------------------------------------------- branch de reservas (locks)
LW=""   # worktree do branch de reservas
LOCK_REF="refs/remotes/$REMOTE/$LOCK_BRANCH"
lgit() { cgit -C "$LW" -c user.name="agent-locks-bot" -c user.email="agent-locks@local" "$@"; }
fetch_locks() { cgit fetch -q "$REMOTE" "+refs/heads/$LOCK_BRANCH:$LOCK_REF" 2>/dev/null; }
fetch_main()  { cgit fetch -q "$REMOTE" "+refs/heads/$MAIN_BRANCH:refs/remotes/$REMOTE/$MAIN_BRANCH"; }

locks_init() {
  LW="$(common_dir)/agent-locks-wt"
  if ! git rev-parse -q --verify "$LOCK_REF" >/dev/null; then fetch_locks || true; fi
  if ! git rev-parse -q --verify "$LOCK_REF" >/dev/null; then
    info "criando branch de reservas '$LOCK_BRANCH' no remoto..."
    local empty_tree c
    empty_tree="$(git hash-object -t tree /dev/null)"
    c="$(printf 'init agent-locks\n' | cgit -c user.name=agent-locks-bot -c user.email=agent-locks@local commit-tree "$empty_tree")"
    cgit push -q "$REMOTE" "$c:refs/heads/$LOCK_BRANCH" 2>/dev/null || true
    fetch_locks || die "nao consegui criar/buscar o branch $LOCK_BRANCH no remoto $REMOTE"
  fi
  if [ ! -e "$LW/.git" ]; then
    local root; root="$(main_worktree)"
    cgit -C "$root" worktree prune 2>/dev/null || true
    cgit -C "$root" worktree add -q --detach "$LW" "$LOCK_REF" >/dev/null 2>&1 \
      || die "nao consegui criar worktree de reservas em $LW"
  fi
}
# LOCKS_SOFT=1 (hooks): sem rede, usa a ultima copia conhecida em vez de falhar
locks_refresh() {
  if ! fetch_locks; then
    [ "${LOCKS_SOFT:-0}" = "1" ] || die "sem acesso ao remoto ($REMOTE/$LOCK_BRANCH)"
    warn "sem rede: usando a ultima copia conhecida das reservas"
  fi
  lgit reset -q --hard "$LOCK_REF"
  lgit clean -qfd
  mkdir -p "$LW/locks"
}
# Retorna 0 se o push entrou; 1 se outro agente empurrou antes (tente de novo)
locks_push() {
  lgit add -A
  if lgit diff --cached --quiet; then return 0; fi
  lgit commit -q -m "$1"
  lgit push -q "$REMOTE" "HEAD:refs/heads/$LOCK_BRANCH" 2>/dev/null || return 1
  fetch_locks || true
  return 0
}

# Le campo de um arquivo de reserva
lf() { sed -n "s/^$2=//p" "$1" | head -1; }

# Lista todas as reservas: path|agent|task|branch|since|expires|arquivo (bash puro, zero subshells)
locks_list_raw() {
  local f line k v lp la lt lb ls le hp ha ht hb hs he
  for f in "$LW"/locks/*.lock; do
    [ -f "$f" ] || continue
    lp=""; la=""; lt=""; lb=""; ls=""; le=""
    hp=0; ha=0; ht=0; hb=0; hs=0; he=0
    while IFS= read -r line || [ -n "$line" ]; do
      line="${line%$'\r'}"
      case "$line" in
        path=*)    [ "$hp" -eq 0 ] && { lp="${line#path=}"; hp=1; } ;;
        agent=*)   [ "$ha" -eq 0 ] && { la="${line#agent=}"; ha=1; } ;;
        task=*)    [ "$ht" -eq 0 ] && { lt="${line#task=}"; ht=1; } ;;
        branch=*)  [ "$hb" -eq 0 ] && { lb="${line#branch=}"; hb=1; } ;;
        since=*)   [ "$hs" -eq 0 ] && { ls="${line#since=}"; hs=1; } ;;
        expires=*) [ "$he" -eq 0 ] && { le="${line#expires=}"; he=1; } ;;
      esac
    done < "$f"
    printf '%s|%s|%s|%s|%s|%s|%s\n' "$lp" "$la" "$lt" "$lb" "$ls" "$le" "$f"
  done
}

is_expired() { is_int "${1:-}" && [ "$1" -lt "$(now_epoch)" ]; }

# Duas reservas se sobrepoem? (arquivo==arquivo, ou pasta contem o outro)
overlaps() {
  local a="$1" b="$2"
  [ "$a" = "$b" ] && return 0
  [[ "$a" == */ && "$b" == "$a"* ]] && return 0
  [[ "$b" == */ && "$a" == "$b"* ]] && return 0
  return 1
}

# Procura reserva VALIDA de OUTRO agente que cubra o caminho. Imprime a linha.
find_foreign_lock() {
  local p="$1" me="$2" line lp la lexp
  while IFS= read -r line; do
    IFS='|' read -r lp la _ _ _ lexp _ <<<"$line"
    [ "$la" = "$me" ] && continue
    is_expired "$lexp" && continue   # expirada nao bloqueia
    if overlaps "$p" "$lp"; then printf '%s\n' "$line"; return 0; fi
  done < <(locks_list_raw)
  return 1
}
find_my_lock() {
  local p="$1" me="$2" line lp la
  while IFS= read -r line; do
    IFS='|' read -r lp la _ <<<"$line"
    [ "$la" = "$me" ] || continue
    if [ "$p" = "$lp" ] || { [[ "$lp" == */ ]] && [[ "$p" == "$lp"* ]]; }; then return 0; fi
  done < <(locks_list_raw)
  return 1
}

fmt_lock() {
  local lp la lt ls lexp now left d
  IFS="|" read -r lp la lt _ ls lexp _ <<<"$1"
  now="$(now_epoch)"
  if ! is_int "$lexp"; then left="sem prazo"
  elif [ "$lexp" -lt "$now" ]; then left="EXPIRADA"
  else d=$((lexp - now)); left="$((d / 3600))h$(((d % 3600) / 60))m"; fi
  printf '  %-58s %-12s %-20s desde %s (resta %s)\n' "$lp" "$la" "$lt" "$ls" "$left"
}

# ---------------------------------------------------------- arquivos quentes --
HOT_FILE_LIST() {
  local f; f="$(repo_root)/tools/agent/hot-files.txt"
  if [ -f "$f" ]; then sed -e 's/\r$//' -e '/^[[:space:]]*#/d' -e '/^[[:space:]]*$/d' "$f"; fi
}
is_hot() {
  local p="$1" pat
  while IFS= read -r pat; do
    # shellcheck disable=SC2053
    [[ "$p" == $pat ]] && return 0
  done < <(HOT_FILE_LIST)
  return 1
}

# ================================================================ COMANDOS ====
cmd_help() {
  cat <<'EOF'
agent.sh - coordenacao multi-agente (branches + reservas + hooks)

CONFIGURACAO (1x por clone)
  setup                         Instala hooks, cria branch de reservas, ajusta git.
  doctor                        Diagnostico da configuracao.

TRABALHO DIARIO (fluxo recomendado: task -> claim -> commits -> land)
  name [--new | <nome>]         Mostra o nome permanente deste agente (cria um nome unico
                                na 1a vez e lembra em ~/.planet-agent-name).
  task "<descricao>"            Nome do agente + nome da tarefa AUTOMATICOS: cria o branch
                                agent/<nome>/<descricao-em-slug> no proprio clone.
                                Se a tarefa anterior ja entrou na main, limpa sozinho.
                                Saida 4 = ainda ha tarefa ativa nao entregue (rode land).
  abandon                       Desiste da tarefa atual (fecha PR, libera reservas, volta
                                para a main; o branch local e mantido).
  start <agente> <tarefa> [--here]
                                Cria branch agent/<agente>/<tarefa> a partir da main.
                                Padrao: worktree em ../<repo>-wt/<agente>-<tarefa>.
                                --here: usa o proprio clone (cada agente na sua VM).
  claim <caminho>... [--ttl H] [--wait M]
                                Reserva arquivos ou pastas (pasta termina com /).
                                --ttl H: prazo em horas (inteiro, padrao 8).
                                --wait M: espera ate M minutos se estiver ocupado.
  release <caminho>... | --all  Libera reservas suas.
  renew [--ttl H]               Renova o prazo de todas as suas reservas.
  status [--mine]               Lista reservas ativas.
  who <caminho>                 Diz quem reservou o caminho.
  hot                           Lista os padroes de arquivos QUENTES.
  sync                          fetch + rebase na main atual (para em conflito).
  check [--staged|--branch]     Verifica se voce mexeu em algo reservado por outro.
  finish [--no-pr]              sync + check + push do branch + abre Pull Request.
  land [--timeout MIN]          finish + espera o MERGE AUTOMATICO + done (recomendado).
                                Saida 1 = CI reprovou, 3 = conflito (rode sync), 5 = demorou,
                                6 = precisa merge manual do dono do repo.
  done                          Depois do merge: libera reservas e remove worktree
                                (no modo --here volta o clone para a main).

EMERGENCIA
  steal <caminho>               Toma reserva EXPIRADA de outro agente.
  unlock-force <caminho>        (integrador) remove reserva de qualquer agente.

CODIGOS DE SAIDA
  0 ok | 1 erro/bloqueio | 2 caminho ocupado por outro agente | 3 conflito no rebase
  4 task: ha tarefa ativa nao entregue | 5 land: tempo esgotado | 6 land: precisa merge manual

VARIAVEIS
  AGENT_NAME            forca o nome do agente (senao: .agent-id da tarefa ou nome permanente)
  AGENT_NAME_FILE       onde fica o nome permanente (padrao ~/.planet-agent-name)
  AGENT_ROLE=integrator permite commit/push na main (so o integrador)
  AGENT_LOCK_TTL_HOURS  prazo padrao das reservas (padrao 8)
  AGENT_SKIP_HOOKS=1    desliga os hooks (PROIBIDO para agentes; so emergencia humana)
EOF
}

cmd_setup() {
  local root; root="$(repo_root)"
  cd "$root" || exit 1
  [ -d "$root/tools/agent/hooks" ] || die "pasta tools/agent/hooks nao encontrada (kit nao instalado?)"
  chmod +x "$root"/tools/agent/*.sh "$root"/tools/agent/hooks/* 2>/dev/null || true
  git config core.hooksPath tools/agent/hooks
  git config pull.rebase true
  git config rebase.autoStash true
  git config rerere.enabled true
  git config rerere.autoUpdate false
  git config fetch.prune true
  git config push.default current
  if git version | awk '{split($3,v,"."); exit !(v[1]>2 || (v[1]==2 && v[2]>=35))}'; then
    git config merge.conflictStyle zdiff3
  else
    git config merge.conflictStyle diff3
  fi
  # Smart Merge do Unity (so se o UnityYAMLMerge existir nesta maquina)
  local um="${UNITY_YAML_MERGE:-}" c
  if [ -z "$um" ]; then
    for c in "/c/Program Files/Unity/Hub/Editor/"*/Editor/Data/Tools/UnityYAMLMerge.exe \
             "/Applications/Unity/Hub/Editor/"*/Unity.app/Contents/Tools/UnityYAMLMerge \
             "$HOME/Unity/Hub/Editor/"*/Editor/Data/Tools/UnityYAMLMerge; do
      [ -x "$c" ] && um="$c"
    done
  fi
  if [ -n "$um" ]; then
    git config merge.unityyamlmerge.name "Unity SmartMerge"
    git config merge.unityyamlmerge.driver "\"$um\" merge -h -p --force %O %B %A %A"
    git config merge.unityyamlmerge.recursive binary
    ok "Unity SmartMerge configurado: $um"
  else
    info "UnityYAMLMerge nao encontrado (normal em VM Linux). Cenas usam merge de texto + reserva obrigatoria."
  fi
  local ex; ex="$(common_dir)/info/exclude"; mkdir -p "$(dirname "$ex")"
  grep -qx "$ID_FILE" "$ex" 2>/dev/null || echo "$ID_FILE" >> "$ex"
  mutex_acquire; locks_init; mutex_release
  ok "setup concluido. Hooks ativos em tools/agent/hooks. Branch de reservas: $REMOTE/$LOCK_BRANCH"
}

cmd_doctor() {
  local root rc=0 hp; root="$(repo_root)"
  echo "repo:        $root"
  echo "branch:      $(current_branch)"
  echo "agente:      $(agent_name)"
  echo "tarefa:      $(agent_task)"
  echo "git:         $(git version)"
  hp="$(git config core.hooksPath || true)"
  if [ "$hp" = "tools/agent/hooks" ]; then echo "hooks:       OK ($hp)"; else echo "hooks:       FALTANDO (rode: agent.sh setup)"; rc=1; fi
  if git ls-remote --exit-code "$REMOTE" "refs/heads/$LOCK_BRANCH" >/dev/null 2>&1; then echo "reservas:    OK ($REMOTE/$LOCK_BRANCH)"
  else echo "reservas:    branch $LOCK_BRANCH nao existe no remoto (rode: agent.sh setup)"; rc=1; fi
  case "$(current_branch)" in
    "$MAIN_BRANCH"|master) echo "ATENCAO:     voce esta na $MAIN_BRANCH. Use 'agent.sh start'." ;;
  esac
  if command -v gh >/dev/null 2>&1; then echo "gh:          disponivel"; else echo "gh:          ausente (PR sera manual)"; fi
  return $rc
}

cmd_start() {
  local here=0 args=()
  while [ $# -gt 0 ]; do case "$1" in --here) here=1; shift ;; *) args+=("$1"); shift ;; esac; done
  [ ${#args[@]} -ge 2 ] || die "uso: agent.sh start <agente> <tarefa> [--here]"
  local agent task mwt wtbase wt br
  agent="$(sanitize "${args[0]}")"; task="$(sanitize "${args[1]}")"
  [ -n "$agent" ] && [ -n "$task" ] || die "nome de agente/tarefa invalido"
  mwt="$(main_worktree)"
  br="$BRANCH_PREFIX/$agent/$task"
  [ "$(git config core.hooksPath || true)" = "tools/agent/hooks" ] || { info "hooks nao instalados, rodando setup..."; (cmd_setup) || exit 1; }
  fetch_main || die "falha no fetch de $REMOTE/$MAIN_BRANCH"
  if [ $here -eq 1 ]; then
    # Modo --here: o proprio clone vira o branch do agente (ideal quando cada
    # agente tem a sua maquina/VM: nao duplica o checkout de ~13 GB).
    wt="$(repo_root)"
    [ -z "$(git status --porcelain --untracked-files=no)" ] || die "ha alteracoes nao commitadas neste clone. Commit/stash antes do start --here."
    if git show-ref -q --verify "refs/heads/$br"; then git checkout -q "$br" || die "falha no checkout de $br"
    elif git ls-remote --exit-code "$REMOTE" "refs/heads/$br" >/dev/null 2>&1; then
      { cgit fetch -q "$REMOTE" "refs/heads/$br:refs/heads/$br" && git checkout -q "$br"; } || die "falha no checkout de $br"
    else
      git checkout -q --no-track -b "$br" "$REMOTE/$MAIN_BRANCH" || die "falha ao criar $br (arquivo nao versionado no caminho?)"
    fi
  else
    wtbase="${AGENT_WORKTREE_BASE:-$(dirname "$mwt")/$(basename "$mwt")-wt}"
    wt="$wtbase/$agent-$task"
    mkdir -p "$wtbase"
    if [ -e "$wt" ]; then
      info "worktree ja existe: $wt"
    elif git show-ref -q --verify "refs/heads/$br"; then
      git worktree add -q "$wt" "$br" || die "falha ao criar worktree"
    elif git ls-remote --exit-code "$REMOTE" "refs/heads/$br" >/dev/null 2>&1; then
      { cgit fetch -q "$REMOTE" "refs/heads/$br:refs/heads/$br" && git worktree add -q "$wt" "$br"; } || die "falha ao criar worktree"
    else
      git worktree add -q --no-track -b "$br" "$wt" "$REMOTE/$MAIN_BRANCH" || die "falha ao criar worktree"
    fi
  fi
  printf 'agent=%s\ntask=%s\nbranch=%s\ncreated=%s\nbase=%s\n' "$agent" "$task" "$br" "$(now_iso)" "$(git -C "$wt" rev-parse HEAD)" > "$wt/$ID_FILE"
  ok "pronto. Branch: $br"
  echo
  echo "  Pasta de trabalho (trabalhe SO nela):"
  echo "    cd \"$wt\""
  echo "  Antes de editar arquivo compartilhado:"
  echo "    tools/agent/agent.sh claim <arquivo>"
  echo "  Para entregar (PR + merge automatico + limpeza):"
  echo "    tools/agent/agent.sh land"
}

# ------------------------------------------------ nome automatico do agente --
# Registro dos nomes: agents/<nome>.agent no branch de reservas (push atomico =
# dois agentes nunca ficam com o mesmo nome). O token prova que o nome e meu.
write_name_file() { printf 'agent=%s\ntoken=%s\ncreated=%s\n' "$1" "$2" "$(now_iso)" > "$NAME_FILE"; }
shuffled_names() { tr ' ' '\n' <<<"$AGENT_NAME_POOL" | awk -v s="$RANDOM$$" 'BEGIN{srand(s)} {print rand()"\t"$0}' | sort -n | cut -f2; }

# register_name <nome> <token>: 0 = registrado/ja era meu, 2 = de outro agente
register_name() {
  local n="$1" t="$2" f attempt=0 other
  mutex_acquire; locks_init >/dev/null
  while [ $attempt -lt 8 ]; do
    attempt=$((attempt+1))
    locks_refresh; mkdir -p "$LW/agents"; f="$LW/agents/$n.agent"
    if [ -f "$f" ]; then
      other="$(lf "$f" token)"
      if [ "$other" != "$t" ]; then mutex_release; return 2; fi
      mutex_release; return 0
    fi
    printf 'agent=%s\ntoken=%s\nhost=%s\nsince=%s\n' "$n" "$t" "$(hostname 2>/dev/null || echo '?')" "$(now_iso)" > "$f"
    if locks_push "agent-name: $n"; then mutex_release; return 0; fi
    sleep 1
  done
  mutex_release; die "nao consegui registrar o nome '$n' (sem rede?)"
}

# Escolhe um nome livre e registra. Imprime so o nome.
claim_new_name() {
  local t="$1" attempt=0 cand n
  mutex_acquire; locks_init >/dev/null
  while [ $attempt -lt 10 ]; do
    attempt=$((attempt+1))
    locks_refresh; mkdir -p "$LW/agents"; n=""
    while IFS= read -r cand; do [ -e "$LW/agents/$cand.agent" ] || { n="$cand"; break; }; done < <(shuffled_names)
    [ -n "$n" ] || n="agente-$(rand_hex 2)"
    printf 'agent=%s\ntoken=%s\nhost=%s\nsince=%s\n' "$n" "$t" "$(hostname 2>/dev/null || echo '?')" "$(now_iso)" > "$LW/agents/$n.agent"
    if locks_push "agent-name: $n"; then mutex_release; printf '%s' "$n"; return 0; fi
    sleep 1
  done
  mutex_release; die "nao consegui registrar um nome (sem rede?)"
}

# Garante que este agente tem nome permanente. Imprime o nome.
ensure_name() {
  local n t
  if [ -n "${AGENT_NAME:-}" ]; then sanitize "$AGENT_NAME"; return 0; fi
  n="$(saved_name || true)"
  if [ -n "$n" ]; then printf '%s' "$n"; return 0; fi
  t="$(rand_hex 8)"
  n="$(claim_new_name "$t")" || exit 1
  [ -n "$n" ] || die "falha ao escolher nome"
  write_name_file "$n" "$t"
  printf '%s' "$n"
}

cmd_name() {
  local n t
  case "${1:-}" in
    "")
      n="$(ensure_name)" || exit 1
      echo "$n" ;;
    --new|*)
      [ -f "$(repo_root)/$ID_FILE" ] && die "ha uma tarefa ativa. Entregue (land) ou abandone antes de trocar de nome."
      if [ "$1" = "--new" ]; then
        rm -f "$NAME_FILE"; n="$(ensure_name)" || exit 1
      else
        n="$(sanitize "$1")"; [ -n "$n" ] || die "nome invalido"
        t="$(saved_token || true)"; [ -n "$t" ] || t="$(rand_hex 8)"
        register_name "$n" "$t"; case $? in 0) ;; 2) echo "[agent] OCUPADO: o nome '$n' ja pertence a outro agente." >&2; exit 2 ;; *) exit 1 ;; esac
        write_name_file "$n" "$t"
      fi
      echo "$n" ;;
  esac
}

# Branch livre: agent/<eu>/<slug>, agent/<eu>/<slug>-2, ...
unique_task_slug() {
  local me="$1" s="$2" cand="$2" i=1 remote
  remote="$(cgit ls-remote --heads "$REMOTE" "refs/heads/$BRANCH_PREFIX/$me/*" 2>/dev/null | sed 's#.*refs/heads/##')"
  while git show-ref -q --verify "refs/heads/$BRANCH_PREFIX/$me/$cand" || printf '%s\n' "$remote" | grep -qx "$BRANCH_PREFIX/$me/$cand"; do
    i=$((i+1)); cand="$s-$i"
  done
  printf '%s' "$cand"
}

# task "descricao livre": nome automatico + nome da tarefa automatico + start --here.
# Se a tarefa anterior ja entrou na main, limpa sozinho. Se ainda nao, sai com 4.
cmd_task() {
  [ $# -ge 1 ] || die 'uso: agent.sh task "descricao da tarefa"'
  local desc root idf me cur_br cur_task base tip st slug
  desc="$(printf '%s' "$*" | tr '\r\n\t' '   ' | sed 's/  */ /g; s/^ //; s/ $//' | cut -c1-200)"
  root="$(repo_root)"; idf="$root/$ID_FILE"
  [ -z "$(git status --porcelain --untracked-files=no)" ] || die "ha alteracoes nao commitadas. Termine a tarefa atual (commit + land) antes de comecar outra."
  me="$(ensure_name)" || exit 1
  if [ -f "$idf" ]; then
    cur_br="$(lf "$idf" branch)"; cur_task="$(lf "$idf" task)"; base="$(lf "$idf" base)"
    fetch_main || die "falha no fetch de $REMOTE/$MAIN_BRANCH"
    tip="$(git rev-parse -q --verify "refs/heads/$cur_br" 2>/dev/null || true)"
    st=""
    if command -v gh >/dev/null 2>&1; then st="$(gh pr view "$cur_br" --json state -q .state 2>/dev/null || true)"; fi
    if [ "$st" = "MERGED" ] || { [ -n "$tip" ] && [ -n "$base" ] && [ "$tip" != "$base" ] && git merge-base --is-ancestor "$tip" "$REMOTE/$MAIN_BRANCH"; }; then
      info "tarefa anterior ($cur_task) ja entrou na $MAIN_BRANCH; encerrando..."
      ( cmd_done ) || exit 1
    elif [ -z "$tip" ] || { [ -n "$base" ] && [ "$tip" = "$base" ]; }; then
      info "tarefa anterior ($cur_task) nao tinha nenhum commit; descartando."
      ( cmd_abandon ) || exit 1
    elif [ "$st" = "OPEN" ] && gh pr view "$cur_br" --json labels -q '.labels[].name' 2>/dev/null | grep -qx "precisa-merge-manual"; then
      info "tarefa anterior ($cur_task) aguarda merge manual do dono do repo; o PR continua aberto. Seguindo."
      git checkout -q -B "$MAIN_BRANCH" "$REMOTE/$MAIN_BRANCH" || die "nao consegui voltar para a $MAIN_BRANCH"
      rm -f "$idf"
    else
      printf '%s[agent] TAREFA ATIVA%s "%s" (%s) ainda nao entrou na %s.\n' "$c_red" "$c_off" "$cur_task" "$cur_br" "$MAIN_BRANCH" >&2
      echo "  -> termine com: tools/agent/agent.sh land   (ou desista com: tools/agent/agent.sh abandon)" >&2
      exit 4
    fi
  fi
  slug="$(slugify "$desc")"
  slug="$(unique_task_slug "$me" "$slug")"
  cmd_start "$me" "$slug" --here >/dev/null || exit 1
  printf 'desc=%s\n' "$desc" >> "$idf"
  ok "AGENTE: $me | TAREFA: $slug | BRANCH: $BRANCH_PREFIX/$me/$slug"
  echo "  Antes de editar arquivo compartilhado: tools/agent/agent.sh claim <arquivo>"
  echo "  Para entregar (PR + merge automatico + limpeza): tools/agent/agent.sh land"
}

# Desiste da tarefa atual: fecha o PR (se houver), libera reservas, volta para a main.
# O branch local e mantido (nada se perde).
cmd_abandon() {
  local me br root mwt; me="$(require_agent)"; br="$(current_branch)"; root="$(repo_root)"; mwt="$(main_worktree)"
  [ -z "$(git status --porcelain --untracked-files=no)" ] || die "ha alteracoes nao commitadas. Faca commit (para guardar) ou descarte antes."
  if command -v gh >/dev/null 2>&1 && [ "$(gh pr view "$br" --json state -q .state 2>/dev/null)" = "OPEN" ]; then
    gh pr close "$br" --comment "Tarefa abandonada pelo agente $me." >/dev/null 2>&1 && info "PR de $br fechado"
  fi
  cmd_release --all
  if [ "$root" = "$mwt" ]; then
    fetch_main || true
    git checkout -q -B "$MAIN_BRANCH" "$REMOTE/$MAIN_BRANCH" || die "nao consegui voltar para a $MAIN_BRANCH"
    rm -f "$root/$ID_FILE"
  else
    cd "$mwt" || exit 1
    rm -f "$root/$ID_FILE"
    git worktree remove "$root" || die "nao consegui remover o worktree"
  fi
  ok "tarefa abandonada; reservas liberadas. Branch local $br mantido (nada se perde)."
}

cmd_claim() {
  local me ttl wait_min=0 paths=()
  me="$(require_agent)"; ttl="$DEFAULT_TTL_HOURS"
  while [ $# -gt 0 ]; do
    case "$1" in
      --ttl) ttl="${2:-}"; shift 2 || shift ;;
      --wait) wait_min="${2:-}"; shift 2 || shift ;;
      *) paths+=("$(norm_path "$1")"); shift ;;
    esac
  done
  is_int "$ttl" || die "--ttl precisa ser numero inteiro de horas"
  is_int "$wait_min" || die "--wait precisa ser numero inteiro de minutos"
  [ ${#paths[@]} -gt 0 ] || die "uso: agent.sh claim <caminho>... [--ttl H] [--wait M]"
  local deadline task br p fl exp attempt pushed busy l
  deadline=$(( $(now_epoch) + wait_min * 60 ))
  task="$(agent_task)"; br="$(current_branch)"
  while :; do
    mutex_acquire; locks_init
    attempt=0; pushed=1; busy=""
    while [ $attempt -lt 8 ]; do
      attempt=$((attempt+1)); busy=""
      locks_refresh
      for p in "${paths[@]}"; do
        if fl="$(find_foreign_lock "$p" "$me")"; then busy+="$fl"$'\n'; fi
      done
      [ -n "$busy" ] && break
      exp=$(( $(now_epoch) + ttl * 3600 ))
      for p in "${paths[@]}"; do
        printf 'path=%s\nagent=%s\ntask=%s\nbranch=%s\nsince=%s\nexpires=%s\n' \
          "$p" "$me" "${task:-?}" "$br" "$(now_iso)" "$exp" > "$LW/locks/$(path_hash "$p").lock"
      done
      if locks_push "claim($me): ${paths[*]}"; then pushed=0; break; fi
      sleep $(( (RANDOM % 3) + 1 ))   # outro agente empurrou antes: tenta de novo
    done
    mutex_release
    if [ -z "$busy" ] && [ $pushed -eq 0 ]; then
      ok "reservado por $me (${ttl}h):"; printf '  %s\n' "${paths[@]}"; return 0
    fi
    if [ -n "$busy" ]; then
      if [ "$(now_epoch)" -lt "$deadline" ]; then
        info "ocupado; aguardando liberacao... (Ctrl+C cancela)"; sleep 30; continue
      fi
      printf '%s[agent] OCUPADO%s estes caminhos ja estao reservados por outro agente:\n' "$c_red" "$c_off" >&2
      while IFS= read -r l; do [ -n "$l" ] && fmt_lock "$l" >&2; done <<<"$busy"
      echo "  -> Escolha outra tarefa, espere (--wait 30) ou combine com o dono da reserva." >&2
      exit 2
    fi
    die "nao consegui gravar a reserva depois de varias tentativas (remoto muito disputado ou sem permissao)"
  done
}

cmd_release() {
  local me all=0 paths=(); me="$(require_agent)"
  while [ $# -gt 0 ]; do
    case "$1" in --all) all=1; shift ;; *) paths+=("$(norm_path "$1")"); shift ;; esac
  done
  [ $all -eq 1 ] || [ ${#paths[@]} -gt 0 ] || die "uso: agent.sh release <caminho>... | --all"
  mutex_acquire; locks_init
  local attempt=0 n=0 line lp la f p
  while [ $attempt -lt 8 ]; do
    attempt=$((attempt+1)); n=0
    locks_refresh
    while IFS= read -r line; do
      IFS='|' read -r lp la _ _ _ _ f <<<"$line"
      [ "$la" = "$me" ] || continue
      if [ $all -eq 1 ]; then rm -f "$f"; n=$((n+1)); continue; fi
      for p in "${paths[@]}"; do if [ "$p" = "$lp" ]; then rm -f "$f"; n=$((n+1)); fi; done
    done < <(locks_list_raw)
    if locks_push "release($me): ${paths[*]:-all}"; then mutex_release; ok "$n reserva(s) liberada(s)"; return 0; fi
    sleep 1
  done
  mutex_release; die "falha ao liberar (tente de novo)"
}

cmd_renew() {
  local me ttl; me="$(require_agent)"; ttl="$DEFAULT_TTL_HOURS"
  if [ "${1:-}" = "--ttl" ]; then ttl="${2:-}"; fi
  is_int "$ttl" || die "--ttl precisa ser numero inteiro de horas"
  mutex_acquire; locks_init
  local attempt=0 n line la f exp
  while [ $attempt -lt 8 ]; do
    attempt=$((attempt+1)); n=0
    locks_refresh
    exp=$(( $(now_epoch) + ttl * 3600 ))
    while IFS= read -r line; do
      IFS='|' read -r _ la _ _ _ _ f <<<"$line"
      [ "$la" = "$me" ] || continue
      sed -i.bak "s/^expires=.*/expires=$exp/" "$f" && rm -f "$f.bak"; n=$((n+1))
    done < <(locks_list_raw)
    if locks_push "renew($me)"; then mutex_release; ok "$n reserva(s) renovada(s) por ${ttl}h"; return 0; fi
    sleep 1
  done
  mutex_release; die "falha ao renovar"
}

cmd_status() {
  local mine=0 me n=0 line la
  [ "${1:-}" = "--mine" ] && mine=1
  me="$(agent_name)"
  mutex_acquire; locks_init; locks_refresh; mutex_release
  echo "Reservas em $REMOTE/$LOCK_BRANCH:"
  while IFS= read -r line; do
    IFS='|' read -r _ la _ <<<"$line"
    [ $mine -eq 1 ] && [ "$la" != "$me" ] && continue
    fmt_lock "$line"; n=$((n+1))
  done < <(locks_list_raw | sort)
  [ $n -eq 0 ] && echo "  (nenhuma)"
  return 0
}

cmd_who() {
  [ $# -ge 1 ] || die "uso: agent.sh who <caminho>"
  local p line lp found=0; p="$(norm_path "$1")"
  mutex_acquire; locks_init; locks_refresh; mutex_release
  while IFS= read -r line; do
    IFS='|' read -r lp _ <<<"$line"
    if overlaps "$p" "$lp"; then fmt_lock "$line"; found=1; fi
  done < <(locks_list_raw)
  [ $found -eq 1 ] || echo "  livre: $p"
  if is_hot "$p"; then echo "  (arquivo QUENTE: exige claim antes de commitar)"; fi
  return 0
}

cmd_hot() {
  echo "Arquivos QUENTES (exigem claim antes de commit) - tools/agent/hot-files.txt:"
  HOT_FILE_LIST | sed 's/^/  /'
}

cmd_sync() {
  local br gd; br="$(current_branch)"
  case "$br" in "$MAIN_BRANCH"|master) die "voce esta na $MAIN_BRANCH. Trabalhe no seu branch (agent.sh start).";; esac
  gd="$(git rev-parse --git-dir)"
  if [ -d "$gd/rebase-merge" ] || [ -d "$gd/rebase-apply" ]; then
    die "ja existe um rebase em andamento. Resolva (git status) e rode 'git rebase --continue'."
  fi
  fetch_main || die "falha no fetch"
  if git merge-base --is-ancestor "$REMOTE/$MAIN_BRANCH" HEAD; then ok "ja esta atualizado com $REMOTE/$MAIN_BRANCH"; return 0; fi
  info "rebase de $br sobre $REMOTE/$MAIN_BRANCH..."
  if git rebase --autostash "$REMOTE/$MAIN_BRANCH"; then ok "branch atualizado"; return 0; fi
  cat >&2 <<EOF
${c_red}[agent] CONFLITO NO REBASE${c_off}
  Arquivos em conflito:
$(git diff --name-only --diff-filter=U | sed 's/^/    /')

  PROTOCOLO (obrigatorio):
   1. Abra cada arquivo e junte AS DUAS versoes (a sua E a que ja esta na main).
      NUNCA apague o trabalho do outro agente para "passar".
   2. Se nao entender o codigo do outro: rode 'git rebase --abort' e avise o integrador.
   3. Depois de resolver: git add <arquivo> && git rebase --continue
   4. Compile/teste antes de 'agent.sh finish'.
EOF
  exit 3
}

# Lista de arquivos alterados conforme o modo (renomeacao = apagar + criar)
changed_files() {
  case "$1" in
    staged) git diff --cached --no-renames --name-only --diff-filter=ACMRD ;;
    branch) fetch_main 2>/dev/null || true
            git diff --no-renames --name-only --diff-filter=ACMRD "$REMOTE/$MAIN_BRANCH...HEAD" ;;
    range)  git diff --no-renames --name-only --diff-filter=ACMRD "$2" "$3" ;;
  esac
}

# Verifica lista (stdin). rc 1 se houver violacao. HOT_STRICT=0 so avisa nos quentes.
check_list() {
  local me="$1" bad=0 f now line lp la lexp pat found_fl hot mine
  local -a lock_lines=() hot_pats=()
  local -a lk_path=() lk_agent=() lk_exp=() lk_raw=()
  now="$(now_epoch)"
  while IFS= read -r line; do
    [ -n "$line" ] || continue
    IFS='|' read -r lp la _ _ _ lexp _ <<<"$line"
    lk_path+=("$lp"); lk_agent+=("$la"); lk_exp+=("$lexp"); lk_raw+=("$line")
  done < <(locks_list_raw)
  while IFS= read -r pat; do
    [ -n "$pat" ] || continue
    hot_pats+=("$pat")
  done < <(HOT_FILE_LIST)
  local i n_locks="${#lk_path[@]}"
  while IFS= read -r f; do
    [ -n "$f" ] || continue
    found_fl=""; mine=0
    for ((i = 0; i < n_locks; i++)); do
      lp="${lk_path[$i]}"; la="${lk_agent[$i]}"; lexp="${lk_exp[$i]}"
      if [ "$la" = "$me" ]; then
        if [ "$f" = "$lp" ] || { [[ "$lp" == */ ]] && [[ "$f" == "$lp"* ]]; }; then mine=1; fi
        continue
      fi
      if is_int "$lexp" && [ "$lexp" -lt "$now" ]; then continue; fi
      if overlaps "$f" "$lp"; then found_fl="${lk_raw[$i]}"; break; fi
    done
    if [ -n "$found_fl" ]; then
      printf '%s[agent] BLOQUEADO%s %s esta reservado por outro agente:\n' "$c_red" "$c_off" "$f" >&2
      fmt_lock "$found_fl" >&2; bad=1; continue
    fi
    if [ "$mine" -eq 0 ]; then
      hot=0
      for pat in "${hot_pats[@]}"; do
        # shellcheck disable=SC2053
        if [[ "$f" == $pat ]]; then hot=1; break; fi
      done
      if [ "$hot" -eq 1 ]; then
        if [ "${HOT_STRICT:-1}" = "0" ]; then
          warn "$f e arquivo QUENTE e nao foi reservado."
        else
          printf '%s[agent] BLOQUEADO%s %s e arquivo QUENTE (compartilhado) e voce nao reservou.\n' "$c_red" "$c_off" "$f" >&2
          echo "  -> rode: tools/agent/agent.sh claim \"$f\"" >&2; bad=1
        fi
      fi
    fi
  done
  return $bad
}

cmd_check() {
  local mode="branch" me
  case "${1:-}" in --staged) mode="staged" ;; --branch|"") mode="branch" ;; *) die "uso: agent.sh check [--staged|--branch]" ;; esac
  me="$(require_agent)"
  mutex_acquire; locks_init; locks_refresh; mutex_release
  if changed_files "$mode" | check_list "$me"; then ok "nenhum conflito de reserva ($mode)"; return 0; fi
  exit 1
}

cmd_finish() {
  local nopr=0; [ "${1:-}" = "--no-pr" ] && nopr=1
  local me br body; me="$(require_agent)"; br="$(current_branch)"
  case "$br" in "$BRANCH_PREFIX/$me/"*) ;; *) die "branch atual ($br) nao e seu (esperado $BRANCH_PREFIX/$me/...)";; esac
  [ -z "$(git status --porcelain --untracked-files=no)" ] || die "ha alteracoes nao commitadas. Faca commit antes."
  cmd_sync
  cmd_check --branch
  git push -q --force-with-lease -u "$REMOTE" "$br" || die "push falhou"
  ok "branch enviado: $br"
  if [ $nopr -eq 0 ] && command -v gh >/dev/null 2>&1; then
    if gh pr view "$br" >/dev/null 2>&1; then ok "PR ja existe: $(gh pr view "$br" --json url -q .url)"
    else
      body="$(printf 'Agente: %s\nTarefa: %s\n%s\n\nArquivos alterados:\n%s\n\nReservas deste agente:\n%s\n' \
        "$me" "$(agent_task)" "$(agent_desc)" "$(changed_files branch | sed 's/^/- /')" "$(cmd_status --mine 2>/dev/null | tail -n +2)")"
      local title; title="$(agent_desc)"; [ -n "$title" ] || title="$(agent_task)"; [ -n "$title" ] || title="${br#"$BRANCH_PREFIX/$me/"}"
      if gh pr create --base "$MAIN_BRANCH" --head "$br" --title "[$me] ${title:0:100}" --body "$body"; then ok "Pull Request aberto"
      else warn "nao consegui abrir PR; abra manualmente no GitHub"; fi
    fi
  else
    info "abra o Pull Request de '$br' para '$MAIN_BRANCH' no GitHub."
  fi
  info "NAO libere as reservas ainda. O merge e automatico; use 'agent.sh land' para esperar e limpar sozinho."
}

cmd_done() {
  local me br root mwt; me="$(require_agent)"; br="$(current_branch)"; root="$(repo_root)"
  fetch_main || die "falha no fetch"
  if ! git merge-base --is-ancestor HEAD "$REMOTE/$MAIN_BRANCH"; then
    if command -v gh >/dev/null 2>&1 && [ "$(gh pr view "$br" --json state -q .state 2>/dev/null)" = "MERGED" ]; then :
    else die "o branch $br ainda nao entrou na $MAIN_BRANCH. Espere o merge do PR."; fi
  fi
  cmd_release --all
  mwt="$(main_worktree)"
  if [ "$root" = "$mwt" ]; then
    # modo --here: volta o clone para a main atualizada
    case "$br" in
      "$BRANCH_PREFIX/$me/"*)
        git checkout -q -B "$MAIN_BRANCH" "$REMOTE/$MAIN_BRANCH" || die "nao consegui voltar para a $MAIN_BRANCH (alteracoes nao commitadas?)"
        git branch -q -D "$br" 2>/dev/null || true
        rm -f "$root/$ID_FILE" ;;
    esac
    ok "tarefa encerrada; clone na $MAIN_BRANCH atualizada. Nova tarefa: tools/agent/agent.sh task \"<descricao>\""
    return 0
  fi
  info "removendo worktree $root ..."
  cd "$mwt" || exit 1
  rm -f "$root/$ID_FILE"
  git worktree remove "$root" || die "nao consegui remover o worktree (ha arquivos nao commitados?)"
  git branch -q -D "$br" 2>/dev/null || true
  ok "tarefa encerrada. Para nova tarefa: tools/agent/agent.sh start $me <nova-tarefa>"
}

# land = finish + espera o merge automatico do GitHub + done. Sem intervencao humana.
# Saidas: 0 merge feito e limpo | 1 CI reprovou | 3 conflito com a main | 5 tempo esgotado | 6 precisa merge manual
cmd_land() {
  local timeout_min=60
  [ "${1:-}" = "--timeout" ] && timeout_min="${2:-60}"
  is_int "$timeout_min" || die "--timeout precisa ser minutos (inteiro)"
  command -v gh >/dev/null 2>&1 || die "land precisa do gh (GitHub CLI). Sem gh: use finish e depois done."
  local br; br="$(current_branch)"
  cmd_finish
  local deadline state mergeable rc
  deadline=$(( $(now_epoch) + timeout_min * 60 ))
  info "aguardando checagem + merge automatico (ate ${timeout_min} min)..."
  while :; do
    state="$(gh pr view "$br" --json state -q .state 2>/dev/null || echo "?")"
    case "$state" in
      MERGED) ok "PR entrou na $MAIN_BRANCH."; cmd_done; return 0 ;;
      CLOSED) die "o PR de $br foi FECHADO sem merge. Veja os comentarios: gh pr view $br --comments" ;;
    esac
    mergeable="$(gh pr view "$br" --json mergeable -q .mergeable 2>/dev/null || echo "?")"
    if [ "$mergeable" = "CONFLICTING" ]; then
      printf '%s[agent] CONFLITO%s o PR conflita com a main atual.\n' "$c_red" "$c_off" >&2
      echo "  -> rode: tools/agent/agent.sh sync  (junte as DUAS versoes)  e depois: tools/agent/agent.sh land" >&2
      exit 3
    fi
    if gh pr view "$br" --json labels -q '.labels[].name' 2>/dev/null | grep -qx "precisa-merge-manual"; then
      warn "o merge automatico nao conseguiu juntar este PR (veja o comentario no PR). O dono do repo precisa fazer o merge. Avise o dono; pode seguir para a proxima tarefa com: agent.sh task \"...\""
      exit 6
    fi
    rc="$(gh pr view "$br" --json statusCheckRollup -q '[.statusCheckRollup[] | select(.conclusion=="FAILURE" or .conclusion=="TIMED_OUT" or .conclusion=="ACTION_REQUIRED" or .state=="FAILURE" or .state=="ERROR")] | length' 2>/dev/null || echo 0)"
    if [ "${rc:-0}" != "0" ]; then
      printf '%s[agent] CI REPROVOU%s o PR:\n' "$c_red" "$c_off" >&2
      gh pr checks "$br" >&2 || true
      echo "  -> corrija, faca commit e rode: tools/agent/agent.sh land" >&2
      exit 1
    fi
    if [ "$(now_epoch)" -ge "$deadline" ]; then
      warn "ainda sem merge depois de ${timeout_min} min. Rode 'agent.sh land' de novo mais tarde."
      exit 5
    fi
    sleep 30
  done
}

# Usado pelo workflow de merge automatico: libera as reservas do branch que entrou na main
cmd_ci_release() {
  [ $# -ge 1 ] || die "uso: agent.sh ci-release <branch>"
  local target="$1" attempt=0 n line lb f
  mutex_acquire; locks_init
  while [ $attempt -lt 8 ]; do
    attempt=$((attempt+1)); n=0
    locks_refresh
    while IFS= read -r line; do
      IFS='|' read -r _ _ _ lb _ _ f <<<"$line"
      if [ "$lb" = "$target" ]; then rm -f "$f"; n=$((n+1)); fi
    done < <(locks_list_raw)
    if locks_push "auto-release(merge): $target"; then mutex_release; ok "$n reserva(s) de $target liberada(s)"; return 0; fi
    sleep 2
  done
  mutex_release; die "falha ao liberar reservas de $target"
}

cmd_steal() {
  [ $# -ge 1 ] || die "uso: agent.sh steal <caminho>"
  local me p line lp la lexp f; me="$(require_agent)"; p="$(norm_path "$1")"
  mutex_acquire; locks_init; locks_refresh
  while IFS= read -r line; do
    IFS='|' read -r lp la _ _ _ lexp f <<<"$line"
    if overlaps "$p" "$lp" && [ "$la" != "$me" ]; then
      is_expired "$lexp" || { mutex_release; die "reserva de $la em $lp ainda valida. Nao pode tomar."; }
      rm -f "$f"; info "removida reserva expirada de $la em $lp"
    fi
  done < <(locks_list_raw)
  locks_push "steal($me): $p" || { mutex_release; die "falha no push (tente de novo)"; }
  mutex_release
  cmd_claim "$1"
}

cmd_unlock_force() {
  [ "${AGENT_ROLE:-}" = "integrator" ] || die "apenas o integrador (AGENT_ROLE=integrator)"
  [ $# -ge 1 ] || die "uso: agent.sh unlock-force <caminho>"
  local p line lp f n=0; p="$(norm_path "$1")"
  mutex_acquire; locks_init; locks_refresh
  while IFS= read -r line; do
    IFS='|' read -r lp _ _ _ _ _ f <<<"$line"
    if overlaps "$p" "$lp"; then rm -f "$f"; n=$((n+1)); fi
  done < <(locks_list_raw)
  locks_push "unlock-force(integrator): $p" || { mutex_release; die "falha no push"; }
  mutex_release; ok "$n reserva(s) removida(s)"
}

# ---------------------------------------------------- chamados pelos hooks --
hook_pre_commit() {
  [ "${AGENT_SKIP_HOOKS:-}" = "1" ] && exit 0
  local br me; br="$(current_branch)"
  case "$br" in
    "$MAIN_BRANCH"|master)
      [ "${AGENT_ROLE:-}" = "integrator" ] || die "commit direto na $MAIN_BRANCH bloqueado. Use: tools/agent/agent.sh start <agente> <tarefa>" ;;
  esac
  me="$(agent_name)"
  if [ -z "$me" ]; then
    [ "${AGENT_ROLE:-}" = "integrator" ] && exit 0
    die "agente sem nome. Use 'agent.sh start' ou AGENT_NAME=<nome>."
  fi
  LOCKS_SOFT=1
  mutex_acquire; locks_init; locks_refresh; mutex_release
  changed_files staged | check_list "$me" || { echo "  (commit cancelado)" >&2; exit 1; }
  exit 0
}

hook_pre_push() {
  [ "${AGENT_SKIP_HOOKS:-}" = "1" ] && exit 0
  local remote_name="${1:-$REMOTE}" me lsha rref rsha bad=0 rb base refreshed=0
  me="$(agent_name)"
  while read -r _ lsha rref rsha; do
    [ -n "${rref:-}" ] || continue
    [ "$rref" = "refs/heads/$LOCK_BRANCH" ] && continue
    rb="${rref#refs/heads/}"
    # 1) main so via integrador
    if [ "$rb" = "$MAIN_BRANCH" ] || [ "$rb" = "master" ]; then
      if [ "${AGENT_ROLE:-}" != "integrator" ]; then
        echo "${c_red}[agent] BLOQUEADO${c_off} push direto na $rb. Use Pull Request (agent.sh finish)." >&2; bad=1; continue
      fi
    fi
    # 2) branch de outro agente (inclusive apagar)
    case "$rb" in
      "$BRANCH_PREFIX/$me/"*) ;;
      "$BRANCH_PREFIX/"*)
        if [ "${AGENT_ROLE:-}" != "integrator" ]; then
          echo "${c_red}[agent] BLOQUEADO${c_off} '$rb' pertence a outro agente." >&2; bad=1; continue
        fi ;;
    esac
    [ "$lsha" = "$ZERO_SHA" ] && continue   # delete do proprio branch
    # 3) force-push so no proprio branch
    if [ "$rsha" != "$ZERO_SHA" ]; then
      git cat-file -e "$rsha^{commit}" 2>/dev/null || cgit fetch -q "$remote_name" "refs/heads/$rb" 2>/dev/null || true
      if ! git merge-base --is-ancestor "$rsha" "$lsha" 2>/dev/null; then
        case "$rb" in
          "$BRANCH_PREFIX/$me/"*) : ;;  # rebase do proprio branch: permitido (use --force-with-lease)
          *) echo "${c_red}[agent] BLOQUEADO${c_off} force-push em '$rb' (nao e seu branch). Isso apagaria trabalho de outro agente." >&2; bad=1; continue ;;
        esac
      fi
    fi
    # 4) reservas
    if [ -n "$me" ]; then
      base="$(git merge-base "$lsha" "$REMOTE/$MAIN_BRANCH" 2>/dev/null || echo "")"
      if [ -n "$base" ]; then
        if [ $refreshed -eq 0 ]; then LOCKS_SOFT=1; mutex_acquire; locks_init; locks_refresh; mutex_release; refreshed=1; fi
        changed_files range "$base" "$lsha" | check_list "$me" || bad=1
      fi
    fi
  done
  [ $bad -eq 0 ] || { echo "  (push cancelado)" >&2; exit 1; }
  exit 0
}

# Usado pelo GitHub Actions no Pull Request
cmd_ci_check() {
  local head="${1:-${GITHUB_HEAD_REF:-}}" base="${2:-${GITHUB_BASE_REF:-$MAIN_BRANCH}}" me tmp
  [ -n "$head" ] || die "uso: agent.sh ci-check <head-branch> [base-branch]"
  case "$head" in
    "$BRANCH_PREFIX/"*/*) me="$(printf '%s' "$head" | cut -d/ -f2)" ;;
    *) echo "::warning::branch '$head' fora do padrao agent/<agente>/<tarefa>; arquivos quentes so geram aviso"
       me="__humano__"; HOT_STRICT=0 ;;
  esac
  cgit fetch -q "$REMOTE" "+refs/heads/$base:refs/remotes/$REMOTE/$base" || true
  fetch_locks || true
  tmp="$(mktemp -d)"
  if git rev-parse -q --verify "$LOCK_REF" >/dev/null; then
    git archive "$LOCK_REF" | tar -x -C "$tmp"
  fi
  mkdir -p "$tmp/locks"; LW="$tmp"
  if git diff --no-renames --name-only --diff-filter=ACMRD "$REMOTE/$base...HEAD" | check_list "$me"; then
    echo "OK: nenhum arquivo reservado por outro agente."; rm -rf "$tmp"; return 0
  fi
  echo "::error::Este PR altera arquivos reservados por outro agente ou arquivo quente sem reserva (veja o log)."
  rm -rf "$tmp"; exit 1
}

# ================================================================== main ======
main() {
  local cmd="${1:-help}"; shift || true
  case "$cmd" in
    help|-h|--help) cmd_help ;;
    setup)          cmd_setup "$@" ;;
    doctor)         cmd_doctor "$@" ;;
    start)          cmd_start "$@" ;;
    task|new)       cmd_task "$@" ;;
    name|whoami)    cmd_name "$@" ;;
    abandon)        cmd_abandon "$@" ;;
    claim|lock)     cmd_claim "$@" ;;
    release|unlock) cmd_release "$@" ;;
    renew)          cmd_renew "$@" ;;
    status|ls)      cmd_status "$@" ;;
    who)            cmd_who "$@" ;;
    hot)            cmd_hot "$@" ;;
    sync)           cmd_sync "$@" ;;
    check)          cmd_check "$@" ;;
    finish)         cmd_finish "$@" ;;
    done)           cmd_done "$@" ;;
    land)           cmd_land "$@" ;;
    ci-release)     cmd_ci_release "$@" ;;
    steal)          cmd_steal "$@" ;;
    unlock-force)   cmd_unlock_force "$@" ;;
    ci-check)       cmd_ci_check "$@" ;;
    _hook-pre-commit) hook_pre_commit "$@" ;;
    _hook-pre-push)   hook_pre_push "$@" ;;
    *) die "comando desconhecido: $cmd (veja: agent.sh help)" ;;
  esac
}
main "$@"
