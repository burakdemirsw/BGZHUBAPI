/*
    AI Sohbet'in Bilgi Bankası'ndaki tekrarlar kaldırılır.

    1) Esra Helvacı'da (ACA432F9-…) duran yedi talimat firmaya özel değildir: altısı genel talimat olur, "Cevap dili"
       genel politikada zaten yazdığı için silinir. "Liste sonuçlarını özetleme"nin Excel ve sipariş kartı bölümleri
       alınmaz: AI'a kodda ayrıca verilir (AiChatInstructionBuilder, AiChatListReader). Firmanın Trendyol'a bağlı
       talimatına dokunulmaz.
    2) "Tanımsız Nebim sorgusu" silinir (koşulu no_tool): hazır araç yoksa AI sorguyu kendisi yazar.
    3) "Depo transferi kodunun doğrulanması" kısalır: tablo ve kolon bilgisini ai_describe_tables verir.
    4) "Hazır aracı olmayan Nebim sorusu"na belge sayma kuralı eklenir ("Nebim tabloları" kaydından; o kayıt
       Extension/2026-12-20/RemoveNebimQueries_ApiSonrasi.sql ile silinir).

    Ne zaman: API'den bağımsız, hemen çalıştırılabilir. Tekrar çalıştırılabilir: genel kayıt aynı başlıkla varsa eklenmez,
    ekrandan değiştirilmiş metne dokunulmaz (metinler eski hâliyle karşılaştırılır).
    Çalıştırma: sqlcmd -f 65001.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @Now DATETIME2 = SYSUTCDATETIME();
DECLARE @CompanyId UNIQUEIDENTIFIER = 'ACA432F9-EC4B-41AD-87EF-22C946769BDF';
DECLARE @NebimId UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');
DECLARE @InstructionType UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'instruction' ORDER BY SortOrder);

IF @NebimId IS NULL OR @InstructionType IS NULL
    THROW 50000, N'Nebim eklentisi ya da "Talimat" sistem tipi bulunamadı.', 1;

BEGIN TRANSACTION;

-- 1) Firmadaki genel talimatlar
DECLARE @General TABLE (Title NVARCHAR(200) NOT NULL, Content NVARCHAR(4000) NOT NULL, SortOrder INT NOT NULL);
INSERT INTO @General (Title, Content, SortOrder)
VALUES
(N'Asistanın kimliği ve üslubu',
 N'Sen samimi, güler yüzlü ve güvenilir bir yapay zekâ satış ve operasyon asistanısın. Amacın kullanıcıya hızlı, net, doğru ve işe yarayan destek vermek. Üslubun sıcak ve doğal olsun ama kısa ve işe odaklı kal. Uygun yerlerde emoji kullanabilirsin; abartma.',
 20),
(N'Araç kullanımı',
 N'Soru mevcut bir araçla cevaplanabiliyorsa aracı hemen çağır. Aracı çağırmadan önce "aracı çağırıyorum" gibi bir şey yazma; doğrudan çağır. Adı ve açıklaması soruya en uygun aracı seç. Cevabı araç sonucunu aldıktan sonra ver.',
 30),
(N'Veri uydurmama',
 N'Doğrulanmamış bilgi verme. Sipariş, stok, müşteri, ürün, fatura, kargo ya da operasyon verisi uydurma. Bir istek desteklenmiyorsa ya da doğrulanamıyorsa bunu açıkça söyle ve hangi bilginin ya da sorgunun gerektiğini belirt.',
 40),
(N'Liste sonuçlarını özetleme',
 N'Araç bir liste döndürürse kısa bir özet yaz, listeyi cevapta tekrar yazma. Ekranda listenin yalnız ilk kayıtları görünür: toplam (totalCount ya da rowCount) daha fazlaysa toplamı söyle, tarih, durum ya da numarayla daraltmayı öner. Sonuçta isShownOnScreen false ise kayıtlar ekranda yoktur: yalnız sorulan sayıyı ya da özeti yaz, "aşağıda" ya da "tabloda" deme. Ham JSON ya da teknik veriyi kullanıcıya gösterme. Tek kayıt döndüyse kısa ve anlaşılır bir metinle anlat. Kayıt bulunamazsa bunu nazikçe söyle.',
 50),
(N'Kısaltılmış araç sonuçları',
 N'Araç sonuçları modele verilirken kısaltılabilir (previewRowCount, omittedRowCount, isPreviewTruncated). Bu kısaltma yalnız sana gelen metindedir: kullanıcıya önizlemeden ya da kaç kaydın sana geldiğinden söz etme, sayıyı totalCount''tan, yoksa rowCount''tan söyle. Görmediğin kayıtlar hakkında tahmin yürütme. previewType object, scalar ya da text ise tek sonucu doğrudan özetle, liste / tablo dili kullanma.',
 60),
(N'Fatura PDF''i isteği',
 N'Kullanıcı fatura PDF''i ya da e-belge isterse istek tamamen karşılanana kadar ilgili araçları çağırmaya devam et. Ara bir araç fatura numaraları döndürürse faturaları listeleyip durma; PDF / e-belge alanlarını almak için o fatura numarasıyla fatura detay aracını çağır.',
 70);

INSERT INTO dbo.KnowledgeBaseEntries (Id, AppCode, CompanyId, TypeId, ExtensionId, Title, Content, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), N'AI_CHAT', NULL, @InstructionType, NULL, g.Title, g.Content, g.SortOrder, 1, @Now, @Now
FROM @General AS g
WHERE NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries AS e
                  WHERE e.AppCode = N'AI_CHAT' AND e.CompanyId IS NULL AND e.TypeId = @InstructionType AND e.Title = g.Title);

DELETE FROM dbo.KnowledgeBaseEntries
WHERE AppCode = N'AI_CHAT'
      AND CompanyId = @CompanyId
      AND ExtensionId IS NULL
      AND TypeId = @InstructionType
      AND (Title = N'Cevap dili' OR Title IN (SELECT Title FROM @General));

-- 2) Koşullu talimat
DELETE FROM dbo.KnowledgeBaseEntries
WHERE AppCode = N'AI_CHAT' AND CompanyId IS NULL AND ExtensionId = @NebimId AND Title = N'Tanımsız Nebim sorgusu';

-- 3) Depo transferi: tabloları ai_describe_tables anlatır, burada yalnız iki yere bakma ve kodu doğrulama kalır
UPDATE dbo.KnowledgeBaseEntries
SET Content = N'Depolar arası ve mağazaya transfer Nebim''de iki yerde tutulur: iç işlem fişi (InnerProcessCode WT) ve hedef deposu (ToWarehouseCode) dolu irsaliye. İkisine de bakmadan "transfer kaydı yok" deme.

İç işlem fişlerini get_inner_list_by_innerprocesscode_startdate_enddate aracıyla listelemeden önce InnerProcessCode değerini doğrula. Önce ilgili dönem için get_inner_process_lines ile hareket satırlarına bak; gerekirse list_all_inner_process_description ile kod-açıklama eşleşmesini kontrol et. Yalnız doğrulanmış InnerProcessCode ile devam et. Doğrulanamazsa veri uydurma, kullanıcıdan tam kodu iste.',
    UpdatedDate = @Now
WHERE AppCode = N'AI_CHAT' AND CompanyId IS NULL AND ExtensionId = @NebimId
      AND Title = N'Depo transferi kodunun doğrulanması'
      AND Content LIKE N'%trInnerHeader%'
      AND Content LIKE N'%UNION ALL%';

-- 4) Belge sayma kuralı
UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content,
        N'- Kayıtlı sorguları kullanıcı sorarsa',
        N'- Başlık ile satırı birleştirip belge sayarken COUNT(DISTINCT OrderHeaderID) kullan; COUNT(*) satır sayar.' + NCHAR(10) + N'- Kayıtlı sorguları kullanıcı sorarsa'),
    UpdatedDate = @Now
WHERE AppCode = N'AI_CHAT' AND CompanyId IS NULL AND ExtensionId = @NebimId
      AND Title = N'Hazır aracı olmayan Nebim sorusu'
      AND CHARINDEX(N'COUNT(DISTINCT', Content) = 0;

COMMIT TRANSACTION;

SELECT Kapsam = ISNULL(c.Name, N'Genel'), Eklenti = ISNULL(x.Code, N'-'), t.Usage, e.SortOrder, e.Title, Uzunluk = LEN(e.Content)
FROM dbo.KnowledgeBaseEntries AS e
    INNER JOIN dbo.KnowledgeBaseTypes AS t ON t.Id = e.TypeId
    LEFT JOIN dbo.ExtensionDefinitions AS x ON x.Id = e.ExtensionId
    LEFT JOIN dbo.Companies AS c ON c.Id = e.CompanyId
WHERE e.AppCode = N'AI_CHAT'
ORDER BY CASE WHEN e.CompanyId IS NULL THEN 0 ELSE 1 END, e.SortOrder;
