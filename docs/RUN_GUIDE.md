# ConsultHub: run it step by step (Windows + SQL Server for development)

Follow the numbered steps in order. Every step says **what to type** and **what you should see**. If a result differs, stop and
use the troubleshooting table at the end (or send me the exact error text and the step number).

What you will have at the end:

| Piece | Address |
|---|---|
| Web app (what users see) | http://localhost:3000 |
| API gateway | http://localhost:5100 |
| Identity / Core / Ai / Billing / Notifications services | ports 5101 / 5102 / 5103 / 5104 / 5105 |

You can run the **whole product without any outside keys**: the AI answers in labelled demo mode, payments use a test mode, emails and
SMS codes are printed in the service windows. Real keys are added later (section 11).

---------------------------------------------------------------------------------------------------------

## 1. Install the tools (one time)

| Tool | Version | Check with | Get it |
|---|---|---|---|
| .NET SDK | **9.0.301** (pinned in `global.json`) | `dotnet --version` | https://dotnet.microsoft.com/download |
| .NET 8 runtime | 8.x (the projects target net8.0) | `dotnet --list-runtimes` shows `Microsoft.AspNetCore.App 8.`  | same site ("ASP.NET Core Runtime 8") |
| Node.js | 22 LTS (20 also works) | `node --version` | https://nodejs.org |
| EF Core tool | 8.0.11 | `dotnet ef --version` | `dotnet tool install --global dotnet-ef --version 8.0.11` |
| SQL Server | any recent edition (Express is fine) + SSMS or Azure Data Studio | connect once to check | you already have this |
| Git | optional | `git --version` | https://git-scm.com |
| Docker Desktop | optional (only for the Docker route, section 12) | `docker --version` | https://www.docker.com |

If `dotnet --version` shows a different 9.0.x number (for example 9.0.4xx), open `global.json` and change `"rollForward": "latestPatch"`
to `"latestFeature"`.

## 2. Unzip and open the folder

1. Unzip `consulthub-integrations.zip` to a short path such as `C:\Dev\ConsultHub`.
2. Open **Command Prompt** (or the VS Code terminal) and go there: `cd C:\Dev\ConsultHub`. All commands below run from this folder
   (the one containing `ConsultHub.sln`).

## 3. Create the database

In SSMS / Azure Data Studio, connected as an administrator, run:

```sql
CREATE DATABASE Consult_Hub;
GO
-- If you will use a SQL login (not Windows authentication), give it full rights on this database:
USE Consult_Hub;
CREATE USER consulthub_app FOR LOGIN consulthub_app;   -- the login must already exist at server level
ALTER ROLE db_owner ADD MEMBER consulthub_app;
```
(Skip the last three lines if you use an administrator login or Windows authentication.) The five services share this one database,
each in its own schema: `identity`, `core`, `billing`, `ai`, `notifications`.

## 4. Create your private settings (database login, admin account)

Run the helper. It asks a few questions and writes git-ignored files, so your password never goes into source code:

```
node scripts\setup-local.mjs
```
It asks for: SQL Server address (for example `localhost\SQLEXPRESS`), database name (`Consult_Hub`), SQL login or Windows authentication,
and the admin email and password for your first sign-in.

You should see six lines starting with `wrote:` (five `src\Services\...\appsettings.Local.json` files and `web\.env.local`).

> No keys are needed for a first run. Jwt and internal service keys already have development values in each
> `appsettings.Development.json`. **Never use those values in production** (see section 13).
> The old password that was in your earlier `appsettings.Development.json` should be changed on the server.

## 5. Build

```
dotnet restore
dotnet build ConsultHub.sln
```
Expected last lines: `Build succeeded.` and `0 Error(s)`.

### If the build fails

Send me the first 5 error lines, or try the matching fix:

