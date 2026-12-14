/*
    E-Ticaret AI Asistanı — asistanın çözemediği konuda "Yetkiliye bildireyim mi?" sorusu.

      dbo.StorefrontChatSessions  OperatorRequestedDate: ziyaretçi onayladı, mağazaya bildirildi (UTC); temsilci yazınca, istek
                                  panelde kapatılınca ya da sohbet arşivlenince boşalır,
                                  OperatorNotifiedDate: son bildirimin gittiği an (beklerken yapılan hatırlatmaların arası),
                                  OperatorRequestReason: asistanın yazdığı kısa konu (bildirimde ve panelde görünür).

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontOperatorRequest.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan sohbetleri okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i
    biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'OperatorRequestedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD OperatorRequestedDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'OperatorNotifiedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD OperatorNotifiedDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'OperatorRequestReason') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD OperatorRequestReason NVARCHAR(300) NULL;
