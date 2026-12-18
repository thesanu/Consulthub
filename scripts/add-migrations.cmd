@echo off
REM Creates EF Core migrations for the tables added in the "integrations" update.
REM Usage (Command Prompt, repo root):
REM   scripts\add-migrations.cmd SqlServer update       <- you already have InitialCreate: adds only the new changes
REM   scripts\add-migrations.cmd PostgreSql initial     <- first PostgreSQL set: InitialCreate for every service
setlocal
set PROVIDER=%1
set MODE=%2
if "%PROVIDER%"=="" set PROVIDER=SqlServer
if "%MODE%"=="" set MODE=update
set CONSULTHUB_DB_PROVIDER=%PROVIDER%
echo Provider: %PROVIDER%   Mode: %MODE%

if /I "%MODE%"=="initial" (
  call :add Identity IdentityDbContext InitialCreate || goto :fail
  call :add Core CoreDbContext InitialCreate || goto :fail
  call :add Billing BillingDbContext InitialCreate || goto :fail
  call :add Ai AiDbContext InitialCreate || goto :fail
  call :add Notifications NotificationsDbContext InitialCreate || goto :fail
) else (
  call :add Identity IdentityDbContext AddPhoneAndSocialLogin || goto :fail
  call :add Ai AiDbContext AddKnowledgeBaseAndSources || goto :fail
  call :add Notifications NotificationsDbContext InitialCreate || goto :fail
)
echo.
echo Done. Review the new files under Data\Migrations\%PROVIDER%, then run scripts\apply-migrations.cmd %PROVIDER%
echo (or just start the services: Database:Mode=Migrate applies pending migrations at startup).
goto :eof

:add
dotnet ef migrations add %3 --project src/Services/%1/ConsultHub.%1 --startup-project src/Services/%1/ConsultHub.%1 --context %2 --output-dir Data/Migrations/%PROVIDER% -- --provider %PROVIDER%
exit /b %errorlevel%

:fail
echo.
echo FAILED. Fix the error above and run the script again.
exit /b 1
