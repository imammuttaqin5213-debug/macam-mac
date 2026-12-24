@echo off
rem Double-click me. Opened inside the ZIP, the script beside me is missing, so it comes from GitHub.
if exist "%~dp0uninstall.ps1" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1"
) else (
  powershell -NoProfile -ExecutionPolicy Bypass -Command "irm https://raw.githubusercontent.com/imammuttaqin5213-debug/macam-mac/main/uninstall.ps1 | iex"
)
if errorlevel 1 pause
