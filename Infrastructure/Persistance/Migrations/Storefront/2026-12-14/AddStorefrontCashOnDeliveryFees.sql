/*
    E-Ticaret AI Asistanı — kapıda ödeme ücreti ve üst limiti (ödeme yöntemi başına, Ödeme Yöntemleri ekranından girilir):

      dbo.StorefrontPaymentMethodMappings.MaxOrderAmount   yöntemin sunulduğu en yüksek sepet tutarı (dahil); NULL sınır yok
      dbo.StorefrontPaymentMethodMappings.FeeTiersJson     ücret aralıkları: [{"minAmount":0,"maxAmount":900,"fee":25}, …]; NULL ücret yok
      dbo.StorefrontOrders.PaymentFee                      siparişe eklenen kapıda ödeme ücreti (GrandTotal'e dahil)

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır (eski API yeni kolonları görmez, çalışmaya devam eder).
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontPaymentMethodMappings', N'MaxOrderAmount') IS NULL
    ALTER TABLE dbo.StorefrontPaymentMethodMappings ADD MaxOrderAmount DECIMAL(18, 2) NULL;
GO

IF COL_LENGTH(N'dbo.StorefrontPaymentMethodMappings', N'FeeTiersJson') IS NULL
    ALTER TABLE dbo.StorefrontPaymentMethodMappings ADD FeeTiersJson NVARCHAR(1000) NULL;
GO

IF COL_LENGTH(N'dbo.StorefrontOrders', N'PaymentFee') IS NULL
    ALTER TABLE dbo.StorefrontOrders ADD PaymentFee DECIMAL(18, 2) NOT NULL
        CONSTRAINT DF_StorefrontOrders_PaymentFee DEFAULT 0;
GO
