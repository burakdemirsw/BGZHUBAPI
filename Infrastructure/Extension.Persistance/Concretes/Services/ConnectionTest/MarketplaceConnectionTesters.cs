using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.ConnectionTest;

// Pazaryeri bağlantı testleri: her biri ürün listesinin ilk kaydını ister (yalnız okur, pazaryerinde bir şey değiştirmez).
// Servisler bilgi yanlışsa ya hata fırlatır ya da Success = false döner; ikisi de testi başarısız yapar.

/// <summary>Trendyol: onaylı ürünlerin ilk sayfası (1 kayıt).</summary>
public sealed class TrendyolConnectionTester(ITrendyolService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Trendyol;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.GetApprovedProductsAsync(companyId, new TrendyolApprovedProductQuery(Page: 0, Size: 1), cancellationToken);
        return "Trendyol'a bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>Hepsiburada: mağaza ürünlerinin ilk sayfası (1 kayıt).</summary>
public sealed class HepsiburadaConnectionTester(IHepsiburadaService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Hepsiburada;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.GetProductsAsync(companyId, new HepsiburadaProductQuery(Page: 0, Size: 1), cancellationToken);
        return "Hepsiburada'ya bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>n11: ürün listesinin ilk sayfası (1 kayıt). Kategori ağacı önbellekten geldiği için kullanılmaz.</summary>
public sealed class N11ConnectionTester(IN11Service service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.N11;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.GetProductsAsync(companyId, new N11ProductQuery(Page: 0, Size: 1), cancellationToken);
        return "n11'e bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>Çiçeksepeti: ürün listesinin ilk sayfası (sayfalar 1'den başlar).</summary>
public sealed class CicekSepetiConnectionTester(ICicekSepetiService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.CicekSepeti;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.GetProductsAsync(companyId, new CicekSepetiProductQuery(Page: 1, PageSize: 1), cancellationToken);
        return "Çiçeksepeti'ne bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>Boyner: ürün listesinin ilk sayfası (1 kayıt).</summary>
public sealed class BoynerConnectionTester(IBoynerService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Boyner;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.GetProductsAsync(companyId, new BoynerProductQuery(Page: 0, Size: 1), cancellationToken);
        return "Boyner'e bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>Beymen: ürün listesinin ilk sayfası (1 kayıt).</summary>
public sealed class BeymenConnectionTester(IBeymenService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Beymen;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.GetProductsAsync(companyId, new BeymenProductQuery(Page: 0, Size: 1), cancellationToken);
        return "Beymen'e bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>İdefix: ürün havuzunun ilk sayfası (sayfalar 1'den başlar).</summary>
public sealed class IdefixConnectionTester(IIdefixService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Idefix;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var result = await service.GetProductsAsync(companyId, new IdefixProductQuery(Page: 1, Limit: 1), cancellationToken);
        MarketplaceToolResultGuard.EnsureSuccess(result);
        return "İdefix'e bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>Modanisa: ürün listesinin ilk sayfası (sayfalar 1'den başlar).</summary>
public sealed class ModanisaConnectionTester(IModanisaService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Modanisa;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var result = await service.GetProductsAsync(companyId, new ModanisaProductQuery(Page: 1, Size: 1), cancellationToken);
        MarketplaceToolResultGuard.EnsureSuccess(result);
        return "Modanisa'ya bağlanıldı, ürün listesi okunabiliyor.";
    }
}

/// <summary>Hata fırlatmak yerine <see cref="MarketplaceToolResult"/> dönen servislerin sonucunu teste çevirir.</summary>
internal static class MarketplaceToolResultGuard
{
    /// <summary>Başarısız sonuçta sağlayıcının hata mesajıyla <see cref="InvalidOperationException"/> fırlatır.</summary>
    public static void EnsureSuccess(MarketplaceToolResult result)
    {
        if (!result.Success)
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorMessage) ? "Bilinmeyen hata." : result.ErrorMessage);
    }
}
