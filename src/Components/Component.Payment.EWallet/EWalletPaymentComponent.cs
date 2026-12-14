using System;
using System.Security.Cryptography;
using System.Text;
using COP.Contracts;

namespace Component.Payment.EWallet;

/// <summary>
/// Cấu phần Thanh toán Ví điện tử (E-Wallet Tokenization & HMAC Signature).
/// Có thể hoán đổi nóng thay thế VietQrPaymentComponent khi cổng ngân hàng bảo trì.
/// </summary>
[ComponentMetadata(
    componentId: "comp.payment.ewallet",
    displayName: "Cấu phần Ví điện tử SmartPay (HMAC-SHA256)",
    version: "2.0.1",
    vendor: "FinTech Vietnam Components",
    slotCategory: "Payment",
    providedContract: nameof(IPaymentComponent),
    requiredContracts: new string[0],
    preconditionSpec: "{P: totalPayable > 0 && totalPayable <= 50000000}",
    postconditionSpec: "{Q: PaidAmount == totalPayable && Signature.Length == 16}",
    description: "Xử lý thanh toán ví điện tử ký số HMAC-SHA256, đóng vai trò cấu phần thay thế nóng khi cổng QR gặp sự cố.")]
public sealed class EWalletPaymentComponent : IPaymentComponent
{
    private const decimal MaxWalletTransactionLimit = 50_000_000m;
    private const string SharedVerifyKey = "COP-ICTU-2026-KEY";

    public PaymentReceipt ProcessPayment(OrderRequest request, decimal totalPayable)
    {
        if (totalPayable <= 0m || totalPayable > MaxWalletTransactionLimit)
        {
            throw new ContractViolationException(
                "comp.payment.ewallet",
                "Precondition {P}",
                "0 < totalPayable <= 50,000,000 VND",
                $"Vi phạm hạn mức ví điện tử: {totalPayable:N0}đ nằm ngoài khoảng cho phép (0..50.000.000đ).");
        }

        if (request.SimulateFault)
        {
            // Trả về biên lai sai lệch số tiền để kiểm tra bộ kiểm chứng Hậu điều kiện {Q} của Container
            return new PaymentReceipt(
                "WAL-FAULT-999",
                "SmartPay E-Wallet",
                totalPayable - 10_000m,
                "CORRUPTED_SETTLEMENT_AMOUNT",
                "PARTIAL_MISMATCH");
        }

        string signature = ComputeShortHmac($"{request.OrderCode}|{totalPayable:F0}");
        string txId = $"WAL-{DateTime.UtcNow:HHmmss}-{signature[..6]}";

        return new PaymentReceipt(
            txId,
            "SmartPay E-Wallet (Tokenized)",
            totalPayable,
            $"HMAC256:{signature}",
            "AUTHORIZED_CAPTURED");
    }

    private static string ComputeShortHmac(string payload)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(SharedVerifyKey);
        byte[] dataBytes = Encoding.UTF8.GetBytes(payload);
        using HMACSHA256 hmac = new(keyBytes);
        return Convert.ToHexString(hmac.ComputeHash(dataBytes))[..16];
    }
}
