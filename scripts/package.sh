#!/usr/bin/env sh
# Create a clean source zip (no bin/obj/node_modules/dist/.git/.env). Usage: scripts/package.sh [out.zip]
OUT="${1:-../consulthub.zip}"
cd "$(dirname "$0")/.."
zip -rq "$OUT" . -x '*/bin/*' '*/obj/*' '*/node_modules/*' '*/dist/*' '*/.next/*' '.git/*' '.env' '*.zip'
echo "Wrote $OUT"
