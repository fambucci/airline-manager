@echo off
rem Builds the game's code and starts it. Double-click to play.
cd /d "%~dp0"
echo Building...
"C:\Program Files\dotnet\dotnet.exe" build AirlineManager.csproj -v q -nologo
if errorlevel 1 (
  echo.
  echo The build failed. Copy the messages above to Claude.
  pause
  exit /b 1
)
start "" "C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" --path .
