-- SQL yapısı: özel sorgu yazarken tablo, kolon ve tablolar arası bağlantılar. Sayfalı.
--   @TableName verilirse: o tablonun kolonları ve bağlantıları (parça parça; her satır en çok ~280 karakter,
--                         çünkü AI Sohbet modele uzun metnin yalnız ilk 300 karakterini verir).
--   Verilmezse           : @Search'e uyan tablolar (tablo adı, Türkçe açıklama ya da kolon adı); boşsa ana tablolar.
-- Ana tablolar: Nebim'de en çok okunan 50 tablo (Void sys.dm_db_index_usage_stats ve ESRA_HELVACI sorgu istatistiği,
-- 2026-12-20) ve 5 view. Nebim'in kendi ayar / kilit tabloları ve iki firmada da boş olanlar alınmadı. Müşterinin
-- veritabanında olmayan tablo listede görünmez. Liste sayfa boyu verilmezse tek sayfada gelir.
-- Parola / anahtar taşıyan tablolar (dbo.ai_fn_blocked_objects) gösterilmez.
-- Sonraki adım: ai_run_query
--#tool describe_tables
--#description Nebim tablolarının kolonları ve birbirine bağlantıları. Özel sorgu yazmadan önce kolon adlarını doğrulamak içindir; iş verisi döndürmez.
--#param TableName: Tablo adı, örn. trOrderLine. Boşsa tablo aranır
--#param Search: TableName boşken: tablo ya da kolon adında aranacak metin
--#returns TableName, Section, Content, Description
CREATE OR ALTER PROCEDURE [dbo].[ai_describe_tables]
    @TableName NVARCHAR(128) = NULL,
    @Search NVARCHAR(255) = NULL,
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Nebim Integrator boş parametreyi '' gönderir; boş filtre uygulanmaz
    SELECT @TableName = NULLIF(REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(@TableName)), N'[', N''), N']', N''), N'dbo.', N''), N''),
           @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');

    -- Ana tablo listesi (55 kayıt) sayfa boyu verilmezse tek sayfada gelir; varsayılan 50'de son kayıtlar ikinci sayfaya kalıyordu
    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows
    FROM dbo.ai_fn_paging(@Page, CASE WHEN @TableName IS NULL AND @Search IS NULL AND NULLIF(LTRIM(RTRIM(@PageSize)), N'') IS NULL THEN N'100' ELSE @PageSize END);

    IF @TableName IS NOT NULL
    BEGIN
        DECLARE @ObjectId INT;
        SELECT @ObjectId = o.object_id
        FROM sys.objects AS o
        WHERE o.schema_id = SCHEMA_ID(N'dbo')
              AND o.name = @TableName
              AND o.type IN ( 'U', 'V', 'IF', 'TF' )
              AND o.object_id NOT IN (SELECT b.object_id FROM dbo.ai_fn_blocked_objects() AS b);

        WITH Items
        AS (SELECT SectionOrder = 1,
                   Section = N'Kolonlar',
                   ItemOrder = c.column_id,
                   Item = c.name + N' ' + ty.name
                          + CASE
                                WHEN ty.name LIKE N'%char' OR ty.name LIKE N'%binary'
                                    THEN N'(' + CASE WHEN c.max_length = -1 THEN N'max' WHEN ty.name LIKE N'n%' THEN CONVERT(NVARCHAR(10), c.max_length / 2) ELSE CONVERT(NVARCHAR(10), c.max_length) END + N')'
                                ELSE N''
                            END
                          + CASE WHEN pk.column_id IS NOT NULL THEN N' PK' ELSE N'' END
            FROM sys.columns AS c
                INNER JOIN sys.types AS ty
                    ON ty.user_type_id = c.system_type_id
                LEFT JOIN
                (
                    SELECT ic.object_id, ic.column_id
                    FROM sys.indexes AS i
                        INNER JOIN sys.index_columns AS ic
                            ON ic.object_id = i.object_id
                               AND ic.index_id = i.index_id
                    WHERE i.is_primary_key = 1
                ) AS pk
                    ON pk.object_id = c.object_id
                       AND pk.column_id = c.column_id
            WHERE c.object_id = @ObjectId
            UNION ALL
            SELECT 2,
                   N'Bağlantılar',
                   ROW_NUMBER() OVER (ORDER BY f.referenced_table, f.parent_columns),
                   f.parent_columns + N' -> ' + f.referenced_table + N'(' + f.referenced_columns + N')'
            FROM
            (
                SELECT referenced_table = OBJECT_NAME(fk.referenced_object_id),
                       parent_columns = STRING_AGG(CAST(pc.name AS NVARCHAR(MAX)), N',') WITHIN GROUP (ORDER BY fkc.constraint_column_id),
                       referenced_columns = STRING_AGG(CAST(rc.name AS NVARCHAR(MAX)), N',') WITHIN GROUP (ORDER BY fkc.constraint_column_id)
                FROM sys.foreign_keys AS fk
                    INNER JOIN sys.foreign_key_columns AS fkc
                        ON fkc.constraint_object_id = fk.object_id
                    INNER JOIN sys.columns AS pc
                        ON pc.object_id = fkc.parent_object_id
                           AND pc.column_id = fkc.parent_column_id
                    INNER JOIN sys.columns AS rc
                        ON rc.object_id = fkc.referenced_object_id
                           AND rc.column_id = fkc.referenced_column_id
                WHERE fk.parent_object_id = @ObjectId
                GROUP BY fk.object_id, fk.referenced_object_id
            ) AS f),
             Running
        AS (SELECT i.*,
                   Chunk = (SUM(LEN(i.Item) + 2) OVER (PARTITION BY i.SectionOrder ORDER BY i.ItemOrder ROWS UNBOUNDED PRECEDING) - 1) / 200
            FROM Items AS i),
             Result
        AS (SELECT r.SectionOrder,
                   r.Section,
                   r.Chunk,
                   Content = STRING_AGG(CAST(r.Item AS NVARCHAR(MAX)), N', ') WITHIN GROUP (ORDER BY r.ItemOrder)
            FROM Running AS r
            GROUP BY r.SectionOrder, r.Section, r.Chunk)
        SELECT TableName = OBJECT_NAME(@ObjectId),
               r.Section,
               r.Content,
               TotalCount = COUNT(*) OVER (),
               TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
        FROM Result AS r
        ORDER BY r.SectionOrder,
                 r.Chunk
        OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
        RETURN;
    END;

    -- Ana tablolar (Nebim V3 ve Raf Takip): aramada Türkçe karşılığıyla bulunur. Açıklamadaki kolonlar ve kodlar Void'in
    -- canlı veritabanında doğrulandı (2026-12-20). Açıklama 280 karakteri geçmez: AI uzun metnin yalnız ilk 300 karakterini görür.
    DECLARE @Known TABLE (Name SYSNAME NOT NULL PRIMARY KEY, SortOrder INT NOT NULL, Description NVARCHAR(300) NOT NULL);
    INSERT INTO @Known (Name, SortOrder, Description)
    VALUES
    -- Ürün ve fiyat
    (N'cdItem', 1, N'Ürün kartı. ItemTypeCode 1 ürün, 2 malzeme, 4 masraf (kargo gibi), 5 servis. UseInternet sitede satılan, IsBlocked kapalı ürün. Adı cdItemDesc tablosunda (LangCode = TR)'),
    (N'cdItemDesc', 2, N'Ürün adları: ItemTypeCode + ItemCode + LangCode (TR) ile ItemDescription'),
    (N'prItemVariant', 3, N'Varyant: ürün + renk (ColorCode) + beden (ItemDim1Code). Bütün belge satırları ve stok bu anahtarla bağlanır. IsBlocked kapalı varyant'),
    (N'prItemBarcode', 4, N'Barkodlar, varyant bazında (ItemCode, ColorCode, ItemDim1Code). BarcodeTypeCode barkod tipi (adları cdBarcodeTypeDesc). Bir varyantın birden çok barkodu olabilir'),
    (N'prProductLotBarcode', 5, N'Lot (asorti) barkodu: ürün + renk + LotCode; bedeni yoktur. Lotun beden adetleri prLotQty tablosunda (LotCode, ItemDim1Code, Qty). Lot kullanmayan firmada boştur'),
    (N'cdColorDesc', 6, N'Renk adları: ColorCode + LangCode (TR) ile ColorDescription'),
    (N'cdItemDim1', 7, N'Beden tanımları. SortOrder beden sırasıdır (XS, S, M...); bedene göre sıralarken bunu kullan'),
    (N'prItemAttribute', 8, N'Ürün özellikleri: ItemCode + AttributeTypeCode (özellik türü) ile AttributeCode. Türlerin anlamı firmaya göre değişir: tür adı cdItemAttributeTypeDesc, değer adı cdItemAttributeDesc'),
    (N'cdItemAttributeTypeDesc', 9, N'Ürün özellik türlerinin adları (ItemTypeCode, AttributeTypeCode, LangCode ile AttributeTypeDescription), ör. sezon, ürün grubu. Tür kodunu tahmin etme, buradan oku'),
    (N'cdItemAttributeDesc', 10, N'Ürün özellik değerlerinin adları (ItemTypeCode, AttributeTypeCode, AttributeCode, LangCode ile AttributeDescription)'),
    (N'prItemBasePrice', 11, N'Ürün taban fiyatları: BasePriceCode 1 maliyet, 2 alış, 3 toptan satış, 4 ilk satış, 7 perakende satış (adları bsBasePriceDesc); PriceDate, CurrencyCode, Price'),
    (N'trPriceListHeader', 12, N'Fiyat listesi başlığı: PriceListNumber, PriceListDate, PriceGroupCode, ValidDate (geçerlilik başlangıcı), IsConfirmed onaylı liste'),
    (N'trPriceListLine', 13, N'Fiyat listesi satırı (PriceListHeaderID): varyant, Price, ValidDate; IsDisabled iptal edilmiş fiyat'),
    -- Sipariş
    (N'trOrderHeader', 14, N'Sipariş başlığı: OrderNumber, OrderDate, OrderTime, ProcessCode (R perakende, WS toptan, BP alış), cari, WarehouseCode. DocumentNumber site, Description pazaryeri sipariş no. IsCancelOrder = 1 tamamen iptal'),
    (N'trOrderLine', 15, N'Sipariş satırı (OrderHeaderID, OrderLineID): varyant, Qty1 sipariş, CancelQty1 iptal adedi, OrderCancelReasonCode, IsClosed, DeliveryDate, Price'),
    (N'trOrderLineCurrency', 16, N'Sipariş satırı tutarları (OrderLineID): NetAmount, AmountVI, Vat. Aynı satır her para birimi için ayrı durur; CurrencyCode ile tek para birimine süz, yoksa tutar katlanır'),
    (N'AllOrders', 17, N'Sipariş başlık + satır + tutar (view), satır başına tek kayıt. Loc_NetAmount yerel para net tutar'),
    (N'tpOrdersViaInternetInfo', 18, N'Siparişin geldiği site / pazaryeri (OrderHeaderID): SalesURL, PaymentTypeDescription, PaymentAgent (ödeme aracısı), PaymentDate. Siparişin birden çok satırı olabilir; siteyi MIN(SalesURL) ile al'),
    (N'tpOrderPostalAddress', 19, N'Siparişe yazılan teslimat adı ve adresi (OrderHeaderID): FirstLastName, Address, CityCode, DistrictCode, IdentityNum, TaxNumber'),
    (N'stOrder', 20, N'Bekleyen sipariş: henüz sevk / fatura edilmemiş açık sipariş satırları ve kalan adet (OrderLineID, Qty1). Kapanan satır burada durmaz'),
    (N'tpOrderCancelDetailHeader', 21, N'Siparişin iade faturası: OrderHeaderID ile iade faturasının InvoiceHeaderID değeri (IsReturn = 1). İade faturasını siparişe bağlamanın yolu'),
    (N'trOrderPaymentPlan', 22, N'Siparişin ödeme planı (OrderHeaderID): DueDate, Amount, PaidAmount ödenen, CanceledAmount, IsClosed'),
    -- İrsaliye
    (N'trShipmentHeader', 23, N'İrsaliye başlığı: ShippingNumber, ShippingDate, ProcessCode, IsReturn. ToWarehouseCode doluysa depolar arası / mağazaya transferdir: WarehouseCode çıkış, ToWarehouseCode hedef depo'),
    (N'trShipmentLine', 24, N'İrsaliye satırı (ShipmentHeaderID, ShipmentLineID): varyant, Qty1; OrderLineID ile siparişe bağlanır. IsInvoiced kullanılmaz: fatura bağı trInvoiceLine.ShipmentLineID'),
    (N'AllShipmentLines', 25, N'İrsaliye başlık + satır (view)'),
    -- Fatura
    (N'trInvoiceHeader', 26, N'Fatura başlığı: InvoiceNumber, EInvoiceNumber, InvoiceDate, InvoiceTime, ProcessCode, cari, WarehouseCode. IsReturn = 1 iade. DeliveryCompanyCode kargo firması'),
    (N'trInvoiceLine', 27, N'Fatura satırı (InvoiceHeaderID, InvoiceLineID): varyant, Qty1, ReturnReasonCode, SalespersonCode. OrderLineID ile siparişe, ShipmentLineID ile irsaliyeye bağlanır. İadede adet ve tutar eksidir'),
    (N'trInvoiceLineCurrency', 28, N'Fatura satırı tutarları (InvoiceLineID): NetAmount, AmountVI, TaxBase, Vat. Aynı satır her para birimi için ayrı durur; CurrencyCode ile süz, yoksa tutar katlanır'),
    (N'AllInvoices', 29, N'Fatura başlık + satır + tutar (view), satır başına tek kayıt. Loc_NetAmount yerel para net tutar'),
    (N'tpSalesViaInternetInfo', 30, N'Faturanın geldiği site / pazaryeri (InvoiceHeaderID): SalesURL, PaymentTypeDescription, PaymentAgent, PaymentDate'),
    (N'cdReturnReasonDesc', 31, N'İade nedeni adları: ReturnReasonCode + LangCode (TR) ile ReturnReasonDescription (trInvoiceLine.ReturnReasonCode)'),
    -- Tahsilat ve cari hareket
    (N'trPaymentHeader', 32, N'Fatura tahsilatı başlığı: ApplicationCode = Invoi iken ApplicationID faturanın InvoiceHeaderID değeridir; DocumentDate, cari'),
    (N'trPaymentLine', 33, N'Tahsilat satırı (PaymentHeaderID): PaymentTypeCode 1 nakit, 2 kredi kartı, 3 hediye kartı, 4 havale / EFT (adları bsPaymentTypeDesc). Tutar trPaymentLineCurrency tablosunda'),
    (N'trPaymentLineCurrency', 34, N'Tahsilat tutarı (PaymentLineID): Payment. Her para birimi için ayrı satır; CurrencyCode ile süz'),
    (N'bsPaymentTypeDesc', 35, N'Ödeme tipi adları: PaymentTypeCode + LangCode (TR) ile PaymentTypeDescription'),
    (N'trCurrAccBook', 36, N'Cari hesap hareketleri (ekstre): cari, DocumentDate, DueDate, DocumentNumber; ApplicationCode hareketin kaynağı (Debit fatura / iade, CCPay kredi kartı, Cash kasa, Bank banka). Tutar trCurrAccBookCurrency'),
    (N'trCurrAccBookCurrency', 37, N'Cari hareket tutarı (CurrAccBookID): Debit borç, Credit alacak. Her para birimi için ayrı satır; CurrencyCode ile süz. Bakiye = SUM(Debit - Credit)'),
    -- Stok ve depo
    (N'trStock', 38, N'Depo stok hareketleri. Stok = SUM(In_Qty1 - Out_Qty1); tarihle süzülmez. ApplicationCode (Invoi, Shipm, Inner) + ApplicationID belgenin satır kimliği (InvoiceLineID / ShipmentLineID / InnerLineID)'),
    (N'AllProductStock', 39, N'Raf stoğu (view, Raf Takip): ürün + renk + beden, WarehouseCode, ShelfNo, Quantity. Depo stoğundan (trStock) farklı olabilir'),
    (N'trInnerHeader', 40, N'İç işlem fişi başlığı (sayım, depolar arası transfer): InnerNumber, InnerProcessCode, OperationDate, WarehouseCode, ToWarehouseCode. Transfer irsaliyeyle de yapılır (trShipmentHeader); ikisine de bak'),
    (N'trInnerLine', 41, N'İç işlem fişi satırı (InnerHeaderID, InnerLineID): varyant, Qty1'),
    (N'AllInnerLines', 42, N'İç işlem fişi başlık + satır (view)'),
    (N'cdWarehouse', 43, N'Depolar: WarehouseCode, OfficeCode, WarehouseTypeCode, IsBlocked. Adı cdWarehouseDesc tablosunda'),
    (N'cdWarehouseDesc', 44, N'Depo adları: WarehouseCode + LangCode (TR) ile WarehouseDescription'),
    (N'cdOfficeDesc', 45, N'Ofis / mağaza adları: OfficeCode + LangCode (TR) ile OfficeDescription'),
    -- Cari
    (N'cdCurrAcc', 46, N'Cari kart. Anahtar CurrAccTypeCode + CurrAccCode, kod tek başına tekil değildir. Tip 1 tedarikçi, 3 toptan müşteri, 4 perakende müşteri, 5 mağaza. FirstLastName, IdentityNum, TaxNumber, IsVIP'),
    (N'cdCurrAccDesc', 47, N'Cari adları: CurrAccTypeCode + CurrAccCode + LangCode ile CurrAccDescription. Tiple birlikte bağla, yalnız kodla bağlanırsa satır çoğalır'),
    (N'prCurrAccCommunication', 48, N'Cari telefon / e-posta: CommAddress. CommunicationTypeCode 1 telefon, 3 e-posta, 7 cep telefonu. CanSendAdvert ileti izni'),
    (N'prCurrAccPostalAddress', 49, N'Cari adresleri (PostalAddressID): AddressTypeCode, Address, CityCode, DistrictCode, CountryCode. İl ve ilçe adları cdCityDesc, cdDistrictDesc'),
    (N'prCurrAccDefault', 50, N'Carinin varsayılanları: PostalAddressID, ShippingAddressID, BillingAddressID, PersonalMobileID (prCurrAccPostalAddress / prCurrAccCommunication kimlikleri)'),
    (N'cdCityDesc', 51, N'İl adları: CityCode + LangCode (TR) ile CityDescription'),
    (N'cdDistrictDesc', 52, N'İlçe adları: DistrictCode + LangCode (TR) ile DistrictDescription'),
    -- Tanımlar
    (N'bsProcessDesc', 53, N'Belge süreci adları: ProcessCode + LangCode (TR) ile ProcessDescription (R perakende satış, WS toptan satış, BP alış, EP gider)'),
    (N'bsInnerProcessDesc', 54, N'İç işlem tipi adları: InnerProcessCode + LangCode (TR) ile InnerProcessDescription (WT transfer, CI / CO sayım)'),
    (N'cdDeliveryCompanyDesc', 55, N'Kargo firması adları: DeliveryCompanyCode + LangCode (TR) ile DeliveryCompanyDescription (fatura ve sipariş başlığındaki DeliveryCompanyCode)');

    WITH Result
    AS (SELECT o.name,
               ObjectType = CASE o.type WHEN 'U' THEN N'Tablo' WHEN 'V' THEN N'View' ELSE N'Fonksiyon' END,
               k.Description,
               RowsCount = (SELECT SUM(p.rows) FROM sys.partitions AS p WHERE p.object_id = o.object_id AND p.index_id IN ( 0, 1 )),
               SortOrder = ISNULL(k.SortOrder, 1000)
        FROM sys.objects AS o
            LEFT JOIN @Known AS k
                ON k.Name = o.name
        WHERE o.schema_id = SCHEMA_ID(N'dbo')
              AND o.is_ms_shipped = 0
              AND o.type IN ( 'U', 'V', 'IF', 'TF' )
              AND o.name NOT LIKE N'ai[_]%'
              AND o.object_id NOT IN (SELECT b.object_id FROM dbo.ai_fn_blocked_objects() AS b)
              AND (
                      (@Search IS NULL AND k.Name IS NOT NULL)
                      OR CHARINDEX(@Search, o.name) > 0
                      OR CHARINDEX(@Search COLLATE Latin1_General_CI_AI, k.Description COLLATE Latin1_General_CI_AI) > 0
                      OR EXISTS (SELECT 1 FROM sys.columns AS c WHERE c.object_id = o.object_id AND c.name = @Search)
                  ))
    SELECT TableName = r.name,
           r.ObjectType,
           r.Description,
           r.RowsCount,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.SortOrder,
             r.RowsCount DESC,
             r.name
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
