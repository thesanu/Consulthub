# ConsultHub database provider and EF Core migrations guide

## Database layout

ConsultHub currently has four independent EF Core DbContexts. This update keeps them independent while allowing them to share one physical database. Each context owns a schema:

- Identity: `identity`
- Core: `core`
- AI: `ai`
- Billing: `billing`

The same layout works on SQL Server during development and PostgreSQL/Supabase later. Each DbContext has a uniquely named migration history table in the database default schema (`__EFMigrationsHistory_Identity`, `__EFMigrationsHistory_Core`, `__EFMigrationsHistory_Ai`, and `__EFMigrationsHistory_Billing`), so one service does not mark another service's migrations as applied. The actual application tables live in their service-specific schemas.

## Select the provider

- Local development: `appsettings.Development.json` selects `SqlServer`.
- Production: base `appsettings.json` selects `PostgreSql`; set the production connection string using environment variables/secrets.
- Do not paste real passwords into source control. Replace the development placeholders locally or use provider-specific environment variables: `ConnectionStrings__IdentitySqlServer`, `ConnectionStrings__CoreSqlServer`, `ConnectionStrings__AiSqlServer`, `ConnectionStrings__BillingSqlServer` for local SQL Server, or the corresponding `...PostgreSql` variables for Supabase.

