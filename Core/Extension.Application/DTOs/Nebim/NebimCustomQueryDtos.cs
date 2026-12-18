using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Nebim;

/// <summary>Özel Sorgular ekranındaki satır.</summary>
/// <param name="Parameters">Virgülle ayrılmış parametre adları.</param>
/// <param name="ResultColumns">Virgülle ayrılmış kolon adları.</param>
/// <param name="LastRunDate">Sorgunun en son sonuç getirdiği zaman.</param>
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

/// <summary>Kayıtlı sorgu, metniyle: sohbette çalıştırılır ve güncellenir.</summary>
/// <param name="OrderBy">Sıralanan sonuç kolonları, virgülle (ör. <c>SatisAdedi DESC, UrunKodu</c>); boşsa ilk kolon.</param>
public record NebimCustomQueryText(string Name, string Description, string SqlText, string? Parameters, string? ResultColumns, string? OrderBy);

/// <param name="Replace">Aynı addaki kayıt güncellenir.</param>
/// <param name="SaveAsNew">Aynı bilgileri gösteren başka kayıt olsa da yeni kayıt açılır (kullanıcı böyle seçti).</param>
public record SaveNebimCustomQueryRequest(string? Name, string? Description, string? SqlText, string? OrderBy, bool Replace, bool SaveAsNew);

/// <param name="Saved">Kaydedilen sorgu; kaydedilmediyse <c>null</c>.</param>
/// <param name="Reason">Neden kaydedilmediği; kaydedildiyse <c>null</c>.</param>
/// <param name="SimilarQueries">Aynı bilgileri gösteren kayıtlar; doluysa hangisinin istendiği kullanıcıya sorulur.</param>
public record NebimCustomQuerySaveResult(NebimCustomQueryText? Saved, string? Reason, IReadOnlyList<NebimCustomQueryCatalogItem> SimilarQueries);

public record SetNebimCustomQueryActiveRequest(bool IsActive);

/// <summary>Sohbette kullanılabilen kayıtlı sorgular; AI'a talimatla verilir.</summary>
/// <param name="HasMore">Listeye sığmayan sorgu var mı.</param>
public record NebimCustomQueryCatalog(IReadOnlyList<NebimCustomQueryCatalogItem> Queries, bool HasMore);

public record NebimCustomQueryCatalogItem(string Name, string Description, string? Parameters, string? ResultColumns);
