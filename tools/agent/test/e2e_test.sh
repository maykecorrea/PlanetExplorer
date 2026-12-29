#!/usr/bin/env bash
# Teste ponta-a-ponta do kit multi-agente: remoto bare + 2 clones (agentes A e B).
set -u
KIT="$1"
T="$(mktemp -d /tmp/kit-e2e.XXXX)"
PASS=0; FAIL=0
pass() { echo "PASS  $*"; PASS=$((PASS+1)); }
fail() { echo "FAIL  $*"; FAIL=$((FAIL+1)); }
expect_rc() { local want="$1" got="$2" name="$3"; if [ "$want" = "$got" ]; then pass "$name (rc=$got)"; else fail "$name (esperado rc=$want, veio $got)"; fi; }

export AGENT_NAME_FILE="$T/nome-padrao"   # nunca toca no ~/.planet-agent-name real
export GIT_AUTHOR_NAME=t GIT_AUTHOR_EMAIL=t@t GIT_COMMITTER_NAME=t GIT_COMMITTER_EMAIL=t@t
git config --global init.defaultBranch main 2>/dev/null || true

git init -q --bare "$T/remote.git"
git -C "$T/remote.git" symbolic-ref HEAD refs/heads/main
# semente: repo com o kit + arquivos de jogo
git clone -q "$T/remote.git" "$T/seed" 2>/dev/null
cd "$T/seed" || exit 1
git checkout -q -b main
cp -R "$KIT/tools" "$KIT/.github" "$KIT/.gitattributes" .
mkdir -p Game/Assets/Scripts/Backend Game/Assets/Scenes Game/Assets/Scripts/UI
printf 'class GameSession {\n  int a = 1;\n}\n' > Game/Assets/Scripts/Backend/GameSession.cs
printf 'linha1\nlinha2\nlinha3\n' > Game/Assets/Scripts/UI/Painel.cs
printf 'x\n' > Game/Assets/Scripts/UI/Outro.cs
printf '%%YAML\n' > Game/Assets/Scenes/KharDun.unity
printf '# guia\n' > GUIA_DA_BIBLIOTECA.md
git add -A && git commit -q -m seed && git push -q origin main
cd "$T" || exit 1

git clone -q "$T/remote.git" A
git clone -q "$T/remote.git" B
AG=tools/agent/agent.sh

echo "== setup"
( cd A && bash $AG setup ) >/dev/null; expect_rc 0 $? "setup A"
( cd B && bash $AG setup ) >/dev/null; expect_rc 0 $? "setup B"
git -C "$T/remote.git" rev-parse -q --verify refs/heads/agent-locks >/dev/null && pass "branch agent-locks criado no remoto" || fail "branch agent-locks"
( cd A && bash $AG doctor ) >/dev/null; expect_rc 0 $? "doctor A"

echo "== commit direto na main bloqueado"
( cd A && echo z >> Game/Assets/Scripts/UI/Outro.cs && git commit -qam "na main" ) 2>/dev/null; expect_rc 1 $? "pre-commit bloqueia main"
( cd A && git checkout -q -- . )

echo "== start"
( cd A && bash $AG start alfa painel ) >/dev/null; expect_rc 0 $? "start alfa"
( cd B && bash $AG start beta painel2 ) >/dev/null; expect_rc 0 $? "start beta"
WA="$T/A-wt/alfa-painel"; WB="$T/B-wt/beta-painel2"
[ -f "$WA/.agent-id" ] && pass "worktree A + .agent-id" || fail "worktree A"
[ "$(git -C "$WA" branch --show-current)" = "agent/alfa/painel" ] && pass "branch agent/alfa/painel" || fail "branch A"
[ -z "$(git -C "$WA" status --porcelain)" ] && pass ".agent-id ignorado no status" || fail ".agent-id aparece no status"

echo "== claim / ocupado"
( cd "$WA" && bash $AG claim Game/Assets/Scripts/UI/Painel.cs ) >/dev/null; expect_rc 0 $? "A claim Painel.cs"
( cd "$WB" && bash $AG claim Game/Assets/Scripts/UI/Painel.cs ) >/dev/null 2>&1; expect_rc 2 $? "B claim Painel.cs ocupado"
( cd "$WB" && bash $AG claim Game/Assets/Scripts/UI/ ) >/dev/null 2>&1; expect_rc 2 $? "B claim pasta UI/ ocupada (contem Painel.cs)"
( cd "$WB" && bash $AG who Game/Assets/Scripts/UI/Painel.cs ) | grep -q alfa && pass "who mostra alfa" || fail "who"
( cd "$WA/Game/Assets/Scripts/UI" && bash ../../../../$AG claim Outro.cs ) >/dev/null; expect_rc 0 $? "claim com caminho relativo de subpasta"
( cd "$WB" && bash $AG status ) | grep -q "Game/Assets/Scripts/UI/Outro.cs" && pass "norm_path subpasta -> caminho da raiz" || fail "norm_path subpasta"

