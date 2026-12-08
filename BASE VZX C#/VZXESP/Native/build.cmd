@echo off
setlocal
cd /d "%~dp0"
call "%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvarsall.bat" x64 >nul
if errorlevel 1 exit /b 1
if not exist bin mkdir bin
cl /nologo /std:c++20 /EHsc /MT /O2 /utf-8 /DUNICODE /D_UNICODE /DNOMINMAX /DWIN32_LEAN_AND_MEAN /LD bridge.cpp memory_engine.cpp bluestacks.cpp /Fo:bin\ /Fe:bin\CompactMemory.dll /link /DYNAMICBASE /NXCOMPAT
exit /b %errorlevel%
