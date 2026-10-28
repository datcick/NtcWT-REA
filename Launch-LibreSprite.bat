@echo off
title LibreSprite - PaiLung NTC Studio
if exist "C:\Program Files\LibreSprite\libresprite.exe" (
    start "" "C:\Program Files\LibreSprite\libresprite.exe"
    exit /b
)
start "" libresprite.exe
