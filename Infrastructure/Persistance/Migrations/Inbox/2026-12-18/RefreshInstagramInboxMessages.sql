/*
    Sohbetler — eki olan Instagram yazışmalarını yeniden aktarır: eski kayıtta ek mesajın metnine "[Fotoğraf]" gibi yazılıyordu,
    yeni API eki parça olarak (fotoğraf, video, hikâye…) gönderir. Aktarımı Mesaj Merkezi'nin arka plan işi yapar (yazışmanın
    UpdatedDate'i değişince).

    Extension/2026-12-18/AddInstagramMessageParts.sql ve Inbox/2026-12-18/AddInboxMessageReaction.sql'den ve yeni API
    yayınlandıktan SONRA çalıştırılır (önce çalışırsa eski API eski biçimle aktarır). Tekrar çalıştırmak zararsızdır (yalnız
    yeniden aktarır). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

UPDATE c
SET UpdatedDate = SYSUTCDATETIME()
FROM dbo.InstagramConversations c
WHERE EXISTS (SELECT 1 FROM dbo.InstagramMessages m WHERE m.ConversationId = c.Id AND m.AttachmentType IS NOT NULL);

SELECT @@ROWCOUNT AS RefreshedConversations;
GO
