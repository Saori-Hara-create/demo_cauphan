using System;
using System.Linq;
using COP.Contracts;

namespace Component.Shipping.GhnAdapter;

/// <summary>
/// Cấu phần Adapter/Wrapper bọc dịch vụ vận chuyển thương mại bên thứ ba (COTS GHN Express).
/// Minh họa kỹ thuật Component Adaptation (Wrapper/Adapter) trong quy trình CBSE của Crnkovic et al.
/// </summary>
[ComponentMetadata(
    componentId: "comp.shipping.ghn-adapter",
    displayName: "Cấu phần GHN COTS Adapter (Wrapper bên thứ 3)",
    version: "3.0.2",
    vendor: "GHN Partner SDK / Wrapped by ICTU",
    slotCategory: "Shipping",
    providedContract: nameof(IShippingComponent),
    requiredContracts: new string[0],
    preconditionSpec: "{P: TotalWeightGrams > 0 && TotalWeightGrams <= 50000}",
    postconditionSpec: "{Q: ShippingFee >= 0 && EstimatedDays >= 1}",
    description: "Lớp Adapter chuyển đổi giao diện COTS bên thứ ba (tính theo gram & mã vùng) sang hợp đồng chuẩn IShippingComponent.")]
public sealed class GhnShippingAdapterComponent : IShippingComponent
{
    private const int GramsPerKilogram = 1000;
    private const decimal FreeShippingThreshold = 2_000_000m;

    private readonly LegacyThirdPartyGhnEngine _cotsEngine = new();

    public ShippingQuote QuoteShipping(OrderRequest request)
    {
        int totalGrams = (int)Math.Round(request.Items.Sum(i => i.WeightKg * i.Quantity) * GramsPerKilogram);
        decimal orderSubtotal = request.Items.Sum(i => i.UnitPrice * i.Quantity);
        string regionCode = MapProvinceToGhnZoneCode(request.Province);

        (int rawFeeVnd, int leadHours) = _cotsEngine.CalculateTariffInGrams(regionCode, totalGrams);

        decimal adaptedFee = orderSubtotal >= FreeShippingThreshold ? 0m : rawFeeVnd;
        int estimatedDays = Math.Max(1, (int)Math.Ceiling(leadHours / 24.0));
        string note = adaptedFee == 0m
            ? $"Miễn phí vận chuyển GHN cho đơn >= 2.000.000đ (Vùng {regionCode}, {totalGrams}g)"
            : $"Tích hợp qua COTS Adapter (Vùng {regionCode}, khối lượng quy đổi {totalGrams}g)";

        return new ShippingQuote("Giao Hàng Nhanh (COTS Adapter)", adaptedFee, estimatedDays, note);
    }

    private static string MapProvinceToGhnZoneCode(string province)
    {
        if (province.Contains("Thái Nguyên", StringComparison.OrdinalIgnoreCase)) return "VN-TN";
        if (province.Contains("Hà Nội", StringComparison.OrdinalIgnoreCase)) return "VN-HN";
        if (province.Contains("Đà Nẵng", StringComparison.OrdinalIgnoreCase)) return "VN-DN";
        return "VN-HCM";
    }

    /// <summary>
    /// Mô phỏng thư viện COTS đóng gói sẵn có chữ ký hàm không tương thích trực tiếp (dùng gram & giờ).
    /// </summary>
    private sealed class LegacyThirdPartyGhnEngine
    {
        public (int FeeVnd, int LeadTimeHours) CalculateTariffInGrams(string zoneCode, int weightGrams)
        {
            int baseTariff = zoneCode is "VN-TN" or "VN-HN" ? 22_000 : 38_000;
            int extraBlocks = Math.Max(0, (weightGrams - 500 + 499) / 500);
            int fee = baseTariff + extraBlocks * 4_500;
            int hours = zoneCode is "VN-TN" or "VN-HN" ? 24 : 48;
            return (fee, hours);
        }
    }
}
