/*
    Site Chatbotu (Storefront) uygulaması: e-ticaret sitesine gömülen müşteri sohbeti, sohbetten açılan müşteri ve sipariş.
    Ayrı uygulamadır: tablolar dbo.Storefront* önekiyle, StorefrontDbContext üzerinden yazılır; WMS ve AI sohbet
    tablolarına dokunmaz.

    Widget ve sohbet
      dbo.StorefrontWidgets                 şirket başına tek widget: genel anahtar (script'e yazılır), izinli domainler,
                                            konum (sağ/sol alt), başlık, açılış mesajı, renk, SMS doğrulaması (varsayılan
                                            kapalı), havale bilgisi, Ticimax kargo firması; hangi e-ticaret eklentisine
                                            (CompanyExtension) bağlı olduğu
      dbo.StorefrontChatSessions            ziyaretçi oturumu = sohbet; token'ın yalnız SHA-256 özeti tutulur
      dbo.StorefrontChatMessages            sohbet mesajları (ziyaretçi / asistan) + gösterilen kartlar (JSON)

    Müşteri (katmanlı, kaynak bazında)
      dbo.StorefrontCustomers               müşteri kartı (ad, soyad, bireysel/kurumsal, vergi bilgisi, izinler)
      dbo.StorefrontCustomerCommunications  iletişim (1 cep, 2 e-posta); NormalizedAddress şirket içinde tekildir
      dbo.StorefrontCustomerAddresses       adres (1 teslimat, 2 fatura); AddressHash aynı adresin tekrar açılmasını önler
      dbo.StorefrontCustomerDefaults        müşteri başına varsayılan teslimat/fatura adresi, cep, e-posta
      dbo.StorefrontCustomerSources         müşterinin dış sistemdeki karşılığı (ticimax → UyeID)
      dbo.StorefrontCustomerAddressSources  adresin dış sistemdeki karşılığı (ticimax → adres ID)

    Sepet ve sipariş
      dbo.StorefrontCarts / CartLines       oturumun sepeti; oturum başına tek açık sepet
      dbo.StorefrontOrders / OrderLines     onaylanan sipariş; dış sisteme gönderim sonucu, IdempotencyKey ile tek gönderim
      dbo.StorefrontPaymentMethods          ödeme yöntemi kod tablosu (şirketten bağımsız): bank_transfer, cod_cash, cod_card
      dbo.StorefrontPaymentMethodMappings   eklenti başına ödeme yöntemi → Ticimax OdemeTipi / OdemeSecenekID / HavaleHesapID

    Sohbetten açılan kayıtları ziyaretçi açtığı için kullanıcı kolonu yoktur, CreatedIp tutulur. Panelden yönetilen
    ayar tablolarında CreatedUserId / LastUpdatedUserId vardır (FK yok, kullanıcı silinse de ayar kalır).

    Önkoşul: dbo.Companies, dbo.CompanyExtensions.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
-- Filtreli indeks (UQ_StorefrontCarts_OpenSession) bu ayarları ister; sqlcmd QUOTED_IDENTIFIER'ı varsayılan kapalı açar.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* ══════════════════════════════════════════════════════════════════════════════
   Ödeme yöntemi kod tablosu
   ══════════════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.StorefrontPaymentMethods', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontPaymentMethods
    (
        Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontPaymentMethods PRIMARY KEY DEFAULT NEWID(),
        Code             NVARCHAR(30)     NOT NULL,
        Description      NVARCHAR(100)    NOT NULL,
        IsCashOnDelivery BIT              NOT NULL CONSTRAINT DF_StorefrontPaymentMethods_IsCashOnDelivery DEFAULT 0,
        SortOrder        INT              NOT NULL CONSTRAINT DF_StorefrontPaymentMethods_SortOrder DEFAULT 0,
        IsActive         BIT              NOT NULL CONSTRAINT DF_StorefrontPaymentMethods_IsActive DEFAULT 1,
        CreatedDate      DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPaymentMethods_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate      DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPaymentMethods_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontPaymentMethods_Code UNIQUE (Code)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontPaymentMethods WHERE Code = N'bank_transfer')
    INSERT INTO dbo.StorefrontPaymentMethods (Code, Description, IsCashOnDelivery, SortOrder)
    VALUES (N'bank_transfer', N'Havale / EFT', 0, 10);
IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontPaymentMethods WHERE Code = N'cod_cash')
    INSERT INTO dbo.StorefrontPaymentMethods (Code, Description, IsCashOnDelivery, SortOrder)
    VALUES (N'cod_cash', N'Kapıda Ödeme - Nakit', 1, 20);
IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontPaymentMethods WHERE Code = N'cod_card')
    INSERT INTO dbo.StorefrontPaymentMethods (Code, Description, IsCashOnDelivery, SortOrder)
    VALUES (N'cod_card', N'Kapıda Ödeme - Kredi Kartı', 1, 30);
GO

/* ══════════════════════════════════════════════════════════════════════════════
   Widget
   ══════════════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.StorefrontWidgets', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontWidgets
    (
        Id                         UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontWidgets PRIMARY KEY DEFAULT NEWID(),
        CompanyId                  UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId         UNIQUEIDENTIFIER NOT NULL,
        PublicKey                  NVARCHAR(64)     NOT NULL,
        AllowedDomains             NVARCHAR(1000)   NOT NULL CONSTRAINT DF_StorefrontWidgets_AllowedDomains DEFAULT N'',
        Position                   NVARCHAR(10)     NOT NULL CONSTRAINT DF_StorefrontWidgets_Position DEFAULT N'right',
        Title                      NVARCHAR(100)    NOT NULL,
        WelcomeMessage             NVARCHAR(500)    NULL,
        AccentColor                NVARCHAR(7)      NULL,
        IsPhoneVerificationEnabled BIT              NOT NULL CONSTRAINT DF_StorefrontWidgets_IsPhoneVerificationEnabled DEFAULT 0,
        BankTransferInfo           NVARCHAR(1000)   NULL,
        ShippingCompanyExternalId  INT              NULL,
        IsActive                   BIT              NOT NULL CONSTRAINT DF_StorefrontWidgets_IsActive DEFAULT 1,
        CreatedUserId              UNIQUEIDENTIFIER NULL,
        LastUpdatedUserId          UNIQUEIDENTIFIER NULL,
        CreatedDate                DATETIME2        NOT NULL CONSTRAINT DF_StorefrontWidgets_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate                DATETIME2        NOT NULL CONSTRAINT DF_StorefrontWidgets_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontWidgets_CompanyId UNIQUE (CompanyId),
        CONSTRAINT UQ_StorefrontWidgets_PublicKey UNIQUE (PublicKey),
        CONSTRAINT CK_StorefrontWidgets_Position CHECK (Position IN (N'right', N'left')),
        CONSTRAINT FK_StorefrontWidgets_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_StorefrontWidgets_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.StorefrontPaymentMethodMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontPaymentMethodMappings
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontPaymentMethodMappings PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId      UNIQUEIDENTIFIER NOT NULL,
        PaymentMethodCode       NVARCHAR(30)     NOT NULL,
        IsEnabled               BIT              NOT NULL CONSTRAINT DF_StorefrontPaymentMethodMappings_IsEnabled DEFAULT 1,
        ExternalPaymentType     INT              NOT NULL,
        ExternalPaymentOptionId INT              NULL,
        ExternalBankAccountId   INT              NULL,
        CreatedUserId           UNIQUEIDENTIFIER NULL,
        LastUpdatedUserId       UNIQUEIDENTIFIER NULL,
        CreatedDate             DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPaymentMethodMappings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate             DATETIME2        NOT NULL CONSTRAINT DF_StorefrontPaymentMethodMappings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontPaymentMethodMappings UNIQUE (CompanyExtensionId, PaymentMethodCode),
        CONSTRAINT FK_StorefrontPaymentMethodMappings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_StorefrontPaymentMethodMappings_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id),
        CONSTRAINT FK_StorefrontPaymentMethodMappings_PaymentMethods FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.StorefrontPaymentMethods (Code)
    );
END
GO

/* ══════════════════════════════════════════════════════════════════════════════
   Müşteri katmanları
   ══════════════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.StorefrontCustomers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCustomers
    (
        Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCustomers PRIMARY KEY DEFAULT NEWID(),
        CompanyId        UNIQUEIDENTIFIER NOT NULL,
        FirstName        NVARCHAR(100)    NOT NULL,
        LastName         NVARCHAR(100)    NOT NULL,
        IsIndividual     BIT              NOT NULL CONSTRAINT DF_StorefrontCustomers_IsIndividual DEFAULT 1,
        IdentityNum      NVARCHAR(20)     NULL,
        CompanyName      NVARCHAR(200)    NULL,
        TaxOffice        NVARCHAR(100)    NULL,
        TaxNumber        NVARCHAR(20)     NULL,
        IsSendAdvertSms  BIT              NOT NULL CONSTRAINT DF_StorefrontCustomers_IsSendAdvertSms DEFAULT 0,
        IsSendAdvertMail BIT              NOT NULL CONSTRAINT DF_StorefrontCustomers_IsSendAdvertMail DEFAULT 0,
        IsActive         BIT              NOT NULL CONSTRAINT DF_StorefrontCustomers_IsActive DEFAULT 1,
        CreatedIp        NVARCHAR(45)     NULL,
        CreatedDate      DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomers_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate      DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomers_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_StorefrontCustomers_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
    CREATE INDEX IX_StorefrontCustomers_CompanyId ON dbo.StorefrontCustomers (CompanyId, CreatedDate DESC);
END
GO

IF OBJECT_ID(N'dbo.StorefrontCustomerCommunications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCustomerCommunications
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCustomerCommunications PRIMARY KEY DEFAULT NEWID(),
        CompanyId             UNIQUEIDENTIFIER NOT NULL,
        CustomerId            UNIQUEIDENTIFIER NOT NULL,
        CommunicationTypeCode TINYINT          NOT NULL,
        CommAddress           NVARCHAR(150)    NOT NULL,
        NormalizedAddress     NVARCHAR(150)    NOT NULL,
        IsConfirmed           BIT              NOT NULL CONSTRAINT DF_StorefrontCustomerCommunications_IsConfirmed DEFAULT 0,
        ConfirmedDate         DATETIME2        NULL,
        CanSendAdvert         BIT              NOT NULL CONSTRAINT DF_StorefrontCustomerCommunications_CanSendAdvert DEFAULT 0,
        CreatedDate           DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerCommunications_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate           DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerCommunications_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontCustomerCommunications_Address UNIQUE (CompanyId, CommunicationTypeCode, NormalizedAddress),
        CONSTRAINT CK_StorefrontCustomerCommunications_Type CHECK (CommunicationTypeCode IN (1, 2)),
        CONSTRAINT FK_StorefrontCustomerCommunications_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.StorefrontCustomers (Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_StorefrontCustomerCommunications_CustomerId ON dbo.StorefrontCustomerCommunications (CustomerId);
END
GO

IF OBJECT_ID(N'dbo.StorefrontCustomerAddresses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCustomerAddresses
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCustomerAddresses PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CustomerId         UNIQUEIDENTIFIER NOT NULL,
        AddressTypeCode    TINYINT          NOT NULL,
        Title              NVARCHAR(50)     NULL,
        RecipientFirstName NVARCHAR(100)    NOT NULL,
        RecipientLastName  NVARCHAR(100)    NOT NULL,
        RecipientPhone     NVARCHAR(20)     NULL,
        CountryCode        NVARCHAR(5)      NOT NULL CONSTRAINT DF_StorefrontCustomerAddresses_CountryCode DEFAULT N'TR',
        CityName           NVARCHAR(100)    NOT NULL,
        DistrictName       NVARCHAR(100)    NOT NULL,
        QuarterName        NVARCHAR(150)    NULL,
        Address            NVARCHAR(500)    NOT NULL,
        ZipCode            NVARCHAR(10)     NULL,
        AddressHash        CHAR(64)         NOT NULL,
        IsActive           BIT              NOT NULL CONSTRAINT DF_StorefrontCustomerAddresses_IsActive DEFAULT 1,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerAddresses_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerAddresses_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontCustomerAddresses_Type CHECK (AddressTypeCode IN (1, 2)),
        CONSTRAINT FK_StorefrontCustomerAddresses_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.StorefrontCustomers (Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_StorefrontCustomerAddresses_CustomerId ON dbo.StorefrontCustomerAddresses (CustomerId, AddressHash);
END
GO

IF OBJECT_ID(N'dbo.StorefrontCustomerDefaults', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCustomerDefaults
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCustomerDefaults PRIMARY KEY DEFAULT NEWID(),
        CustomerId            UNIQUEIDENTIFIER NOT NULL,
        ShippingAddressId     UNIQUEIDENTIFIER NULL,
        BillingAddressId      UNIQUEIDENTIFIER NULL,
        MobileCommunicationId UNIQUEIDENTIFIER NULL,
        EmailCommunicationId  UNIQUEIDENTIFIER NULL,
        CreatedDate           DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerDefaults_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate           DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerDefaults_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontCustomerDefaults_CustomerId UNIQUE (CustomerId),
        CONSTRAINT FK_StorefrontCustomerDefaults_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.StorefrontCustomers (Id) ON DELETE CASCADE,
        -- Varsayılan kayıtlara cascade verilmez (müşteri üzerinden iki cascade yolu oluşur); adres / iletişim silinmeden önce servis bu alanı boşaltır.
        CONSTRAINT FK_StorefrontCustomerDefaults_ShippingAddress FOREIGN KEY (ShippingAddressId) REFERENCES dbo.StorefrontCustomerAddresses (Id),
        CONSTRAINT FK_StorefrontCustomerDefaults_BillingAddress FOREIGN KEY (BillingAddressId) REFERENCES dbo.StorefrontCustomerAddresses (Id),
        CONSTRAINT FK_StorefrontCustomerDefaults_Mobile FOREIGN KEY (MobileCommunicationId) REFERENCES dbo.StorefrontCustomerCommunications (Id),
        CONSTRAINT FK_StorefrontCustomerDefaults_Email FOREIGN KEY (EmailCommunicationId) REFERENCES dbo.StorefrontCustomerCommunications (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.StorefrontCustomerSources', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCustomerSources
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCustomerSources PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        CustomerId         UNIQUEIDENTIFIER NOT NULL,
        SourceProvider     NVARCHAR(30)     NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ExternalCustomerId NVARCHAR(50)     NOT NULL,
        LastSyncedDate     DATETIME2        NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerSources_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerSources_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontCustomerSources_Customer UNIQUE (CustomerId, CompanyExtensionId),
        CONSTRAINT UQ_StorefrontCustomerSources_External UNIQUE (CompanyExtensionId, ExternalCustomerId),
        CONSTRAINT FK_StorefrontCustomerSources_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.StorefrontCustomers (Id) ON DELETE CASCADE,
        CONSTRAINT FK_StorefrontCustomerSources_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.StorefrontCustomerAddressSources', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCustomerAddressSources
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCustomerAddressSources PRIMARY KEY DEFAULT NEWID(),
        AddressId          UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ExternalAddressId  NVARCHAR(50)     NOT NULL,
        LastSyncedDate     DATETIME2        NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerAddressSources_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCustomerAddressSources_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontCustomerAddressSources UNIQUE (AddressId, CompanyExtensionId),
        CONSTRAINT FK_StorefrontCustomerAddressSources_Addresses FOREIGN KEY (AddressId) REFERENCES dbo.StorefrontCustomerAddresses (Id) ON DELETE CASCADE,
        CONSTRAINT FK_StorefrontCustomerAddressSources_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
END
GO

/* ══════════════════════════════════════════════════════════════════════════════
   Sohbet
   ══════════════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.StorefrontChatSessions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontChatSessions
    (
        Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontChatSessions PRIMARY KEY DEFAULT NEWID(),
        CompanyId        UNIQUEIDENTIFIER NOT NULL,
        WidgetId         UNIQUEIDENTIFIER NOT NULL,
        TokenHash        CHAR(64)         NOT NULL,
        CustomerId       UNIQUEIDENTIFIER NULL,
        Origin           NVARCHAR(200)    NULL,
        CreatedIp        NVARCHAR(45)     NULL,
        UserAgent        NVARCHAR(400)    NULL,
        MessageCount     INT              NOT NULL CONSTRAINT DF_StorefrontChatSessions_MessageCount DEFAULT 0,
        LastActivityDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatSessions_LastActivityDate DEFAULT SYSUTCDATETIME(),
        ExpireDate       DATETIME2        NOT NULL,
        CreatedDate      DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatSessions_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate      DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatSessions_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontChatSessions_TokenHash UNIQUE (TokenHash),
        CONSTRAINT FK_StorefrontChatSessions_Widgets FOREIGN KEY (WidgetId) REFERENCES dbo.StorefrontWidgets (Id),
        CONSTRAINT FK_StorefrontChatSessions_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.StorefrontCustomers (Id)
    );
    CREATE INDEX IX_StorefrontChatSessions_Company ON dbo.StorefrontChatSessions (CompanyId, LastActivityDate DESC);
END
GO

IF OBJECT_ID(N'dbo.StorefrontChatMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontChatMessages
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontChatMessages PRIMARY KEY DEFAULT NEWID(),
        SessionId   UNIQUEIDENTIFIER NOT NULL,
        RoleCode    TINYINT          NOT NULL,
        Content     NVARCHAR(4000)   NOT NULL,
        CardsJson   NVARCHAR(MAX)    NULL,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatMessages_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatMessages_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontChatMessages_Role CHECK (RoleCode IN (1, 2)),
        CONSTRAINT FK_StorefrontChatMessages_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_StorefrontChatMessages_Session ON dbo.StorefrontChatMessages (SessionId, CreatedDate);
END
GO

/* ══════════════════════════════════════════════════════════════════════════════
   Sepet ve sipariş
   ══════════════════════════════════════════════════════════════════════════════ */

