using Domain.Entities.Common;
using Storefront.Domain.Constants;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontWidgetThemes — sitedeki sohbet penceresinin hazır görünümleri; bütün şirketlerde ortaktır. Sistem Yöneticisi
/// Tasarım Ayarları ekranından yönetir, şirket Ayarlar → Görünüm'de seçer (StorefrontWidget.ThemeCode = <see cref="Code"/>).
/// Görünüm <see cref="Css"/>'tedir: widget.js temel görünümün üstüne yazar, kök sınıf <c>.sf-theme</c>'dir. Klasik temel görünümün
/// kendisidir, CSS'i boştur.
/// </summary>
public class StorefrontWidgetTheme : BaseEntity
{
    /// <summary>Şirket kaydındaki değer (StorefrontWidget.ThemeCode): küçük harf, rakam ve tire; kayıttan sonra değişmez.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Tema seçicide adın altındaki kısa açıklama.</summary>
    public string? Description { get; set; }

    /// <summary>Temanın kendi rengi (#RRGGBB): şirket renk seçmediyse kullanılır; boşsa widget'ın varsayılan rengi.</summary>
    public string? AccentColor { get; set; }

    /// <summary>widget.js'in temel görünümüne eklenen CSS: sohbet penceresi ve ürün sayfasındaki düğmeler (<c>.sf-page-tool</c>).</summary>
    public string Css { get; set; } = string.Empty;

    /// <summary>Gönder düğmesinin simgesi (<see cref="StorefrontCodes.WidgetSendIcons"/>).</summary>
    public string SendIcon { get; set; } = StorefrontCodes.WidgetSendIcons.Send;

    /// <summary>Sohbetin başlığında "Yeni sohbet" düğmesi durur.</summary>
    public bool HasNewChat { get; set; }

    /// <summary>
    /// Koyu temanın pencere zemini (#RRGGBB): vurgu rengi bu zeminde okunacak kadar açılır, düğme yazısı bu renkte olur. Açık
    /// temada boştur.
    /// </summary>
    public string? DarkSurface { get; set; }

    /// <summary>Sohbetin açılışında mağazanın birkaç ürünü fotoğraf kartı olarak durur (ürün gösterilen sitede).</summary>
    public bool ShowsFeaturedProducts { get; set; }

    /// <summary>Tema seçicideki sıra (1'den başlar).</summary>
    public int OrderIndex { get; set; }

    /// <summary>Pasif tema seçicide çıkmaz; onu seçmiş şirketlerde görünmeye devam eder.</summary>
    public bool IsActive { get; set; } = true;
}
