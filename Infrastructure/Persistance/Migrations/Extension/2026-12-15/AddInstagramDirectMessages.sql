/*
    Instagram doğrudan mesajları (DM): Meta'nın bildirimi (api/integrations/instagram/webhook) mesajı yazar, Sohbetler
    ekranı Mesaj Merkezi adaptörüyle (instagram_direct) okur ve cevabı Instagram'a gönderir.

      dbo.InstagramConversations  firmanın Instagram bağlantısına (CompanyExtensions) bir kişinin yazdığı mesajlar; kişi
                                  Instagram'ın bu hesaba özel kimliğiyle (CustomerExternalId) tanınır.
      dbo.InstagramMessages       yazışmanın mesajları; ExternalMessageId Instagram'ın mesaj kimliğidir (aynı bildirim
                                  ikinci kez yazılmaz). RoleCode: 1 kişi, 2 Sohbetler'den cevap, 3 Instagram uygulamasından cevap.

    Var olan "instagram" eklenti tanımına erişim anahtarı alanı ve Webhook bağlantı tipi eklenir, adı "Instagram" yapılır.
    Hesap kimliği (instagram_account_id) ve kullanıcı adı (instagram_username) bağlantı testinde API tarafından yazılır;
    tanım alanı değildir.

    Kolon boyları Persistance/Context/AIMessageDbContext.cs ile aynıdır. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.InstagramConversations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InstagramConversations
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InstagramConversations PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId      UNIQUEIDENTIFIER NOT NULL,
        AccountExternalId       NVARCHAR(64)     NOT NULL,
        CustomerExternalId      NVARCHAR(64)     NOT NULL,
        CustomerUsername        NVARCHAR(100)    NULL,
        CustomerName            NVARCHAR(200)    NULL,
        LastCustomerMessageDate DATETIME2        NULL,
        LastMessageDate         DATETIME2        NULL,
        CreatedDate             DATETIME2        NOT NULL CONSTRAINT DF_InstagramConversations_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate             DATETIME2        NOT NULL CONSTRAINT DF_InstagramConversations_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_InstagramConversations_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_InstagramConversations_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
    CREATE UNIQUE INDEX UQ_InstagramConversations_CompanyExtension_Customer ON dbo.InstagramConversations (CompanyExtensionId, CustomerExternalId);
    CREATE INDEX IX_InstagramConversations_UpdatedDate ON dbo.InstagramConversations (UpdatedDate);
END
GO

IF OBJECT_ID(N'dbo.InstagramMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InstagramMessages
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InstagramMessages PRIMARY KEY DEFAULT NEWID(),
        ConversationId    UNIQUEIDENTIFIER NOT NULL,
        ExternalMessageId NVARCHAR(200)    NOT NULL,
        RoleCode          TINYINT          NOT NULL,
        Text              NVARCHAR(MAX)    NOT NULL,
        AttachmentType    NVARCHAR(50)     NULL,
        AttachmentUrl     NVARCHAR(2000)   NULL,
        SenderUserId      UNIQUEIDENTIFIER NULL,
        SentDate          DATETIME2        NOT NULL,
        CreatedDate       DATETIME2        NOT NULL CONSTRAINT DF_InstagramMessages_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate       DATETIME2        NOT NULL CONSTRAINT DF_InstagramMessages_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_InstagramMessages_Role CHECK (RoleCode IN (1, 2, 3)),
        CONSTRAINT FK_InstagramMessages_InstagramConversations FOREIGN KEY (ConversationId)
            REFERENCES dbo.InstagramConversations (Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UQ_InstagramMessages_Conversation_ExternalId ON dbo.InstagramMessages (ConversationId, ExternalMessageId);
END
GO

-- Eklenti tanımı: adı, Webhook tipi ve erişim anahtarı alanı
DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.ExtensionDefinitions WHERE Code = N'instagram');
DECLARE @Now DATETIME2 = SYSUTCDATETIME();

IF @ExtensionId IS NULL
BEGIN
    SET @ExtensionId = NEWID();
    INSERT INTO dbo.ExtensionDefinitions (Id, Code, Name, CategoryCode, IsActive, CreatedDate, UpdatedDate)
    VALUES (@ExtensionId, N'instagram', N'Instagram', N'sm', 1, @Now, @Now);
END

UPDATE dbo.ExtensionDefinitions SET Name = N'Instagram', UpdatedDate = @Now WHERE Id = @ExtensionId AND Name = N'INSTAGRAM';

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitionTypes WHERE ExtensionId = @ExtensionId AND TypeCode = N'webhook')
    INSERT INTO dbo.ExtensionDefinitionTypes (Id, ExtensionId, TypeCode, CreatedDate, UpdatedDate)
    VALUES (NEWID(), @ExtensionId, N'webhook', @Now, @Now);

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionSettingDefinitions WHERE ExtensionId = @ExtensionId AND [Key] = N'access_token')
    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CategoryCode, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), @ExtensionId, N'access_token', N'Erişim Anahtarı', N'password', 1,
         N'Meta panelinde Instagram hesabı için oluşturulan anahtar', NULL, 1, 1, N'connection', @Now, @Now);
GO
