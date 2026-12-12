/*
    AI Sohbet: Trendyol sipariş özeti aracı (trendyol_get_order_summary) ve "sayı sorusunda liste gösterme" davranışı.

    trendyol_get_order_summary'yi içeren API yayınlandıktan SONRA çalıştırılır (talimat bu araca yönlendirir).
      - Araç İzinleri'nde aracın müşteri dilindeki adı yazılır; ekrandan ad verilmişse dokunulmaz.
      - "Neler yapabilirim?" listesine özellik eklenir; aynı başlık varsa tekrar eklenmez.
      - Bilgi Bankası'ndaki üç AI Sohbet talimatı yenilenir; yalnız metni ilk yazıldığı hâliyle duruyorsa
        (AddKnowledgeBase.sql), ekrandan değiştirilen talimata dokunulmaz.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME2 = SYSDATETIME();

DECLARE @Extensions TABLE (ExtensionId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY);
INSERT INTO @Extensions (ExtensionId)
SELECT d.Id
FROM dbo.ExtensionDefinitions d
WHERE LTRIM(RTRIM(d.Code)) = N'trendyol'
   OR REPLACE(LTRIM(RTRIM(ISNULL(d.Mention, N''))), N'@', N'') = N'trendyol';

-- 1) Aracın görünen adı (kaydı API açılışında koddan eklenir)
UPDATE t
SET DisplayName = N'Siparişleri say, iptalleri ve durum dağılımını gör',
    UpdatedDate = @now
FROM dbo.ExtensionFunctionTools t
JOIN @Extensions e ON e.ExtensionId = t.ExtensionId
WHERE t.CompanyId IS NULL
  AND t.ToolName = N'trendyol_get_order_summary'
  AND NULLIF(LTRIM(RTRIM(t.DisplayName)), N'') IS NULL;

-- 2) "Neler yapabilirim?" özelliği
INSERT INTO dbo.ExtensionChatFeatures (Id, ExtensionId, Title, ExamplePrompt, IsAction, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), e.ExtensionId, N'Sipariş adedi, iptaller ve durum dağılımı', N'Bugün kaç siparişim var?', 0, 15, 1, @now, @now
FROM @Extensions e
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.ExtensionChatFeatures x
    WHERE x.ExtensionId = e.ExtensionId AND x.Title = N'Sipariş adedi, iptaller ve durum dağılımı');

-- 3) Bilgi Bankası talimatları
DECLARE @Instructions TABLE (Title NVARCHAR(200) NOT NULL, OldContent NVARCHAR(4000) NOT NULL, NewContent NVARCHAR(4000) NOT NULL);
INSERT INTO @Instructions (Title, OldContent, NewContent) VALUES
    (N'Liste sonuçlarını özetleme',
     N'Araç bir liste döndürürse kısa bir özet yaz; listenin tamamı ekranda tablo ve Excel olarak gösterilir. Ham JSON ya da teknik veriyi kullanıcıya gösterme. Tek kayıt döndüyse kısa ve anlaşılır bir metinle anlat. Kayıt bulunamazsa bunu nazikçe söyle.',
     N'Araç bir liste döndürürse kısa bir özet yaz, listeyi cevapta tekrar yazma. Sipariş listesinde ekranda en fazla 10 sipariş görünür: toplam (totalCount) daha fazlaysa toplamı söyle, tarih, durum ya da sipariş numarasıyla daraltmayı öner. Diğer listelerin tamamı ekranda tablo ve Excel olarak gösterilir. Sonuçta isShownOnScreen false ise kayıtlar ekranda yoktur: yalnız sorulan sayıyı ya da özeti yaz, "aşağıda" ya da "tabloda" deme. Ham JSON ya da teknik veriyi kullanıcıya gösterme. Tek kayıt döndüyse kısa ve anlaşılır bir metinle anlat. Kayıt bulunamazsa bunu nazikçe söyle.'),
    (N'Kısaltılmış araç sonuçları',
     N'Araç sonuçları modele verilirken kısaltılabilir. Sonuçta rowCount, previewRowCount ya da omittedRowCount bilgisi varsa yalnız bir önizlemenin gösterildiğini açıkça söyle. previewType array ise tamamı için tabloya ya da Excel''e yönlendir; previewType object, scalar ya da text ise tek sonucu doğrudan özetle, liste / tablo dili kullanma.',
     N'Araç sonuçları modele verilirken kısaltılabilir. Sonuçta isShownOnScreen false ise ya da kullanıcı yalnız sayı sorduysa önizlemeden, tablodan ve Excel''den söz etme; toplamı totalCount''tan söyle. Diğer durumda rowCount, previewRowCount ya da omittedRowCount bilgisi varsa yalnız bir önizlemenin gösterildiğini açıkça söyle. previewType array ise tamamı için tabloya ya da Excel''e yönlendir; previewType object, scalar ya da text ise tek sonucu doğrudan özetle, liste / tablo dili kullanma.'),
    (N'Trendyol sipariş araçları',
     N'Trendyol siparişlerinde araç seçimi: paket numarası verildiyse trendyol_get_order_by_package_number, sipariş numarası verildiyse trendyol_get_order_by_order_number, tarih aralığı verildiyse trendyol_get_orders_by_date, hiçbiri yoksa trendyol_get_orders kullan. Başlangıç tarihi bitiş tarihinden sonraysa aracı çağırmadan bunu kullanıcıya söyle.',
     N'Trendyol siparişlerinde araç seçimi: kaç sipariş, kaç iptal ya da durum dağılımı gibi sayı sorularında trendyol_get_order_summary kullan. Sipariş aranıyor ya da listeleniyorsa: paket numarası verildiyse trendyol_get_order_by_package_number, sipariş numarası verildiyse trendyol_get_order_by_order_number, tarih aralığı verildiyse trendyol_get_orders_by_date, hiçbiri yoksa trendyol_get_orders kullan. Başlangıç tarihi bitiş tarihinden sonraysa aracı çağırmadan bunu kullanıcıya söyle.');

UPDATE k
SET Content = i.NewContent,
    UpdatedDate = SYSUTCDATETIME()
FROM dbo.KnowledgeBaseEntries k
JOIN @Instructions i ON i.Title = k.Title
WHERE k.AppCode = N'AI_CHAT'
  AND k.Content COLLATE Latin1_General_BIN2 = i.OldContent COLLATE Latin1_General_BIN2;

COMMIT TRANSACTION;
GO

SELECT t.ToolName, t.DisplayName, t.ToolType, t.IsActive, t.IsAllowedByDefault
FROM dbo.ExtensionFunctionTools t
WHERE t.CompanyId IS NULL AND t.ToolName = N'trendyol_get_order_summary';

SELECT k.Title, k.UpdatedDate, LEFT(k.Content, 120) AS ContentStart
FROM dbo.KnowledgeBaseEntries k
WHERE k.AppCode = N'AI_CHAT'
  AND k.Title IN (N'Liste sonuçlarını özetleme', N'Kısaltılmış araç sonuçları', N'Trendyol sipariş araçları');
GO
