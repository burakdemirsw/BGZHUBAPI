/*
    E-Ticaret AI Asistanı — "Kredi / Banka Kartı" ödeme yöntemi.

    API YAYINLANDIKTAN SONRA çalıştırılır: eski API'nin Ödeme Yöntemleri ekranı bu yöntemi tanımaz ve kaydetmeye izin vermez.
    Yöntem eklenince kimsede kendiliğinden açılmaz; mağaza PayTR bilgilerini girip yöntemi açar.

    Önkoşul: AddStorefrontCardPayment.sql.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontPaymentMethods WHERE Code = N'card_online')
    INSERT INTO dbo.StorefrontPaymentMethods (Code, Description, IsCashOnDelivery, SortOrder)
    VALUES (N'card_online', N'Kredi / Banka Kartı', 0, 5);
GO
