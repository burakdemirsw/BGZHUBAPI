using System;
using System.Collections.Generic;

namespace Extension.Domain.Entities;

/// <summary>Instagram doğrudan mesaj (DM) sabitleri.</summary>
public static class InstagramCodes
{
    /// <summary>
    /// Mesajın ek türleri (<see cref="InstagramAttachment.Type"/>, InstagramMessage.AttachmentType). Instagram'ın bildirimdeki ve
    /// okumadaki farklı adları bunlara çevrilir (eski "share" → <see cref="Post"/>, "reel" → <see cref="Reel"/>).
    /// </summary>
    public static class AttachmentTypes
    {
        public const string Image = "image";
        /// <summary>GIF; Url hareketli görselin adresidir.</summary>
        public const string AnimatedImage = "animated_image";
        public const string Sticker = "sticker";
        public const string Video = "video";
        public const string Audio = "audio";
        public const string File = "file";
        /// <summary>Paylaşılan gönderi (Instagram'ın "ig_post"u; eski adı "share").</summary>
        public const string Post = "ig_post";
        /// <summary>Paylaşılan Reels.</summary>
        public const string Reel = "ig_reel";
        /// <summary>Hikâyeye yanıt: Url yanıtlanan hikâyedir, yanıtın kendisi mesajın metnidir.</summary>
        public const string StoryReply = "story_reply";
        /// <summary>Kişi hikâyesinde hesaptan bahsetti; Url o hikâyedir.</summary>
        public const string StoryMention = "story_mention";
        /// <summary>Kişi reklama tıklayıp yazdı; Title reklamın başlığı, Url görseli.</summary>
        public const string Ad = "ad";
        /// <summary>Bir kez görüntülenebilen fotoğraf / video: Instagram içeriğini vermez.</summary>
        public const string Ephemeral = "ephemeral";
        /// <summary>Instagram'ın içeriğini vermediği mesaj (is_unsupported).</summary>
        public const string Unsupported = "unsupported";
        /// <summary>Asistanın gönderdiği ürün kartları (Instagram'dan geri okunduğunda); kartların adları mesajın metnindedir.</summary>
        public const string Template = "template";
    }

