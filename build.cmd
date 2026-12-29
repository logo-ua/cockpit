@echo off
rem Builds COCKPIT with the C# compiler that ships with Windows; the result is in the folder "out" and runs from there.
rem With NSIS installed (https://nsis.sourceforge.io) it also packs COCKPIT-Setup.exe. See README.md.
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" goto nocsc
if not exist out mkdir out

"%CSC%" /nologo /utf8output @build.rsp > build.log 2>&1
if errorlevel 1 goto failed
copy /y src\PanelPK.exe.config out >nul
copy /y lib\*.dll out >nul
copy /y licenses.txt out >nul
xcopy /e /i /q /y web out\web >nul
echo Done: out\PanelPK.exe

set "NSIS=%ProgramFiles(x86)%\NSIS\makensis.exe"
if not exist "%NSIS%" goto done
pushd setup
"%NSIS%" /V2 /INPUTCHARSET UTF8 /DAPP=cockpit /DVERSION=2.1.1 /DICON=..\src\app.ico /DLIST=files.nsh /DOUT=..\COCKPIT-Setup.exe /DWEBVIEW_SETUP=..\lib\MicrosoftEdgeWebview2Setup.exe /DCOCKPIT_EXE=..\out\PanelPK.exe setup.nsi > ..\build.log 2>&1
if errorlevel 1 (popd & goto failed)
popd
echo Done: COCKPIT-Setup.exe

:done
del build.log
pause
exit /b 0

:failed
chcp 65001 >nul
type build.log
pause
exit /b 1

:nocsc
echo C# compiler not found: %CSC%
pause
exit /b 1
