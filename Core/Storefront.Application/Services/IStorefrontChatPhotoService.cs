using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;

namespace Storefront.Application.Services;

/// <summary>
/// Ziyaretçinin sohbete gönderdiği fotoğraf: dosya doğrulanır, temiz bir JPEG'e çevrilir ve saklanır. Yüklenen dosya hiçbir
/// zaman olduğu gibi saklanmaz ya da başka yere gönderilmez.
/// </summary>
public interface IStorefrontChatPhotoService
{
    /// <summary>Sohbette fotoğraf gönderilebilir mi (resimle arama sunucuda açık mı).</summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Base64 gelen dosyayı okur ve temizler. Boyut sınırını aşan, fotoğraf olmayan ya da bozuk dosyada hata fırlatır.
    /// </summary>
    StorefrontVisitorPhoto Read(string base64);

    /// <summary>Fotoğrafı saklar ve adresini döner; saklanamazsa null (sohbet fotoğrafın adresi olmadan sürer).</summary>
    Task<string?> StoreAsync(Guid companyId, Guid sessionId, StorefrontVisitorPhoto photo, CancellationToken cancellationToken = default);
}
