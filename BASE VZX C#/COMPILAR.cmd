@echo off
setlocal
cd /d "%~dp0"
set "vzxDotnet=dotnet"
if defined VZX_DOTNET set "vzxDotnet=%VZX_DOTNET%"
"%vzxDotnet%" build "BASE VZX C#.sln" -c Release
if errorlevel 1 exit /b 1
echo EXE: VZXESP\bin\Release\net8.0-windows\BASE VZX C#.exe
