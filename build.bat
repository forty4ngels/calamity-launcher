@echo off
rem Builds bin\ZodiarkLauncher.exe with the C# compiler that ships with .NET Framework 4.x
rem (no Visual Studio needed), runs the launcher's self-test, and, if Inno Setup 6 is installed,
rem builds the installer bin\ZodiarkLauncherSetup-<version>.exe.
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

rem Pass 1 builds the launcher without an icon and has it draw its icon (obj\zodiark.ico) and the
rem installer's pictures, so no image file needs to be kept in the repository. Pass 2 builds it
rem again with that icon.
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /warnaserror+ /out:obj\iconmaker.exe /win32manifest:src\app.manifest %REFS% src\*.cs
if errorlevel 1 goto failed
if exist obj\zodiark.ico del obj\zodiark.ico
start "" /wait obj\iconmaker.exe --makeart obj
if not "%errorlevel%"=="0" goto failed
if not exist obj\zodiark.ico goto failed

"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /warnaserror+ /out:bin\ZodiarkLauncher.exe /win32manifest:src\app.manifest /win32icon:obj\zodiark.ico %REFS% src\*.cs
if errorlevel 1 goto failed

rem Not "if errorlevel 1": a program that crashes ends with a negative number.
if exist bin\selftest.txt del bin\selftest.txt
start "" /wait bin\ZodiarkLauncher.exe --selftest bin\selftest.txt
if not "%errorlevel%"=="0" (
  if exist bin\selftest.txt type bin\selftest.txt
  echo SELF-TEST FAILED
  exit /b 1
)
echo Built bin\ZodiarkLauncher.exe (self-test passed)

rem The installer, if Inno Setup 6 is installed (for all users, or for this user only).
set ISCC=
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC goto noinstaller
"%ISCC%" /Q installer\ZodiarkLauncher.iss
if errorlevel 1 goto failed
echo Built the installer in bin (ZodiarkLauncherSetup-*.exe)
exit /b 0

:noinstaller
echo Inno Setup 6 was not found, so the installer was not built (the launcher itself is fine).
exit /b 0

:failed
echo.
echo BUILD FAILED
exit /b 1
