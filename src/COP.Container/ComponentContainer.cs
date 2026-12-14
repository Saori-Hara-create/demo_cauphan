using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using COP.Contracts;

namespace COP.Container;

public sealed record DiscoveredComponentDescriptor(
    string ComponentId,
    string DisplayName,
    string Version,
    string Vendor,
    string SlotCategory,
    string ProvidedContract,
    IReadOnlyList<string> RequiredContracts,
    string PreconditionSpec,
    string PostconditionSpec,
    string Description,
    string AssemblyFileName,
    long AssemblySizeBytes,
    string TypeFullName,
    string TypeMetadataTokenHex,
    string PrimaryMethodTokenHex,
    bool IsVerified,
    bool IsActive);

public sealed record ContractVerificationStep(
    int StepOrder,
    string SlotCategory,
    string ComponentId,
    string AssemblyFileName,
    string MethodTokenHex,
    string PreconditionFormula,
    bool PreconditionPassed,
    string ExecutionSummary,
    string PostconditionFormula,
    bool PostconditionPassed,
    double ElapsedMs);

public sealed record BlameDiagnosisReport(
    string FaultyComponentId,
    string FaultyAssemblyFile,
    string TypeMetadataTokenHex,
    string MethodMetadataTokenHex,
    string ViolatedStage,
    string ViolatedRule,
    string DiagnosticMessage,
    string IsolationAction);

public sealed record OrderPipelineExecutionResult(
    bool Success,
    string OrderCode,
    PricingResult? Pricing,
    ShippingQuote? Shipping,
    PaymentReceipt? Payment,
    AuditEntry? Audit,
    decimal GrandTotal,
    double TotalElapsedMs,
    IReadOnlyList<ContractVerificationStep> ContractTrace,
    BlameDiagnosisReport? BlameReport);

