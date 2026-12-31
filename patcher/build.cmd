@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /out:NarutoStorm_KO_Patcher.exe /win32icon:app.ico /win32manifest:app.manifest /resource:xdelta3.exe,xdelta3.exe /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll Patcher.cs
