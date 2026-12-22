@echo off
setlocal
pushd "%~dp0" || exit /b 1
call Build.cmd
if errorlevel 1 (
  pause
  popd
  exit /b 1
)
start "" /wait "build\Setup.exe"
set "result=%errorlevel%"
popd
exit /b %result%
