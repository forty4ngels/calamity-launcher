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
if not exist obj mkdir obj
set REFS=/r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll /r:System.Numerics.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll

rem Pass 1 builds the launcher without an icon and has it draw its own icon (obj\calamity.ico),
rem so no image file needs to be kept in the repository. Pass 2 builds it again with that icon.
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /warnaserror+ /out:obj\iconmaker.exe /win32manifest:src\app.manifest %REFS% src\*.cs
if errorlevel 1 goto failed
if exist obj\calamity.ico del obj\calamity.ico
start "" /wait obj\iconmaker.exe --makeicon obj\calamity.ico
if not exist obj\calamity.ico goto failed

"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /warnaserror+ /out:bin\CalamityLauncher.exe /win32manifest:src\app.manifest /win32icon:obj\calamity.ico %REFS% src\*.cs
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
