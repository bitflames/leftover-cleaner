@echo off
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" goto nocsc
if not exist dist mkdir dist
"%CSC%" /nologo /codepage:65001 /target:winexe /win32icon:"src\app.ico" /win32manifest:"src\app.manifest" /resource:"src\app.ico",LeftoverCleaner.app.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.ServiceProcess.dll /out:"dist\LeftoverCleaner.exe" "src\Program.cs" "src\Lang.cs" "src\Models.cs" "src\SettingsStore.cs" "src\PathUtil.cs" "src\Scanner.cs" "src\Cleaner.cs" "src\MainForm.cs"
if errorlevel 1 goto fail
copy /y "src\app.ico" "dist\app.ico" >nul
if errorlevel 1 goto fail
echo Built dist\LeftoverCleaner.exe
goto end
:nocsc
echo CSC not found
exit /b 1
:fail
exit /b 1
:end
