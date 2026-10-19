/*
    AddOrderTrackingLinks.sql

    OrderTrackingLinks: sirketin musteriye gonderdigi siparis baglantilari. Baglantiyi acan musteri
    SMS dogrulamasi yapmadan siparisin detayini gorur ve iade talebi acabilir.
    Siparis Token ile temsil edilir (32 bayt rastgele, base64url); sirket / saglayici / siparis no
    istekten degil bu kayittan okunur.

    Gecerlilik suresi sirket ayaridir: order_tracking_link_lifetime_days (varsayilan 30 gun).
    Ayarin kategorisi 'order_tracking' 2026-10-10/AddReturnClaimRequestDayLimitSetting.sql ile de
    acilir; o script calismamis veritabaninda FK hatasi olmasin diye burada da (ayni degerlerle) eklenir.

    Idempotenttir, tekrar calistirilabilir.
*/

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.OrderTrackingLinks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderTrackingLinks
    (
        Id              UNIQUEIDENTIFIER NOT NULL,
        CompanyId       UNIQUEIDENTIFIER NOT NULL,
        ExtensionId     UNIQUEIDENTIFIER NOT NULL,
        OrderNumber     NVARCHAR(100)    NOT NULL,
        Token           NVARCHAR(100)    NOT NULL,
        ExpireDate      DATETIME2        NOT NULL,
        IsActive        BIT              NOT NULL CONSTRAINT DF_OrderTrackingLinks_IsActive DEFAULT (1),
        CreatedUserId   UNIQUEIDENTIFIER NULL,
        AccessCount     INT              NOT NULL CONSTRAINT DF_OrderTrackingLinks_AccessCount DEFAULT (0),
        LastAccessDate  DATETIME2        NULL,
        SmsSentDate     DATETIME2        NULL,
        CreatedDate     DATETIME2        NOT NULL,
        UpdatedDate     DATETIME2        NOT NULL,

        CONSTRAINT PK_OrderTrackingLinks PRIMARY KEY (Id),
        CONSTRAINT FK_OrderTrackingLinks_Companies
            FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id),
        CONSTRAINT FK_OrderTrackingLinks_ExtensionDefinitions
            FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id)
    );
END
GO

-- Musteri uclari baglantiyi yalnizca anahtarla bulur.
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.OrderTrackingLinks') AND name = N'UQ_OrderTrackingLinks_Token')
    CREATE UNIQUE INDEX UQ_OrderTrackingLinks_Token
        ON dbo.OrderTrackingLinks(Token);

-- Personel listesi: sirketin baglantilari en yeniden eskiye.
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.OrderTrackingLinks') AND name = N'idx_OrderTrackingLinks_Company')
    CREATE INDEX idx_OrderTrackingLinks_Company
        ON dbo.OrderTrackingLinks(CompanyId, CreatedDate);
GO

-- Ayar tanimi kategoriye FK verir (FK_CompanySettingDefinitions_CompanySettingCategories).
MERGE dbo.CompanySettingCategories AS target
USING (VALUES
    (N'order_tracking', N'Sipariş Takip ve İade', N'Müşteriye açık sipariş takip ekranı ve iade talebi kuralları.', 40)
) AS source (Code, Name, Description, SortOrder)
ON target.Code = source.Code
WHEN NOT MATCHED THEN
    INSERT (Id, Code, Name, Description, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.Code, source.Name, source.Description, source.SortOrder, 1,
            SYSUTCDATETIME(), SYSUTCDATETIME());
GO

MERGE dbo.CompanySettingDefinitions AS target
USING (VALUES
    (N'order_tracking_link_lifetime_days', N'order_tracking', N'Sipariş Bağlantısı Süresi (gün)',
     N'Müşteriye gönderilen sipariş bağlantısının (SMS doğrulaması olmadan sipariş detayı ve iade talebi) kaç gün geçerli olacağı.',
     N'int', N'number', N'30', N'1', N'365', 20)
) AS source ([Key], CategoryCode, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
ON target.[Key] = source.[Key]
WHEN NOT MATCHED THEN
    INSERT (Id, [Key], CategoryCode, DisplayName, Description, DataType, InputType, IsRequired,
            DefaultValue, MinValue, MaxValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.[Key], source.CategoryCode, source.DisplayName, source.Description,
            source.DataType, source.InputType, 0,
            source.DefaultValue, source.MinValue, source.MaxValue, source.SortOrder, 1,
            SYSUTCDATETIME(), SYSUTCDATETIME());
GO
