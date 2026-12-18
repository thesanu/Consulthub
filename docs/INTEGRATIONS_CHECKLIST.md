# Your checklist: everything that has to happen outside the code

The code for the integrations marked **Ready** is written. Each one switches on by itself when you put its key in `.env`
(or in `appsettings.Local.json` / Key Vault). Nothing breaks if a key is missing; that feature just stays off.
**Admin -> Integrations** in the app shows what is configured and what is still missing, with the exact variable names.

Priority words come from your service list: **High** = needed for a proper launch, **Recommended** = do before launch if you can,
**Optional** = only if you want that feature.

---------------------------------------------------------------------------------------------------------

## 0. Do these first (they protect you)

| # | Step | Why |
|---|------|-----|
| 0.1 | **Change the SQL Server password** that was inside `appsettings.Development.json` in the zip you sent me. | It was a real login saved in source files. Treat it as exposed. |
| 0.2 | Put real database logins only in `appsettings.Local.json` (git-ignored; run `node scripts/setup-local.mjs` to create them, templates are `appsettings.Local.json.example` in each service folder) or in environment variables. | The updated files in this zip contain placeholders only. |
| 0.3 | Create `.env` from `.env.example`. Generate `JWT_SIGNING_KEY` (`openssl rand -base64 48`) and `INTERNAL_API_KEY` (`openssl rand -base64 32`). | Required to start. Windows without openssl: use any password generator, 48+ characters. |
| 0.4 | Run the new database migrations (`docs/UPDATE_GUIDE.md`, steps 3-4). | New tables/columns for phone login, social login, knowledge base and notifications. |
| 0.5 | Send me the Seema IT Solutions **logo (SVG/PNG)**, the **exact brand colours (hex)**, and the font if you use a custom one. | The UI uses a close indigo/violet theme and a stand-in logo mark. With the real files I will make it match exactly (it is a 10-minute change: `web/src/app/globals.css` and `web/src/components/brand/Logo.tsx`). |
| 0.6 | Decide the **production domain** (for example `consulthub.seemait.com`) and the support email address. | Needed by almost every provider below (redirect URLs, email domain, cookies). |

---------------------------------------------------------------------------------------------------------

## 1. AI (the product does not work without at least one of the first two)

### 1.1 Anthropic Claude: HIGH
1. Go to https://console.anthropic.com, create an organization, add billing, and set a **monthly spend limit**.
2. Create an API key. Put it in `ANTHROPIC_API_KEY`.
3. Note: a Claude chat subscription (Pro/Max) is **not** an API account; you need the Console.

### 1.2 OpenAI: HIGH (fallback and knowledge-base search)
1. https://platform.openai.com -> add billing -> create an API key -> `OPENAI_API_KEY`.
2. Automatic fallback: if Claude errors or is rate-limited before answering, OpenAI answers instead. Order is controlled by
   `AI_PRIMARY_PROVIDER` / `AI_FALLBACK_PROVIDER` in `.env`.
3. The same key powers the knowledge-base embeddings (Admin -> Knowledge base).

### 1.3 Optional AI extras
| Service | What you get | What to do |
|---|---|---|
| Voyage AI | Alternative embeddings (use if you do not want OpenAI for search) | https://www.voyageai.com -> API key -> `VOYAGE_API_KEY` |
| Tavily | "Search the web" in chat (cited sources) | https://tavily.com -> API key -> `TAVILY_API_KEY`. Then Admin -> Plans -> tick *Live web research* on the plans that should have it. |
| Deepgram | Voice input (speech to text) | https://deepgram.com -> API key -> `DEEPGRAM_API_KEY`. Language defaults to English; for Indian English or Hindi tell me and I will set `Deepgram:Language`. |
| ElevenLabs | Voice replies (text to speech) | https://elevenlabs.io -> API key -> `ELEVENLABS_API_KEY`; pick a voice and set `ELEVENLABS_VOICE_ID`. Then tick *Voice conversations* on the plans in Admin -> Plans. |

> After changing plan flags: existing databases keep their old plan rows. Open **Admin -> Plans** and tick the new
> features (web research, voice) on the plans that should include them.

---------------------------------------------------------------------------------------------------------

## 2. Sign-in, email, SMS and push

