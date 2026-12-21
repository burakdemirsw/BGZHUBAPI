/*
    WhatsApp Business mesajları (Cloud API): Meta'nın bildirimi (api/integrations/whatsapp/webhook) mesajı yazar, Sohbetler
    ekranı Mesaj Merkezi adaptörüyle (whatsapp_direct) okur ve cevabı WhatsApp'a gönderir; Sosyal Medya AI Asistanı da cevap
    yazabilir (kanal "whatsapp").

      dbo.WhatsAppConversations  firmanın WhatsApp bağlantısına (CompanyExtensions) bir kişinin yazdığı mesajlar; kişi WhatsApp
                                 numarasıyla (CustomerWaId, yalnız rakam) tanınır. CustomerReadDate: kişinin giden mesajları
                                 okuduğu son an.
      dbo.WhatsAppMessages       yazışmanın mesajları; ExternalMessageId WhatsApp'ın mesaj kimliğidir (aynı bildirim ikinci kez
                                 yazılmaz). RoleCode: 1 kişi, 2 Sohbetler'den cevap, 3 başka uygulamadan cevap, 4 AI asistan.
                                 FailureReason: giden mesaj kişiye ulaşmadıysa WhatsApp'ın açıklaması.

    "whatsapp" eklenti tanımı (Sosyal Medya kategorisi) API ve Webhook tipleri ve üç bağlantı alanıyla eklenir: erişim anahtarı,
    numara kimliği (Phone number ID) ve WhatsApp Business hesap kimliği. Bağlanan numara (whatsapp_phone_number_id), görünen
    numara ve işletme adı bağlantı testinde API tarafından yazılır; tanım alanı değildir.

    Kolon boyları Persistance/Context/AIMessageDbContext.cs ile aynıdır. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.WhatsAppConversations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WhatsAppConversations
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WhatsAppConversations PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        CompanyExtensionId      UNIQUEIDENTIFIER NOT NULL,
        PhoneNumberId           NVARCHAR(64)     NOT NULL,
        CustomerWaId            NVARCHAR(32)     NOT NULL,
        CustomerName            NVARCHAR(200)    NULL,
        LastCustomerMessageDate DATETIME2        NULL,
        LastMessageDate         DATETIME2        NULL,
        CustomerReadDate        DATETIME2        NULL,
        CreatedDate             DATETIME2        NOT NULL CONSTRAINT DF_WhatsAppConversations_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate             DATETIME2        NOT NULL CONSTRAINT DF_WhatsAppConversations_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_WhatsAppConversations_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WhatsAppConversations_CompanyExtensions FOREIGN KEY (CompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
    CREATE UNIQUE INDEX UQ_WhatsAppConversations_CompanyExtension_Customer ON dbo.WhatsAppConversations (CompanyExtensionId, CustomerWaId);
    CREATE INDEX IX_WhatsAppConversations_UpdatedDate ON dbo.WhatsAppConversations (UpdatedDate);
END
GO

IF OBJECT_ID(N'dbo.WhatsAppMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WhatsAppMessages
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WhatsAppMessages PRIMARY KEY DEFAULT NEWID(),
        ConversationId           UNIQUEIDENTIFIER NOT NULL,
        ExternalMessageId        NVARCHAR(200)    NOT NULL,
        RoleCode                 TINYINT          NOT NULL,
        Text                     NVARCHAR(MAX)    NOT NULL,
        AttachmentType           NVARCHAR(50)     NULL,
        AttachmentUrl            NVARCHAR(2000)   NULL,
        AttachmentsJson          NVARCHAR(MAX)    NULL,
        ReplyToExternalMessageId NVARCHAR(200)    NULL,
        Reaction                 NVARCHAR(32)     NULL,
        FailureReason            NVARCHAR(500)    NULL,
        SenderUserId             UNIQUEIDENTIFIER NULL,
        SentDate                 DATETIME2        NOT NULL,
        CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_WhatsAppMessages_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_WhatsAppMessages_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_WhatsAppMessages_Role CHECK (RoleCode IN (1, 2, 3, 4)),
        CONSTRAINT FK_WhatsAppMessages_WhatsAppConversations FOREIGN KEY (ConversationId)
            REFERENCES dbo.WhatsAppConversations (Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UQ_WhatsAppMessages_Conversation_ExternalId ON dbo.WhatsAppMessages (ConversationId, ExternalMessageId);
END
GO

-- Eklenti tanımı: Sosyal Medya kategorisinde, API ve Webhook tipleri, üç bağlantı alanı
DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.ExtensionDefinitions WHERE Code = N'whatsapp');
DECLARE @Now DATETIME2 = SYSUTCDATETIME();

IF @ExtensionId IS NULL
BEGIN
    SET @ExtensionId = NEWID();
    INSERT INTO dbo.ExtensionDefinitions (Id, PhotoUrl, Mention, Code, Name, IsActive, CategoryCode, CreatedDate, UpdatedDate)
    VALUES (@ExtensionId, N'https://upload.wikimedia.org/wikipedia/commons/6/6b/WhatsApp.svg', N'@whatsapp', N'whatsapp', N'WhatsApp', 1, N'sm', @Now, @Now);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitionTypes WHERE ExtensionId = @ExtensionId AND TypeCode = N'api')
    INSERT INTO dbo.ExtensionDefinitionTypes (Id, ExtensionId, TypeCode, CreatedDate, UpdatedDate)
    VALUES (NEWID(), @ExtensionId, N'api', @Now, @Now);

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitionTypes WHERE ExtensionId = @ExtensionId AND TypeCode = N'webhook')
    INSERT INTO dbo.ExtensionDefinitionTypes (Id, ExtensionId, TypeCode, CreatedDate, UpdatedDate)
    VALUES (NEWID(), @ExtensionId, N'webhook', @Now, @Now);

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionSettingDefinitions WHERE ExtensionId = @ExtensionId AND [Key] = N'access_token')
    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CategoryCode, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), @ExtensionId, N'access_token', N'Erişim Anahtarı', N'password', 1,
         N'Meta Business ayarlarında sistem kullanıcısı için oluşturulan kalıcı anahtar', NULL, 1, 1, N'connection', @Now, @Now);

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionSettingDefinitions WHERE ExtensionId = @ExtensionId AND [Key] = N'phone_number_id')
    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CategoryCode, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), @ExtensionId, N'phone_number_id', N'Numara Kimliği (Phone number ID)', N'text', 1,
         N'WhatsApp → API Setup sayfasındaki "Phone number ID"', NULL, 2, 1, N'connection', @Now, @Now);

IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionSettingDefinitions WHERE ExtensionId = @ExtensionId AND [Key] = N'business_account_id')
    INSERT INTO dbo.ExtensionSettingDefinitions
        (Id, ExtensionId, [Key], DisplayName, InputType, IsRequired, Placeholder, DefaultValue, SortOrder, IsActive, CategoryCode, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), @ExtensionId, N'business_account_id', N'WhatsApp Business Hesap Kimliği', N'text', 1,
         N'WhatsApp → API Setup sayfasındaki "WhatsApp Business Account ID"', NULL, 3, 1, N'connection', @Now, @Now);
GO
