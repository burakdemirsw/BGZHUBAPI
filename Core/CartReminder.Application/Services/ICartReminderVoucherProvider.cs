using System;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>
/// Sitede hediye çeki açar. Yeni site <see cref="ICartReminderOrderSource"/> ile birlikte bunu da yazar; yazmazsa o sitede çek
/// açılamaz, hatırlatma çeksiz gider.
/// </summary>
public interface ICartReminderVoucherProvider
{
    /// <summary>Eklentinin kodu (dbo.ExtensionDefinitions.Code, küçük harf).</summary>
    string ProviderCode { get; }

    /// <summary>
    /// Çeki yalnız siparişin müşterisine açar ve kodunu döner. Açılamazsa ya da istenen indirimle açıldığı doğrulanamazsa hata
    /// verir; hatalı çekin kodu dönmez.
    /// </summary>
    Task<string> IssueAsync(Guid companyId, CartReminderVoucherIssue issue, CancellationToken cancellationToken = default);

    /// <summary>Çekin sınırlanabileceği kategoriler ve markalar.</summary>
    Task<CartReminderVoucherScopesResponse> GetScopesAsync(Guid companyId, CancellationToken cancellationToken = default);
}
