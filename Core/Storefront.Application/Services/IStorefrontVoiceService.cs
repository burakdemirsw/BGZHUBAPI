using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;

namespace Storefront.Application.Services;

/// <summary>Sohbetteki sesli mesaj (ziyaretçi ve temsilci): kayıt doğrulanır, saklanır ve yazıya dökülür.</summary>
public interface IStorefrontVoiceService
{
    /// <summary>Kayıt yazıya dökülebiliyor mu; değilse ziyaretçi ses gönderemez (asistan onu anlayamaz).</summary>
    Task<bool> IsTranscriptionEnabledAsync(CancellationToken cancellationToken = default);

    /// <summary>Base64 kaydı okur. Ses olmayan ya da bozuk dosyada STOREFRONT_146, sınırı aşanda 147 fırlatır.</summary>
    StorefrontVoiceRecording Read(string? base64, int? durationSeconds);

    /// <summary>Kaydı saklar ve adresini döner; saklanamazsa null.</summary>
    Task<string?> StoreAsync(Guid companyId, Guid sessionId, StorefrontVoiceRecording recording, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kaydın yazıya dökülmüş hâli; dökülemediyse null. Maliyeti sohbetin AI maliyetine yazılır. userId: kaydı panelden
    /// gönderen temsilci (ziyaretçide null).
    /// </summary>
    Task<string?> TranscribeAsync(Guid companyId, Guid sessionId, Guid? userId, StorefrontVoiceRecording recording, CancellationToken cancellationToken = default);
}
