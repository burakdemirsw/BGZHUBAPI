/*
    E-Ticaret AI Asistanı — Raporlar ekranının kazanç hesabı varsayımları (şirket başına tek kayıt).

      dbo.StorefrontReportSettings  MinutesPerReply: asistanın bir cevabının yerine temsilcinin harcayacağı süre (dakika)
                                    MonthlyWorkHours: bir temsilcinin aylık çalışma saati
                                    HourlyCost: temsilcinin saatlik maliyeti (TL); boşsa maliyet kazancı hesaplanmaz
                                    Kayıt yoksa API'nin varsayılanları kullanılır (StorefrontReportService).

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontReportSettings.Tables.sql,
    AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: yok.
*/
IF OBJECT_ID(N'dbo.StorefrontReportSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontReportSettings
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontReportSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        MinutesPerReply     DECIMAL(6, 2)    NOT NULL,
        MonthlyWorkHours    INT              NOT NULL,
        HourlyCost          DECIMAL(12, 2)   NULL,
        UpdatedByUserId     UNIQUEIDENTIFIER NULL,
        CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontReportSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_StorefrontReportSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontReportSettings_Minutes CHECK (MinutesPerReply > 0),
        CONSTRAINT CK_StorefrontReportSettings_Hours CHECK (MonthlyWorkHours > 0),
        CONSTRAINT CK_StorefrontReportSettings_Cost CHECK (HourlyCost IS NULL OR HourlyCost >= 0)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontReportSettings_CompanyId'
                 AND object_id = OBJECT_ID(N'dbo.StorefrontReportSettings'))
    CREATE UNIQUE INDEX IX_StorefrontReportSettings_CompanyId ON dbo.StorefrontReportSettings (CompanyId);
