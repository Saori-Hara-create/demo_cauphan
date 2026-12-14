using System;
using System.Linq;
using COP.Contracts;

namespace Component.Pricing.TieredVip;

/// <summary>
/// Cấu phần hộp đen Định giá Bậc thang Khách hàng VIP (Silver / Gold / Platinum).
/// Có thể hoán đổi nóng (Hot-Swap) thay thế StandardPricingComponent mà không cần biên dịch lại WebHost.
/// </summary>
[ComponentMetadata(
    componentId: "comp.pricing.tiered-vip",
    displayName: "Cấu phần Định giá Bậc thang VIP & Khuyến mãi",
    version: "2.1.0",
    vendor: "ICTU Software Engineering Group",
    slotCategory: "Pricing",
    providedContract: nameof(IPricingComponent),
    requiredContracts: new[] { nameof(ITaxRuleProvider) },
    preconditionSpec: "{P: Items.Count > 0 && Tier ∈ {Regular, Silver, Gold, Platinum}}",
    postconditionSpec: "{Q: 0 <= Discount <= Subtotal * 0.30 && FinalTotal == Subtotal - Discount + Tax}",
    description: "Chiết khấu tự động theo hạng khách hàng (Silver 5%, Gold 10%, Platinum 15%) kết hợp mã voucher COP10.")]
public sealed class TieredVipPricingComponent : IPricingComponent
{
    private const decimal SilverDiscountRate = 0.05m;
    private const decimal GoldDiscountRate = 0.10m;
    private const decimal PlatinumDiscountRate = 0.15m;
    private const decimal PromoVoucherRate = 0.05m;
    private const decimal MaxVoucherCap = 200_000m;
    private const string PromoVoucherCode = "COP10";

    private ITaxRuleProvider? _taxProvider;

    public void BindTaxProvider(ITaxRuleProvider taxProvider)
    {
        _taxProvider = taxProvider ?? throw new ArgumentNullException(nameof(taxProvider));
    }

    public PricingResult CalculatePrice(OrderRequest request)
    {
        if (_taxProvider is null)
        {
            throw new ContractViolationException(
                "comp.pricing.tiered-vip",
                "Required Interface",
                "Requires ITaxRuleProvider",
                "Chưa kết nối Required Interface ITaxRuleProvider.");
        }

        decimal subtotal = request.Items.Sum(i => i.UnitPrice * i.Quantity);
        decimal tierRate = ResolveTierDiscountRate(request.Tier);
        decimal tierDiscount = Math.Round(subtotal * tierRate, 0, MidpointRounding.AwayFromZero);
        decimal voucherDiscount = ResolveVoucherDiscount(subtotal, request.VoucherCode);

        decimal totalDiscount = Math.Min(subtotal, tierDiscount + voucherDiscount);
        decimal taxable = subtotal - totalDiscount;
        decimal tax = _taxProvider.ComputeVat(taxable, "STANDARD");
        decimal finalTotal = taxable + tax;

        string summary = $"Chiết khấu hạng {request.Tier} ({tierRate:P0})"
            + (voucherDiscount > 0m ? $" + Mã {PromoVoucherCode} (-{voucherDiscount:N0}đ)" : string.Empty);

        return new PricingResult(subtotal, totalDiscount, tax, finalTotal, summary);
    }

    private static decimal ResolveTierDiscountRate(CustomerTier tier) => tier switch
    {
        CustomerTier.Silver => SilverDiscountRate,
        CustomerTier.Gold => GoldDiscountRate,
        CustomerTier.Platinum => PlatinumDiscountRate,
        _ => 0m
    };

    private static decimal ResolveVoucherDiscount(decimal subtotal, string voucherCode)
    {
        if (!string.Equals(voucherCode?.Trim(), PromoVoucherCode, StringComparison.OrdinalIgnoreCase))
        {
            return 0m;
        }

        decimal rawDiscount = Math.Round(subtotal * PromoVoucherRate, 0, MidpointRounding.AwayFromZero);
        return Math.Min(rawDiscount, MaxVoucherCap);
    }
}
