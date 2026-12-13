#nullable enable

using System;

namespace Ai.Application.DTOs.CompanyAiKey;

/// <summary>
/// Şirketin OpenAI anahtarının durumu. Anahtarın kendisi dönmez, yalnız son karakterleri (ApiKeyHint).
/// </summary>
/// <param name="IsAdminKeyConfigured">Sunucuda OpenAI yönetici anahtarı tanımlı mı; değilse anahtar açılamaz / yönetilemez.</param>
/// <param name="Warning">İşlem tamamlandı ama OpenAI tarafında elle yapılacak bir şey kaldıysa açıklaması.</param>
public sealed record CompanyAiKeyResponse(
    bool IsAdminKeyConfigured,
    bool HasProject,
    bool HasKey,
    bool IsEnabled,
    string? ProjectName,
    string? ApiKeyHint,
    DateTime? KeyCreatedDate,
    DateTime? LastRejectedDate,
    string? Warning = null);

/// <summary>Şirkete proje ve anahtar açar; MonthlyLimitUsd boşsa harcama limiti konmaz.</summary>
public sealed record CreateCompanyAiKeyRequest(decimal? MonthlyLimitUsd);

/// <summary>Şirketin kendi anahtarının kullanılıp kullanılmayacağı.</summary>
public sealed record SetCompanyAiKeyEnabledRequest(bool IsEnabled);

/// <summary>Projenin aylık harcama limiti; boşsa limit kaldırılır.</summary>
public sealed record SetCompanyAiKeyLimitRequest(decimal? MonthlyLimitUsd);

/// <summary>
/// Şirketin bu ayki harcaması (OpenAI ayı UTC'ye göre böler).
/// </summary>
/// <param name="PeriodStart">Ayın başı; proje bu ay açıldıysa açıldığı an.</param>
/// <param name="OpenAiCostUsd">OpenAI'ın projeye yazdığı tutar; birkaç saat geriden gelebilir.</param>
/// <param name="RecordedCostUsd">Aynı dönemde bizim istek kayıtlarımızdan hesaplanan OpenAI maliyeti (ortak anahtarla gidenler dahil).</param>
/// <param name="IsLimitReached">Limit doldu ve OpenAI şirketin isteklerini durduruyor.</param>
public sealed record CompanyAiKeyUsageResponse(
    DateTime PeriodStart,
    decimal OpenAiCostUsd,
    decimal RecordedCostUsd,
    decimal? MonthlyLimitUsd,
    bool IsLimitReached);
