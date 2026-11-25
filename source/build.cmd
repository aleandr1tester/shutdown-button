@echo off
rem Rebuild ShutdownPC.exe from source.
rem Requires only csc.exe from .NET Framework 4.x (included in Windows 10/11).
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe not found. Install .NET Framework 4.x.
  exit /b 1
)
cd /d "%~dp0"
"%CSC%" /nologo /target:winexe /codepage:65001 /optimize+ /platform:anycpu /win32icon:icon.ico /win32manifest:app.manifest /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:ShutdownPC.exe ShutdownPC.cs
if errorlevel 1 (
  echo Build FAILED.
  exit /b 1
)
echo Build OK: ShutdownPC.exe
exit /b 0