echo "== pre-commit bloqueia arquivo reservado por outro"
( cd "$WB" && echo "B mexeu" >> Game/Assets/Scripts/UI/Painel.cs && git commit -qam "B painel" ) >/dev/null 2>&1; expect_rc 1 $? "B commit Painel.cs bloqueado"
( cd "$WB" && git checkout -q -- . )

echo "== arquivo quente sem claim"
( cd "$WB" && echo "// b" >> Game/Assets/Scripts/Backend/GameSession.cs && git commit -qam "B gs" ) >/dev/null 2>&1; expect_rc 1 $? "quente sem claim bloqueado"
( cd "$WB" && bash $AG claim Game/Assets/Scripts/Backend/GameSession.cs >/dev/null && git commit -qam "B gs" ) >/dev/null 2>&1; expect_rc 0 $? "quente com claim permitido"

echo "== commit A permitido"
( cd "$WA" && printf 'linha1\nlinha2 ALFA\nlinha3\n' > Game/Assets/Scripts/UI/Painel.cs && git commit -qam "[alfa] painel" ) >/dev/null 2>&1; expect_rc 0 $? "A commit Painel.cs"

echo "== corrida: 2 claims simultaneos do mesmo arquivo"
( cd "$WA" && bash $AG claim Game/Assets/Scripts/UI/Corrida.cs >/dev/null 2>&1; echo $? > "$T/rA" ) &
( cd "$WB" && bash $AG claim Game/Assets/Scripts/UI/Corrida.cs >/dev/null 2>&1; echo $? > "$T/rB" ) &
wait
r="$(cat "$T/rA")$(cat "$T/rB")"
if [ "$r" = "02" ] || [ "$r" = "20" ]; then pass "corrida: exatamente 1 venceu ($r)"; else fail "corrida ($r)"; fi
n=$(git -C "$T/remote.git" ls-tree --name-only agent-locks locks/ | wc -l); echo "      reservas no remoto: $n"

echo "== push direto na main bloqueado"
( cd "$WA" && git push -q origin HEAD:main ) >/dev/null 2>&1; expect_rc 1 $? "push na main bloqueado"

echo "== finish A (--no-pr)"
( cd "$WA" && bash $AG finish --no-pr ) >/dev/null 2>&1; expect_rc 0 $? "finish A"
git -C "$T/remote.git" rev-parse -q --verify refs/heads/agent/alfa/painel >/dev/null && pass "branch A no remoto" || fail "branch A no remoto"

echo "== B nao pode empurrar no branch de A"
( cd "$WB" && git push -q origin HEAD:agent/alfa/painel ) >/dev/null 2>&1; expect_rc 1 $? "push no branch alheio bloqueado"
( cd "$WB" && git push -q -f origin HEAD:agent/alfa/painel ) >/dev/null 2>&1; expect_rc 1 $? "force-push no branch alheio bloqueado"

echo "== ci-check"
( cd "$WA" && bash $AG ci-check agent/alfa/painel main ) >/dev/null 2>&1; expect_rc 0 $? "ci-check A ok"
# B tenta PR que mexe em Painel.cs (reservado por A) - simula com AGENT_SKIP_HOOKS
( cd "$WB" && echo "B2" >> Game/Assets/Scripts/UI/Painel.cs && AGENT_SKIP_HOOKS=1 git commit -qam "burla" && bash $AG ci-check agent/beta/painel2 main ) >/dev/null 2>&1; expect_rc 1 $? "ci-check pega quem burlou hook"
( cd "$WB" && git reset -q --hard HEAD~1 )

echo "== integrador faz merge do PR de A"
mkdir -p "$T/I" && git clone -q "$T/remote.git" "$T/I/repo" && cd "$T/I/repo" || exit 1
bash $AG setup >/dev/null
git merge -q --no-ff -m "Merge PR alfa" origin/agent/alfa/painel 2>/dev/null
AGENT_ROLE=integrator git push -q origin main >/dev/null 2>&1; expect_rc 0 $? "integrador push na main"
cd "$T" || exit 1

echo "== done A"
( cd "$WA" && bash $AG "done" ) >/dev/null 2>&1; expect_rc 0 $? "done A"
[ ! -d "$WA" ] && pass "worktree A removido" || fail "worktree A ainda existe"
( cd "$WB" && bash $AG status ) | grep -q alfa && fail "reservas de alfa ainda existem" || pass "reservas de alfa liberadas"

