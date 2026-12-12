/*
    Var olan kullanıcıların erişimini yeni kullanıcıların erişimine eşitler (AuthService.GrantDefaultAccessAsync):
      1. Engelli olmayan her kullanıcıya "Şirket Yöneticisi" rolü (bütün uygulamaların menüleri, eklentiler, şirket
         ayarları). Sistem Yöneticisi zaten her şeyi gördüğü için atlanır. Kullanıcının var olan rolleri silinmez.
      2. Engelli olmayan her kullanıcı aktif bütün uygulamalara (dbo.Applications) bağlanır; Uygulamalar ekranındaki
         kutular bu bağa göre görünür. Var olan bağa, pasife alınmış olanı dahil, dokunulmaz.

    Neden: 28.11.2026'daki menü / rol düzenlemesinde "Customer" rolü kaldırıldı; yeni kullanıcıya bu rol verilmeye
    çalışılıyordu, bulunamayınca kullanıcı rolsüz (ya da yalnız Sipariş Takip & İade rolüyle) ve hiçbir uygulamaya
    bağlı olmadan kalıyordu → menü ve Uygulamalar ekranı boş.

    Geri dönüş için ilk çalıştırmada RoleUsers ve ApplicationUsers'ın yedeği alınır (*_Bak_20261212).
    İdempotenttir; tekrar çalıştırılabilir (aynı rol ya da uygulama bağı tekrar eklenmez). Çalıştırma: sqlcmd -f 65001
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.RoleUsers_Bak_20261212') IS NULL SELECT * INTO dbo.RoleUsers_Bak_20261212 FROM dbo.RoleUsers;
IF OBJECT_ID(N'dbo.ApplicationUsers_Bak_20261212') IS NULL SELECT * INTO dbo.ApplicationUsers_Bak_20261212 FROM dbo.ApplicationUsers;

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @companyAdminRoleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Roles WHERE RoleDescription = N'Şirket Yöneticisi');
DECLARE @systemAdminRoleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Roles WHERE RoleDescription = N'Sistem Yöneticisi');

IF @companyAdminRoleId IS NULL
    THROW 50001, N'Şirket Yöneticisi rolü bulunamadı; hiçbir değişiklik yapılmadı.', 1;

-- 1) Şirket Yöneticisi rolü
INSERT INTO dbo.RoleUsers (Id, RoleId, UserId, CreatedDate, UpdatedDate)
SELECT NEWID(), @companyAdminRoleId, u.Id, @now, @now
FROM dbo.Users u
WHERE u.IsBlocked = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleUsers ru WHERE ru.UserId = u.Id AND ru.RoleId = @companyAdminRoleId)
  AND NOT EXISTS (SELECT 1 FROM dbo.RoleUsers ru WHERE ru.UserId = u.Id AND ru.RoleId = @systemAdminRoleId);

PRINT CONCAT(N'Şirket Yöneticisi rolü verilen kullanıcı: ', @@ROWCOUNT);

-- 2) Aktif bütün uygulamalara bağ
INSERT INTO dbo.ApplicationUsers (Id, ApplicationId, UserId, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), a.Id, u.Id, 1, @now, @now
FROM dbo.Users u
CROSS JOIN dbo.Applications a
WHERE u.IsBlocked = 0
  AND a.IsActive = 1
  AND NOT EXISTS (SELECT 1 FROM dbo.ApplicationUsers au WHERE au.UserId = u.Id AND au.ApplicationId = a.Id);

PRINT CONCAT(N'Eklenen uygulama bağı: ', @@ROWCOUNT);

COMMIT TRANSACTION;
