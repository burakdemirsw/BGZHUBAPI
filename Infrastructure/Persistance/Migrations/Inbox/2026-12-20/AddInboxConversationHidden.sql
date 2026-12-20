/*
    Sohbetler — yazışmayı gizleme (sosyal medya mesajları).

      dbo.InboxConversations.IsHidden  yönetici yazışmayı gizledi: yalnız "Gizlenenler" görünümünde listelenir, mesajları
                                       silinmez. Kişi yeniden yazınca API 0 yapar. Var olan ve yeni kayıtlar 0'dır.

    API'den ÖNCE çalıştırılır (yayındaki eski API yeni kolonu okumaz, bozulmaz). İdempotenttir; tekrar çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.InboxConversations', N'IsHidden') IS NULL
    ALTER TABLE dbo.InboxConversations ADD IsHidden BIT NOT NULL CONSTRAINT DF_InboxConversations_IsHidden DEFAULT 0;
GO

SELECT c.name, t.name AS type_name, c.is_nullable
FROM sys.columns c
JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID(N'dbo.InboxConversations') AND c.name = N'IsHidden';
GO
