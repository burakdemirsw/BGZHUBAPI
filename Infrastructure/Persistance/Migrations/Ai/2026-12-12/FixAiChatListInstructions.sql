/*
    AI Sohbet talimatları: cevapta olmayan Excel çıktısı ve araç önizlemesi anlatılmaz.

    Sohbette Excel çıktısı kapalıdır ve ekranda en fazla ilk 10 kayıt görünür; eski talimat "tamamı tablo ve Excel olarak
    gösterilir" dediği için AI müşteriyi olmayan dosyaya yönlendiriyordu.
      - AddTrendyolOrderSummaryTool.sql'den sonra çalıştırılır.
      - Yalnız metni o scriptin yazdığı hâliyle duran talimat yenilenir; ekrandan değiştirilene dokunulmaz.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

DECLARE @Instructions TABLE (Title NVARCHAR(200) NOT NULL, OldContent NVARCHAR(4000) NOT NULL, NewContent NVARCHAR(4000) NOT NULL);
INSERT INTO @Instructions (Title, OldContent, NewContent) VALUES
    (N'Liste sonuçlarını özetleme',
     N'Araç bir liste döndürürse kısa bir özet yaz, listeyi cevapta tekrar yazma. Sipariş listesinde ekranda en fazla 10 sipariş görünür: toplam (totalCount) daha fazlaysa toplamı söyle, tarih, durum ya da sipariş numarasıyla daraltmayı öner. Diğer listelerin tamamı ekranda tablo ve Excel olarak gösterilir. Sonuçta isShownOnScreen false ise kayıtlar ekranda yoktur: yalnız sorulan sayıyı ya da özeti yaz, "aşağıda" ya da "tabloda" deme. Ham JSON ya da teknik veriyi kullanıcıya gösterme. Tek kayıt döndüyse kısa ve anlaşılır bir metinle anlat. Kayıt bulunamazsa bunu nazikçe söyle.',
     N'Araç bir liste döndürürse kısa bir özet yaz, listeyi cevapta tekrar yazma. Ekranda en fazla ilk 10 kayıt görünür (siparişler kart, diğer listeler tablo olarak): toplam (totalCount ya da rowCount) daha fazlaysa toplamı söyle, tarih, durum ya da numarayla daraltmayı öner. Sohbette Excel çıktısı yoktur: Excel''e yönlendirme, dosya vadetme; kullanıcı Excel isterse sohbetten şu an alınamadığını söyle. Sonuçta isShownOnScreen false ise kayıtlar ekranda yoktur: yalnız sorulan sayıyı ya da özeti yaz, "aşağıda" ya da "tabloda" deme. Ham JSON ya da teknik veriyi kullanıcıya gösterme. Tek kayıt döndüyse kısa ve anlaşılır bir metinle anlat. Kayıt bulunamazsa bunu nazikçe söyle.'),
    (N'Kısaltılmış araç sonuçları',
     N'Araç sonuçları modele verilirken kısaltılabilir. Sonuçta isShownOnScreen false ise ya da kullanıcı yalnız sayı sorduysa önizlemeden, tablodan ve Excel''den söz etme; toplamı totalCount''tan söyle. Diğer durumda rowCount, previewRowCount ya da omittedRowCount bilgisi varsa yalnız bir önizlemenin gösterildiğini açıkça söyle. previewType array ise tamamı için tabloya ya da Excel''e yönlendir; previewType object, scalar ya da text ise tek sonucu doğrudan özetle, liste / tablo dili kullanma.',
     N'Araç sonuçları modele verilirken kısaltılabilir (previewRowCount, omittedRowCount, isPreviewTruncated). Bu kısaltma yalnız sana gelen metindedir: kullanıcıya önizlemeden ya da kaç kaydın sana geldiğinden söz etme, sayıyı totalCount''tan, yoksa rowCount''tan söyle. Görmediğin kayıtlar hakkında tahmin yürütme. previewType object, scalar ya da text ise tek sonucu doğrudan özetle, liste / tablo dili kullanma.');

UPDATE k
SET Content = i.NewContent,
    UpdatedDate = SYSUTCDATETIME()
FROM dbo.KnowledgeBaseEntries k
JOIN @Instructions i ON i.Title = k.Title
WHERE k.AppCode = N'AI_CHAT'
  AND k.Content COLLATE Latin1_General_BIN2 = i.OldContent COLLATE Latin1_General_BIN2;
GO

SELECT k.Title, k.UpdatedDate, LEFT(k.Content, 120) AS ContentStart
FROM dbo.KnowledgeBaseEntries k
WHERE k.AppCode = N'AI_CHAT'
  AND k.Title IN (N'Liste sonuçlarını özetleme', N'Kısaltılmış araç sonuçları');
GO
