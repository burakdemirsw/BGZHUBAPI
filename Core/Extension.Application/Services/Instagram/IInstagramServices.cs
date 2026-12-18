using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Company;
using Extension.Application.DTOs.Instagram;

namespace Extension.Application.Services.Instagram;

/// <summary>
/// Meta'nın gönderdiği Instagram bildirimleri (webhook): <c>GET / POST api/integrations/instagram/webhook</c>. Adres bütün
/// firmalarda ortaktır; mesajın hangi firmaya geldiği bildirimdeki hesap kimliğinden bulunur.
/// </summary>
public interface IInstagramWebhookService
{
    /// <summary>Meta'nın abonelik doğrulamasındaki anahtar kayıtlıyla (appsettings, yoksa dbo.InstagramAppSettings) aynı mı.</summary>
    Task<bool> IsVerifyTokenValidAsync(string? verifyToken, CancellationToken cancellationToken = default);

    /// <summary>X-Hub-Signature-256 başlığı gövdenin kayıtlı gizli anahtarlardan biriyle imzası mı.</summary>
    Task<bool> IsSignatureValidAsync(byte[] body, string? signatureHeader, CancellationToken cancellationToken = default);

    /// <summary>Gelen ve giden mesajları yazar; tanınmayan hesap ya da olay atlanır, hata fırlatmaz.</summary>
    Task ReceiveAsync(byte[] body, CancellationToken cancellationToken = default);
}

