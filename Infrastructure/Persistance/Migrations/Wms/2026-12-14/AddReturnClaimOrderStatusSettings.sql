/*
    dbo.WmsReturnClaimOrderStatusSettings: iade talebi açılınca / onaylanınca / reddedilince e-ticaret sitesindeki siparişin
    hangi duruma geçeceği (Sipariş Takip & İade > Ayarlar > Sipariş Durumu). Şirket + site başına tek satır.

      - Satır yoksa ya da IsEnabled = 0 ise sipariş durumu değişmez.
      - Durum kodları sitenin kendi kodudur (Ticimax: 11 İade talebi alındı); boş kod "o adımda değiştirme" demektir.
      - Seçilebilen durumlar koddadır (IOrderReturnStatusProvider.Statuses), tabloda tutulmaz.

    İdempotenttir. API açılırken de çalışır (gömülü: ReturnClaimOrderStatus.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.Companies, dbo.ExtensionDefinitions, dbo.Users.
*/
IF OBJECT_ID(N'dbo.WmsReturnClaimOrderStatusSettings', N'U') IS NULL
    CREATE TABLE dbo.WmsReturnClaimOrderStatusSettings
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimOrderStatusSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ExtensionId                 UNIQUEIDENTIFIER NOT NULL,
        IsEnabled                   BIT              NOT NULL DEFAULT 0,
        RequestedStatusCode         NVARCHAR(50)     NULL,
        PartialRequestedStatusCode  NVARCHAR(50)     NULL,
        ApprovedStatusCode          NVARCHAR(50)     NULL,
        RejectedStatusCode          NVARCHAR(50)     NULL,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimOrderStatusSettings_Site UNIQUE (CompanyId, ExtensionId),
        CONSTRAINT FK_WmsReturnClaimOrderStatusSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimOrderStatusSettings_Extension FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnClaimOrderStatusSettings_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimOrderStatusSettings_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
