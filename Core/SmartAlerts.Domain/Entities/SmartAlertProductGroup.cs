using System;
using Domain.Entities.Common;

namespace SmartAlerts.Domain.Entities;

/// <summary>
/// Şirketin adlandırdığı ürün grubu (ör. "Çok Satanlar"). Otomasyonda tek tek ürün yerine seçilir; gruba ürün eklenince ya da
/// çıkarılınca onu kullanan bütün otomasyonlar değişikliği hemen görür. Otomasyonda kullanılan grup silinmez.
/// </summary>
public class SmartAlertProductGroup : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Şirkette tekil; otomasyonun özetinde görünür.</summary>
    public string Name { get; set; } = string.Empty;
}

/// <summary>Gruptaki ürün ya da ürünün bir varyasyonu; ürün silinince satır da silinir.</summary>
public class SmartAlertProductGroupItem : BaseEntity
{
    public Guid GroupId { get; set; }
    public Guid ProductId { get; set; }

    /// <summary>Seçilen varyasyon (<see cref="SmartAlertProductVariant"/>); null ise ürünün bütün varyasyonları.</summary>
    public Guid? VariantId { get; set; }
}

/// <summary>Otomasyonun izlediği ürün grubu; grubun o anki ürünleri otomasyonun seçili ürünlerine katılır.</summary>
public class SmartAlertAutomationProductGroup : BaseEntity
{
    public Guid AutomationId { get; set; }
    public Guid GroupId { get; set; }
}
