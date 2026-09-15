using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services.Nebim;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// CompanyId → Nebim connection string çözümleyicisi.
/// CompanyNebimConnections tablosundan aktif kaydı okur; yoksa appsettings ConnectionStrings:NebimDb kullanır.
/// Sonuç 5 dakika IMemoryCache'te tutulur.
/// </summary>
public sealed class NebimConnectionResolver : INebimConnectionResolver
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private const string CacheKeyPrefix = "nebim-conn:";

    private readonly IRepository<CompanyNebimConnection> _repository;
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _cache;
    private readonly ILogger<NebimConnectionResolver> _logger;

    public NebimConnectionResolver(
        IRepository<CompanyNebimConnection> repository,
        IConfiguration configuration,
        IMemoryCache cache,
        ILogger<NebimConnectionResolver> logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(logger);

        _repository = repository;
        _configuration = configuration;
        _cache = cache;
        _logger = logger;
    }

    public async Task<string> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var cacheKey = CacheKeyPrefix + companyId;
        if (_cache.TryGetValue(cacheKey, out string? cached) && !string.IsNullOrEmpty(cached))
            return cached!;

        var record = await _repository
            .GetWhere(c => c.CompanyId == companyId && c.IsActive, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

        var connectionString = record?.ConnectionString;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = _configuration.GetConnectionString("NebimDb");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"CompanyId={companyId} için Nebim connection bulunamadı ve ConnectionStrings:NebimDb tanımsız.");
            }
            _logger.LogWarning("CompanyId={CompanyId} için CompanyNebimConnections kaydı yok, fallback NebimDb kullanılıyor.", companyId);
        }

        _cache.Set(cacheKey, connectionString, CacheDuration);
        return connectionString;
    }
}
