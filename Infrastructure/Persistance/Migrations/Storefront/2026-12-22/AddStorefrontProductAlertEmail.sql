/*
    Web Sitesi AI Asistanı — "Gelince haber ver" ve "Fiyatı düşünce haber ver" e-postayla da gider (Ayarlar → Özellikler).

      dbo.StorefrontWidgets       ProductAlertChannel: sms (yalnız SMS, varsayılan; bugünkü davranış) / email (yalnız e-posta, SMS
                                  terminali gerekmez) / both (ziyaretçi kartta seçer).
      dbo.StorefrontStockAlerts   Email: haberin gideceği adres. Phone artık boş olabilir; kayıtta ikisinden biri doludur
      dbo.StorefrontPriceAlerts   (CK_..._Contact). "Aynı kişi aynı ürünü bir kez bekler" indeksi adresi de kapsar.

    Var olan kayıtlar değişmez (hepsi telefonludur). Eski API yeni kolonları okumaz, telefonlu kayıt yazmayı sürdürür. İdempotenttir.
    API açılırken de çalışır (gömülü: StorefrontProductAlertEmail.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar
    olmadan asistan ayarlarını ve haber isteklerini okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur);
    yeni kolona başvuran komutlar EXEC ile çalışır (aynı toplu işte eklenen kolon derlenirken henüz yoktur).
    Önkoşul: AddStorefrontStockAlerts.sql, AddStorefrontPriceAlerts.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'ProductAlertChannel') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD ProductAlertChannel NVARCHAR(10) NOT NULL
        CONSTRAINT DF_StorefrontWidgets_ProductAlertChannel DEFAULT N'sms';

-- Gelince haber ver
IF COL_LENGTH(N'dbo.StorefrontStockAlerts', N'Email') IS NULL
    ALTER TABLE dbo.StorefrontStockAlerts ADD Email NVARCHAR(150) NULL;

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.StorefrontStockAlerts') AND name = N'UX_StorefrontStockAlerts_Waiting')
    AND NOT EXISTS (
        SELECT 1
        FROM sys.indexes i
        JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
        JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
        WHERE i.object_id = OBJECT_ID(N'dbo.StorefrontStockAlerts') AND i.name = N'UX_StorefrontStockAlerts_Waiting' AND c.name = N'Email')
    DROP INDEX UX_StorefrontStockAlerts_Waiting ON dbo.StorefrontStockAlerts;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.StorefrontStockAlerts') AND name = N'Phone' AND is_nullable = 0)
    ALTER TABLE dbo.StorefrontStockAlerts ALTER COLUMN Phone NVARCHAR(10) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.StorefrontStockAlerts') AND name = N'UX_StorefrontStockAlerts_Waiting')
    EXEC (N'CREATE UNIQUE INDEX UX_StorefrontStockAlerts_Waiting
        ON dbo.StorefrontStockAlerts (CompanyExtensionId, ExternalProductId, ExternalVariantId, Phone, Email) WHERE StatusCode = 1');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontStockAlerts') AND name = N'CK_StorefrontStockAlerts_Contact')
    EXEC (N'ALTER TABLE dbo.StorefrontStockAlerts ADD CONSTRAINT CK_StorefrontStockAlerts_Contact CHECK (Phone IS NOT NULL OR Email IS NOT NULL)');

-- Fiyatı düşünce haber ver
IF COL_LENGTH(N'dbo.StorefrontPriceAlerts', N'Email') IS NULL
    ALTER TABLE dbo.StorefrontPriceAlerts ADD Email NVARCHAR(150) NULL;

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.StorefrontPriceAlerts') AND name = N'UX_StorefrontPriceAlerts_Waiting')
    AND NOT EXISTS (
        SELECT 1
        FROM sys.indexes i
        JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
        JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
        WHERE i.object_id = OBJECT_ID(N'dbo.StorefrontPriceAlerts') AND i.name = N'UX_StorefrontPriceAlerts_Waiting' AND c.name = N'Email')
    DROP INDEX UX_StorefrontPriceAlerts_Waiting ON dbo.StorefrontPriceAlerts;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.StorefrontPriceAlerts') AND name = N'Phone' AND is_nullable = 0)
    ALTER TABLE dbo.StorefrontPriceAlerts ALTER COLUMN Phone NVARCHAR(10) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.StorefrontPriceAlerts') AND name = N'UX_StorefrontPriceAlerts_Waiting')
    EXEC (N'CREATE UNIQUE INDEX UX_StorefrontPriceAlerts_Waiting
        ON dbo.StorefrontPriceAlerts (CompanyExtensionId, ExternalProductId, Phone, Email) WHERE StatusCode = 1');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.StorefrontPriceAlerts') AND name = N'CK_StorefrontPriceAlerts_Contact')
    EXEC (N'ALTER TABLE dbo.StorefrontPriceAlerts ADD CONSTRAINT CK_StorefrontPriceAlerts_Contact CHECK (Phone IS NOT NULL OR Email IS NOT NULL)');
