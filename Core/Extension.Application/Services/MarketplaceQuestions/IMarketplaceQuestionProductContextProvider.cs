using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.Helpers.SizeAdvice;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>Sorunun pazaryerindeki ürünü.</summary>
/// <param name="Text">AI'a verilecek düz metin özet (başlık, açıklama, özellikler, renk / beden stok durumu).</param>
/// <param name="SizeProduct">Beden hesabının okuduğu ürün: açıklamanın tamamı ve satıştaki seçenekler.</param>
/// <param name="Gender">Pazaryerindeki cinsiyet özelliği ("Kadın", "Erkek", "Unisex"); yoksa boş.</param>
/// <param name="IsVariantInfoComplete">
/// Ürünün bütün renk / beden seçenekleri ve stok durumları okunabildi. False ise bilgi eksiktir (ör. yalnız sorulan
/// seçenek bilinir); stok ve beden cevabı konuda "Otomatik gönder" seçili olsa da onay bekler.
/// </param>
/// <param name="Barcodes">
/// Ürünün pazaryerindeki seçeneklerinin barkodları; aynı ürün e-ticaret sitesinde bunlarla aranır (Ürün Bilgisi ayarı). Bilinmiyorsa boş.
/// </param>
public sealed record MarketplaceQuestionProductContext(
    string Text, SizeAdviceProduct SizeProduct, string? Gender, bool IsVariantInfoComplete = true, IReadOnlyList<string>? Barcodes = null);

/// <summary>
/// Sorunun ürününü pazaryerinden okuyan adaptör: AI'a verilecek özet ve beden hesabının ürünü. Sağlayıcısı için kayıt
/// yoksa AI ürün bilgisi olmadan çalışır ve beden hesabı yapılmaz.
/// </summary>
public interface IMarketplaceQuestionProductContextProvider
{
    /// <summary>ExtensionDefinitions.Code ile aynı (küçük harf).</summary>
    string ProviderCode { get; }

    /// <summary>Ürün bulunamazsa null döner. Sağlayıcı hatasında istisna fırlatır; çağıran ürün bilgisi olmadan devam eder.</summary>
    Task<MarketplaceQuestionProductContext?> GetProductContextAsync(Guid companyId, string? productCode, string? barcode, CancellationToken cancellationToken = default);
}