| Error contains | Cause | Fix |
|---|---|---|
| `NU1102` / `Unable to find package X with version` | a package version I chose does not exist | open `Directory.Packages.props`, change that package to the newest version offered in the message (same major version), rebuild |
| `NU1605` / `NU1608` (downgrade or constraint) | two packages want different versions of a library | in `Directory.Packages.props` raise the named package to the version shown in the message |
| `CS0246` / `CS0234` mentioning `Sentry`, `OpenTelemetry`, `Azure` or `ApplicationInsights` | the optional observability project did not restore | quick workaround: in each service `Program.cs` delete the line `builder.AddPlatformIntegrations(...)`, and remove the `ConsultHub.Shared.Platform` reference from that service's `.csproj`. Everything else keeps working; tell me and I will fix the package versions |
| `The SDK 'Microsoft.NET.Sdk.Web' specified could not be found` or `A compatible .NET SDK was not found` | wrong SDK installed | install 9.0.301 or edit `global.json` as in section 1 |
| `MSB3027` / file is locked | a service from an earlier run is still running | run `scripts\stop-all.cmd`, then build again |

## 6. Create the database tables (migrations)

The code now has new tables and columns, so create migrations once (SQL Server set):

```
scripts\add-migrations.cmd SqlServer update
```
It prints three `Done.` messages (Identity `AddPhoneAndSocialLogin`, Ai `AddKnowledgeBaseAndSources`, Notifications `InitialCreate`) and creates
files under each service's `Data\Migrations\SqlServer\`. If you do **not** already have the earlier `InitialCreate` migrations for
Identity, Core, Billing and Ai (they were in the zip you sent me and are kept), run `scripts\add-migrations.cmd SqlServer initial` instead.

Then apply them:
```
scripts\apply-migrations.cmd SqlServer
```
Expected: `Applying Identity ...` ... `All migrations applied.` In SSMS you should now see tables under the five schemas
(for example `identity.users`, `ai.knowledge_chunks`, `notifications.in_app_notifications`).

(Starting the services also applies pending migrations automatically because `Database:Mode` is `Migrate`.)

For PostgreSQL / Supabase later: `scripts\add-migrations.cmd PostgreSql initial`, then follow `docs/DEPLOYMENT.md`.

## 7. Start the backend

```
scripts\run-all.cmd
```
It builds once and opens **six windows** (Gateway + five services). Wait about 30 seconds, then in the original window:

```
scripts\check-health.cmd
```
Expected: six lines, each ending in the word `Healthy`:
```
Gateway (port 5100): Healthy
Identity (port 5101): Healthy
Core (port 5102): Healthy
Ai (port 5103): Healthy
Billing (port 5104): Healthy
Notifications (port 5105): Healthy
```
Anything else: look at that service's window (the red error text) and see the troubleshooting table.
Stop everything later with `scripts\stop-all.cmd`.

## 8. Start the web app

Open a **new** Command Prompt:
```
cd C:\Dev\ConsultHub\web
npm install
npm run dev
```
Wait for `Ready` and open http://localhost:3000. You should see the ConsultHub landing page. (`web\.env.local` was created in step 4 and
points the web app at the gateway on port 5100.)

## 9. First walkthrough (about 10 minutes)

1. **Register** at /register (student). The page says "Check your email".
2. **Verification link:** emails are not sent yet, so look in the **Identity window**. Find the line starting with
   `EMAIL (not sent, no provider configured)`. Copy the link that looks like `http://localhost:3000/verify-email?token=...` into your browser.
3. **Sign in** at /login. You land on the dashboard (sidebar on the left, top bar with a bell).
4. **Settings -> Consents:** press *Accept the three required consents*. Fill the profile if you like.
5. **Dashboard -> Career Guide**, answer the questions, chat. The reply streams in with the note *"Demo mode"* (no AI key yet).
6. Type `I want to die` once to see the safety response (a caring message with a helpline, not career advice).
7. **Plans -> Plus -> Choose -> Confirm test payment** (test mode). The plan becomes Plus. Open a chat and press **Create my report**, then
   **Print / Save as PDF**.
8. **Mobile number** (Settings): enter a 10-digit number, press *Send code*. The code appears in the **Identity window**
   (`OTP (not sent, MSG91 is not configured) for ...`). Enter it. Now you can use *Mobile number* on the sign-in page.
9. **Bell icon:** you should see "Welcome to ConsultHub" and, after step 7, "Your Plus plan is active".
10. **Admin:** sign out, sign in with the admin email/password from step 4. Open **Admin**: Overview, Users, Plans, Coupons, Orders,
    Knowledge base, **Integrations** (shows what is configured), Feedback.
11. **Dark mode:** the sun/moon button in the top bar.

## 10. Run the automated checks

