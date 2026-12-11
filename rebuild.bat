@echo off
echo Cleaning and rebuilding DEATHEYE project...
echo.


REM Clean
echo [Step 1/2] Cleaning...
dotnet clean DEATHEYE.sln -c Debug -v:minimal -nologo

REM Rebuild
echo.
echo [Step 2/2] Rebuilding...
dotnet build DEATHEYE.sln -c Debug -v:minimal -nologo --no-incremental

echo.
echo Build complete!
pause
