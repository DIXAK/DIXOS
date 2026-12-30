@echo off
rem Maakt DixOS.exe opnieuw uit de bestanden in deze map. Gebruik: bouw.cmd  of  bouw.cmd proef
setlocal
set F=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set W=C:\Windows\System32\WinMetadata
set D=
set UIT=%~dp0..\DixOS.exe
if /i "%~1"=="proef" set D=/define:PROEF
if not "%~2"=="" set UIT=%~2
"%F%\csc.exe" /nologo /utf8output /target:winexe /platform:x64 /optimize+ /unsafe+ /warn:3 /nowarn:0414,0169,0649 %D% /out:"%UIT%" /win32manifest:"%~dp0programma.manifest" /win32icon:"%~dp0dixos.ico" /r:"%~dp0..\Microsoft.Web.WebView2.Core.dll" /r:"%F%\System.Runtime.WindowsRuntime.dll" /r:"%F%\System.Runtime.dll" /r:"%F%\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"%W%\Windows.Foundation.winmd" /r:"%W%\Windows.Media.winmd" /r:"%W%\Windows.Storage.winmd" /r:"%W%\Windows.Devices.winmd" /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Security.dll /r:System.ServiceProcess.dll /r:Microsoft.CSharp.dll "%~dp0*.cs"
exit /b %errorlevel%