```
dotnet test                       expect: 162 passed (111 logic + 51 identity)
cd web
npm run lint                      expect: No ESLint warnings or errors
npm run build                     expect: Compiled successfully
```
The end-to-end scripts (`scripts\phase1-flow.sh`, `scripts\integrations-flow.sh`) need a bash shell (Git Bash or WSL) and the Docker route
(section 12), because they read links from container logs.

---------------------------------------------------------------------------------------------------------

## 11. Where every key goes

**Local development:** put values in the **service's** `appsettings.Local.json` (git-ignored, created in step 4). Open the file, find the
section, paste the value, save, and restart that service. Web values (`NEXT_PUBLIC_...`) go in `web\.env.local`; restart `npm run dev`.
**Docker / servers:** the same value goes in the root `.env` under the "variable" name. **Production:** environment variables or Azure Key Vault.

An empty value simply leaves that feature off. After changing keys, open **Admin -> Integrations** to confirm it turned green.

| Feature | Service file (local) and JSON path | `.env` variable (Docker/server) | Web (`web\.env.local`) |
|---|---|---|---|
| Claude (AI) | Ai: `"Anthropic": { "ApiKey": "" }` | `ANTHROPIC_API_KEY` | - |
| OpenAI (fallback, search) | Ai: `"OpenAI": { "ApiKey": "" }` | `OPENAI_API_KEY` | - |
| Voyage embeddings | Ai: `"Voyage": { "ApiKey": "" }` | `VOYAGE_API_KEY` | - |
| Web research | Ai: `"Tavily": { "ApiKey": "" }` | `TAVILY_API_KEY` | - |
| Voice input | Ai: `"Deepgram": { "ApiKey": "" }` | `DEEPGRAM_API_KEY` | - |
| Voice replies | Ai: `"ElevenLabs": { "ApiKey": "", "VoiceId": "" }` | `ELEVENLABS_API_KEY`, `ELEVENLABS_VOICE_ID` | - |
| Email (Resend) | Identity **and** Notifications: `"Email": { "ApiKey": "", "From": "ConsultHub <no-reply@yourdomain.com>" }` | `EMAIL_API_KEY`, `EMAIL_FROM` | - |
| Google sign-in | Identity: `"Google": { "ClientId": "" }` | `GOOGLE_CLIENT_ID` | `NEXT_PUBLIC_GOOGLE_CLIENT_ID` |
| Apple sign-in | Identity: `"Apple": { "ClientId": "" }` | `APPLE_CLIENT_ID` | `NEXT_PUBLIC_APPLE_CLIENT_ID` |
| Facebook login | Identity: `"Facebook": { "AppId": "", "AppSecret": "" }` | `FACEBOOK_APP_ID`, `FACEBOOK_APP_SECRET` | `NEXT_PUBLIC_FACEBOOK_APP_ID` |
| Phone OTP (MSG91) | Identity: `"Msg91": { "AuthKey": "", "OtpTemplateId": "" }` | `MSG91_AUTH_KEY`, `MSG91_OTP_TEMPLATE_ID` | - |
| SMS alerts (MSG91) | Notifications: `"Msg91": { "AuthKey": "", "FlowTemplateId": "" }` | `MSG91_AUTH_KEY`, `MSG91_FLOW_TEMPLATE_ID` | - |
| SMS (Twilio) | Notifications: `"Twilio": { "AccountSid": "", "AuthToken": "", "From": "" }` | `TWILIO_ACCOUNT_SID`, `TWILIO_AUTH_TOKEN`, `TWILIO_FROM` | - |
| Push (Firebase) | Notifications: `"Firebase": { "ProjectId": "", "ClientEmail": "", "PrivateKey": "" }` (key on ONE line, `\n` for line breaks) | `FIREBASE_PROJECT_ID`, `FIREBASE_CLIENT_EMAIL`, `FIREBASE_PRIVATE_KEY` | - |
| WhatsApp | Notifications: `"WhatsApp": { "AccessToken": "", "PhoneNumberId": "", "TemplateName": "" }` | `WHATSAPP_ACCESS_TOKEN`, `WHATSAPP_PHONE_NUMBER_ID`, `WHATSAPP_TEMPLATE_NAME` | - |
| Payments (Razorpay) | Billing: `"Razorpay": { "KeyId": "", "KeySecret": "", "WebhookSecret": "" }` and set `"Billing": { "AllowMockPayments": false }` | `RAZORPAY_KEY_ID`, `RAZORPAY_KEY_SECRET`, `RAZORPAY_WEBHOOK_SECRET`, `ALLOW_MOCK_PAYMENTS=false` | - |
| Bot check (Turnstile) | Identity: `"Turnstile": { "SecretKey": "" }` | `TURNSTILE_SECRET_KEY` | `NEXT_PUBLIC_TURNSTILE_SITE_KEY` |
| Sentry | **each** service: `"Sentry": { "Dsn": "" }` | `SENTRY_DSN` | `NEXT_PUBLIC_SENTRY_DSN` |
| App Insights | each service: `"ApplicationInsights": { "ConnectionString": "" }` | `APPLICATIONINSIGHTS_CONNECTION_STRING` | - |
| Grafana / OpenTelemetry | each service: `"OTEL_EXPORTER_OTLP_ENDPOINT": "https://..."`, `"OTEL_EXPORTER_OTLP_HEADERS": "Authorization=Basic ..."` | `OTEL_EXPORTER_OTLP_ENDPOINT`, `OTEL_EXPORTER_OTLP_HEADERS` | - |
| Azure Key Vault | each service: `"KeyVault": { "Uri": "https://name.vault.azure.net/" }` | `AZURE_KEY_VAULT_URI` | - |
| PostHog | - | - | `NEXT_PUBLIC_POSTHOG_KEY`, `NEXT_PUBLIC_POSTHOG_HOST` |
| Google Analytics | - | - | `NEXT_PUBLIC_GA_MEASUREMENT_ID` |
| Microsoft Clarity | - | - | `NEXT_PUBLIC_CLARITY_ID` |
| Site name/URL, support email | - | `WEB_ORIGIN`, `NEXT_PUBLIC_SUPPORT_EMAIL` | `NEXT_PUBLIC_SITE_URL`, `NEXT_PUBLIC_SUPPORT_EMAIL` |

