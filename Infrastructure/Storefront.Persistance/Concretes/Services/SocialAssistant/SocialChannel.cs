using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sosyal Medya AI Asistanı'nın bir kanalı (Instagram, ileride WhatsApp): cevap bekleyen yazışmalar, yazışmanın okunması ve
/// asistanın cevabının gönderilmesi. Kanalın sınırları <see cref="Profile"/>'dadır; asistan kanal koduna göre dallanmaz.
/// </summary>
internal interface ISocialChannel
{
    string ChannelCode { get; }
    SocialChannelProfile Profile { get; }

    /// <summary>Şirketin bu kanaldaki bağlı hesapları (Ayarlar ekranı).</summary>
    Task<IReadOnlyList<SocialChannelAccount>> GetAccountsAsync(Guid companyId, CancellationToken cancellationToken);

    /// <summary>Hesaplarda müşterinin son mesajı since'ten sonra olan yazışmalar (cevap penceresi açık olanlar).</summary>
    Task<IReadOnlyList<SocialPendingConversation>> GetPendingAsync(IReadOnlyCollection<Guid> companyExtensionIds, DateTime since, CancellationToken cancellationToken);

    /// <summary>Yazışma ve son mesajları (eskiden yeniye); yoksa null.</summary>
    Task<SocialThread?> ReadAsync(Guid conversationId, int messageLimit, CancellationToken cancellationToken);

    Task SendTextAsync(Guid conversationId, string text, CancellationToken cancellationToken);

    Task SendProductsAsync(Guid conversationId, IReadOnlyList<SocialProductCard> cards, CancellationToken cancellationToken);

    /// <summary>Metin ve altında dokunulunca seçimi müşterinin mesajı olarak gönderen düğmeler (Instagram hızlı cevapları).</summary>
    Task SendQuickRepliesAsync(Guid conversationId, string text, IReadOnlyList<SocialQuickReply> options, CancellationToken cancellationToken);

    /// <summary>Görsel (tahmini görsel); adres herkese açıktır. note yazışmanın kaydında görünür, müşteriye yalnız görsel gider.</summary>
    Task SendImageAsync(Guid conversationId, string imageUrl, string note, CancellationToken cancellationToken);
}

/// <summary>
/// Kanalın sınırları: mesajın en uzun hâli, bir mesajdaki en fazla ürün kartı, cevap penceresi (saat) ve bir mesajdaki en fazla seçenek
/// düğmesi (Instagram 13 hızlı cevap, WhatsApp 10 satırlık liste; ikisine de uyan 10).
/// </summary>
internal sealed record SocialChannelProfile(string Name, int MaxTextLength, int MaxCards, int ReplyWindowHours, int MaxQuickReplies = 10);

/// <summary>Hızlı cevap düğmesi: müşterinin gördüğü (ve basınca mesajı olan) yazı ve asistanın okuduğu kod.</summary>
internal sealed record SocialQuickReply(string Title, string Payload);

internal sealed record SocialChannelAccount(Guid CompanyExtensionId, string Name, bool IsConnected);

internal sealed record SocialPendingConversation(Guid ConversationId, Guid CompanyId, Guid CompanyExtensionId, DateTime LastCustomerMessageDate);

internal enum SocialMessageRole
{
    Customer,
    Assistant,
    /// <summary>Temsilci (panelden ya da kanalın kendi uygulamasından).</summary>
    Agent,
}

internal enum SocialAttachmentKind
{
    Image,
    Audio,
    Other,
}

/// <summary>Mesajın eki: türü, ekranda görünen adı ("Fotoğraf", "Gönderi paylaştı") ve indirme adresi.</summary>
internal sealed record SocialAttachment(SocialAttachmentKind Kind, string Label, string? Url);

internal sealed record SocialThreadMessage(Guid Id, SocialMessageRole Role, string Text, SocialAttachment? Attachment, DateTime SentDate);

/// <summary>
/// Asistanın okuduğu yazışma. ChannelPhone: müşterinin kanalın doğruladığı cep telefonu (5xxxxxxxxx): WhatsApp'ta yazdığı numara;
/// kanal numara vermiyorsa (Instagram) ya da numara Türkiye cep telefonu değilse null.
/// </summary>
internal sealed record SocialThread(
    Guid ConversationId,
    Guid CompanyId,
    Guid CompanyExtensionId,
    string? CustomerName,
    string? CustomerUsername,
    DateTime? ReplyWindowEnd,
    IReadOnlyList<SocialThreadMessage> Messages,
    string? ChannelPhone = null);

/// <summary>Ürünün kanaldaki kartı: ad, fiyat yazısı, görsel ve ürün sayfası.</summary>
internal sealed record SocialProductCard(string Title, string? Subtitle, string? ImageUrl, string? Url);
