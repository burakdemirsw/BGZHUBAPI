using System;
using System.Threading;
using System.Threading.Tasks;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Sorunun ürününü pazaryerinden okuyup AI'a verilecek düz metin özete (başlık, açıklama, özellikler, renk / beden
/// stok durumu) çeviren adaptör. Sağlayıcısı için kayıt yoksa AI ürün bilgisi olmadan çalışır.
/// </summary>
public interface IMarketplaceQuestionProductContextProvider
{
    /// <summary>ExtensionDefinitions.Code ile aynı (küçük harf).</summary>
    string ProviderCode { get; }

    /// <summary>Ürün bulunamazsa null döner. Sağlayıcı hatasında istisna fırlatır; çağıran ürün bilgisi olmadan devam eder.</summary>
    Task<string?> GetProductContextAsync(Guid companyId, string? productCode, string? barcode, CancellationToken cancellationToken = default);
}
