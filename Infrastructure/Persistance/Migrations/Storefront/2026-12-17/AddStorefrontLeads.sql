/*
    Web Sitesi AI Asistanı — sohbetten bırakılan talepler (Talepler ekranı).

      dbo.StorefrontLeads   ziyaretçinin formla bıraktığı teklif / demo / görüşme talebi. StatusCode: 1 yeni, 2 görüşüldü,
                            3 kazanıldı, 4 kapatıldı. Ad, telefon ve e-posta yalnız buradadır; sohbet mesajına yazılmaz.

    Sohbete FK yoktur (sohbet silinse de talep kalır). İdempotenttir. API açılırken de çalışır (gömülü:
    StorefrontLeads.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Menüsü ayrı script'tir (AddStorefrontLeadsMenu.sql); client yayınlanmadan çalıştırılmaz.
*/
IF OBJECT_ID(N'dbo.StorefrontLeads', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontLeads
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontLeads PRIMARY KEY NONCLUSTERED DEFAULT NEWID(),
        CompanyId       UNIQUEIDENTIFIER NOT NULL,
        SessionId       UNIQUEIDENTIFIER NOT NULL,
        FullName        NVARCHAR(200)    NOT NULL,
        Phone           NVARCHAR(10)     NOT NULL,
        Email           NVARCHAR(150)    NULL,
        Topic           NVARCHAR(200)    NULL,
        Message         NVARCHAR(1000)   NULL,
        PreferredTime   NVARCHAR(100)    NULL,
        StatusCode      TINYINT          NOT NULL CONSTRAINT DF_StorefrontLeads_StatusCode DEFAULT (1),
        Note            NVARCHAR(1000)   NULL,
        UpdatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedIp       NVARCHAR(45)     NULL,
        CreatedDate     DATETIME2        NOT NULL CONSTRAINT DF_StorefrontLeads_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate     DATETIME2        NOT NULL CONSTRAINT DF_StorefrontLeads_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE CLUSTERED INDEX IX_StorefrontLeads_Company_Date ON dbo.StorefrontLeads (CompanyId, CreatedDate);
    -- Aynı sohbetten bırakılan taleplerin sınırı sohbetten sayılır
    CREATE INDEX IX_StorefrontLeads_Session ON dbo.StorefrontLeads (SessionId);
END
