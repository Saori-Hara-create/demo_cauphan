using System;
using System.Linq;
using COP.Contracts;

namespace Component.Pricing.Standard;

/// <summary>
/// Cấu phần hộp đen Định giá Bán lẻ Tiêu chuẩn.
/// Giao tiếp với cấu phần thuế qua Required Interface ITaxRuleProvider.
/// </summary>
[ComponentMetadata(
    componentId: "comp.pricing.standard",
    displayName: "Cấu phần Định giá Bán lẻ Tiêu chuẩn",
    version: "1.0.0",
    vendor: "SmartShop Core Lab",
    slotCategory: "Pricing",
    providedContract: nameof(IPricingComponent),
    requiredContracts: new[] { nameof(ITaxRuleProvider) },
    preconditionSpec: "{P: Items.Count > 0 && ∀i: Quantity > 0 && UnitPrice >= 0}",
    postconditionSpec: "{Q: FinalTotal == Subtotal - Discount + Tax && FinalTotal >= 0}",
    description: "Định giá bán lẻ nguyên giá, hỗ trợ mã giảm giá cố định COP50K và kết nối cấu phần thuế VAT.")]
public sealed class StandardPricingComponent : IPricingComponent
{
    private const string FixedVoucherCode = "COP50K";
    private const decimal FixedVoucherDiscount = 50_000m;
    private const decimal MinSubtotalForVoucher = 300_000m;

    private ITaxRuleProvider? _taxProvider;

    public void BindTaxProvider(ITaxRuleProvider taxProvider)
    {
        _taxProvider = taxProvider ?? throw new ArgumentNullException(nameof(taxProvider));
    }

    public PricingResult CalculatePrice(OrderRequest request)
    {
        EnsureTaxDependencyBound();

        decimal subtotal = request.Items.Sum(i => i.UnitPrice * i.Quantity);
        decimal discount = ComputeFixedVoucherDiscount(subtotal, request.VoucherCode);
        decimal taxable = Math.Max(0m, subtotal - discount);
        decimal tax = _taxProvider!.ComputeVat(taxable, "STANDARD");
        decimal finalTotal = taxable + tax;

        string summary = discount > 0m
            ? $"Giá bán lẻ tiêu chuẩn + Voucher {FixedVoucherCode} (-50.000đ)"
            : "Giá bán lẻ tiêu chuẩn (không áp dụng chiết khấu hạng thẻ)";

        return new PricingResult(subtotal, discount, tax, finalTotal, summary);
    }

    private static decimal ComputeFixedVoucherDiscount(decimal subtotal, string voucherCode)
    {
        bool eligible = subtotal >= MinSubtotalForVoucher
            && string.Equals(voucherCode?.Trim(), FixedVoucherCode, StringComparison.OrdinalIgnoreCase);
        return eligible ? FixedVoucherDiscount : 0m;
    }

    private void EnsureTaxDependencyBound()
    {
        if (_taxProvider is null)
        {
            throw new ContractViolationException(
                "comp.pricing.standard",
                "Required Interface",
                "Requires ITaxRuleProvider",
                "Chưa kết nối Required Interface ITaxRuleProvider cho cấu phần Định giá.");
        }
    }
}
