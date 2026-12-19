/*
    Sosyal Medya AI Asistanı — sohbetten sipariş (Ayarlar > Sipariş İşlemleri, "Sohbetten sipariş al").

      dbo.SocialAssistantSettings.IsOrderEnabled           0 (varsayılan): asistan sipariş almaz, ürünü sitede aldırır. 1: ürünü sepete
                                                           ekler; havale / kapıda ödemede siparişi mesajlaşarak alıp siteye yazar,
                                                           kartla ödemede sitenin ödeme sayfasına bağlantı gönderir. Ödeme yöntemleri,
                                                           kargo ve havale bilgisi Web Sitesi AI Asistanı'nın ayarlarıdır.
      dbo.SocialAssistantConversations.OrderSummaryKey        müşteriye gönderilen son sipariş özetinin anahtarı; sipariş yalnız onunla verilir
      dbo.SocialAssistantConversations.OrderSummaryDate       özetin gönderildiği an (UTC)
      dbo.StorefrontChatSessions.ChannelCode               doluysa oturum sosyal medya konuşmasının sepet / sipariş kaydıdır (kimliği
                                                           konuşmanın kimliği, müşterisi CustomerId); Sohbetler'de site sohbeti olarak
                                                           listelenmez.

    Var olan kayıtlarda bir şey değişmez (sipariş kapalı başlar). İdempotenttir (tablo yoksa ya da kolon varsa hiçbir şey yapmaz).
    API açılırken de çalışır (gömülü: SocialAssistantOrdering.Fields.sql, AppSchemaInstaller, SocialAssistantComplaintRecord.Fields.sql'den
    sonra); API'nin bu sürümü kolonlar olmadan asistan ayarlarını ve site sohbetlerini okuyamaz. GO ve süslü ayraç kullanılmaz (EF,
    script'i biçim metni olarak okur).
*/
IF OBJECT_ID(N'dbo.SocialAssistantSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsOrderEnabled') IS NULL
    ALTER TABLE dbo.SocialAssistantSettings ADD IsOrderEnabled BIT NOT NULL
        CONSTRAINT DF_SocialAssistantSettings_IsOrderEnabled DEFAULT (0);

IF OBJECT_ID(N'dbo.SocialAssistantConversations', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantConversations', N'OrderSummaryKey') IS NULL
    ALTER TABLE dbo.SocialAssistantConversations ADD OrderSummaryKey VARCHAR(64) NULL;

IF OBJECT_ID(N'dbo.SocialAssistantConversations', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantConversations', N'OrderSummaryDate') IS NULL
    ALTER TABLE dbo.SocialAssistantConversations ADD OrderSummaryDate DATETIME2 NULL;

IF OBJECT_ID(N'dbo.StorefrontChatSessions', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.StorefrontChatSessions', N'ChannelCode') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD ChannelCode NVARCHAR(30) NULL;
