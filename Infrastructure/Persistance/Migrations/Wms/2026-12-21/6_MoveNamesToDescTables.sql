/*
    WMS tanımlarının adı Desc tablosuna, dillere göre (LangCode) taşınır. Kullanıcı kuralı (2026-12-21): her tanımın adı Nebim'deki gibi
    XxxDesc tablosunda durur, LangCode dbo.WmsDataLanguage'a (Nebim cdDataLanguage) bağlıdır; ana tabloda tek dilli ad kolonu olmaz.

      Ana tablo                  Ad tablosu (yeni)           Nebim
      dbo.WmsOffices             dbo.WmsOfficeDesc           cdOfficeDesc
      dbo.WmsWarehouses          dbo.WmsWarehouseDesc        cdWarehouseDesc
      dbo.WmsItemTypes           dbo.WmsItemTypeDesc         bsItemTypeDesc
      dbo.WmsItemBarcodeTypes    dbo.WmsItemBarcodeTypeDesc  cdBarcodeTypeDesc
      dbo.WmsCommunicationTypes  dbo.WmsCommunicationTypeDesc cdCommunicationTypeDesc
      dbo.WmsPaymentTypes        dbo.WmsPaymentTypeDesc      bsPaymentTypeDesc
      dbo.WmsCreditCardPaymentTypes dbo.WmsCreditCardPaymentTypeDesc bsCreditCardPaymentTypeDesc
      dbo.WmsCashTransTypes      dbo.WmsCashTransTypeDesc    bsCashTransTypeDesc
      dbo.WmsBankTransTypes      dbo.WmsBankTransTypeDesc    bsBankTransTypeDesc
      dbo.WmsDebitTypes          dbo.WmsDebitTypeDesc        bsDebitTypeDesc

    Bu script (1. adım, yeni API yayınlanmadan ÖNCE):
      - Ad tablolarını açar (UNIQUE kod + dil, ana kayda ON DELETE CASCADE, LangCode -> DataLanguage).
      - Ana tablodaki adı TR kaydı olarak kopyalar (TR kaydı olanı değiştirmez).
      - Ana tablodaki ad kolonunu boş bırakılabilir yapar: yeni API o kolonu yazmaz, eski API okumaya / yazmaya devam eder.
    Eski kolonlar yeni API canlıya çıktıktan sonra 7_DropInlineNameColumns.sql ile silinir (o script arada eski API'nin açtığı
    kayıtların adını da kopyalar).

    Firma veritabanlarında ve şablonda çalışır (Wms öneki basılırken atılır):
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>
    Yalnız ekler, idempotenttir; ikinci çalıştırma değişiklik yapmaz. Tablolar CreateWmsDatabase.sql'deki tanımla aynıdır; dbo.Users /
    dbo.Companies'e yabancı anahtar kurulmaz (API CLAUDE.md 5.8).
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.WmsDataLanguage', N'U') IS NULL OR OBJECT_ID(N'dbo.WmsWarehouses', N'U') IS NULL
BEGIN
    RAISERROR(N'İptal edildi: bu script firma veritabanına ve şablona basılır (Update-CompanyDatabases.ps1).', 16, 1);
    SET NOEXEC ON;
END
GO

/* ── WmsOffices ─────────────────────────────────────────────── */
-- Ofis adı dillere göre (Nebim cdOfficeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsOfficeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOfficeDesc
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOfficeDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        OfficeCode         NVARCHAR(30)     NOT NULL,
        LangCode           NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        OfficeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId      UNIQUEIDENTIFIER NOT NULL,
        CreatedDate        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId  UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate        DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOfficeDesc UNIQUE (CompanyId, OfficeCode, LangCode),
        CONSTRAINT FK_WmsOfficeDesc_Offices FOREIGN KEY (CompanyId, OfficeCode) REFERENCES dbo.WmsOffices (CompanyId, OfficeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsOfficeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsOffices', N'OfficeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsOfficeDesc (CompanyId, OfficeCode, LangCode, OfficeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CompanyId, m.OfficeCode, N''TR'', LTRIM(RTRIM(m.OfficeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsOffices m WHERE NULLIF(LTRIM(RTRIM(m.OfficeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsOfficeDesc d WHERE d.CompanyId = m.CompanyId AND d.OfficeCode = m.OfficeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsOffices'), N'OfficeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsOffices ALTER COLUMN OfficeDescription NVARCHAR(200) NULL;
GO

/* ── WmsWarehouses ─────────────────────────────────────────────── */
-- Depo adı dillere göre (Nebim cdWarehouseDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsWarehouseDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsWarehouseDesc
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsWarehouseDesc PRIMARY KEY DEFAULT NEWID(),
        CompanyId             UNIQUEIDENTIFIER NOT NULL,
        WarehouseCode         NVARCHAR(30)     NOT NULL,
        LangCode              NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        WarehouseDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId         UNIQUEIDENTIFIER NOT NULL,
        CreatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId     UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsWarehouseDesc UNIQUE (CompanyId, WarehouseCode, LangCode),
        CONSTRAINT FK_WmsWarehouseDesc_Warehouses FOREIGN KEY (CompanyId, WarehouseCode) REFERENCES dbo.WmsWarehouses (CompanyId, WarehouseCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsWarehouseDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsWarehouses', N'WarehouseDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsWarehouseDesc (CompanyId, WarehouseCode, LangCode, WarehouseDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CompanyId, m.WarehouseCode, N''TR'', LTRIM(RTRIM(m.WarehouseDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsWarehouses m WHERE NULLIF(LTRIM(RTRIM(m.WarehouseDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsWarehouseDesc d WHERE d.CompanyId = m.CompanyId AND d.WarehouseCode = m.WarehouseCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsWarehouses'), N'WarehouseDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsWarehouses ALTER COLUMN WarehouseDescription NVARCHAR(200) NULL;
GO

/* ── WmsItemTypes ─────────────────────────────────────────────── */
-- Ürün tipi adı dillere göre (Nebim bsItemTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsItemTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemTypeDesc
    (
        Id                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemTypeDesc PRIMARY KEY DEFAULT NEWID(),
        ItemTypeCode         TINYINT          NOT NULL,
        LangCode             NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        ItemTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId        UNIQUEIDENTIFIER NOT NULL,
        CreatedDate          DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId    UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate          DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemTypeDesc UNIQUE (ItemTypeCode, LangCode),
        CONSTRAINT FK_WmsItemTypeDesc_ItemTypes FOREIGN KEY (ItemTypeCode) REFERENCES dbo.WmsItemTypes (ItemTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsItemTypes', N'ItemTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsItemTypeDesc (ItemTypeCode, LangCode, ItemTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.ItemTypeCode, N''TR'', LTRIM(RTRIM(m.ItemTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsItemTypes m WHERE NULLIF(LTRIM(RTRIM(m.ItemTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsItemTypeDesc d WHERE d.ItemTypeCode = m.ItemTypeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsItemTypes'), N'ItemTypeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsItemTypes ALTER COLUMN ItemTypeDescription NVARCHAR(200) NULL;
GO

/* ── WmsItemBarcodeTypes ─────────────────────────────────────────────── */
-- Barkod tipi adı dillere göre (Nebim cdBarcodeTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsItemBarcodeTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsItemBarcodeTypeDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsItemBarcodeTypeDesc PRIMARY KEY DEFAULT NEWID(),
        BarcodeTypeCode         NVARCHAR(20)     NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BarcodeTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsItemBarcodeTypeDesc UNIQUE (BarcodeTypeCode, LangCode),
        CONSTRAINT FK_WmsItemBarcodeTypeDesc_ItemBarcodeTypes FOREIGN KEY (BarcodeTypeCode) REFERENCES dbo.WmsItemBarcodeTypes (BarcodeTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsItemBarcodeTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsItemBarcodeTypes', N'BarcodeTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsItemBarcodeTypeDesc (BarcodeTypeCode, LangCode, BarcodeTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.BarcodeTypeCode, N''TR'', LTRIM(RTRIM(m.BarcodeTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsItemBarcodeTypes m WHERE NULLIF(LTRIM(RTRIM(m.BarcodeTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsItemBarcodeTypeDesc d WHERE d.BarcodeTypeCode = m.BarcodeTypeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsItemBarcodeTypes'), N'BarcodeTypeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsItemBarcodeTypes ALTER COLUMN BarcodeTypeDescription NVARCHAR(200) NULL;
GO

/* ── WmsCommunicationTypes ─────────────────────────────────────────────── */
-- İletişim tipi adı dillere göre (Nebim cdCommunicationTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsCommunicationTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCommunicationTypeDesc
    (
        Id                            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCommunicationTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CommunicationTypeCode         TINYINT          NOT NULL,
        LangCode                      NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CommunicationTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId                 UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                   DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId             UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                   DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCommunicationTypeDesc UNIQUE (CommunicationTypeCode, LangCode),
        CONSTRAINT FK_WmsCommunicationTypeDesc_CommunicationTypes FOREIGN KEY (CommunicationTypeCode) REFERENCES dbo.WmsCommunicationTypes (CommunicationTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCommunicationTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsCommunicationTypes', N'CommunicationTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsCommunicationTypeDesc (CommunicationTypeCode, LangCode, CommunicationTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CommunicationTypeCode, N''TR'', LTRIM(RTRIM(m.CommunicationTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsCommunicationTypes m WHERE NULLIF(LTRIM(RTRIM(m.CommunicationTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsCommunicationTypeDesc d WHERE d.CommunicationTypeCode = m.CommunicationTypeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsCommunicationTypes'), N'CommunicationTypeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsCommunicationTypes ALTER COLUMN CommunicationTypeDescription NVARCHAR(200) NULL;
GO

/* ── WmsPaymentTypes ─────────────────────────────────────────────── */
-- Ödeme tipi adı dillere göre (Nebim bsPaymentTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsPaymentTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsPaymentTypeDesc
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsPaymentTypeDesc PRIMARY KEY DEFAULT NEWID(),
        PaymentTypeCode         TINYINT          NOT NULL,
        LangCode                NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        PaymentTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsPaymentTypeDesc UNIQUE (PaymentTypeCode, LangCode),
        CONSTRAINT FK_WmsPaymentTypeDesc_PaymentTypes FOREIGN KEY (PaymentTypeCode) REFERENCES dbo.WmsPaymentTypes (PaymentTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsPaymentTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsPaymentTypes', N'PaymentTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsPaymentTypeDesc (PaymentTypeCode, LangCode, PaymentTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.PaymentTypeCode, N''TR'', LTRIM(RTRIM(m.PaymentTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsPaymentTypes m WHERE NULLIF(LTRIM(RTRIM(m.PaymentTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsPaymentTypeDesc d WHERE d.PaymentTypeCode = m.PaymentTypeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsPaymentTypes'), N'PaymentTypeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsPaymentTypes ALTER COLUMN PaymentTypeDescription NVARCHAR(200) NULL;
GO

/* ── WmsCreditCardPaymentTypes ─────────────────────────────────────────────── */
-- Kredi kartı işlem tipi adı dillere göre (Nebim bsCreditCardPaymentTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsCreditCardPaymentTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCreditCardPaymentTypeDesc
    (
        Id                                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCreditCardPaymentTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CreditCardPaymentTypeCode         TINYINT          NOT NULL,
        LangCode                          NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CreditCardPaymentTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId                     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId                 UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCreditCardPaymentTypeDesc UNIQUE (CreditCardPaymentTypeCode, LangCode),
        CONSTRAINT FK_WmsCreditCardPaymentTypeDesc_CreditCardPaymentTypes FOREIGN KEY (CreditCardPaymentTypeCode) REFERENCES dbo.WmsCreditCardPaymentTypes (CreditCardPaymentTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCreditCardPaymentTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsCreditCardPaymentTypes', N'CreditCardPaymentTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsCreditCardPaymentTypeDesc (CreditCardPaymentTypeCode, LangCode, CreditCardPaymentTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CreditCardPaymentTypeCode, N''TR'', LTRIM(RTRIM(m.CreditCardPaymentTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsCreditCardPaymentTypes m WHERE NULLIF(LTRIM(RTRIM(m.CreditCardPaymentTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsCreditCardPaymentTypeDesc d WHERE d.CreditCardPaymentTypeCode = m.CreditCardPaymentTypeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsCreditCardPaymentTypes'), N'CreditCardPaymentTypeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsCreditCardPaymentTypes ALTER COLUMN CreditCardPaymentTypeDescription NVARCHAR(200) NULL;
GO

/* ── WmsCashTransTypes ─────────────────────────────────────────────── */
-- Kasa işlem tipi adı dillere göre (Nebim bsCashTransTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsCashTransTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsCashTransTypeDesc
    (
        Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsCashTransTypeDesc PRIMARY KEY DEFAULT NEWID(),
        CashTransTypeCode         TINYINT          NOT NULL,
        LangCode                  NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        CashTransTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId             UNIQUEIDENTIFIER NOT NULL,
        CreatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId         UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsCashTransTypeDesc UNIQUE (CashTransTypeCode, LangCode),
        CONSTRAINT FK_WmsCashTransTypeDesc_CashTransTypes FOREIGN KEY (CashTransTypeCode) REFERENCES dbo.WmsCashTransTypes (CashTransTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsCashTransTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsCashTransTypes', N'CashTransTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsCashTransTypeDesc (CashTransTypeCode, LangCode, CashTransTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.CashTransTypeCode, N''TR'', LTRIM(RTRIM(m.CashTransTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsCashTransTypes m WHERE NULLIF(LTRIM(RTRIM(m.CashTransTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsCashTransTypeDesc d WHERE d.CashTransTypeCode = m.CashTransTypeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsCashTransTypes'), N'CashTransTypeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsCashTransTypes ALTER COLUMN CashTransTypeDescription NVARCHAR(200) NULL;
GO

/* ── WmsBankTransTypes ─────────────────────────────────────────────── */
-- Banka işlem tipi adı dillere göre (Nebim bsBankTransTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsBankTransTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsBankTransTypeDesc
    (
        Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsBankTransTypeDesc PRIMARY KEY DEFAULT NEWID(),
        BankTransTypeCode         TINYINT          NOT NULL,
        LangCode                  NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        BankTransTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId             UNIQUEIDENTIFIER NOT NULL,
        CreatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId         UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate               DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsBankTransTypeDesc UNIQUE (BankTransTypeCode, LangCode),
        CONSTRAINT FK_WmsBankTransTypeDesc_BankTransTypes FOREIGN KEY (BankTransTypeCode) REFERENCES dbo.WmsBankTransTypes (BankTransTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsBankTransTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsBankTransTypes', N'BankTransTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsBankTransTypeDesc (BankTransTypeCode, LangCode, BankTransTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.BankTransTypeCode, N''TR'', LTRIM(RTRIM(m.BankTransTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsBankTransTypes m WHERE NULLIF(LTRIM(RTRIM(m.BankTransTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsBankTransTypeDesc d WHERE d.BankTransTypeCode = m.BankTransTypeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsBankTransTypes'), N'BankTransTypeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsBankTransTypes ALTER COLUMN BankTransTypeDescription NVARCHAR(200) NULL;
GO

/* ── WmsDebitTypes ─────────────────────────────────────────────── */
-- Dekont tipi adı dillere göre (Nebim bsDebitTypeDesc); ana tabloda ad kolonu yoktur.
IF OBJECT_ID(N'dbo.WmsDebitTypeDesc', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsDebitTypeDesc
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsDebitTypeDesc PRIMARY KEY DEFAULT NEWID(),
        DebitTypeCode         TINYINT          NOT NULL,
        LangCode              NVARCHAR(10)     NOT NULL DEFAULT N'TR',
        DebitTypeDescription  NVARCHAR(200)    NOT NULL,
        CreatedUserId         UNIQUEIDENTIFIER NOT NULL,
        CreatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId     UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate           DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsDebitTypeDesc UNIQUE (DebitTypeCode, LangCode),
        CONSTRAINT FK_WmsDebitTypeDesc_DebitTypes FOREIGN KEY (DebitTypeCode) REFERENCES dbo.WmsDebitTypes (DebitTypeCode) ON DELETE CASCADE,
        CONSTRAINT FK_WmsDebitTypeDesc_LangCode FOREIGN KEY (LangCode) REFERENCES dbo.WmsDataLanguage (DataLanguageCode)
    );
END
GO

IF COL_LENGTH(N'dbo.WmsDebitTypes', N'DebitTypeDescription') IS NOT NULL
    EXEC (N'INSERT INTO dbo.WmsDebitTypeDesc (DebitTypeCode, LangCode, DebitTypeDescription, CreatedUserId, LastUpdatedUserId, CreatedDate, UpdatedDate) SELECT m.DebitTypeCode, N''TR'', LTRIM(RTRIM(m.DebitTypeDescription)), m.CreatedUserId, m.LastUpdatedUserId, m.CreatedDate, m.UpdatedDate FROM dbo.WmsDebitTypes m WHERE NULLIF(LTRIM(RTRIM(m.DebitTypeDescription)), N'''') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.WmsDebitTypeDesc d WHERE d.DebitTypeCode = m.DebitTypeCode AND d.LangCode = N''TR'');');
GO

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.WmsDebitTypes'), N'DebitTypeDescription', 'AllowsNull') = 0
    ALTER TABLE dbo.WmsDebitTypes ALTER COLUMN DebitTypeDescription NVARCHAR(200) NULL;
GO
