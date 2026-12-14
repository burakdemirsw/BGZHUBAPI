/*
    Her uygulamanın menüsünün sonu aynıdır: önce "Kurulum Sihirbazı" (adresi "/setup" ile biten menü), en sonda
    "Bildirim Ayarları" (adresi "/notifications" ile biten menü). İkisi de aynı başlıktaki diğer menülerin altına
    taşınır.

    Sipariş Takip & İade'de ikisinin arasında "Ayarlar" (/otp/customer-panel) durur (2026-12-14).

    Bildirim Ayarları uygulamanın kendi başlığının altında durur: Sipariş Takip & İade'de "Sipariş Takip Ayarları"
    grubundaydı, diğer uygulamalardaki gibi başlığın altına alınır.

    İdempotenttir: sıra zaten doğruysa dokunulmaz. Uygulamaya yeni menü eklenince (ya da kurulumu en sona alan eski
    menü scriptleri çalışınca) bu script yeniden çalıştırılır.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

-- Sipariş Takip & İade: alt gruptan uygulamanın başlığına.
UPDATE n
SET ParentId = setupMenu.ParentId, UpdatedDate = @now
FROM dbo.Menus n
JOIN dbo.Menus setupMenu ON setupMenu.Url = N'/otp/setup' AND setupMenu.ParentId IS NOT NULL
WHERE n.Url = N'/otp/notifications' AND n.ParentId <> setupMenu.ParentId;

-- Kurulum Sihirbazı: Bildirim Ayarları (ve Sipariş Takip & İade'nin Ayarlar'ı) dışındaki bütün menülerin altında.
UPDATE m
SET OrderIndex = x.MaxOrderIndex + 1, UpdatedDate = @now
FROM dbo.Menus m
CROSS APPLY (
    SELECT MAX(s.OrderIndex) AS MaxOrderIndex
    FROM dbo.Menus s
    WHERE s.ParentId = m.ParentId AND s.Id <> m.Id AND ISNULL(s.Url, N'') NOT LIKE N'%/notifications'
      AND ISNULL(s.Url, N'') <> N'/otp/customer-panel'
) x
WHERE m.ParentId IS NOT NULL
  AND m.Url LIKE N'%/setup'
  AND x.MaxOrderIndex IS NOT NULL
  AND m.OrderIndex <= x.MaxOrderIndex;

-- Sipariş Takip & İade'nin Ayarlar'ı: Kurulum Sihirbazı'nın altında.
UPDATE m
SET OrderIndex = x.MaxOrderIndex + 1, UpdatedDate = @now
FROM dbo.Menus m
CROSS APPLY (
    SELECT MAX(s.OrderIndex) AS MaxOrderIndex
    FROM dbo.Menus s
    WHERE s.ParentId = m.ParentId AND s.Id <> m.Id AND ISNULL(s.Url, N'') NOT LIKE N'%/notifications'
) x
WHERE m.ParentId IS NOT NULL
  AND m.Url = N'/otp/customer-panel'
  AND x.MaxOrderIndex IS NOT NULL
  AND m.OrderIndex <= x.MaxOrderIndex;

-- Bildirim Ayarları: en sonda.
UPDATE m
SET OrderIndex = x.MaxOrderIndex + 1, UpdatedDate = @now
FROM dbo.Menus m
CROSS APPLY (
    SELECT MAX(s.OrderIndex) AS MaxOrderIndex
    FROM dbo.Menus s
    WHERE s.ParentId = m.ParentId AND s.Id <> m.Id
) x
WHERE m.ParentId IS NOT NULL
  AND m.Url LIKE N'%/notifications'
  AND x.MaxOrderIndex IS NOT NULL
  AND m.OrderIndex <= x.MaxOrderIndex;

COMMIT TRANSACTION;
GO
