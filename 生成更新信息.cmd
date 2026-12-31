@echo off
cd /d "%~dp0"
py -3 -X utf8 tools\export_update.py
if errorlevel 1 (
  echo Export failed. Do not upload the previous file.
  pause
  exit /b 1
)
explorer.exe /select,"%CD%\out\UpdateInfo.json"
