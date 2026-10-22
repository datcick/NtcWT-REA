@echo off
chcp 65001 >nul
title NTC Pattern Studio — Hybrid Desktop Host
cd /d "%~dp0"
echo Starting NTC Pattern Studio (Hybrid Desktop Mode)...
python desktop_server.py
pause
