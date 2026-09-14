using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Application.Services;

namespace Application.Services.Nebim;

/// <summary>
/// Hazır Nebim tool'u bulunamadığında devreye giren kontrollü custom query motoru.
/// AI SQL üretmez; sadece şema kataloğuna dayalı bir sorgu planı üretir, SQL uygulama tarafında kurulur.
/// </summary>
public interface INebimCustomQueryService
{
    /// <summary>
    /// Kullanıcı mesajından sorgu planı üretip güvenli SQL ile çalıştırır.
    /// Uygun tablo/plan bulunamazsa Success=false döner.
    /// </summary>
    Task<NebimCustomQueryResult> TryExecuteAsync(
        Guid companyId,
        string message,
        AiRequestLogContext? logContext = null,
        CancellationToken cancellationToken = default);
}
