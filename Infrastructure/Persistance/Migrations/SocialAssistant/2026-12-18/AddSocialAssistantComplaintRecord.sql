/*
    Sosyal Medya AI Asistanı — şikâyet kaydı ayarı (Ayarlar > Özellikler, "Şikâyetleri kaydet").

      dbo.SocialAssistantSettings.IsComplaintRecordEnabled   1 (varsayılan): asistan müşterinin şikâyetini Müşteri Şikâyetleri'ne
                                                             kendiliğinden kaydeder; 0: asistana şikâyet kaydetme aracı verilmez.
                                                             Sohbetler'den elle kayıt ayardan bağımsızdır.

    Kolon 1 ile eklenir: var olan ayarlarda bugünkü davranış (her şikâyet kaydedilir) sürer. İdempotenttir (tablo yoksa ya da
    kolon varsa hiçbir şey yapmaz). API açılırken de çalışır (gömülü: SocialAssistantComplaintRecord.Fields.sql,
    AppSchemaInstaller, SocialAssistant.Tables.sql'den sonra); API'nin bu sürümü kolon olmadan asistan ayarlarını okuyamaz. GO ve
    süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF OBJECT_ID(N'dbo.SocialAssistantSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.SocialAssistantSettings', N'IsComplaintRecordEnabled') IS NULL
    ALTER TABLE dbo.SocialAssistantSettings ADD IsComplaintRecordEnabled BIT NOT NULL
        CONSTRAINT DF_SocialAssistantSettings_IsComplaintRecordEnabled DEFAULT (1);
