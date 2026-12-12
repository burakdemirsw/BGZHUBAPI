/*
    Uygulama kodu kolonlarının adı ModuleCode -> AppCode (ekranda ve kodda tek terim: "uygulama").

    dbo.KnowledgeBaseTypes.ModuleCode    -> AppCode   (UQ_KnowledgeBaseTypes_Module_Name -> UQ_KnowledgeBaseTypes_App_Name)
    dbo.KnowledgeBaseEntries.ModuleCode  -> AppCode   (IX_KnowledgeBaseEntries_Module_Company_Active
                                                       -> IX_KnowledgeBaseEntries_App_Company_Active)
    dbo.PushNotificationTypes.ModuleCode -> AppCode

    API bu script'i açılırken tablo script'lerinden önce kendisi çalıştırır (gömülü kaynak: AppCode.Rename.sql;
    AiCostSchemaInstaller ve PushNotificationSchemaInstaller). Ayrı script'tir: yeni adı kullanan sorgular yeniden
    adlandırmayla aynı batch'te derlenemez. Tablo yoksa ya da kolon zaten AppCode ise bir şey yapmaz; tekrar
    çalıştırılabilir. Eski API sürümü ModuleCode'u aradığından script yeni API sürümüyle birlikte çalışmalıdır.
    WMS tabloları (WmsOperationModule …) kapsam dışıdır. Çalıştırma: sqlcmd -f 65001. GO kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.KnowledgeBaseTypes', N'ModuleCode') IS NOT NULL
       AND COL_LENGTH(N'dbo.KnowledgeBaseTypes', N'AppCode') IS NULL
        EXEC sp_rename N'dbo.KnowledgeBaseTypes.ModuleCode', N'AppCode', N'COLUMN';

    IF OBJECT_ID(N'dbo.UQ_KnowledgeBaseTypes_Module_Name', N'UQ') IS NOT NULL
       AND OBJECT_ID(N'dbo.UQ_KnowledgeBaseTypes_App_Name', N'UQ') IS NULL
        EXEC sp_rename N'dbo.UQ_KnowledgeBaseTypes_Module_Name', N'UQ_KnowledgeBaseTypes_App_Name', N'OBJECT';

    IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'ModuleCode') IS NOT NULL
       AND COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'AppCode') IS NULL
        EXEC sp_rename N'dbo.KnowledgeBaseEntries.ModuleCode', N'AppCode', N'COLUMN';

    IF EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_KnowledgeBaseEntries_Module_Company_Active' AND object_id = OBJECT_ID(N'dbo.KnowledgeBaseEntries'))
       AND NOT EXISTS (SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_KnowledgeBaseEntries_App_Company_Active' AND object_id = OBJECT_ID(N'dbo.KnowledgeBaseEntries'))
        EXEC sp_rename N'dbo.KnowledgeBaseEntries.IX_KnowledgeBaseEntries_Module_Company_Active',
                       N'IX_KnowledgeBaseEntries_App_Company_Active', N'INDEX';

    IF COL_LENGTH(N'dbo.PushNotificationTypes', N'ModuleCode') IS NOT NULL
       AND COL_LENGTH(N'dbo.PushNotificationTypes', N'AppCode') IS NULL
        EXEC sp_rename N'dbo.PushNotificationTypes.ModuleCode', N'AppCode', N'COLUMN';

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
