/*
    E-Ticaret SMS artık yalnız sitenin bildirimiyle (webhook) çalışır; siparişleri tarayan zamanlanmış iş kaldırıldı.

      dbo.BackgroundJobs   ORDER_SMS_DISPATCH satırı silinir (parametre tanımları ve değerleri ON DELETE CASCADE ile
                           birlikte gider). API'nin yeni sürümü bu işi kaydetmez; satır kalırsa Arka Plan Servisleri
                           ekranında çalışmayan bir iş olarak görünür.
      dbo.Menus            "E-Ticaret SMS" başlığı altındaki Arka Plan Servisleri (/background-jobs) kaydı ve rol
                           eşleşmeleri silinir. Diğer başlıkların (Soru & Cevap Merkezi vb.) aynı adresli kayıtlarına
                           dokunulmaz.
                           Kurulum Sihirbazı'nın açıklamasındaki "arka plan servisi" → "site bildirimi".

    Önkoşul: AddOrderSmsMenus.sql. İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

-- Zamanlanmış iş
IF OBJECT_ID(N'dbo.BackgroundJobs', N'U') IS NOT NULL
    DELETE FROM dbo.BackgroundJobs WHERE Code = N'ORDER_SMS_DISPATCH';

-- Menü: yalnız E-Ticaret SMS başlığının altındaki kayıt
DECLARE @titleId UNIQUEIDENTIFIER =
    (SELECT TOP 1 Id FROM dbo.Menus WHERE Name = N'E-Ticaret SMS' AND IsTitle = 1 AND ParentId IS NULL);

IF @titleId IS NOT NULL
BEGIN
    DELETE rm
    FROM dbo.RoleMenus rm
    JOIN dbo.Menus m ON m.Id = rm.MenuId
    WHERE m.ParentId = @titleId AND m.Url = N'/background-jobs';

    DELETE FROM dbo.Menus WHERE ParentId = @titleId AND Url = N'/background-jobs';
END

UPDATE dbo.Menus
SET Description = N'E-Ticaret SMS kurulumu: e-ticaret sitesi, SMS terminali, durum metinleri, site bildirimi', UpdatedDate = @now
WHERE Url = N'/order-sms/setup'
  AND Description = N'E-Ticaret SMS kurulumu: e-ticaret sitesi, SMS terminali, durum metinleri, arka plan servisi';

COMMIT TRANSACTION;
GO
