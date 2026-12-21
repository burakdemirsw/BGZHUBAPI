using System;
using System.Collections.Generic;
using System.Linq;

namespace Extension.Domain.Entities;

/// <summary>WhatsApp Business (Cloud API) mesajlaşma sabitleri.</summary>
public static class WhatsAppCodes
{
    /// <summary>dbo.ExtensionDefinitions.Code</summary>
    public const string ProviderCode = "whatsapp";

    /// <summary>
    /// Mesajın ek türleri (<see cref="WhatsAppAttachment.Type"/>, WhatsAppMessage.AttachmentType). WhatsApp'ın "document"ı
    /// <see cref="File"/>, "contacts"ı <see cref="Contact"/> yazılır.
    /// </summary>
    public static class AttachmentTypes
    {
        public const string Image = "image";
        public const string Sticker = "sticker";
        public const string Video = "video";
        /// <summary>Ses dosyası ya da sesli mesaj.</summary>
        public const string Audio = "audio";
        public const string File = "file";
        /// <summary>Konum: Title adı / adresi, Url haritada açan bağlantı.</summary>
        public const string Location = "location";
        /// <summary>Paylaşılan kişi kartı: Title adı, Subtitle telefonu.</summary>
        public const string Contact = "contact";
        /// <summary>Kişi reklama tıklayıp yazdı; Title reklamın başlığı, Url görseli, Link reklamın adresi.</summary>
        public const string Ad = "ad";
        /// <summary>Kişi WhatsApp kataloğundan sipariş gönderdi (içeriği yazışmada gösterilmez).</summary>
        public const string Order = "order";
        /// <summary>WhatsApp'ın içeriğini vermediği mesaj (unsupported / bilinmeyen tür).</summary>
        public const string Unsupported = "unsupported";
        /// <summary>Asistanın gönderdiği ürün kartı: Url görseli, Title adı, Subtitle fiyatı, Link sitedeki sayfası.</summary>
        public const string Template = "template";
    }

    /// <summary>Ekin ekranda görünen adı; listede olmayan tür "Ek" yazılır.</summary>
    private static readonly IReadOnlyDictionary<string, string> AttachmentLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [AttachmentTypes.Image] = "Fotoğraf",
        [AttachmentTypes.Sticker] = "Çıkartma",
        [AttachmentTypes.Video] = "Video",
        [AttachmentTypes.Audio] = "Sesli mesaj",
        [AttachmentTypes.File] = "Dosya",
        [AttachmentTypes.Location] = "Konum",
        [AttachmentTypes.Contact] = "Kişi kartı",
        [AttachmentTypes.Ad] = "Reklamınızdan yazdı",
        [AttachmentTypes.Order] = "Katalogdan sipariş gönderdi",
        [AttachmentTypes.Unsupported] = "WhatsApp'ın göstermediği mesaj",
        [AttachmentTypes.Template] = "Ürün kartı",
    };

    public static string AttachmentLabel(string attachmentType)
        => AttachmentLabels.TryGetValue(attachmentType, out var label) ? label : "Ek";

    /// <summary>Kendi sunucumuza indirilip saklanan ek türleri (WhatsApp'ta medya kimlikle gelir, adresi anahtar ister).</summary>
    public static bool IsMediaAttachment(string attachmentType) => attachmentType is
        AttachmentTypes.Image or AttachmentTypes.Sticker or AttachmentTypes.Video or AttachmentTypes.Audio or AttachmentTypes.File;

    /// <summary>WhatsApp, kişinin son mesajından sonra bu kadar saat serbest cevap yazdırır; sonrası ücretli şablon ister.</summary>
    public const int ReplyWindowHours = 24;

    /// <summary>WhatsApp'ın kabul ettiği en uzun metin mesajı.</summary>
    public const int MaxMessageLength = 4096;

    /// <summary>Kişinin numarasıyla WhatsApp yazışmasını açan adres.</summary>
    public static string? ChatLink(string? waId)
    {
        var digits = Digits(waId);
        return digits.Length == 0 ? null : $"https://wa.me/{digits}";
    }

    /// <summary>Numaranın ekranda görünen hâli: "+" ve rakamlar ("+905321234567").</summary>
    public static string? DisplayPhone(string? waId)
    {
        var digits = Digits(waId);
        return digits.Length == 0 ? null : "+" + digits;
    }

    private static string Digits(string? value) => new((value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

    /// <summary>dbo.CompanyExtensionSettings.Key</summary>
    public static class SettingKeys
    {
        /// <summary>Firmanın girdiği kalıcı erişim anahtarı (Meta Business'ta sistem kullanıcısı için oluşturulur).</summary>
        public const string AccessToken = "access_token";

        /// <summary>Firmanın girdiği numara kimliği (WhatsApp Manager / API Setup'taki "Phone number ID").</summary>
        public const string PhoneNumberId = "phone_number_id";

        /// <summary>Firmanın girdiği WhatsApp Business hesabının kimliği ("WhatsApp Business Account ID").</summary>
        public const string BusinessAccountId = "business_account_id";

        /// <summary>Bağlantı testinde doğrulanıp yazılır; gelen mesajın hangi firmaya ait olduğu bununla bulunur.</summary>
        public const string LinkedPhoneNumberId = "whatsapp_phone_number_id";

        /// <summary>Bağlantı testinde WhatsApp'tan okunur; Sohbetler'de hesabın adı olarak görünür ("+1 555-647-4710").</summary>
        public const string DisplayPhoneNumber = "whatsapp_display_phone_number";

        /// <summary>Bağlantı testinde WhatsApp'tan okunur: numaranın onaylı işletme adı.</summary>
        public const string VerifiedName = "whatsapp_verified_name";
    }

    /// <summary>dbo.WhatsAppMessages.RoleCode</summary>
    public static class MessageRoles
    {
        public const byte Customer = 1;

        /// <summary>Panelden (Sohbetler) yazılan cevap.</summary>
        public const byte Agent = 2;

        /// <summary>Başka bir uygulamadan yazılan cevap (bildirimle öğrenilen).</summary>
        public const byte External = 3;

        /// <summary>Sosyal Medya AI Asistanı'nın cevabı (metin, düğmeler ya da ürün kartı).</summary>
        public const byte Assistant = 4;
    }

    /// <summary>WhatsApp'ın etkileşimli mesaj sınırları.</summary>
    public static class InteractiveLimits
    {
        /// <summary>Düğmeli mesajda en fazla düğme; fazlası listeyle gönderilir.</summary>
        public const int MaxButtons = 3;

        /// <summary>Düğme yazısı en fazla bu kadar karakter olur.</summary>
        public const int MaxButtonTitleLength = 20;

        /// <summary>Listede en fazla seçenek.</summary>
        public const int MaxListRows = 10;

        /// <summary>Liste seçeneğinin yazısı en fazla bu kadar karakter olur.</summary>
        public const int MaxRowTitleLength = 24;

        /// <summary>Liste seçeneğinin açıklaması en fazla bu kadar karakter olur.</summary>
        public const int MaxRowDescriptionLength = 72;

        /// <summary>Etkileşimli mesajın ve görsel açıklamasının metni en fazla bu kadar karakter olur.</summary>
        public const int MaxBodyLength = 1024;

        /// <summary>Düğmenin / seçeneğin dönen kodu en fazla bu kadar karakter olur.</summary>
        public const int MaxPayloadLength = 200;
    }

    /// <summary>Bir cevapta gönderilen en fazla ürün kartı (WhatsApp'ta her kart ayrı mesajdır).</summary>
    public const int MaxProductCards = 4;
}
