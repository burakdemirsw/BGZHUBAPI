using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>
/// Temsilcinin panelden gönderdiği dosya: türü uzantı ve içerikle doğrulanır, fotoğraf temizlenip küçültülür, dosya
/// saklanır. Dosya adresi ziyaretçinin sitesinde açıldığı için yalnız izinli türler kabul edilir.
/// </summary>
public interface IStorefrontChatAttachmentService
{
    /// <summary>
    /// Dosyayı saklar ve mesaj kartını döner. Boş dosya STOREFRONT_048, izinsiz ya da içeriği adıyla uyuşmayan tür 049, büyük
    /// dosya 050, saklama hatası 051.
    /// </summary>
    Task<StorefrontAttachmentCard> StoreAsync(Guid companyId, Guid sessionId, StorefrontAttachmentFile file, CancellationToken cancellationToken = default);
}
