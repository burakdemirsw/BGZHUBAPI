using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi'nin telefon bildirimleri. Bildirim kendi scope'unda (ayrı DbContext) hazırlanır ve hata
/// fırlatmaz: bildirim gitmese de senkron ve cevaplama etkilenmez. Tip şirkette kapalıysa bir şey yapmaz.
/// </summary>
public interface IMarketplaceQuestionPushNotifier
{
    /// <summary>Senkronda yeni gelen sorular (aynı pazaryeri). Açık ve son 24 saatte sorulmuş olanlar bildirilir.</summary>
    Task NotifyNewQuestionsAsync(Guid companyId, Guid companyExtensionId, IReadOnlyCollection<Guid> questionIds, CancellationToken cancellationToken = default);

    /// <summary>Otomatik cevaplamanın cevabını pazaryerine gönderdiği sorular (test modu hariç).</summary>
    Task NotifyAiAnsweredAsync(Guid companyId, IReadOnlyCollection<Guid> questionIds, CancellationToken cancellationToken = default);

    /// <summary>Otomatik cevaplamanın göndermeyip kontrole bıraktığı sorular.</summary>
    Task NotifyAiHeldAsync(Guid companyId, IReadOnlyCollection<Guid> questionIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Süresi şirketin ayarındaki saat içinde dolacak, daha önce bildirilmemiş açık sorular; tek bildirimde toplanır.
    /// Bildirilen soru sayısını döner.
    /// </summary>
    Task<int> NotifyDeadlinesAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Süresi önümüzdeki 24 saatte dolacak açık sorusu olan şirketler (süre bildirimi işi için).</summary>
    Task<List<Guid>> GetDeadlineCandidateCompanyIdsAsync(CancellationToken cancellationToken = default);
}
