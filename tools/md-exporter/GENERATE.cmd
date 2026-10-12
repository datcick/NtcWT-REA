@echo off
py -3 "%~dp0export_md.py" generate
if errorlevel 1 goto failed
echo.
echo Files generated. See the output path above and OPEN-FIRST.txt.
pause
exit /b 0
:failed
echo Generation failed. See the error above.
pause
exit /b 1
