@echo off
rem Builds bin\CalamityLauncher.exe with the C# compiler that ships with .NET Framework 4.x
rem (no Visual Studio needed), then runs the launcher's self-test.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo The .NET Framework 4.x C# compiler was not found.
  exit /b 1
)
if not exist bin mkdir bin

"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /warnaserror+ /out:bin\CalamityLauncher.exe /win32manifest:src\app.manifest ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll /r:System.Numerics.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
  src\*.cs
if errorlevel 1 goto failed

start "" /wait bin\CalamityLauncher.exe --selftest bin\selftest.txt
if errorlevel 1 (
  type bin\selftest.txt
  echo SELF-TEST FAILED
  exit /b 1
)
echo Built bin\CalamityLauncher.exe (self-test passed)
exit /b 0

:failed
echo.
echo BUILD FAILED
exit /b 1
