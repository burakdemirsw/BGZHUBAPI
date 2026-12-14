using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;

namespace SmartAlerts.Application.Services;

/// <summary>
/// Bir uyarı durumu. Yeni durum = tanım (SmartAlertRuleCatalog) + bu arayüzü uygulayan sınıf + DI kaydı; tablo, ekran ve
/// bildirim ayarı kendiliğinden gelir.
/// </summary>
public interface ISmartAlertRule
{
    string Code { get; }

    /// <summary>Şirkette şu an geçerli durumları bulur; uyarıyı açma, kapatma ve bildirme çağırana aittir.</summary>
    Task<SmartAlertRuleResult> EvaluateAsync(SmartAlertRuleContext context, CancellationToken cancellationToken = default);

    /// <summary>Bildirilecek durumların (en az bir) tek bildirimdeki metni.</summary>
    SmartAlertNotificationText Describe(IReadOnlyList<SmartAlertFinding> findings);
}
