using System;
using COP.Contracts;

namespace Component.Tax.VietnamVat;

/// <summary>
/// Cấu phần chịu tải mức thấp (Load-Bearing Component) tính thuế GTGT theo quy định Việt Nam.
/// Tiền điều kiện {P}: taxableAmount >= 0
/// Hậu điều kiện {Q}: VatAmount == Round(taxableAmount * Rate, 0) && VatAmount >= 0
/// </summary>
[ComponentMetadata(
    componentId: "comp.tax.vn-vat8",
    displayName: "Cấu phần Thuế GTGT Việt Nam (VAT 8%)",
    version: "1.2.0",
    vendor: "SmartShop Core Lab",
    slotCategory: "Tax",
    providedContract: nameof(ITaxRuleProvider),
    requiredContracts: new string[0],
    preconditionSpec: "{P: taxableAmount >= 0}",
    postconditionSpec: "{Q: tax >= 0 && tax == Round(taxableAmount * 0.08)}",
    description: "Cấu phần chịu tải cung cấp dịch vụ tính thuế GTGT ưu đãi 8% cho các cấu phần Định giá.")]
public sealed class VietnamVatRuleComponent : ITaxRuleProvider
{
    private const decimal ReducedVatRate = 0.08m;
    private const decimal LuxuryVatRate = 0.10m;

    public decimal ComputeVat(decimal taxableAmount, string categoryCode)
    {
        if (taxableAmount < 0m)
        {
            throw new ContractViolationException(
                "comp.tax.vn-vat8",
                "Precondition {P}",
                "taxableAmount >= 0",
                "Giá trị tính thuế không được âm.");
        }

        decimal rate = string.Equals(categoryCode, "LUXURY", StringComparison.OrdinalIgnoreCase)
            ? LuxuryVatRate
            : ReducedVatRate;
        return Math.Round(taxableAmount * rate, 0, MidpointRounding.AwayFromZero);
    }

    public decimal GetStandardVatRate() => ReducedVatRate;
}
