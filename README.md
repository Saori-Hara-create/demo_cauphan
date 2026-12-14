# SmartShop COP Studio — Ứng dụng Demo Lập trình Hướng Cấu phần (.NET 9)

Dự án minh họa thực tế cho **Chương 3** của báo cáo môn học **Phương pháp luận lập trình** — Đề tài: **Lập trình hướng cấu phần (Component-Oriented Programming – COP)**.

## 1. Kiến trúc Hướng Cấu phần của Dự án

Hệ thống tuân thủ nghiêm ngặt mô hình **Cấu phần hộp đen (Black-Box Component)** và quy trình **CBSE**:
- `src/COP.Contracts` (`COP.Contracts.dll`): Thành phần giao diện hợp đồng (`ITaxRuleProvider`, `IPricingComponent`, `IShippingComponent`, `IPaymentComponent`, `IAuditComponent`) và siêu dữ liệu tự mô tả `[ComponentMetadata]`.
- `src/COP.Container` (`COP.Container.dll`): Khung chứa cấu phần thực hiện quy trình 4 bước `Find -> Select -> Verify -> Store` bằng `.NET Reflection & PE Metadata Tokens`, hỗ trợ **Hoán đổi nóng (Hot-Swap)** ở thời gian chạy, kiểm chứng tiền/hậu điều kiện **Hoare `{P} T {Q}`** và **Phân tích truy nguyên trách nhiệm lỗi (Blame Analysis)**.
- `src/Components/*` (8 dự án độc lập xuất ra 8 tệp `.dll` hộp đen trong thư mục `plugins/`):
  1. `Component.Tax.VietnamVat.dll` (Cấu phần chịu tải tính thuế GTGT 8%)
  2. `Component.Pricing.Standard.dll` (Định giá bán lẻ tiêu chuẩn)
  3. `Component.Pricing.TieredVip.dll` (Định giá chiết khấu bậc thang VIP Silver/Gold/Platinum)
  4. `Component.Shipping.InternalExpress.dll` (Vận chuyển nội bộ theo vùng & khối lượng)
  5. `Component.Shipping.GhnAdapter.dll` (Lớp Wrapper/Adapter tích hợp COTS Giao Hàng Nhanh)
  6. `Component.Payment.VietQR.dll` (Thanh toán VietQR Napas247 Open Banking)
  7. `Component.Payment.EWallet.dll` (Thanh toán Ví điện tử ký số HMAC-SHA256)
  8. `Component.Audit.EventLogger.dll` (Kiểm toán & nhật ký bất biến chuỗi cấu phần)
- `src/COP.WebHost`: Ứng dụng Web lắp ráp hệ thống (chỉ tham chiếu `COP.Contracts` và `COP.Container`, **không** tham chiếu bất kỳ dự án `Component.*` nào ở mức mã nguồn).

## 2. Hướng dẫn Biên dịch & Chạy Demo

```powershell
cd C:\Users\ASUS\.gemini\antigravity\scratch\cop-smartshop-demo
dotnet build SmartShopCOP.sln -c Release
Copy-Item src\Components\*\bin\Release\net9.0\Component.*.dll plugins\ -Force
dotnet run --project src\COP.WebHost\COP.WebHost.csproj -c Release
```

Sau đó mở trình duyệt tại địa chỉ: `http://localhost:5188`
