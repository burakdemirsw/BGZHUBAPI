/*
    E-Ticaret AI Asistanı — müşterinin sohbetten iptal ettiği siparişlerin kaydı (Siparişler → İptaller).

      dbo.StorefrontOrderCancellations   her iptal ve iptal talebi bir satır. IsRequest: 0 sipariş sitede iptal edildi, 1 "iptal
                                         talebi" durumuna alındı. Sipariş sohbetten verilmemiş olabilir; tutarı, ürünleri ve
                                         ödemesi iptal anındaki hâliyle yazılır. OrderDate sitedeki sipariş günü (Türkiye).

    Sohbete FK yoktur: kayıt ayrı bağlantıdan yazılır, sohbet satırını bekletmez. Bu tablodan önceki iptaller yalnız bildirim
    olarak gitti, kaydı yoktur. Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü:
    StorefrontOrderCancellations.Tables.sql, AppSchemaInstaller); API'nin bu sürümü tablo olmadan Siparişler ekranını okuyamaz.
    GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF OBJECT_ID(N'dbo.StorefrontOrderCancellations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontOrderCancellations
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontOrderCancellations PRIMARY KEY NONCLUSTERED DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        SessionId         UNIQUEIDENTIFIER NOT NULL,
        OrderNumber       NVARCHAR(50)     NOT NULL,
        IsRequest         BIT              NOT NULL,
        Phone             NVARCHAR(10)     NOT NULL,
        CustomerName      NVARCHAR(150)    NULL,
        PaymentMethodName NVARCHAR(150)    NULL,
        OrderDate         DATE             NULL,
        OrderTotal        DECIMAL(18, 2)   NOT NULL,
        ItemCount         INT              NOT NULL,
        ProductSummary    NVARCHAR(1000)   NULL,
        IsPaid            BIT              NOT NULL,
        IsExported        BIT              NOT NULL,
        CreatedDate       DATETIME2        NOT NULL CONSTRAINT DF_StorefrontOrderCancellations_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate       DATETIME2        NOT NULL CONSTRAINT DF_StorefrontOrderCancellations_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE CLUSTERED INDEX IX_StorefrontOrderCancellations_Company_Date ON dbo.StorefrontOrderCancellations (CompanyId, CreatedDate);
    -- Siparişler listesi iptal edilen siparişi numarasından bulur
    CREATE INDEX IX_StorefrontOrderCancellations_Company_Order ON dbo.StorefrontOrderCancellations (CompanyId, OrderNumber);
END
