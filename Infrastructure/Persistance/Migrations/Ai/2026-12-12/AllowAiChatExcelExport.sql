/*
    AI Sohbet talimatı: liste cevabının altında "Excel indir" düğmesi vardır.

    FixAiChatListInstructions.sql "Sohbette Excel çıktısı yoktur" yazıyordu; Excel indirme eklendiği için bu cümle
    düğmeye yönlendirmeyle değişir. Düğme yalnız liste ekrandayken (isShownOnScreen) ve sonuçta excelDownload varken çıkar.
      - API yayınından SONRA çalıştırılır: önce çalışırsa AI olmayan düğmeyi anlatır.
      - Yalnız o cümleyi aynen taşıyan talimat güncellenir; ekrandan değiştirilene dokunulmaz.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

DECLARE @OldText NVARCHAR(1000) = N'Sohbette Excel çıktısı yoktur: Excel''e yönlendirme, dosya vadetme; kullanıcı Excel isterse sohbetten şu an alınamadığını söyle.';
DECLARE @NewText NVARCHAR(1000) = N'Sonuçta excelDownload varsa cevabın altında "Excel indir" düğmesi çıkar ve dosyada listenin tamamı bulunur. Kullanıcı Excel isterse ilgili liste aracını çağır ve bu düğmeye yönlendir; dosyayı kendin hazırladığını ya da gönderdiğini söyleme, bağlantı yazma. excelDownload yoksa o sonucun Excel olarak alınamadığını söyle.';

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content COLLATE Latin1_General_BIN2, @OldText COLLATE Latin1_General_BIN2, @NewText),
    UpdatedDate = SYSUTCDATETIME()
WHERE AppCode = N'AI_CHAT'
  AND Title = N'Liste sonuçlarını özetleme'
  AND CHARINDEX(@OldText COLLATE Latin1_General_BIN2, Content COLLATE Latin1_General_BIN2) > 0;

SELECT @@ROWCOUNT AS UpdatedCount;
GO

SELECT Title, UpdatedDate, Content
FROM dbo.KnowledgeBaseEntries
WHERE AppCode = N'AI_CHAT'
  AND Title = N'Liste sonuçlarını özetleme';
GO
