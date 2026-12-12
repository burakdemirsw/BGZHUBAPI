/*
    AI Sohbet Ayarları: şirketin sohbette kullanacağı model.

    dbo.AiChatSettings   şirket başına tek satır: AiModelId (sağlayıcı modelden okunur). Satır yoksa şirketin varsayılan
                         AI asistanının modeli kullanılır; bilgi tabanı her durumda asistandan gelir.

    AiModelId için FK yoktur: model silinir ya da pasife alınırsa servis bunu görür ve sohbet varsayılan modele döner
    (AiModels silinirken bu tablo engel olmaz).

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiChatSettings.Tables.sql, AiCostSchemaInstaller);
    API'nin bu sürümü tablo olmadan sohbet yanıtı üretemez. Elle çalıştırmak da güvenlidir: tekrar çalıştırılabilir ve
    tek transaction içinde çalışır. Önkoşul: dbo.Companies. Çalıştırma: sqlcmd -f 65001. GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.AiChatSettings', N'U') IS NULL
        CREATE TABLE dbo.AiChatSettings
        (
            Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiChatSettings PRIMARY KEY DEFAULT NEWID(),
            CompanyId   UNIQUEIDENTIFIER NOT NULL,
            AiModelId   UNIQUEIDENTIFIER NOT NULL,
            CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_AiChatSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_AiChatSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT UQ_AiChatSettings_CompanyId UNIQUE (CompanyId),
            CONSTRAINT FK_AiChatSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
        );

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
