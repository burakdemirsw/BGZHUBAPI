/*
    Pazaryeri müşteri soruları (Trendyol, Hepsiburada ...) ve şirket bazlı senkron takibi.

    dbo.MarketplaceQuestionStatuses         normalize durum kodları (WAITING, ANSWERED ...)
    dbo.MarketplaceQuestionStatusMappings   sağlayıcının ham durumu → normalize kod (yeni durum = yeni satır, kod değişmez)
    dbo.MarketplaceQuestions                sorular; şirket + pazaryeri CompanyExtensionId ile bağlanır, ham JSON saklanmaz (PayloadHash)
    dbo.MarketplaceQuestionAnswers          cevaplar (sağlayıcıdan gelen veya sistemden verilen)
    dbo.MarketplaceQuestionSyncStates       şirket + pazaryeri bazında senkron: açık/kapalı, aralık, kaldığı yer, son hata, kilit

    Önkoşul: dbo.Companies, dbo.Users, dbo.CompanyExtensions, dbo.ExtensionDefinitions.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

-- 1) Normalize durumlar
IF OBJECT_ID(N'dbo.MarketplaceQuestionStatuses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionStatuses
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionStatuses PRIMARY KEY DEFAULT NEWID(),
        Code        NVARCHAR(30)     NOT NULL,
        Name        NVARCHAR(100)    NOT NULL,
        IsOpen      BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionStatuses_IsOpen DEFAULT 0,
        SortOrder   INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionStatuses_SortOrder DEFAULT 0,
        IsActive    BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionStatuses_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionStatuses_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionStatuses_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestionStatuses_Code UNIQUE (Code)
    );
END
GO

MERGE dbo.MarketplaceQuestionStatuses AS target
USING (VALUES
    (N'WAITING',  N'Cevap Bekliyor', 1, 10),
    (N'ANSWERED', N'Cevaplandı',     0, 20),
    (N'REJECTED', N'Reddedildi',     0, 30),
    (N'REPORTED', N'Şikayet Edildi', 0, 40),
    (N'CLOSED',   N'Süresi Doldu',   0, 50)
) AS source (Code, Name, IsOpen, SortOrder)
ON target.Code = source.Code
WHEN NOT MATCHED THEN
    INSERT (Id, Code, Name, IsOpen, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.Code, source.Name, source.IsOpen, source.SortOrder, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

-- 2) Ham durum eşlemeleri
IF OBJECT_ID(N'dbo.MarketplaceQuestionStatusMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionStatusMappings
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionStatusMappings PRIMARY KEY DEFAULT NEWID(),
        ExtensionId  UNIQUEIDENTIFIER NOT NULL,
        SourceStatus NVARCHAR(50)     NOT NULL,
        StatusCode   NVARCHAR(30)     NOT NULL,
        CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionStatusMappings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionStatusMappings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestionStatusMappings_Extension_SourceStatus UNIQUE (ExtensionId, SourceStatus),
        CONSTRAINT FK_MarketplaceQuestionStatusMappings_ExtensionDefinitions FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions (Id) ON DELETE CASCADE,
        CONSTRAINT FK_MarketplaceQuestionStatusMappings_Statuses FOREIGN KEY (StatusCode) REFERENCES dbo.MarketplaceQuestionStatuses (Code)
    );
END
GO

-- Hepsiburada soru durumunu sayısal (1-4) döner; yanıt şeması belgelenmediği için enum adları da eşlenir.
MERGE dbo.MarketplaceQuestionStatusMappings AS target
USING (
    SELECT d.Id AS ExtensionId, v.SourceStatus, v.StatusCode
    FROM (VALUES
        (N'trendyol',    N'WAITING_FOR_ANSWER', N'WAITING'),
        (N'trendyol',    N'ANSWERED',           N'ANSWERED'),
        (N'trendyol',    N'REJECTED',           N'REJECTED'),
        (N'trendyol',    N'REPORTED',           N'REPORTED'),
        (N'trendyol',    N'UNANSWERED',         N'CLOSED'),
        (N'hepsiburada', N'1',                  N'WAITING'),
        (N'hepsiburada', N'2',                  N'ANSWERED'),
        (N'hepsiburada', N'3',                  N'REPORTED'),
        (N'hepsiburada', N'4',                  N'CLOSED'),
        (N'hepsiburada', N'WaitingForAnswer',   N'WAITING'),
        (N'hepsiburada', N'Answered',           N'ANSWERED'),
        (N'hepsiburada', N'Rejected',           N'REPORTED'),
        (N'hepsiburada', N'AutoClosed',         N'CLOSED')
    ) AS v (ExtensionCode, SourceStatus, StatusCode)
    INNER JOIN dbo.ExtensionDefinitions d ON d.Code = v.ExtensionCode
) AS source
ON target.ExtensionId = source.ExtensionId AND target.SourceStatus = source.SourceStatus
WHEN NOT MATCHED THEN
    INSERT (Id, ExtensionId, SourceStatus, StatusCode, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.ExtensionId, source.SourceStatus, source.StatusCode, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

-- 3) Sorular
IF OBJECT_ID(N'dbo.MarketplaceQuestions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestions
    (
        Id                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestions PRIMARY KEY DEFAULT NEWID(),
        CompanyId              UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId     UNIQUEIDENTIFIER NOT NULL,
        ExternalQuestionId     NVARCHAR(100)    NOT NULL,
        QuestionText           NVARCHAR(MAX)    NOT NULL,
        Subject                NVARCHAR(250)    NULL,
        StatusCode             NVARCHAR(30)     NULL,      -- eşlenemeyen ham durumda NULL; ham değer SourceStatus'ta
        SourceStatus           NVARCHAR(50)     NULL,
        CustomerName           NVARCHAR(200)    NULL,      -- pazaryeri müşterisi; bu veritabanında karşılığı yoktur
        ExternalCustomerId     NVARCHAR(100)    NULL,
        ProductName            NVARCHAR(500)    NULL,
        ProductCode            NVARCHAR(100)    NULL,
        Barcode                NVARCHAR(100)    NULL,
        ProductUrl             NVARCHAR(1000)   NULL,
        ImageUrl               NVARCHAR(1000)   NULL,
        OrderNumber            NVARCHAR(100)    NULL,
        IsPublic               BIT              NULL,
        QuestionDate           DATETIME2        NOT NULL,
        ExpireDate             DATETIME2        NULL,      -- cevaplama için son tarih (Hepsiburada expireDate)
        SourceLastModifiedDate DATETIME2        NULL,
        PayloadHash            NVARCHAR(64)     NOT NULL,  -- SHA-256; değişmeyen soru tekrar yazılmaz
        LastSyncedDate         DATETIME2        NOT NULL,
        CreatedDate            DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestions_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate            DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestions_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestions_CompanyExtension_ExternalId UNIQUE (CompanyExtensionId, ExternalQuestionId),
        CONSTRAINT FK_MarketplaceQuestions_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_MarketplaceQuestions_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id),
        CONSTRAINT FK_MarketplaceQuestions_Statuses FOREIGN KEY (StatusCode) REFERENCES dbo.MarketplaceQuestionStatuses (Code)
    );

    CREATE INDEX IX_MarketplaceQuestions_Company_QuestionDate ON dbo.MarketplaceQuestions (CompanyId, QuestionDate DESC);
    CREATE INDEX IX_MarketplaceQuestions_CompanyExtension_Status ON dbo.MarketplaceQuestions (CompanyExtensionId, StatusCode);
END
GO

-- 4) Cevaplar
IF OBJECT_ID(N'dbo.MarketplaceQuestionAnswers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionAnswers
    (
        Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionAnswers PRIMARY KEY DEFAULT NEWID(),
        QuestionId       UNIQUEIDENTIFIER NOT NULL,
        ExternalAnswerId NVARCHAR(100)    NULL,
        AnswerText       NVARCHAR(MAX)    NOT NULL,
        AnswerDate       DATETIME2        NULL,
        IsRejected       BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAnswers_IsRejected DEFAULT 0,
        RejectReason     NVARCHAR(1000)   NULL,
        AnsweredByUserId UNIQUEIDENTIFIER NULL,            -- sistemden verilen cevapta cevaplayan; pazaryerinden gelende NULL
        CreatedDate      DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAnswers_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate      DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAnswers_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_MarketplaceQuestionAnswers_Questions FOREIGN KEY (QuestionId) REFERENCES dbo.MarketplaceQuestions (Id) ON DELETE CASCADE,
        CONSTRAINT FK_MarketplaceQuestionAnswers_Users FOREIGN KEY (AnsweredByUserId) REFERENCES dbo.Users (Id)
    );

    CREATE INDEX IX_MarketplaceQuestionAnswers_QuestionId ON dbo.MarketplaceQuestionAnswers (QuestionId);
END
GO

-- 5) Şirket + pazaryeri bazında senkron takibi
IF OBJECT_ID(N'dbo.MarketplaceQuestionSyncStates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionSyncStates
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionSyncStates PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId      UNIQUEIDENTIFIER NOT NULL,
        IsEnabled               BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_IsEnabled DEFAULT 1,
        SyncIntervalMinutes     INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_SyncIntervalMinutes DEFAULT 15,
        LastSyncedDate          DATETIME2        NULL,      -- kaldığı yer; pencere başı = bu değer − örtüşme
        LastRunDate             DATETIME2        NULL,
        NextRunDate             DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_NextRunDate DEFAULT SYSUTCDATETIME(),
        LastRunStatus           TINYINT          NULL,      -- 1 başarılı, 2 hatalı
        LastErrorMessage        NVARCHAR(2000)   NULL,
        LastFetchedCount        INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_LastFetchedCount DEFAULT 0,
        LastCreatedCount        INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_LastCreatedCount DEFAULT 0,
        LastUpdatedCount        INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_LastUpdatedCount DEFAULT 0,
        ConsecutiveFailureCount INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_ConsecutiveFailureCount DEFAULT 0,
        LockedUntil             DATETIME2        NULL,      -- taramayı alan örneğin kilidi; süresi dolunca düşer
        CreatedDate             DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate             DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionSyncStates_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_MarketplaceQuestionSyncStates_CompanyExtensionId UNIQUE (CompanyExtensionId),
        CONSTRAINT FK_MarketplaceQuestionSyncStates_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_MarketplaceQuestionSyncStates_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_MarketplaceQuestionSyncStates_Due ON dbo.MarketplaceQuestionSyncStates (IsEnabled, NextRunDate);
END
GO
