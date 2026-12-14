/*
    E-Ticaret SMS — sessiz saatler: seçilen saatler arasında durumu değişen siparişin SMS'i bekletilir, saat bitince gider.

      dbo.OrderSmsSettings  IsQuietHoursEnabled (varsayılan kapalı), QuietHoursStart / QuietHoursEnd (Türkiye saati,
                            varsayılan 22:00 - 09:00; başlangıç bitişten büyükse aralık gece yarısını geçer).
      dbo.OrderSmsMessages  SendAfterDate (UTC): bekletilen SMS'in gönderileceği an. StatusCode 5: sessiz saatin bitmesi
                            bekleniyor (CK_OrderSmsMessages_Status yeni değerle yeniden kurulur).

    İdempotenttir: kolon varsa eklenmez, kısıt 5'i tanıyorsa değişmez. API açılırken de çalışır (gömülü:
    OrderSmsQuietHours.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan E-Ticaret SMS ayarını okuyamaz.
    GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: Migrations/OrderSms/2026-12-12/CreateOrderSmsTables.sql (tablolar yoksa hiçbir şey yapmaz).
*/
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.OrderSmsSettings', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.OrderSmsSettings', N'IsQuietHoursEnabled') IS NULL
    ALTER TABLE dbo.OrderSmsSettings ADD
        IsQuietHoursEnabled BIT NOT NULL CONSTRAINT DF_OrderSmsSettings_IsQuietHoursEnabled DEFAULT 0,
        QuietHoursStart TIME(0) NOT NULL CONSTRAINT DF_OrderSmsSettings_QuietHoursStart DEFAULT '22:00',
        QuietHoursEnd TIME(0) NOT NULL CONSTRAINT DF_OrderSmsSettings_QuietHoursEnd DEFAULT '09:00';

IF OBJECT_ID(N'dbo.OrderSmsMessages', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.OrderSmsMessages', N'SendAfterDate') IS NULL
    ALTER TABLE dbo.OrderSmsMessages ADD SendAfterDate DATETIME2 NULL;

IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_OrderSmsMessages_Status'
             AND parent_object_id = OBJECT_ID(N'dbo.OrderSmsMessages', N'U')
             AND definition NOT LIKE N'%5%')
BEGIN
    BEGIN TRANSACTION;

    ALTER TABLE dbo.OrderSmsMessages DROP CONSTRAINT CK_OrderSmsMessages_Status;
    ALTER TABLE dbo.OrderSmsMessages WITH CHECK ADD CONSTRAINT CK_OrderSmsMessages_Status CHECK (StatusCode IN (1, 2, 3, 4, 5));

    COMMIT TRANSACTION;
END
