#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;

namespace Application.Services
{
    /// <summary>
    /// Abonelik ve Kredi sepetinin hediye çekleri (Lisanslar &gt; Hediye Çekleri). Sistem Yöneticisi çeki açar; müşteri kodu
    /// Sepetim'e yazar, indirimi ödeme servisi hesaplar. Bir şirket aynı çeki bir kez kullanır; ödenen ve onay bekleyen havale
    /// ödemeleri kullanım sayılır.
    /// </summary>
    public interface ISubscriptionVoucherService
    {
        /// <summary>Bütün çekler, kullanım sayılarıyla (yalnız Sistem Yöneticisi).</summary>
        Task<List<SubscriptionVoucherResponse>> GetAllAsync(CancellationToken cancellationToken = default);

        /// <summary>Çeki açar ya da kaydeder; kod tekil, kurallar denetlenir.</summary>
        Task<SubscriptionVoucherResponse> SaveAsync(SaveSubscriptionVoucherRequest request, CancellationToken cancellationToken = default);

        /// <summary>Kullanılmamış çeki siler; kullanılmış çek silinmez (pasife alınır).</summary>
        Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Şirketin sepette kullanabileceği çek: aktif, tarihi uygun, hakkı dolmamış, şirkete açık ve şirketin daha önce
        /// kullanmadığı. Değilse nedeniyle hata fırlatır.
        /// </summary>
        Task<SubscriptionVoucherTerms> GetUsableAsync(Guid companyId, string code, CancellationToken cancellationToken = default);
    }
}
