@echo off
setlocal
pushd "%~dp0.."
if errorlevel 1 exit /b 1

dotnet run --project "tools/dam-ts/src/Dam.Desktop" -- %*
set "dam_exit_code=%errorlevel%"
popd

if not "%dam_exit_code%"=="0" if "%~1"=="" pause
exit /b %dam_exit_code%
