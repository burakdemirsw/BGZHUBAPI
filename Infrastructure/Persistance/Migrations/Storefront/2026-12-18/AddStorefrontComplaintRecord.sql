/*
    Web Sitesi AI Asistanı — şikâyet kaydı ayarı (Ayarlar > Özellikler > Sohbette, "Şikâyetleri kaydet").

      dbo.StorefrontWidgets.IsComplaintRecordEnabled   1 (varsayılan): asistan ziyaretçinin şikâyetini Müşteri Şikâyetleri'ne
                                                       kendiliğinden kaydeder; 0: asistana şikâyet kaydetme aracı verilmez,
                                                       hiçbir şikâyet kaydedilmez. Sohbetler'den elle kayıt ayardan bağımsızdır.

    Kolon 1 ile eklenir: var olan mağazalarda bugünkü davranış (her şikâyet kaydedilir) sürer. İdempotenttir (kolon varsa hiçbir
    şey yapmaz). API açılırken de çalışır (gömülü: StorefrontComplaintRecord.Fields.sql, AppSchemaInstaller); API'nin bu sürümü
    kolon olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsComplaintRecordEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsComplaintRecordEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsComplaintRecordEnabled DEFAULT (1);
