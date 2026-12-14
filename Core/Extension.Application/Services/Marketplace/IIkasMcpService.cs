using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// İkas'ın MCP sunucusu: mağazanın yönetim API'sindeki bütün işlemler tek bağlantıdan. Anahtar şirketin İkas ayarındaki
/// <c>mcp_token</c>'dır; hazır araçların kullandığı <see cref="IIkasService"/> bağlantısından ayrıdır.
/// </summary>
public interface IIkasMcpService
{
    /// <summary>Sunucunun izin verdiği işlemler; listede olmayan işlem çalıştırılamaz.</summary>
    Task<IReadOnlyList<IkasMcpOperation>> GetOperationsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// İşlemin GraphQL şeması, kısaltılmış metin olarak. Girdi tipleri eksiksiz gelir; sığmayan çıktı tiplerinin adı sonda
    /// yazar ve <paramref name="typeNames"/> ile ayrıca istenir.
    /// </summary>
    Task<string> GetSchemaAsync(Guid companyId, string operationName, IReadOnlyCollection<string>? typeNames = null, CancellationToken cancellationToken = default);

    /// <summary>Yalnız okuyan sorguyu çalıştırır; mağazada kayıt değiştiren belge gönderilmeden reddedilir. Tarihler Türkiye saatiyle döner.</summary>
    Task<JsonElement> QueryAsync(Guid companyId, IkasMcpRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mağazada kayıt değiştiren işlemi çalıştırır. Hata fırlattığında değişikliğin yapılıp yapılmadığı bilinmeyebilir;
    /// kendiliğinden yeniden gönderilmez.
    /// </summary>
    Task<JsonElement> ExecuteAsync(Guid companyId, IkasMcpRequest request, CancellationToken cancellationToken = default);

    /// <summary>Anahtarın bağlı olduğu mağazanın İkas kimliği; MCP anahtarı girilmemişse null.</summary>
    Task<string?> FindMerchantIdAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Değişiklik belgesindeki, gönderilmeden görülebilen hata; yoksa null.</summary>
    string? FindChangeError(IkasMcpRequest request);
}
