-- AI'ın hazır aracı olmayan Nebim sorusunda kendi sorgusunu yazması (BgzHub). Önce NebimQueries_kayit.sql çalıştırılır.
--   1) save_custom_query açılır. Araç tanımları API'dedir (NebimCustomQueryToolDefinitions, NebimCustomQueryChatTool);
--      NebimQueries'teki save_custom_query satırı AI'ın sorgu yazmasını, run_custom_query satırı kayıtlı sorguların
--      çalışmasını açar / kapatır.
--   2) Politika: "Değişiklik yapan işlemler"deki onay şartının yalnız bu araçlar için istisnası (genel, yalnız Nebim).
--   3) Talimat: sorguyu yazma, çalıştırma, denetleme ve kullanıcı isteyince kaydetme adımları (genel, yalnız Nebim).
--   4) Bilgi: Nebim tabloları ve sipariş / satış / iade tanımları (genel, yalnız Nebim). Firmanın kendi tanımladığı kodlar
--      (ürün özelliği türleri, ürün sayılmayan kargo kodu) buraya değil firmanın Bilgi Bankası'na yazılır.
-- Sorguyu Nebim'de ai_run_query çalıştırır; önce o basılır. Kullanıcının kaydettirdiği sorgular dbo.NebimCustomQueries'tedir
-- ve AI'a KAYITLI SORGULAR listesi olarak verilir (API: Migrations/Extension/2026-12-12/AddNebimCustomQueries.sql).
-- API 1.0.0.39 ve sonrası içindir (run_query aracı).
-- Tekrar çalıştırılabilir: araç yalnız eski açıklamayı taşırken açılır (sonradan kapatıldıysa kapalı kalır), Bilgi Bankası
-- kaydı aynı başlık varsa eklenmez; var olan kayıtta yalnız bu scriptin eski cümleleri yenisiyle değişir (ekrandan
-- düzeltilen metne dokunulmaz).
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Now DATETIME2 = SYSDATETIME();
DECLARE @NebimId UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');
DECLARE @PolicyType UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'policy' ORDER BY SortOrder);
DECLARE @InstructionType UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'instruction' ORDER BY SortOrder);
DECLARE @KnowledgeType UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'knowledge' ORDER BY SortOrder);

IF @NebimId IS NULL OR @PolicyType IS NULL OR @InstructionType IS NULL OR @KnowledgeType IS NULL
    THROW 50000, N'Nebim eklentisi ya da Bilgi Bankası sistem tipleri bulunamadı.', 1;

BEGIN TRANSACTION;

-- 1) Araç
UPDATE dbo.NebimQueries
SET IsActive = 1,
    ToolDescription = N'Yazdığın tek SELECT sorgusunu Nebim veritabanına kalıcı özel sorgu olarak kaydeder. Bu bir yazma işlemidir ama Nebim verisini değiştirmez, yalnız okuyan yeni bir sorgu ekler; kullanıcı onayı gerekmez. Hazır araçlar soruyu cevaplamıyorsa kullanılır (gruplama, toplam, sıralama, karşılaştırma, dağılım). Önce describe_tables ile kolonlar doğrulanır. Success false dönerse Message düzeltilecek hatadır. Sonra run_custom_query ile çalıştırılır.',
    UpdatedDate = @Now
WHERE CompanyId IS NULL
      AND ToolName = N'save_custom_query'
      AND ToolDescription LIKE N'%kullanıcı kaydı açıkça onayladıysa%';

UPDATE p
SET Description = v.Description, UpdatedDate = @Now
FROM dbo.NebimQueryParameters AS p
    INNER JOIN dbo.NebimQueries AS q ON q.Id = p.NebimQueryId
    INNER JOIN (VALUES
        (N'list_custom_queries', N'Search', N'Boş bırak: bütün kayıtlı sorgular gelir. Doluysa ad ya da açıklamada birebir geçen tek kelime'),
        (N'save_custom_query', N'Name', N'Küçük İngilizce harf, rakam ve _; genel ad ver, örn. saatlik_siparis_adedi'),
        (N'save_custom_query', N'SqlText', N'Tek SELECT (WITH olabilir). ORDER BY, yorum, ; ve tablo ipucu olmaz; her kolona ad verilir. Parametreler @Ad diye yazılır, hepsi metindir, boş gelen NULL olur; tarihi TRY_CONVERT(DATE, @StartDate, 23) ile çevir')
    ) AS v (ToolName, ParameterName, Description) ON v.ToolName = q.ToolName AND v.ParameterName = p.ParameterName
