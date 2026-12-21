using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Widget;

namespace Storefront.Application.Services;

/// <summary>
/// Sitedeki sohbet penceresinin temaları (dbo.StorefrontWidgetThemes): Tasarım Ayarları'nda tanımlanır (yalnız Sistem Yöneticisi),
/// şirketin Ayarlar → Görünüm'ünde seçilir, widget config'le okur. Widget'ın okuduğu liste bellekte tutulur, kayıtta yenilenir.
/// </summary>
public interface IStorefrontWidgetThemeService
{
    /// <summary>Bütün temalar (pasifler dahil), CSS'leri ve kullanan şirket sayısıyla; sıraya göre.</summary>
    Task<List<StorefrontWidgetThemeResponse>> GetListAsync(CancellationToken cancellationToken = default);

    /// <summary>Tema ekler (Id boş) ya da düzeltir; sitelerdeki pencere config önbelleği dolunca (en geç 10 dk) değişir.</summary>
    Task<StorefrontWidgetThemeResponse> SaveAsync(SaveStorefrontWidgetThemeRequest request, CancellationToken cancellationToken = default);

    /// <summary>Temayı siler; Klasik ve bir şirketin seçtiği tema silinmez.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Şirketin tema seçicisi: aktif temalar ve şirketin seçtiği tema (pasif olsa da).</summary>
    Task<IReadOnlyList<StorefrontWidgetThemeOptionResponse>> GetOptionsAsync(string? currentCode, CancellationToken cancellationToken = default);

    /// <summary>Şirket bu temayı yeni seçebilir (var ve aktif).</summary>
    Task<bool> IsSelectableAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Widget'ın teması; bulunamazsa Klasik (CSS'siz temel görünüm).</summary>
    Task<StorefrontWidgetThemeRuntime> GetForWidgetAsync(string? code, CancellationToken cancellationToken = default);
}
