@echo off
title Compiling Soft Store Hub...
cd /d "%~dp0"
echo Compiling Launcher.cs to Soft Store Hub.exe...
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /codepage:65001 /target:winexe /out:"SoftHub.exe" /win32icon:app_icon.ico /r:System.Windows.Forms.dll,System.Drawing.dll,System.dll,System.Core.dll,System.Xml.dll Launcher.cs UI\Server.cs UI\DesignSystem.cs UI\ThemeManager.cs UI\AnimationManager.cs UI\Sidebar.cs UI\ServerCard.cs UI\DetailsPanel.cs UI\SkeletonLoader.cs UI\LauncherConfig.cs UI\Helpers.cs UI\ModernScrollBar.cs
if %errorlevel% equ 0 (
    echo.
    echo Compilation SUCCESS! Created Soft Store Hub.exe successfully.
) else (
    echo.
    echo Compilation FAILED!
)
pause
exit
