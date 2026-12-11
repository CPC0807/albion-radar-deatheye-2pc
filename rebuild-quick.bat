@echo off
echo ========================================
echo Quick Rebuild - Protocol 18 Fix
echo ========================================
echo.


echo Building...
dotnet build DEATHEYE.sln -c Debug -v:minimal -nologo

if %ERRORLEVEL% NEQ 0 (
    echo.
    echo BUILD FAILED!
    pause
    exit /b 1
)

echo.
echo BUILD SUCCESS!
echo.
echo Ready to test:
echo 1. Run Albion Online
echo 2. Run bin\Debug\VRise.exe
echo 3. Watch for: [DebugHandler] Event: N
echo.
pause
