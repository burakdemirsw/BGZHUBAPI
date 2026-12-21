using System;
using System.Collections.Generic;

namespace Extension.Application.Services.ConnectionTest;

/// <summary>
/// Bağlantı testi olan sağlayıcılar (ERP, web sitesi, pazaryeri). Buradaki eklenti testi geçmeden kullanıma hazır
/// sayılmaz; listede olmayan eklenti (kargo, SMS ...) test istemez. Yeni sağlayıcı için kodu buraya yazılır ve
/// <see cref="IExtensionConnectionTester"/> uygulaması eklenir.
/// </summary>
public static class ExtensionConnectionTestCodes
{
    // ERP
    public const string Nebim = "nebim";

    // Web sitesi
    public const string Ticimax = "ticimax";
    public const string Ikas = "ikas";
    public const string Shopify = "shopify";
    public const string Ideasoft = "ideasoft";

    // Pazaryeri
    public const string Trendyol = "trendyol";
    public const string Hepsiburada = "hepsiburada";
    public const string N11 = "n11";
    public const string CicekSepeti = "ciceksepeti";
    public const string Boyner = "boyner";
    public const string Beymen = "beymen";
    public const string Idefix = "idefix";
    public const string Modanisa = "modanisa";

    // Sosyal medya: test hesabı da bağlar (hesap kimliği + mesaj bildirimi aboneliği)
    public const string Instagram = "instagram";
    public const string WhatsApp = "whatsapp";

    private static readonly HashSet<string> Testable = new(StringComparer.Ordinal)
    {
        Nebim,
        Ticimax, Ikas, Shopify, Ideasoft,
        Trendyol, Hepsiburada, N11, CicekSepeti, Boyner, Beymen, Idefix, Modanisa,
        Instagram, WhatsApp,
    };

    /// <summary>Eklenti kodunu ("İkas", "Çiçek Sepeti") test koduna çevirir; testi olmayan eklentide null döner.</summary>
    public static string? Resolve(string? extensionCode)
    {
        var normalized = ExtensionCodeNormalizer.Normalize(extensionCode);
        return Testable.Contains(normalized) ? normalized : null;
    }

    /// <summary>Eklentinin kullanıma alınmadan önce bağlantı testi geçmesi gerekiyor mu.</summary>
    public static bool IsTestable(string? extensionCode) => Resolve(extensionCode) is not null;
}
