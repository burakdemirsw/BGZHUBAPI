using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// AI Sohbet'in okuma prosedürlerinin müşterinin Nebim veritabanındaki son kurulum sonucu; şirket başına tek kayıt.
/// Hangi sürümün kurulu olduğunun asıl kaydı Nebim'dedir (nesnelerin BgzHubHash özelliği), burası ekran ve sohbet içindir.
/// </summary>
public class NebimProcedureSetup : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Sonuç kodu (<c>NebimProcedureSetupStatuses</c>).</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Kurulumun yapıldığı paketin özeti; API'deki paketten farklıysa kurulum yeniden çalışır.</summary>
    public string PackageVersion { get; set; } = string.Empty;

    /// <summary>Bu müşteride kurulabilecek nesne sayısı.</summary>
    public int TotalCount { get; set; }

    /// <summary>Güncel hâliyle kurulu nesne sayısı.</summary>
    public int InstalledCount { get; set; }

    /// <summary>Kurulum tamamlanmadıysa müşterinin okuyacağı neden.</summary>
    public string? Message { get; set; }

    /// <summary>Kurulamayan nesneler ve nedenleri (JSON dizisi).</summary>
    public string? IssuesJson { get; set; }

    public DateTime CheckedDate { get; set; }

    public virtual Company Company { get; set; } = null!;
}
