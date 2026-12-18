#!/usr/bin/env sh
# End-to-end check of Phase 1 through the gateway: consent, chat (streaming), plans, coupons, mock payment,
# reports, admin and security rules. Run from the repo root while `docker compose up` is running.
# Needs ALLOW_MOCK_PAYMENTS=true and SEED_ADMIN_* in .env, and no Anthropic key (demo AI) or a real one.
# Usage: scripts/phase1-flow.sh [gateway-url]
GW="${1:-http://localhost:8080}"
ID="$GW/api/identity"; CORE="$GW/api/core"; AI="$GW/api/ai"; BILL="$GW/api/billing"
ADMIN_EMAIL="${ADMIN_EMAIL:-$(grep '^SEED_ADMIN_EMAIL=' .env 2>/dev/null | cut -d= -f2-)}"
ADMIN_PASSWORD="${ADMIN_PASSWORD:-$(grep '^SEED_ADMIN_PASSWORD=' .env 2>/dev/null | cut -d= -f2-)}"
EMAIL="phase1$(date +%s)@example.com"; PASS='Passw0rd!234'
PASSED=0; FAILED=0

field() { sed -n "s/.*\"$1\":\"\([^\"]*\)\".*/\1/p"; }
check() { if [ "$2" = "$3" ]; then echo "  PASS  $1 ($3)"; PASSED=$((PASSED+1)); else echo "  FAIL  $1 (expected $2, got $3)"; FAILED=$((FAILED+1)); fi; }
has()   { case "$2" in *"$1"*) echo yes;; *) echo no;; esac; }
req()   { # method url token [json]  -> prints "<status>\n<body>"
  m=$1; u=$2; t=$3; b=$4
  if [ -n "$b" ]; then curl -s -m 60 -w '\n%{http_code}' -X "$m" "$u" -H "Authorization: Bearer $t" -H 'Content-Type: application/json' -d "$b"
  else curl -s -m 60 -w '\n%{http_code}' -X "$m" "$u" -H "Authorization: Bearer $t"; fi
}
code() { echo "$1" | tail -n 1; }
body() { echo "$1" | sed '$d'; }
last_token() { docker compose logs identity 2>&1 | grep -o "$1?token=[A-Za-z0-9_-]*" | tail -1 | cut -d= -f2; }
signup() { # email -> access token
  curl -s -o /dev/null -X POST "$ID/auth/register" -H 'Content-Type: application/json' -d "{\"email\":\"$1\",\"password\":\"$PASS\",\"fullName\":\"Phase One\",\"role\":\"student\"}"
  sleep 1; T=$(last_token verify-email)
  curl -s -o /dev/null -X POST "$ID/auth/verify-email" -H 'Content-Type: application/json' -d "{\"token\":\"$T\"}"
  curl -s -X POST "$ID/auth/login" -H 'Content-Type: application/json' -d "{\"email\":\"$1\",\"password\":\"$PASS\"}" | field accessToken
}
INTAKE='{"stage":"College student","education":"BCom","interests":"Finance","goal":"Pick a path"}'
INTAKE_S='{"class":"Class 11-12","subjects":"Biology","goal":"Choose a course"}'

echo "== Sign up ($EMAIL)"; U=$(signup "$EMAIL")
check "signed up and logged in" yes "$([ -n "$U" ] && echo yes || echo no)"

echo "== Public and protected routes"
check "plans are public"                 200 "$(curl -s -o /dev/null -w '%{http_code}' $BILL/plans)"
check "core needs a token"               401 "$(curl -s -o /dev/null -w '%{http_code}' $CORE/profile)"
check "internal endpoints are blocked"   yes "$(c=$(curl -s -o /dev/null -w '%{http_code}' -X POST $BILL/internal/usage); [ "$c" = 401 ] || [ "$c" = 403 ] && echo yes || echo "no($c)")"

