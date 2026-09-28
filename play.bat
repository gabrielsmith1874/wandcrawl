@echo off
rem Bakes the art and sound, then plays the game in Release. Extra arguments go to the game, e.g. play --mute
cd /d "%~dp0"
dotnet run -c Release --project src\Wandcrawl.Tools -- bake || exit /b 1
dotnet run -c Release --project src\Wandcrawl.Game -- %*
