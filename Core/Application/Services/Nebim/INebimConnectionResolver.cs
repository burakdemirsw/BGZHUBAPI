using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services.Nebim;

/// <summary>
/// CompanyId → Nebim connection string çözümleyicisi.
/// Öncelik: CompanyNebimConnections tablosu (IsActive=true) → appsettings ConnectionStrings:NebimDb (fallback).
/// </summary>
public interface INebimConnectionResolver
{
    Task<string> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default);
}
