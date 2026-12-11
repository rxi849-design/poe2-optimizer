@echo off
rem Build POE2Optimizer.exe with the .NET Framework 4.x compiler (present on every Windows 10/11)
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist dist mkdir dist
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /out:dist\POE2Optimizer.exe /win32icon:src\app.ico /win32manifest:src\app.manifest /resource:src\app.ico,Poe2Optimizer.app.ico /resource:src\bg_knight.png,Poe2Optimizer.bg_knight.png /r:System.dll /r:System.Core.dll /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.VisualBasic.dll src\*.cs
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
echo OK: dist\POE2Optimizer.exe
