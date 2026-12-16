#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>Uygulamanın AI Sohbet'ten yapılabilen işinin türü.</summary>
public enum AiAppActionKind
{
    /// <summary>Yalnız okur; onaysız çalışır.</summary>
    Read,

    /// <summary>Ayar ya da kayıt değiştirir; kullanıcı sohbette onaylamadan çalışmaz.</summary>
    Change
}

/// <summary>AI Sohbet'ten yapılabilen iş: bir uygulama ekranındaki işin API ucu.</summary>
/// <param name="Name">İşin değişmeyen adı, ör. smart_alerts.save_automation.</param>
/// <param name="AppName">Uygulamanın ekrandaki adı.</param>
/// <param name="Kind">Okuma mı, değişiklik mi.</param>
/// <param name="Description">İşin müşterinin diliyle açıklaması.</param>
/// <param name="ArgumentsSchemaJson">İsteğin JSON şeması; istek almayan işte null.</param>
/// <param name="CurrentValueAction">Değişecek kaydın bugünkü hâlini okuyan iş; yoksa null.</param>
/// <param name="RequiresArguments">İşin zorunlu alanı var mı (ör. kaydın kimliği); yoksa alansız çağrılabilir.</param>
/// <param name="Guidance">İşin ayrıntısında gösterilen uyarı (alanların anlamı, yan etkisi); yoksa null.</param>
public sealed record AiAppActionInfo(
    string Name,
    string AppName,
    AiAppActionKind Kind,
    string Description,
    string? ArgumentsSchemaJson,
    string? CurrentValueAction,
    bool RequiresArguments = false,
    string? Guidance = null);

/// <param name="Success">İş yapıldı mı.</param>
/// <param name="DataJson">Ucun döndüğü veri (JSON); başarısızsa null.</param>
/// <param name="Error">Kullanıcıya söylenebilecek hata; başarılıysa null.</param>
public sealed record AiAppActionResult(bool Success, string? DataJson, string? Error);

/// <summary>
/// Uygulamaların AI Sohbet'e açılan işleri (API'de <c>[AiAction]</c> ile işaretli uçlar). İş soran kullanıcı adına, ekranın
/// yetki denetimlerinden (uygulama lisansı, menü, şirket) geçerek çalışır: kullanıcının ekrandan yapamadığı iş sohbetten de
/// yapılamaz.
/// </summary>
public interface IAiAppActionGateway
{
    /// <summary>Kullanıcının kullanabildiği işler, uygulamaya göre sıralı.</summary>
    Task<IReadOnlyList<AiAppActionInfo>> GetActionsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>İşi uca göndermeden denetler; yapılabiliyorsa null, yapılamıyorsa nedeni.</summary>
    Task<string?> ValidateAsync(
        Guid userId, string actionName, AiAppActionKind kind, string? argumentsJson, CancellationToken cancellationToken = default);

    /// <summary>
    /// İşi kullanıcı adına çalıştırır. Türü <paramref name="kind"/> olmayan iş çalışmaz. <paramref name="companyId"/> sohbetin
    /// şirketidir; isteğinde şirket alanı olan uca bu yazılır.
    /// </summary>
    Task<AiAppActionResult> ExecuteAsync(
        Guid userId,
        Guid companyId,
        string actionName,
        AiAppActionKind kind,
        string? argumentsJson,
        CancellationToken cancellationToken = default);
}
