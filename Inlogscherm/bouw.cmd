@echo off
set F=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
"%F%\csc.exe" /nologo /o /platform:x64 /out:"%~dp0plaat.exe" /r:"%F%\WPF\PresentationCore.dll" /r:"%F%\WPF\PresentationFramework.dll" /r:"%F%\WPF\WindowsBase.dll" /r:"%F%\System.Xaml.dll" "%~dp0plaat.cs"
