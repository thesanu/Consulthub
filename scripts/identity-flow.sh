#!/usr/bin/env sh
# End-to-end check of the Identity service through the gateway.
# Run from the repo root while `docker compose up` is running.  Usage: scripts/identity-flow.sh [gateway-url]
# Reads the verification / reset links from the identity container log (no email provider needed).
BASE="${1:-http://localhost:8080}/api/identity"
EMAIL="flow$(date +%s)@example.com"
PASS='Passw0rd!234'
NEWPASS='BrandNewPassw0rd!9'
PASSED=0; FAILED=0

field() { sed -n "s/.*\"$1\":\"\([^\"]*\)\".*/\1/p"; }
code()  { curl -s -o /dev/null -w '%{http_code}' "$@"; }
check() { # name expected actual
  if [ "$2" = "$3" ]; then echo "  PASS  $1 ($3)"; PASSED=$((PASSED+1)); else echo "  FAIL  $1 (expected $2, got $3)"; FAILED=$((FAILED+1)); fi
}
json() { curl -s -X POST "$BASE$1" -H 'Content-Type: application/json' -d "$2"; }
status() { code -X POST "$BASE$1" -H 'Content-Type: application/json' -d "$2"; }
last_token() { docker compose logs identity 2>&1 | grep -o "$1?token=[A-Za-z0-9_-]*" | tail -1 | cut -d= -f2; }

echo "Using $EMAIL"
check "register"                      202 "$(status /auth/register "{\"email\":\"$EMAIL\",\"password\":\"$PASS\",\"fullName\":\"Flow Test\",\"role\":\"student\"}")"
check "login blocked before verify"   403 "$(status /auth/login "{\"email\":\"$EMAIL\",\"password\":\"$PASS\"}")"
sleep 1
TOKEN=$(last_token verify-email)
[ -n "$TOKEN" ] || { echo "  FAIL  could not find verification link in identity logs"; exit 1; }
check "verify email"                  200 "$(status /auth/verify-email "{\"token\":\"$TOKEN\"}")"
check "verify link is single-use"     400 "$(status /auth/verify-email "{\"token\":\"$TOKEN\"}")"

LOGIN=$(json /auth/login "{\"email\":\"$EMAIL\",\"password\":\"$PASS\"}")
ACCESS=$(echo "$LOGIN" | field accessToken); REFRESH=$(echo "$LOGIN" | field refreshToken)
check "login returns tokens"          yes "$([ -n "$ACCESS" ] && [ -n "$REFRESH" ] && echo yes || echo no)"
check "GET /me with token"            200 "$(code "$BASE/me" -H "Authorization: Bearer $ACCESS")"
check "GET /me without token"         401 "$(code "$BASE/me")"
check "core route needs a token"      401 "$(code "${BASE%/api/identity}/api/core/anything")"

ROT=$(json /auth/refresh "{\"refreshToken\":\"$REFRESH\"}")
REFRESH2=$(echo "$ROT" | field refreshToken)
check "refresh rotates token"         yes "$([ -n "$REFRESH2" ] && [ "$REFRESH2" != "$REFRESH" ] && echo yes || echo no)"
check "old refresh token rejected"    401 "$(status /auth/refresh "{\"refreshToken\":\"$REFRESH\"}")"
check "reuse revoked newest too"      401 "$(status /auth/refresh "{\"refreshToken\":\"$REFRESH2\"}")"

check "forgot password"               202 "$(status /auth/forgot-password "{\"email\":\"$EMAIL\"}")"
sleep 1
RESET=$(last_token reset-password)
check "reset password"                204 "$(status /auth/reset-password "{\"token\":\"$RESET\",\"newPassword\":\"$NEWPASS\"}")"
check "old password rejected"         401 "$(status /auth/login "{\"email\":\"$EMAIL\",\"password\":\"$PASS\"}")"
check "new password works"            200 "$(status /auth/login "{\"email\":\"$EMAIL\",\"password\":\"$NEWPASS\"}")"

echo "Auth rate limit (20/min per IP at the gateway): sending 25 bad logins..."
LAST=000; for i in $(seq 1 25); do LAST=$(status /auth/login "{\"email\":\"nobody@example.com\",\"password\":\"x\"}"); done
check "rate limit kicks in"           429 "$LAST"

echo; echo "Passed: $PASSED  Failed: $FAILED"
[ "$FAILED" -eq 0 ]
