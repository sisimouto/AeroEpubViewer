@echo off
setlocal
cd /d "%~dp0"

set PLATFORM=x64
set CONFIG=Release

rem Build with the .NET SDK (dotnet) when available, otherwise fall back to MSBuild.
where dotnet >nul 2>nul
if %ERRORLEVEL% equ 0 goto :dotnet

set "MSBUILD="
if exist "%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" (
    for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe"`) do set "MSBUILD=%%i"
)
if not defined MSBUILD (
    echo Neither dotnet nor MSBuild was found.
    echo Install the .NET SDK ^(https://dotnet.microsoft.com/download^) or Visual Studio.
    pause
    exit /b 1
)

echo Building with MSBuild: %MSBUILD%
"%MSBUILD%" "%~dp0AeroEpubViewer.sln" /p:Platform=%PLATFORM% /p:Configuration=%CONFIG%
set ERR=%ERRORLEVEL%
goto :check

:dotnet
echo Building with the .NET SDK...
dotnet build "%~dp0AeroEpubViewer.sln" -c %CONFIG% -p:Platform=%PLATFORM%
set ERR=%ERRORLEVEL%

:check
if %ERR% neq 0 (
    echo.
    echo Build failed: %ERR%
    pause
    exit /b %ERR%
)

echo.
echo Output: %~dp0AeroEpubViewer\bin\%PLATFORM%\%CONFIG%\AeroEpubViewer.exe
pause
