using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Nebim;

/// <summary>Nebim hazırlığının sonuç kodları.</summary>
public static class NebimProcedureSetupStatuses
{
    /// <summary>Henüz kontrol edilmedi.</summary>
    public const string NotChecked = "not_checked";

    /// <summary>Kurucu prosedür Nebim'de yok; Nebim sorumlusunun bir kez çalıştırması gerekir.</summary>
    public const string InstallerMissing = "installer_missing";

    /// <summary>Integrator'ın SQL kullanıcısı nesne oluşturamıyor; kurulum dosyasını Nebim sorumlusu çalıştırır.</summary>
    public const string PermissionDenied = "permission_denied";

    /// <summary>SQL Server sürümü eski (2017 öncesi).</summary>
    public const string VersionUnsupported = "version_unsupported";

    /// <summary>Bazı nesneler kurulamadı.</summary>
    public const string Partial = "partial";

    public const string Completed = "completed";

    /// <summary>Nebim'e bağlanılamadı ya da bağlantı kurulum sırasında kesildi.</summary>
    public const string Failed = "failed";
}

/// <param name="Name">Nebim'deki nesnenin adı.</param>
/// <param name="IsUsable">Nesnenin önceki hâli Nebim'de var; güncellenemese de çalışır.</param>
/// <param name="IsNotApplicable">Müşteride gereken tablo yok (ör. raf takibi); hata sayılmaz.</param>
public sealed record NebimProcedureIssue(string Name, string Reason, bool IsUsable, bool IsNotApplicable);

/// <summary>Kurulumun sonucu.</summary>
/// <param name="TotalCount">Bu müşteride kurulabilecek nesne sayısı.</param>
/// <param name="InstalledCount">Güncel hâliyle kurulu nesne sayısı.</param>
public sealed record NebimProcedureSetupResult(
    string Status, int TotalCount, int InstalledCount, string? Message, IReadOnlyList<NebimProcedureIssue> Issues);

/// <summary>Ekrandaki Nebim hazırlığı.</summary>
/// <param name="IsRunning">Kurulum sırada ya da sürüyor.</param>
/// <param name="IsOutdated">API'nin yeni sürümüyle değişen prosedürler henüz kurulmadı.</param>
public sealed record NebimProcedureSetupResponse(
    string Status,
    bool IsRunning,
    bool IsOutdated,
    int TotalCount,
    int InstalledCount,
    string? Message,
    IReadOnlyList<NebimProcedureIssue> Issues,
    DateTime? CheckedDate);

/// <summary>Nebim sorumlusunun çalıştıracağı SQL dosyası.</summary>
public sealed record NebimProcedureScriptResponse(string FileName, string Content);
