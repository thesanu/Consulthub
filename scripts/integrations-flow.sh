#!/usr/bin/env sh
# End-to-end check of the integrations layer through the gateway: notifications, phone OTP, knowledge base, plan-gated
# features, breached-password check, admin integration status. Run from the repo root while `docker compose up` is running.
# Works with no external keys (demo AI, logged OTP, in-app notifications). Needs internet for the breached-password check.
# Usage: scripts/integrations-flow.sh [gateway-url]
GW="${1:-http://localhost:8080}"
ID="$GW/api/identity"; CORE="$GW/api/core"; AI="$GW/api/ai"; NOTIFY="$GW/api/notifications"
ADMIN_EMAIL="${ADMIN_EMAIL:-$(grep '^SEED_ADMIN_EMAIL=' .env 2>/dev/null | cut -d= -f2- | tr -d '\r')}"
ADMIN_PASSWORD="${ADMIN_PASSWORD:-$(grep '^SEED_ADMIN_PASSWORD=' .env 2>/dev/null | cut -d= -f2- | tr -d '\r')}"
EMAIL="integ$(date +%s)@example.com"; PASS='Passw0rd!234'
PHONE="9$(date +%s | tail -c 10 | head -c 9)"
PASSED=0; FAILED=0

field() { sed -n "s/.*\"$1\":\"\([^\"]*\)\".*/\1/p"; }
check() { if [ "$2" = "$3" ]; then echo "  PASS  $1 ($3)"; PASSED=$((PASSED+1)); else echo "  FAIL  $1 (expected $2, got $3)"; FAILED=$((FAILED+1)); fi; }
has()   { case "$2" in *"$1"*) echo yes;; *) echo no;; esac; }
req()   { m=$1; u=$2; t=$3; b=$4
  if [ -n "$b" ]; then curl -s -m 60 -w '\n%{http_code}' -X "$m" "$u" -H "Authorization: Bearer $t" -H 'Content-Type: application/json' -d "$b"
  else curl -s -m 60 -w '\n%{http_code}' -X "$m" "$u" -H "Authorization: Bearer $t"; fi; }
code() { echo "$1" | tail -n 1; }
body() { echo "$1" | sed '$d'; }
last_token() { docker compose logs identity 2>&1 | grep -o "$1?token=[A-Za-z0-9_-]*" | tail -1 | cut -d= -f2; }
last_otp() { docker compose logs identity 2>&1 | grep -o 'OTP (not sent[^:]*: [0-9]*\|Code":"[0-9]*' | grep -o '[0-9]\{6\}' | tail -1; }

echo "== Sign up and admin login"
curl -s -o /dev/null -X POST "$ID/auth/register" -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\",\"password\":\"$PASS\",\"fullName\":\"Integration Test\",\"role\":\"student\"}"
sleep 1; T=$(last_token verify-email)
curl -s -o /dev/null -X POST "$ID/auth/verify-email" -H 'Content-Type: application/json' -d "{\"token\":\"$T\"}"
U=$(curl -s -X POST "$ID/auth/login" -H 'Content-Type: application/json' -d "{\"email\":\"$EMAIL\",\"password\":\"$PASS\"}" | field accessToken)
A=$(curl -s -X POST "$ID/auth/login" -H 'Content-Type: application/json' -d "{\"email\":\"$ADMIN_EMAIL\",\"password\":\"$ADMIN_PASSWORD\"}" | field accessToken)
check "user signed in" yes "$([ -n "$U" ] && echo yes || echo no)"; check "admin signed in" yes "$([ -n "$A" ] && echo yes || echo no)"

echo "== Security"
R=$(req POST $ID/auth/register "" '{"email":"weak'$$'@example.com","password":"password123","fullName":"Weak Pass"}')
check "breached password refused (needs internet)" yes "$(has password_breached "$(body "$R")")"
check "internal notify endpoint is blocked" yes "$(c=$(curl -s -o /dev/null -w '%{http_code}' -X POST $NOTIFY/internal/notify); [ "$c" = 401 ] || [ "$c" = 403 ] && echo yes || echo "no($c)")"
check "notifications need a token" 401 "$(curl -s -o /dev/null -w '%{http_code}' $NOTIFY)"

