/*
    Sohbetler — doğrudan mesajda (Instagram) kişinin mesaja tepkisi ve mesajı düzenlemesi.

      dbo.InboxMessages.Reaction  kişinin mesaja tepkisi (emoji); yoksa NULL
      dbo.InboxMessages.IsEdited  kişi mesajı gönderdikten sonra düzenledi

    Doğrudan mesajın ekleri yeni kolon istemez: CardsJson'a parça listesi (InboxMediaPart) olarak yazılır.

    Kolon boyları Inbox.Persistance/Context/Configurations/InboxConfigurations.cs ile aynıdır. API'den ÖNCE çalıştırılır
    (yayındaki eski API yeni kolonları okumaz, bozulmaz). İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.InboxMessages', N'Reaction') IS NULL
    ALTER TABLE dbo.InboxMessages ADD Reaction NVARCHAR(32) NULL;
GO

IF COL_LENGTH(N'dbo.InboxMessages', N'IsEdited') IS NULL
    ALTER TABLE dbo.InboxMessages ADD IsEdited BIT NOT NULL CONSTRAINT DF_InboxMessages_IsEdited DEFAULT 0;
GO

SELECT c.name, t.name AS type_name, c.max_length, c.is_nullable
FROM sys.columns c
JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID(N'dbo.InboxMessages') AND c.name IN (N'Reaction', N'IsEdited');
GO
