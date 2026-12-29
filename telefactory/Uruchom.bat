@echo off
cd /d "%~dp0"
where py >nul 2>nul
if errorlevel 1 (
  echo Zainstaluj Python 3.10 lub nowszy z python.org, z obsluga Tcl/Tk.
  pause
  exit /b 1
)
py -3 app.py
if errorlevel 1 pause
