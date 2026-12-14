@echo off
chcp 65001 >nul
title SmartShop COP Studio (.NET 9) - Demo Lap trinh huong cau phan
cd /d "%~dp0"

echo ====================================================================
echo   SMARTSHOP COP STUDIO (.NET 9) - DEMO LAP TRINH HUONG CAU PHAN
echo ====================================================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [LOI] Khong tim thay .NET SDK. Vui long cai dat .NET 9 SDK truoc.
    pause
    exit /b 1
)

if not exist "src\COP.WebHost\bin\Release\net9.0\COP.WebHost.dll" (
    echo [1/2] Dang bien dich giai phap SmartShopCOP.sln va 8 goi .dll...
    dotnet build SmartShopCOP.sln -c Release --nologo
    if errorlevel 1 (
        echo.
        echo [LOI] Bien dich that bai. Vui long kiem tra lai thong bao o tren.
        pause
        exit /b 1
    )
) else (
    echo [1/2] Da tim thay ban bien dich Release san sang trong /plugins.
)

echo [2/2] Dang khoi dong may chu tai http://localhost:5188 ...
echo       Trinh duyet se tu dong mo sau 2 giay.
echo       (Nhan Ctrl + C hoac dong cua so nay de dung Demo)
echo.

start "" /b cmd /c "timeout /t 2 /nobreak >nul & start http://localhost:5188"
dotnet run --project "src\COP.WebHost\COP.WebHost.csproj" -c Release --no-build --urls "http://localhost:5188"

if errorlevel 1 (
    echo.
    echo [LOI] Khong the khoi dong may chu. Kiem tra xem cong 5188 co dang ban khong.
    pause
)
