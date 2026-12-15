using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Otomasyonun müşteri listesindeki kişi (ör. kara liste, önemli müşteriler); firma otomasyonu kurarken kendisi yazar. Bu
/// müşteriden sipariş gelince uyarı açılır. Siparişte telefonundan ya da e-postasından tanınır; en az biri doludur.
/// </summary>
public class SmartAlertBlacklistCustomer : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Listenin otomasyonu; otomasyon silinince liste de silinir.</summary>
    public Guid? AutomationId { get; set; }

    /// <summary>Firmanın verdiği ad; uyarının başlığında görünür, eşleşmede kullanılmaz.</summary>
    public string FullName { get; set; } = string.Empty;

    public string? Phone { get; set; }
    public string? Email { get; set; }

    /// <summary>Neden listede (ör. kapıda ödemeli siparişi teslim almadı); uyarıda gösterilir.</summary>
    public string? Note { get; set; }
}