    /// <summary>Ekin ekranda görünen adı (InstagramMessage.AttachmentType); listede olmayan tür "Ek" yazılır.</summary>
    private static readonly IReadOnlyDictionary<string, string> AttachmentLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [AttachmentTypes.Image] = "Fotoğraf",
        [AttachmentTypes.AnimatedImage] = "GIF",
        [AttachmentTypes.Sticker] = "Çıkartma",
        [AttachmentTypes.Video] = "Video",
        [AttachmentTypes.Audio] = "Sesli mesaj",
        [AttachmentTypes.File] = "Dosya",
        [AttachmentTypes.Post] = "Gönderi paylaştı",
        ["share"] = "Gönderi paylaştı",
        [AttachmentTypes.Reel] = "Reels paylaştı",
        ["reel"] = "Reels paylaştı",
        [AttachmentTypes.StoryReply] = "Hikâyenize yanıt verdi",
        [AttachmentTypes.StoryMention] = "Hikâyesinde sizden bahsetti",
        [AttachmentTypes.Ad] = "Reklamınızdan yazdı",
        [AttachmentTypes.Ephemeral] = "Bir kez görüntülenen fotoğraf / video",
        [AttachmentTypes.Unsupported] = "Instagram'ın göstermediği mesaj",
        [AttachmentTypes.Template] = "Ürün kartları",
    };

    /// <summary>Hesabın kendi yazdığı mesajda (Instagram uygulamasından) hikâye eklerinin adı.</summary>
    private static readonly IReadOnlyDictionary<string, string> AccountAttachmentLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [AttachmentTypes.StoryReply] = "Hikâyesine yanıt verdiniz",
        [AttachmentTypes.StoryMention] = "Hikâyenizde ondan bahsettiniz",
    };

    public static string AttachmentLabel(string attachmentType, bool isFromAccount = false)
        => isFromAccount && AccountAttachmentLabels.TryGetValue(attachmentType, out var own) ? own
            : AttachmentLabels.TryGetValue(attachmentType, out var label) ? label : "Ek";

    /// <summary>Kendi sunucumuza indirilip saklanan ek türleri; hikâyeler Instagram'ın kuralıyla saklanmaz, adresinden gösterilir.</summary>
    public static bool IsStoredAttachment(string attachmentType) => attachmentType is
        AttachmentTypes.Image or AttachmentTypes.AnimatedImage or AttachmentTypes.Sticker
        or AttachmentTypes.Video or AttachmentTypes.Audio or AttachmentTypes.File;

    /// <summary>dbo.ExtensionDefinitions.Code</summary>
    public const string ProviderCode = "instagram";

    /// <summary>
    /// "Instagram ile bağlan" penceresinin panele döndüğü sayfa (Eklenti Ayarları). Meta panelinde "Valid OAuth Redirect URIs"
    /// listesine bu sayfanın tam adresi yazılır (ör. https://hub.raftakip.com/admin/company-extension-settings).
    /// </summary>
    public const string LoginReturnPath = "admin/company-extension-settings";

    /// <summary>Instagram, kişinin son mesajından sonra bu kadar saat cevap yazdırır.</summary>
    public const int ReplyWindowHours = 24;

    /// <summary>Instagram'ın kabul ettiği en uzun mesaj.</summary>
    public const int MaxMessageLength = 1000;

    /// <summary>Kişiyle Instagram'daki yazışmayı açan adres (içeriği gösterilemeyen mesaj için).</summary>
    public static string? DirectLink(string? username)
        => string.IsNullOrWhiteSpace(username) ? null : $"https://ig.me/m/{Uri.EscapeDataString(username.Trim().TrimStart('@'))}";

    /// <summary>dbo.CompanyExtensionSettings.Key</summary>
    public static class SettingKeys
    {
        /// <summary>Firmanın girdiği Instagram erişim anahtarı (Meta panelinde oluşturulur).</summary>
        public const string AccessToken = "access_token";

        /// <summary>Bağlantı testinde Instagram'dan okunur; gelen mesajın hangi firmaya ait olduğu bununla bulunur.</summary>
        public const string AccountId = "instagram_account_id";

        /// <summary>Bağlantı testinde Instagram'dan okunur; Sohbetler'de hesabın adı olarak görünür.</summary>
        public const string Username = "instagram_username";

        /// <summary>
        /// Mesajların Instagram'dan okunmasında (INSTAGRAM_MESSAGE_POLL) kalınan yer: okunan son yazışmanın Instagram'daki
        /// değişme anı (UTC, ISO 8601). Webhook'ta kullanılmaz.
        /// </summary>
        public const string PolledUntil = "instagram_polled_until";
    }

    /// <summary>dbo.InstagramMessages.RoleCode</summary>
    public static class MessageRoles
    {
        public const byte Customer = 1;

        /// <summary>Panelden (Sohbetler) yazılan cevap.</summary>
        public const byte Agent = 2;

        /// <summary>Instagram uygulamasından yazılan cevap.</summary>
        public const byte External = 3;

        /// <summary>Sosyal Medya AI Asistanı'nın cevabı (metin ya da ürün kartları).</summary>
        public const byte Assistant = 4;
    }

    /// <summary>Instagram'ın görselli kart (generic template) sınırları.</summary>
    public static class TemplateLimits
    {
        /// <summary>Bir mesajdaki en fazla kart (yana kayar).</summary>
        public const int MaxElements = 10;

        /// <summary>Kartın başlığı ve alt yazısı en fazla bu kadar karakter olur.</summary>
        public const int MaxTitleLength = 80;

        /// <summary>Düğme yazısı en fazla bu kadar karakter olur.</summary>
        public const int MaxButtonTitleLength = 20;

        /// <summary>Bir mesajdaki en fazla hızlı cevap düğmesi.</summary>
        public const int MaxQuickReplies = 13;
    }
}
