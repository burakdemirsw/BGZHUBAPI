using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// AI Sohbet için Shopify'ın bütün yönetim işlemleri (Admin GraphQL): hazır araçların yapmadığı iş için model işlemi listeden
/// bulur, şemasına bakar, sorguyu kendisi yazar. İşlem listesi ve şema mağazanın API sürümünden okunur (introspection).
/// </summary>
public interface IShopifyAdminApiService
{
    /// <summary>Okuma (query) ve değişiklik (mutation) işlemleri; kullanımdan kalkanlar ve izin verilmeyenler listede yoktur.</summary>
    Task<IReadOnlyList<ShopifyAdminApiOperation>> GetOperationsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// İşlemin imzası ve kullandığı tipler, kısaltılmış metin olarak. Girdi tipleri eksiksiz gelir; sığmayan çıktı tiplerinin adı
    /// sonda yazar ve <paramref name="typeNames"/> ile ayrıca istenir.
    /// </summary>
    Task<string> GetSchemaAsync(Guid companyId, string operationName, IReadOnlyCollection<string>? typeNames = null, CancellationToken cancellationToken = default);

    /// <summary>Yalnız okuyan sorguyu çalıştırır; mutation gönderilmeden reddedilir.</summary>
    Task<JsonElement> QueryAsync(Guid companyId, ShopifyAdminApiRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mağazada kayıt değiştiren mutation'ı çalıştırır. Hata fırlattığında değişikliğin yapılıp yapılmadığı bilinmeyebilir;
    /// kendiliğinden yeniden gönderilmez.
    /// </summary>
    Task<JsonElement> ExecuteChangeAsync(Guid companyId, ShopifyAdminApiRequest request, CancellationToken cancellationToken = default);

    /// <summary>Gönderilmeden görülebilen hata (mutation değil, izin verilmeyen işlem, bozuk değişkenler); yoksa null.</summary>
    string? FindChangeError(ShopifyAdminApiRequest request);
}
