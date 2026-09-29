/*
    WmsReturnClaimReasons: iade sebepleri — şirket bazında tek tablo.

    Sebep artık koddur ve açıklaması aynı satırdadır; ayrı açıklama/eşleme tablosu yoktur.
    Belgeler (CompanyId, ReturnCode) ikilisiyle bağlanır: WmsClaimLines.ReturnReasonCode,
    WmsInvoiceLines.ReturnReasonCode, WmsReturnClaims.ReturnReasonCode, WmsReturnClaimLines.ReturnReasonCode.

    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

IF @SystemUserId IS NULL
BEGIN
    RAISERROR(N'dbo.Users bos; once kullanici olusturulmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'dbo.WmsReturnClaimReasons', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimReasons
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimReasons PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        ReturnCode                  NVARCHAR(10)     NOT NULL,
        ReturnReasonDescription     NVARCHAR(200)    NOT NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimReasons_ReturnCode UNIQUE (CompanyId, ReturnCode),
        CONSTRAINT FK_WmsReturnClaimReasons_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimReasons_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimReasons_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

-- Önceki sürümle (şirketsiz kod tablosu + ayrı açıklama/eşleme tabloları) kurulmuş veritabanı temizlenir.
IF OBJECT_ID(N'dbo.WmsReturnClaimReasonMappings', N'U') IS NOT NULL
    DROP TABLE dbo.WmsReturnClaimReasonMappings;
GO

IF OBJECT_ID(N'dbo.WmsReturnClaimReasonDesc', N'U') IS NOT NULL
    DROP TABLE dbo.WmsReturnClaimReasonDesc;
GO

-- İade satırındaki kod alanı (ham sebep WmsClaimLines.ReasonCode'da kalır).
IF COL_LENGTH(N'dbo.WmsClaimLines', N'ReturnReasonCode') IS NULL
    ALTER TABLE dbo.WmsClaimLines ADD ReturnReasonCode NVARCHAR(10) NULL;
GO

-- Sebep kataloğu: her şirkete varsayılan satırlar açılır; şirket sonradan kendi sebeplerini ekler.
DECLARE @SeedUserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

MERGE dbo.WmsReturnClaimReasons AS target
USING (
    SELECT c.Id AS CompanyId, r.ReturnCode, r.ReturnReasonDescription, r.SortOrder
    FROM dbo.Companies AS c
    CROSS JOIN (VALUES
        (N'BEDEN',     N'Beden / Ölçü Uymadı',             10),
        (N'RENK',      N'Renk Beklenenden Farklı',         20),
        (N'BEGENMEDI', N'Beğenmedi / Vazgeçti',            30),
        (N'KALITE',    N'Kalite Beklentiyi Karşılamadı',   40),
        (N'FARKLI',    N'Yanlış / Farklı Ürün Gönderildi', 50),
        (N'EKSIK',     N'Eksik Ürün veya Parça',           60),
        (N'HATALI',    N'Ürün Hatalı / Defolu',            70),
        (N'HASARLI',   N'Kargoda Hasar Gördü',             80),
        (N'GECTESLIM', N'Geç Teslimat',                    90),
        (N'DIGER',     N'Diğer',                           99)
    ) AS r(ReturnCode, ReturnReasonDescription, SortOrder)
) AS source
ON target.CompanyId = source.CompanyId AND target.ReturnCode = source.ReturnCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CompanyId, ReturnCode, ReturnReasonDescription, SortOrder)
    VALUES (NEWID(), @SeedUserId, @SeedUserId, source.CompanyId, source.ReturnCode,
            source.ReturnReasonDescription, source.SortOrder);
GO

-- Kod tablosunda karşılığı olmayan eski değerler boşaltılır, yoksa FK kurulamaz.
UPDATE cl
   SET cl.ReturnReasonCode = NULL
  FROM dbo.WmsClaimLines AS cl
 WHERE cl.ReturnReasonCode IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.WmsReturnClaimReasons AS rr
                   WHERE rr.CompanyId = cl.CompanyId AND rr.ReturnCode = cl.ReturnReasonCode);

UPDATE il
   SET il.ReturnReasonCode = NULL
  FROM dbo.WmsInvoiceLines AS il
 WHERE il.ReturnReasonCode IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.WmsReturnClaimReasons AS rr
                   WHERE rr.CompanyId = il.CompanyId AND rr.ReturnCode = il.ReturnReasonCode);
GO

IF OBJECT_ID(N'dbo.FK_WmsClaimLines_ReturnReasons', N'F') IS NULL
    ALTER TABLE dbo.WmsClaimLines ADD CONSTRAINT FK_WmsClaimLines_ReturnReasons
        FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnClaimReasons (CompanyId, ReturnCode);
GO

IF OBJECT_ID(N'dbo.FK_WmsInvoiceLines_ReturnReasons', N'F') IS NULL
    ALTER TABLE dbo.WmsInvoiceLines ADD CONSTRAINT FK_WmsInvoiceLines_ReturnReasons
        FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnClaimReasons (CompanyId, ReturnCode);
GO

SET NOEXEC OFF;
GO
