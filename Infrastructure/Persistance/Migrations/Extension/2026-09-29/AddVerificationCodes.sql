-- VerificationCodes: müşteriye SMS ile gönderilen doğrulama kodları.
-- ReferenceNumber belgeyi taşır (sipariş / fatura numarası), sağlayıcı ExtensionDefinitions (Id) ile bağlanır.
-- Kod 6 hanedir ve baştaki sıfırlar korunsun diye NCHAR(6) tutulur.
-- Yaşam döngüsü: oluşturmada IsActive = 0 (henüz gönderilmedi) → SMS iletilince 1 → doğrulanınca tekrar 0.
-- Aynı belge için birden çok kod istenebilir; eski kodlar iptal edilmez, ExpireDate ile düşer.
-- Script tekrar çalıştırılabilir.

IF OBJECT_ID(N'dbo.VerificationCodes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VerificationCodes
    (
        Id              UNIQUEIDENTIFIER NOT NULL,
        ReferenceNumber NVARCHAR(100)    NOT NULL,
        CompanyId       UNIQUEIDENTIFIER NOT NULL,
        ExtensionId     UNIQUEIDENTIFIER NOT NULL,
        ExtensionCode   NVARCHAR(50)     NOT NULL,
        [Key]           NCHAR(6)         NOT NULL,
        IsActive        BIT              NOT NULL,
        ExpireDate      DATETIME2        NOT NULL,
        CreatedDate     DATETIME2        NOT NULL,
        UpdatedDate     DATETIME2        NOT NULL,

        CONSTRAINT PK_VerificationCodes PRIMARY KEY (Id),
        CONSTRAINT FK_VerificationCodes_Companies
            FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id),
        CONSTRAINT FK_VerificationCodes_ExtensionDefinitions
            FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id),
        CONSTRAINT FK_VerificationCodes_ExtensionCode
            FOREIGN KEY (ExtensionCode) REFERENCES dbo.ExtensionDefinitions(Code)
    );
END
GO

-- Kod kolonu sonradan eklendi: mevcut satırlar ExtensionId'den doldurulur.
IF COL_LENGTH(N'dbo.VerificationCodes', N'ExtensionCode') IS NULL
BEGIN
    ALTER TABLE dbo.VerificationCodes ADD ExtensionCode NVARCHAR(50) NULL;
END
GO

IF COL_LENGTH(N'dbo.VerificationCodes', N'ExtensionCode') IS NOT NULL
   AND EXISTS (SELECT 1 FROM dbo.VerificationCodes WHERE ExtensionCode IS NULL)
BEGIN
    UPDATE vc
       SET vc.ExtensionCode = ed.Code
      FROM dbo.VerificationCodes AS vc
      JOIN dbo.ExtensionDefinitions AS ed ON ed.Id = vc.ExtensionId
     WHERE vc.ExtensionCode IS NULL;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID(N'dbo.VerificationCodes') AND name = N'ExtensionCode' AND is_nullable = 1)
   AND NOT EXISTS (SELECT 1 FROM dbo.VerificationCodes WHERE ExtensionCode IS NULL)
BEGIN
    ALTER TABLE dbo.VerificationCodes ALTER COLUMN ExtensionCode NVARCHAR(50) NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.FK_VerificationCodes_ExtensionCode', N'F') IS NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.VerificationCodes WHERE ExtensionCode IS NULL)
    ALTER TABLE dbo.VerificationCodes ADD CONSTRAINT FK_VerificationCodes_ExtensionCode
        FOREIGN KEY (ExtensionCode) REFERENCES dbo.ExtensionDefinitions(Code);
GO

-- Süre kolonu sonradan eklendi: mevcut satırlar oluşturma anında dolmuş sayılır.
IF COL_LENGTH(N'dbo.VerificationCodes', N'ExpireDate') IS NULL
BEGIN
    ALTER TABLE dbo.VerificationCodes ADD ExpireDate DATETIME2 NOT NULL
        CONSTRAINT DF_VerificationCodes_ExpireDate DEFAULT (SYSUTCDATETIME());
    ALTER TABLE dbo.VerificationCodes DROP CONSTRAINT DF_VerificationCodes_ExpireDate;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.VerificationCodes') AND name = N'idx_VerificationCodes_Lookup')
    CREATE INDEX idx_VerificationCodes_Lookup
        ON dbo.VerificationCodes(CompanyId, ExtensionId, ReferenceNumber, IsActive);

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.VerificationCodes') AND name = N'idx_VerificationCodes_Key')
    CREATE INDEX idx_VerificationCodes_Key
        ON dbo.VerificationCodes(CompanyId, ExtensionId, [Key], IsActive);

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.VerificationCodes') AND name = N'idx_VerificationCodes_ExpireDate')
    CREATE INDEX idx_VerificationCodes_ExpireDate
        ON dbo.VerificationCodes(ExpireDate);
GO

-- Kodun geçerlilik süresi şirket ayarındandır (dbo.CompanySettingDefinitions); varsayılan 120 saniye.
-- Kategori 'security' AddCompanySettingDefinitions.sql ile açılmıştır.
MERGE dbo.CompanySettingDefinitions AS target
USING (VALUES
    (N'verification_code_lifetime_seconds', N'security', N'Doğrulama kodu geçerlilik süresi (sn)',
     N'Müşteriye SMS ile gönderilen doğrulama kodunun kaç saniye geçerli olacağı.',
     N'int', N'number', N'120', N'30', N'900', 20),
    (N'verification_code_resend_interval_seconds', N'security', N'Doğrulama kodu tekrar isteme aralığı (sn)',
     N'Aynı belge (sipariş) için iki kod isteği arasında geçmesi gereken en az süre. 0 = sınırsız.',
     N'int', N'number', N'60', N'0', N'900', 21)
) AS source ([Key], CategoryCode, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
ON target.[Key] = source.[Key]
WHEN NOT MATCHED THEN
    INSERT (Id, [Key], CategoryCode, DisplayName, Description, DataType, InputType, IsRequired,
            DefaultValue, MinValue, MaxValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.[Key], source.CategoryCode, source.DisplayName, source.Description,
            source.DataType, source.InputType, 0,
            source.DefaultValue, source.MinValue, source.MaxValue, source.SortOrder, 1,
            SYSUTCDATETIME(), SYSUTCDATETIME());
GO