The four contexts intentionally use one shared database (`Consult_Hub` in SQL Server, and the Supabase project's `postgres` database) with separate schemas. This avoids pretending that a Supabase project provides four independent databases.

## Prerequisites

- .NET SDK 9.0.301 as pinned in `global.json` (the services target .NET 8).
- SQL Server reachable from this computer, with database `Consult_Hub` created and an application login that can create/alter objects in the four schemas.
- EF CLI: `dotnet tool install --global dotnet-ef --version 8.0.11` (if already installed, use `dotnet tool update --global dotnet-ef --version 8.0.11`).
- From the repository root, run `dotnet restore ConsultHub.sln`.

## First-time SQL Server migration creation (run once)

Open **Command Prompt** in the repository root. The provider-specific source folders are selected using `CONSULTHUB_DB_PROVIDER`; the design-time factory reads the same provider and connection string from the service configuration.

```bat
set ASPNETCORE_ENVIRONMENT=Development
set CONSULTHUB_DB_PROVIDER=SqlServer

dotnet ef migrations add InitialCreate --project src/Services/Identity/ConsultHub.Identity --startup-project src/Services/Identity/ConsultHub.Identity --context IdentityDbContext --output-dir Data/Migrations/SqlServer -- --provider SqlServer

dotnet ef migrations add InitialCreate --project src/Services/Core/ConsultHub.Core --startup-project src/Services/Core/ConsultHub.Core --context CoreDbContext --output-dir Data/Migrations/SqlServer -- --provider SqlServer

dotnet ef migrations add InitialCreate --project src/Services/Ai/ConsultHub.Ai --startup-project src/Services/Ai/ConsultHub.Ai --context AiDbContext --output-dir Data/Migrations/SqlServer -- --provider SqlServer

dotnet ef migrations add InitialCreate --project src/Services/Billing/ConsultHub.Billing --startup-project src/Services/Billing/ConsultHub.Billing --context BillingDbContext --output-dir Data/Migrations/SqlServer -- --provider SqlServer
```

Then apply migrations to create schemas/tables:

```bat
dotnet ef database update --project src/Services/Identity/ConsultHub.Identity --startup-project src/Services/Identity/ConsultHub.Identity --context IdentityDbContext -- --provider SqlServer
dotnet ef database update --project src/Services/Core/ConsultHub.Core --startup-project src/Services/Core/ConsultHub.Core --context CoreDbContext -- --provider SqlServer
dotnet ef database update --project src/Services/Ai/ConsultHub.Ai --startup-project src/Services/Ai/ConsultHub.Ai --context AiDbContext -- --provider SqlServer
dotnet ef database update --project src/Services/Billing/ConsultHub.Billing --startup-project src/Services/Billing/ConsultHub.Billing --context BillingDbContext -- --provider SqlServer
```

The app is configured with `Database:Mode=Migrate`, so after the migration files exist, service startup also applies any pending migrations. You can still use the explicit `database update` commands above to apply changes before starting the services.

## Adding a future SQL Server migration

For each affected service, run (example: Core):

```bat
set CONSULTHUB_DB_PROVIDER=SqlServer
dotnet ef migrations add AddYourChange --project src/Services/Core/ConsultHub.Core --startup-project src/Services/Core/ConsultHub.Core --context CoreDbContext --output-dir Data/Migrations/SqlServer -- --provider SqlServer
dotnet ef database update --project src/Services/Core/ConsultHub.Core --startup-project src/Services/Core/ConsultHub.Core --context CoreDbContext -- --provider SqlServer
```

## Prepare PostgreSQL/Supabase migrations before deployment

Do not apply SQL Server migrations to PostgreSQL. Once the Supabase connection string is configured, generate the PostgreSQL migration set separately. Run each command in Command Prompt with `CONSULTHUB_DB_PROVIDER=PostgreSql`; use the same four commands as above but replace:

- `set CONSULTHUB_DB_PROVIDER=SqlServer` with `set CONSULTHUB_DB_PROVIDER=PostgreSql`
- `--output-dir Data/Migrations/SqlServer` with `--output-dir Data/Migrations/PostgreSql`
- `--provider SqlServer` with `--provider PostgreSql`

Then run the four `dotnet ef database update` commands with `--provider PostgreSql`. Use the Supabase **direct** database connection for migrations (typically port 5432); transaction-pooler URLs are not suitable for every migration operation. Keep Supabase credentials in deployment secrets/environment variables.

## Useful commands

```bat
dotnet restore ConsultHub.sln
dotnet build ConsultHub.sln

dotnet ef migrations list --project src/Services/Identity/ConsultHub.Identity --startup-project src/Services/Identity/ConsultHub.Identity --context IdentityDbContext -- --provider SqlServer
```

If `dotnet ef` says no migrations were found, run the four `migrations add InitialCreate` commands first. If the database already has tables created by the old `EnsureCreated` mode, do not blindly run a new initial migration against it: back up the database and either use a fresh development database/schema or baseline the existing schema deliberately before applying migrations.

## SQL Server database preparation

Create the shared database if it does not already exist:

```sql
IF DB_ID(N'Consult_Hub') IS NULL
    CREATE DATABASE [Consult_Hub];
GO
```

Use a dedicated application login for development rather than `sa`. Grant that login access to `Consult_Hub` and sufficient DDL permissions to create schemas, tables, indexes, and the migration history tables. For a disposable local development database, `db_owner` is the simplest permission set; use a narrower deployment role after reviewing the generated migration operations. The migrations create the four schemas automatically.

## Exact PostgreSQL migration commands

When you are ready to create the PostgreSQL migration set, set the provider and make sure the `...PostgreSql` connection string for each service is configured (the base appsettings currently contains placeholders):

```bat
set CONSULTHUB_DB_PROVIDER=PostgreSql

dotnet ef migrations add InitialCreate --project src/Services/Identity/ConsultHub.Identity --startup-project src/Services/Identity/ConsultHub.Identity --context IdentityDbContext --output-dir Data/Migrations/PostgreSql -- --provider PostgreSql
dotnet ef migrations add InitialCreate --project src/Services/Core/ConsultHub.Core --startup-project src/Services/Core/ConsultHub.Core --context CoreDbContext --output-dir Data/Migrations/PostgreSql -- --provider PostgreSql
dotnet ef migrations add InitialCreate --project src/Services/Ai/ConsultHub.Ai --startup-project src/Services/Ai/ConsultHub.Ai --context AiDbContext --output-dir Data/Migrations/PostgreSql -- --provider PostgreSql
dotnet ef migrations add InitialCreate --project src/Services/Billing/ConsultHub.Billing --startup-project src/Services/Billing/ConsultHub.Billing --context BillingDbContext --output-dir Data/Migrations/PostgreSql -- --provider PostgreSql

dotnet ef database update --project src/Services/Identity/ConsultHub.Identity --startup-project src/Services/Identity/ConsultHub.Identity --context IdentityDbContext -- --provider PostgreSql
dotnet ef database update --project src/Services/Core/ConsultHub.Core --startup-project src/Services/Core/ConsultHub.Core --context CoreDbContext -- --provider PostgreSql
dotnet ef database update --project src/Services/Ai/ConsultHub.Ai --startup-project src/Services/Ai/ConsultHub.Ai --context AiDbContext -- --provider PostgreSql
dotnet ef database update --project src/Services/Billing/ConsultHub.Billing --startup-project src/Services/Billing/ConsultHub.Billing --context BillingDbContext -- --provider PostgreSql
```

For deployment, set `Database:Provider=PostgreSql` and the four `ConnectionStrings__*PostgreSql` secrets in the hosting environment. Use the Supabase direct connection string when applying migrations. Keep the migration files in source control; do not generate a new initial migration on every deployment.

## Run locally without Docker

1. Start Identity, Core, AI, Billing, and Gateway in separate terminals from the repository root. Their development ports are 5101, 5102, 5103, 5104, and 5100 respectively. Example:

```bat
dotnet run --project src/Services/Identity/ConsultHub.Identity
```

Repeat in separate terminals for the other projects:

```bat
dotnet run --project src/Services/Core/ConsultHub.Core
dotnet run --project src/Services/Ai/ConsultHub.Ai
dotnet run --project src/Services/Billing/ConsultHub.Billing
dotnet run --project src/Gateway/ConsultHub.Gateway
```

2. In a new terminal, install frontend dependencies and start Next.js:

```bat
cd web
copy .env.local.example .env.local
npm install
npm run dev
```

3. Open `http://localhost:3000`. The frontend server-side API proxy should target the local gateway at `http://localhost:5100`.

The AI service uses demo replies when no Anthropic key is configured. Billing uses mock payments in Development when its development setting allows them. Configure real third-party credentials only when you are ready to test those integrations.

## Build for the deployment provider

The service project files compile only the selected provider's migration folder. The default is SQL Server. Before a PostgreSQL release build/publish, set the MSBuild selector in the same terminal:

```bat
set CONSULTHUB_DB_PROVIDER=PostgreSql
dotnet restore ConsultHub.sln
dotnet publish ConsultHub.sln -c Release
```

For local SQL Server development, use `set CONSULTHUB_DB_PROVIDER=SqlServer` (or leave it unset, because SQL Server is the default). The runtime provider still comes from `Database:Provider` in the active appsettings/environment configuration; the build selector controls which provider's migration classes are compiled into the application.


## Integrations update
The integrations update adds columns/tables to Identity (phone, Apple, Facebook, phone throttling), Ai (knowledge base, message sources) and a new
Notifications service. Generate the migrations with `scripts\add-migrations.cmd SqlServer update` and, for the first PostgreSQL set,
`scripts\add-migrations.cmd PostgreSql initial`. Apply with `scripts\apply-migrations.cmd <Provider>` or by starting the services (Mode=Migrate).
