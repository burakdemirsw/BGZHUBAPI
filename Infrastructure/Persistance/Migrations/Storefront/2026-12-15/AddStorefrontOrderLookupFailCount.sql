/*
    E-Ticaret AI Asistanı — sohbette siparişini bulamayan ziyaretçiye 3 hak.

      dbo.StorefrontChatSessions.OrderLookupFailCount   Sohbette aranıp bulunamayan sipariş sayısı. 3'e ulaşınca sipariş bu
                                                       sohbette yeniden aranmaz (SMS de gönderilmez); ziyaretçi Sipariş Takip
                                                       sayfasına, sayfa yoksa yetkiliye yönlendirilir.

    İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken de çalışır (gömülü: StorefrontOrderLookupFailCount.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolon olmadan sohbet oturumunu okuyamaz. GO ve süslü ayraç kullanılmaz (EF,
    script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'OrderLookupFailCount') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD OrderLookupFailCount INT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_OrderLookupFailCount DEFAULT (0);
