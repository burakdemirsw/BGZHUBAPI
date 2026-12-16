using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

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
}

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
/// Yazışması değişen kayıtları öğrenmek isteyenler (Mesaj Merkezi) uygular. Kayıt yazıldıktan sonra çağrılır; uygulayan
/// beklemeden döner ve hata fırlatmaz.
/// </summary>
public interface IInstagramConversationChangeListener
{
    void OnConversationsChanged(IReadOnlyCollection<Guid> conversationIds);
}
