/*
    Ürün kodları ve sepet: lisansların ve AI kredisinin ürün kodu olur; bir ödemede birden çok lisans ve AI kredisi birlikte
    alınabilir, ödemenin satırlarında ürünün kodu ve adı saklanır.

      dbo.Plans.Code                                Lisansın ürün kodu (ör. LIS-SMS), tekil. Kolon eklenirken var olan lisanslara
                                                    uygulamasına göre kod verilir; sonra Lisanslar ekranından değiştirilir.
      dbo.AiCreditSettings.ProductCode              AI kredisinin ürün kodu (AI-KREDI; Lisanslar > Kredi Ayarları).
      dbo.SubscriptionPaymentItems.PlanId           Artık boş olabilir: AI kredisi satırında lisans yoktur.
      dbo.SubscriptionPaymentItems.ProductCode, ProductName, ListCurrency, NetAmount
                                                    Ödeme anındaki ürün kodu, adı, liste para birimi ve KDV hariç TL tutarı.

    İdempotenttir; kodlar yalnız kolon eklenirken yazılır (sonradan değiştirilen kod ezilmez). API açılırken de çalışır (gömülü:
    ProductCodes.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan lisansları okuyamaz. GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur). API'nin eski sürümü bu kolonlarla çalışmaya devam eder.
    Önkoşul: 2026-12-13/AddAppLicences.sql.
*/
IF COL_LENGTH(N'dbo.Plans', N'Code') IS NULL
BEGIN
    ALTER TABLE dbo.Plans ADD Code NVARCHAR(40) NULL;

    -- Kolon bu toplu işte eklendiği için EXEC ile. Aynı kodu alacak lisanslardan ilki kodu, diğerleri -2, -3 ekini alır.
    EXEC (N'
        WITH PlanContent AS
        (
            SELECT p.Id, p.IsTrial, p.IsActive, p.SortOrder, COUNT(a.Id) AS AppCount, MIN(a.AppCode) AS AppCode
            FROM dbo.Plans p
            LEFT JOIN dbo.PlanApps a ON a.PlanId = p.Id
            GROUP BY p.Id, p.IsTrial, p.IsActive, p.SortOrder
        ),
        BaseCodes AS
        (
            SELECT c.Id, c.IsActive, c.SortOrder,
                CASE
                    WHEN c.IsTrial = 1 THEN N''LIS-DENEME''
                    WHEN c.AppCount <> 1 THEN CASE WHEN c.IsActive = 1 THEN N''LIS-HEPSI'' ELSE N''LIS-ESKI'' END
                    WHEN c.AppCode = N''ORDER_SMS'' THEN N''LIS-SMS''
                    WHEN c.AppCode = N''ORDER_TRACKING'' THEN N''LIS-SIPARIS-TAKIP''
                    WHEN c.AppCode = N''SMART_ALERTS'' THEN N''LIS-AKILLI-UYARI''
                    WHEN c.AppCode = N''MARKETPLACE_QUESTIONS'' THEN N''LIS-SORU-CEVAP''
                    WHEN c.AppCode = N''STOREFRONT_ASSISTANT'' THEN N''LIS-AI-ASISTAN''
                    WHEN c.AppCode = N''AI_CHAT'' THEN N''LIS-AI-SOHBET''
                    ELSE N''LIS-'' + LEFT(REPLACE(c.AppCode, N''_'', N''-''), 30)
                END AS BaseCode
            FROM PlanContent c
        ),
        Numbered AS
        (
            SELECT b.Id, b.BaseCode, ROW_NUMBER() OVER (PARTITION BY b.BaseCode ORDER BY b.IsActive DESC, b.SortOrder, b.Id) AS RowNo
            FROM BaseCodes b
        )
        UPDATE p
        SET p.Code = n.BaseCode + CASE WHEN n.RowNo = 1 THEN N'''' ELSE N''-'' + CAST(n.RowNo AS NVARCHAR(10)) END
        FROM dbo.Plans p
        JOIN Numbered n ON n.Id = p.Id;');
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Plans') AND name = N'UQ_Plans_Code')
    EXEC (N'CREATE UNIQUE INDEX UQ_Plans_Code ON dbo.Plans (Code) WHERE Code IS NOT NULL;');

IF COL_LENGTH(N'dbo.AiCreditSettings', N'ProductCode') IS NULL
    ALTER TABLE dbo.AiCreditSettings ADD ProductCode NVARCHAR(40) NOT NULL
        CONSTRAINT DF_AiCreditSettings_ProductCode DEFAULT (N'AI-KREDI');

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.SubscriptionPaymentItems'), N'PlanId', 'AllowsNull') = 0
    ALTER TABLE dbo.SubscriptionPaymentItems ALTER COLUMN PlanId UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.SubscriptionPaymentItems', N'ProductCode') IS NULL
    ALTER TABLE dbo.SubscriptionPaymentItems ADD ProductCode NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.SubscriptionPaymentItems', N'ProductName') IS NULL
    ALTER TABLE dbo.SubscriptionPaymentItems ADD ProductName NVARCHAR(200) NULL;

IF COL_LENGTH(N'dbo.SubscriptionPaymentItems', N'ListCurrency') IS NULL
    ALTER TABLE dbo.SubscriptionPaymentItems ADD ListCurrency NVARCHAR(10) NULL;

IF COL_LENGTH(N'dbo.SubscriptionPaymentItems', N'NetAmount') IS NULL
    ALTER TABLE dbo.SubscriptionPaymentItems ADD NetAmount DECIMAL(18, 2) NULL;