IF OBJECT_ID(N'dbo.StorefrontCarts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCarts
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCarts PRIMARY KEY DEFAULT NEWID(),
        CompanyId    UNIQUEIDENTIFIER NOT NULL,
        SessionId    UNIQUEIDENTIFIER NOT NULL,
        CustomerId   UNIQUEIDENTIFIER NULL,
        StatusCode   TINYINT          NOT NULL CONSTRAINT DF_StorefrontCarts_StatusCode DEFAULT 1,
        CurrencyCode NVARCHAR(3)      NOT NULL CONSTRAINT DF_StorefrontCarts_CurrencyCode DEFAULT N'TRY',
        CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCarts_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCarts_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontCarts_Status CHECK (StatusCode IN (1, 2, 3)),
        CONSTRAINT FK_StorefrontCarts_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id),
        CONSTRAINT FK_StorefrontCarts_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.StorefrontCustomers (Id)
    );
END
GO

-- Oturum başına tek açık sepet (1 = açık). Tablodan ayrı kontrol edilir: tablo var olup indeks eksik kalmışsa da kurulur.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_StorefrontCarts_OpenSession' AND object_id = OBJECT_ID(N'dbo.StorefrontCarts'))
    CREATE UNIQUE INDEX UQ_StorefrontCarts_OpenSession ON dbo.StorefrontCarts (SessionId) WHERE StatusCode = 1;
