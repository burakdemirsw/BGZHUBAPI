using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Services.Marketplace;
using Application.Services.Nebim;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// CompanyId → Nebim SQL connection string çözümleyicisi.
/// Şirketin "nebim" extension ayarlarındaki sql_connection_string değerini (CompanyExtensionSettings) okur;
/// extension şirkette aktif değilse veya değer boşsa appsettings ConnectionStrings:NebimDb kullanılır.
/// Sonuç 5 dakika IMemoryCache'te tutulur.
/// </summary>
public sealed class NebimConnectionResolver : INebimConnectionResolver
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private const string CacheKeyPrefix = "nebim-conn:";
    private const string ProviderCode = "nebim";
    private const string SqlConnectionStringKey = "sql_connection_string";

    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _cache;
    private readonly ILogger<NebimConnectionResolver> _logger;

    public NebimConnectionResolver(
        IMarketplaceCredentialProvider credentialProvider,
        IConfiguration configuration,
        IMemoryCache cache,
        ILogger<NebimConnectionResolver> logger)
    {
        ArgumentNullException.ThrowIfNull(credentialProvider);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(logger);

        _credentialProvider = credentialProvider;
        _configuration = configuration;
        _cache = cache;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<string> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var cacheKey = CacheKeyPrefix + companyId;
        if (_cache.TryGetValue(cacheKey, out string? cached) && !string.IsNullOrEmpty(cached))
            return cached!;

        var connectionString = await GetCompanyConnectionStringAsync(companyId, cancellationToken);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = _configuration.GetConnectionString("NebimDb");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"CompanyId={companyId} için nebim extension'ında {SqlConnectionStringKey} ayarı yok ve ConnectionStrings:NebimDb tanımsız.");
            }
            _logger.LogWarning("CompanyId={CompanyId} için nebim extension'ında {Key} ayarı yok, fallback NebimDb kullanılıyor.", companyId, SqlConnectionStringKey);
        }

        _cache.Set(cacheKey, connectionString, CacheDuration);
        return connectionString;
    }

    private async Task<string?> GetCompanyConnectionStringAsync(Guid companyId, CancellationToken cancellationToken)
    {
        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            return credentials.Values.TryGetValue(SqlConnectionStringKey, out var value) ? value : null;
        }
        catch (InvalidOperationException ex)
        {
            // Extension tanımı yok ya da şirkette aktif değil; appsettings yedeğine düşülür.
            _logger.LogWarning("CompanyId={CompanyId} için nebim extension ayarları okunamadı: {Reason}", companyId, ex.Message);
            return null;
        }
    }
}
