using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.AiAppModel;

/// <summary>Seçimin geldiği yer: şirketin seçimi, uygulamanın genel varsayılanı ya da ilk aktif sağlayıcı.</summary>
public static class AiAppModelSources
{
    public const string Company = "company";
    public const string General = "general";
    public const string Default = "default";
}

/// <summary>Bir uygulamanın modeli isteği (AppCode: AI_CHAT, MARKETPLACE_QUESTIONS, STOREFRONT_ASSISTANT).</summary>
public sealed record AiAppModelRequest(string AppCode);

/// <summary>
/// Uygulamanın modelini kaydeder (yalnız Sistem Yöneticisi). IsGeneral true ise bütün şirketlerin varsayılanı, değilse
/// istek yapan kullanıcının şirketi. AiProviderId boşsa seçim silinir (şirket → genel varsayılana, genel → ilk aktif
/// sağlayıcıya düşülür); AiModelId boşsa sağlayıcının modelleri öncelik sırasıyla denenir.
/// </summary>
public sealed record SaveAiAppModelRequest(
    string AppCode,
    bool IsGeneral,
    Guid? AiProviderId,
    Guid? AiModelId);

/// <summary>
/// Kayıtlı seçim. ModelName boşsa sağlayıcının öncelik sırası; IsAvailable false ise sağlayıcı ya da model artık aktif
/// değil ve seçim atlanıyor.
/// </summary>
public sealed record AiAppModelChoiceResponse(
    Guid AiProviderId,
    string ProviderName,
    Guid? AiModelId,
    string? ModelName,
    bool IsAvailable);

/// <summary>Uygulamada şu an kullanılan model ve nereden geldiği (<see cref="AiAppModelSources"/>).</summary>
public sealed record AiAppModelEffectiveResponse(
    string Source,
    Guid AiProviderId,
    string ProviderName,
    string ModelName);

/// <summary>
/// Uygulamanın AI Ayarları'ndaki model bölümü. General / Company kayıtlı seçimlerdir; Providers (seçilebilecek aktif
/// sağlayıcı ve modeller) yalnız Sistem Yöneticisi'ne doludur.
/// </summary>
public sealed record AiAppModelSettingsResponse(
    string AppCode,
    bool IsSystemAdmin,
    AiAppModelChoiceResponse? General,
    AiAppModelChoiceResponse? Company,
    AiAppModelEffectiveResponse? Effective,
    List<AiModelProviderOption> Providers);

/// <summary>Seçilebilecek sağlayıcı ve aktif modelleri (öncelik sırasıyla).</summary>
public sealed record AiModelProviderOption(
    Guid Id,
    string Name,
    List<AiModelOption> Models);

/// <summary>Seçilebilecek model; Name boşsa ModelCode gösterilir.</summary>
public sealed record AiModelOption(
    Guid Id,
    string Name,
    string ModelCode);

/// <summary>
/// Çalışma anındaki model seçimi: sağlayıcı ve denenecek model kodları (seçilen model başta, sağlayıcının diğer aktif
/// modelleri yedek). ModelName ilk denenecek modelin adıdır.
/// </summary>
public sealed record AiAppModelSelection(
    Guid AiProviderId,
    string ProviderName,
    string ModelName,
    IReadOnlyList<string> ModelCodes,
    string Source);
