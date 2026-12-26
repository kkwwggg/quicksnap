@echo off
chcp 65001 >nul
setlocal

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo [错误] 未找到 Windows 内置 .NET Framework 4 编译器 ^(csc.exe^)。
    pause
    exit /b 1
)

echo 正在编译 QuickSnap.exe ...
"%CSC%" /nologo /target:winexe /optimize+ /utf8output /codepage:65001 ^
    /win32manifest:app.manifest ^
    /win32icon:assets\quicksnap.ico ^
    /out:QuickSnap.exe ^
    /r:System.Windows.Forms.dll ^
    /r:System.Drawing.dll ^
    src\Program.cs ^
    src\NativeMethods.cs ^
    src\FolderPickerHelper.cs ^
    src\StartupHelper.cs ^
    src\DesktopShortcutHelper.cs ^
    src\AppConfig.cs ^
    src\ScreenCapturer.cs ^
    src\IconFactory.cs ^
    src\ToastForm.cs ^
    src\CountdownForm.cs ^
    src\RegionOverlayForm.cs ^
    src\SettingsForm.cs ^
    src\FloatingToolbarForm.cs

if errorlevel 1 (
    echo [失败] 编译出错，请查看上方错误信息。
    pause
    exit /b 1
)

echo [成功] 已生成 %~dp0QuickSnap.exe
echo 正在创建桌面快捷方式...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ws = New-Object -ComObject WScript.Shell; $desk = [Environment]::GetFolderPath('Desktop'); $lnk = $ws.CreateShortcut((Join-Path $desk 'QuickSnap 快截.lnk')); $lnk.TargetPath = '%~dp0QuickSnap.exe'; $lnk.WorkingDirectory = '%~dp0'; $lnk.IconLocation = '%~dp0QuickSnap.exe,0'; $lnk.Save()" >nul 2>&1

echo 正在启动 QuickSnap.exe ...
start "" "%~dp0QuickSnap.exe"
endlocal
