using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// Veritabanında tutulan extension function tool tanımı.
/// NebimQuery'nin extension karşılığıdır: bir extension'a bağlı, LLM'e sunulacak tool adı, açıklaması ve parametre şeması burada saklanır.
/// CompanyId null ise tanım tüm şirketler için geçerlidir.
/// Sohbette yalnız genel olarak açık (<see cref="IsActive"/>) ve şirketin izin verdiği araçlar kullanılır.
/// </summary>
public class ExtensionFunctionTool : BaseEntity
{
    public Guid ExtensionId { get; set; }
    public Guid? CompanyId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string ToolDescription { get; set; } = string.Empty;
    public string? ParametersJson { get; set; }
    public string? SchemaJson { get; set; }
    public string? ExamplePrompt { get; set; }
    public bool IsActive { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 30;
    public int SortOrder { get; set; }

    /// <summary>Aracın tipi (<see cref="ExtensionToolTypes"/>): okuma ya da yazma. Kod aracı için açılıştaki eşitleme yazar.</summary>
    public string ToolType { get; set; } = ExtensionToolTypes.Read;

    /// <summary>Şirket kendi seçimini yapmadıysa araç şirketin sohbetinde açık mı (bkz. <see cref="CompanyExtensionToolPermission"/>).</summary>
    public bool IsAllowedByDefault { get; set; } = true;

    /// <summary>Araç İzinleri ekranında müşterinin diliyle görünen ad; boşsa açıklamanın ilk cümlesi gösterilir.</summary>
    public string? DisplayName { get; set; }

    public virtual ExtensionDefinition Extension { get; set; } = null!;
    public virtual Company? Company { get; set; }
}
