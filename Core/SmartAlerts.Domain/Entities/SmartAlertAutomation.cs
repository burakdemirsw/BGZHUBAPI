using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Şirketin kurduğu otomasyon: bir olay (ör. "stok belirlenen adedin altına indi"), sınırları, izlenen ürünler ya da müşteri
/// listesi. Olay sitenin bildirimiyle (webhook) gelince uyarı açılır ve telefona bildirilir. Aynı olaydan farklı koşullarla
/// birden çok otomasyon kurulabilir.
/// </summary>
public class SmartAlertAutomation : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Firmanın verdiği ad; uyarı listesinde ve telefon bildiriminin başlığında görünür.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>SmartAlertCodes.Triggers; konu (ürün, sipariş, müşteri) olayın tanımından gelir.</summary>
    public string TriggerCode { get; set; } = string.Empty;

    public bool IsEnabled { get; set; }

    /// <summary>Yalnız elle seçilen ürünlere (<see cref="SmartAlertAutomationProduct"/>) bakılsın mı.</summary>
    public bool OnlySelectedProducts { get; set; }

    /// <summary>Çalışmaya başladığı gün (Türkiye günü); null ise kurulunca başlar.</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>Çalıştığı son gün (Türkiye günü, dahil); null ise kapatılana kadar çalışır.</summary>
    public DateOnly? EndDate { get; set; }
}

/// <summary>Otomasyonun bir sınırının değeri (ör. "kaç adedin altına inince"); satırı yoksa olayın varsayılanı geçer.</summary>
public class SmartAlertAutomationValue : BaseEntity
{
    public Guid AutomationId { get; set; }
    public string ParameterKey { get; set; } = string.Empty;
    public int Value { get; set; }
}

/// <summary>Otomasyon için elle seçilen ürün ya da ürünün bir varyasyonu.</summary>
public class SmartAlertAutomationProduct : BaseEntity
{
    public Guid AutomationId { get; set; }
    public Guid ProductId { get; set; }

    /// <summary>Seçilen varyasyon (<see cref="SmartAlertProductVariant"/>); null ise ürünün bütün varyasyonları.</summary>
    public Guid? VariantId { get; set; }
}
