using System;

namespace Ai.Application.DTOs.Chat;

/// <summary>Sohbetteki bir AI yanıtının listesini Excel'e aktarma isteği.</summary>
public sealed record AiChatExportRequest(Guid ConversationId, Guid MessageId);

/// <summary>
/// Hazırlanan Excel dosyası; sunucuda saklanmaz, yalnız isteği yapan kullanıcıya döner.
/// </summary>
/// <param name="Content">Dosyanın içeriği (JSON'da base64).</param>
/// <param name="RecordCount">Aktarılan kayıt adedi (ör. sipariş).</param>
/// <param name="RowCount">Dosyadaki satır adedi; siparişte her ürün ayrı satırdır.</param>
/// <param name="IsTruncated">Okuma sınırına varıldı; dosyada listenin tamamı yok.</param>
public sealed record AiChatExportFile(
    string FileName,
    string ContentType,
    byte[] Content,
    int RecordCount,
    int RowCount,
    bool IsTruncated);
