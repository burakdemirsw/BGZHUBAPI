using System;

namespace Storefront.Application.DTOs.Widget;

/// <summary>Tasarım Ayarları'ndaki tema (Sistem Yöneticisi). UsageCount: temayı seçmiş şirket sayısı.</summary>
/// <param name="Css">widget.js'in temel görünümüne eklenen CSS; kök sınıf <c>.sf-theme</c>.</param>
/// <param name="SendIcon">Gönder düğmesinin simgesi: send / up.</param>
/// <param name="HasNewChat">Sohbetin başlığında "Yeni sohbet" düğmesi durur.</param>
/// <param name="DarkSurface">Koyu temanın pencere zemini (#RRGGBB); açık temada null.</param>
/// <param name="ShowsFeaturedProducts">Sohbetin açılışında mağazanın birkaç ürünü fotoğraf kartı olarak durur.</param>
public record StorefrontWidgetThemeResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? AccentColor,
    string Css,
    string SendIcon,
    bool HasNewChat,
    string? DarkSurface,
    bool ShowsFeaturedProducts,
    int OrderIndex,
    bool IsActive,
    bool IsDefault,
    int UsageCount,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>
/// Tema ekler (Id boş) ya da düzeltir. Kod yalnız eklerken alınır, sonra değişmez (şirketlerin kaydı koda bağlıdır). OrderIndex
/// boşsa yeni tema sona eklenir, var olanın sırası korunur.
/// </summary>
public record SaveStorefrontWidgetThemeRequest(
    Guid? Id,
    string? Code,
    string Name,
    string? Description,
    string? AccentColor,
    string? Css,
    string? SendIcon,
    bool HasNewChat,
    string? DarkSurface,
    bool ShowsFeaturedProducts,
    int? OrderIndex,
    bool IsActive = true);

public record DeleteStorefrontWidgetThemeRequest(Guid Id);

/// <summary>
/// Şirketin Ayarlar → Görünüm'deki tema seçeneği (CSS taşımaz). IsDark: pencere koyu zeminli. IsActive false: tema Tasarım
/// Ayarları'nda pasif yapıldı, yalnız onu seçmiş şirkete gösterilir.
/// </summary>
public record StorefrontWidgetThemeOptionResponse(
    string Code,
    string Name,
    string? Description,
    string? AccentColor,
    bool IsDark,
    bool IsActive);

/// <summary>Widget'ın kullandığı tema (önbellekten okunur); bulunamayan tema yerine Klasik verilir.</summary>
public record StorefrontWidgetThemeRuntime(
    string Code,
    string Css,
    string SendIcon,
    bool HasNewChat,
    string? DarkSurface,
    bool ShowsFeaturedProducts);
