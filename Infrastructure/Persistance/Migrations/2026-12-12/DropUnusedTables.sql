/*
    Hiçbir kodun kullanmadığı tabloları kaldırır.

    Yedek tablolar     : Menus_Bak_20261128, RoleMenus_Bak_20261128, Roles_Bak_20261128, RoleUsers_Bak_20261128,
                         RoleUsers_Bak_20261212, ApplicationUsers_Bak_20261212, CompanySettingsLegacy
    Eski özellikler    : RequestApplications, CustomerSegments, NebimCustomQueryExecutionLogs
    Hiç kullanılmayan  : ConversationToolCalls, ConversationMessageExtensions, NetGsmSettings, UserInvoices
                         (dördü de boştur; içinde kayıt varsa script hiçbir şeyi silmeden hata verir)

    UserCompanies burada silinmez: API'nin 1.0.0.25 ve önceki sürümleri kullanıcı silerken onu sorgular
    (DropUserCompaniesAndAiChatSettings.sql).

    API'nin yayındaki eski sürümü de bu tabloları okumaz; yayından önce ya da sonra çalıştırılabilir. Tekrar
    çalıştırılabilir, tek transaction içinde çalışır. Çalıştırma: sqlcmd -f 65001.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @filled NVARCHAR(MAX) =
    (
        SELECT STRING_AGG(t.name, N', ')
        FROM sys.tables t
        WHERE t.schema_id = SCHEMA_ID(N'dbo')
          AND t.name IN (N'ConversationToolCalls', N'ConversationMessageExtensions', N'NetGsmSettings', N'UserInvoices')
          AND EXISTS (SELECT 1 FROM sys.partitions p WHERE p.object_id = t.object_id AND p.index_id IN (0, 1) AND p.rows > 0)
    );

    IF @filled IS NOT NULL
    BEGIN
        DECLARE @message NVARCHAR(2048) = N'Boş olması gereken tabloda kayıt var, hiçbir tablo silinmedi: ' + @filled;
        THROW 51000, @message, 1;
    END;

    -- Yedek tablolar
    DROP TABLE IF EXISTS dbo.Menus_Bak_20261128;
    DROP TABLE IF EXISTS dbo.RoleMenus_Bak_20261128;
    DROP TABLE IF EXISTS dbo.Roles_Bak_20261128;
    DROP TABLE IF EXISTS dbo.RoleUsers_Bak_20261128;
    DROP TABLE IF EXISTS dbo.RoleUsers_Bak_20261212;
    DROP TABLE IF EXISTS dbo.ApplicationUsers_Bak_20261212;
    DROP TABLE IF EXISTS dbo.CompanySettingsLegacy;

    -- Kaldırılmış özelliklerden kalanlar
    DROP TABLE IF EXISTS dbo.RequestApplications;
    DROP TABLE IF EXISTS dbo.CustomerSegments;
    DROP TABLE IF EXISTS dbo.NebimCustomQueryExecutionLogs;

    -- Hiç kullanılmayanlar (önce bağlı olan tablo)
    DROP TABLE IF EXISTS dbo.ConversationToolCalls;
    DROP TABLE IF EXISTS dbo.ConversationMessageExtensions;
    DROP TABLE IF EXISTS dbo.NetGsmSettings;
    DROP TABLE IF EXISTS dbo.UserInvoices;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
