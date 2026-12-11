@echo off
echo ========================================
echo Quick Build - Protocol 18 Implementation
echo ========================================
echo.



echo Building Debug configuration...
echo.

dotnet build DEATHEYE.sln -c Debug -v:minimal -nologo

if %ERRORLEVEL% EQU 0 (
    echo.
    echo ========================================
    echo BUILD SUCCESSFUL!
    echo ========================================
    echo.
    echo Output: bin\Debug\VRise.exe
    echo.
    echo Next steps:
    echo 1. Run Albion Online
    echo 2. Run bin\Debug\VRise.exe
    echo 3. Check console output
    echo.
) else (
    echo.
    echo ========================================
    echo BUILD FAILED
    echo ========================================
    echo.
    echo Please check the errors above.
    echo Common issues:
    echo - Missing dependencies: Run 'dotnet restore DEATHEYE.sln'
    echo - Syntax errors: Check the error messages
    echo - Type mismatches: Fixed in latest update
    echo.
)

pause
