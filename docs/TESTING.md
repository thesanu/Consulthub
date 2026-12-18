# Testing guide (Phase 1: Rounds 1-15)

Work through these in order. Each step says what you should see. If something differs, send Claude the step number and the
error text (copy the full message): that is enough to fix it.

> Important: the backend (Identity, Core, Billing, AI, Gateway) and Docker were written in an environment that could not
> download NuGet packages or run Docker, so they have **not been compiled or run yet**. Steps 1-4 are the first real test.
> Expect to send back a few build errors; that is normal for this much new code.

## 0. Prerequisites
- .NET 8 SDK (`dotnet --version` shows 8.0.x), Node 20+ (22 recommended), Docker Desktop, a terminal that runs `.sh` scripts
  (macOS, Linux, WSL or Git Bash).
- Repo root = the folder with `ConsultHub.sln`.

## 1. Build the backend
```sh
dotnet build ConsultHub.sln
```
Expect `Build succeeded`, 0 errors (first run downloads NuGet packages).

## 2. Automated backend tests (162 tests, no Docker needed)
```sh
dotnet test ConsultHub.sln
```
Expect `Failed: 0, Passed: 162`.

| Project | Tests | Covers |
|---|---|---|
| ConsultHub.Logic.Tests | 111 | plan limits (incl. voice), coupons, Razorpay signatures, Claude and OpenAI stream parsers, Tavily/Deepgram parsing, RAG chunking and similarity, breached-password check, phone numbers, notification templates, integration catalog, safety filter, consultants, cost estimates |
| ConsultHub.Identity.Tests | 51 | sign-up/verify, lockout, rotating refresh tokens, reset, Google/Apple/Facebook (fakes), phone OTP (verify, login, throttle, uniqueness), breached passwords, Turnstile, welcome notification, internal contact lookup, admin role/disable |

The 56 Logic tests were also run in the authoring environment (all passed) using a stand-in for xUnit.

## 3. Web app checks
```sh
cd web
npm install
npm run lint     # expect: No ESLint warnings or errors
npm run build    # expect: Compiled successfully, 19 routes listed
```
Both were run in the authoring environment and passed. The web proxy (cookies, token refresh, streaming) was also tested against a
fake gateway: sign-in sets httpOnly cookies and returns no tokens, five parallel requests with an expired token cause exactly one
refresh, bad refresh tokens get 401, streaming passes through.

## 4. Run everything and test end to end
```sh
cp .env.example .env
#  edit .env:
#    JWT_SIGNING_KEY=...        openssl rand -base64 48
#    INTERNAL_API_KEY=...       openssl rand -base64 32
#    SEED_ADMIN_PASSWORD=...    10+ characters with letters and numbers
#  leave ANTHROPIC_API_KEY and RAZORPAY_* empty to test in demo mode, keep ALLOW_MOCK_PAYMENTS=true
docker compose up --build -d
docker compose ps            # all services "healthy" (first start takes a few minutes)
scripts/smoke.sh             # gateway live / ready / info
scripts/identity-flow.sh     # 16 checks: auth through the gateway
scripts/phase1-flow.sh       # about 55 checks: consent, chat, plans, coupons, payments, reports, admin, privacy
scripts/integrations-flow.sh # about 30 checks: notifications, phone OTP, knowledge base, plan-gated features, security, admin integrations
```
Expect `Failed: 0` from both flow scripts. (`identity-flow.sh` ends with a rate-limit test; wait a minute before running
`phase1-flow.sh` so you are not rate limited.)

`phase1-flow.sh` proves, through the real gateway and databases:
- consent is required before chat, and the profile validates input,
- chat streams word by word, is saved, searchable and bookmarkable, and counts toward the daily limit,
- a crisis message ("I want to die") gets a caring answer with a helpline and is **not** sent to the AI or counted,
- the free plan blocks paid consultants and reports (HTTP 402); a trial coupon unlocks them,
- coupons: wrong plan, reuse and non-admin creation are refused,
- mock payment, invoice numbers, admin refund, admin summary, admin-only routes,
- internal service endpoints cannot be reached from outside,
- deleting a conversation removes it.

