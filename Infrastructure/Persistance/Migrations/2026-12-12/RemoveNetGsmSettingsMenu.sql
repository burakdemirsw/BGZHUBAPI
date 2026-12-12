/*
    "Sistem Ayarları" altındaki NetGsm Ayarları (/admin/netgsm-settings) menüsünü ve rol eşleşmelerini kaldırır.

    Ekranın API tarafı hiç tamamlanmamıştı (servisi yoktu); tablosu dbo.NetGsmSettings DropUnusedTables.sql ile, sayfası
    client'tan kaldırıldı. SMS operatörü bilgileri E-Ticaret SMS ve Sipariş Takip & İade kurulumunda girilir.

    Kayıt Id ile değil adresle bulunur. Tekrar çalıştırılabilir, tek transaction içinde çalışır. Çalıştırma: sqlcmd -f 65001.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @menus TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);

    INSERT INTO @menus (Id)
    SELECT Id FROM dbo.Menus WHERE Url IN (N'/admin/netgsm-settings', N'admin/netgsm-settings');

    DELETE FROM dbo.RoleMenus WHERE MenuId IN (SELECT Id FROM @menus);
    DELETE FROM dbo.Menus WHERE Id IN (SELECT Id FROM @menus);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
