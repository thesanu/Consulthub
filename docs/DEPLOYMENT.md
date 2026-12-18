# Deployment guide (single server with Docker)

A first launch can run on one VPS (2 vCPU / 4 GB is enough to start) with Docker. Move to managed Postgres and more servers when traffic grows.

## 1. Before you deploy
- [ ] Domain name pointing at the server (A record).
- [ ] Real secrets in `.env`: strong `POSTGRES_PASSWORD`, `REDIS_PASSWORD`, `RABBITMQ_PASSWORD`, `JWT_SIGNING_KEY`, `INTERNAL_API_KEY`, `SEED_ADMIN_PASSWORD` (change it after first login, then clear the seed values).
- [ ] `ALLOW_MOCK_PAYMENTS=false`, `COOKIE_SECURE=true`, `WEB_ORIGIN=https://yourdomain`.
- [ ] Anthropic key, Razorpay live keys (KYC approved), email provider with a verified domain.
- [ ] Legal pages replaced with lawyer-reviewed text (`web/src/app/legal/*`). Students and minors are involved: get parental-consent wording reviewed.
- [ ] Do not publish Postgres, Redis, RabbitMQ or the service ports. In production remove their `ports:` entries from `docker-compose.yml` so only the web app is reachable.

## 2. Migrations (once per service, on your machine)
```sh
dotnet tool install --global dotnet-ef --version 8.0.11
for s in Identity Core Billing Ai; do
  dotnet ef migrations add Initial --project src/Services/$s/ConsultHub.$s -o Data/Migrations
done
```
Commit the generated files, then set `Database__Mode: Migrate` for every service in `docker-compose.yml`.

## 3. HTTPS reverse proxy (Caddy example)
Run Caddy on the host (or as another container) and point it at the web container. Caddy obtains certificates automatically:
```
yourdomain.com {
    reverse_proxy localhost:3000
}
```
Razorpay webhooks must reach the gateway: add a second block for the API host and proxy to port 8080, for example
`api.yourdomain.com { reverse_proxy localhost:8080 }`, then use `https://api.yourdomain.com/api/billing/webhooks/razorpay` in Razorpay.
Because the gateway sits behind your proxy, make sure it only accepts traffic from the proxy (bind it to localhost or firewall port 8080).

## 4. Start
```sh
docker compose up -d --build
docker compose ps
```

## 5. Operations
- **Backups:** nightly `pg_dump` of the four databases (`consulthub_identity`, `_core`, `_billing`, `_ai`) to storage off the server; test a restore.
- **Logs:** services write one JSON object per line (with `CorrelationId`). Ship them with your host's log tooling.
- **Updates:** `git pull && docker compose up -d --build`; migrations run at startup in Migrate mode.
- **Monitoring:** watch `/health/ready` on each service, and the *Admin -> Overview* AI cost against revenue.
- **Secrets rotation:** changing `JWT_SIGNING_KEY` signs everyone out (acceptable); changing `INTERNAL_API_KEY` needs all services restarted together.

## 6. Security checklist
- [ ] Only ports 80/443 open publicly.
- [ ] Passwords in `.env` are unique and not committed (`.env` is git-ignored).
- [ ] Admin account uses a long unique password; create other admins by promoting users in Admin -> Users.
- [ ] Rate limits reviewed (`RateLimiting__GlobalPerMinute`, `AuthPerMinute` on the gateway).
- [ ] Razorpay webhook secret set; confirm a test webhook with a bad signature returns 400.
- [ ] Penetration test or at least an external security review before marketing to students.

## 7. Known limits of this release
See "Not built yet" in `PROGRESS.md`.


## Database provider and migrations (important)
Each service project compiles only one provider's migrations, chosen by the `CONSULTHUB_DB_PROVIDER` build property (default `SqlServer`).
The Dockerfiles set it to `PostgreSql`, so images contain the PostgreSQL migrations in `Data/Migrations/PostgreSql`. Generate and commit them first:
`scripts\add-migrations.cmd PostgreSql initial` (and later `PostgreSql update`-style migrations whenever entities change: run the script with a new name
for each context). At runtime set `Database__Provider=PostgreSql`, `Database__Mode=Migrate` and the `...PostgreSql` connection strings.
