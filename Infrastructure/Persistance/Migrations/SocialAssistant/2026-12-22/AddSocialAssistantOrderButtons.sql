/*
    Sosyal Medya AI Asistanı — sohbetten siparişte düğmeler (Ayarlar > Sipariş İşlemleri).

      dbo.SocialAssistantSettings.IsAddToCartButtonsEnabled   1 (varsayılan): ürün kartlarının ardından ürün başına "sepete ekle" düğmesi
                                                              gider; basınca ürün AI'sız sepete eklenir (beden / renk düğmeyle sorulur).
      dbo.SocialAssistantSettings.IsOrderButtonsEnabled       1 (varsayılan): siparişin seçimli adımları (Siparişi tamamla, ödeme yöntemi,
                                                              kayıtlı bilgi / adres, "Kod gelmedi") düğmeyle sorulur, basınca AI'sız ilerler.
      dbo.SocialAssistantConversations.OfferedOptionsJson     müşteriye en son sunulan düğmeler ve siparişin beklediği adım (JSON)
      dbo.SocialAssistantConversations.OptionsOfferedDate     düğmelerin gönderildiği an (UTC)

    İkisi de yalnız "Sohbetten sipariş al" açıkken çalışır (o kapalı başlar). İdempotenttir (tablo yoksa ya da kolon varsa hiçbir şey
    yapmaz). API açılırken de çalışır (gömülü: SocialAssistantOrderButtons.Fields.sql, AppSchemaInstaller,
    SocialAssistantOrdering.Fields.sql'den sonra); API'nin bu sürümü kolonlar olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF OBJECT_ID(N'dbo.SocialAssistantSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsAddToCartButtonsEnabled') IS NULL
    ALTER TABLE dbo.SocialAssistantSettings ADD IsAddToCartButtonsEnabled BIT NOT NULL
        CONSTRAINT DF_SocialAssistantSettings_IsAddToCartButtonsEnabled DEFAULT (1);

IF OBJECT_ID(N'dbo.SocialAssistantSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsOrderButtonsEnabled') IS NULL
    ALTER TABLE dbo.SocialAssistantSettings ADD IsOrderButtonsEnabled BIT NOT NULL
        CONSTRAINT DF_SocialAssistantSettings_IsOrderButtonsEnabled DEFAULT (1);

IF OBJECT_ID(N'dbo.SocialAssistantConversations', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantConversations', N'OfferedOptionsJson') IS NULL
    ALTER TABLE dbo.SocialAssistantConversations ADD OfferedOptionsJson NVARCHAR(MAX) NULL;

IF OBJECT_ID(N'dbo.SocialAssistantConversations', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantConversations', N'OptionsOfferedDate') IS NULL
    ALTER TABLE dbo.SocialAssistantConversations ADD OptionsOfferedDate DATETIME2 NULL;
