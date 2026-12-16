@echo off
rem Builds and runs the engine test harness (tests\TestHarness.cs).
rem Usage: test.cmd
setlocal
cd /d "%~dp0"

rem csc.exe needs a writable temp folder; fix TMP/TEMP when unset or missing.
if not exist "%TMP%\" set "TMP="
if not exist "%TEMP%\" set "TEMP="
if not defined TMP set "TMP=%LOCALAPPDATA%\Temp"
if not defined TEMP set "TEMP=%TMP%"
if not exist "%TMP%\" mkdir "%TMP%" >nul 2>&1
if not exist "%TEMP%\" mkdir "%TEMP%" >nul 2>&1
if not exist "%TMP%\" set "TMP=%SystemRoot%\Temp"
if not exist "%TEMP%\" set "TEMP=%SystemRoot%\Temp"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Could not find the .NET Framework 4.x C# compiler csc.exe.
  exit /b 1
)

if not exist "tests\bin" mkdir "tests\bin"

"%CSC%" -nologo -target:exe -platform:anycpu -optimize- -out:tests\bin\PortfolioBacktester.Tests.exe ^
  -reference:System.dll -reference:System.Core.dll ^
  Models.cs BacktestEngine.cs OptimizationEngine.cs PortfolioSimulator.cs tests\TestHarness.cs
if errorlevel 1 (
  echo Test build failed.
  exit /b 1
)

tests\bin\PortfolioBacktester.Tests.exe
set "RESULT=%ERRORLEVEL%"
echo.
if "%RESULT%"=="0" (echo Tests passed.) else (echo Tests failed.)
exit /b %RESULT%
