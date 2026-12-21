/*
    Web Sitesi AI Asistanı — "Siparişim nerede?" kartında doğrulama yöntemi (Ayarlar → Sipariş ve Stok → Sipariş durumu sorgulama).

      dbo.StorefrontWidgets       OrderStatusVerifyMethod: sms (yalnız SMS kodu, varsayılan; bugünkü davranış) / phone (sipariş
                                  numarası + siparişteki telefon numarası, SMS gönderilmez) / both (ziyaretçi seçer).
      dbo.StorefrontChatSessions  OrderMatchPhone / OrderMatchDate: ziyaretçinin sipariş numarasıyla birlikte yazıp siparişteki
                                  telefonla uyuşan numara (5XXXXXXXXX) ve uyuştuğu an (UTC). Numara SMS ile doğrulanmış sayılmaz:
                                  yalnız numarası yazılan (ya da sohbette gösterilen) siparişler açılır, üyenin bütün siparişleri
                                  listelenmez; iptal / iade 30 dakika içinde yapılabilir.

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontOrderVerifyMethod.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan asistan ayarlarını ve sohbetleri okuyamaz. GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql, AddStorefrontOrderStatus.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OrderStatusVerifyMethod') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD OrderStatusVerifyMethod NVARCHAR(10) NOT NULL
        CONSTRAINT DF_StorefrontWidgets_OrderStatusVerifyMethod DEFAULT N'sms';

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'OrderMatchPhone') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD OrderMatchPhone NVARCHAR(20) NULL;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'OrderMatchDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD OrderMatchDate DATETIME2 NULL;