## 5. Try the web app by hand
Open http://localhost:3000.
1. **Register** (student) -> the verification link is printed in `docker compose logs identity` (no email provider needed). Open it, sign in.
2. **Settings** -> accept the three required consents; fill your profile.
3. **Dashboard** -> choose *Career Guide* -> answer the questions -> chat. Replies stream in (demo text unless you set `ANTHROPIC_API_KEY`).
4. Type "I want to die" in a chat to see the safety response (then continue normally).
5. Free plan: *Student Guide* shows **Upgrade**. **Plans** -> pick Plus -> press **Choose** -> **Confirm test payment** (mock mode).
6. In a chat with at least one reply press **Create my report** -> **Print / Save as PDF**.
7. Sign in as the seeded admin -> **Admin** tab: overview, users (change roles, disable), plans (edit limits and prices), coupons, orders (refund), feedback.

## 6. Real AI (optional)
Put your key in `.env` as `ANTHROPIC_API_KEY=...`, then `docker compose up -d ai`. The AI log no longer shows the DEMO warning. Watch the
*Admin -> Overview* "Est. AI cost" after chatting. Model names live in the plan entitlements (Admin -> Plans).

## 7. Real payments (optional)
1. Razorpay dashboard (test mode) -> copy Key Id and Key Secret into `.env` (`RAZORPAY_KEY_ID`, `RAZORPAY_KEY_SECRET`).
2. Settings -> Webhooks -> URL `https://<your public host>/api/billing/webhooks/razorpay`, event `payment.captured`, secret -> `RAZORPAY_WEBHOOK_SECRET`.
   (Locally, use a tunnel such as ngrok. The browser flow works without the webhook; the webhook is the safety net.)
3. Set `ALLOW_MOCK_PAYMENTS=false`, `docker compose up -d billing`, then buy a plan with Razorpay's test card.

## 8. Real email and Google sign-in (optional)
- Email: `EMAIL_API_KEY` (Resend). Until a domain is verified, Resend only delivers to your own address.
- Google: create an OAuth client (Web), put the id in `GOOGLE_CLIENT_ID` (also baked into the web build: `docker compose up -d --build web`).

## 9. Troubleshooting
| Symptom | Fix |
|---|---|
| compose says `JWT_SIGNING_KEY` / `INTERNAL_API_KEY` required | set them in `.env` |
| a service restarts | `docker compose logs <service>`; usually the database was not ready or a password in `.env` changed (`docker compose down -v` resets local data) |
| `402` when chatting | plan limit reached or consultant not in plan: intended; see Plans |
| `403 consent_required` | accept consents in Settings |
| `503 billing_unavailable` / `core_unavailable` | those services are not healthy yet; check `docker compose ps` |
| `payments_not_configured` | set `ALLOW_MOCK_PAYMENTS=true` or add Razorpay keys |
| `429` | gateway rate limit; wait a minute |
| web shows "Please sign in" loop | clear site cookies; check `GATEWAY_URL` and that the gateway is healthy |

## 10. Database migrations (before production)
Local development uses `Database:Mode=EnsureCreated`. Before deploying create migrations for each service
(see `docs/DEPLOYMENT.md`), then set `Database__Mode=Migrate`.


## 11. What is new in the integrations update, and how to check it

| Feature | How to see it working |
|---|---|
| Seema-style UI, light/dark | Open http://localhost:3000 and use the moon/sun button; sign in to see the sidebar and topbar layout |
| Admin -> Integrations | Sign in as the admin: every service from your list with Configured / Needs setup / Later, and the variable names |
| Notifications | Verify a new account: a "Welcome" item appears under the bell; Settings -> "Send me a test notification" |
| Phone OTP | Settings -> Mobile number. Without MSG91 the code is printed in `docker compose logs identity` |
| Apple / Facebook / Google buttons | Appear on the login page only when the matching `*_CLIENT_ID` / app id is set (rebuild the web image after changing) |
| Turnstile | Widget appears when `NEXT_PUBLIC_TURNSTILE_SITE_KEY` is set; the server rejects logins without it when `TURNSTILE_SECRET_KEY` is set |
| Knowledge base | Admin -> Knowledge base: add text; chat answers use it (semantic with an OpenAI/Voyage key, keyword otherwise) |
| Web research / voice | Admin -> Plans: tick the features on a plan, give yourself that plan with a coupon, then see the "Search the web" checkbox and mic/speaker buttons in chat (needs Tavily / Deepgram / ElevenLabs keys) |
| OpenAI fallback | Set both AI keys; temporarily break the Anthropic key: replies still arrive (the AI log shows the fallback) |
| Cookie banner | Appears when any analytics key is set; nothing loads until you accept |
