namespace Storefront.Domain.Constants;

/// <summary>Sosyal Medya AI Asistanı'nın sabitleri: kanallar, sınırlar ve varsayılanlar.</summary>
public static class SocialAssistantCodes
{
    /// <summary>Asistanın cevap yazdığı kanallar (dbo.SocialAssistantChannels.ChannelCode).</summary>
    public static class Channels
    {
        public const string Instagram = "instagram";
        public const string WhatsApp = "whatsapp";

        public static readonly string[] All = [Instagram, WhatsApp];

        /// <summary>Kanalın müşteriye yazılan adı ("Instagram").</summary>
        public static string NameOf(string code) => code switch
        {
            Instagram => "Instagram",
            WhatsApp => "WhatsApp",
            _ => code,
        };
    }

    /// <summary>Konuşma sonundaki puanın biçimi.</summary>
    public static class RatingStyles
    {
        /// <summary>1-5 yıldız.</summary>
        public const string Stars = "stars";
        /// <summary>Yeterli / Yetersiz.</summary>
        public const string Helpful = "helpful";

        public static readonly string[] All = [Stars, Helpful];
    }

    /// <summary>Engelli hesap adının (kullanıcı adı) ve notunun en uzun hâli.</summary>
    public const int MaxBlockedUsernameLength = 100;
    public const int MaxBlockedNoteLength = 200;

    /// <summary>Şirketin en fazla engelli hesabı.</summary>
    public const int MaxBlockedAccounts = 500;

    /// <summary>Aynı konuşmada puan yeniden sorulmadan geçmesi gereken süre (gün).</summary>
    public const int RatingRepeatDays = 7;

    /// <summary>Aydınlatma metni adresinin en uzun hâli.</summary>
    public const int MaxPrivacyNoticeUrlLength = 500;

    /// <summary>Müşterinin son mesajından sonra beklenen süre (saniye): art arda yazılan mesajlar tek cevapla yanıtlanır.</summary>
    public const int DefaultReplyDelaySeconds = 5;
    public const int MaxReplyDelaySeconds = 60;

    /// <summary>Her cevabın sonuna eklenen metnin en uzun hâli.</summary>
    public const int MaxMessageFooterLength = 100;

    /// <summary>Ürünlerin bağlantısı için girilen site adresinin en uzun hâli.</summary>
    public const int MaxSiteDomainLength = 200;

    /// <summary>AI'a bağlam olarak verilen son mesaj sayısı.</summary>
    public const int HistoryLimit = 20;

    /// <summary>Bir cevapta gösterilecek en fazla ürün (Instagram'da yana kayan kartlar).</summary>
    public const int MaxProductCards = 4;

    /// <summary>Bir konuşmada cevap üretilemezse kaç kez yeniden denenir; sonra o mesaj atlanır ve temsilciye kalır.</summary>
    public const int MaxReplyAttempts = 3;

    /// <summary>Yetkiliye bildirmenin en uzun nedeni.</summary>
    public const int MaxOperatorReasonLength = 300;
}
