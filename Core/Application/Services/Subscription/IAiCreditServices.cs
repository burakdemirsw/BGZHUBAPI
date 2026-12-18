#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Domain.Entities;

namespace Application.Services
{
    /// <summary>
    /// Şirketin AI kredisi. AI çalıştıran her yer işe başlamadan <see cref="HasCreditAsync"/> ya da
    /// <see cref="EnsureCreditAsync"/> çağırır; harcama, AI isteği loglanırken kendiliğinden düşülür.
    /// </summary>
    public interface IAiCreditService
    {
        /// <summary>
        /// Uygulama (AppCodes) AI çalıştırabilir mi: lisansı sürüyor ve şirketin kredisi var. Kredi bütün uygulamalarda ortaktır.
        /// Başlamış cevap yarıda kesilmediği için yalnız işin başında sorulur. Kredi okunamazsa true
        /// döner: faturalamadaki hata müşterinin AI'ını durdurmaz.
        /// </summary>
        Task<bool> HasCreditAsync(Guid companyId, string appCode, CancellationToken cancellationToken = default);

        /// <summary>Uygulamanın lisansı yoksa <c>AppNotInPlan</c>, kredi bittiyse <c>AiCreditExhausted</c> fırlatır.</summary>
        Task EnsureCreditAsync(Guid companyId, string appCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Şirketin şu an harcayabileceği kredi (USD); uzun cevap bu tutara gelince toparlanır. Cüzdanı yoksa (lisanssız kullanım)
        /// ya da okunamazsa sınır yoktur, null.
        /// </summary>
        Task<decimal?> GetSpendableUsdAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>AI isteğinin maliyetini düşer; kredi azaldıysa ya da bittiyse bir kez haber verir.</summary>
        Task ChargeAsync(Guid companyId, decimal costUsd, CancellationToken cancellationToken = default);

        /// <summary>Kredi durumu; hiç lisansı olmamış ve kredi yüklenmemiş şirkette null (cüzdanı yoktur).</summary>
        Task<AiCreditStatus?> GetStatusAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>Birden çok şirketin kredi durumu; kredisi olmayan şirket sonuçta yer almaz.</summary>
        Task<IReadOnlyDictionary<Guid, AiCreditStatus>> GetStatusesAsync(IReadOnlyCollection<Guid> companyIds, CancellationToken cancellationToken = default);

        /// <summary>Krediyi cüzdana ekler ve hareket kaydı yazar; çağıranın transaction'ı içinde çalışır.</summary>
        Task AddAsync(AiCreditEntry entry, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deneme ortamı: kalan krediyi <see cref="ChargeAsync"/> ile harcar (keepLowBalance'ta uyarı sınırının yarısı kalır).
        /// AI isteği kaydı yazılmaz. Cüzdan yoksa null.
        /// </summary>
        Task<AiCreditStatus?> SpendForTestAsync(Guid companyId, bool keepLowBalance, CancellationToken cancellationToken = default);
    }

    /// <summary>Kredi kuralları: kâr payı, kredi / dolar oranı, yükleme sınırları.</summary>
    public interface IAiCreditSettingsService
    {
        /// <summary>Geçerli kurallar (kısa süre önbelleklenir; dönen nesne değiştirilmez).</summary>
        Task<AiCreditSetting> GetAsync(CancellationToken cancellationToken = default);
        Task<AiCreditSettingsResponse> GetDetailAsync(CancellationToken cancellationToken = default);
        Task SaveAsync(SaveAiCreditSettingsRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Alınan TL tutarın (KDV hariç; havale vb.) kredi karşılığı, güncel kurla.</summary>
        Task<AiCreditQuote> QuoteAsync(decimal amountTry, CancellationToken cancellationToken = default);

        /// <summary>Müşterinin seçtiği dolar tutarın (KDV hariç) kredi ve güncel kurla TL karşılığı.</summary>
        Task<AiCreditQuote> QuoteUsdAsync(decimal amountUsd, CancellationToken cancellationToken = default);

        /// <summary>Müşterinin yükleme alanı; kur okunamadıysa null.</summary>
        Task<AiCreditLoadOptions?> GetLoadOptionsAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>Sistem Yöneticisi'nin şirkete kredi eklemesi.</summary>
    public interface IAiCreditAdminService
    {
        Task AddAsync(AddAiCreditRequest request, Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>Kredi azalınca / bitince Şirket Yöneticisi'ne e-posta ve telefon bildirimi.</summary>
    public interface IAiCreditNotifier
    {
        Task NotifyAsync(Guid companyId, byte alertLevel, AiCreditStatus status, CancellationToken cancellationToken = default);
    }
}