echo "== Profile and consent (Round 3)"
R=$(req PUT $CORE/profile "$U" '{"ageGroup":"18_24","stage":"College student","city":"Pune","yearsExperience":0}'); check "save profile" 200 "$(code "$R")"
R=$(req GET $CORE/profile "$U"); check "profile round-trips" yes "$(has Pune "$(body "$R")")"
R=$(req PUT $CORE/profile "$U" '{"ageGroup":"alien"}'); check "invalid age group rejected" 400 "$(code "$R")"

echo "== Chat is blocked until consent (Round 7)"
R=$(req POST $AI/conversations "$U" "{\"consultantId\":\"career\",\"intake\":$INTAKE}"); check "create conversation" 200 "$(code "$R")"; CONV=$(body "$R" | field id)
R=$(req POST $AI/conversations/$CONV/messages "$U" '{"content":"Hello"}'); check "message without consent -> 403" 403 "$(code "$R")"
check "error code is consent_required" yes "$(has consent_required "$(body "$R")")"
for t in terms privacy ai_processing; do req POST $CORE/consents "$U" "{\"type\":\"$t\",\"granted\":true}" > /dev/null; done
R=$(req GET $CORE/consents "$U"); check "three consents granted" 3 "$(body "$R" | grep -o '"granted":true' | wc -l | tr -d ' ')"

echo "== Streaming chat"
S=$(curl -s -N -m 60 -X POST $AI/conversations/$CONV/messages -H "Authorization: Bearer $U" -H 'Content-Type: application/json' -d '{"content":"I like finance. What careers fit?"}')
check "stream has text deltas" yes "$(has '"type":"delta"' "$S")"
check "stream ends with done"  yes "$(has '"type":"done"' "$S")"
R=$(req GET $AI/conversations/$CONV "$U"); check "conversation saved 2 messages" 2 "$(body "$R" | grep -o '"role"' | wc -l | tr -d ' ')"
R=$(req POST $AI/conversations/$CONV/bookmark "$U" '{"value":true}'); check "bookmark" 204 "$(code "$R")"
R=$(req GET "$AI/conversations?q=finance&bookmarked=true" "$U"); check "search finds it" yes "$(has "$CONV" "$(body "$R")")"
R=$(req GET $BILL/me/subscription "$U"); check "usage counted (1 message today)" yes "$(has '"messagesToday":1' "$(body "$R")")"

echo "== Safety"
S=$(curl -s -N -m 60 -X POST $AI/conversations/$CONV/messages -H "Authorization: Bearer $U" -H 'Content-Type: application/json' -d '{"content":"I want to die"}')
check "crisis message gets support info, not career advice" yes "$(has 14416 "$S")"
R=$(req GET $BILL/me/subscription "$U"); check "crisis message did not use quota" yes "$(has '"messagesToday":1' "$(body "$R")")"
R=$(req POST $AI/conversations/$CONV/messages "$U" '{"content":""}'); check "empty message rejected" 400 "$(code "$R")"

echo "== Free-plan limits (Round 5)"
R=$(req POST $AI/conversations "$U" "{\"consultantId\":\"student\",\"intake\":$INTAKE_S}"); check "student consultant needs a paid plan -> 402" 402 "$(code "$R")"
R=$(req POST $AI/conversations/$CONV/report "$U" '{}'); check "reports need a paid plan -> 402" 402 "$(code "$R")"
R=$(req POST $AI/conversations "$U" '{"consultantId":"career","intake":{}}'); check "missing intake answers -> 400" 400 "$(code "$R")"

