@echo off
REM Shows whether the gateway and each service is up and can reach its database.
REM Healthy answer is the word:  Healthy
for %%P in (5100:Gateway 5101:Identity 5102:Core 5103:Ai 5104:Billing 5105:Notifications) do (
  for /f "tokens=1,2 delims=:" %%A in ("%%P") do (
    <nul set /p "=%%B (port %%A): "
    curl.exe -s -m 5 http://localhost:%%A/health/ready
    echo.
  )
)
