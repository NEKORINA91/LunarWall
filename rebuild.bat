@echo off
rem Rebuilds LunarWall.exe after you edit src\LunarWall.cs. Uses the compiler inside Windows, so nothing to install.
cd /d "%~dp0"
taskkill /im LunarWall.exe >nul 2>&1
timeout /t 2 /nobreak >nul
taskkill /f /im LunarWall.exe >nul 2>&1
timeout /t 2 /nobreak >nul
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /out:LunarWall.exe /win32manifest:src\app.manifest /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll /r:System.Web.Extensions.dll src\*.cs
if errorlevel 1 (echo. & echo Build failed. The messages above say which line. & pause) else (start "" LunarWall.exe)
