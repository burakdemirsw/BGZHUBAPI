using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Extension.Application.Services.WhatsApp;

/// <summary>
/// Meta'nın gönderdiği WhatsApp bildirimleri (webhook): <c>GET / POST api/integrations/whatsapp/webhook</c>. Adres bütün
/// firmalarda ortaktır; mesajın hangi firmaya geldiği bildirimdeki numara kimliğinden (phone_number_id) bulunur. Meta uygulaması
/// Instagram'ınkiyle aynıdır: doğrulama anahtarı ve imza Instagram'ın ayarlarıyla (appsettings → Instagram,
/// dbo.InstagramAppSettings) doğrulanır.
/// </summary>
public interface IWhatsAppWebhookService
{
    /// <summary>Meta'nın abonelik doğrulamasındaki anahtar kayıtlıyla aynı mı.</summary>
    Task<bool> IsVerifyTokenValidAsync(string? verifyToken, CancellationToken cancellationToken = default);

    /// <summary>X-Hub-Signature-256 başlığı gövdenin kayıtlı gizli anahtarlardan biriyle imzası mı.</summary>
    Task<bool> IsSignatureValidAsync(byte[] body, string? signatureHeader, CancellationToken cancellationToken = default);

    /// <summary>Gelen mesajları ve giden mesajların durumunu yazar; tanınmayan numara ya da olay atlanır, hata fırlatmaz.</summary>
    Task ReceiveAsync(byte[] body, CancellationToken cancellationToken = default);
}

/// <summary>Sohbetler'den ve Sosyal Medya AI Asistanı'ndan WhatsApp'a cevap.</summary>
public interface IWhatsAppMessageService
{
    /// <summary>Cevap yazılabilir mi; yazılamıyorsa nedeni (24 saat geçti).</summary>
    Task<WhatsAppReplyState> GetReplyStateAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>Mesajı WhatsApp'a gönderir ve yazışmaya ekler.</summary>
    Task SendAsync(Guid userId, Guid conversationId, string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın metin cevabı: kullanıcı yetkisine bakılmaz (çağıran, yazışmayı şirketin kaydından bulur).
    /// Yazışmaya asistan cevabı olarak eklenir; WhatsApp'taki mesaj kimliğini döner. 24 saat geçtiyse hata fırlatır.
    /// </summary>
    Task<string> SendAssistantTextAsync(Guid conversationId, string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın ürün kartları. WhatsApp'ta yana kayan kart yoktur: her ürün ayrı mesajdır (görsel, ad, fiyat ve
    /// "Sitede aç" düğmesi; en çok <see cref="Extension.Domain.Entities.WhatsAppCodes.MaxProductCards"/>). Son mesajın kimliğini döner.
    /// </summary>
    Task<string> SendAssistantCardsAsync(Guid conversationId, IReadOnlyList<WhatsAppCard> cards, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın seçenekli mesajı: en çok üç seçenek düğme, fazlası liste olarak gider (en çok
    /// <see cref="Extension.Domain.Entities.WhatsAppCodes.InteractiveLimits.MaxListRows"/>). Müşteri seçince seçeneğin yazısı onun
    /// mesajı olarak gelir. Yazışmaya metin ve seçeneklerin adlarıyla eklenir; mesaj kimliğini döner.
    /// </summary>
    Task<string> SendAssistantQuickRepliesAsync(Guid conversationId, string text, IReadOnlyList<WhatsAppQuickReply> options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın görseli (tahmini görsel). imageUrl herkese açık adrestir; WhatsApp görseli oradan indirir.
    /// Yazışmaya note metni ve görselin adresiyle eklenir (WhatsApp'ta yalnız görsel görünür); mesaj kimliğini döner.
    /// </summary>
    Task<string> SendAssistantImageAsync(Guid conversationId, string imageUrl, string note, CancellationToken cancellationToken = default);
}

/// <summary>Ürün kartı: başlık, alt yazı (fiyat), görsel ve bağlantı düğmesi. Sınırı aşan metin kısaltılır.</summary>
public sealed record WhatsAppCard(string Title, string? Subtitle, string? ImageUrl, string? Url, string ButtonTitle);

/// <summary>Seçenek: yazısı (düğmede en çok 20, listede 24 karakter; uzunsa kısaltılır) ve dönen kod.</summary>
public sealed record WhatsAppQuickReply(string Title, string Payload);

/// <param name="CanReply">Cevap yazılabilir mi.</param>
/// <param name="BlockedReason">Yazılamıyorsa nedeni.</param>
/// <param name="Phone">Kişinin numarası ("+905321234567").</param>
/// <param name="WindowEndDate">Serbest cevap süresinin bittiği an (UTC).</param>
public sealed record WhatsAppReplyState(bool CanReply, string? BlockedReason, string? Phone, DateTime? WindowEndDate);

/// <summary>Firmanın WhatsApp numarası.</summary>
public interface IWhatsAppAccountService
{
    /// <summary>
    /// Erişim anahtarıyla numarayı okur, WhatsApp Business hesabında olduğunu doğrular, numarayı eklenti ayarına yazar ve hesabın
    /// mesaj bildirimlerini uygulamaya açar. Bağlantı testi bunu çağırır; tekrar edilmesi zararsızdır. Bilgiler geçersizse hata
    /// fırlatır.
    /// </summary>
    Task<string> LinkAsync(Guid companyId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Yazışması değişen kayıtları öğrenmek isteyenler (Mesaj Merkezi) uygular. Kayıt yazıldıktan sonra çağrılır; uygulayan
/// beklemeden döner ve hata fırlatmaz.
/// </summary>
public interface IWhatsAppConversationChangeListener
{
    void OnConversationsChanged(IReadOnlyCollection<Guid> conversationIds);
}