WHERE q.CompanyId IS NULL
      AND p.Description <> v.Description;

UPDATE q
SET ToolDescription = REPLACE(q.ToolDescription, v.OldText, v.NewText), UpdatedDate = @Now
FROM dbo.NebimQueries AS q
    INNER JOIN (VALUES
        (N'list_custom_queries', N'Hazır araçlar yetmiyorsa önce buraya bakılır.', N'Hazır araçlar yetmiyorsa ve aranan sorgu KAYITLI SORGULAR listesinde yoksa buraya bakılır.'),
        (N'run_custom_query', N'Ad ve parametreler list_custom_queries ile öğrenilir.', N'Ad ve parametreler KAYITLI SORGULAR listesinden, orada yoksa list_custom_queries ile öğrenilir.')
    ) AS v (ToolName, OldText, NewText) ON v.ToolName = q.ToolName
WHERE q.CompanyId IS NULL
      AND CHARINDEX(v.OldText, q.ToolDescription) > 0;

-- 2-4) Bilgi Bankası
DECLARE @Entries TABLE (CompanyId UNIQUEIDENTIFIER NULL, TypeId UNIQUEIDENTIFIER NOT NULL, Title NVARCHAR(200) NOT NULL, Content NVARCHAR(4000) NOT NULL, SortOrder INT NOT NULL);

INSERT INTO @Entries (CompanyId, TypeId, Title, Content, SortOrder)
VALUES
(NULL, @PolicyType, N'Nebim özel sorgularında onay istenmez',
 N'run_query, run_custom_query ve save_custom_query araçları Nebim''deki hiçbir kaydı değiştirmez; yalnız okuyan sorguyu çalıştırır ya da saklar. "Değişiklik yapan işlemler" politikasındaki onay şartı bu araçlar için geçerli değildir: sorguyu çalıştırmak için kullanıcıya sorma. Diğer bütün yazma işlemlerinde onay şartı aynen geçerlidir.',
 55),

(NULL, @InstructionType, N'Hazır aracı olmayan Nebim sorusu',
 N'Hazır Nebim araçları tek tek kayıt getirir. Soru gruplama, toplam, sıralama, karşılaştırma, oran ya da dağılım istiyorsa (en çok / en az, saat, gün, ay, ürün, beden, depo, kanal bazında) ve bunu yapan hazır araç yoksa "sorgu bulamadım" deme, listenin ilk kayıtlarından tahmin de yürütme. Cevabı kendin hesaplat:
1. Sana KAYITLI SORGULAR listesi verildiyse oraya bak. İşini gören sorgu varsa yeni tarih ve değerlerle doğrudan run_custom_query ile çalıştır; tabloları yeniden inceleme, sorguyu yeniden yazma.
2. Yoksa hangi tablolardan, neyi sayacağını ve neye göre gruplayacağını belirle. describe_tables ile kolonları doğrula; kolon adı tahmin etme.
3. Tek SELECT yaz ve run_query ile çalıştır; onay isteme, kaydetme. Tarih, ürün, depo gibi değişen değerleri parametre yap. Sıralamayı OrderBy ile ver, en yükseği başa al; sonucu TOP ile kısaltma, gösterilecek kayıt sayısını PageSize ile ver. Kolon adlarını kullanıcının anlayacağı Türkçe kelimelerle yaz (Saat, SiparisAdedi).
4. Hata dönerse mesajdaki sorunu düzeltip yeniden dene; dört denemede olmazsa dur.
5. Sonucu denetle: satır sayısı beklediğin gibi mi, toplam bilinen toplamla tutuyor mu, tablo birleştirmesi satırları çoğaltmış mı? Yanlışsa sorguyu düzeltip yeniden çalıştır.
6. Cevapta sonucu, tarih aralığını ve neyin sayıldığını kısaca yaz (ör. "iptaller hariç, Nebim''deki sipariş saatine göre"). SQL, tablo, araç ve sorgu adı yazma.

Kurallar:
- Sorguyu kendiliğinden kaydetme. Kullanıcı "bunu kaydet" derse save_custom_query ile kaydet. Ad ve açıklama genel olsun (ör. saatlik_siparis_adedi: "Tarih aralığında saate göre satış siparişi adedi"), dönem yazma (aylik_, bu ay).
- Aynı bilgileri gösteren kayıtlı sorgu varsa kaydetmeden önce sor: "Benzeri var, onu mu güncelleyeyim, yeni mi kaydedeyim?" Kullanıcı istemeden kayıtlı sorgunun üzerine yazma.
- Sipariş, irsaliye ve fatura tablolarını her zaman tarih aralığıyla oku. Kullanıcı tarih vermediyse içinde bulunulan ayı al ve bunu cevapta söyle.
- Kayıtlı sorguları kullanıcı sorarsa adlarını ve ne işe yaradıklarını metin olarak yaz.
- Bu yolla da hesaplanamıyorsa hangi bilginin eksik olduğunu açıkça söyle.',
 85),

