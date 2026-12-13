/*
    AI Sohbet'in okuma prosedürlerinin müşterinin Nebim veritabanına kurulması (Nebim hazırlığı).

      dbo.NebimProcedureSetups  şirket başına tek kayıt: son kurulumun sonucu, kurulu / toplam nesne sayısı, kurulamayanlar.
                                Kurulu sürümün asıl kaydı müşterinin Nebim'indedir; bu tablo ekran ve sohbet içindir.

    API'den ÖNCE çalıştırılır (tablo yokken API çalışır ama kurulum sonucu kaydedilemez). Kolon boyları
    Persistance/Context/AIMessageDbContext.cs ile aynıdır. İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.NebimProcedureSetups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NebimProcedureSetups
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_NebimProcedureSetups PRIMARY KEY DEFAULT NEWID(),
        CompanyId      UNIQUEIDENTIFIER NOT NULL,
        Status         NVARCHAR(30)     NOT NULL,
        PackageVersion NVARCHAR(64)     NOT NULL,
        TotalCount     INT              NOT NULL,
        InstalledCount INT              NOT NULL,
        Message        NVARCHAR(1000)   NULL,
        IssuesJson     NVARCHAR(MAX)    NULL,
        CheckedDate    DATETIME2        NOT NULL,
        CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_NebimProcedureSetups_CreatedDate DEFAULT GETDATE(),
        UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_NebimProcedureSetups_UpdatedDate DEFAULT GETDATE(),
        CONSTRAINT FK_NebimProcedureSetups_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX UX_NebimProcedureSetups_CompanyId ON dbo.NebimProcedureSetups (CompanyId);
END
GO