/// <summary>Sohbetler'den Instagram'a cevap.</summary>
public interface IInstagramMessageService
{
    /// <summary>Cevap yazılabilir mi; yazılamıyorsa nedeni (24 saat geçti, hesap bağlı değil).</summary>
    Task<InstagramReplyState> GetReplyStateAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>Mesajı Instagram'a gönderir ve yazışmaya ekler.</summary>
    Task SendAsync(Guid userId, Guid conversationId, string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın metin cevabı: kullanıcı yetkisine bakılmaz (çağıran, yazışmayı şirketin kaydından bulur).
    /// Mesaj yazışmaya asistan cevabı olarak eklenir; Instagram'daki mesaj kimliğini döner. 24 saat geçtiyse hata fırlatır.
    /// </summary>
    Task<string> SendAssistantTextAsync(Guid conversationId, string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın ürün kartları (Instagram'ın yana kayan görselli kartları, en çok
    /// <see cref="Extension.Domain.Entities.InstagramCodes.TemplateLimits.MaxElements"/>). Yazışmaya kartların adlarıyla asistan cevabı
    /// olarak eklenir; mesaj kimliğini döner.
    /// </summary>
    Task<string> SendAssistantCardsAsync(Guid conversationId, IReadOnlyList<InstagramCard> cards, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın hızlı cevaplı mesajı: metin ve altında düğmeler (en çok
    /// <see cref="Extension.Domain.Entities.InstagramCodes.TemplateLimits.MaxQuickReplies"/>). Müşteri düğmeye basınca düğmenin yazısı
    /// onun mesajı olarak gelir. Yazışmaya metin ve düğmelerin adlarıyla eklenir; mesaj kimliğini döner.
    /// </summary>
    Task<string> SendAssistantQuickRepliesAsync(Guid conversationId, string text, IReadOnlyList<InstagramQuickReply> options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın görseli (tahmini görsel). imageUrl herkese açık, kalıcı adrestir; Instagram görseli oradan indirir.
    /// Yazışmaya note metni ve görselin adresiyle asistan cevabı olarak eklenir (Instagram'da yalnız görsel görünür); mesaj kimliğini döner.
    /// </summary>
    Task<string> SendAssistantImageAsync(Guid conversationId, string imageUrl, string note, CancellationToken cancellationToken = default);
}

/// <summary>
/// Instagram'ın görselli kartı: başlık, alt yazı (fiyat), görsel ve bağlantı düğmesi. Kartın kendisine dokunmak da bağlantıyı açar.
/// Sınırı aşan metin kısaltılır.
/// </summary>
public sealed record InstagramCard(string Title, string? Subtitle, string? ImageUrl, string? Url, string ButtonTitle);

/// <summary>Hızlı cevap düğmesi: yazısı (en çok 20 karakter, uzunsa kısaltılır) ve dönen kod.</summary>
public sealed record InstagramQuickReply(string Title, string Payload);

/// <param name="Username">Kişinin Instagram kullanıcı adı; okunamadıysa null.</param>
public sealed record InstagramReplyState(bool CanReply, string? BlockedReason, string? Username, DateTime? WindowEndDate);

/// <summary>Firmanın Instagram hesabı.</summary>
public interface IInstagramAccountService
{
    /// <summary>
    /// Erişim anahtarıyla hesabı okur, kimliğini ve kullanıcı adını eklenti ayarına yazar, mesaj bildirimlerine abone olur.
    /// Bağlantı testi bunu çağırır; tekrar edilmesi zararsızdır. Anahtar geçersizse hata fırlatır.
    /// </summary>
    Task<string> LinkAsync(Guid companyId, CancellationToken cancellationToken = default);
}

/// <summary>
/// "Instagram ile bağlan": firma, erişim anahtarını elle girmek yerine Meta'nın penceresinde (Facebook Login for Business)
/// işletmesini ve Instagram hesabını seçer. Pencere panele kodla döner; kod anahtara çevrilip eklenti ayarına yazılır ve
/// bağlantı testi (hesabı bağlama) çalışır. Şirket istekte gelmez, kullanıcının şirketidir.
/// </summary>
public interface IInstagramLoginService
{
    /// <summary>
    /// Pencerenin adresini üretir. Dönüş adresi isteği yapan panelin Eklenti Ayarları sayfasıdır; <c>state</c> kullanıcıya ve
    /// şirkete bağlanıp kısa süre saklanır. Eklenti şirkette kapalıysa ya da Meta bilgileri ayarlanmamışsa hata fırlatır.
    /// </summary>
    Task<InstagramLoginStartResponse> StartAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pencereden dönen kodu anahtara çevirir, eklenti ayarına yazar ve bağlantıyı test eder; testin sonucunu döner. Kod bir
    /// kez kullanılır; tanınmayan ya da süresi geçen <c>state</c> <c>INSTAGRAM_007</c> verir.
    /// </summary>
    Task<CompanyExtensionConnectionTestResponse> CompleteAsync(Guid userId, CompleteInstagramLoginRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Instagram mesajlarının Graph API'den okunması (webhook yerine). Meta uygulaması geliştirme modundayken bildirim gelmediği
/// için kullanılır; okunan mesaj webhook'la gelmiş gibi yazışmaya yazılır.
/// </summary>
public interface IInstagramPollService
{
    /// <summary>Hesabı (eklenti ayarında kimliği olan) açık Instagram bağlantıları.</summary>
    Task<IReadOnlyList<Guid>> GetConnectionIdsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Bağlantının hesabındaki yeni mesajları okuyup yazar; yazılan mesaj sayısını döner. Okuma kalınan yerden devam eder
    /// (ilk okumada <see cref="InstagramPollLimits.InitialLookback"/> kadar geriye bakar).
    /// </summary>
    Task<int> PollAsync(Guid companyExtensionId, InstagramPollLimits limits, CancellationToken cancellationToken = default);
}

/// <param name="MaxThreads">Bakılan en fazla yazışma.</param>
/// <param name="MessagesPerThread">Yazışma başına okunan en fazla mesaj.</param>
/// <param name="InitialLookback">İlk okumada geriye bakılan süre.</param>
/// <param name="Overlap">Kalınan yerden ne kadar geriden başlanacağı.</param>
public sealed record InstagramPollLimits(int MaxThreads, int MessagesPerThread, TimeSpan InitialLookback, TimeSpan Overlap);

/// <summary>
/// Yazışması değişen kayıtları öğrenmek isteyenler (Mesaj Merkezi) uygular. Kayıt yazıldıktan sonra çağrılır; uygulayan
/// beklemeden döner ve hata fırlatmaz.
/// </summary>
public interface IInstagramConversationChangeListener
{
    void OnConversationsChanged(IReadOnlyCollection<Guid> conversationIds);
}
