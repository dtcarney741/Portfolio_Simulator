@echo off
rem Builds the release PortfolioBacktester.exe with the .NET Framework compiler.
rem Usage: build.cmd   (run from this folder, or double-click it)
setlocal
cd /d "%~dp0"

rem csc.exe writes scratch files into %TMP%/%TEMP% and fails when that folder
rem does not exist, for example when a POSIX shell passes TMP=/tmp to cmd.exe.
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

"%CSC%" -nologo -target:winexe -platform:anycpu -optimize+ -win32icon:app.ico -out:PortfolioBacktester.exe ^
  -reference:System.dll -reference:System.Core.dll -reference:System.Drawing.dll ^
  -reference:System.Windows.Forms.dll -reference:System.Windows.Forms.DataVisualization.dll ^
  -reference:System.Web.Extensions.dll -reference:System.Net.dll ^
  Program.cs Models.cs DataStore.cs MarketDataService.cs BacktestEngine.cs ^
  OptimizationEngine.cs PortfolioSimulator.cs UiControls.cs OptimizeForm.cs MainForm.cs
if errorlevel 1 (
  echo Build failed.
  exit /b 1
)

echo Built PortfolioBacktester.exe
exit /b 0
