@echo off
chcp 65001 >nul
title SmartShop POS Terminal (Project 2 - Port 5299) - Tai su dung 8 cau phan .DLL
cd /d "%~dp0"

echo ============================================================================
echo   PROJECT 2: SMARTSHOP POS & BAO GIA DAI LY (.NET 9 - PORT 5299)
echo   Tai su dung truc tiep 8 tep .DLL hop den trong /plugins (0%% copy code)
echo ============================================================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [LOI] Khong tim thay .NET SDK. Vui long cai dat .NET 9 SDK truoc.
    pause
    exit /b 1
)

if not exist "src\COP.PosWebHost\bin\Release\net9.0\COP.PosWebHost.dll" (
    echo [1/2] Dang bien dich giai phap SmartShopCOP.sln (bao gom Project 2 POS)...
    dotnet build SmartShopCOP.sln -c Release --nologo
    if errorlevel 1 (
        echo [LOI] Bien dich that bai.
        pause
        exit /b 1
    )
) else (
    echo [1/2] Da san sang ban bien dich Release cho Project 2 POS.
)

echo [2/2] Dang khoi dong App 2 (POS) tai http://localhost:5299 ...
echo       Trinh duyet se tu dong mo sau 2 giay.
echo       (Ban co the chay SONG SONG cung luc voi App 1 o cong 5188!)
echo.

start "" /b cmd /c "timeout /t 2 /nobreak >nul & start http://localhost:5299"
dotnet run --project "src\COP.PosWebHost\COP.PosWebHost.csproj" -c Release --no-build --urls "http://localhost:5299"

if errorlevel 1 (
    echo [LOI] Khong the khoi dong Project 2 POS. Kiem tra cong 5299.
    pause
)
