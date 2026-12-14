/*
    İade kuralları (Sipariş Takip & İade > İade Kuralları) ve talebin sonucunda sitede açılan kayıtlar:

      - dbo.WmsReturnClaimPolicies          : şirket başına tek satır. Değişim, fotoğraf, hediye çeki ve otomatik onayın açık /
                                              kapalı durumu. Satır yoksa hepsi kapalıdır; iade akışı eskisi gibi çalışır.
      - dbo.WmsReturnClaimAutoApprovalRules : otomatik onay kuralları. Boş alan "fark etmez" demektir; talebin bütün satırları
                                              kurala uymalıdır.
      - dbo.WmsReturnClaimPhotos            : müşterinin talebe eklediği fotoğraflar. Dosya dosya deposundadır, burada adresi durur.
      - dbo.WmsReturnClaims                 : ApprovalRuleName (talebi kendiliğinden onaylayan kural), Exchange* (değişim
                                              siparişi), GiftVoucher* (hediye çeki), SiteActionDate (sitede kayıt açma işlemi
                                              sürüyor; aynı anda iki sipariş / çek açılmasını önler).
      - dbo.WmsReturnClaimLines             : ExchangeVariant* (müşterinin yerine istediği beden / renk).

    İdempotenttir. API açılırken de çalışır (gömülü: ReturnClaimPolicies.Tables.sql, AppSchemaInstaller); API'nin bu sürümü
    kolonlar olmadan iade taleplerini okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.WmsReturnClaims, dbo.WmsReturnClaimLines, dbo.Companies, dbo.Users.
*/
IF OBJECT_ID(N'dbo.WmsReturnClaimPolicies', N'U') IS NULL
    CREATE TABLE dbo.WmsReturnClaimPolicies
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimPolicies PRIMARY KEY DEFAULT NEWID(),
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
        CONSTRAINT UQ_WmsReturnClaimPolicies_Company UNIQUE (CompanyId),
        CONSTRAINT FK_WmsReturnClaimPolicies_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimPolicies_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimPolicies_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );

IF OBJECT_ID(N'dbo.WmsReturnClaimAutoApprovalRules', N'U') IS NULL
    CREATE TABLE dbo.WmsReturnClaimAutoApprovalRules
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimAutoApprovalRules PRIMARY KEY DEFAULT NEWID(),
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
        INDEX IX_WmsReturnClaimAutoApprovalRules_Company (CompanyId, SortOrder),
        CONSTRAINT FK_WmsReturnClaimAutoApprovalRules_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimAutoApprovalRules_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimAutoApprovalRules_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );

IF OBJECT_ID(N'dbo.WmsReturnClaimPhotos', N'U') IS NULL
    CREATE TABLE dbo.WmsReturnClaimPhotos
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimPhotos PRIMARY KEY DEFAULT NEWID(),
        CompanyId      UNIQUEIDENTIFIER NOT NULL,
        ClaimHeaderId  UNIQUEIDENTIFIER NOT NULL,
        ClaimLineId    UNIQUEIDENTIFIER NOT NULL,               -- satır belgeyle birlikte silinir, ayrıca FK verilmez
        SortOrder      INT              NOT NULL DEFAULT 0,
        Url            NVARCHAR(1000)   NOT NULL,
        FileId         NVARCHAR(500)    NOT NULL,               -- dosya deposundaki kimlik; talep silinince dosya bununla silinir
        CreatedDate    DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate    DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        INDEX IX_WmsReturnClaimPhotos_Claim (ClaimHeaderId, SortOrder),
        CONSTRAINT FK_WmsReturnClaimPhotos_Claims FOREIGN KEY (ClaimHeaderId) REFERENCES dbo.WmsReturnClaims (Id) ON DELETE CASCADE,
        CONSTRAINT FK_WmsReturnClaimPhotos_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'ApprovalRuleName') IS NULL
    ALTER TABLE dbo.WmsReturnClaims ADD ApprovalRuleName NVARCHAR(100) NULL;

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'ExchangeOrderNumber') IS NULL
    ALTER TABLE dbo.WmsReturnClaims ADD ExchangeOrderNumber NVARCHAR(100) NULL, ExchangeOrderDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'GiftVoucherCode') IS NULL
    ALTER TABLE dbo.WmsReturnClaims ADD GiftVoucherCode NVARCHAR(100) NULL, GiftVoucherAmount DECIMAL(18, 2) NULL, GiftVoucherDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'SiteActionDate') IS NULL
    ALTER TABLE dbo.WmsReturnClaims ADD SiteActionDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'ExchangeVariantId') IS NULL
    ALTER TABLE dbo.WmsReturnClaimLines ADD ExchangeVariantId NVARCHAR(100) NULL, ExchangeVariantDescription NVARCHAR(250) NULL;
