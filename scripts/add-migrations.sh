#!/usr/bin/env sh
# macOS/Linux/WSL version of add-migrations.cmd.  Usage: scripts/add-migrations.sh SqlServer update | PostgreSql initial
set -e
PROVIDER="${1:-SqlServer}"; MODE="${2:-update}"
export CONSULTHUB_DB_PROVIDER="$PROVIDER"
add() { dotnet ef migrations add "$3" --project "src/Services/$1/ConsultHub.$1" --startup-project "src/Services/$1/ConsultHub.$1" --context "$2" --output-dir "Data/Migrations/$PROVIDER" -- --provider "$PROVIDER"; }
if [ "$MODE" = "initial" ]; then
  add Identity IdentityDbContext InitialCreate; add Core CoreDbContext InitialCreate; add Billing BillingDbContext InitialCreate
  add Ai AiDbContext InitialCreate; add Notifications NotificationsDbContext InitialCreate
else
  add Identity IdentityDbContext AddPhoneAndSocialLogin; add Ai AiDbContext AddKnowledgeBaseAndSources; add Notifications NotificationsDbContext InitialCreate
fi
