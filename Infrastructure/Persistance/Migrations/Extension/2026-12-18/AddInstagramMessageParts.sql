/*
    Instagram mesajlarının bütün içeriği: Sohbetler'de fotoğraf, GIF, video, ses, dosya, paylaşılan gönderi / Reels, hikâye
    yanıtı / bahsetme, yanıtlanan mesaj, tepki ve düzenleme gösterilir.

      dbo.InstagramMessages.AttachmentsJson           mesajın bütün ekleri (JSON); AttachmentType / AttachmentUrl ilk ektir
      dbo.InstagramMessages.ReplyToExternalMessageId  kişinin yanıtladığı mesajın Instagram'daki kimliği
      dbo.InstagramMessages.Reaction                  kişinin mesaja tepkisi (emoji)
      dbo.InstagramMessages.IsEdited                  kişi mesajı gönderdikten sonra düzenledi

    Instagram'ın içeriğini vermediği mesajlar şimdiye kadar "Instagram'ın gösteremediği bir mesaj" metniyle yazılıyordu; artık
    metinleri boş, ekleri "unsupported"dır (Sohbetler açıklamasını ve Instagram'da açan bağlantıyı gösterir).

    Kolon boyları Persistance/Context/AIMessageDbContext.cs ile aynıdır. API'den ÖNCE çalıştırılır (yayındaki eski API yeni
    kolonları okumaz, bozulmaz). API'den SONRA Inbox/2026-12-18/RefreshInstagramInboxMessages.sql çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.InstagramMessages', N'AttachmentsJson') IS NULL
    ALTER TABLE dbo.InstagramMessages ADD AttachmentsJson NVARCHAR(MAX) NULL;
GO

IF COL_LENGTH(N'dbo.InstagramMessages', N'ReplyToExternalMessageId') IS NULL
    ALTER TABLE dbo.InstagramMessages ADD ReplyToExternalMessageId NVARCHAR(200) NULL;
GO

IF COL_LENGTH(N'dbo.InstagramMessages', N'Reaction') IS NULL
    ALTER TABLE dbo.InstagramMessages ADD Reaction NVARCHAR(32) NULL;
GO

IF COL_LENGTH(N'dbo.InstagramMessages', N'IsEdited') IS NULL
    ALTER TABLE dbo.InstagramMessages ADD IsEdited BIT NOT NULL CONSTRAINT DF_InstagramMessages_IsEdited DEFAULT 0;
GO

-- İçeriği verilmeyen mesajın eski metni ek türüne çevrilir.
UPDATE dbo.InstagramMessages
SET Text = N'', AttachmentType = N'unsupported', UpdatedDate = SYSUTCDATETIME()
WHERE Text = N'Instagram''ın gösteremediği bir mesaj' AND AttachmentType IS NULL;
GO

SELECT c.name, t.name AS type_name, c.max_length, c.is_nullable
FROM sys.columns c
JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID(N'dbo.InstagramMessages')
  AND c.name IN (N'AttachmentsJson', N'ReplyToExternalMessageId', N'Reaction', N'IsEdited');

SELECT COUNT(*) AS UnsupportedMessages FROM dbo.InstagramMessages WHERE AttachmentType = N'unsupported';
GO