echo "== conflito no sync (B mexe em linha que A mudou)"
( cd "$WB" && bash $AG claim Game/Assets/Scripts/UI/Painel.cs >/dev/null 2>&1 && printf 'linha1\nlinha2 BETA\nlinha3\n' > Game/Assets/Scripts/UI/Painel.cs && git commit -qam "[beta] painel" ) >/dev/null 2>&1
( cd "$WB" && bash $AG sync ) > "$T/sync.out" 2>&1; expect_rc 3 $? "sync para no conflito"
grep -q "PROTOCOLO" "$T/sync.out" && pass "protocolo de conflito exibido" || fail "protocolo"
( cd "$WB" && git rebase --abort )

echo "== steal de reserva expirada"
( cd "$WB" && bash $AG release --all ) >/dev/null 2>&1
( cd "$WB" && bash $AG claim GUIA_DA_BIBLIOTECA.md --ttl 0 ) >/dev/null 2>&1
sleep 2
( cd B && bash $AG start gama docs ) >/dev/null 2>&1
WG="$T/B-wt/gama-docs"
( cd "$WG" && bash $AG claim GUIA_DA_BIBLIOTECA.md ) >/dev/null 2>&1; expect_rc 0 $? "reserva expirada nao bloqueia claim"
( cd "$WB" && bash $AG steal GUIA_DA_BIBLIOTECA.md ) >/dev/null 2>&1; expect_rc 1 $? "steal de reserva valida recusado"
( cd "$WG" && bash $AG renew --ttl 1 ) >/dev/null 2>&1; expect_rc 0 $? "renew"
( cd "$WB" && bash $AG unlock-force GUIA_DA_BIBLIOTECA.md ) >/dev/null 2>&1; expect_rc 1 $? "unlock-force sem integrador recusado"
( cd "$WB" && AGENT_ROLE=integrator bash $AG unlock-force GUIA_DA_BIBLIOTECA.md ) >/dev/null 2>&1; expect_rc 0 $? "unlock-force integrador"

echo "== rename de arquivo reservado por outro"
( cd "$WG" && bash $AG claim Game/Assets/Scripts/UI/Outro.cs ) >/dev/null 2>&1
( cd "$WB" && git mv Game/Assets/Scripts/UI/Outro.cs Game/Assets/Scripts/UI/Outro2.cs && git commit -qm mv ) >/dev/null 2>&1; expect_rc 1 $? "rename de arquivo alheio bloqueado"
( cd "$WB" && git reset -q --hard HEAD )

echo "== offline: commit usa copia local das reservas"
( cd "$WB" && git remote set-url origin "$T/nao-existe.git" && echo "o" >> Game/Assets/Scripts/UI/Painel.cs && git commit -qam off ) >/dev/null 2>&1; expect_rc 0 $? "commit offline com aviso"
( cd "$WB" && git remote set-url origin "$T/remote.git" )

echo "== ci-release libera so as reservas do branch que entrou"
( cd "$WG" && bash $AG claim Game/Assets/Scripts/UI/Painel.cs ) >/dev/null 2>&1
( cd B && bash $AG ci-release agent/gama/docs ) >/dev/null 2>&1; expect_rc 0 $? "ci-release"
( cd "$WB" && bash $AG status ) | grep -q gama && fail "reservas de gama ainda existem" || pass "reservas do branch liberadas pelo ci-release"

echo "== start --here (clone proprio, sem worktree) + done"
git clone -q "$T/remote.git" "$T/C"
( cd "$T/C" && bash $AG setup >/dev/null && bash $AG start delta tarefa --here ) >/dev/null 2>&1; expect_rc 0 $? "start --here"
[ "$(git -C "$T/C" branch --show-current)" = "agent/delta/tarefa" ] && pass "clone mudou para agent/delta/tarefa" || fail "branch --here"
[ ! -d "$T/C-wt" ] && pass "nenhum worktree criado no --here" || fail "worktree criado no --here"
( cd "$T/C" && bash $AG claim docs/novo.md >/dev/null && mkdir -p docs && echo novo > docs/novo.md && git add docs/novo.md && git commit -qm "[delta] novo" && bash $AG finish --no-pr ) >/dev/null 2>&1; expect_rc 0 $? "commit + finish no --here"
( cd "$T/I/repo" && git fetch -q origin && git checkout -q main && git reset -q --hard origin/main && git merge -q --no-ff -m "merge delta" origin/agent/delta/tarefa && AGENT_ROLE=integrator git push -q origin main ) >/dev/null 2>&1
( cd "$T/C" && bash $AG "done" ) >/dev/null 2>&1; expect_rc 0 $? "done no --here"
[ "$(git -C "$T/C" branch --show-current)" = "main" ] && pass "clone voltou para a main" || fail "clone nao voltou para a main"
[ ! -f "$T/C/.agent-id" ] && pass ".agent-id removido" || fail ".agent-id ficou"

