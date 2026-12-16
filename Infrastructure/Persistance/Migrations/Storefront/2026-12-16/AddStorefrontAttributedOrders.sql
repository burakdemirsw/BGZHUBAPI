/*
    E-Ticaret AI Asistanı — sohbetten sonra sitede verilen siparişler (Raporlar → Sohbetten gelen satış).

      dbo.StorefrontAttributedOrders  Şirkette sipariş numarası başına tek satır.
                                      MatchType: site (ziyaretçinin tarayıcısı sipariş sayfasında bildirdi, kesin) /
                                                 member (siparişi veren üye son 30 günde sohbet etmişti, olası)
                                      Amount: IsAmountConfirmed 0 ise tarayıcının bildirdiği; sitenin sipariş bildirimi
                                              gelince onunkiyle değişir. ExternalStatusCode: sitenin son sipariş durumu.
                                      TouchDate: eşleşmede ziyaretçinin sohbete son yazdığı an.
                                      Sohbette verilen sipariş burada değil dbo.StorefrontOrders'tadır.

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontAttributedOrders.Tables.sql,
    AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: yok.
*/
IF OBJECT_ID(N'dbo.StorefrontAttributedOrders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontAttributedOrders
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontAttributedOrders PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        WidgetId            UNIQUEIDENTIFIER NOT NULL,
        SessionId           UNIQUEIDENTIFIER NOT NULL,
        MatchType           VARCHAR(16)      NOT NULL,
        OrderNumber         NVARCHAR(64)     NOT NULL,
        ExternalOrderId     NVARCHAR(64)     NULL,
        Amount              DECIMAL(18, 2)   NULL,
        CurrencyCode        VARCHAR(3)       NULL,
        IsAmountConfirmed   BIT              NOT NULL CONSTRAINT DF_StorefrontAttributedOrders_IsAmountConfirmed DEFAULT 0,
        ExternalStatusCode  INT              NULL,
        TouchDate           DATETIME2        NOT NULL,
        CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontAttributedOrders_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontAttributedOrders_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontAttributedOrders_MatchType CHECK (MatchType IN ('site', 'member')),
        CONSTRAINT CK_StorefrontAttributedOrders_Amount CHECK (Amount IS NULL OR Amount >= 0)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontAttributedOrders_CompanyId_OrderNumber'
                 AND object_id = OBJECT_ID(N'dbo.StorefrontAttributedOrders'))
    CREATE UNIQUE INDEX IX_StorefrontAttributedOrders_CompanyId_OrderNumber ON dbo.StorefrontAttributedOrders (CompanyId, OrderNumber);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontAttributedOrders_CompanyId_CreatedDate'
                 AND object_id = OBJECT_ID(N'dbo.StorefrontAttributedOrders'))
    CREATE INDEX IX_StorefrontAttributedOrders_CompanyId_CreatedDate ON dbo.StorefrontAttributedOrders (CompanyId, CreatedDate);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontAttributedOrders_SessionId'
                 AND object_id = OBJECT_ID(N'dbo.StorefrontAttributedOrders'))
    CREATE INDEX IX_StorefrontAttributedOrders_SessionId ON dbo.StorefrontAttributedOrders (SessionId);
