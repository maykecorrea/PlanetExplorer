#!/usr/bin/env bash
# Opcional (precisa ser ADMIN do repositorio): protege a main no GitHub.
# - exige Pull Request para entrar na main
# - exige o check "Reservas de arquivos" verde
# - exige branch atualizado com a main antes do merge (evita "merge cego")
# - proibe force-push e delete da main
# Uso: bash tools/agent/setup-github-protection.sh [owner/repo]
set -eu
REPO="${1:-$(gh repo view --json nameWithOwner -q .nameWithOwner)}"
echo "Protegendo main de $REPO ..."
gh api -X PUT "repos/$REPO/branches/main/protection" \
  -H "Accept: application/vnd.github+json" --input - <<'JSON'
{
  "required_status_checks": { "strict": true, "contexts": ["Reservas de arquivos"] },
  "enforce_admins": false,
  "required_pull_request_reviews": { "required_approving_review_count": 0 },
  "restrictions": null,
  "allow_force_pushes": false,
  "allow_deletions": false,
  "required_linear_history": false
}
JSON
echo "OK. Observacao: em repositorio PRIVADO no plano Free do GitHub, branch protection pode nao estar disponivel; os hooks locais + CI continuam valendo."