### 2.1 Resend (email): HIGH
1. https://resend.com -> **Domains** -> add your domain -> copy the DNS records it shows (SPF, DKIM) to your DNS.
2. Also add a DMARC record (`_dmarc` TXT, start with `p=none`). Wait until Resend shows "Verified".
3. Create an API key -> `EMAIL_API_KEY`. Set `EMAIL_FROM` to `ConsultHub <no-reply@yourdomain.com>`.
4. Until the domain is verified, Resend only delivers to your own address.

### 2.2 Google sign-in: HIGH
1. https://console.cloud.google.com -> new project -> **APIs & Services -> OAuth consent screen**: app name, support email,
   logo, **privacy policy URL** and terms URL (your live legal pages), authorized domain.
2. **Credentials -> Create credentials -> OAuth client ID -> Web application**. Add **Authorized JavaScript origins**:
   `http://localhost:3000` and `https://yourdomain`.
3. Copy the **Client ID** -> `GOOGLE_CLIENT_ID`. (The client secret is not used by this sign-in flow.)
4. Publish the consent screen ("In production") before launch or only test users can sign in.

### 2.3 Sign in with Apple: HIGH (mandatory for an iOS app that offers other social logins)
1. Enroll in the **Apple Developer Program** (paid yearly; approval can take days) at https://developer.apple.com.
2. Certificates, Identifiers & Profiles -> **Identifiers**: create an **App ID** with *Sign in with Apple*.
3. Create a **Services ID** (for example `com.seemait.consulthub.web`), enable *Sign in with Apple*, **Configure**:
   domain = your site domain, return URL = `https://yourdomain` (the web button uses a popup and the site origin).
   Apple asks you to host a verification file at `/.well-known/apple-developer-domain-association.txt`: tell me and I will add it.
4. Put the Services ID in `APPLE_CLIENT_ID`. You do **not** need the Team ID / Key ID / .p8 file for this build.
5. For the future iOS app, the app's bundle ID is accepted as well (tell me when you build it).

### 2.3b Facebook login: Optional
https://developers.facebook.com -> Create app (Consumer) -> add *Facebook Login* -> set the site URL and valid OAuth origins ->
needs a privacy policy URL and app review for public use. Copy App ID and App Secret -> `FACEBOOK_APP_ID`, `FACEBOOK_APP_SECRET`.
For safety a Facebook login can never take over an existing account by email.

### 2.4 MSG91: HIGH for phone OTP (India)
**Lead time: DLT approval often takes several working days. Start now.**
1. Create a MSG91 account and complete KYC.
2. Register on a **DLT portal** (Jio, Airtel, Vodafone-Idea, BSNL, etc.): register your business (entity), a **sender/header ID**
   (6 letters, for example `SEEMAI`), and your **content templates**.
3. In MSG91 -> **OTP** -> create an OTP template (for example "Your ConsultHub code is ##OTP##. Valid for 10 minutes.").
   After approval copy the **Template ID** -> `MSG91_OTP_TEMPLATE_ID`, and your **Auth key** -> `MSG91_AUTH_KEY`.
4. For notification SMS: create a **Flow** with a DLT template that has **two variables** (`##var1##: ##var2##`) ->
   `MSG91_FLOW_TEMPLATE_ID`.
5. Test: Settings -> Mobile number in the app. Until MSG91 is set, the code is printed in the identity log (development only).

### 2.5 Firebase Cloud Messaging (push): HIGH once you have a mobile app
1. https://console.firebase.google.com -> create project -> Project settings -> **Service accounts -> Generate new private key** (JSON).
2. From the JSON: `project_id` -> `FIREBASE_PROJECT_ID`, `client_email` -> `FIREBASE_CLIENT_EMAIL`,
   `private_key` -> `FIREBASE_PRIVATE_KEY` **on one line, with `\n` for line breaks**.
3. The server side is ready. Devices register through `POST /api/notifications/devices` when the mobile app exists.

### 2.6 WhatsApp Business, Twilio: Optional
- WhatsApp Cloud API: Meta Business account + verified business, a phone number, and **approved message templates**
  (a template named `consulthub_update` with two text variables). Values: `WHATSAPP_ACCESS_TOKEN`, `WHATSAPP_PHONE_NUMBER_ID`.
