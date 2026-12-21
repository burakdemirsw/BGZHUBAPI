using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Domain.Entities;

/// <summary>
/// WhatsApp mesajının bir eki (WhatsAppMessage.AttachmentsJson). Type <see cref="WhatsAppCodes.AttachmentTypes"/>'tır. Url ekin
/// kendisidir (fotoğraf, video, ses, dosya, çıkartma; kendi sunucumuzda), konumda harita bağlantısı, ürün kartında ürünün
/// görseli. WhatsApp'ın medya adresi erişim anahtarı ister; indirilemeyen ekin Url'si boş kalır.
/// </summary>
public sealed record WhatsAppAttachment(string Type, string? Url = null)
{
    /// <summary>Dosyanın adı, konumun adı / adresi, paylaşılan kişinin adı ya da ürün kartının ürün adı.</summary>
    public string? Title { get; init; }

    /// <summary>Ürün kartının alt yazısı (fiyat) ya da paylaşılan kişinin telefonu.</summary>
    public string? Subtitle { get; init; }

    /// <summary>Ürün kartının açtığı sayfa (sitedeki ürün) ya da reklamın adresi; yoksa null.</summary>
    public string? Link { get; init; }

    /// <summary>Url'nin türü: "image", "video" ya da "audio".</summary>
    public string? MediaType { get; init; }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };

    public static string? Serialize(IReadOnlyCollection<WhatsAppAttachment> attachments)
        => attachments.Count == 0 ? null : JsonSerializer.Serialize(attachments, Json);

    /// <summary>Mesajın ekleri; bozuk kayıtta ilk ek (AttachmentType / AttachmentUrl) okunur.</summary>
    public static IReadOnlyList<WhatsAppAttachment> Read(WhatsAppMessage message)
    {
        if (!string.IsNullOrWhiteSpace(message.AttachmentsJson))
        {
            try
            {
                var list = JsonSerializer.Deserialize<List<WhatsAppAttachment>>(message.AttachmentsJson, Json);
                if (list is { Count: > 0 })
                    return list.Where(a => !string.IsNullOrWhiteSpace(a.Type)).ToList();
            }
            catch (JsonException)
            {
                // Bozuk kayıt: ilk ekle devam edilir
            }
        }

        return string.IsNullOrWhiteSpace(message.AttachmentType)
            ? []
            : [new WhatsAppAttachment(message.AttachmentType, message.AttachmentUrl)];
    }
}
