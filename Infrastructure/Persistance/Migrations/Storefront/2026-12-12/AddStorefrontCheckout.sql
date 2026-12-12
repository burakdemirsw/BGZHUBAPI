/*
    Site Chatbotu (Storefront) — 3. aşama: sohbette sipariş tamamlama.

      dbo.StorefrontCarts          + ShippingAddressId / BillingAddressId: sohbette girilen teslimat / fatura adresi
                                   + PaymentMethodCode: seçilen ödeme yöntemi (bank_transfer, cod_cash, cod_card)
                                   Sipariş onaylanınca bu değerler StorefrontOrders'a kopyalanır.
      dbo.StorefrontChatSessions   + telefon doğrulaması (widget ayarı açıksa): gönderilen kodun SHA-256 özeti, kodun
                                   gönderildiği numara, son geçerlilik, deneme ve gönderim sayısı; doğrulanan numara
                                   VerifiedPhone'a yazılır. Kodun kendisi saklanmaz.

    Önkoşul: CreateStorefrontTables.sql.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontCarts', N'ShippingAddressId') IS NULL
    ALTER TABLE dbo.StorefrontCarts ADD ShippingAddressId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StorefrontCarts', N'BillingAddressId') IS NULL
    ALTER TABLE dbo.StorefrontCarts ADD BillingAddressId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StorefrontCarts', N'PaymentMethodCode') IS NULL
    ALTER TABLE dbo.StorefrontCarts ADD PaymentMethodCode NVARCHAR(30) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StorefrontCarts_ShippingAddress')
    ALTER TABLE dbo.StorefrontCarts ADD CONSTRAINT FK_StorefrontCarts_ShippingAddress
        FOREIGN KEY (ShippingAddressId) REFERENCES dbo.StorefrontCustomerAddresses (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StorefrontCarts_BillingAddress')
    ALTER TABLE dbo.StorefrontCarts ADD CONSTRAINT FK_StorefrontCarts_BillingAddress
        FOREIGN KEY (BillingAddressId) REFERENCES dbo.StorefrontCustomerAddresses (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StorefrontCarts_PaymentMethod')
    ALTER TABLE dbo.StorefrontCarts ADD CONSTRAINT FK_StorefrontCarts_PaymentMethod
        FOREIGN KEY (PaymentMethodCode) REFERENCES dbo.StorefrontPaymentMethods (Code);
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'VerifiedPhone') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD VerifiedPhone NVARCHAR(20) NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'PhoneCodeHash') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD PhoneCodeHash CHAR(64) NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'PhoneCodePhone') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD PhoneCodePhone NVARCHAR(20) NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'PhoneCodeExpireDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD PhoneCodeExpireDate DATETIME2 NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'PhoneCodeAttemptCount') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD PhoneCodeAttemptCount INT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_PhoneCodeAttemptCount DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'PhoneCodeSentCount') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD PhoneCodeSentCount INT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_PhoneCodeSentCount DEFAULT 0;
GO
