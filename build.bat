@echo off
setlocal
cd /d "%~dp0"

set OUT=dist
if not exist "%OUT%" mkdir "%OUT%"

set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Could not find csc.exe at %CSC%
  exit /b 1
)

echo Compiling with:
echo   %CSC%
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ ^
  /reference:System.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll ^
  /out:"%OUT%\G435BatteryTray.exe" ^
  src\TrayApp.cs

if errorlevel 1 (
  echo Build failed.
  exit /b 1
)

echo.
echo Built: %OUT%\G435BatteryTray.exe
echo No AWToolLIB2.dll needed — pure HID.
exit /b 0