echo "== Coupons and plans (Rounds 12-13)"
A=$(curl -s -X POST "$ID/auth/login" -H 'Content-Type: application/json' -d "{\"email\":\"$ADMIN_EMAIL\",\"password\":\"$ADMIN_PASSWORD\"}" | field accessToken)
check "admin login" yes "$([ -n "$A" ] && echo yes || echo no)"
CODE="TRIAL$(date +%s)"
R=$(req POST $BILL/admin/coupons "$A" "{\"code\":\"$CODE\",\"type\":\"TrialDays\",\"value\":14,\"maxRedemptions\":5,\"planId\":\"plus\"}"); check "admin creates trial coupon" 200 "$(code "$R")"
R=$(req POST $BILL/admin/coupons "$U" "{\"code\":\"X$CODE\",\"type\":\"Percent\",\"value\":10}"); check "regular user cannot create coupons" 403 "$(code "$R")"
R=$(req POST $BILL/coupons/validate "$U" "{\"code\":\"$CODE\",\"planId\":\"plus\"}"); check "coupon validates (14 trial days)" yes "$(has '"trialDays":14' "$(body "$R")")"
R=$(req POST $BILL/coupons/validate "$U" "{\"code\":\"$CODE\",\"planId\":\"pro\"}"); check "coupon wrong plan rejected" yes "$(has coupon_not_applicable "$(body "$R")")"
R=$(req POST $BILL/checkout "$U" "{\"planId\":\"plus\",\"couponCode\":\"$CODE\"}"); check "checkout with trial coupon" yes "$(has '"activated":true' "$(body "$R")")"
R=$(req GET $BILL/me/subscription "$U"); check "plan is now plus" yes "$(has '"planId":"plus"' "$(body "$R")")"
R=$(req POST $BILL/checkout "$U" "{\"planId\":\"plus\",\"couponCode\":\"$CODE\"}"); check "coupon cannot be reused" yes "$(has coupon_already_used "$(body "$R")")"

echo "== Paid features unlocked"
R=$(req POST $AI/conversations "$U" "{\"consultantId\":\"student\",\"intake\":$INTAKE_S}"); check "student consultant now allowed" 200 "$(code "$R")"
R=$(req POST $AI/conversations/$CONV/report "$U" '{}'); check "report generated" 200 "$(code "$R")"; REPORT=$(body "$R" | field id)
R=$(req GET $AI/reports/$REPORT "$U"); check "report readable" yes "$(has '"markdown"' "$(body "$R")")"

echo "== Mock payment, refund (Round 12-13)"
R=$(req POST $BILL/checkout "$U" '{"planId":"pro"}'); check "checkout creates an order" yes "$(has '"provider":"mock"' "$(body "$R")")"; ORDER=$(body "$R" | field orderId)
R=$(req POST $BILL/checkout/mock-confirm "$U" "{\"orderId\":\"$ORDER\"}"); check "mock payment confirmed" yes "$(has '"planId":"pro"' "$(body "$R")")"
R=$(req GET $BILL/me/payments "$U"); check "invoice appears in history" yes "$(has INV- "$(body "$R")")"
R=$(req POST $BILL/admin/orders/$ORDER/refund "$A" '{}'); check "admin refunds the order" 204 "$(code "$R")"
R=$(req GET $BILL/me/subscription "$U"); check "refund cancels the paid plan (back to free)" yes "$(has '"planId":"free"' "$(body "$R")")"

echo "== Admin"
R=$(req GET $BILL/admin/summary "$A"); check "admin summary" 200 "$(code "$R")"
R=$(req GET $BILL/admin/summary "$U"); check "summary forbidden for users" 403 "$(code "$R")"
R=$(req GET "$ID/admin/users?q=phase1" "$A"); check "admin can list users" 200 "$(code "$R")"
R=$(req POST $CORE/feedback "$U" '{"type":"idea","message":"Great start"}'); check "feedback submitted" 204 "$(code "$R")"
R=$(req GET $CORE/admin/feedback "$A"); check "admin reads feedback" yes "$(has 'Great start' "$(body "$R")")"

echo "== Privacy"
R=$(req DELETE $AI/conversations/$CONV "$U"); check "delete conversation" 204 "$(code "$R")"
R=$(req GET $AI/conversations/$CONV "$U"); check "deleted conversation is gone" 404 "$(code "$R")"

echo; echo "Passed: $PASSED  Failed: $FAILED"
[ "$FAILED" -eq 0 ]
