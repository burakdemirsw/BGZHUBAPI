using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Şirketin kara listesindeki müşteri; firma Uyarı Ayarları'nda kendisi yazar. Bu müşteriden sipariş gelince "Kara listedeki
/// müşteriden sipariş" uyarısı açılır. Siparişte telefonundan ya da e-postasından tanınır; en az biri doludur.
/// </summary>
public class SmartAlertBlacklistCustomer : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Firmanın verdiği ad; uyarının başlığında görünür, eşleşmede kullanılmaz.</summary>
    public string FullName { get; set; } = string.Empty;

    public string? Phone { get; set; }
    public string? Email { get; set; }

    /// <summary>Neden kara listede (ör. kapıda ödemeli siparişi teslim almadı); uyarıda gösterilir.</summary>
    public string? Note { get; set; }
}
