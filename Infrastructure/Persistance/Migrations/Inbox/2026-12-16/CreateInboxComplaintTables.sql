/*
    Sohbetler — müşteri şikâyetleri.

      dbo.InboxComplaintTypes   firmanın şikâyet tipleri (başlıkları); ad firmada tekil
      dbo.InboxComplaints       konuşmaya bağlı şikâyet: tip + açıklama. Panelden kullanıcı ya da site asistanı (AI) kaydeder.
                                ConversationId = InboxConversations.Id (kaynak kaydın kimliği); AI konuşma aktarılmadan
                                yazabildiği için yabancı anahtar yoktur.

    Diğer Inbox tablolarının aksine izdüşüm değil, Inbox'ın kendi kaydıdır: tablolar boşaltılırsa kayıtlar geri gelmez.

    API'den ÖNCE çalıştırılır. İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.InboxComplaintTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InboxComplaintTypes
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InboxComplaintTypes PRIMARY KEY,
        CompanyId   UNIQUEIDENTIFIER NOT NULL,
        Name        NVARCHAR(100)    NOT NULL,
        IsActive    BIT              NOT NULL CONSTRAINT DF_InboxComplaintTypes_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_InboxComplaintTypes_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_InboxComplaintTypes_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UX_InboxComplaintTypes_Company_Name ON dbo.InboxComplaintTypes (CompanyId, Name);
END
GO

IF OBJECT_ID(N'dbo.InboxComplaints', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InboxComplaints
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InboxComplaints PRIMARY KEY,
        CompanyId       UNIQUEIDENTIFIER NOT NULL,
        ConversationId  UNIQUEIDENTIFIER NOT NULL,
        TypeId          UNIQUEIDENTIFIER NULL
            CONSTRAINT FK_InboxComplaints_InboxComplaintTypes REFERENCES dbo.InboxComplaintTypes (Id),
        Description     NVARCHAR(1000)   NOT NULL,
        IsAiRecorded    BIT              NOT NULL CONSTRAINT DF_InboxComplaints_IsAiRecorded DEFAULT 0,
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedDate     DATETIME2        NOT NULL CONSTRAINT DF_InboxComplaints_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate     DATETIME2        NOT NULL CONSTRAINT DF_InboxComplaints_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_InboxComplaints_Company_CreatedDate ON dbo.InboxComplaints (CompanyId, CreatedDate);
    CREATE INDEX IX_InboxComplaints_ConversationId ON dbo.InboxComplaints (ConversationId);
    CREATE INDEX IX_InboxComplaints_TypeId ON dbo.InboxComplaints (TypeId) WHERE TypeId IS NOT NULL;
END
GO

SELECT name, create_date FROM sys.tables WHERE name IN (N'InboxComplaintTypes', N'InboxComplaints');
GO
