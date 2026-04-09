using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// Trendyol marketplace entegrasyon servisi.
/// </summary>
public interface ITrendyolService
{
    /// <summary>
    /// Trendyol API için Basic Auth ve User-Agent header'ları ayarlanmış HttpClient döndürür.
    /// </summary>
    Task<HttpClient> GetTrendyolClientAsync(Guid integrationUserId, Guid companyId);

    /// <summary>
    /// Trendyol bağlantısını test eder.
    /// </summary>
    Task<bool> TestTrendyolAsync(Guid integrationUserId, Guid companyId);
}
