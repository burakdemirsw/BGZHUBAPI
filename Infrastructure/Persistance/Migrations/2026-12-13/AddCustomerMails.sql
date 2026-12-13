/*
    Müşteri mailleri: şablonlar, toplu gönderim, gönderim kuyruğu ve listeden çıkanlar.

    dbo.MailTemplates     Panelde değiştirilen hazır şablon (Code dolu) ya da eklenen şablon (Code boş). Hazır metinler
                          koddadır (MailTemplateCatalog); tablo boşken de mailler gider.
    dbo.MailCampaigns     Müşteri Mailleri ekranından yapılan toplu gönderim. Status: DRAFT | SCHEDULED | SENDING | SENT | CANCELLED.
    dbo.MailDeliveries    Kişi başına mail: hem kuyruk hem geçmiş. Status: PENDING | SENDING | SENT | FAILED | SKIPPED.
                          DedupKey aynı haberin aynı kişiye iki kez yazılmasını engeller.
    dbo.MailUnsubscribes  Duyuru ve tanıtım maili istemeyen adresler (küçük harfle).

    Menü: /admin/customer-mails (Müşteri Mailleri), Mail Ayarları'nın altında; yalnız Sistem Yöneticisi.

    Tarihler UTC'dir. Yalnız ekleme yapar. API'den önce çalıştırılır. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.MailTemplates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MailTemplates
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MailTemplates PRIMARY KEY,
        Code        NVARCHAR(40)     NULL,
        Name        NVARCHAR(150)    NOT NULL,
        Category    NVARCHAR(20)     NOT NULL,
        Subject     NVARCHAR(200)    NOT NULL,
        Heading     NVARCHAR(200)    NOT NULL,
        Body        NVARCHAR(MAX)    NOT NULL,
        ImageUrl    NVARCHAR(500)    NULL,
        ButtonText  NVARCHAR(60)     NULL,
        ButtonUrl   NVARCHAR(500)    NULL,
        IsActive    BIT              NOT NULL CONSTRAINT DF_MailTemplates_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL,
        UpdatedDate DATETIME2        NOT NULL
    );
    CREATE UNIQUE INDEX UX_MailTemplates_Code ON dbo.MailTemplates (Code) WHERE Code IS NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.MailCampaigns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MailCampaigns
    (
        Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MailCampaigns PRIMARY KEY,
        Name          NVARCHAR(150)    NOT NULL,
        Category      NVARCHAR(20)     NOT NULL,
        Subject       NVARCHAR(200)    NOT NULL,
        Heading       NVARCHAR(200)    NOT NULL,
        Body          NVARCHAR(MAX)    NOT NULL,
        ImageUrl      NVARCHAR(500)    NULL,
        ButtonText    NVARCHAR(60)     NULL,
        ButtonUrl     NVARCHAR(500)    NULL,
        AudienceCode  NVARCHAR(20)     NOT NULL,
        PlanId        UNIQUEIDENTIFIER NULL,
        CompanyIds    NVARCHAR(MAX)    NULL,
        IsAllUsers    BIT              NOT NULL,
        Status        NVARCHAR(20)     NOT NULL,
        ScheduledDate DATETIME2        NULL,
        StartedDate   DATETIME2        NULL,
        CompletedDate DATETIME2        NULL,
        CreatedUserId UNIQUEIDENTIFIER NOT NULL,
        CreatedDate   DATETIME2        NOT NULL,
        UpdatedDate   DATETIME2        NOT NULL
    );
    CREATE INDEX IX_MailCampaigns_Status ON dbo.MailCampaigns (Status, ScheduledDate);
END
GO

IF OBJECT_ID(N'dbo.MailDeliveries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MailDeliveries
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MailDeliveries PRIMARY KEY,
        CampaignId      UNIQUEIDENTIFIER NULL CONSTRAINT FK_MailDeliveries_Campaign REFERENCES dbo.MailCampaigns (Id),
        TemplateCode    NVARCHAR(40)     NULL,
        Category        NVARCHAR(20)     NOT NULL,
        -- Şirket ya da kullanıcı silinebilsin diye yabancı anahtar yok
        CompanyId       UNIQUEIDENTIFIER NULL,
        UserId          UNIQUEIDENTIFIER NULL,
        Email           NVARCHAR(320)    NOT NULL,
        RecipientName   NVARCHAR(200)    NULL,
        Subject         NVARCHAR(500)    NOT NULL,
        HtmlBody        NVARCHAR(MAX)    NULL,
        Status          NVARCHAR(20)     NOT NULL,
        AttemptCount    INT              NOT NULL,
        NextAttemptDate DATETIME2        NOT NULL,
        SentDate        DATETIME2        NULL,
        ErrorMessage    NVARCHAR(500)    NULL,
        DedupKey        NVARCHAR(150)    NULL,
        CreatedDate     DATETIME2        NOT NULL,
        UpdatedDate     DATETIME2        NOT NULL
    );
    CREATE UNIQUE INDEX UX_MailDeliveries_DedupKey ON dbo.MailDeliveries (DedupKey) WHERE DedupKey IS NOT NULL;
    CREATE INDEX IX_MailDeliveries_Queue ON dbo.MailDeliveries (Status, NextAttemptDate) INCLUDE (CampaignId, CreatedDate, SentDate);
    CREATE INDEX IX_MailDeliveries_Campaign ON dbo.MailDeliveries (CampaignId, Status);
    CREATE INDEX IX_MailDeliveries_Company ON dbo.MailDeliveries (CompanyId, TemplateCode);
    CREATE INDEX IX_MailDeliveries_Created ON dbo.MailDeliveries (CreatedDate);
END
GO

IF OBJECT_ID(N'dbo.MailUnsubscribes', N'U') IS NULL
    CREATE TABLE dbo.MailUnsubscribes
    (
        Email       NVARCHAR(320) NOT NULL CONSTRAINT PK_MailUnsubscribes PRIMARY KEY,
        CreatedDate DATETIME2     NOT NULL
    );
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @parentId UNIQUEIDENTIFIER, @order INT;
SELECT TOP 1 @parentId = ParentId, @order = OrderIndex + 1 FROM dbo.Menus WHERE Url = N'/admin/mail-settings' AND ParentId IS NOT NULL;
IF @parentId IS NULL
    THROW 50001, N'Mail Ayarları menüsü bulunamadı.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url = N'/admin/customer-mails')
BEGIN
    UPDATE dbo.Menus SET OrderIndex = OrderIndex + 1, UpdatedDate = @now WHERE ParentId = @parentId AND OrderIndex >= @order;
    INSERT INTO dbo.Menus (Id, ParentId, Name, Description, Url, Icon, OrderIndex, ColorCode, IsBlocked, IsInvisible, CreatedDate, UpdatedDate, IsTitle)
    VALUES (NEWID(), @parentId, N'Müşteri Mailleri', N'Müşterilere duyuru ve tanıtım maili, mail şablonları ve gönderim geçmişi',
            N'/admin/customer-mails', N'fa-solid fa-envelope-open-text', @order, NULL, 0, 0, @now, @now, 0);
END

INSERT INTO dbo.RoleMenus (Id, RoleId, MenuId, IsBlocked, CreatedDate, UpdatedDate)
SELECT NEWID(), r.Id, m.Id, 0, @now, @now
FROM dbo.Roles r
JOIN dbo.Menus m ON m.Url = N'/admin/customer-mails'
WHERE r.RoleDescription = N'Sistem Yöneticisi'
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenus x WHERE x.RoleId = r.Id AND x.MenuId = m.Id);

COMMIT TRANSACTION;
GO
