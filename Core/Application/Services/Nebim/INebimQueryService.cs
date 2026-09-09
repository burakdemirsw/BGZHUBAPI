using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;

namespace Application.Services.Nebim;

/// <summary>
/// Nebim ERP veritabanına read-only sorgular çalıştırır.
/// Multi-tenant: companyId parametresi ile şirkete özel connection string kullanılır
/// (CompanyNebimConnections tablosundan; yoksa appsettings NebimDb fallback).
/// </summary>
public interface INebimQueryService
{
    /// <summary>
    /// Sipariş numarası veya belge numarası ile Nebim ERP'den sipariş bilgisini getirir.
    /// </summary>
    Task<IReadOnlyList<NebimOrderDto>> GetOrderAsync(Guid companyId, string search, CancellationToken cancellationToken = default);
}
