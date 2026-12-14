using System;
using COP.Contracts;

namespace Component.Payment.VietQR;

/// <summary>
/// Cấu phần Thanh toán Chuyển khoản VietQR Napas247 theo chuẩn Open Banking (Thông tư 64/2024/TT-NHNN).
/// </summary>
[ComponentMetadata(
    componentId: "comp.payment.vietqr",
    displayName: "Cấu phần Thanh toán VietQR Open Banking",
    version: "1.4.0",
    vendor: "FinTech Vietnam Components",
    slotCategory: "Payment",
    providedContract: nameof(IPaymentComponent),
    requiredContracts: new string[0],
    preconditionSpec: "{P: totalPayable > 0}",
    postconditionSpec: "{Q: PaidAmount == totalPayable && TransactionId.StartsWith('VQR-')}",
    description: "Sinh chuỗi EMVCo VietQR Napas247 động và xác nhận đối soát tức thời qua cổng Open API.")]
public sealed class VietQrPaymentComponent : IPaymentComponent
{
    private const string AcquirerBin = "970436";
    private const string MerchantAccount = "1029384756";

    public PaymentReceipt ProcessPayment(OrderRequest request, decimal totalPayable)
    {
        if (totalPayable <= 0m)
        {
            throw new ContractViolationException(
                "comp.payment.vietqr",
                "Precondition {P}",
                "totalPayable > 0",
                "Số tiền thanh toán VietQR phải lớn hơn 0.");
        }

        if (request.SimulateFault)
        {
            throw new ContractViolationException(
                "comp.payment.vietqr",
                "Postcondition {Q} / Timeout",
                "BankGatewayLatency <= 3000ms && PaidAmount == totalPayable",
                "Mô phỏng sự cố COTS: Cổng đối soát ngân hàng phản hồi quá hạn (Timeout > 3000ms) và trả về số tiền đối soát 0đ.");
        }

        string txId = $"VQR-{DateTime.UtcNow:HHmmss}-{Math.Abs(request.OrderCode.GetHashCode()) % 9000 + 1000}";
        string qrPayload = $"00020101021238540010A00000072701240006{AcquirerBin}0110{MerchantAccount}530370454{(int)totalPayable}5802VN62150811{request.OrderCode}";

        return new PaymentReceipt(
            txId,
            "VietQR Napas247 (Open Banking API)",
            totalPayable,
            qrPayload,
            "CONFIRMED_INSTANT");
    }
}
