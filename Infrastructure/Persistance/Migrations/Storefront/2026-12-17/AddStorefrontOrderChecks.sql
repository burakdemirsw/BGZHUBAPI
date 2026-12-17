/*
    E-Ticaret AI Asistanı — sitedeki siparişi telefonla ve ürünle sohbete bağlama (Raporlar → Sohbetten gelen satış).

      dbo.StorefrontOrderChecks       Sohbetlerle karşılaştırılacak siparişlerin sırası; sitede sipariş numarası başına tek satır.
                                      Arka plan işi (STOREFRONT_ORDER_MATCH) siparişi siteden okur, bağlar ve satırı siler.
                                      ExternalMemberId: siparişi veren üye; misafir siparişinde boş.
      dbo.StorefrontAttributedOrders  MatchType'a iki değer eklenir: product (telefon ya da üye aynı + sohbetteki ürün alındı,
                                      kesin) ve phone (yalnız telefon aynı, olası).

    Tablo ilk kurulduğunda geçmiş de sıraya yazılır: son 30 günün "yeni sipariş" bildirimleri (pazaryeri siparişleri ve sohbette
    verilenler hariç) ve daha önce bağlanmış siparişler (tutarı KDV dahil olsun, eski sipariş yeni sanılmışsa silinsin).

    İdempotenttir; sonraki çalıştırmalar sıraya bir şey yazmaz. API açılırken de çalışır (gömülü: StorefrontOrderChecks.Tables.sql,
    AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: 2026-12-16/AddStorefrontAttributedOrders.sql.
*/
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StorefrontAttributedOrders_MatchType' AND definition NOT LIKE N'%phone%')
    ALTER TABLE dbo.StorefrontAttributedOrders DROP CONSTRAINT CK_StorefrontAttributedOrders_MatchType;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StorefrontAttributedOrders_MatchType')
    ALTER TABLE dbo.StorefrontAttributedOrders
        ADD CONSTRAINT CK_StorefrontAttributedOrders_MatchType CHECK (MatchType IN ('site', 'product', 'phone', 'member'));

IF OBJECT_ID(N'dbo.StorefrontOrderChecks', N'U') IS NULL
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    CREATE TABLE dbo.StorefrontOrderChecks
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontOrderChecks PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId  UNIQUEIDENTIFIER NOT NULL,
        OrderNumber         NVARCHAR(64)     NOT NULL,
        ExternalOrderId     NVARCHAR(64)     NULL,
        ExternalMemberId    NVARCHAR(64)     NULL,
        TryCount            INT              NOT NULL CONSTRAINT DF_StorefrontOrderChecks_TryCount DEFAULT 0,
        NextCheckDate       DATETIME2        NOT NULL,
        ErrorMessage        NVARCHAR(500)    NULL,
        CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontOrderChecks_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontOrderChecks_UpdatedDate DEFAULT SYSUTCDATETIME()
    );

    CREATE UNIQUE INDEX IX_StorefrontOrderChecks_CompanyExtensionId_OrderNumber ON dbo.StorefrontOrderChecks (CompanyExtensionId, OrderNumber);
    CREATE INDEX IX_StorefrontOrderChecks_NextCheckDate ON dbo.StorefrontOrderChecks (NextCheckDate);

    INSERT INTO dbo.StorefrontOrderChecks (CompanyId, CompanyExtensionId, OrderNumber, ExternalOrderId, ExternalMemberId, NextCheckDate)
    SELECT n.CompanyId, n.CompanyExtensionId, n.OrderNumber, MAX(n.ExternalOrderId), MAX(n.ExternalMemberId), SYSUTCDATETIME()
    FROM
    (
        SELECT e.CompanyId,
               e.CompanyExtensionId,
               LTRIM(RTRIM(e.ExternalId)) AS OrderNumber,
               CASE WHEN e.ProviderCode = 'ticimax' AND ISJSON(e.Payload) = 1 THEN JSON_VALUE(e.Payload, '$.ID') END AS ExternalOrderId,
               CASE WHEN e.ProviderCode = 'ticimax' AND ISJSON(e.Payload) = 1 THEN NULLIF(JSON_VALUE(e.Payload, '$.UyeID'), '0') END AS ExternalMemberId
        FROM dbo.ExtensionWebhookEvents e
        WHERE e.Resource = 'order-created'
          AND e.CreatedDate >= DATEADD(DAY, -30, SYSUTCDATETIME())
          AND LEN(e.ExternalId) BETWEEN 1 AND 64
          AND e.ExternalId NOT LIKE N'[A-Z][A-Z0-9]%-%'
        UNION ALL
        SELECT a.CompanyId, w.CompanyExtensionId, a.OrderNumber, a.ExternalOrderId, NULL
        FROM dbo.StorefrontAttributedOrders a
        JOIN dbo.StorefrontWidgets w ON w.Id = a.WidgetId
    ) n
    WHERE EXISTS (SELECT 1 FROM dbo.StorefrontWidgets w WHERE w.CompanyId = n.CompanyId AND w.CompanyExtensionId = n.CompanyExtensionId)
      AND NOT EXISTS (SELECT 1 FROM dbo.StorefrontOrders o WHERE o.CompanyId = n.CompanyId AND o.ExternalOrderNumber = n.OrderNumber)
    GROUP BY n.CompanyId, n.CompanyExtensionId, n.OrderNumber;

    COMMIT TRANSACTION;
END;
