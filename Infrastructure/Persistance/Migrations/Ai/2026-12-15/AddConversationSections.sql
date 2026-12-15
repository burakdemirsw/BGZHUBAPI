/*
    AI Sohbet listesinin düzeni: sohbetin adı, sabitleme ve bölümler.

      dbo.Conversations.Title       Kullanıcının verdiği ad; boşsa sohbet ilk soruyla (müşteri sohbetinde müşterinin adıyla)
                                    anılır. Sohbetler firmada ortak olduğu için ad da ortaktır.
      dbo.ConversationSections      Kullanıcının sohbet listesini ayırdığı bölümler. Kişiye özeldir, başkası görmez.
      dbo.ConversationUserStates    Sohbetin kullanıcıya özel durumu: sabitli mi, hangi bölümde. Sabitlenmemiş ve bölümsüz
                                    sohbetin satırı yoktur.

    İdempotenttir. API açılırken çalışır (gömülü: ConversationSections.Tables.sql, AiCostSchemaInstaller); API'nin bu sürümü
    kolon ve tablolar olmadan sohbetleri okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.Conversations, dbo.Users.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.Conversations', N'Title') IS NULL
    ALTER TABLE dbo.Conversations ADD Title NVARCHAR(100) NULL;

IF OBJECT_ID(N'dbo.ConversationSections', N'U') IS NULL
    CREATE TABLE dbo.ConversationSections
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ConversationSections PRIMARY KEY,
        UserId      UNIQUEIDENTIFIER NOT NULL,
        Name        NVARCHAR(50)     NOT NULL,
        CreatedDate DATETIME2        NOT NULL,
        UpdatedDate DATETIME2        NOT NULL,
        CONSTRAINT UQ_ConversationSections_User_Name UNIQUE (UserId, Name),
        CONSTRAINT FK_ConversationSections_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );

-- Bölüm silinirken sohbetlerin satırını API günceller; kademeli silme sabitlemeyi de götürürdü.
IF OBJECT_ID(N'dbo.ConversationUserStates', N'U') IS NULL
    CREATE TABLE dbo.ConversationUserStates
    (
        UserId         UNIQUEIDENTIFIER NOT NULL,
        ConversationId UNIQUEIDENTIFIER NOT NULL,
        IsPinned       BIT              NOT NULL,
        SectionId      UNIQUEIDENTIFIER NULL,
        CONSTRAINT PK_ConversationUserStates PRIMARY KEY (UserId, ConversationId),
        CONSTRAINT FK_ConversationUserStates_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        CONSTRAINT FK_ConversationUserStates_Conversations FOREIGN KEY (ConversationId) REFERENCES dbo.Conversations (Id) ON DELETE CASCADE,
        CONSTRAINT FK_ConversationUserStates_Sections FOREIGN KEY (SectionId) REFERENCES dbo.ConversationSections (Id),
        INDEX IX_ConversationUserStates_ConversationId (ConversationId),
        INDEX IX_ConversationUserStates_SectionId (SectionId)
    );
