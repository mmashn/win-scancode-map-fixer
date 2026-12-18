@echo off
setlocal

echo ============================================================
echo   Building ScancodeMapFixer.exe (built-in .NET Framework)
echo ============================================================

set "CSC="
if exist "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" (
    set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
) else if exist "%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" (
    set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)

if "%CSC%"=="" (
    echo [ERROR] Built-in .NET Framework 4.x csc.exe was not found.
    pause
    exit /b 1
)

if not exist "%~dp0dist" mkdir "%~dp0dist"

"%CSC%" /nologo /optimize+ /target:exe /platform:anycpu /out:"%~dp0dist\ScancodeMapFixer.exe" "%~dp0src\ScancodeMapFixer.cs"
if errorlevel 1 (
    echo [ERROR] Compilation failed.
    pause
    exit /b 1
)

echo.
echo [OK] Compiled: dist\ScancodeMapFixer.exe
echo.
echo Running smoke tests...
"%~dp0dist\ScancodeMapFixer.exe" --version
if errorlevel 1 (
    echo [ERROR] Smoke test (--version) failed.
    pause
    exit /b 1
)

"%~dp0dist\ScancodeMapFixer.exe" --scan
set "SCAN_RC=%ERRORLEVEL%"
if not "%SCAN_RC%"=="0" if not "%SCAN_RC%"=="2" (
    echo [ERROR] Smoke test (--scan) failed with exit code %SCAN_RC%.
    pause
    exit /b %SCAN_RC%
)

echo.
set "TARGET_EXE=%~dp0dist\ScancodeMapFixer.exe"
set "TARGET_SHA=%~dp0dist\ScancodeMapFixer.exe.sha256"
powershell -NoProfile -Command "$h = (Get-FileHash -Algorithm SHA256 -LiteralPath $env:TARGET_EXE).Hash.ToLower(); ($h + '  ScancodeMapFixer.exe') | Out-File -LiteralPath $env:TARGET_SHA -Encoding ascii; Write-Host ('[SHA256] ' + $h)"
if errorlevel 1 (
    echo [WARNING] Could not generate SHA-256 checksum file.
)

echo.
echo Done! Ready-to-run executable:
echo   %TARGET_EXE%
echo   %TARGET_SHA%
echo.
pause
exit /b 0
