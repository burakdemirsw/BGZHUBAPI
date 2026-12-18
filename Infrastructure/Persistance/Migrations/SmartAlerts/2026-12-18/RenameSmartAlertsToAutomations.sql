/*
    Akıllı Uyarılar uygulamasının adı "Otomasyonlar" oldu (kullanıcı isteği, 2026-12-18). Kodda ad SmartAlerts, adres
    /smart-alerts, uygulama kodu SMART_ALERTS olarak kalır; yalnız kullanıcıya görünen adlar değişir:

      - Menü: "Akıllı Uyarılar" başlığı → "Otomasyonlar" (altındaki menülerin açıklamalarındaki eski ad da)
      - Rol: "Akıllı Uyarılar" → "Otomasyonlar"
      - Uygulama Tanımları: SMART_ALERTS kaydının adı ve açıklaması
      - Lisans: adı "Otomasyonlar", kodu LIS-AKILLI-UYARI → LIS-OTOMASYON (ödemeler kodu ve adı kendi kaydında saklar,
        eski ödemeler değişmez)

    Client ve API bu değişiklikle canlıya yayınlanırken çalıştırılır (önce çalışırsa eski ekranlarda yeni adla eski ad
    karışık görünür, başka sorun olmaz).

    Not: SmartAlerts/2026-12-14/AddSmartAlertsMenus.sql rolü eski adıyla arar; bu scriptten sonra o script yeniden
    çalıştırılmaz (ikinci bir "Akıllı Uyarılar" rolü açar).

    İdempotenttir (aynı adı yeniden yazar). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; -- filtreli indeksli tablolar (sqlcmd'de varsayılan kapalı)
SET ANSI_NULLS ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();
DECLARE @oldName NVARCHAR(100) = N'Akıllı Uyarılar';
DECLARE @newName NVARCHAR(100) = N'Otomasyonlar';
DECLARE @description NVARCHAR(400) =
    N'Stok azalınca, sipariş iptal edilince ya da fiyat hatalı görününce kurduğunuz otomasyonla haber verir';

DECLARE @titleId UNIQUEIDENTIFIER;
SELECT TOP 1 @titleId = ParentId
FROM dbo.Menus
WHERE Url IN (N'/smart-alerts', N'smart-alerts') AND ParentId IS NOT NULL;

IF @titleId IS NULL
    THROW 50001, N'Otomasyonlar menüsünün (/smart-alerts) başlığı bulunamadı.', 1;

-- Menü başlığı
UPDATE dbo.Menus
SET Name = @newName, Description = @description, UpdatedDate = @now
WHERE Id = @titleId AND (Name <> @newName OR ISNULL(Description, N'') <> @description);

-- Başlığın altındaki menülerin açıklamaları (örn. Kurulum Sihirbazı: "Akıllı Uyarılar kurulumu: …")
UPDATE dbo.Menus
SET Description = REPLACE(Description, @oldName, @newName), UpdatedDate = @now
WHERE ParentId = @titleId AND Description LIKE N'%' + @oldName + N'%';

-- Rol
UPDATE dbo.Roles
SET RoleDescription = @newName, UpdatedDate = @now
WHERE RoleDescription = @oldName
  AND NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleDescription = @newName);

-- Uygulama Tanımları
UPDATE dbo.Applications
SET Name = @newName, Description = @description, UpdatedDate = @now
WHERE Code = N'SMART_ALERTS' AND (Name <> @newName OR ISNULL(Description, N'') <> @description);

-- Lisans
UPDATE dbo.Plans
SET Name = @newName,
    Code = N'LIS-OTOMASYON',
    Description = N'Stok azalınca, sipariş iptal edilince ya da fiyat hatalı görününce kurduğunuz otomasyonla telefonunuza haber gelir.',
    UpdatedDate = @now
WHERE Id = 'A1C0DE07-0B67-4E0A-9C11-2E6D0F5B7A07'
  AND NOT EXISTS (SELECT 1 FROM dbo.Plans WHERE Code = N'LIS-OTOMASYON' AND Id <> 'A1C0DE07-0B67-4E0A-9C11-2E6D0F5B7A07');

COMMIT TRANSACTION;
GO

SELECT N'Menü' AS Kayit, Name AS Ad, Description AS Aciklama FROM dbo.Menus
WHERE Id = (SELECT TOP 1 ParentId FROM dbo.Menus WHERE Url IN (N'/smart-alerts', N'smart-alerts') AND ParentId IS NOT NULL)
UNION ALL SELECT N'Rol', RoleDescription, NULL FROM dbo.Roles WHERE RoleDescription IN (N'Akıllı Uyarılar', N'Otomasyonlar')
UNION ALL SELECT N'Uygulama', Name, Description FROM dbo.Applications WHERE Code = N'SMART_ALERTS'
UNION ALL SELECT N'Lisans', CONCAT(Code, N' ', Name), Description FROM dbo.Plans WHERE Id = 'A1C0DE07-0B67-4E0A-9C11-2E6D0F5B7A07';
GO
