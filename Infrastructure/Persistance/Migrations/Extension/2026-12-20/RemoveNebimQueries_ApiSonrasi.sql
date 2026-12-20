/*
    Nebim araçlarının tanımı veritabanından prosedür dosyalarının başlığına taşındı (nebim-sql/procedures, --#tool); yeni
    API'nin okumadığı yapılar silinir.

    1) Araç İzinleri: Nebim araçlarının müşteri dilindeki adları. Kayıtları API açılırken koddan yazar; ekrandan ad
       verilmişse dokunulmaz.
    2) AI Sohbet Bilgi Bankası: "Nebim tabloları" (bilgiyi ai_describe_tables verir) ve "Nebim özel sorgularında onay
       istenmez" (aracın açıklamasında yazar) kayıtları.
    3) Menü: Nebim Sorguları (/admin/nebim-queries) ve rol eşleşmeleri.
    4) Tablolar: dbo.NebimQueryParameters, dbo.NebimQueries.
    5) Kolon: dbo.KnowledgeBaseEntries.Condition (koşullu talimat kalktı).

    Yeni API YAYINLANDIKTAN ve bir kez açıldıktan SONRA çalıştırılır: eski API tabloları ve kolonu okur, araç kayıtları
    yoksa script durur. Önce Ai/2026-12-20/CleanUpAiChatKnowledge.sql çalışmış olmalıdır (koşullu talimat kalmışsa durur).

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @Now DATETIME2 = SYSDATETIME();
DECLARE @NebimId UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionFunctionTools WHERE ExtensionId = @NebimId AND CompanyId IS NULL AND ToolName = N'search_product')
    THROW 50000, N'Nebim araçlarının Araç İzinleri kaydı yok: önce yeni API yayınlanıp açılmalı.', 1;

BEGIN TRANSACTION;

-- 1) Araç adları
DECLARE @Names TABLE (ToolName NVARCHAR(100) NOT NULL PRIMARY KEY, DisplayName NVARCHAR(200) NOT NULL);
INSERT INTO @Names (ToolName, DisplayName)
VALUES
(N'get_linked_documents', N'Belgeye bağlı sipariş, irsaliye, fatura ve iadeleri bul'),
(N'get_product_documents', N'Ürünün geçtiği sipariş, irsaliye, fatura ve iadeleri listele'),
(N'search_product', N'Ürün ara (ad, kod ya da barkod)'),
(N'get_product_variants', N'Ürünün renk ve bedenlerini stoklarıyla listele'),
(N'gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode', N'Ürünün barkodlarını listele'),
(N'get_variant_stock', N'Depo ve raf stoğunu yan yana gör'),
(N'get_stock_movements', N'Ürünün stok hareketlerini gör'),
(N'get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode', N'Raf raf stok sorgula'),
(N'stock_by_barcode_and_warehouseCode', N'Barkodla depo stoğu sorgula'),
(N'stock_by_itemcode_and_warehouseCode', N'Ürün koduyla depo stoğu sorgula'),
(N'get_orders_by_startdate_enddate', N'Siparişleri tarihe göre listele'),
(N'get_order_by_itemcode', N'Ürünün geçtiği siparişleri listele'),
(N'get_ordernumber_by_curacccode', N'Müşterinin siparişlerini listele'),
(N'get_order_lines', N'Siparişin ürünlerini gör'),
(N'get_order_flow', N'Siparişin sevk ve fatura durumunu gör'),
(N'get_shipments', N'İrsaliyeleri listele (depolar arası transferler dahil)'),
(N'get_shipment_lines', N'İrsaliyenin ürünlerini gör'),
(N'get_invoices_by_startdate_enddate', N'Faturaları tarihe göre listele'),
(N'get_invoice_by_curracccode', N'Müşterinin fatura numaralarını listele'),
(N'get_invoice_by_customerCode', N'Müşterinin faturalarını tutarlarıyla listele'),
(N'get_invoice_by_itemCode', N'Ürünün geçtiği faturaları listele'),
(N'get_invoicenumber_by_ordernumber', N'Siparişin faturalarını bul'),
(N'get_invoice_detail_by_invoice_number', N'Faturanın bilgilerini ve PDF bağlantısını getir'),
(N'get_invoice_lines', N'Faturanın ürünlerini gör'),
(N'customer_by_customerName', N'Müşteri ara (ad)'),
(N'get_customer_from_communication_address', N'Müşteri ara (telefon ya da e-posta)'),
(N'get_curracccode_by_mail', N'E-postayla müşteri kodu bul'),
(N'get_curracccode_by_IdentityNum', N'T.C. kimlik numarasıyla müşteri kodu bul'),
(N'get_curracccode_by_taxnumber', N'Vergi numarasıyla müşteri kodu bul'),
(N'get_customer_addresses_by_curracccode', N'Müşterinin adreslerini gör'),
(N'get_inner_list_by_innerprocesscode_startdate_enddate', N'Depo iç işlemlerini listele (sayım, transfer, giriş / çıkış)'),
(N'get_inner_process_lines', N'Depo iç işleminin ürünlerini gör'),
(N'warehouse_list', N'Depoları listele'),
(N'list_all_offices', N'Ofisleri listele'),
(N'list_color', N'Renkleri listele'),
(N'list_all_dimentions', N'Bedenleri listele'),
(N'list_all_barcode_types', N'Barkod tiplerini listele'),
(N'list_all_inner_process_description', N'Depo iç işlem tiplerini listele'),
(N'describe_tables', N'Nebim tablolarının yapısına bak (özel sorgu hazırlığı)'),
(N'run_query', N'Hazır araç yetmediğinde özel sorgu çalıştır (yalnız okur)'),
(N'run_custom_query', N'Kayıtlı özel sorguyu çalıştır');

UPDATE t
SET DisplayName = n.DisplayName, UpdatedDate = @Now
FROM dbo.ExtensionFunctionTools AS t
    INNER JOIN @Names AS n ON n.ToolName = t.ToolName
WHERE t.ExtensionId = @NebimId AND t.CompanyId IS NULL AND NULLIF(LTRIM(RTRIM(t.DisplayName)), N'') IS NULL;

-- 2) Bilgi Bankası
DELETE FROM dbo.KnowledgeBaseEntries
WHERE AppCode = N'AI_CHAT' AND CompanyId IS NULL AND ExtensionId = @NebimId
      AND Title IN (N'Nebim tabloları', N'Nebim özel sorgularında onay istenmez');

-- 3) Menü
DECLARE @Menus TABLE (Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY);
INSERT INTO @Menus (Id) SELECT Id FROM dbo.Menus WHERE Url = N'/admin/nebim-queries';
DELETE FROM dbo.RoleMenus WHERE MenuId IN (SELECT Id FROM @Menus);
DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @Menus);

-- 4) Tablolar
DROP TABLE IF EXISTS dbo.NebimQueryParameters;
DROP TABLE IF EXISTS dbo.NebimQueries;

-- 5) Koşul kolonu. Kolon silindikten sonra da derlensin diye denetim ayrı metinde çalışır
IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'Condition') IS NOT NULL
BEGIN
    EXEC sys.sp_executesql N'IF EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries WHERE Condition IS NOT NULL)
        THROW 50000, N''Koşullu talimat kalmış: önce CleanUpAiChatKnowledge.sql çalıştırılmalı.'', 1;';
    ALTER TABLE dbo.KnowledgeBaseEntries DROP COLUMN Condition;
END;

COMMIT TRANSACTION;

SELECT t.ToolName, t.DisplayName, t.ToolType, t.IsActive, t.IsAllowedByDefault
FROM dbo.ExtensionFunctionTools AS t
WHERE t.ExtensionId = @NebimId AND t.CompanyId IS NULL
ORDER BY t.SortOrder;
