/*
    Mesaj Merkezi (Inbox) — bütün kanalların ortak gelen kutusu.

      dbo.InboxChannels            firmanın mesaj aldığı hesap (bir Trendyol mağazası, bir web sitesi…). Aynı kanaldan birden
                                   çok hesap ayrı satırdır
      dbo.InboxContacts            yazan kişi
      dbo.InboxContactIdentities   kişinin bir kanaldaki hesabı
      dbo.InboxConversations       konuşma: pazaryerinde soru, sitede sohbet oturumu. Id kaynak kaydın kimliğidir
      dbo.InboxMessages            konuşmanın mesajları. Id kaynak mesajın / cevabın kimliğidir
      dbo.InboxSyncStates          kaynakların nereye kadar aktarıldığı (INBOX_SYNC işi)

    Pazaryeri soruları ve site sohbetleri kendi tablolarında kalır; buradaki satırlar onlardan üretilir. Geçmiş kayıtlar
    API çalışınca INBOX_SYNC işiyle kendiliğinden aktarılır, script veri taşımaz. Tablolar boşaltılırsa iş baştan aktarır
    (InboxSyncStates de boşaltılmalıdır); yalnız pazaryeri sorularındaki atama / arşiv / sabitleme kaybolur.

    Kaynak tablolara iki dizin eklenir: iş "şu tarihten sonra değişenler"i her dakika okur.

    API'den ÖNCE çalıştırılır. İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.InboxChannels', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InboxChannels
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InboxChannels PRIMARY KEY,
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        SourceCode         NVARCHAR(30)     NOT NULL,
        ChannelCode        NVARCHAR(30)     NOT NULL,
        CompanyExtensionId UNIQUEIDENTIFIER NULL,
        ExternalAccountId  NVARCHAR(100)    NOT NULL,
        DisplayName        NVARCHAR(150)    NOT NULL,
        IsActive           BIT              NOT NULL CONSTRAINT DF_InboxChannels_IsActive DEFAULT 1,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_InboxChannels_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_InboxChannels_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UX_InboxChannels_Code_Account ON dbo.InboxChannels (ChannelCode, ExternalAccountId);
    CREATE INDEX IX_InboxChannels_CompanyId ON dbo.InboxChannels (CompanyId) INCLUDE (SourceCode);
END
GO

IF OBJECT_ID(N'dbo.InboxContacts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InboxContacts
    (
        Id                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InboxContacts PRIMARY KEY,
        CompanyId            UNIQUEIDENTIFIER NOT NULL,
        DisplayName          NVARCHAR(200)    NULL,
        Phone                NVARCHAR(20)     NULL,
        StorefrontCustomerId UNIQUEIDENTIFIER NULL,
        CreatedDate          DATETIME2        NOT NULL CONSTRAINT DF_InboxContacts_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate          DATETIME2        NOT NULL CONSTRAINT DF_InboxContacts_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_InboxContacts_Company_StorefrontCustomer ON dbo.InboxContacts (CompanyId, StorefrontCustomerId)
        WHERE StorefrontCustomerId IS NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.InboxContactIdentities', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InboxContactIdentities
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InboxContactIdentities PRIMARY KEY,
        ContactId      UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_InboxContactIdentities_Contact REFERENCES dbo.InboxContacts (Id),
        ChannelId      UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_InboxContactIdentities_Channel REFERENCES dbo.InboxChannels (Id),
        ExternalUserId NVARCHAR(150)    NOT NULL,
        IsVerified     BIT              NOT NULL CONSTRAINT DF_InboxContactIdentities_IsVerified DEFAULT 0,
        CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_InboxContactIdentities_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_InboxContactIdentities_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UX_InboxContactIdentities_Channel_User ON dbo.InboxContactIdentities (ChannelId, ExternalUserId);
    CREATE INDEX IX_InboxContactIdentities_ContactId ON dbo.InboxContactIdentities (ContactId);
END
GO

IF OBJECT_ID(N'dbo.InboxConversations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InboxConversations
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InboxConversations PRIMARY KEY,
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        ChannelId           UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_InboxConversations_Channel REFERENCES dbo.InboxChannels (Id),
        ContactId           UNIQUEIDENTIFIER NULL
            CONSTRAINT FK_InboxConversations_Contact REFERENCES dbo.InboxContacts (Id),
        TypeCode            TINYINT          NOT NULL,   -- 1 soru, 2 sohbet
        StatusCode          TINYINT          NOT NULL,   -- 1 cevap bekliyor, 2 cevaplandı, 3 kapandı
        ExternalThreadId    NVARCHAR(150)    NULL,
        ReplyDeadline       DATETIME2        NULL,
        UrgentDate          DATETIME2        NULL,
        ContactName         NVARCHAR(200)    NULL,
        ContactPhone        NVARCHAR(20)     NULL,
        SubjectTitle        NVARCHAR(500)    NULL,
        SubjectImageUrl     NVARCHAR(1000)   NULL,
        SubjectUrl          NVARCHAR(1000)   NULL,
        LastMessageDate     DATETIME2        NULL,
        LastMessagePreview  NVARCHAR(200)    NULL,
        LastMessageRoleCode TINYINT          NULL,
        FirstResponseDate   DATETIME2        NULL,
        ContactReadDate     DATETIME2        NULL,
        UnreadCount         INT              NOT NULL CONSTRAINT DF_InboxConversations_UnreadCount DEFAULT 0,
        IsMarkedUnread      BIT              NOT NULL CONSTRAINT DF_InboxConversations_IsMarkedUnread DEFAULT 0,
        AssignedUserId      UNIQUEIDENTIFIER NULL,
        IsAiPaused          BIT              NOT NULL CONSTRAINT DF_InboxConversations_IsAiPaused DEFAULT 0,
        IsArchived          BIT              NOT NULL CONSTRAINT DF_InboxConversations_IsArchived DEFAULT 0,
        IsPinned            BIT              NOT NULL CONSTRAINT DF_InboxConversations_IsPinned DEFAULT 0,
        IsMuted             BIT              NOT NULL CONSTRAINT DF_InboxConversations_IsMuted DEFAULT 0,
        IsBlocked           BIT              NOT NULL CONSTRAINT DF_InboxConversations_IsBlocked DEFAULT 0,
        CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_InboxConversations_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_InboxConversations_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    -- Liste ve görünüm sayıları
    CREATE INDEX IX_InboxConversations_Company_List
        ON dbo.InboxConversations (CompanyId, IsArchived, IsPinned DESC, LastMessageDate DESC)
        INCLUDE (ChannelId, StatusCode, ReplyDeadline, UrgentDate, UnreadCount, IsMarkedUnread, AssignedUserId);
    CREATE INDEX IX_InboxConversations_ContactId ON dbo.InboxConversations (ContactId, LastMessageDate DESC)
        WHERE ContactId IS NOT NULL;
    CREATE INDEX IX_InboxConversations_ChannelId ON dbo.InboxConversations (ChannelId);
END
GO

IF OBJECT_ID(N'dbo.InboxMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InboxMessages
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InboxMessages PRIMARY KEY NONCLUSTERED,
        ConversationId    UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_InboxMessages_Conversation REFERENCES dbo.InboxConversations (Id) ON DELETE CASCADE,
        RoleCode          TINYINT          NOT NULL,   -- 1 müşteri, 2 AI, 3 temsilci, 4 kanalın kendi paneli
        SenderUserId      UNIQUEIDENTIFIER NULL,
        Content           NVARCHAR(MAX)    NOT NULL,
        CardsJson         NVARCHAR(MAX)    NULL,
        ReplyToMessageId  UNIQUEIDENTIFIER NULL,       -- alıntılanan mesaj silinebildiği için yabancı anahtar yoktur
        ExternalMessageId NVARCHAR(200)    NULL,
        DeliveryStatus    TINYINT          NULL,       -- 1 gönderildi, 4 kanal reddetti; müşteri mesajında boş
        ErrorMessage      NVARCHAR(500)    NULL,
        IsLiked           BIT              NULL,
        SentDate          DATETIME2        NOT NULL,
        CreatedDate       DATETIME2        NOT NULL CONSTRAINT DF_InboxMessages_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate       DATETIME2        NOT NULL CONSTRAINT DF_InboxMessages_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    -- Konuşmanın mesajları hep birlikte ve sırayla okunur
    CREATE CLUSTERED INDEX CX_InboxMessages_Conversation_SentDate ON dbo.InboxMessages (ConversationId, SentDate);
END
GO

IF OBJECT_ID(N'dbo.InboxSyncStates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InboxSyncStates
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InboxSyncStates PRIMARY KEY,
        SourceCode     NVARCHAR(30)     NOT NULL,
        LastSourceDate DATETIME2        NULL,
        HasMore        BIT              NOT NULL CONSTRAINT DF_InboxSyncStates_HasMore DEFAULT 1,
        CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_InboxSyncStates_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_InboxSyncStates_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UX_InboxSyncStates_SourceCode ON dbo.InboxSyncStates (SourceCode);
END
GO

-- Eşitleme işinin kaynaklardan "değişenleri" okuduğu dizinler
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.MarketplaceQuestions') AND name = N'IX_MarketplaceQuestions_UpdatedDate')
    CREATE INDEX IX_MarketplaceQuestions_UpdatedDate ON dbo.MarketplaceQuestions (UpdatedDate);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.StorefrontChatSessions') AND name = N'IX_StorefrontChatSessions_UpdatedDate')
    CREATE INDEX IX_StorefrontChatSessions_UpdatedDate ON dbo.StorefrontChatSessions (UpdatedDate) INCLUDE (LastMessageDate);
GO

SELECT t.name AS TableName, (SELECT COUNT(*) FROM sys.columns c WHERE c.object_id = t.object_id) AS ColumnCount
FROM sys.tables t WHERE t.name LIKE N'Inbox%' ORDER BY t.name;
GO
