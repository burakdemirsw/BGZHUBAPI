using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// AI'ın Nebim için yazdığı ve kullanıcının kaydettirdiği özel sorgu. Metni yalnız buradadır, müşterinin Nebim veritabanına
/// kaydedilmez; sonraki sorularda baştan yazılmadan adıyla çalıştırılır ve ekranda listelenir.
/// </summary>
public class NebimCustomQuery : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Küçük İngilizce harf, rakam ve alt çizgi; şirkette tekildir.</summary>
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string SqlText { get; set; } = string.Empty;

    /// <summary>Virgülle ayrılmış parametre adları.</summary>
    public string? Parameters { get; set; }

    /// <summary>Virgülle ayrılmış kolon adları.</summary>
    public string? ResultColumns { get; set; }

    /// <summary>Sıralanan sonuç kolonu (ör. <c>SatisAdedi DESC</c>); boşsa ilk kolon. <c>null</c>: eski kayıt, sırası bilinmiyor.</summary>
    public string? OrderBy { get; set; }

    /// <summary>Kapalı sorgu sohbette kullanılmaz (ör. yanlış hesaplayan sorgu).</summary>
    public bool IsActive { get; set; }

    /// <summary>Sorgunun en son sonuç getirdiği zaman; kaydedilirken de yazılır. Boş olan eski kayıt AI'a önerilmez.</summary>
    public DateTime? LastRunDate { get; set; }

    /// <summary>Sorguyu kaydettiren kullanıcı.</summary>
    public Guid? CreatedUserId { get; set; }

    public virtual Company Company { get; set; } = null!;
}
