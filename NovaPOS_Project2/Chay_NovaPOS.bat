@echo off
chcp 65001 >nul
title NovaPOS Retail Terminal (Project 2 Doc Lap - Port 5299)
cd /d "%~dp0"

echo ============================================================================
echo   PROJECT 2 DOC LAP: NOVAPOS RETAIL TERMINAL (.NET 9 - PORT 5299)
echo   Tai su dung 100%% hop den 8 tep .DLL trong /plugins (0%% ma nguon Project 1)
echo ============================================================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [LOI] Khong tim thay .NET 9 SDK.
    pause
    exit /b 1
)

if not exist "NovaPOS.Web\bin\Release\net9.0\NovaPOS.Web.dll" (
    echo [1/2] Dang bien dich NovaPOS.sln...
    dotnet build NovaPOS.sln -c Release --nologo
    if errorlevel 1 (
        echo [LOI] Bien dich that bai.
        pause
        exit /b 1
    )
) else (
    echo [1/2] Ban bien dich Release NovaPOS da san sang.
)

echo [2/2] Dang khoi dong NovaPOS tai http://localhost:5299 ...
echo       Trinh duyet se tu dong mo sau 2 giay.
echo.

start "" /b cmd /c "timeout /t 2 /nobreak >nul & start http://localhost:5299"
dotnet run --project "NovaPOS.Web\NovaPOS.Web.csproj" -c Release --no-build --urls "http://localhost:5299"

if errorlevel 1 (
    echo [LOI] Khong the khoi dong NovaPOS. Kiem tra cong 5299.
    pause
)
