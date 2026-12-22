/*
    İade kuralları (Sipariş Takip & İade > İade Kuralları) ve talebin sonucunda sitede açılan kayıtlar:

      - dbo.ReturnClaimPolicies          : şirket başına tek satır. Değişim, fotoğraf, hediye çeki ve otomatik onayın açık /
                                              kapalı durumu. Satır yoksa hepsi kapalıdır; iade akışı eskisi gibi çalışır.
      - dbo.ReturnClaimAutoApprovalRules : otomatik onay kuralları. Boş alan "fark etmez" demektir; talebin bütün satırları
                                              kurala uymalıdır.
      - dbo.ReturnClaimPhotos            : müşterinin talebe eklediği fotoğraflar. Dosya dosya deposundadır, burada adresi durur.
      - dbo.ReturnClaims                 : ApprovalRuleName (talebi kendiliğinden onaylayan kural), Exchange* (değişim
                                              siparişi), GiftVoucher* (hediye çeki), SiteActionDate (sitede kayıt açma işlemi
                                              sürüyor; aynı anda iki sipariş / çek açılmasını önler).
      - dbo.ReturnClaimLines             : ExchangeVariant* (müşterinin yerine istediği beden / renk).

    İdempotenttir. API açılırken de çalışır (gömülü: ReturnClaimPolicies.Tables.sql, AppSchemaInstaller); API'nin bu sürümü
    kolonlar olmadan iade taleplerini okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.ReturnClaims, dbo.ReturnClaimLines, dbo.Companies, dbo.Users.
*/
IF OBJECT_ID(N'dbo.ReturnClaimPolicies', N'U') IS NULL
    CREATE TABLE dbo.ReturnClaimPolicies
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ReturnClaimPolicies PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        IsExchangeEnabled       BIT              NOT NULL DEFAULT 0,
        IsPhotoEnabled          BIT              NOT NULL DEFAULT 0,
        IsPhotoRequired         BIT              NOT NULL DEFAULT 0,
        PhotoReasonCodes        NVARCHAR(500)    NULL,          -- virgülle; boşsa bütün nedenler
        IsGiftVoucherEnabled    BIT              NOT NULL DEFAULT 0,
        GiftVoucherBonusPercent INT              NOT NULL DEFAULT 0,
        GiftVoucherValidDays    INT              NOT NULL DEFAULT 180,
        IsAutoApprovalEnabled   BIT              NOT NULL DEFAULT 0,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_ReturnClaimPolicies_Company UNIQUE (CompanyId),
        CONSTRAINT FK_ReturnClaimPolicies_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_ReturnClaimPolicies_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_ReturnClaimPolicies_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );

IF OBJECT_ID(N'dbo.ReturnClaimAutoApprovalRules', N'U') IS NULL
    CREATE TABLE dbo.ReturnClaimAutoApprovalRules
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ReturnClaimAutoApprovalRules PRIMARY KEY DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        Name              NVARCHAR(100)    NOT NULL,
        ReasonCodes       NVARCHAR(500)    NULL,                -- virgülle; boşsa bütün nedenler
        ActionCodes       NVARCHAR(200)    NULL,                -- virgülle (REFUND, EXCHANGE ...); boşsa bütün işlemler
        MaxOrderAgeDays   INT              NULL,                -- sipariş tarihinden itibaren
        MaxAmount         DECIMAL(18, 2)   NULL,                -- talebin toplam tutarı
        SortOrder         INT              NOT NULL DEFAULT 0,
        IsActive          BIT              NOT NULL DEFAULT 1,
        CreatedUserId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate       DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        INDEX IX_ReturnClaimAutoApprovalRules_Company (CompanyId, SortOrder),
        CONSTRAINT FK_ReturnClaimAutoApprovalRules_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_ReturnClaimAutoApprovalRules_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_ReturnClaimAutoApprovalRules_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );

IF OBJECT_ID(N'dbo.ReturnClaimPhotos', N'U') IS NULL
    CREATE TABLE dbo.ReturnClaimPhotos
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ReturnClaimPhotos PRIMARY KEY DEFAULT NEWID(),
        CompanyId      UNIQUEIDENTIFIER NOT NULL,
        ClaimHeaderId  UNIQUEIDENTIFIER NOT NULL,
        ClaimLineId    UNIQUEIDENTIFIER NOT NULL,               -- satır belgeyle birlikte silinir, ayrıca FK verilmez
        SortOrder      INT              NOT NULL DEFAULT 0,
        Url            NVARCHAR(1000)   NOT NULL,
        FileId         NVARCHAR(500)    NOT NULL,               -- dosya deposundaki kimlik; talep silinince dosya bununla silinir
        CreatedDate    DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate    DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        INDEX IX_ReturnClaimPhotos_Claim (ClaimHeaderId, SortOrder),
        CONSTRAINT FK_ReturnClaimPhotos_Claims FOREIGN KEY (ClaimHeaderId) REFERENCES dbo.ReturnClaims (Id) ON DELETE CASCADE,
        CONSTRAINT FK_ReturnClaimPhotos_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );

IF COL_LENGTH(N'dbo.ReturnClaims', N'ApprovalRuleName') IS NULL
    ALTER TABLE dbo.ReturnClaims ADD ApprovalRuleName NVARCHAR(100) NULL;

IF COL_LENGTH(N'dbo.ReturnClaims', N'ExchangeOrderNumber') IS NULL
    ALTER TABLE dbo.ReturnClaims ADD ExchangeOrderNumber NVARCHAR(100) NULL, ExchangeOrderDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.ReturnClaims', N'GiftVoucherCode') IS NULL
    ALTER TABLE dbo.ReturnClaims ADD GiftVoucherCode NVARCHAR(100) NULL, GiftVoucherAmount DECIMAL(18, 2) NULL, GiftVoucherDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.ReturnClaims', N'SiteActionDate') IS NULL
    ALTER TABLE dbo.ReturnClaims ADD SiteActionDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.ReturnClaimLines', N'ExchangeVariantId') IS NULL
    ALTER TABLE dbo.ReturnClaimLines ADD ExchangeVariantId NVARCHAR(100) NULL, ExchangeVariantDescription NVARCHAR(250) NULL;
