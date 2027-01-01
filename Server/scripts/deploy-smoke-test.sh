#!/usr/bin/env bash
# Planet Discover post-deploy smoke test (REST, auth guards, SSE headers, PvP WS upgrade).
# Usage: ./Server/scripts/deploy-smoke-test.sh [BASE_URL]
# Optional env: BEARER_TOKEN (never hardcoded or printed).
set -euo pipefail

BASE_URL="${1:-http://127.0.0.1:4180}"
BASE_URL="${BASE_URL%/}"
TOKEN="${BEARER_TOKEN:-}"

PASSED=0
FAILED=0

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

pass() {
  PASSED=$((PASSED + 1))
  printf '[PASS] %s\n' "$1"
}

fail() {
  FAILED=$((FAILED + 1))
  printf '[FAIL] %s\n' "$1" >&2
}

check_get_json_ok() {
  local path="$1"
  local body_file="$TMP_DIR/body.json"
  local status

  if ! status="$(curl -sS -o "$body_file" -w '%{http_code}' --max-time 10 "${BASE_URL}${path}")"; then
    fail "GET ${path} -> curl error"
    return
  fi

  if [[ "$status" == "200" ]] && grep -Eq '"ok"[[:space:]]*:[[:space:]]*true' "$body_file"; then
    pass "GET ${path} -> 200 ok:true"
  else
    fail "GET ${path} -> expected 200 with ok:true (got HTTP ${status})"
  fi
}

check_get_status() {
  local path="$1"
  local expected="$2"
  local label="$3"
  local status

  if ! status="$(curl -sS -o /dev/null -w '%{http_code}' --max-time 10 "${BASE_URL}${path}")"; then
    fail "${label} -> curl error"
    return
  fi

  if [[ "$status" == "$expected" ]]; then
    pass "${label} -> ${status}"
  else
    fail "${label} -> expected ${expected} (got HTTP ${status})"
  fi
}

generate_ws_key() {
  if command -v node >/dev/null 2>&1; then
    node -e "process.stdout.write(require('node:crypto').randomBytes(16).toString('base64'))"
    return
  fi
  if [[ -r /dev/urandom ]]; then
    head -c 16 /dev/urandom | base64 | tr -d '\n'
    return
  fi
  printf '%s' "dGhlIHNhbXBsZSBub25jZQ=="
}

check_ws_unauth_401() {
  local hdr_file="$TMP_DIR/ws_headers.txt"
  local ws_key
  local curl_rc=0
  local status_line
  local status=""

  ws_key="$(generate_ws_key)"

  curl --http1.1 -sS -o /dev/null -D "$hdr_file" --max-time 5 \
    -H "Connection: Upgrade" \
    -H "Upgrade: websocket" \
    -H "Sec-WebSocket-Version: 13" \
    -H "Sec-WebSocket-Key: ${ws_key}" \
    "${BASE_URL}/ws/pvp" >/dev/null 2>&1 || curl_rc=$?

  status_line="$(head -n 1 "$hdr_file" 2>/dev/null | tr -d '\r' || true)"
  if [[ "$status_line" =~ ^HTTP/[0-9.]+[[:space:]]+([0-9]{3}) ]]; then
    status="${BASH_REMATCH[1]}"
  fi

  if [[ "$status" == "401" ]]; then
    pass "WS /ws/pvp (no token) -> 401"
  else
    fail "WS /ws/pvp (no token) -> expected 401 (got '${status:-none}', curl rc=${curl_rc})"
  fi
}

check_sse_auth_headers() {
  local hdr_file="$TMP_DIR/sse_headers.txt"
  local curl_rc=0
  local status_line
  local status=""
  local content_type=""

  # SSE connections remain open, so curl timeout exit code 28 is expected once headers arrive.
  curl --http1.1 --no-buffer -sS -o /dev/null -D "$hdr_file" --max-time 3 \
    -H "Accept: text/event-stream" \
    -H "Authorization: Bearer ${TOKEN}" \
    "${BASE_URL}/api/market/stream" >/dev/null 2>&1 || curl_rc=$?

  if [[ "$curl_rc" -ne 0 && "$curl_rc" -ne 28 ]]; then
    fail "GET /api/market/stream (Bearer) -> curl error (rc=${curl_rc})"
    return
  fi

  status_line="$(head -n 1 "$hdr_file" 2>/dev/null | tr -d '\r' || true)"
  if [[ "$status_line" =~ ^HTTP/[0-9.]+[[:space:]]+([0-9]{3}) ]]; then
    status="${BASH_REMATCH[1]}"
  fi
  content_type="$(grep -i '^content-type:' "$hdr_file" 2>/dev/null | tail -n 1 | tr -d '\r' || true)"

  if [[ "$status" == "200" ]] && printf '%s' "$content_type" | grep -qi 'text/event-stream'; then
    pass "GET /api/market/stream (Bearer) -> 200 text/event-stream"
  else
    fail "GET /api/market/stream (Bearer) -> expected 200 text/event-stream (got HTTP '${status:-none}', '${content_type:-none}')"
  fi
}

check_voice_profiles() {
  local body_file="$TMP_DIR/voice_profiles.json"
  local status

  if ! status="$(curl -sS -o "$body_file" -w '%{http_code}' --max-time 10 "${BASE_URL}/api/voice/profiles")"; then
    printf '[WARN] GET /api/voice/profiles -> curl error (non-fatal)\n'
    return
  fi

  if [[ "$status" != "200" ]] || ! grep -Eq '"ok"[[:space:]]*:[[:space:]]*true' "$body_file"; then
    printf '[WARN] GET /api/voice/profiles -> HTTP %s or missing ok:true (non-fatal)\n' "$status"
    return
  fi

  if grep -Eq '"configured"[[:space:]]*:[[:space:]]*true' "$body_file"; then
    pass "GET /api/voice/profiles -> 200 ok:true configured=true"
  elif grep -Eq '"configured"[[:space:]]*:[[:space:]]*false' "$body_file"; then
    printf '[WARN] GET /api/voice/profiles -> configured=false (ElevenLabs voice synthesis is not configured on VPS)\n'
  else
    printf '[WARN] GET /api/voice/profiles -> 200 ok:true configured=unknown (non-fatal)\n'
  fi
}

printf 'Planet Discover deploy smoke test: %s\n' "$BASE_URL"

check_get_json_ok "/api/market/listings"
check_get_json_ok "/api/market/auctions"
check_get_json_ok "/api/market/buy-orders"
check_get_status "/api/market/my" "401" "GET /api/market/my (no token)"
check_get_status "/api/market/stream" "401" "GET /api/market/stream (no token)"
check_ws_unauth_401
check_get_json_ok "/api/pvp/leaderboard"
check_voice_profiles

if [[ -n "$TOKEN" ]]; then
  check_sse_auth_headers
else
  printf '[SKIP] GET /api/market/stream (Bearer) -> BEARER_TOKEN not set\n'
fi

printf 'Summary: %d passed, %d failed\n' "$PASSED" "$FAILED"
if [[ "$FAILED" -gt 0 ]]; then
  exit 1
fi
exit 0
