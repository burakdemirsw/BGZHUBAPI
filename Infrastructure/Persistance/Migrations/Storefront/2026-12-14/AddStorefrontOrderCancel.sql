/*
    E-Ticaret AI Asistanı — müşterinin siparişini sohbetten iptal etmesi (telefon SMS koduyla doğrulanır).

      dbo.StorefrontWidgets       IsOrderCancelEnabled (varsayılan kapalı; yalnız IsOrderStatusEnabled açıkken çalışır),
                                  OrderCancelMode: cancel (hemen iptal, varsayılan) / request (iptal talebi),
                                  OrderCancelLimit: preparation (hazırlanana kadar, varsayılan) / shipping (kargoya verilene kadar)
      dbo.StorefrontChatSessions  PhoneVerifiedDate: telefonun SMS koduyla doğrulandığı an (UTC). İptal yeni doğrulama ister;
                                  daha önce doğrulanmış oturumlarda boş kalır, iptalde yeniden kod istenir.

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontOrderCancel.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan asistan ayarlarını ve sohbetleri okuyamaz. GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql, AddStorefrontCheckout.sql, AddStorefrontOrderStatus.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsOrderCancelEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsOrderCancelEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsOrderCancelEnabled DEFAULT 0;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OrderCancelMode') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD OrderCancelMode NVARCHAR(20) NOT NULL
        CONSTRAINT DF_StorefrontWidgets_OrderCancelMode DEFAULT N'cancel';

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OrderCancelLimit') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD OrderCancelLimit NVARCHAR(20) NOT NULL
        CONSTRAINT DF_StorefrontWidgets_OrderCancelLimit DEFAULT N'preparation';

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'PhoneVerifiedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD PhoneVerifiedDate DATETIME2 NULL;
