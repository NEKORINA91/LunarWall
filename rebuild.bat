@echo off
rem Rebuilds LunarWall.exe after you edit anything in src. Uses the compiler inside Windows, so nothing to install.
cd /d "%~dp0"
echo Closing Lunar Wall...
taskkill /f /im LunarWall.exe >nul 2>&1
timeout /t 2 /nobreak >nul
echo Building...
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /out:LunarWall.new.exe /win32manifest:src\app.manifest /win32icon:src\app.ico /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll /r:System.Web.Extensions.dll /r:System.Management.dll src\*.cs > build.log 2>&1
if errorlevel 1 goto failed
if exist LunarWall.exe move /y LunarWall.exe LunarWall.old.exe >nul
move /y LunarWall.new.exe LunarWall.exe >nul
if errorlevel 1 goto failed
echo Done. Starting the new version.
start "" LunarWall.exe
timeout /t 3 >nul
exit /b 0

:failed
type build.log
echo.
echo The build did not finish. Your old version is still here. The messages above are also in build.log.
pause
