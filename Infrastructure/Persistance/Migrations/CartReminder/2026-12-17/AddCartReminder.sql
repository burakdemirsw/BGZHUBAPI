/*
    Sepet Hatırlatma: e-ticaret sitesinde ödemesi bulunmayan siparişlerin müşterisine SMS (istenirse hediye çekiyle) gönderen uygulama.

      dbo.CartReminderSettings         Site, SMS terminali, gönderim kuralları ve metinler; şirket başına tek satır.
      dbo.CartReminderVoucherSettings  Hatırlatmayla açılacak hediye çekinin ayarları; şirket başına tek satır.
      dbo.CartReminderMessages         Hatırlatma kaydı. Tekil indeks (site + sipariş): bir siparişe yalnız bir SMS gider.
      dbo.CartReminderSyncStates       Sitenin ödemesiz sipariş taramasının kaldığı yer; site başına tek satır.

    Durum ve neden kodları: Core/CartReminder.Domain/Constants/CartReminderCodes.cs. Kolon boyları
    Infrastructure/CartReminder.Persistance/Context/Configurations/CartReminderConfigurations.cs ile aynıdır. SMS metinlerinin ilk
    hâli koddadır (CartReminderCodes.Defaults), buraya yazılmaz.

    İdempotenttir. API açılırken çalışır (gömülü: CartReminder.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF,
    script'i biçim metni olarak okur). Menü, uygulama kaydı ve lisans ayrı script'tedir: AddCartReminderMenus.sql.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.CartReminderSettings', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.CartReminderSettings
        (
            Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CartReminderSettings PRIMARY KEY DEFAULT NEWID(),
            CompanyId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_CartReminderSettings_Companies REFERENCES dbo.Companies (Id),
            IsEnabled                 BIT              NOT NULL CONSTRAINT DF_CartReminderSettings_IsEnabled DEFAULT 0,
            -- Eklentiler dbo.CompanyExtensions'tadır; eklenti silinirse uygulama onu "artık kullanılamıyor" diye gösterir.
            SourceCompanyExtensionId  UNIQUEIDENTIFIER NULL,
            SmsCompanyExtensionId     UNIQUEIDENTIFIER NULL,
            ActivatedDate             DATETIME2        NULL,
            DelayMinutes              INT              NOT NULL CONSTRAINT DF_CartReminderSettings_DelayMinutes DEFAULT 60,
            SendStart                 TIME(0)          NOT NULL CONSTRAINT DF_CartReminderSettings_SendStart DEFAULT '09:00',
            SendEnd                   TIME(0)          NOT NULL CONSTRAINT DF_CartReminderSettings_SendEnd DEFAULT '21:00',
            RequiresSmsPermission     BIT              NOT NULL CONSTRAINT DF_CartReminderSettings_RequiresSmsPermission DEFAULT 1,
            MinimumOrderAmount        DECIMAL(18, 2)   NOT NULL CONSTRAINT DF_CartReminderSettings_MinimumOrderAmount DEFAULT 0,
            PhoneCooldownDays         INT              NOT NULL CONSTRAINT DF_CartReminderSettings_PhoneCooldownDays DEFAULT 7,
            Template                  NVARCHAR(1000)   NOT NULL,
            VoucherTemplate           NVARCHAR(1000)   NOT NULL,
            StoreUrl                  NVARCHAR(300)    NULL,
            CreatedUserId             UNIQUEIDENTIFIER NULL,
            LastUpdatedUserId         UNIQUEIDENTIFIER NULL,
            CreatedDate               DATETIME2        NOT NULL CONSTRAINT DF_CartReminderSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate               DATETIME2        NOT NULL CONSTRAINT DF_CartReminderSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT CK_CartReminderSettings_DelayMinutes CHECK (DelayMinutes BETWEEN 15 AND 2880),
            CONSTRAINT CK_CartReminderSettings_SendHours CHECK (SendStart < SendEnd),
            CONSTRAINT CK_CartReminderSettings_PhoneCooldownDays CHECK (PhoneCooldownDays BETWEEN 0 AND 90)
        );
        CREATE UNIQUE INDEX UX_CartReminderSettings_CompanyId ON dbo.CartReminderSettings (CompanyId);
    END

    IF OBJECT_ID(N'dbo.CartReminderVoucherSettings', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.CartReminderVoucherSettings
        (
            Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CartReminderVoucherSettings PRIMARY KEY DEFAULT NEWID(),
            CompanyId                UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_CartReminderVoucherSettings_Companies REFERENCES dbo.Companies (Id),
            IsEnabled                BIT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_IsEnabled DEFAULT 0,
            DiscountType             NVARCHAR(20)     NOT NULL,
            DiscountValue            DECIMAL(18, 2)   NOT NULL,
            MinimumAmount            DECIMAL(18, 2)   NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_MinimumAmount DEFAULT 0,
            ValidDays                INT              NOT NULL,
            UsageCount               INT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_UsageCount DEFAULT 1,
            CodePrefix               NVARCHAR(10)     NOT NULL,
            AllowDiscountedProducts  BIT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_AllowDiscounted DEFAULT 1,
            IsCombinable             BIT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_IsCombinable DEFAULT 0,
            HasFreeShipping          BIT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_HasFreeShipping DEFAULT 0,
            CategoryCode             NVARCHAR(50)     NULL,
            CategoryName             NVARCHAR(300)    NULL,
            BrandCode                NVARCHAR(50)     NULL,
            BrandName                NVARCHAR(300)    NULL,
            IsWebActive              BIT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_IsWebActive DEFAULT 1,
            IsMobileActive           BIT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_IsMobileActive DEFAULT 1,
            IsAndroidActive          BIT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_IsAndroidActive DEFAULT 1,
            IsIosActive              BIT              NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_IsIosActive DEFAULT 1,
            LastUpdatedUserId        UNIQUEIDENTIFIER NULL,
            CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_CartReminderVoucherSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT CK_CartReminderVoucherSettings_Discount
                CHECK (DiscountValue > 0 AND (DiscountType = N'amount' OR (DiscountType = N'percent' AND DiscountValue <= 100))),
            CONSTRAINT CK_CartReminderVoucherSettings_ValidDays CHECK (ValidDays BETWEEN 1 AND 365),
            CONSTRAINT CK_CartReminderVoucherSettings_UsageCount CHECK (UsageCount BETWEEN 1 AND 100)
        );
        CREATE UNIQUE INDEX UX_CartReminderVoucherSettings_CompanyId ON dbo.CartReminderVoucherSettings (CompanyId);
    END

    IF OBJECT_ID(N'dbo.CartReminderMessages', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.CartReminderMessages
        (
            Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CartReminderMessages PRIMARY KEY DEFAULT NEWID(),
            CompanyId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_CartReminderMessages_Companies REFERENCES dbo.Companies (Id),
            SourceCompanyExtensionId  UNIQUEIDENTIFIER NOT NULL,
            OrderNumber               NVARCHAR(100)    NOT NULL,
            OrderDate                 DATETIME2        NOT NULL,
            OrderAmount               DECIMAL(18, 2)   NULL,
            CurrencyCode              NVARCHAR(10)     NULL,
            CustomerCode              NVARCHAR(50)     NULL,
            CustomerName              NVARCHAR(200)    NULL,
            PhoneNumber               NVARCHAR(20)     NULL,
            Message                   NVARCHAR(1000)   NULL,
            SmsProviderCode           NVARCHAR(50)     NULL,
            -- 1 bekliyor, 2 gönderiliyor, 3 gönderildi, 4 gönderilemedi, 5 gönderilmedi
            StatusCode                TINYINT          NOT NULL,
            ReasonCode                NVARCHAR(50)     NULL,
            ReasonMessage             NVARCHAR(1000)   NULL,
            IsManual                  BIT              NOT NULL CONSTRAINT DF_CartReminderMessages_IsManual DEFAULT 0,
            SendAfterDate             DATETIME2        NOT NULL,
            TryCount                  INT              NOT NULL CONSTRAINT DF_CartReminderMessages_TryCount DEFAULT 0,
            LastTryDate               DATETIME2        NULL,
            SentDate                  DATETIME2        NULL,
            ProviderMessageId         NVARCHAR(100)    NULL,
            VoucherCode               NVARCHAR(50)     NULL,
            VoucherDiscountType       NVARCHAR(20)     NULL,
            VoucherDiscountValue      DECIMAL(18, 2)   NULL,
            VoucherMinimumAmount      DECIMAL(18, 2)   NULL,
            VoucherEndDate            DATE             NULL,
            VoucherError              NVARCHAR(1000)   NULL,
            CreatedDate               DATETIME2        NOT NULL CONSTRAINT DF_CartReminderMessages_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate               DATETIME2        NOT NULL CONSTRAINT DF_CartReminderMessages_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT CK_CartReminderMessages_StatusCode CHECK (StatusCode BETWEEN 1 AND 5)
        );
        CREATE UNIQUE INDEX UX_CartReminderMessages_Source_Order ON dbo.CartReminderMessages (SourceCompanyExtensionId, OrderNumber);
        CREATE INDEX IX_CartReminderMessages_Company_Created ON dbo.CartReminderMessages (CompanyId, CreatedDate DESC) INCLUDE (StatusCode);
        CREATE INDEX IX_CartReminderMessages_Company_Phone ON dbo.CartReminderMessages (CompanyId, PhoneNumber) INCLUDE (StatusCode, SentDate);
    END

    IF OBJECT_ID(N'dbo.CartReminderSyncStates', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.CartReminderSyncStates
        (
            Id                        UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_CartReminderSyncStates PRIMARY KEY DEFAULT NEWID(),
            CompanyId                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_CartReminderSyncStates_Companies REFERENCES dbo.Companies (Id),
            SourceCompanyExtensionId  UNIQUEIDENTIFIER NOT NULL,
            LastScannedDate           DATETIME2        NULL,
            LastRunDate               DATETIME2        NULL,
            LastRunStatus             TINYINT          NULL,
            LastErrorMessage          NVARCHAR(1000)   NULL,
            CreatedDate               DATETIME2        NOT NULL CONSTRAINT DF_CartReminderSyncStates_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate               DATETIME2        NOT NULL CONSTRAINT DF_CartReminderSyncStates_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_CartReminderSyncStates_Source ON dbo.CartReminderSyncStates (SourceCompanyExtensionId);
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
