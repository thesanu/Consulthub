# Instructions for Claude (continuing this project)

Read `PROGRESS.md` first, then `docs/blueprint.txt` for product scope. Continue with the next unchecked round
without asking which files to edit: find the relevant code and implement end to end.

Stack and decisions: .NET 8 microservices + YARP gateway, PostgreSQL (database per service), Redis, RabbitMQ,
Next.js (TypeScript) web, Claude API behind a provider abstraction with a mock mode, Razorpay. Web only.
Entitlements are data (never hardcode plan features). Never commit secrets; keep `.env.example` updated.

Current state: Phase 1 plus the integrations update are implemented (database: SQL Server dev / PostgreSQL prod, one schema per service, Database:Provider switch); see PROGRESS.md for gaps. Next: fix anything found by running docs/TESTING.md, then Phase 2 (expert marketplace, rounds 16-25).

Every round must end with: `dotnet build` + tests green, `npm run lint` and `npm run build` green (once `web/` exists),
`PROGRESS.md` updated, and a clean zip (exclude node_modules, dist, bin, obj, .next, .git, .env) via `scripts/package.sh`.
State plainly anything that could not be verified.
