using System;
using System.Linq;
using COP.Contracts;

namespace Component.Shipping.InternalExpress;

/// <summary>
/// Cấu phần Vận chuyển Nội bộ (Internal Express Logistics).
/// </summary>
[ComponentMetadata(
    componentId: "comp.shipping.internal",
    displayName: "Cấu phần Vận chuyển Nội bộ (Internal Express)",
    version: "1.1.0",
    vendor: "SmartShop Core Lab",
    slotCategory: "Shipping",
    providedContract: nameof(IShippingComponent),
    requiredContracts: new string[0],
    preconditionSpec: "{P: TotalWeightKg > 0 && Province != empty}",
    postconditionSpec: "{Q: ShippingFee >= 18000 && EstimatedDays ∈ [1..5]}",
    description: "Tính cước vận chuyển nội bộ theo vùng địa lý (Nội vùng Thái Nguyên/Hà Nội vs Liên tỉnh) và khối lượng.")]
public sealed class InternalExpressShippingComponent : IShippingComponent
{
    private const decimal NearZoneBaseFee = 18_000m;
    private const decimal InterProvinceBaseFee = 32_000m;
    private const decimal ExtraKgSurcharge = 7_500m;
    private const double BaseIncludedWeightKg = 1.0;

    public ShippingQuote QuoteShipping(OrderRequest request)
    {
        double totalWeight = request.Items.Sum(i => i.WeightKg * i.Quantity);
        bool isNearZone = IsNorthernHubProvince(request.Province);

        decimal baseFee = isNearZone ? NearZoneBaseFee : InterProvinceBaseFee;
        double extraKg = Math.Max(0.0, Math.Ceiling(totalWeight - BaseIncludedWeightKg));
        decimal totalFee = baseFee + (decimal)extraKg * ExtraKgSurcharge;
        int days = isNearZone ? 1 : 3;

        string routeNote = isNearZone
            ? $"Tuyến nội vùng phía Bắc ({request.Province}, {totalWeight:F1} kg)"
            : $"Tuyến tiêu chuẩn liên tỉnh ({request.Province}, {totalWeight:F1} kg)";

        return new ShippingQuote("SmartShop Internal Express", totalFee, days, routeNote);
    }

    private static bool IsNorthernHubProvince(string province)
    {
        if (string.IsNullOrWhiteSpace(province))
        {
            return false;
        }
        return province.Contains("Thái Nguyên", StringComparison.OrdinalIgnoreCase)
            || province.Contains("Hà Nội", StringComparison.OrdinalIgnoreCase);
    }
}
