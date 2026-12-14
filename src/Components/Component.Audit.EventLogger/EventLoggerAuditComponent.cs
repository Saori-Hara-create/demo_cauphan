using System;
using System.Collections.Generic;
using System.Linq;
using COP.Contracts;

namespace Component.Audit.EventLogger;

/// <summary>
/// Cấu phần Kiểm toán & Nhật ký giao dịch hộp đen (Immutable In-Memory Audit Component).
/// </summary>
[ComponentMetadata(
    componentId: "comp.audit.event-logger",
    displayName: "Cấu phần Kiểm toán & Nhật ký Giao dịch",
    version: "1.0.4",
    vendor: "SmartShop Core Lab",
    slotCategory: "Audit",
    providedContract: nameof(IAuditComponent),
    requiredContracts: new string[0],
    preconditionSpec: "{P: Payment != null && ComponentChain.Count >= 4}",
    postconditionSpec: "{Q: RecentEntries.Contains(NewAuditEntry)}",
    description: "Lưu vết bất biến toàn bộ chuỗi cấu phần .dll đã tham gia xử lý đơn hàng phục vụ đối soát và kiểm toán.")]
public sealed class EventLoggerAuditComponent : IAuditComponent
{
    private const int MaxRetainedEntries = 30;
    private readonly object _gate = new();
    private readonly LinkedList<AuditEntry> _entries = new();
    private int _sequence = 1000;

    public AuditEntry RecordTransaction(
        OrderRequest request,
        PricingResult pricing,
        ShippingQuote shipping,
        PaymentReceipt payment,
        IReadOnlyList<string> componentChain)
    {
        lock (_gate)
        {
            _sequence++;
            string id = $"AUD-{_sequence}";
            string summary = $"Đơn {request.OrderCode} ({request.CustomerName} - {request.Tier}): "
                + $"Hàng {pricing.FinalMerchandiseTotal:N0}đ + Ship {shipping.ShippingFee:N0}đ = {payment.PaidAmount:N0}đ [{payment.TransactionId}]";

            AuditEntry entry = new(id, DateTime.UtcNow, request.OrderCode, summary, componentChain.ToArray());
            _entries.AddFirst(entry);
            while (_entries.Count > MaxRetainedEntries)
            {
                _entries.RemoveLast();
            }

            return entry;
        }
    }

    public IReadOnlyList<AuditEntry> GetRecentEntries()
    {
        lock (_gate)
        {
            return _entries.ToList();
        }
    }
}