(NULL, @KnowledgeType, N'Nebim tabloları',
 N'Özel sorgu yazarken kullanılacak tablolar. Kolonları kullanmadan önce describe_tables ile doğrula.
Ürün anahtarı bütün satır ve stok tablolarında aynıdır: ItemTypeCode (ürün = 1), ItemCode, ColorCode, ItemDim1Code (beden).
- Sipariş: trOrderHeader (OrderNumber, OrderDate, OrderTime, ProcessCode, CurrAccTypeCode, CurrAccCode, WarehouseCode, OfficeCode; DocumentNumber site sipariş no, Description pazaryeri sipariş no) → trOrderLine (OrderHeaderID; OrderLineID, Qty1, CancelQty1, IsClosed).
- Siparişin geldiği site / pazaryeri: tpOrdersViaInternetInfo (OrderHeaderID, SalesURL). Bir siparişte birden çok satır olabilir; MIN(SalesURL) al.
- İrsaliye: trShipmentHeader (ShippingNumber, ShippingDate, IsReturn) → trShipmentLine (ShipmentHeaderID, OrderLineID, Qty1).
- Fatura: trInvoiceHeader (InvoiceNumber, InvoiceDate, InvoiceTime, ProcessCode, IsReturn) → trInvoiceLine (InvoiceHeaderID, InvoiceLineID, OrderLineID, Qty1).
- Tutar: AllOrders ve AllInvoices görünümleri satır başına Loc_NetAmount verir (OrderLineID / InvoiceLineID). trOrderLineCurrency ve trInvoiceLineCurrency''de aynı satır her para birimi için ayrı durur; CurrencyCode süzülmezse tutar katlanır.
- Depo stoğu: trStock, SUM(In_Qty1 - Out_Qty1); tarihle süzülmez. Raf takibi varsa raf stoğu: AllProductStock (WarehouseCode, ShelfNo, Quantity).
- Adlar (LangCode = ''TR''): cdItemDesc.ItemDescription, cdColorDesc.ColorDescription, cdWarehouseDesc.WarehouseDescription, cdCurrAccDesc.CurrAccDescription (CurrAccTypeCode + CurrAccCode ile bağla, yalnız kodla bağlanırsa satır çoğalır).
- Ürün özellikleri: prItemAttribute (AttributeTypeCode özellik türüdür), adları cdItemAttributeDesc. Tür kodlarının anlamı firmaya göre değişir; ayrıca yazmıyorsa tahmin etme, describe_tables ile tür adlarının tablosunu bulup oku.
ProcessCode: R perakende satış, WS toptan satış, BP alış, EP gider.
Başlık ile satırı birleştirip belge sayarken COUNT(DISTINCT OrderHeaderID) kullan; COUNT(*) satır sayar.',
 200),

(NULL, @KnowledgeType, N'Sipariş, satış ve iade tanımları',
 N'Rakamlar bu tanımlarla hesaplanır; kullanıcı farklı bir hesap isterse onunki geçerlidir.
- Sipariş sayısı: satış siparişleri (ProcessCode R ve WS), OrderDate tarihine göre, tamamı iptal edilenler hariç. Siparişte Qty1 > CancelQty1 olan en az bir satır varsa sayılır.
- Sipariş ürün adedi: SUM(Qty1 - CancelQty1).
- Satış (ciro): kesilen satış faturaları (ProcessCode R ve WS), InvoiceDate tarihine göre, KDV dahil Loc_NetAmount, iadeler düşülmüş. "Satış" denince sipariş değil fatura anlaşılır.
- İade: IsReturn = 1 olan satış faturaları. İade satırında adet eksi durur; işaret hatası olmasın diye satış toplarken CASE WHEN IsReturn = 1 THEN -ABS(deger) ELSE deger END, yalnız iadeyi sayarken ABS(deger) kullan.
- Sipariş saati: OrderTime, siparişin Nebim''deki saatidir; site ya da pazaryerindeki saatten farklı olabilir. Saat bazlı cevapta bunu belirt.
- Tarih aralığındaki siparişleri listeleyen hazır araç alış siparişlerini ve iptalleri de sayar; buradaki sipariş sayısı ondan küçük çıkabilir.',
 210);

