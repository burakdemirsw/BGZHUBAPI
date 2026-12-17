/*
    AI Sohbet'te sesin şirket ayarı (2026-12-16)

    dbo.AiChatVoiceSettings  AI Sohbet Ayarları → Sesli Sohbet bölümü: şirket başına tek satır. Sesli sohbet (canlı konuşma)
                             ve sesle yazma açık / kapalı, kullanıcı kendi sesini seçmediyse konuşan ses (Voice) ve bir
                             görüşmenin en uzun süresi (MaxMinutes, dakika). Satır yoksa ikisi de açıktır; boş ses ve süre
                             genel ayardandır (appsettings → AiChatVoice:Live). Şirketin süresi genel ayardan uzun olamaz.

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiChatVoiceSettings.Tables.sql, AiCostSchemaInstaller). Elle
    çalıştırmak da güvenlidir: tekrar çalıştırılabilir ve tek transaction içinde çalışır. Önkoşul: dbo.Companies.
    Çalıştırma: sqlcmd -f 65001. GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.AiChatVoiceSettings', N'U') IS NULL
        CREATE TABLE dbo.AiChatVoiceSettings
        (
            Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_AiChatVoiceSettings PRIMARY KEY DEFAULT NEWID(),
            CompanyId          UNIQUEIDENTIFIER NOT NULL,
            IsLiveEnabled      BIT              NOT NULL CONSTRAINT DF_AiChatVoiceSettings_IsLiveEnabled DEFAULT 1,
            IsDictationEnabled BIT              NOT NULL CONSTRAINT DF_AiChatVoiceSettings_IsDictationEnabled DEFAULT 1,
            Voice              VARCHAR(40)      NULL,
            MaxMinutes         INT              NULL,
            CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_AiChatVoiceSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_AiChatVoiceSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT UQ_AiChatVoiceSettings_Company UNIQUE (CompanyId),
            CONSTRAINT FK_AiChatVoiceSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
        );

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
