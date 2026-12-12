#nullable enable

using System.Collections.Generic;

namespace Application.DTOs.DatabaseSchema;

/// <summary>
/// Veritabanının tabloları, kolonları ve tablolar arası ilişkileri. Yalnız tanım taşır, tablo verisi dönmez.
/// </summary>
/// <param name="Groups">Tablosu olan gruplar; ekrandaki sırayla (önce uygulamalar, sonra ortak tablolar).</param>
public record DatabaseSchemaResponse(
    IReadOnlyList<DatabaseSchemaGroupResponse> Groups,
    IReadOnlyList<DatabaseTableResponse> Tables,
    IReadOnlyList<DatabaseRelationResponse> Relations);

/// <summary>
/// Tabloların toplandığı başlık.
/// </summary>
/// <param name="Code">Uygulama grubunda uygulamanın kodu (örn. ORDER_SMS), ortak gruplarda sabit kod.</param>
/// <param name="IsApp">Grup bir uygulamanın kendi tabloları mı; false ise birden çok uygulamanın kullandığı tablolar.</param>
public record DatabaseSchemaGroupResponse(string Code, string Title, bool IsApp);

/// <summary>
/// Tablo.
/// </summary>
/// <param name="Name">dbo dışındaki tabloda şema adıyla birlikte (örn. "hangfire.Job"); ilişkiler tabloyu bu adla gösterir.</param>
public record DatabaseTableResponse(string Name, string GroupCode, IReadOnlyList<DatabaseColumnResponse> Columns);

/// <summary>
/// Kolon.
/// </summary>
/// <param name="DataType">Uzunluğuyla birlikte SQL tipi (örn. "nvarchar(200)", "decimal(18,2)").</param>
/// <param name="DefaultValue">Varsayılan değerin SQL ifadesi; yoksa boş.</param>
public record DatabaseColumnResponse(
    string Name,
    string DataType,
    bool IsNullable,
    bool IsPrimaryKey,
    bool IsIdentity,
    string? DefaultValue);

/// <summary>
/// Yabancı anahtar: FromTable'daki FromColumns, ToTable'daki ToColumns'a bağlıdır (kolonlar aynı sırada eşleşir).
/// </summary>
/// <param name="DeleteRule">Bağlı olunan kayıt silinince ne olduğu: NO_ACTION, CASCADE, SET_NULL, SET_DEFAULT.</param>
public record DatabaseRelationResponse(
    string Name,
    string FromTable,
    IReadOnlyList<string> FromColumns,
    string ToTable,
    IReadOnlyList<string> ToColumns,
    string DeleteRule);