INSERT INTO dbo.KnowledgeBaseEntries (Id, AppCode, CompanyId, TypeId, ExtensionId, Title, Content, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), N'AI_CHAT', n.CompanyId, n.TypeId, @NebimId, n.Title, n.Content, n.SortOrder, 1, @Now, @Now
FROM @Entries AS n
WHERE NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries AS e
                  WHERE e.AppCode = N'AI_CHAT' AND e.ExtensionId = @NebimId AND e.Title = n.Title
                        AND (e.CompanyId = n.CompanyId OR (e.CompanyId IS NULL AND n.CompanyId IS NULL)));

-- Önceki sürümlerin metniyle eklenmiş kayıtlar: yalnız aşağıdaki eski cümleler yenisiyle değişir
DECLARE @Changes TABLE (Id INT IDENTITY(1, 1) PRIMARY KEY, Title NVARCHAR(200) NOT NULL, OldText NVARCHAR(MAX) NOT NULL, NewText NVARCHAR(MAX) NOT NULL);
INSERT INTO @Changes (Title, OldText, NewText)
VALUES
(N'Hazır aracı olmayan Nebim sorusu',
 N'1. list_custom_queries aracını Search boş çağır. İşini gören kayıtlı sorgu varsa yeni tarih ve değerlerle run_custom_query ile çalıştır.',
 N'1. Sana KAYITLI SORGULAR listesi verildiyse oraya bak. İşini gören sorgu varsa yeni tarih ve değerlerle doğrudan run_custom_query ile çalıştır; tabloları yeniden inceleme, sorguyu yeniden yazma.'),
(N'Hazır aracı olmayan Nebim sorusu',
 N'1. Sana KAYITLI SORGULAR listesi verildiyse oraya bak, verilmediyse list_custom_queries aracını Search boş çağır. İşini gören sorgu varsa yeni tarih ve değerlerle doğrudan run_custom_query ile çalıştır; tabloları yeniden inceleme, sorguyu yeniden yazma.',
 N'1. Sana KAYITLI SORGULAR listesi verildiyse oraya bak. İşini gören sorgu varsa yeni tarih ve değerlerle doğrudan run_custom_query ile çalıştır; tabloları yeniden inceleme, sorguyu yeniden yazma.'),
(N'Hazır aracı olmayan Nebim sorusu',
 N'3. save_custom_query ile tek SELECT kaydet, onay isteme. Tarih, ürün, depo gibi değişen değerleri parametre yap; ad ve açıklama genel olsun ki sonraki sorularda da kullanılsın (ör. saatlik_siparis_adedi: "Tarih aralığında saate göre satış siparişi adedi"). Sıralamayı OrderBy ile ver, en yükseği başa al. Kolon adlarını kullanıcının anlayacağı Türkçe kelimelerle yaz (Saat, SiparisAdedi).',
 N'3. Tek SELECT yaz ve run_query ile çalıştır; onay isteme, kaydetme. Tarih, ürün, depo gibi değişen değerleri parametre yap. Sıralamayı OrderBy ile ver, en yükseği başa al; sonucu TOP ile kısaltma, gösterilecek kayıt sayısını PageSize ile ver. Kolon adlarını kullanıcının anlayacağı Türkçe kelimelerle yaz (Saat, SiparisAdedi).'),
(N'Hazır aracı olmayan Nebim sorusu',
 N'3. save_custom_query ile tek SELECT kaydet, onay isteme. Tarih, ürün, depo gibi değişen değerleri parametre yap; ad ve açıklama genel olsun ki sonraki sorularda da kullanılsın (ör. saatlik_siparis_adedi: "Tarih aralığında saate göre satış siparişi adedi"). Ada ve açıklamaya dönem yazma (aylik_, bu ay), sonucu TOP ile kısaltma: dönem parametreyle, gösterilecek kayıt sayısı PageSize ile verilir. Sıralamayı OrderBy ile ver, en yükseği başa al. Kolon adlarını kullanıcının anlayacağı Türkçe kelimelerle yaz (Saat, SiparisAdedi).',
 N'3. Tek SELECT yaz ve run_query ile çalıştır; onay isteme, kaydetme. Tarih, ürün, depo gibi değişen değerleri parametre yap. Sıralamayı OrderBy ile ver, en yükseği başa al; sonucu TOP ile kısaltma, gösterilecek kayıt sayısını PageSize ile ver. Kolon adlarını kullanıcının anlayacağı Türkçe kelimelerle yaz (Saat, SiparisAdedi).'),
