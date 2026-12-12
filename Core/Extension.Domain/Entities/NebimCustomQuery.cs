using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// AI'ın sohbette yazıp Nebim'e kaydettiği özel sorgu. Sorgunun kendisi Nebim'dedir (<c>ai_custom_{Name}</c>); bu kayıt,
/// cevap getirmiş sorgunun sonraki sorularda baştan yazılmadan kullanılması ve ekranda listelenmesi içindir.
/// </summary>
public class NebimCustomQuery : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Nebim'deki ad, <c>ai_custom_</c> ön eki olmadan; şirkette tekildir.</summary>
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string SqlText { get; set; } = string.Empty;

    /// <summary>Virgülle ayrılmış parametre adları.</summary>
    public string? Parameters { get; set; }

    /// <summary>Virgülle ayrılmış kolon adları.</summary>
    public string? ResultColumns { get; set; }

    /// <summary>Kapalı sorgu sohbette kullanılmaz (ör. yanlış hesaplayan sorgu).</summary>
    public bool IsActive { get; set; }

    /// <summary>Sorgunun en son kayıt döndürdüğü zaman; boşsa sorgu henüz cevap getirmemiştir ve AI'a önerilmez.</summary>
    public DateTime? LastRunDate { get; set; }

    /// <summary>Sorgu yazılırken soruyu soran kullanıcı.</summary>
    public Guid? CreatedUserId { get; set; }

    public virtual Company Company { get; set; } = null!;
}
