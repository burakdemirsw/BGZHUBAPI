using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Application.Services;
using Application.Services.Nebim;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// Nebim şema katalog modülü devre dışı bırakıldığında custom query taleplerini güvenli şekilde sonlandırır.
/// </summary>
public sealed class NebimCustomQueryService : INebimCustomQueryService
{
    private readonly ILogger<NebimCustomQueryService> _logger;

    public NebimCustomQueryService(ILogger<NebimCustomQueryService> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    /// <summary>
    /// Nebim custom query işlemini devre dışı olarak döner.
    /// </summary>
    public Task<NebimCustomQueryResult> TryExecuteAsync(
        Guid companyId,
        string message,
        AiRequestLogContext? logContext = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId boş olamaz.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Mesaj boş olamaz.", nameof(message));

        cancellationToken.ThrowIfCancellationRequested();

        _logger.LogInformation(
            "Nebim schema modülü kaldırıldığı için custom query çağrısı reddedildi. CompanyId: {CompanyId}, ConversationId: {ConversationId}",
            companyId,
            logContext?.ConversationId);

        return Task.FromResult(NebimCustomQueryResult.Failed("Nebim schema modülü devre dışı."));
    }
}