GO

IF OBJECT_ID(N'dbo.StorefrontCartLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCartLines
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCartLines PRIMARY KEY DEFAULT NEWID(),
        CartId             UNIQUEIDENTIFIER NOT NULL,
        ExternalProductId  NVARCHAR(50)     NOT NULL,
        ExternalVariantId  NVARCHAR(50)     NOT NULL,
        Barcode            NVARCHAR(50)     NULL,
        StockCode          NVARCHAR(100)    NULL,
        ProductName        NVARCHAR(300)    NOT NULL,
        VariantDescription NVARCHAR(200)    NULL,
        ImageUrl           NVARCHAR(500)    NULL,
        ProductUrl         NVARCHAR(500)    NULL,
        Quantity           INT              NOT NULL,
        UnitPrice          DECIMAL(18, 2)   NOT NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCartLines_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCartLines_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontCartLines_Variant UNIQUE (CartId, ExternalVariantId),
        CONSTRAINT CK_StorefrontCartLines_Quantity CHECK (Quantity > 0),
        CONSTRAINT FK_StorefrontCartLines_Carts FOREIGN KEY (CartId) REFERENCES dbo.StorefrontCarts (Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.StorefrontOrders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontOrders
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontOrders PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId  UNIQUEIDENTIFIER NOT NULL,
        SessionId           UNIQUEIDENTIFIER NOT NULL,
        CartId              UNIQUEIDENTIFIER NOT NULL,
        CustomerId          UNIQUEIDENTIFIER NOT NULL,
        PaymentMethodCode   NVARCHAR(30)     NOT NULL,
        ShippingAddressId   UNIQUEIDENTIFIER NOT NULL,
        BillingAddressId    UNIQUEIDENTIFIER NOT NULL,
        CurrencyCode        NVARCHAR(3)      NOT NULL CONSTRAINT DF_StorefrontOrders_CurrencyCode DEFAULT N'TRY',
        ProductTotal        DECIMAL(18, 2)   NOT NULL,
        ShippingTotal       DECIMAL(18, 2)   NOT NULL CONSTRAINT DF_StorefrontOrders_ShippingTotal DEFAULT 0,
        GrandTotal          DECIMAL(18, 2)   NOT NULL,
        StatusCode          TINYINT          NOT NULL CONSTRAINT DF_StorefrontOrders_StatusCode DEFAULT 1,
        ExternalOrderId     NVARCHAR(50)     NULL,
        ExternalOrderNumber NVARCHAR(50)     NULL,
        ErrorMessage        NVARCHAR(1000)   NULL,
        SentDate            DATETIME2        NULL,
        IdempotencyKey      NVARCHAR(64)     NOT NULL,
        CustomerNote        NVARCHAR(500)    NULL,
        CreatedIp           NVARCHAR(45)     NULL,
        CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontOrders_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontOrders_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_StorefrontOrders_IdempotencyKey UNIQUE (IdempotencyKey),
        CONSTRAINT UQ_StorefrontOrders_CartId UNIQUE (CartId),
        CONSTRAINT CK_StorefrontOrders_Status CHECK (StatusCode IN (1, 2, 3)),
        CONSTRAINT FK_StorefrontOrders_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id),
        CONSTRAINT FK_StorefrontOrders_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id),
        CONSTRAINT FK_StorefrontOrders_Carts FOREIGN KEY (CartId) REFERENCES dbo.StorefrontCarts (Id),
        CONSTRAINT FK_StorefrontOrders_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.StorefrontCustomers (Id),
        CONSTRAINT FK_StorefrontOrders_PaymentMethods FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.StorefrontPaymentMethods (Code),
        CONSTRAINT FK_StorefrontOrders_ShippingAddress FOREIGN KEY (ShippingAddressId) REFERENCES dbo.StorefrontCustomerAddresses (Id),
        CONSTRAINT FK_StorefrontOrders_BillingAddress FOREIGN KEY (BillingAddressId) REFERENCES dbo.StorefrontCustomerAddresses (Id)
    );
    CREATE INDEX IX_StorefrontOrders_Company ON dbo.StorefrontOrders (CompanyId, CreatedDate DESC);
END
GO

IF OBJECT_ID(N'dbo.StorefrontOrderLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontOrderLines
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontOrderLines PRIMARY KEY DEFAULT NEWID(),
        OrderId            UNIQUEIDENTIFIER NOT NULL,
        ExternalProductId  NVARCHAR(50)     NOT NULL,
        ExternalVariantId  NVARCHAR(50)     NOT NULL,
        Barcode            NVARCHAR(50)     NULL,
        StockCode          NVARCHAR(100)    NULL,
        ProductName        NVARCHAR(300)    NOT NULL,
        VariantDescription NVARCHAR(200)    NULL,
        Quantity           INT              NOT NULL,
        UnitPrice          DECIMAL(18, 2)   NOT NULL,
        VatRate            DECIMAL(5, 2)    NOT NULL CONSTRAINT DF_StorefrontOrderLines_VatRate DEFAULT 0,
        LineTotal          DECIMAL(18, 2)   NOT NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontOrderLines_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontOrderLines_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontOrderLines_Quantity CHECK (Quantity > 0),
        CONSTRAINT FK_StorefrontOrderLines_Orders FOREIGN KEY (OrderId) REFERENCES dbo.StorefrontOrders (Id) ON DELETE CASCADE
    );
END
GO
