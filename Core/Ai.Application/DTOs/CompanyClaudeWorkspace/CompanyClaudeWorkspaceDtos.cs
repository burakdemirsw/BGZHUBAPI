#nullable enable

using System;

namespace Ai.Application.DTOs.CompanyClaudeWorkspace;

/// <summary>Şirketin Claude çalışma alanının durumu.</summary>
/// <param name="IsAdminKeyConfigured">Sunucuda Claude kuruluş anahtarı tanımlı mı; değilse alan açılamaz ve kullanılmaz.</param>
/// <param name="Warning">İşlem tamamlandı ama elle yapılacak bir şey kaldıysa açıklaması.</param>
public sealed record CompanyClaudeWorkspaceResponse(
    bool IsAdminKeyConfigured,
    bool HasWorkspace,
    bool IsEnabled,
    string? WorkspaceName,
    DateTime? CreatedDate,
    DateTime? LastRejectedDate,
    string? Warning = null);

/// <summary>Şirketin isteklerinin kendi alanına yazılıp yazılmayacağı.</summary>
public sealed record SetCompanyClaudeWorkspaceEnabledRequest(bool IsEnabled);

/// <summary>Şirketin bu ayki Claude harcaması (ay UTC'ye göre bölünür).</summary>
/// <param name="PeriodStart">Ayın başı; alan bu ay açıldıysa açıldığı an.</param>
/// <param name="ClaudeCostUsd">Claude'un alana yazdığı tutar; çoğunlukla 4, en çok 24 saat geriden gelir.</param>
/// <param name="RecordedCostUsd">Aynı dönemde bizim istek kayıtlarımızdan hesaplanan Claude maliyeti (ortak anahtarla gidenler dahil).</param>
public sealed record CompanyClaudeWorkspaceUsageResponse(
    DateTime PeriodStart,
    decimal ClaudeCostUsd,
    decimal RecordedCostUsd);
