# Progress

Working name: ConsultHub (rename any time). Decisions: web only; microservices; launch audience = students,
colleges, organizations, individuals; Claude API (Haiku for chat, Sonnet for reports) behind an abstraction.

## Integrations update (built on the user's SQL Server / PostgreSQL version)

Done: integration catalog + Admin -> Integrations; AI: OpenAI provider with automatic fallback, embeddings (OpenAI/Voyage), knowledge base (RAG,
semantic or keyword), Tavily web research (plan feature, cited sources), voice (Deepgram, ElevenLabs; plan feature); Identity: Apple, Facebook, phone
OTP (MSG91; throttled), Turnstile, breached-password check, contact lookup; Notifications service (in-app, Resend email, MSG91/Twilio SMS, FCM push,
WhatsApp; templates, preferences, device tokens, delivery log, welcome/receipt/refund events from Identity and Billing); platform: Sentry, Application
Insights, OpenTelemetry (Grafana), Azure Key Vault, `appsettings.Local.json`; web: Seema-style theme (light/dark), sidebar + topbar app shell, notification
bell, public site (landing, pricing, about, help centre, 4 legal templates), SEO (metadata, sitemap, robots, manifest, icons, OG image), cookie consent with
PostHog / GA4 / Clarity, error/loading pages, Turnstile + social + phone sign-in UI, voice and research in chat, admin knowledge base and integrations;
DevOps: GitHub Actions CI, container release, CodeQL, dependency review, ZAP baseline, Dependabot; compose rebuilt for the new provider settings.

Planned for the NEXT ROUND (not built): human experts marketplace (profiles, verification, availability, booking, commissions, payouts), Daily.co video,
Google Calendar sync, file storage (Azure Blob / S3) with ClamAV scan and Document Intelligence OCR (resume analysis), Cashfree / Stripe adapters,
GST invoice PDFs, Freshdesk, DocuSign / Zoho Sign. Not planned unless requested: Zoom/Twilio Video, Microsoft Graph, Calendly, Maps, Brave, Cloudinary, Zoho, Intercom, Statuspage.

Verification: Logic library 111 tests PASS (xUnit stand-in); web `npm run lint` clean and `npm run build` succeeds (all new routes); public pages, SEO files,
CSP header, new auth BFF actions and route protection smoke-tested against a fake gateway; Roslyn semantic check of every changed service shows only
missing-NuGet/EF artifacts. NOT verified: compiling/running the .NET services and the 51 Identity tests (NuGet blocked in the sandbox), the new NuGet
packages' exact versions, EF migrations (must be generated: `scripts/add-migrations.cmd`), Docker, and every external provider call.
Security note: the zip received contained a real SQL Server login in `appsettings.Development.json`; it was replaced by placeholders. Rotate that password.

## Round status (48-round plan)

Phase 0 Foundation
- [x] 1  Monorepo, docker-compose, Shared library, gateway, logging, health
- [x] 2  Identity service
- [x] 3  Core service: profile, consents (with audit trail), organizations + members API, feedback
- [x] 4  Next.js shell, auth pages, dashboard

Phase 1 AI consulting launch
- [x] 5  Billing: plans as data, entitlement engine, usage ledger with cost estimates
- [x] 6  AI service: Claude client (streaming + non-streaming), provider abstraction, model per plan, demo mode
- [x] 7  Chat: streaming (SSE), history, search, bookmarks, feedback thumbs, safety screen
- [x] 8  Web chat UI
- [x] 9  Career consultant (intake questions + prompt)
- [x] 10 Student and Job Switch consultants
- [x] 11 Reports (Markdown, print to PDF in the browser)
- [x] 12 Razorpay orders, signature verification, webhook, receipts with invoice numbers (+ mock gateway for testing)
- [x] 13 Coupons (percent, fixed, trial days), upgrades by replacement, admin refunds
- [x] 14 Admin portal (users/roles, plans, coupons, orders, usage/cost, feedback)
- [~] 15 Hardening: done = security headers + CSP, rate limits, input validation, internal-only endpoints, tests, deployment guide;
         NOT done = generated EF migrations, account data export/deletion, load/penetration testing, backups automation

Phase 2 Expert marketplace: Rounds 16-25 | Phase 3 Education: 26-33 | Phase 4 Professionals: 34-39 | Phase 5 Expansion: 40-48