Rules worth remembering:
- A key used by **two services** (email, MSG91) must be pasted into **both** services' files.
- `NEXT_PUBLIC_...` values are baked into the web build: restart `npm run dev` (or rebuild the Docker image) after changing them.
- Plan features: after adding Tavily / Deepgram / ElevenLabs keys, tick **Live web research** / **Voice conversations** on the plans in
  **Admin -> Plans** (existing plans do not change by themselves).
- Never paste a real key into `appsettings.json` or `appsettings.Development.json` (those are committed). Use the Local files.

## 12. Alternative: run everything with Docker (closest to production)

1. Install Docker Desktop and start it.
2. `copy .env.example .env`, then edit `.env`: set `JWT_SIGNING_KEY` (48+ random characters), `INTERNAL_API_KEY` (24+), `POSTGRES_PASSWORD`,
   `REDIS_PASSWORD`, `SEED_ADMIN_PASSWORD`. Keep `ALLOW_MOCK_PAYMENTS=true` for testing. Docker uses its own PostgreSQL, so no SQL Server is needed.
3. Make sure PostgreSQL migrations exist: `scripts\add-migrations.cmd PostgreSql initial` (it only creates files; no PostgreSQL connection is needed).
   Commit them. Each Docker image is built with `CONSULTHUB_DB_PROVIDER=PostgreSql`, which makes the project compile the PostgreSQL migration set
   (a normal `dotnet build` on your machine compiles the SQL Server set). Without these files the containers start but create no tables.
4. `docker compose up --build -d`, then `docker compose ps` (everything `healthy`, first start takes several minutes).
5. Open http://localhost:3000. Check with `scripts\smoke.sh` / `scripts\phase1-flow.sh` / `scripts\integrations-flow.sh` from Git Bash.

## 13. Before real users: values you MUST change

| What | Where | Why |
|---|---|---|
| `Jwt__SigningKey` (same long random value for the gateway and every service) | `.env` `JWT_SIGNING_KEY`, or Key Vault `Jwt--SigningKey` | the development key in `appsettings.Development.json` is public |
| `Internal__ApiKey` (same value for all services) | `.env` `INTERNAL_API_KEY` | protects service-to-service calls |
| Admin password | `Seed__AdminPassword`; change it in the app after first login, then clear the seed values | default is known |
| `Billing__AllowMockPayments` | `false` | otherwise anyone can activate paid plans for free |
| `Database__Provider` / connection strings | `PostgreSql` + Supabase strings (`IDENTITY_DB_CONNECTION` ...) | production database |
| `COOKIE_SECURE=true`, `WEB_ORIGIN=https://yourdomain` | `.env` | HTTPS cookies and correct email links |
| Gateway CORS origins | `src/Gateway/ConsultHub.Gateway/appsettings.json` -> `Cors:Origins` (or env `Cors__Origins__0`) | your real web address |
| Real Terms/Privacy/Cookie/Refund text | `web\src\app\legal\*\page.tsx` | legal requirement and Razorpay review |

