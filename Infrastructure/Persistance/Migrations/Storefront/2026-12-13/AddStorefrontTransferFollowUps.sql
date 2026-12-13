/*
    E-Ticaret AI Asistanı — havale takibi (sohbetten havale / EFT ile verilen siparişin ödemesi).

      dbo.StorefrontTransferFollowUps   ödemesi beklenen sipariş (sipariş başına tek kayıt)
                                        StatusCode: 1 ödeme bekleniyor, 2 ödendi, 3 kapandı (iptal edildi ya da süresi doldu)
                                        TransferNoticeDate: müşteri sitede havale bildirimi yaptı; hatırlatma gönderilmez
      dbo.StorefrontWidgets             IsTransferFollowUpEnabled (varsayılan kapalı), IsTransferSmsEnabled (sohbete yazılan
                                        mesaj SMS ile de gitsin), TransferReminderHours (kaç saat sonra hatırlatılsın)

    Var olan siparişler takibe alınmaz; yalnız ayar açıldıktan sonra verilenler izlenir.
    Önkoşul: CreateStorefrontTables.sql, AddStorefrontStockAlerts.sql. API'den önce çalıştırılır; eski API'yi etkilemez.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTransferFollowUpEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsTransferFollowUpEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsTransferFollowUpEnabled DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTransferSmsEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsTransferSmsEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsTransferSmsEnabled DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'TransferReminderHours') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD TransferReminderHours INT NOT NULL CONSTRAINT DF_StorefrontWidgets_TransferReminderHours DEFAULT 24;
GO

IF OBJECT_ID(N'dbo.StorefrontTransferFollowUps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontTransferFollowUps
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontTransferFollowUps PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId  UNIQUEIDENTIFIER NOT NULL,
        OrderId             UNIQUEIDENTIFIER NOT NULL,
        SessionId           UNIQUEIDENTIFIER NOT NULL,
        StatusCode          TINYINT          NOT NULL CONSTRAINT DF_StorefrontTransferFollowUps_StatusCode DEFAULT 1,
        NextCheckDate       DATETIME2        NOT NULL,
        TransferNoticeDate  DATETIME2        NULL,
        ReminderDate        DATETIME2        NULL,
        PaidDate            DATETIME2        NULL,
        ErrorMessage        NVARCHAR(500)    NULL,
        ExpireDate          DATETIME2        NOT NULL,
        CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontTransferFollowUps_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontTransferFollowUps_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontTransferFollowUps_Status CHECK (StatusCode BETWEEN 1 AND 3),
        CONSTRAINT FK_StorefrontTransferFollowUps_Orders FOREIGN KEY (OrderId) REFERENCES dbo.StorefrontOrders (Id),
        CONSTRAINT FK_StorefrontTransferFollowUps_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id)
    );
    CREATE UNIQUE INDEX UX_StorefrontTransferFollowUps_Order ON dbo.StorefrontTransferFollowUps (OrderId);
    CREATE INDEX IX_StorefrontTransferFollowUps_Due ON dbo.StorefrontTransferFollowUps (NextCheckDate) WHERE StatusCode = 1;
END
GO
