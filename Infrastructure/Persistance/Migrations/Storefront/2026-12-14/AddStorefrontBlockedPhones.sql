/*
    E-Ticaret AI Asistanı — engelli numaralar: bu listedeki cep telefonuyla sitedeki sohbete yazılamaz.

      dbo.StorefrontBlockedPhones   şirketin engelli numaraları (Phone 5XXXXXXXXX, şirkette benzersiz; Note yalnız panelde görünür)

    Sohbetler'den daha önce engellenen kişilerin numaraları da listeye yazılır. API yayınlanana kadar sohbetten engellenen
    kişi listeye girmez; bu yüzden script API yayınından sonra bir kez daha çalıştırılır.

    Önkoşul: AddStorefrontConversationTools.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.StorefrontBlockedPhones', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontBlockedPhones
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontBlockedPhones PRIMARY KEY DEFAULT NEWID(),
        CompanyId       UNIQUEIDENTIFIER NOT NULL,
        Phone           NVARCHAR(20)     NOT NULL,
        Note            NVARCHAR(200)    NULL,
        CreatedByUserId UNIQUEIDENTIFIER NULL,
        CreatedDate     DATETIME2        NOT NULL CONSTRAINT DF_StorefrontBlockedPhones_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate     DATETIME2        NOT NULL CONSTRAINT DF_StorefrontBlockedPhones_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UX_StorefrontBlockedPhones_Company_Phone ON dbo.StorefrontBlockedPhones (CompanyId, Phone);
END
GO

-- Sohbetlerden engellenmiş numaralar
WITH Blocked AS
(
    SELECT s.CompanyId, s.VisitorPhone, s.BlockedByUserId, s.BlockedDate,
           ROW_NUMBER() OVER (PARTITION BY s.CompanyId, s.VisitorPhone ORDER BY s.BlockedDate) AS RowNo
    FROM dbo.StorefrontChatSessions s
    WHERE s.IsBlocked = 1 AND s.VisitorPhone <> N''
)
INSERT INTO dbo.StorefrontBlockedPhones (CompanyId, Phone, CreatedByUserId, CreatedDate, UpdatedDate)
SELECT b.CompanyId, b.VisitorPhone, b.BlockedByUserId,
       COALESCE(b.BlockedDate, SYSUTCDATETIME()), COALESCE(b.BlockedDate, SYSUTCDATETIME())
FROM Blocked b
WHERE b.RowNo = 1
  AND NOT EXISTS (SELECT 1 FROM dbo.StorefrontBlockedPhones p WHERE p.CompanyId = b.CompanyId AND p.Phone = b.VisitorPhone);
GO
