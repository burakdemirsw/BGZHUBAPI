using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.ConnectionTest;

// Web sitesi bağlantı testleri: yalnız okuyan küçük bir istek. Sipariş / liste metotlarının bir kısmı hatayı yutup boş
// sonuç döndüğü için testte hatayı gerçekten bildiren metot seçilir.

/// <summary>
/// Ticimax: ürün listesinin ilk kaydı. Sipariş okuma metotları hatayı yutup boş liste döner, onlar kullanılmaz.
/// Ticimax yanlış üye kodunda hata yerine boş liste dönebildiği için boş sonuç da başarısız sayılır.
/// </summary>
public sealed class TicimaxConnectionTester(ITicimaxService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Ticimax;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var products = await service.GetProductsAsync(companyId, new TicimaxProductQuery(Page: 1, PageSize: 1), cancellationToken);
        if (products.Count == 0)
            throw new InvalidOperationException("Ticimax'tan ürün bilgisi gelmedi. Site adresini ve web servis kodunu kontrol edin.");

        return "Ticimax'a bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>
/// İkas: stok lokasyonları (önce erişim anahtarı alınır; anahtar / gizli anahtar yanlışsa burada hata verir). MCP anahtarı
/// girildiyse o da denenir ve aynı mağazanın olduğuna bakılır: sohbet bir mağazayı okuyup başkasını değiştirmesin.
/// </summary>
public sealed class IkasConnectionTester(IIkasService service, IIkasMcpService mcpService) : IExtensionConnectionTester
{
    private const string MerchantQuery = "query getMerchant { getMerchant { id } }";

    public string ProviderCode => ExtensionConnectionTestCodes.Ikas;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.GetStockLocationsAsync(companyId, cancellationToken);

        if (await mcpService.FindMerchantIdAsync(companyId, cancellationToken) is not { } mcpMerchantId)
            return "İkas'a bağlanıldı, mağaza bilgileri okunabiliyor.";

        var data = await service.ExecuteGraphQlAsync(companyId, new GraphQlQueryRequest(MerchantQuery), cancellationToken);
        if (data?.GetProperty("getMerchant").GetProperty("id").GetString() != mcpMerchantId)
            throw AppErrors.IkasMcpStoreMismatch;

        return "İkas'a bağlanıldı, mağaza bilgileri okunabiliyor. MCP anahtarı da çalışıyor.";
    }
}

/// <summary>
/// Shopify: mağaza adı (yetki kapsamı istemeyen GraphQL sorgusu). Ürün / sipariş listeleri hatayı yutup null döndüğü
/// için kullanılmaz; bu metot hatayı fırlatır.
/// </summary>
public sealed class ShopifyConnectionTester(IShopifyService service) : IExtensionConnectionTester
{
    private const string ShopQuery = "{ shop { name } }";

    public string ProviderCode => ExtensionConnectionTestCodes.Shopify;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var data = await service.ExecuteGraphQlAsync(companyId, new GraphQlQueryRequest(ShopQuery), cancellationToken)
            ?? throw new InvalidOperationException("Shopify'dan mağaza bilgisi gelmedi.");

        var shopName = ReadShopName(data);
        return string.IsNullOrWhiteSpace(shopName)
            ? "Shopify'a bağlanıldı, mağaza bilgileri okunabiliyor."
            : $"Shopify'a bağlanıldı: {shopName} mağazası.";
    }

    /// <summary>Yanıt kök ya da "data" altında gelebilir; ad bulunamazsa null.</summary>
    private static string? ReadShopName(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return null;

        if (element.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
            element = data;

        return element.TryGetProperty("shop", out var shop)
               && shop.ValueKind == JsonValueKind.Object
               && shop.TryGetProperty("name", out var name)
               && name.ValueKind == JsonValueKind.String
            ? name.GetString()
            : null;
    }
}

/// <summary>Ideasoft: siparişlerin ilk kaydı (sayfalar 1'den başlar; ödeme durumu filtresi kaldırılır).</summary>
public sealed class IdeasoftConnectionTester(IIdeasoftService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Ideasoft;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var result = await service.GetOrdersAsync(companyId, new IdeasoftOrderQuery(PaymentStatus: null, Page: 1, Limit: 1), cancellationToken);
        MarketplaceToolResultGuard.EnsureSuccess(result);
        return "Ideasoft'a bağlanıldı, sipariş listesi okunabiliyor.";
    }
}