## 14. Places in the code you will want to edit

| File | What to change |
|---|---|
| `web\src\lib\site.ts` | company name, website, support email, tagline, description |
| `web\src\components\brand\Logo.tsx` | replace the stand-in mark with the real Seema IT Solutions logo |
| `web\src\app\globals.css` | brand colours and theme (all in the variables at the top) |
| `web\src\app\about\page.tsx` | your real company description |
| `web\src\app\help\page.tsx` | FAQ answers to match your policies |
| `src\BuildingBlocks\ConsultHub.Logic\Ai\SafetyFilter.cs` | helpline numbers shown for crisis messages (verify them) |
| `src\BuildingBlocks\ConsultHub.Logic\Ai\ConsultantCatalog.cs` | consultant questions and instructions (add or change consultants) |
| `src\Services\Billing\ConsultHub.Billing\Data\PlanSeeder.cs` | starting plans (only used when the plans table is empty; afterwards edit in **Admin -> Plans**) |
| `src\BuildingBlocks\ConsultHub.Logic\Billing\ModelPricing.cs` | AI price table used for the cost estimates in Admin |
| `Directory.Packages.props` | package versions (if a restore fails) |
| `global.json` | SDK version |

## 15. Troubleshooting

| Symptom | Likely cause | Fix |
|---|---|---|
| `check-health` shows nothing for a service | its window crashed | read the red text in that window; usually a connection string or missing migration |
| `Login failed for user` / `Cannot open database` | wrong login or database missing | redo step 3 and `node scripts\setup-local.mjs --force` |
| `A connection was successfully established ... certificate chain` | SQL Server certificate not trusted | the connection string already has `TrustServerCertificate=True`; check it is present in the Local file |
| `Invalid column name 'PhoneNumber'` (or similar) | step 6 migrations not created/applied | run step 6 again |
| `There is already an object named ...` during migration | database already has tables from an older run without history | use a fresh empty database, or ask me for a baseline script |
| Identity window: `Jwt:SigningKey must be a secret of at least 32 characters` | running without Development settings | start with `scripts\run-all.cmd` (it uses the Development profile) or set the key |
| `Internal:ApiKey must be set...` | same | same |
| Web: "Please sign in" loop | cookies from an older run | clear site data for localhost:3000; make sure the gateway is healthy |
| Web page shows `fetch failed` | web cannot reach the gateway | check `web\.env.local` has `GATEWAY_URL=http://localhost:5100` and restart `npm run dev` |
| Chat: `403 consent_required` | consents not accepted | Settings -> accept the three required consents |
| Chat: `402` | plan limit or consultant not in plan | expected; upgrade in Plans, or raise limits in Admin -> Plans |
| `503 billing_unavailable` / `core_unavailable` | those services not running | `scripts\check-health.cmd` |
| Plans -> Choose: "Online payments are not available" | mock payments off | set `Billing:AllowMockPayments` to `true` in the Billing Local file (development only) |
| No verification email | no email key (expected) | copy the link from the Identity window (step 9.2) |
| Port already in use | an old window is still running | `scripts\stop-all.cmd` |
| `npm install` errors about engines | old Node | install Node 20 or 22 |
| 429 Too Many Requests | gateway rate limit (20 login attempts per minute per address) | wait a minute |

## 16. Daily cheat sheet

```
scripts\run-all.cmd            start backend (6 windows)        scripts\stop-all.cmd     stop it
scripts\check-health.cmd       are all six healthy?
cd web && npm run dev          start the web app                npm run lint / npm run build
dotnet build / dotnet test     compile / 162 tests
scripts\add-migrations.cmd SqlServer update    after changing any entity class (then apply-migrations.cmd)
node scripts\setup-local.mjs --force           recreate your private settings files
```
