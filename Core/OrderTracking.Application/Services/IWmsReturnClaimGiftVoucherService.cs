using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>Para iadesi yerine hediye çeki: onaylanmış talep için personel açar, kodu müşteriye SMS ile gider.</summary>
    public interface IWmsReturnClaimGiftVoucherService
    {
        /// <summary>Siparişin sitesinde hediye çeki buradan açılabiliyor mu.</summary>
        bool IsSupported(string extensionCode);

        /// <summary>İade tutarı + şirketin ek yüzdesi, kuruşa yuvarlanır.</summary>
        decimal CalculateAmount(decimal refundAmount, int bonusPercent);

        /// <summary>
        /// Çeki sitede açar ya da mağazanın kendi açtığı çekin kodunu talebe yazar. Talebin çeki zaten varsa hata fırlatılır.
        /// SMS gönderilemezse çek geçerli kalır, sebep yanıtta döner.
        /// </summary>
        Task<WmsReturnClaimGiftVoucherResponse> CreateAsync(
            Guid userId,
            WmsReturnClaimGiftVoucherRequest request,
            CancellationToken cancellationToken = default);
    }
}
