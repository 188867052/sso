#!/usr/bin/env bash
# SSO 非交互部署（Git Bash / CI），密码来自 DEPLOY_PASS，不写入仓库。
set -Eeuo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SERVER="${DEPLOY_SERVER:-122.51.32.81}"
REMOTE_USER="${DEPLOY_USER:-root}"
SSH_PORT="${DEPLOY_SSH_PORT:-22}"
HTTP_PORT="${DEPLOY_HTTP_PORT:-8083}"
RELEASE_ID="$(date -u +%Y%m%dT%H%M%SZ)"
ARCHIVE="/tmp/sso-${RELEASE_ID}.tar.gz"
PUBLISH_DIR="$ROOT/artifacts/linux-x64"
DEPLOY_DIR="$ROOT/deploy"
TARGET="${REMOTE_USER}@${SERVER}"
SSH_OPTS=(-o StrictHostKeyChecking=yes -o ConnectTimeout=20)
ASKPASS=""

cleanup() {
  if [ -n "$ASKPASS" ] && [ -f "$ASKPASS" ]; then rm -f "$ASKPASS" || true; fi
  if [ -f "$ARCHIVE" ]; then rm -f "$ARCHIVE" || true; fi
}
trap cleanup EXIT

for tool in npm dotnet ssh scp tar curl; do
  command -v "$tool" >/dev/null 2>&1 || { echo "Missing command: $tool" >&2; exit 1; }
done

if [ -n "${DEPLOY_PASS:-}" ]; then
  export DEPLOY_PASS
  ASKPASS="/tmp/sso-askpass-$$"
  printf '#!/bin/sh\nprintf "%%s" "$DEPLOY_PASS"\n' > "$ASKPASS"
  chmod 700 "$ASKPASS"
  export SSH_ASKPASS="$ASKPASS"
  export SSH_ASKPASS_REQUIRE=force
  export DISPLAY="${DISPLAY:-:0}"
fi

echo "==> Build frontend"
(cd "$ROOT/frontend" && npm install --no-audit --no-fund && npm run build)

echo "==> Publish self-contained linux-x64 API"
dotnet publish "$ROOT/backend/api/api.csproj" -c Release -r linux-x64 --self-contained true -o "$PUBLISH_DIR"

if [ ! -f "$PUBLISH_DIR/sso" ] || [ ! -f "$PUBLISH_DIR/wwwroot/index.html" ]; then
  echo "Publish output is missing the API executable or frontend files." >&2
  exit 1
fi

echo "==> Archive $RELEASE_ID"
tar -czf "$ARCHIVE" -C "$PUBLISH_DIR" .

echo "==> Upload to $TARGET"
scp -P "$SSH_PORT" "${SSH_OPTS[@]}" "$ARCHIVE" "$DEPLOY_DIR/install-server.sh" "$DEPLOY_DIR/sso.service" "$TARGET:/tmp/"

echo "==> Install and restart sso.service"
ssh -p "$SSH_PORT" "${SSH_OPTS[@]}" "$TARGET" "bash /tmp/install-server.sh /tmp/$(basename "$ARCHIVE") $RELEASE_ID $HTTP_PORT"

echo "==> Remote health check"
curl --fail --silent "http://$SERVER:$HTTP_PORT/api/health" && echo

echo "Deployment complete: http://$SERVER:$HTTP_PORT"
