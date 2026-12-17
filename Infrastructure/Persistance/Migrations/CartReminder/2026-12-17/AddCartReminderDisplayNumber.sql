/*
    Sepet Hatırlatma — ikas ve Shopify (2026-12-17)
    dbo.CartReminderMessages.DisplayNumber: mağaza panelinde görünen numara. OrderNumber kaydın sitedeki anahtarıdır; ikas ve
    Shopify'da ödemenin kimliğidir ve ekranda gösterilmez. Var olan kayıtların hepsi Ticimax'tir: numaraları anahtarlarıdır.
    İdempotent; API açılırken AppSchemaInstaller da çalıştırır (CartReminderDisplayNumber.Fields.sql).
*/
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.CartReminderMessages', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.CartReminderMessages', N'DisplayNumber') IS NULL
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.CartReminderMessages ADD DisplayNumber NVARCHAR(100) NULL;
    EXEC (N'UPDATE dbo.CartReminderMessages SET DisplayNumber = OrderNumber WHERE DisplayNumber IS NULL;');
    COMMIT TRANSACTION;
END;