echo "== task: nome do agente e nome da tarefa automaticos"
git clone -q "$T/remote.git" "$T/D"; git clone -q "$T/remote.git" "$T/E"
( cd "$T/D" && bash $AG setup ) >/dev/null 2>&1; ( cd "$T/E" && bash $AG setup ) >/dev/null 2>&1
ND="$T/nomeD"; NE="$T/nomeE"
( cd "$T/D" && AGENT_NAME_FILE="$ND" bash $AG task "Corrigir câmera do Khar Dun!" ) >/dev/null 2>&1; expect_rc 0 $? "task D"
nD="$(sed -n 's/^agent=//p' "$ND" 2>/dev/null)"
[ -n "$nD" ] && pass "D escolheu o proprio nome ($nD)" || fail "D sem nome"
bD="$(git -C "$T/D" branch --show-current)"
[ "$bD" = "agent/$nD/corrigir-camera-do-khar-dun" ] && pass "nome da tarefa gerado da descricao ($bD)" || fail "slug ($bD)"
git -C "$T/remote.git" cat-file -e "agent-locks:agents/$nD.agent" 2>/dev/null && pass "nome registrado no GitHub (agents/$nD.agent)" || fail "registro do nome"
[ "$(cd "$T/D" && AGENT_NAME_FILE="$ND" bash $AG name)" = "$nD" ] && pass "nome lembrado entre comandos" || fail "nome nao lembrado"
nE="$(cd "$T/E" && AGENT_NAME_FILE="$NE" bash $AG name 2>/dev/null)"
[ -n "$nE" ] && [ "$nE" != "$nD" ] && pass "E recebeu nome diferente ($nE)" || fail "E nome ($nE)"
( cd "$T/E" && AGENT_NAME_FILE="$NE" bash $AG name "$nD" ) >/dev/null 2>&1; expect_rc 2 $? "nome de outro agente recusado"
( cd "$T/D" && AGENT_NAME_FILE="$ND" bash $AG claim docs/d.md >/dev/null && mkdir -p docs && echo d > docs/d.md && git add docs/d.md && git commit -qm "[$nD] d" ) >/dev/null 2>&1; expect_rc 0 $? "D claim + commit"
( cd "$T/D" && AGENT_NAME_FILE="$ND" bash $AG task "outra coisa" ) >/dev/null 2>&1; expect_rc 4 $? "task recusa com tarefa ativa nao entregue"
( cd "$T/D" && AGENT_NAME_FILE="$ND" bash $AG finish --no-pr ) >/dev/null 2>&1; expect_rc 0 $? "finish D"
( cd "$T/I/repo" && git fetch -q origin && git checkout -q main && git reset -q --hard origin/main && git merge -q --no-ff -m "merge D" "origin/$bD" && AGENT_ROLE=integrator git push -q origin main ) >/dev/null 2>&1
( cd "$T/D" && AGENT_NAME_FILE="$ND" bash $AG task "Corrigir câmera do Khar Dun!" ) >/dev/null 2>&1; expect_rc 0 $? "proxima task limpa a anterior sozinho"
[ "$(git -C "$T/D" branch --show-current)" = "agent/$nD/corrigir-camera-do-khar-dun-2" ] && pass "descricao repetida vira -2 (sem sobrescrever)" || fail "slug -2 ($(git -C "$T/D" branch --show-current))"
( cd "$T/E" && bash $AG status ) | grep -q "docs/d.md" && fail "reserva da tarefa anterior ficou" || pass "reservas da tarefa anterior liberadas"
( cd "$T/D" && AGENT_NAME_FILE="$ND" bash $AG abandon ) >/dev/null 2>&1; expect_rc 0 $? "abandon"
[ "$(git -C "$T/D" branch --show-current)" = "main" ] && [ ! -f "$T/D/.agent-id" ] && pass "abandon volta para a main" || fail "abandon"
( cd "$T/D" && AGENT_NAME_FILE="$ND" bash $AG task "Nova tarefa depois do abandon" ) >/dev/null 2>&1; expect_rc 0 $? "task depois do abandon"

echo
echo "RESULTADO: $PASS passaram, $FAIL falharam"
echo "dir: $T"
[ $FAIL -eq 0 ]
