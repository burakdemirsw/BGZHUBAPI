-- SQL yapısı: özel sorgu yazarken tablo, kolon ve tablolar arası bağlantılar. Sayfalı.
--   @TableName verilirse: o tablonun kolonları ve bağlantıları (parça parça; her satır en çok ~280 karakter,
--                         çünkü AI Sohbet modele uzun metnin yalnız ilk 300 karakterini verir).
--   Verilmezse           : @Search'e uyan tablolar (tablo adı, Türkçe açıklama ya da kolon adı); boşsa ana tablolar.
-- Parola / anahtar taşıyan tablolar (dbo.ai_fn_blocked_objects) gösterilmez.
-- Sonraki adım: ai_save_custom_query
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

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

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

    -- Ana tablolar (Nebim V3 ve Raf Takip): aramada Türkçe karşılığıyla bulunur
    DECLARE @Known TABLE (Name SYSNAME NOT NULL PRIMARY KEY, SortOrder INT NOT NULL, Description NVARCHAR(300) NOT NULL);
    INSERT INTO @Known (Name, SortOrder, Description)
    VALUES
    (N'cdItem', 1, N'Ürün kartı. ItemTypeCode = 1 ürün, 4 hizmet. Ad: cdItemDesc (LangCode = TR)'),
    (N'cdItemDesc', 2, N'Ürün adları (ItemTypeCode, ItemCode, LangCode)'),
    (N'prItemVariant', 3, N'Varyant: ürün + renk (ColorCode) + beden (ItemDim1Code). Bütün belge satırları buna bağlanır'),
    (N'prItemBarcode', 4, N'Barkodlar, varyant bazında; BarcodeTypeCode ile tip'),
    (N'cdColorDesc', 5, N'Renk adları (ColorCode, LangCode)'),
    (N'cdItemDim1', 6, N'Beden tanımları ve sırası'),
    (N'prItemBasePrice', 7, N'Ürün taban fiyatları'),
    (N'cdWarehouse', 8, N'Depolar. Ad: cdWarehouseDesc'),
    (N'cdOffice', 9, N'Ofisler. Ad: cdOfficeDesc'),
    (N'trStock', 10, N'Depo stok hareketleri. Stok = SUM(In_Qty1 - Out_Qty1). ApplicationID = belgenin satır kimliği (InvoiceLineID / ShipmentLineID / InnerLineID)'),
    (N'AllProductStock', 11, N'Raf stoğu (view): ürün + renk + beden, WarehouseCode, ShelfNo, Quantity'),
    (N'trOrderHeader', 12, N'Sipariş başlığı. ProcessCode R perakende, WS toptan, BP alış. DocumentNumber site, Description pazaryeri sipariş no'),
    (N'trOrderLine', 13, N'Sipariş satırı (OrderHeaderID). Qty1 sipariş, CancelQty1 iptal adedi'),
    (N'AllOrders', 14, N'Sipariş başlık + satır + tutar (view). Loc_NetAmount net tutar'),
    (N'trShipmentHeader', 15, N'İrsaliye başlığı. ShippingNumber, ShippingDate, IsReturn. ToWarehouseCode doluysa irsaliye depolar arası / mağazaya transferdir: WarehouseCode çıkış, ToWarehouseCode hedef depo'),
    (N'trShipmentLine', 16, N'İrsaliye satırı (ShipmentHeaderID). OrderLineID ile siparişe bağlanır'),
    (N'AllShipmentLines', 17, N'İrsaliye başlık + satır (view)'),
    (N'trInvoiceHeader', 18, N'Fatura başlığı. InvoiceNumber, EInvoiceNumber, IsReturn = 1 iade'),
    (N'trInvoiceLine', 19, N'Fatura satırı (InvoiceHeaderID). OrderLineID ile siparişe, ShipmentLineID ile irsaliyeye bağlanır. İadede adet eksidir'),
    (N'AllInvoices', 20, N'Fatura başlık + satır + tutar (view). Loc_NetAmount net tutar'),
    (N'trInnerHeader', 21, N'İç işlem fişi başlığı (sayım, depolar arası transfer). Transfer irsaliyeyle de yapılır (trShipmentHeader, ToWarehouseCode); transfer ararken ikisine de bakılır'),
    (N'trInnerLine', 22, N'İç işlem fişi satırı (InnerHeaderID)'),
    (N'cdCurrAcc', 23, N'Cari kart. CurrAccTypeCode 1 tedarikçi, 3 toptan müşteri, 4 perakende müşteri; kod tek başına tekil değildir'),
    (N'cdCurrAccDesc', 24, N'Cari adları (CurrAccTypeCode, CurrAccCode, LangCode)'),
    (N'prCurrAccCommunication', 25, N'Cari telefon / e-posta. CommunicationTypeCode 3 e-posta, 7 cep telefonu'),
    (N'prCurrAccPostalAddress', 26, N'Cari adresleri (PostalAddressID)');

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
