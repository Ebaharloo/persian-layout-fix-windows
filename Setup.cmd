@echo off
setlocal
set APPNAME=Persian Layout Fix
set DEST=%LOCALAPPDATA%\Programs\PersianLayoutFix
set UKEY=HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\PersianLayoutFix

echo Installing %APPNAME%...
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%~dp0PersianLayoutFix.exe" "%DEST%" >nul
if errorlevel 1 goto :fail
copy /y "%~dp0app.ico" "%DEST%" >nul
if errorlevel 1 goto :fail

rem desktop + start menu shortcuts
powershell -NoProfile -ExecutionPolicy Bypass -Command "$w=New-Object -ComObject WScript.Shell; $d=$w.CreateShortcut([Environment]::GetFolderPath('Desktop')+'\%APPNAME%.lnk'); $d.TargetPath='%DEST%\PersianLayoutFix.exe'; $d.IconLocation='%DEST%\app.ico'; $d.Save(); $s=$w.CreateShortcut([Environment]::GetFolderPath('Programs')+'\%APPNAME%.lnk'); $s.TargetPath='%DEST%\PersianLayoutFix.exe'; $s.IconLocation='%DEST%\app.ico'; $s.Save(); exit 0"
if errorlevel 1 goto :fail

rem start automatically at logon
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "PersianLayoutFix" /t REG_SZ /d "\"%DEST%\PersianLayoutFix.exe\"" /f >nul

rem uninstall entry (Add/Remove Programs)
reg add "%UKEY%" /v DisplayName /t REG_SZ /d "%APPNAME%" /f >nul
reg add "%UKEY%" /v DisplayVersion /t REG_SZ /d "1.0.0" /f >nul
reg add "%UKEY%" /v Publisher /t REG_SZ /d "Ebaharloo" /f >nul
reg add "%UKEY%" /v DisplayIcon /t REG_SZ /d "%DEST%\app.ico" /f >nul
reg add "%UKEY%" /v InstallLocation /t REG_SZ /d "%DEST%" /f >nul
reg add "%UKEY%" /v NoModify /t REG_SZ /d 1 /f >nul
reg add "%UKEY%" /v NoRepair /t REG_SZ /d 1 /f >nul
reg add "%UKEY%" /v UninstallString /t REG_SZ /d "\"%DEST%\Uninstall.cmd\"" /f >nul

rem write uninstaller (echo lines only - nothing executes here)
(
echo @echo off
echo echo Uninstalling Persian Layout Fix...
echo taskkill /IM PersianLayoutFix.exe /F ^>nul 2^>nul
echo reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v PersianLayoutFix /f ^>nul 2^>nul
echo reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\PersianLayoutFix" /f ^>nul 2^>nul
echo powershell -NoProfile -Command "Remove-Item ([Environment]::GetFolderPath('Desktop')+'\Persian Layout Fix.lnk'),([Environment]::GetFolderPath('Programs')+'\Persian Layout Fix.lnk') -ErrorAction SilentlyContinue"
echo rd /s /q "%DEST%"
echo echo Done.
) > "%DEST%\Uninstall.cmd"

echo Installed. Starting app...
start "" "%DEST%\PersianLayoutFix.exe"
echo Done. App starts at every logon. Hotkey: Ctrl+Shift+`
exit /b 0
:fail
echo Install FAILED - extract the zip first, then run Setup.cmd from the folder.
exit /b 1
