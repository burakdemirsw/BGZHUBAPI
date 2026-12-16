namespace Inbox.Domain.Constants;

/// <summary>Mesaj Merkezi'nin veritabanı kodları ve ekrana giden karşılıkları.</summary>
public static class InboxCodes
{
    /// <summary>
    /// dbo.InboxChannels.SourceCode — kanalın konuşmalarını hangi adaptörün okuduğu. Aynı kaynaktan birden çok kanal türü
    /// (Trendyol, Hepsiburada) ve aynı türden birden çok hesap gelebilir.
    /// </summary>
    public static class Sources
    {
        public const string MarketplaceQuestion = "marketplace_question";
        public const string StorefrontChat = "storefront_chat";
        public const string InstagramDirect = "instagram_direct";
    }

    /// <summary>dbo.InboxConversations.TypeCode</summary>
    public static class ConversationTypes
    {
        /// <summary>Tek soru, sınırlı cevap (pazaryeri ürün sorusu).</summary>
        public const byte Question = 1;
        /// <summary>Karşılıklı yazışma (site sohbeti).</summary>
        public const byte Chat = 2;
        /// <summary>
        /// Sosyal medya / mesajlaşma uygulamasındaki doğrudan mesaj (Instagram DM). Karşılıklı yazışmadır ama site sohbetinin
        /// çevrimiçi, sepet, AI gibi bilgileri yoktur; ekran onu Mesaj Merkezi uçlarıyla okur ve yazar.
        /// </summary>
        public const byte Direct = 3;

        public static string NameOf(byte code) => code switch
        {
            Question => "question",
            Direct => "direct",
            _ => "chat",
        };
    }

    /// <summary>dbo.InboxConversations.StatusCode</summary>
    public static class ConversationStatuses
    {
        /// <summary>Firmanın cevabını bekliyor.</summary>
        public const byte Waiting = 1;
        /// <summary>Son sözü firma (temsilci ya da AI) söyledi ya da AI yürütüyor.</summary>
        public const byte Answered = 2;
        /// <summary>Cevaplanamaz: süresi doldu, reddedildi.</summary>
        public const byte Closed = 3;

        public static string NameOf(byte code) => code switch
        {
            Waiting => "waiting",
            Closed => "closed",
            _ => "answered",
        };
    }

    /// <summary>dbo.InboxMessages.RoleCode</summary>
    public static class MessageRoles
    {
        public const byte Customer = 1;
        public const byte Assistant = 2;
        /// <summary>Panelden yazan temsilci.</summary>
        public const byte Agent = 3;
        /// <summary>Kanalın kendi panelinden ya da uygulamasından yazılan cevap.</summary>
        public const byte External = 4;

        public static string NameOf(byte code) => code switch
        {
            Assistant => "assistant",
            Agent => "agent",
            External => "external",
            _ => "customer",
        };
    }

    /// <summary>dbo.InboxMessages.DeliveryStatus; yalnız giden mesajda doludur.</summary>
    public static class DeliveryStatuses
    {
        public const byte Sent = 1;
        /// <summary>Kanal mesajı reddetti (ör. pazaryeri cevabı onaylamadı).</summary>
        public const byte Failed = 4;
    }

    /// <summary>Canlı bildirimin türü (InboxHub, olay "InboxActivity").</summary>
    public static class ActivityKinds
    {
        public const string Message = "message";
        public const string State = "state";
        public const string Typing = "typing";
    }
}
