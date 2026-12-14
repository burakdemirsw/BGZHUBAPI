using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Persistance.Concretes.Services.Reading;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <summary>Uyarının şirketin seçtiği kanallarla çalışıp çalışamayacağı.</summary>
internal static class SmartAlertRuleAvailability
{
    /// <param name="selected">Şirketin izlediği kanallar.</param>
    /// <returns>Çalışamıyorsa neyin eksik olduğu; çalışabiliyorsa null.</returns>
    public static string? GetMissing(
        SmartAlertRequirement requirement, IReadOnlyCollection<SmartAlertChannel> selected, SmartAlertProductReader productReader, bool hasReturnClaims)
    {
        if (selected.Count == 0)
            return "Önce izlenecek satış kanalını seçin.";

        return requirement switch
        {
            SmartAlertRequirement.Products when !selected.Any(c => productReader.IsSupported(c.ProviderCode))
                => "Stok ve fiyat Ticimax ve ikas sitelerinden okunur; izlenen kanallarınız arasında bunlardan biri yok.",
            SmartAlertRequirement.ShipDeadline when !selected.Any(c => SmartAlertChannels.Get(c.ProviderCode).HasShipDeadline)
                => "Kargoya son verme süresini Trendyol, Hepsiburada ve Boyner bildirir; izlenen kanallarınız arasında bunlardan biri yok.",
            SmartAlertRequirement.Returns when !hasReturnClaims
                => "İadeler Sipariş Takip & İade uygulamasındaki taleplerden okunur; henüz iade talebiniz yok.",
            _ => null
        };
    }
}