/// <summary>
/// Bộ chứa và Quản lý Cấu phần (COP Container & CBSE Repository):
/// Thực hiện 4 bước Đánh giá cấu phần của Crnkovic et al.: Find -> Select -> Verify -> Store,
/// hỗ trợ Hoán đổi nóng (Hot-Swap) ở thời gian chạy và Kiểm chứng hợp đồng Hoare {P} T {Q}.
/// </summary>
public sealed class ComponentContainer
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, (DiscoveredComponentDescriptor Meta, Type ImplType, object Instance)> _registry = new();
    private readonly Dictionary<string, string> _activeSlots = new();

    public string PluginDirectory { get; }

    public ComponentContainer(string pluginDirectory)
    {
        PluginDirectory = pluginDirectory;
    }

    /// <summary>
    /// Quét thư mục plugins/, đọc bảng Metadata tự mô tả trong tệp PE (.dll),
    /// kiểm chứng hợp đồng giao diện và nạp vào kho cấu phần (CBSE Find-Select-Verify-Store).
    /// </summary>
    public int DiscoverAndVerifyAssemblies()
    {
        if (!Directory.Exists(PluginDirectory))
        {
            Directory.CreateDirectory(PluginDirectory);
        }

        int discoveredCount = 0;
        string[] dllFiles = Directory.GetFiles(PluginDirectory, "Component.*.dll", SearchOption.TopDirectoryOnly);
        Array.Sort(dllFiles, StringComparer.OrdinalIgnoreCase);

        lock (_syncRoot)
        {
            foreach (string dllPath in dllFiles)
            {
                Assembly asm = Assembly.LoadFrom(dllPath);
                FileInfo fi = new(dllPath);

                foreach (Type candidate in asm.GetExportedTypes())
                {
                    if (candidate.IsAbstract || candidate.IsInterface)
                    {
                        continue;
                    }

                    ComponentMetadataAttribute? attr = candidate.GetCustomAttribute<ComponentMetadataAttribute>();
                    if (attr is null)
                    {
                        continue;
                    }

                    bool implementsProvided = candidate.GetInterfaces()
                        .Any(i => string.Equals(i.Name, attr.ProvidedContract, StringComparison.Ordinal));
                    ConstructorInfo? defaultCtor = candidate.GetConstructor(Type.EmptyTypes);
                    bool verified = implementsProvided && defaultCtor is not null;
                    if (!verified)
                    {
                        continue;
                    }

                    object instance = _registry.TryGetValue(attr.ComponentId, out var existing)
                        ? existing.Instance
                        : Activator.CreateInstance(candidate)!;

                    MethodInfo? primaryMethod = candidate.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                        .FirstOrDefault(m => !m.IsSpecialName);

                    string typeTokenHex = $"0x{candidate.MetadataToken:X8}";
                    string methodTokenHex = primaryMethod is not null
                        ? $"0x{primaryMethod.MetadataToken:X8}"
                        : "0x06000001";

                    if (!_activeSlots.ContainsKey(attr.SlotCategory))
                    {
                        _activeSlots[attr.SlotCategory] = attr.ComponentId;
                    }

                    bool isActive = string.Equals(_activeSlots[attr.SlotCategory], attr.ComponentId, StringComparison.Ordinal);

                    DiscoveredComponentDescriptor descriptor = new(
                        attr.ComponentId,
                        attr.DisplayName,
                        attr.Version,
                        attr.Vendor,
                        attr.SlotCategory,
                        attr.ProvidedContract,
                        attr.RequiredContracts,
                        attr.PreconditionSpec,
                        attr.PostconditionSpec,
                        attr.Description,
                        fi.Name,
                        fi.Length,
                        candidate.FullName ?? candidate.Name,
                        typeTokenHex,
                        methodTokenHex,
                        true,
                        isActive);

                    _registry[attr.ComponentId] = (descriptor, candidate, instance);
                    discoveredCount++;
                }
            }

            WireRequiredInterfacesLocked();
        }

        return discoveredCount;
    }

    public IReadOnlyList<DiscoveredComponentDescriptor> GetAllComponents()
    {
        lock (_syncRoot)
        {
            return _registry.Values
                .Select(v => v.Meta with
                {
                    IsActive = _activeSlots.TryGetValue(v.Meta.SlotCategory, out string? activeId)
                        && string.Equals(activeId, v.Meta.ComponentId, StringComparison.Ordinal)
                })
                .OrderBy(c => c.SlotCategory)
                .ThenBy(c => c.ComponentId)
                .ToList();
        }
    }

    public IReadOnlyDictionary<string, string> GetActiveSlotBindings()
    {
        lock (_syncRoot)
        {
            return new Dictionary<string, string>(_activeSlots);
        }
    }

    /// <summary>
    /// Hoán đổi nóng (Hot-Swap) cấu phần hộp đen tại thời gian chạy mà không cần biên dịch lại hệ thống.
    /// </summary>
    public DiscoveredComponentDescriptor ActivateComponent(string componentId)
    {
        lock (_syncRoot)
        {
            if (!_registry.TryGetValue(componentId, out var entry))
            {
                throw new InvalidOperationException($"Không tìm thấy cấu phần '{componentId}' trong kho CBSE.");
            }

            _activeSlots[entry.Meta.SlotCategory] = componentId;
            WireRequiredInterfacesLocked();
            return entry.Meta with { IsActive = true };
        }
    }

    public IReadOnlyList<AuditEntry> GetAuditLogs()
    {
        lock (_syncRoot)
        {
            if (_activeSlots.TryGetValue("Audit", out string? auditId) &&
                _registry.TryGetValue(auditId, out var entry) &&
                entry.Instance is IAuditComponent auditComp)
            {
                return auditComp.GetRecentEntries();
            }
            return Array.Empty<AuditEntry>();
        }
    }

    /// <summary>
    /// Thực thi quy trình xử lý đơn hàng xuyên qua chuỗi các cấu phần hộp đen đang được lắp ghép,
    /// đồng thời kiểm chứng tiền điều kiện {P} và hậu điều kiện {Q} theo Hệ tiên đề Hoare.
    /// </summary>
    public OrderPipelineExecutionResult ExecuteOrderPipeline(OrderRequest request)
    {
        Stopwatch totalWatch = Stopwatch.StartNew();
        List<ContractVerificationStep> trace = new();
        string currentComponentId = "COP.Container";

        (DiscoveredComponentDescriptor Meta, object Instance) taxEntry;
        (DiscoveredComponentDescriptor Meta, object Instance) pricingEntry;
        (DiscoveredComponentDescriptor Meta, object Instance) shippingEntry;
        (DiscoveredComponentDescriptor Meta, object Instance) paymentEntry;
        (DiscoveredComponentDescriptor Meta, object Instance) auditEntry;

        lock (_syncRoot)
        {
            WireRequiredInterfacesLocked();
            taxEntry = ResolveSlotLocked("Tax");
            pricingEntry = ResolveSlotLocked("Pricing");
            shippingEntry = ResolveSlotLocked("Shipping");
            paymentEntry = ResolveSlotLocked("Payment");
            auditEntry = ResolveSlotLocked("Audit");
        }

        try
        {
            // Bước 1: Cấu phần Định giá (kết nối Required Interface -> ITaxRuleProvider)
            currentComponentId = pricingEntry.Meta.ComponentId;
            Stopwatch stepWatch = Stopwatch.StartNew();
            VerifyOrderPreconditions(request, pricingEntry.Meta.ComponentId);

            IPricingComponent pricingComp = (IPricingComponent)pricingEntry.Instance;
            PricingResult pricing = pricingComp.CalculatePrice(request);

            if (pricing.FinalMerchandiseTotal < 0m || pricing.TaxAmount < 0m)
            {
                throw new ContractViolationException(
                    pricingEntry.Meta.ComponentId,
                    "Postcondition {Q}",
                    pricingEntry.Meta.PostconditionSpec,
                    "Hậu điều kiện định giá bị vi phạm: tổng tiền sau chiết khấu/thuế âm.");
            }
            stepWatch.Stop();
            trace.Add(new ContractVerificationStep(
                1,
                "Pricing (+Tax)",
                $"{pricingEntry.Meta.ComponentId} -> {taxEntry.Meta.ComponentId}",
                pricingEntry.Meta.AssemblyFileName,
                pricingEntry.Meta.PrimaryMethodTokenHex,
                pricingEntry.Meta.PreconditionSpec,
                true,
                $"{pricing.AppliedPolicySummary} | Tạm tính: {pricing.Subtotal:N0}đ, Giảm: {pricing.DiscountAmount:N0}đ, VAT: {pricing.TaxAmount:N0}đ",
                pricingEntry.Meta.PostconditionSpec,
                true,
                Math.Round(stepWatch.Elapsed.TotalMilliseconds, 3)));

            // Bước 2: Cấu phần Vận chuyển
            currentComponentId = shippingEntry.Meta.ComponentId;
            stepWatch.Restart();
            IShippingComponent shippingComp = (IShippingComponent)shippingEntry.Instance;
            ShippingQuote shipping = shippingComp.QuoteShipping(request);

            if (shipping.ShippingFee < 0m || shipping.EstimatedDays <= 0)
            {
                throw new ContractViolationException(
                    shippingEntry.Meta.ComponentId,
                    "Postcondition {Q}",
                    shippingEntry.Meta.PostconditionSpec,
                    "Hậu điều kiện vận chuyển bị vi phạm: phí vận chuyển âm hoặc thời gian giao <= 0.");
            }
            stepWatch.Stop();
            trace.Add(new ContractVerificationStep(
                2,
                "Shipping",
                shippingEntry.Meta.ComponentId,
                shippingEntry.Meta.AssemblyFileName,
                shippingEntry.Meta.PrimaryMethodTokenHex,
                shippingEntry.Meta.PreconditionSpec,
                true,
                $"{shipping.CarrierName}: Phí {shipping.ShippingFee:N0}đ ({shipping.EstimatedDays} ngày) - {shipping.RouteNote}",
                shippingEntry.Meta.PostconditionSpec,
                true,
                Math.Round(stepWatch.Elapsed.TotalMilliseconds, 3)));

            // Bước 3: Cấu phần Thanh toán
            currentComponentId = paymentEntry.Meta.ComponentId;
            stepWatch.Restart();
            decimal grandTotal = pricing.FinalMerchandiseTotal + shipping.ShippingFee;
            IPaymentComponent paymentComp = (IPaymentComponent)paymentEntry.Instance;
            PaymentReceipt payment = paymentComp.ProcessPayment(request, grandTotal);

            if (payment.PaidAmount != grandTotal || string.IsNullOrWhiteSpace(payment.TransactionId))
            {
                throw new ContractViolationException(
                    paymentEntry.Meta.ComponentId,
                    "Postcondition {Q}",
                    paymentEntry.Meta.PostconditionSpec,
                    "Hậu điều kiện thanh toán bị vi phạm: số tiền ghi nhận không khớp tổng thanh toán.");
            }
            stepWatch.Stop();
            trace.Add(new ContractVerificationStep(
                3,
                "Payment",
                paymentEntry.Meta.ComponentId,
                paymentEntry.Meta.AssemblyFileName,
                paymentEntry.Meta.PrimaryMethodTokenHex,
                paymentEntry.Meta.PreconditionSpec,
                true,
                $"{payment.ChannelName} [{payment.TransactionId}] - Đã thanh toán {payment.PaidAmount:N0}đ ({payment.Status})",
                paymentEntry.Meta.PostconditionSpec,
                true,
                Math.Round(stepWatch.Elapsed.TotalMilliseconds, 3)));

            // Bước 4: Cấu phần Kiểm toán & Nhật ký
            currentComponentId = auditEntry.Meta.ComponentId;
            stepWatch.Restart();
            string[] chain =
            {
                taxEntry.Meta.ComponentId,
                pricingEntry.Meta.ComponentId,
                shippingEntry.Meta.ComponentId,
                paymentEntry.Meta.ComponentId,
                auditEntry.Meta.ComponentId
            };
            IAuditComponent auditComp = (IAuditComponent)auditEntry.Instance;
            AuditEntry audit = auditComp.RecordTransaction(request, pricing, shipping, payment, chain);
            stepWatch.Stop();
            trace.Add(new ContractVerificationStep(
                4,
                "Audit",
                auditEntry.Meta.ComponentId,
                auditEntry.Meta.AssemblyFileName,
                auditEntry.Meta.PrimaryMethodTokenHex,
                auditEntry.Meta.PreconditionSpec,
                true,
                $"Đã lưu bản ghi kiểm toán bất biến #{audit.AuditId}",
                auditEntry.Meta.PostconditionSpec,
                true,
                Math.Round(stepWatch.Elapsed.TotalMilliseconds, 3)));

            totalWatch.Stop();
            return new OrderPipelineExecutionResult(
                true,
                request.OrderCode,
                pricing,
                shipping,
                payment,
                audit,
                grandTotal,
                Math.Round(totalWatch.Elapsed.TotalMilliseconds, 3),
                trace,
                null);
        }
        catch (ContractViolationException cve)
        {
            totalWatch.Stop();
            BlameDiagnosisReport blame = BuildBlameReport(cve.ComponentId, cve.ContractStage, cve.ViolatedRule, cve.Message);
            return new OrderPipelineExecutionResult(
                false,
                request.OrderCode,
                null,
                null,
                null,
                null,
                0m,
                Math.Round(totalWatch.Elapsed.TotalMilliseconds, 3),
                trace,
                blame);
        }
        catch (Exception ex)
        {
            totalWatch.Stop();
            BlameDiagnosisReport blame = BuildBlameReport(
                currentComponentId,
                "Runtime Execution (T)",
                "Component Stability Contract",
                ex.Message);
            return new OrderPipelineExecutionResult(
                false,
                request.OrderCode,
                null,
                null,
                null,
                null,
                0m,
                Math.Round(totalWatch.Elapsed.TotalMilliseconds, 3),
                trace,
                blame);
        }
    }

    private static void VerifyOrderPreconditions(OrderRequest request, string componentId)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            throw new ContractViolationException(
                componentId,
                "Precondition {P}",
                "Items.Count > 0 && ∀item: Quantity > 0 && UnitPrice >= 0",
                "Vi phạm tiền điều kiện {P}: Giỏ hàng rỗng (không có sản phẩm để định giá).");
        }

        foreach (OrderLineItem item in request.Items)
        {
            if (item.Quantity <= 0 || item.UnitPrice < 0m || item.WeightKg <= 0)
            {
                throw new ContractViolationException(
                    componentId,
                    "Precondition {P}",
                    "∀item: Quantity > 0 && UnitPrice >= 0 && WeightKg > 0",
                    $"Vi phạm tiền điều kiện {{P}} tại mã hàng '{item.Sku}': Số lượng ({item.Quantity}), đơn giá ({item.UnitPrice:N0}) hoặc khối lượng ({item.WeightKg} kg) không hợp lệ.");
            }
        }
    }

    private BlameDiagnosisReport BuildBlameReport(string componentId, string stage, string rule, string message)
    {
        lock (_syncRoot)
        {
            if (_registry.TryGetValue(componentId, out var entry))
            {
                return new BlameDiagnosisReport(
                    entry.Meta.ComponentId,
                    entry.Meta.AssemblyFileName,
                    entry.Meta.TypeMetadataTokenHex,
                    entry.Meta.PrimaryMethodTokenHex,
                    stage,
                    rule,
                    message,
                    $"Container đã cô lập lỗi tại ranh giới hộp đen '{entry.Meta.AssemblyFileName}' (không làm sập WebHost) và khuyến nghị Hot-Swap sang cấu phần dự phòng cùng hợp đồng {entry.Meta.ProvidedContract}.");
            }
        }

        return new BlameDiagnosisReport(
            componentId,
            "Unknown.dll",
            "0x02000000",
            "0x06000000",
            stage,
            rule,
            message,
            "Container đã chặn ngoại lệ ở tầng điều phối.");
    }

    private (DiscoveredComponentDescriptor Meta, object Instance) ResolveSlotLocked(string slot)
    {
        if (!_activeSlots.TryGetValue(slot, out string? compId) || !_registry.TryGetValue(compId, out var entry))
        {
            throw new InvalidOperationException($"Chưa lắp ghép cấu phần cho khe cắm '{slot}'.");
        }
        return (entry.Meta, entry.Instance);
    }

    private void WireRequiredInterfacesLocked()
    {
        if (!_activeSlots.TryGetValue("Tax", out string? taxId) || !_registry.TryGetValue(taxId, out var taxEntry))
        {
            return;
        }

        if (taxEntry.Instance is ITaxRuleProvider taxProvider)
        {
            foreach (var entry in _registry.Values)
            {
                if (entry.Instance is IPricingComponent pricingComp)
                {
                    pricingComp.BindTaxProvider(taxProvider);
                }
            }
        }
    }
}
