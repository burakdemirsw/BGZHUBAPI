using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Ticimax'ta üyeye hediye çeki açar ve çeki siteden geri okuyarak doğrular; indirimi istendiği gibi görünmeyen çekin kodu dönmez.
/// Çek açan bütün uygulamalar (iade talebi, sepet hatırlatma) bunu kullanır.
/// </summary>
public interface ITicimaxGiftVoucherIssuer
{
    /// <summary>Çekin sitedeki kodunu döner; doğrulanamazsa <c>TICIMAX_022</c> fırlatılır.</summary>
    Task<string> IssueAsync(Guid companyId, TicimaxGiftVoucherRequest request, CancellationToken cancellationToken = default);
}
