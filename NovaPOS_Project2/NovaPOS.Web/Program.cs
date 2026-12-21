using System;
using System.Collections.Generic;
using System.IO;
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

// Nạp động trực tiếp kho 8 tệp nhị phân .dll hộp đen (ưu tiên ./plugins nội bộ của Project 2)
string projectRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, ".."));
string pluginDir = Path.Combine(projectRoot, "plugins");
ComponentContainer posContainer = new(pluginDir);
posContainer.DiscoverAndVerifyAssemblies();

var catalog = new List<NovaProduct>
{
    new("LAP-THINK", "Laptop ThinkPad X1 Carbon", 28500000m, 1.15, "Máy tính", "Intel Core Ultra 7 · 32GB · 1TB"),
    new("MON-27Q", "Màn hình 27\" 2K IPS 100Hz", 5400000m, 4.80, "Hiển thị", "QHD 2560×1440 · 99% sRGB"),
    new("RAM-32G", "Kit RAM DDR5 32GB 5600MHz", 2650000m, 0.25, "Linh kiện", "Dual-Channel 2×16GB · CL36"),
    new("SSD-1TB", "Ổ cứng NVMe Gen4 1TB", 1850000m, 0.40, "Lưu trữ", "Đọc 7400MB/s · Tản nhiệt nhôm"),
    new("KB-MECH", "Bàn phím cơ không dây 75%", 1150000m, 1.20, "Phụ kiện", "Hot-Swap · 3 Mode · Pin 4000mAh"),
    new("MOU-PRO", "Chuột Ergonomic Pro 8K", 890000m, 0.20, "Phụ kiện", "Siêu nhẹ 58g · USB-C / 2.4GHz")
};

object syncLock = new();

WebApplication app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/pos/info", () =>
{
    var comps = posContainer.GetAllComponents();
    return Results.Ok(new
    {
        appName = "NovaPOS Retail Terminal (Standalone Project 2)",
        port = 5299,
        reusedPluginDirectory = posContainer.PluginDirectory,
        reusedAssembliesCount = comps.Count,
        binaryOnlyReuse = true,
        catalog,
        components = comps,
        activeBindings = posContainer.GetActiveSlotBindings()
    });
});

app.MapPost("/api/pos/quote-compare", (NovaCheckoutRequest dto) =>
{
    if (dto.Items is null || dto.Items.Count == 0)
        return Results.BadRequest(new { error = "Giỏ hàng POS đang trống." });

    lock (syncLock)
    {
        var req = new OrderRequest(
            OrderCode: string.IsNullOrWhiteSpace(dto.OrderCode) ? $"NPOS-{DateTime.Now:HHmmss}" : dto.OrderCode,
            CustomerName: string.IsNullOrWhiteSpace(dto.CustomerName) ? "Khách lẻ tại quầy" : dto.CustomerName,
            Tier: dto.Tier,
            Province: string.IsNullOrWhiteSpace(dto.Province) ? "Thái Nguyên" : dto.Province,
            VoucherCode: dto.VoucherCode ?? string.Empty,
            SimulateFault: false,
            Items: dto.Items
        );

        posContainer.ActivateComponent(string.IsNullOrWhiteSpace(dto.ShippingComponentId) ? "comp.shipping.ghn-adapter" : dto.ShippingComponentId);
        posContainer.ActivateComponent(string.IsNullOrWhiteSpace(dto.PaymentComponentId) ? "comp.payment.vietqr" : dto.PaymentComponentId);

        posContainer.ActivateComponent("comp.pricing.standard");
        OrderPipelineExecutionResult stdRes = posContainer.ExecuteOrderPipeline(req);

        posContainer.ActivateComponent("comp.pricing.tiered-vip");
        OrderPipelineExecutionResult vipRes = posContainer.ExecuteOrderPipeline(req);

        if (!string.IsNullOrWhiteSpace(dto.PricingComponentId))
            posContainer.ActivateComponent(dto.PricingComponentId);

        decimal savings = (stdRes.Success && vipRes.Success) ? stdRes.GrandTotal - vipRes.GrandTotal : 0m;
        return Results.Ok(new
        {
            orderCode = req.OrderCode,
            standardQuote = stdRes,
            vipQuote = vipRes,
            savingsWithVip = savings
        });
    }
});

app.MapPost("/api/pos/checkout", (NovaCheckoutRequest dto) =>
{
    lock (syncLock)
    {
        if (!string.IsNullOrWhiteSpace(dto.PricingComponentId))
            posContainer.ActivateComponent(dto.PricingComponentId);
        if (!string.IsNullOrWhiteSpace(dto.ShippingComponentId))
            posContainer.ActivateComponent(dto.ShippingComponentId);
        if (!string.IsNullOrWhiteSpace(dto.PaymentComponentId))
            posContainer.ActivateComponent(dto.PaymentComponentId);

        var req = new OrderRequest(
            OrderCode: string.IsNullOrWhiteSpace(dto.OrderCode) ? $"NPOS-{DateTime.Now:HHmmss}" : dto.OrderCode,
            CustomerName: string.IsNullOrWhiteSpace(dto.CustomerName) ? "Khách lẻ tại quầy" : dto.CustomerName,
            Tier: dto.Tier,
            Province: string.IsNullOrWhiteSpace(dto.Province) ? "Thái Nguyên" : dto.Province,
            VoucherCode: dto.VoucherCode ?? string.Empty,
            SimulateFault: false,
            Items: dto.Items ?? new List<OrderLineItem>()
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

app.Run("http://localhost:5299");

public sealed record NovaProduct(string Sku, string Name, decimal UnitPrice, double WeightKg, string Category, string Specs);

public sealed record NovaCheckoutRequest(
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
