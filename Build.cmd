@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "cc=%fx%\csc.exe"
if not exist "%cc%" (
  echo Windows x64 with .NET Framework 4.8 required.
  goto failed
)
if not exist build mkdir build
"%cc%" /nologo /codepage:65001 /optimize+ /target:winexe /r:System.Web.Extensions.dll /r:System.Security.dll /out:build\Switcher.exe src\Switcher.cs
if errorlevel 1 goto failed
"%cc%" /nologo /codepage:65001 /optimize+ /target:winexe /lib:"%fx%\WPF" /r:WindowsBase.dll /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /out:build\Sidebar.exe src\Sidebar.cs
if errorlevel 1 goto failed
"%cc%" /nologo /codepage:65001 /optimize+ /target:winexe /resource:build\Sidebar.exe,Sidebar.exe /resource:build\Switcher.exe,Switcher.exe /out:build\Setup.exe src\Setup.cs
if errorlevel 1 goto failed
popd
exit /b 0
:failed
popd
exit /b 1
