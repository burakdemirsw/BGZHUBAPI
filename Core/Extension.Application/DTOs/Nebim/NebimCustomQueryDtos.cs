using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Nebim;

/// <summary>Özel Sorgular ekranındaki satır.</summary>
/// <param name="Parameters">Virgülle ayrılmış parametre adları.</param>
/// <param name="ResultColumns">Virgülle ayrılmış kolon adları.</param>
/// <param name="LastRunDate">Sorgunun en son kayıt döndürdüğü zaman; boşsa henüz cevap getirmemiştir.</param>
public record NebimCustomQueryResponse(
    Guid Id,
    string Name,
    string Description,
    string? Parameters,
    string? ResultColumns,
    bool IsActive,
    DateTime? LastRunDate,
    string? CreatedByName,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Sorgunun SQL metni; listede taşınmaz, satır açılınca okunur.</summary>
public record NebimCustomQuerySqlResponse(Guid Id, string SqlText);

public record SetNebimCustomQueryActiveRequest(bool IsActive);

/// <summary>Sohbette cevap getirmiş sorgular; AI'a talimatla verilir.</summary>
/// <param name="HasMore">Listeye sığmayan sorgu var mı.</param>
public record NebimCustomQueryCatalog(IReadOnlyList<NebimCustomQueryCatalogItem> Queries, bool HasMore);

public record NebimCustomQueryCatalogItem(string Name, string Description, string? Parameters, string? ResultColumns);
