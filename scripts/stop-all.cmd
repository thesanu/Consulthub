@echo off
REM Closes the service windows started by run-all.cmd.
for %%S in (Identity Core Billing Ai Notifications Gateway) do taskkill /FI "WINDOWTITLE eq ConsultHub %%S*" /T /F >nul 2>&1
echo Stopped.
