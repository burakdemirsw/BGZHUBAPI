using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services.Nebim;

/// <summary>
/// CompanyId → Nebim SQL connection string çözümleyicisi.
/// Öncelik: şirketin "nebim" extension ayarı sql_connection_string (CompanyExtensionSettings) → appsettings ConnectionStrings:NebimDb (fallback).
/// </summary>
public interface INebimConnectionResolver
{
    /// <summary>
    /// Şirketin Nebim SQL connection string'ini döner; hiçbir kaynakta yoksa InvalidOperationException fırlatır.
    /// </summary>
    Task<string> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default);
}