echo "== Notifications"
sleep 2
R=$(req GET $NOTIFY "$U"); check "welcome notification arrived after verification" yes "$(has 'Welcome to ConsultHub' "$(body "$R")")"
R=$(req POST $NOTIFY/test "$U" '{}'); check "test notification accepted" 202 "$(code "$R")"
sleep 3
R=$(req GET $NOTIFY "$U"); check "test notification in the inbox" yes "$(has 'Test notification' "$(body "$R")")"
NID=$(body "$R" | grep -o '"id":"[^"]*"' | head -1 | cut -d'"' -f4)
R=$(req POST $NOTIFY/$NID/read "$U" '{}'); check "mark as read" 204 "$(code "$R")"
R=$(req POST $NOTIFY/read-all "$U" '{}'); check "mark all read" 204 "$(code "$R")"
R=$(req PUT $NOTIFY/preferences "$U" '{"email":true,"sms":false,"push":true,"whatsApp":false}'); check "save preferences" 200 "$(code "$R")"

echo "== Phone OTP (code is read from the identity log when MSG91 is not configured)"
R=$(req POST $ID/me/phone/send "$U" "{\"phone\":\"$PHONE\"}"); check "send verification code" 202 "$(code "$R")"
sleep 1; OTP=$(last_otp)
if [ -z "$OTP" ]; then OTP=000000; echo "  note  no logged code found (MSG91 configured?). Enter the SMS code manually in the app instead."; fi
R=$(req POST $ID/me/phone/verify "$U" "{\"phone\":\"$PHONE\",\"otp\":\"$OTP\"}"); check "phone verified" 200 "$(code "$R")"
R=$(req POST $ID/me/phone/send "$U" "{\"phone\":\"$PHONE\"}"); check "second code too soon is throttled" 429 "$(code "$R")"
echo "  ...waiting 31 seconds for the resend window"; sleep 31
R=$(req POST $ID/auth/phone/send "" "{\"phone\":\"$PHONE\"}"); check "phone sign-in code requested" 202 "$(code "$R")"
sleep 1; OTP=$(last_otp)
R=$(req POST $ID/auth/phone/login "" "{\"phone\":\"$PHONE\",\"otp\":\"$OTP\"}"); check "sign in with phone" 200 "$(code "$R")"
R=$(req POST $ID/auth/phone/login "" "{\"phone\":\"$PHONE\",\"otp\":\"111111\"}"); check "wrong code refused" 401 "$(code "$R")"

echo "== Knowledge base"
R=$(req POST $AI/admin/knowledge "$A" '{"title":"Engineering branches","consultantId":"student","text":"After Class 12 with PCM, popular engineering branches include Computer Science, Electronics, Mechanical and Civil. Entrance exams include JEE Main and state CETs."}'); check "admin adds a document" 200 "$(code "$R")"; DOC=$(body "$R" | field id)
R=$(req GET $AI/admin/knowledge "$A"); check "document is listed" yes "$(has 'Engineering branches' "$(body "$R")")"
R=$(req GET $AI/admin/knowledge "$U"); check "regular users cannot read the knowledge base admin" 403 "$(code "$R")"
R=$(req DELETE $AI/admin/knowledge/$DOC "$A"); check "admin deletes it" 204 "$(code "$R")"

echo "== Plan-gated features (free plan)"
for t in terms privacy ai_processing; do req POST $CORE/consents "$U" "{\"type\":\"$t\",\"granted\":true}" > /dev/null; done
R=$(req POST $AI/conversations "$U" '{"consultantId":"career","intake":{"stage":"College student","education":"BCom","interests":"Finance","goal":"Pick a path"}}'); CONV=$(body "$R" | field id)
R=$(req POST $AI/conversations/$CONV/messages "$U" '{"content":"What is new in the job market?","research":true}'); check "web research needs a paid plan" yes "$(has research_not_in_plan "$(body "$R")")"
R=$(req GET $AI/voice/status "$U"); check "voice status endpoint" 200 "$(code "$R")"
R=$(curl -s -m 30 -w '\n%{http_code}' -X POST $AI/voice/transcribe -H "Authorization: Bearer $U" -H 'Content-Type: audio/webm' --data-binary 'x'); check "voice needs a paid plan" 402 "$(code "$R")"

echo "== Admin: integrations status"
R=$(req GET $CORE/admin/integrations "$A"); check "admin integrations list" 200 "$(code "$R")"
check "list includes Anthropic and Razorpay" yes "$([ "$(has '"id":"anthropic"' "$(body "$R")")" = yes ] && [ "$(has '"id":"razorpay"' "$(body "$R")")" = yes ] && echo yes || echo no)"
R=$(req GET $CORE/admin/integrations "$U"); check "regular users cannot see it" 403 "$(code "$R")"

echo; echo "Passed: $PASSED  Failed: $FAILED"
[ "$FAILED" -eq 0 ]
