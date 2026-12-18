#!/usr/bin/env sh
# Quick check that the gateway is up. Usage: scripts/smoke.sh [base-url]
BASE="${1:-http://localhost:8080}"
set -e
echo "live:  $(curl -fsS "$BASE/health/live")"
echo "ready: $(curl -fsS "$BASE/health/ready")"
echo "info:  $(curl -fsS "$BASE/info")"
echo "OK"
