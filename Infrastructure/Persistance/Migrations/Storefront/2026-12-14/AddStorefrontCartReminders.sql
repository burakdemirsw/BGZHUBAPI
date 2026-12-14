/*
    E-Ticaret AI Asistanı — yarım kalan sepet hatırlatması (sohbette doldurulup siparişe dönmeyen sepete SMS).

      dbo.StorefrontWidgets         IsCartReminderEnabled (varsayılan kapalı), CartReminderHours (kaç saat sonra).
      dbo.StorefrontChatSessions    AdvertSmsPhone / AdvertSmsConsentDate: ziyaretçinin kampanya ve hatırlatma SMS'ine izin
                                    verdiği numara ve tarihi (UTC). Boşsa hatırlatma gitmez.
      dbo.StorefrontCartReminders   gönderilen hatırlatmalar (sepet başına tek kayıt)
                                    StatusCode: 1 gönderiliyor, 2 gitti, 3 gönderilemedi, 4 gönderilmedi (ürün kalmadı,
                                    müşteri sipariş verdi)
                                    CodeHash: SMS'teki bağlantının kodu; kodun kendisi saklanmaz.

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontCartReminders.Tables.sql,
    AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan sohbetleri okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i
    biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql, AddStorefrontStockAlerts.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsCartReminderEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsCartReminderEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsCartReminderEnabled DEFAULT 0;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'CartReminderHours') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD CartReminderHours INT NOT NULL CONSTRAINT DF_StorefrontWidgets_CartReminderHours DEFAULT 3;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'AdvertSmsPhone') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD AdvertSmsPhone NVARCHAR(20) NULL;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'AdvertSmsConsentDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD AdvertSmsConsentDate DATETIME2 NULL;

IF OBJECT_ID(N'dbo.StorefrontCartReminders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontCartReminders
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontCartReminders PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        CartId              UNIQUEIDENTIFIER NOT NULL,
        SessionId           UNIQUEIDENTIFIER NOT NULL,
        Phone               NVARCHAR(20)     NOT NULL,
        StatusCode          TINYINT          NOT NULL CONSTRAINT DF_StorefrontCartReminders_StatusCode DEFAULT 1,
        CodeHash            CHAR(64)         NULL,
        SentDate            DATETIME2        NULL,
        OpenedDate          DATETIME2        NULL,
        ResumedSessionId    UNIQUEIDENTIFIER NULL,
        ErrorMessage        NVARCHAR(500)    NULL,
        ExpireDate          DATETIME2        NOT NULL,
        CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCartReminders_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontCartReminders_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontCartReminders_Status CHECK (StatusCode BETWEEN 1 AND 4),
        CONSTRAINT FK_StorefrontCartReminders_Carts FOREIGN KEY (CartId) REFERENCES dbo.StorefrontCarts (Id),
        CONSTRAINT FK_StorefrontCartReminders_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id)
    );
    CREATE UNIQUE INDEX UX_StorefrontCartReminders_Cart ON dbo.StorefrontCartReminders (CartId);
    CREATE INDEX IX_StorefrontCartReminders_Phone ON dbo.StorefrontCartReminders (CompanyId, Phone, CreatedDate);
    CREATE INDEX IX_StorefrontCartReminders_Code ON dbo.StorefrontCartReminders (CodeHash) WHERE CodeHash IS NOT NULL;
END
