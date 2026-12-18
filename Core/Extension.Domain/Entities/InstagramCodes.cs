using System;
using System.Collections.Generic;

namespace Extension.Domain.Entities;

/// <summary>Instagram doğrudan mesaj (DM) sabitleri.</summary>
public static class InstagramCodes
{
    /// <summary>Ekin ekranda görünen adı (InstagramMessage.AttachmentType); listede olmayan tür "Ek" yazılır.</summary>
    private static readonly IReadOnlyDictionary<string, string> AttachmentLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["image"] = "Fotoğraf",
        ["video"] = "Video",
        ["audio"] = "Sesli mesaj",
        ["file"] = "Dosya",
        ["share"] = "Gönderi paylaştı",
        ["ig_reel"] = "Reels paylaştı",
        ["reel"] = "Reels paylaştı",
        ["story_mention"] = "Hikâyesinde sizden bahsetti",
        ["animated_image"] = "GIF",
        ["sticker"] = "Çıkartma",
    };

    public static string AttachmentLabel(string attachmentType)
        => AttachmentLabels.TryGetValue(attachmentType, out var label) ? label : "Ek";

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
