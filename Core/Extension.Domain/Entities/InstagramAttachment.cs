using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Domain.Entities;

/// <summary>
/// Instagram mesajının bir eki (InstagramMessage.AttachmentsJson). Type <see cref="InstagramCodes.AttachmentTypes"/>'tır.
/// Url ekin kendisidir (fotoğraf, video, ses, hikâye, gönderinin görseli); IsStored ise kendi sunucumuzdadır, değilse
/// Instagram'ın süreli adresidir.
/// </summary>
public sealed record InstagramAttachment(string Type, string? Url = null)
{
    /// <summary>Gönderi / Reels / reklam başlığı, dosyanın adı ya da ürün kartının (template) ürün adı.</summary>
    public string? Title { get; init; }

    /// <summary>Ürün kartının alt yazısı (fiyat; "805,00 TL (1.140,00 TL yerine)").</summary>
    public string? Subtitle { get; init; }

    /// <summary>
    /// Instagram'daki sayfası (paylaşılan gönderinin bağlantısı) ya da ürün kartının açtığı sayfa (sitedeki ürün); bilinmiyorsa null.
    /// </summary>
    public string? Link { get; init; }

    /// <summary>Url'nin türü: "image" ya da "video" (hikâye ve paylaşımda ekran neyle çizeceğini buradan bilir).</summary>
    public string? MediaType { get; init; }

    /// <summary>Url kendi sunucumuzda (indirildi).</summary>
    public bool IsStored { get; init; }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };

    public static string? Serialize(IReadOnlyCollection<InstagramAttachment> attachments)
        => attachments.Count == 0 ? null : JsonSerializer.Serialize(attachments, Json);

    /// <summary>
    /// Mesajın ekleri. Bu alan açılmadan önce yazılan mesajda yalnız ilk ek (AttachmentType / AttachmentUrl) vardır; o okunur.
    /// </summary>
    public static IReadOnlyList<InstagramAttachment> Read(InstagramMessage message)
    {
        if (!string.IsNullOrWhiteSpace(message.AttachmentsJson))
        {
            try
            {
                var list = JsonSerializer.Deserialize<List<InstagramAttachment>>(message.AttachmentsJson, Json);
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
            : [new InstagramAttachment(Normalize(message.AttachmentType), message.AttachmentUrl)];
    }

    /// <summary>Instagram'ın eski / farklı tür adları ortak ada çevrilir.</summary>
    public static string Normalize(string type) => type.ToLowerInvariant() switch
    {
        "share" => InstagramCodes.AttachmentTypes.Post,
        "reel" => InstagramCodes.AttachmentTypes.Reel,
        var value => value,
    };
}
