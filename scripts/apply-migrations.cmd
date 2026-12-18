@echo off
REM Applies pending migrations for every service. Usage: scripts\apply-migrations.cmd SqlServer   (or PostgreSql)
setlocal
set PROVIDER=%1
if "%PROVIDER%"=="" set PROVIDER=SqlServer
set CONSULTHUB_DB_PROVIDER=%PROVIDER%
for %%S in (Identity:IdentityDbContext Core:CoreDbContext Billing:BillingDbContext Ai:AiDbContext Notifications:NotificationsDbContext) do (
  for /f "tokens=1,2 delims=:" %%A in ("%%S") do (
    echo Applying %%A ...
    dotnet ef database update --project src/Services/%%A/ConsultHub.%%A --startup-project src/Services/%%A/ConsultHub.%%A --context %%B -- --provider %PROVIDER% || goto :fail
  )
)
echo All migrations applied.
goto :eof
:fail
echo FAILED.
exit /b 1
