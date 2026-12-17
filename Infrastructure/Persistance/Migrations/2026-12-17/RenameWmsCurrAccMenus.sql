/*
    RAFTAKİP (WMS) cari hesap adlandırmasının menü adımı (Wms/2026-12-17/RenameCurrAcc.sql ile birlikte).

      - Satış → Müşteriler            /wms/customers                    -> Cari Hesaplar     /wms/curr-acc
      - Genel Tanımlar → Müşteri İletişim Tipleri  /wms/customer-communication-types -> İletişim Tipleri  /wms/communication-types

    Kayıtların Id'si ve rol eşleşmeleri korunur. Client'ın yeni sürümü yayınlandıktan sonra çalıştırılır (eski client yeni
    adresi tanımaz); yeni client eski adresleri yeni adreslere yönlendirir.
    İdempotenttir: eski adres kalmadıysa ya da yeni adres zaten varsa bir şey değişmez.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME = GETDATE();

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (N'/wms/curr-acc', N'wms/curr-acc'))
    UPDATE dbo.Menus
    SET Url = N'/wms/curr-acc',
        Name = N'Cari Hesaplar',
        Description = CASE WHEN Description LIKE N'%üşteri%' THEN N'Müşteri, tedarikçi ve mağaza cari kartları' ELSE Description END,
        UpdatedDate = @now
    WHERE Url IN (N'/wms/customers', N'wms/customers');

IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE Url IN (N'/wms/communication-types', N'wms/communication-types'))
    UPDATE dbo.Menus
    SET Url = N'/wms/communication-types',
        Name = N'İletişim Tipleri',
        Description = CASE WHEN Description LIKE N'%üşteri%' THEN N'Cari kartlardaki e-posta, telefon gibi iletişim tipleri' ELSE Description END,
        UpdatedDate = @now
    WHERE Url IN (N'/wms/customer-communication-types', N'wms/customer-communication-types');

COMMIT TRANSACTION;
GO

SELECT m.Name, m.Url, m.IsBlocked, m.IsInvisible,
       (SELECT COUNT(*) FROM dbo.RoleMenus rm WHERE rm.MenuId = m.Id AND rm.IsBlocked = 0) AS RoleCount
FROM dbo.Menus m
WHERE m.Url IN (N'/wms/customers', N'/wms/curr-acc', N'/wms/customer-communication-types', N'/wms/communication-types')
ORDER BY m.Url;
GO
