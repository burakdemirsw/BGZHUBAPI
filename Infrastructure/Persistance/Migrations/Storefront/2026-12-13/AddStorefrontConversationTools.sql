/*
    E-Ticaret AI Asistanı — Sohbetler ekranı: alıntılı cevap, sabitleme, sessize alma, okunmadı işareti, engelleme,
    etiketler ve hızlı yanıtlar.

      dbo.StorefrontChatMessages        + ReplyToMessageId: temsilcinin alıntıladığı mesaj. Alıntılanan mesaj silinebildiği için
                                          yabancı anahtar yoktur; bulunamayan alıntı ekranda "Mesaj silindi" görünür
      dbo.StorefrontChatSessions        + IsPinned: listenin başında durur
                                        + IsMuted: yeni mesajında telefon bildirimi gitmez, ses çalmaz
                                        + IsMarkedUnread: temsilci elle okunmadı işaretledi; sohbet okununca kalkar
                                        + IsBlocked / BlockedByUserId / BlockedDate: ziyaretçi bu sohbete yazamaz
      dbo.StorefrontChatLabels          şirketin etiketleri (IsList: solda ayrı görünüm olarak listelenir)
      dbo.StorefrontChatSessionLabels   sohbetin etiketleri
      dbo.StorefrontQuickReplies        şirketin hızlı yanıtları (cevap alanında "/kısayol")

    Önkoşul: AddStorefrontAssignmentAndArchive.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'ReplyToMessageId') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD ReplyToMessageId UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'IsPinned') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD IsPinned BIT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_IsPinned DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'IsMuted') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD IsMuted BIT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_IsMuted DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'IsMarkedUnread') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD IsMarkedUnread BIT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_IsMarkedUnread DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'IsBlocked') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD IsBlocked BIT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_IsBlocked DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'BlockedByUserId') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD BlockedByUserId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'BlockedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD BlockedDate DATETIME2 NULL;
GO

IF OBJECT_ID(N'dbo.StorefrontChatLabels', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontChatLabels
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontChatLabels PRIMARY KEY DEFAULT NEWID(),
        CompanyId   UNIQUEIDENTIFIER NOT NULL,
        Name        NVARCHAR(40)     NOT NULL,
        IsList      BIT              NOT NULL CONSTRAINT DF_StorefrontChatLabels_IsList DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatLabels_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatLabels_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UX_StorefrontChatLabels_Company_Name ON dbo.StorefrontChatLabels (CompanyId, Name);
END
GO

IF OBJECT_ID(N'dbo.StorefrontChatSessionLabels', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontChatSessionLabels
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontChatSessionLabels PRIMARY KEY DEFAULT NEWID(),
        SessionId   UNIQUEIDENTIFIER NOT NULL,
        LabelId     UNIQUEIDENTIFIER NOT NULL,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatSessionLabels_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontChatSessionLabels_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_StorefrontChatSessionLabels_Sessions FOREIGN KEY (SessionId) REFERENCES dbo.StorefrontChatSessions (Id) ON DELETE CASCADE,
        CONSTRAINT FK_StorefrontChatSessionLabels_Labels FOREIGN KEY (LabelId) REFERENCES dbo.StorefrontChatLabels (Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UX_StorefrontChatSessionLabels_Session_Label ON dbo.StorefrontChatSessionLabels (SessionId, LabelId);
    CREATE INDEX IX_StorefrontChatSessionLabels_Label ON dbo.StorefrontChatSessionLabels (LabelId) INCLUDE (SessionId);
END
GO

IF OBJECT_ID(N'dbo.StorefrontQuickReplies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontQuickReplies
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontQuickReplies PRIMARY KEY DEFAULT NEWID(),
        CompanyId   UNIQUEIDENTIFIER NOT NULL,
        Title       NVARCHAR(100)    NOT NULL,
        ShortCode   NVARCHAR(30)     NOT NULL,
        Content     NVARCHAR(2000)   NOT NULL,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontQuickReplies_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_StorefrontQuickReplies_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UX_StorefrontQuickReplies_Company_ShortCode ON dbo.StorefrontQuickReplies (CompanyId, ShortCode);
END
GO
