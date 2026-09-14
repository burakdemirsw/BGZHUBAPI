using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Domain.Entities;

namespace Application.Services.Nebim;

/// <summary>
/// Nebim ERP veritabanına read-only sorgular çalıştırır.
/// Connection string appsettings içindeki ConnectionStrings:NebimDb değerinden alınır.
/// </summary>
public interface INebimQueryService
{
    /// <summary>
    /// Nebim veritabanına erişim kontrolü yapar.
    /// </summary>
    Task<bool> CanAccessAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş numarası veya belge numarası ile Nebim ERP'den sipariş bilgisini getirir.
    /// </summary>
    Task<IReadOnlyList<NebimOrderDto>> GetOrderAsync(Guid companyId, string search, CancellationToken cancellationToken = default);

    /// <summary>
    /// Veritabanında saklanan Nebim query tanımını dinamik parametrelerle çalıştırır.
    /// </summary>
    Task<(string ResponseJson, int? RowCount)> ExecuteQueryAsync(Guid companyId, NebimQuery query, JsonElement arguments, CancellationToken cancellationToken = default);
}