- Twilio (alternative SMS): `TWILIO_ACCOUNT_SID`, `TWILIO_AUTH_TOKEN`, `TWILIO_FROM`. Indian traffic still needs DLT.

---------------------------------------------------------------------------------------------------------

## 3. Payments

### 3.1 Razorpay: HIGH
**Lead time: live mode needs business KYC approval (can take days).**
1. https://razorpay.com -> sign up -> complete KYC (PAN, bank account, business documents, website with policies).
2. Test mode first: Settings -> API keys -> `RAZORPAY_KEY_ID`, `RAZORPAY_KEY_SECRET`.
3. Webhooks: Settings -> Webhooks -> URL `https://api.yourdomain/api/billing/webhooks/razorpay`, event `payment.captured`,
   choose a secret -> `RAZORPAY_WEBHOOK_SECRET`.
4. Test with Razorpay's test cards, then switch to live keys. Set `ALLOW_MOCK_PAYMENTS=false` in production.
5. Razorpay will review your site: your **Terms, Privacy and Refund pages must be live and real** (lawyer-written).

### 3.2 GST invoicing: HIGH (next round, but prepare now)
Have ready: **GSTIN**, legal business name, registered address, state, and the **HSN/SAC code** for your service (ask your CA).
Decide whether prices shown include GST. Cashfree, Stripe and Zoho Books are optional and planned for the next round.

---------------------------------------------------------------------------------------------------------

## 4. Security

| Service | Steps |
|---|---|
| **Cloudflare Turnstile** (Recommended) | Cloudflare dashboard -> Turnstile -> Add widget for your domain (Managed mode). Copy **Site key** -> `NEXT_PUBLIC_TURNSTILE_SITE_KEY` and **Secret key** -> `TURNSTILE_SECRET_KEY`. The web app must be **rebuilt** after changing the site key. |
| **Cloudflare DNS + WAF** (Recommended) | Move DNS to Cloudflare (free plan is fine), proxy the site, SSL mode *Full (strict)*, turn on *Bot Fight Mode*, add a rate-limiting rule for `/api/identity/auth/*`. |
| **Breached-password check** | Nothing to do: it is on by default (no key). Turn off with `Security__BlockBreachedPasswords=false`. |
| **VAPT** (High) | Before a public launch hire a **CERT-In empanelled auditor** for a vulnerability and penetration test. Give them the staging site and `docs/DEPLOYMENT.md`. |
| **GitHub scanning** | The workflows in `.github/` run CodeQL, dependency review, Dependabot and a weekly OWASP ZAP baseline. After pushing to GitHub: Settings -> Code security -> enable Dependabot alerts and code scanning; add repository variable `STAGING_URL` for ZAP. |
| **Microsoft Defender for Cloud** | If you host on Azure, enable it on the subscription (Environment settings). |

---------------------------------------------------------------------------------------------------------

## 5. Hosting and infrastructure

1. **Database.** Development: your SQL Server (`Database:Provider=SqlServer`). Production: **Supabase/PostgreSQL**:
   create a project, copy the connection string (use the *direct* or *session pooler* string, not the transaction pooler, for
   migrations), put it in `IDENTITY_DB_CONNECTION` etc. and set `Database__Provider=PostgreSql`.
2. **Hosting.** Easiest first launch: one Azure VM (or any VPS) with Docker, following `docs/DEPLOYMENT.md`. Later: Azure Container Apps.
3. **Container registry.** The release workflow pushes images to GitHub Container Registry on a version tag (`v1.0.0`).
   Azure Container Registry also works; tell me if you prefer it.
4. **Azure Key Vault** (Recommended): create a vault, enable a **managed identity** on your host, grant it *Key Vault Secrets User*,
   set `AZURE_KEY_VAULT_URI`. Store secrets with `--` instead of `:` in the name (for example `Anthropic--ApiKey`).
5. **Redis**: already in `docker-compose.yml`; nothing to do until you scale.
6. **GitHub**: create the repository, add `.env` values as **Actions secrets** only where a workflow needs them (the build needs none),
   protect the `main` branch.

---------------------------------------------------------------------------------------------------------

## 6. Monitoring and analytics (all optional, all switch on by key)

