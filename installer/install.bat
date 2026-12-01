@echo off
chcp 65001 >nul
setlocal
echo ============================================================
echo   ScreenBrightness（非通用个人定制屏幕亮度托盘小工具）
echo   注意：本工具针对个人硬件环境定制，并非通用商业软件
echo ============================================================
set "INSTALL_DIR=%LOCALAPPDATA%\Programs\ScreenBrightness"
echo 正在安装到: %INSTALL_DIR%

taskkill /F /IM ScreenBrightness.exe >nul 2>&1
timeout /t 1 /nobreak >nul

if not exist "%INSTALL_DIR%" mkdir "%INSTALL_DIR%"
copy /Y "%~dp0ScreenBrightness.exe" "%INSTALL_DIR%\ScreenBrightness.exe" >nul
if exist "%~dp0README.md" copy /Y "%~dp0README.md" "%INSTALL_DIR%\README.md" >nul
if exist "%~dp0uninstall.bat" copy /Y "%~dp0uninstall.bat" "%INSTALL_DIR%\uninstall.bat" >nul

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Programs')+'\ScreenBrightness.lnk');" ^
  "$s.TargetPath='%INSTALL_DIR%\ScreenBrightness.exe';" ^
  "$s.WorkingDirectory='%INSTALL_DIR%';" ^
  "$s.Description='ScreenBrightness（非通用个人亮度工具）';" ^
  "$s.Save()"

reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\ScreenBrightness" /v "DisplayName" /t REG_SZ /d "ScreenBrightness（非通用个人亮度工具）" /f >nul
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\ScreenBrightness" /v "DisplayVersion" /t REG_SZ /d "1.0.0" /f >nul
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\ScreenBrightness" /v "Publisher" /t REG_SZ /d "guiguijiaqi-oss" /f >nul
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\ScreenBrightness" /v "InstallLocation" /t REG_SZ /d "%INSTALL_DIR%" /f >nul
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\ScreenBrightness" /v "UninstallString" /t REG_SZ /d "cmd.exe /c \"%INSTALL_DIR%\uninstall.bat\"" /f >nul

start "" "%INSTALL_DIR%\ScreenBrightness.exe"
echo 安装完成！程序已在右下角系统托盘启动。
pause
