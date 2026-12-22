/*
    Sosyal Medya AI Asistanı — WhatsApp numarası doğrulanmış sayılır (Ayarlar > Sipariş İşlemleri).

      dbo.SocialAssistantSettings.IsChannelPhoneVerified   1 (varsayılan): müşterinin WhatsApp numarasını WhatsApp doğruladığı için
                                                           siparişte, sipariş sorgulamada, iade ve iptalde o numaraya SMS kodu
                                                           gönderilmez; başka numaraya yine kod gider. Instagram'da etkisi yoktur.

    İdempotenttir (tablo yoksa ya da kolon varsa hiçbir şey yapmaz). API açılırken de çalışır (gömülü:
    SocialAssistantChannelPhone.Fields.sql, AppSchemaInstaller, SocialAssistantOrderButtons.Fields.sql'den sonra); API'nin bu sürümü
    kolon olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF OBJECT_ID(N'dbo.SocialAssistantSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsChannelPhoneVerified') IS NULL
    ALTER TABLE dbo.SocialAssistantSettings ADD IsChannelPhoneVerified BIT NOT NULL
        CONSTRAINT DF_SocialAssistantSettings_IsChannelPhoneVerified DEFAULT (1);