## Not built yet (known gaps in Phase 1)
- Wallet / credits balance (Round 13 item). Coupons, trials and refunds exist.
- Auto-renewing subscriptions: plans are prepaid for 30 days (Razorpay Orders). Needs Razorpay Subscriptions + plan ids.
- Proration on upgrade/downgrade: a new purchase replaces the old plan immediately.
- GST-compliant tax invoices (PDF with GSTIN, tax split). Receipts show an invoice number only.
- Payment/receipt emails, expiry reminders, in-app notifications. Only auth emails exist.
- Help centre / FAQ pages (feedback form exists).
- Separate goals/milestones tracker (the action plan lives inside the report).
- Server-side PDF (use the browser's Save as PDF).
- UI for organizations/institutions (API exists; portal is Phase 3).
- Account data export and account deletion (conversation and report deletion exist).
- Parental consent for under-18 users (age group only adjusts AI tone; real consent flow is Phase 3).
- Public pricing page for signed-out visitors (Plans needs sign-in).
- Daily message limits reset at midnight UTC (not IST).
- EF migrations (development uses EnsureCreated).

## Round 1 notes

Delivered: solution + central package management, Shared (ServiceDefaults, correlation id, global exception handler,
AppException/Result, Roles), Gateway (YARP config-driven routes, CORS, global + auth rate limiting, forwarded headers),
Dockerfile, docker-compose (postgres, redis, rabbitmq, gateway), init.sql, .env.example, scripts.

Verification done in the build sandbox:
- Shared library builds with 0 warnings / 0 errors.
- Gateway Program.cs compiled and run against a stub of the two YARP calls: health/info, correlation id passthrough and
  sanitising, problem+json for 404/409/500 (no internal detail leaked), CORS allow/deny, auth rate limit (429 + Retry-After),
  global rate limit with health exempt.

NOT verified (the sandbox cannot reach nuget.org or Docker): restoring the real Yarp.ReverseProxy 2.2.0 package, the actual
proxying of requests, the Docker image build and docker compose. First thing to run locally:
`dotnet build ConsultHub.sln` then `docker compose up --build` then `scripts/smoke.sh`.
No xUnit tests yet (package not restorable here); test projects are added in Round 2 and run locally.

## Round 2 notes

Delivered: Shared.Security (JWT validation, policies), gateway JWT validation (core/ai/billing routes require a token),
Identity service (register, verify, login with lockout, rotating refresh tokens with reuse detection, logout, forgot/reset,
Google ID-token login, /me, seeded super admin, Resend email sender with log fallback), 35 xUnit tests, docker-compose service,
`scripts/identity-flow.sh`, `docs/TESTING.md`.

Design decisions: HS256 JWT access tokens (15 min) + opaque rotating refresh tokens stored hashed; register/forgot/resend always
answer 202 (no account enumeration); self-service roles limited to individual/student/parent; web app will keep the refresh token
in an httpOnly cookie via Next.js server routes (Round 4); EF `EnsureCreated` for dev, migrations before production (Round 15).

Verification: Roslyn semantic check of the new code against the .NET framework found no syntax or framework-API errors; every
remaining diagnostic was a type from a NuGet package the sandbox cannot download (EF Core, Npgsql, JwtBearer, Google.Apis.Auth, xUnit).
NOT compiled or run: the Identity service, Shared.Security, the updated gateway, and the tests. Run `docs/TESTING.md` steps 1-3 first.

## Phase 1 notes (Rounds 3-15)

Design decisions: services talk with `X-Internal-Key` over the private network and the gateway denies `/internal`; the AI service
calls Core (consent + age group; fails closed) and Billing (entitlement check before, usage record after; usage failures never break a
reply); crisis messages are answered by a fixed message and never reach the model or the quota; models and limits live in plan
entitlements; the web app is a BFF so access/refresh tokens are httpOnly cookies and refresh is single-flight per server process;
Identity tolerates a 10 s refresh-token replay window (parallel requests) before treating reuse as theft.

Verification done in the authoring sandbox:
- `ConsultHub.Logic` builds; its 56 tests PASS (run through an xUnit stand-in).
- Web app: `npm run lint` clean, `npm run build` succeeds (19 routes); proxy behaviour tested against a fake gateway.
- Roslyn semantic check of Identity, Core, Billing, Ai, Shared.Security and the tests: no errors except types from NuGet packages.
NOT verified: compiling/running any service that needs NuGet packages, the 38 Identity tests, EF queries, Docker images, compose,
real Anthropic/Razorpay/Google/Resend calls. Run `docs/TESTING.md` steps 1-4 first and report errors.

## Open items
- Rename product, pick domain.
- GST inclusive/exclusive pricing decision (needed before Round 12).
