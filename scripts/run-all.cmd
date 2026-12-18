@echo off
REM Builds once, then starts the gateway and all five services in their own windows (Development settings, SQL Server).
REM Run from the repository root:  scripts\run-all.cmd
setlocal
echo Building (first run downloads packages)...
dotnet build ConsultHub.sln -c Debug --nologo -v q
if errorlevel 1 (
  echo.
  echo BUILD FAILED. Fix the errors above first. See docs\RUN_GUIDE.md, section "If the build fails".
  exit /b 1
)
for %%S in (Identity Core Billing Ai Notifications) do (
  start "ConsultHub %%S" cmd /k dotnet run --no-build --project src\Services\%%S\ConsultHub.%%S
)
start "ConsultHub Gateway" cmd /k dotnet run --no-build --project src\Gateway\ConsultHub.Gateway
echo.
echo Started 6 windows. Wait about 30 seconds (the first start applies database migrations), then run:
echo     scripts\check-health.cmd
echo Then start the web app:  cd web ^&^& npm run dev
