@echo off
setlocal
set "SD_SRC=%~dp0ServiceDeck.exe"
set "SD_DIR=%LOCALAPPDATA%\ServiceDeck"
set "SD_EXE=%SD_DIR%\ServiceDeck.exe"

if not exist "%SD_SRC%" (
  echo ServiceDeck.exe was not found next to this launcher.
  pause
  exit /b 1
)

if not exist "%SD_DIR%" mkdir "%SD_DIR%" >nul 2>nul
copy /Y "%SD_SRC%" "%SD_EXE%" >nul
if errorlevel 1 (
  echo Could not prepare the local copy in %SD_DIR%.
  pause
  exit /b 1
)

start "" "%SD_EXE%" %*
endlocal
