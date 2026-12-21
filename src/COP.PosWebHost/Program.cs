using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using COP.Container;
using COP.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(opts =>
{
    opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Tái sử dụng trực tiếp kho 8 tệp .dll hộp đen của Project 1 (không biên dịch lại, không copy mã nguồn)
string solutionRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", ".."));
string pluginDir = Path.Combine(solutionRoot, "plugins");
ComponentContainer posContainer = new(pluginDir);
posContainer.DiscoverAndVerifyAssemblies();

var posCatalog = new List<PosProductDto>
{
    new("LAP-THINK", "Laptop ThinkPad X1 Carbon Gen 12", 28500000m, 1.15, "Máy tính"),
    new("SSD-1TB", "Ổ cứng NVMe Gen4 1TB", 1850000m, 0.40, "Lưu trữ"),
    new("KB-MECH", "Bàn phím cơ không dây 75%", 1150000m, 1.20, "Phụ kiện"),
    new("MON-27Q", "Màn hình 27\" 2K IPS 100Hz", 5400000m, 4.80, "Hiển thị"),
    new("RAM-32G", "Kit RAM DDR5 32GB 5600MHz", 2650000m, 0.25, "Linh kiện"),
    new("MOU-PRO", "Chuột không dây Ergonomic Pro", 890000m, 0.20, "Phụ kiện")
};

object quoteLock = new();

WebApplication app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/pos/info", () =>
{
    var comps = posContainer.GetAllComponents();
    return Results.Ok(new
    {
        appName = "SmartShop POS & B2B Quote Terminal (Project 2)",
        port = 5299,
        reusedPluginDirectory = posContainer.PluginDirectory,
        reusedAssembliesCount = comps.Count,
        zeroSourceDependency = true,
        catalog = posCatalog,
        components = comps,
        activeBindings = posContainer.GetActiveSlotBindings()
    });
});

// So sánh báo giá song song bằng cách tái sử dụng đồng thời 2 cấu phần Định giá hộp đen (.dll)
app.MapPost("/api/pos/quote-compare", (PosCheckoutDto dto) =>
{
    if (dto.Items is null || dto.Items.Count == 0)
    {
        return Results.BadRequest(new { error = "Giỏ hàng POS đang trống." });
    }

    lock (quoteLock)
    {
        var req = new OrderRequest(
            OrderCode: string.IsNullOrWhiteSpace(dto.OrderCode) ? $"POS-{DateTime.Now:HHmmss}" : dto.OrderCode,
            CustomerName: string.IsNullOrWhiteSpace(dto.CustomerName) ? "Khách lẻ tại quầy" : dto.CustomerName,
            Tier: dto.Tier,
            Province: string.IsNullOrWhiteSpace(dto.Province) ? "Thái Nguyên" : dto.Province,
            VoucherCode: dto.VoucherCode ?? string.Empty,
            Items: dto.Items,
            SimulateFault: false
        );

        posContainer.ActivateComponent(string.IsNullOrWhiteSpace(dto.ShippingComponentId) ? "comp.shipping.ghn-adapter" : dto.ShippingComponentId);
        posContainer.ActivateComponent(string.IsNullOrWhiteSpace(dto.PaymentComponentId) ? "comp.payment.vietqr" : dto.PaymentComponentId);

        posContainer.ActivateComponent("comp.pricing.standard");
        OrderPipelineExecutionResult standardResult = posContainer.ExecuteOrderPipeline(req);

        posContainer.ActivateComponent("comp.pricing.tiered-vip");
        OrderPipelineExecutionResult vipResult = posContainer.ExecuteOrderPipeline(req);

        // Khôi phục lại cấu phần người dùng đang chọn
        if (!string.IsNullOrWhiteSpace(dto.PricingComponentId))
        {
            posContainer.ActivateComponent(dto.PricingComponentId);
        }

        decimal savings = (standardResult.Success && vipResult.Success)
            ? standardResult.GrandTotal - vipResult.GrandTotal
            : 0m;

        return Results.Ok(new
        {
            orderCode = req.OrderCode,
            standardQuote = standardResult,
            vipQuote = vipResult,
            savingsWithVip = savings,
            reusedDlls = new[]
            {
                "Component.Tax.VietnamVat.dll",
                "Component.Pricing.Standard.dll",
                "Component.Pricing.TieredVip.dll",
                dto.ShippingComponentId == "comp.shipping.internal" ? "Component.Shipping.InternalExpress.dll" : "Component.Shipping.GhnAdapter.dll",
                dto.PaymentComponentId == "comp.payment.ewallet" ? "Component.Payment.EWallet.dll" : "Component.Payment.VietQR.dll",
                "Component.Audit.EventLogger.dll"
            }
        });
    }
});

// Chốt hóa đơn POS thực tế qua chuỗi 5 cấu phần hộp đen tái sử dụng
app.MapPost("/api/pos/checkout", (PosCheckoutDto dto) =>
{
    lock (quoteLock)
    {
        if (!string.IsNullOrWhiteSpace(dto.PricingComponentId))
            posContainer.ActivateComponent(dto.PricingComponentId);
        if (!string.IsNullOrWhiteSpace(dto.ShippingComponentId))
            posContainer.ActivateComponent(dto.ShippingComponentId);
        if (!string.IsNullOrWhiteSpace(dto.PaymentComponentId))
            posContainer.ActivateComponent(dto.PaymentComponentId);

        var req = new OrderRequest(
            OrderCode: string.IsNullOrWhiteSpace(dto.OrderCode) ? $"POS-{DateTime.Now:HHmmss}" : dto.OrderCode,
            CustomerName: string.IsNullOrWhiteSpace(dto.CustomerName) ? "Khách lẻ tại quầy" : dto.CustomerName,
            Tier: dto.Tier,
            Province: string.IsNullOrWhiteSpace(dto.Province) ? "Thái Nguyên" : dto.Province,
            VoucherCode: dto.VoucherCode ?? string.Empty,
            Items: dto.Items ?? new List<OrderLineItem>(),
            SimulateFault: false
        );

        OrderPipelineExecutionResult result = posContainer.ExecuteOrderPipeline(req);
        return Results.Ok(new
        {
            receiptTimestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
            activeBindings = posContainer.GetActiveSlotBindings(),
            execution = result
        });
    }
});

app.MapGet("/api/pos/receipts", () => Results.Ok(posContainer.GetAuditLogs()));

app.Run("http://localhost:5299");

public sealed record PosProductDto(string Sku, string Name, decimal UnitPrice, double WeightKg, string Category);

public sealed record PosCheckoutDto(
    string? OrderCode,
    string? CustomerName,
    CustomerTier Tier,
    string? Province,
    string? VoucherCode,
    string? PricingComponentId,
    string? ShippingComponentId,
    string? PaymentComponentId,
    List<OrderLineItem> Items
);
