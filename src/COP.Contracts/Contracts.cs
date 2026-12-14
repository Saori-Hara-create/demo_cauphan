using System;
using System.Collections.Generic;

namespace COP.Contracts;

/// <summary>
/// Siêu dữ liệu tự mô tả (Self-Describing Metadata) nhúng trực tiếp vào tệp PE (.dll)
/// của cấu phần .NET theo chuẩn Kỹ nghệ phần mềm dựa trên cấu phần (CBSE).
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class ComponentMetadataAttribute : Attribute
{
    public string ComponentId { get; }
    public string DisplayName { get; }
    public string Version { get; }
    public string Vendor { get; }
    public string SlotCategory { get; }
    public string ProvidedContract { get; }
    public string[] RequiredContracts { get; }
    public string PreconditionSpec { get; }
    public string PostconditionSpec { get; }
    public string Description { get; }

    public ComponentMetadataAttribute(
        string componentId,
        string displayName,
        string version,
        string vendor,
        string slotCategory,
        string providedContract,
        string[] requiredContracts,
        string preconditionSpec,
        string postconditionSpec,
        string description)
    {
        ComponentId = componentId;
        DisplayName = displayName;
        Version = version;
        Vendor = vendor;
        SlotCategory = slotCategory;
        ProvidedContract = providedContract;
        RequiredContracts = requiredContracts ?? Array.Empty<string>();
        PreconditionSpec = preconditionSpec;
        PostconditionSpec = postconditionSpec;
        Description = description;
    }
}

/// <summary>
/// Ngoại lệ vi phạm hợp đồng giao diện (Design-by-Contract / Hoare Logic Violation)
/// phục vụ cô lập lỗi hộp đen và phân tích truy nguyên trách nhiệm (Blame Analysis).
/// </summary>
public sealed class ContractViolationException : Exception
{
    public string ComponentId { get; }
    public string ContractStage { get; }
    public string ViolatedRule { get; }

    public ContractViolationException(string componentId, string contractStage, string violatedRule, string message)
        : base(message)
    {
        ComponentId = componentId;
        ContractStage = contractStage;
        ViolatedRule = violatedRule;
    }
}

public enum CustomerTier
{
    Regular = 0,
    Silver = 1,
    Gold = 2,
    Platinum = 3
}

public sealed record OrderLineItem(
    string Sku,
    string ProductName,
    decimal UnitPrice,
    int Quantity,
    double WeightKg);

public sealed record OrderRequest(
    string OrderCode,
    string CustomerName,
    CustomerTier Tier,
    string Province,
    string VoucherCode,
    bool SimulateFault,
    IReadOnlyList<OrderLineItem> Items);

public sealed record PricingResult(
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal FinalMerchandiseTotal,
    string AppliedPolicySummary);

public sealed record ShippingQuote(
    string CarrierName,
    decimal ShippingFee,
    int EstimatedDays,
    string RouteNote);

public sealed record PaymentReceipt(
    string TransactionId,
    string ChannelName,
    decimal PaidAmount,
    string PaymentPayload,
    string Status);

public sealed record AuditEntry(
    string AuditId,
    DateTime TimestampUtc,
    string OrderCode,
    string Summary,
    IReadOnlyList<string> ExecutedComponents);

/// <summary>
/// Giao diện cung cấp quy tắc thuế (Cấu phần chịu tải mức thấp - Load-Bearing Component).
/// </summary>
public interface ITaxRuleProvider
{
    decimal ComputeVat(decimal taxableAmount, string categoryCode);
    decimal GetStandardVatRate();
}

/// <summary>
/// Hợp đồng giao diện Cấu phần Định giá & Khuyến mãi (Provided Interface: IPricingComponent).
/// </summary>
public interface IPricingComponent
{
    void BindTaxProvider(ITaxRuleProvider taxProvider);
    PricingResult CalculatePrice(OrderRequest request);
}

/// <summary>
/// Hợp đồng giao diện Cấu phần Vận chuyển (Provided Interface: IShippingComponent).
/// </summary>
public interface IShippingComponent
{
    ShippingQuote QuoteShipping(OrderRequest request);
}

/// <summary>
/// Hợp đồng giao diện Cấu phần Thanh toán (Provided Interface: IPaymentComponent).
/// </summary>
public interface IPaymentComponent
{
    PaymentReceipt ProcessPayment(OrderRequest request, decimal totalPayable);
}

/// <summary>
/// Hợp đồng giao diện Cấu phần Kiểm toán & Nhật ký sự kiện (Provided Interface: IAuditComponent).
/// </summary>
public interface IAuditComponent
{
    AuditEntry RecordTransaction(
        OrderRequest request,
        PricingResult pricing,
        ShippingQuote shipping,
        PaymentReceipt payment,
        IReadOnlyList<string> componentChain);
    IReadOnlyList<AuditEntry> GetRecentEntries();
}
