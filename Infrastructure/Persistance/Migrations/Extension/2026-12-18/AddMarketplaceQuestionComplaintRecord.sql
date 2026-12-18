/*
    Soru & Cevap: AI'ın müşteri şikâyetini Müşteri Şikâyetleri'ne kaydetmesi (Ayarlar > Cevaplama, "Şikâyetleri kaydet").

    dbo.MarketplaceQuestionAiSettings
        IsComplaintRecordEnabled   1 (varsayılan): AI cevabı hazırlarken soruda şikâyet görürse (tip + kısa açıklama) şikâyeti
                                   Müşteri Şikâyetleri'ne kaydeder; 0: kaydetmez. Test Alanı'ndaki sorular kaydedilmez,
                                   Sohbetler'den elle kayıt ayardan bağımsızdır.

    Şirketin satırı yoksa da açık sayılır (API). Önkoşul: Migrations/Extension/2026-12-11/AddMarketplaceQuestionAiAutoAnswer.sql.
    İdempotenttir. API açılırken de çalışır (Persistance projesine gömülü: MarketplaceQuestionComplaintRecord.Fields.sql,
    AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiSettings', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.MarketplaceQuestionAiSettings', N'IsComplaintRecordEnabled') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAiSettings ADD IsComplaintRecordEnabled BIT NOT NULL
        CONSTRAINT DF_MarketplaceQuestionAiSettings_IsComplaintRecordEnabled DEFAULT 1;
