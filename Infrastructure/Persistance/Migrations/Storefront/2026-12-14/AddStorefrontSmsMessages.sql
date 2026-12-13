/*
    E-Ticaret AI Asistanı — gönderilen SMS'lerin kaydı (SMS Raporu ekranı).

      dbo.StorefrontSmsMessages   asistanın gönderdiği her SMS denemesi
                                  SmsType: stock_alert, price_alert, verification_code, transfer_reminder, transfer_paid
                                  Message: giden metin; doğrulama kodunun kendisi yazılmaz

    Sohbete FK yoktur: kayıt ayrı bağlantıdan yazılır, sohbet satırını bekletmez.
    Kayıt tutulmadan önce giden "gelince / fiyatı düşünce haber ver" SMS'leri kendi tablolarından taşınır (metinleri ve
    sağlayıcıları bilinmez); eski doğrulama kodu ve havale SMS'leri kaydedilmediği için geri getirilemez.

    Önkoşul: 2026-12-13/AddStorefrontStockAlerts.sql, AddStorefrontPriceAlerts.sql. API'den önce çalıştırılır; eski API'yi
    etkilemez. İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.StorefrontSmsMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontSmsMessages
    (
        Id                UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontSmsMessages PRIMARY KEY NONCLUSTERED DEFAULT NEWID(),
        CompanyId         UNIQUEIDENTIFIER NOT NULL,
        SessionId         UNIQUEIDENTIFIER NOT NULL,
        SmsType           NVARCHAR(30)     NOT NULL,
        Phone             NVARCHAR(10)     NOT NULL,
        Message           NVARCHAR(1000)   NULL,
        ProviderCode      NVARCHAR(50)     NULL,
        IsSent            BIT              NOT NULL,
        ProviderMessageId NVARCHAR(100)    NULL,
        ErrorMessage      NVARCHAR(500)    NULL,
        CreatedDate       DATETIME2        NOT NULL CONSTRAINT DF_StorefrontSmsMessages_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate       DATETIME2        NOT NULL CONSTRAINT DF_StorefrontSmsMessages_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    -- Rapor hep şirket + dönemle okunur
    CREATE CLUSTERED INDEX IX_StorefrontSmsMessages_Company_Date ON dbo.StorefrontSmsMessages (CompanyId, CreatedDate);
END
GO

-- Kayıt tutulmadan önceki haber SMS'leri. Aynı numaraya birden çok seçenek için giden tek SMS tek satır olur; SMS'i zaten
-- kaydedilmiş haber (gönderim anına 10 saniyeden yakın satır) yeniden eklenmez.
INSERT INTO dbo.StorefrontSmsMessages (Id, CompanyId, SessionId, SmsType, Phone, Message, ProviderCode, IsSent, ErrorMessage, CreatedDate, UpdatedDate)
SELECT NEWID(), a.CompanyId, a.SessionId, a.SmsType, a.Phone, NULL, NULL, 1, NULL, a.SentDate, a.SentDate
FROM (SELECT CompanyId, SmsType, Phone, ExternalProductId, MIN(SentDate) AS SentDate,
             CAST(MIN(CAST(SessionId AS CHAR(36))) AS UNIQUEIDENTIFIER) AS SessionId
      FROM (SELECT CompanyId, SessionId, N'stock_alert' AS SmsType, Phone, ExternalProductId, SentDate
            FROM dbo.StorefrontStockAlerts WHERE StatusCode = 3 AND SentDate IS NOT NULL
            UNION ALL
            SELECT CompanyId, SessionId, N'price_alert', Phone, ExternalProductId, SentDate
            FROM dbo.StorefrontPriceAlerts WHERE StatusCode = 3 AND SentDate IS NOT NULL) sent
      GROUP BY CompanyId, SmsType, Phone, ExternalProductId, DATEADD(MINUTE, DATEDIFF(MINUTE, 0, SentDate), 0)) a
WHERE NOT EXISTS (SELECT 1
                  FROM dbo.StorefrontSmsMessages m
                  WHERE m.CompanyId = a.CompanyId AND m.SmsType = a.SmsType AND m.Phone = a.Phone
                    AND ABS(DATEDIFF(SECOND, m.CreatedDate, a.SentDate)) <= 10);
GO
