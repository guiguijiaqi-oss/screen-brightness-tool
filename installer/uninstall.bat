@echo off
chcp 65001 >nul
set "INSTALL_DIR=%LOCALAPPDATA%\Programs\ScreenBrightness"
echo 正在卸载 ScreenBrightness...
taskkill /F /IM ScreenBrightness.exe >nul 2>&1
timeout /t 1 /nobreak >nul
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "ScreenBrightnessTray" /f >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\ScreenBrightness" /f >nul 2>&1
del /f /q "%APPDATA%\Microsoft\Windows\Start Menu\Programs\ScreenBrightness.lnk" >nul 2>&1
echo 正在清理安装目录: %INSTALL_DIR%
start "" /b cmd /c "ping 127.0.0.1 -n 2 >nul & rmdir /s /q "%INSTALL_DIR%""
exit /b 0