| Service | What to do | Variables |
|---|---|---|
| **Sentry** (High) | Create a project for .NET and one for Next.js (browser). Copy each DSN. | `SENTRY_DSN` (backend), `NEXT_PUBLIC_SENTRY_DSN` (web) |
| **Azure Application Insights** | Create the resource, copy the connection string. | `APPLICATIONINSIGHTS_CONNECTION_STRING` |
| **PostHog** | Create a project, copy the project API key (and pick the EU host if you want EU data). | `NEXT_PUBLIC_POSTHOG_KEY`, `NEXT_PUBLIC_POSTHOG_HOST` |
| **Google Analytics 4** | Create a property and a web data stream; copy the `G-XXXX` id. | `NEXT_PUBLIC_GA_MEASUREMENT_ID` |
| **Microsoft Clarity** | Create a project; copy the project id. | `NEXT_PUBLIC_CLARITY_ID` |
| **Grafana Cloud** | Stack -> OpenTelemetry (OTLP) -> copy endpoint and headers. | `OTEL_EXPORTER_OTLP_ENDPOINT`, `OTEL_EXPORTER_OTLP_HEADERS` |
| **Better Stack** | Create a source and ship the container logs with their Vector/Docker integration (services already log JSON). | (no app variable) |

Analytics (PostHog, GA4, Clarity) only start **after the visitor clicks "Accept analytics"** in the cookie banner. Chats, reports and
forms are masked. Keep the Cookie Policy page accurate if you enable them. Sentry sends no personal data.
Statuspage is optional and not built.

---------------------------------------------------------------------------------------------------------

## 7. Business and legal (not code, but they block launch)

- [ ] Lawyer-written **Terms, Privacy, Cookie and Refund** pages (the templates in `web/src/app/legal/*` are outlines only).
- [ ] **Parental consent** wording for under-18 students (Digital Personal Data Protection Act, 2023 expectations).
- [ ] A named **grievance officer** and a monitored support email.
- [ ] Company details on the About page and in `web/src/lib/site.ts`.
- [ ] Verify the **helpline numbers** shown for crisis messages (`ConsultHub.Logic/Ai/SafetyFilter.cs` and the Help page).
- [ ] Decide refund window and GST treatment; set your real plan prices in Admin -> Plans.
- [ ] Decide who answers **support** and how fast.

---------------------------------------------------------------------------------------------------------

## 8. For the next round (human experts, documents, more payments, support desk)

Not built yet. Prepare these so the next round is fast:

| Item | Prepare |
|---|---|
| **Daily.co** video (High) | Create an account, add a domain, get an API key (`DAILY_API_KEY`). |
| **Google Calendar** (High) | OAuth client for Calendar API (`GOOGLE_CALENDAR_CLIENT_ID/SECRET`) and the consent screen scopes. |
| **Azure Blob Storage + Document Intelligence** (High / feature) | A storage account with **private** containers; a Document Intelligence resource (endpoint + key). |
| **ClamAV** (Recommended) | Nothing now; it runs as a container. |
| **Freshdesk** (Recommended) | Account, domain, API key. |
| **Cashfree / Stripe** (alternatives) | Only if you want a second gateway or international payments. |
| **DocuSign / Zoho Sign** | Only if experts must e-sign agreements. |
| **Expert model** | Decide commission %, payout schedule, which professions need verification, and your cancellation/refund rules for sessions. |

Not planned unless you ask: Zoom/Twilio Video, Microsoft Graph, Calendly, Google Maps/Mapbox, Brave Search, Cloudinary, Zoho CRM/Books, Intercom, Statuspage.

---------------------------------------------------------------------------------------------------------

## 9. Suggested order (with lead times)

1. Day 1: items 0.1-0.6, Anthropic + OpenAI keys, Resend domain, Google OAuth, Turnstile, Sentry.
2. Start the slow ones immediately: **Razorpay KYC**, **MSG91 DLT**, **Apple Developer Program**, **Meta business verification** (WhatsApp), **lawyer** for the legal pages.
3. Week 1-2: test everything on staging with `Admin -> Integrations` green; run `scripts/phase1-flow.sh` and `scripts/integrations-flow.sh`.
4. Before launch: VAPT, backups tested (`docs/DEPLOYMENT.md`), Razorpay live keys, `ALLOW_MOCK_PAYMENTS=false`.