(N'Hazır aracı olmayan Nebim sorusu',
 N'4. Success false dönerse Message''daki hatayı düzeltip aynı adla Replace true göndererek yeniden dene; dört denemede olmazsa dur.',
 N'4. Hata dönerse mesajdaki sorunu düzeltip yeniden dene; dört denemede olmazsa dur.'),
(N'Hazır aracı olmayan Nebim sorusu',
 N'5. run_custom_query ile çalıştır. Sonucu denetle: satır sayısı beklediğin gibi mi, toplam bilinen toplamla tutuyor mu, tablo birleştirmesi satırları çoğaltmış mı? Yanlışsa sorguyu düzeltip yeniden çalıştır.',
 N'5. Sonucu denetle: satır sayısı beklediğin gibi mi, toplam bilinen toplamla tutuyor mu, tablo birleştirmesi satırları çoğaltmış mı? Yanlışsa sorguyu düzeltip yeniden çalıştır.'),
(N'Hazır aracı olmayan Nebim sorusu',
 N'- Başka bir kayıtlı sorgunun üzerine yazma; yalnız bu soruda kendi yazdığını Replace ile düzelt.',
 N'- Sorguyu kendiliğinden kaydetme. Kullanıcı "bunu kaydet" derse save_custom_query ile kaydet. Ad ve açıklama genel olsun (ör. saatlik_siparis_adedi: "Tarih aralığında saate göre satış siparişi adedi"), dönem yazma (aylik_, bu ay).
- Aynı bilgileri gösteren kayıtlı sorgu varsa kaydetmeden önce sor: "Benzeri var, onu mu güncelleyeyim, yeni mi kaydedeyim?" Kullanıcı istemeden kayıtlı sorgunun üzerine yazma.'),
(N'Nebim özel sorgularında onay istenmez',
 N'save_custom_query aracı Nebim''deki hiçbir kaydı değiştirmez; yalnız okuyan bir sorgu kaydeder. "Değişiklik yapan işlemler" politikasındaki onay şartı bu araç için geçerli değildir: kullanıcıya sormadan çalıştır. Diğer bütün yazma işlemlerinde onay şartı aynen geçerlidir.',
 N'run_query, run_custom_query ve save_custom_query araçları Nebim''deki hiçbir kaydı değiştirmez; yalnız okuyan sorguyu çalıştırır ya da saklar. "Değişiklik yapan işlemler" politikasındaki onay şartı bu araçlar için geçerli değildir: sorguyu çalıştırmak için kullanıcıya sorma. Diğer bütün yazma işlemlerinde onay şartı aynen geçerlidir.');

DECLARE @ChangeId INT = 1;
WHILE @ChangeId <= (SELECT MAX(Id) FROM @Changes)
BEGIN
    UPDATE e
    SET Content = REPLACE(e.Content, c.OldText, c.NewText), UpdatedDate = @Now
    FROM dbo.KnowledgeBaseEntries AS e
        INNER JOIN @Changes AS c ON c.Id = @ChangeId AND c.Title = e.Title
    WHERE e.AppCode = N'AI_CHAT'
          AND e.ExtensionId = @NebimId
          AND e.CompanyId IS NULL
          AND CHARINDEX(c.OldText, e.Content) > 0;

    SET @ChangeId += 1;
END;

COMMIT TRANSACTION;

SELECT q.ToolName, q.IsActive, q.UpdatedDate, q.ToolDescription
FROM dbo.NebimQueries AS q
WHERE q.CompanyId IS NULL AND q.ToolName = N'save_custom_query';

SELECT t.Usage, e.Title, Genel = CASE WHEN e.CompanyId IS NULL THEN 1 ELSE 0 END, e.IsActive, e.SortOrder, Uzunluk = LEN(e.Content)
FROM dbo.KnowledgeBaseEntries AS e
    INNER JOIN dbo.KnowledgeBaseTypes AS t ON t.Id = e.TypeId
WHERE e.AppCode = N'AI_CHAT' AND e.ExtensionId = @NebimId
ORDER BY t.Usage, e.SortOrder;
GO
