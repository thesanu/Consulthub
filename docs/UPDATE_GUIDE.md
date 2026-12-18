# Applying this update on your machine (Windows / Command Prompt)

This zip is built on **your** version of the project (SQL Server for development, PostgreSQL/Supabase for production, one schema per
service). Everything below runs from the repository root.

1. **Unzip over your project folder** (or into a new folder). Your `global.json` (SDK 9) is unchanged.
2. **Credentials.** The `appsettings*.json` files now contain placeholders. Create `appsettings.Local.json` next to each service's
   `appsettings.json` (or run `node scripts/setup-local.mjs`, which creates them for you) with your SQL Server connection strings, for example:
   `{ "ConnectionStrings": { "IdentitySqlServer": "Server=...;Database=Consult_Hub;User ID=...;Password=...;TrustServerCertificate=True" } }`.
   There are five services now: Identity, Core, Billing, Ai and the new **Notifications**. (Environment variables such as
   `ConnectionStrings__IdentitySqlServer` work too.)
3. **Create migrations** for the new tables and columns (needs the `dotnet-ef` tool you already installed):
   ```
   scripts\add-migrations.cmd SqlServer update
   scripts\add-migrations.cmd PostgreSql initial
   ```
   The first command adds **AddPhoneAndSocialLogin** (Identity), **AddKnowledgeBaseAndSources** (Ai) and **InitialCreate**
   (Notifications) for SQL Server. The second creates the full PostgreSQL set (you did not have PostgreSQL migrations yet).
   Review the generated files, then commit them.
4. **Apply them**: `scripts\apply-migrations.cmd SqlServer` (or just start the services; `Database:Mode=Migrate` applies pending migrations).
5. **Build and test**
   ```
   dotnet restore
   dotnet build
   dotnet test        (expect 162 tests passing: 111 logic + 51 identity)
   ```
   If the build shows errors, send me the first ones. This update adds several NuGet packages (Sentry, Application Insights,
   OpenTelemetry, Azure Key Vault) that I could not download while writing it, so a package-version message is the most likely issue.
6. **Run the services** (five ports: gateway 5100, identity 5101, core 5102, ai 5103, billing 5104, notifications 5105) and the web app:
   `cd web`, `copy .env.local.example .env.local`, `npm install`, `npm run dev`.
7. **Check Admin -> Integrations** (sign in with your seeded admin). Anything you have not configured shows "Needs setup".
8. **Existing plans**: open Admin -> Plans and tick *Live web research* / *Voice conversations* on the plans that should include them.
9. Then follow `docs/INTEGRATIONS_CHECKLIST.md` for the accounts and keys.
