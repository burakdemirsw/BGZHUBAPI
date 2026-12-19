#nullable enable

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;

namespace Application.Services
{
    /// <summary>
    /// Lisans ve kredi ödemesinin havaleyle alındığı banka hesapları (Lisanslar &gt; Havale / EFT; mağazaların sohbetteki havale
    /// bilgisiyle ilgisi yoktur). Aktif hesap varsa müşteri sepetini havaleyle ödeyebilir.
    /// </summary>
    public interface ISubscriptionBankAccountService
    {
        /// <summary>Müşteriye gösterilen hesaplar (aktif olanlar, sırasıyla).</summary>
        Task<List<SubscriptionBankAccountResponse>> GetActiveAsync(CancellationToken cancellationToken = default);

        /// <summary>Bütün hesaplar (yalnız Sistem Yöneticisi).</summary>
        Task<List<SubscriptionBankAccountResponse>> GetAllAsync(CancellationToken cancellationToken = default);

        /// <summary>Listeyi olduğu gibi kaydeder: yeni hesap eklenir, listede olmayan silinir; IBAN doğrulanır.</summary>
        Task<List<SubscriptionBankAccountResponse>> SaveAsync(SaveSubscriptionBankAccountsRequest request, CancellationToken cancellationToken = default);
    }
}
