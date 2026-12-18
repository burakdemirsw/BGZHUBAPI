/*
    Sohbetler — müşteri şikâyetlerine durum: çözümlendi / çözümlenmedi.

      dbo.InboxComplaints.IsResolved        firma şikâyeti çözümledi mi (yeni kayıt ve eski kayıtlar 0 = çözümlenmedi)
      dbo.InboxComplaints.ResolvedDate      çözümlendi işaretlendiği an (UTC); çözümlenmemişse NULL
      dbo.InboxComplaints.ResolvedByUserId  çözümlendi işaretleyen kullanıcı; çözümlenmemişse NULL

    API'den ÖNCE çalıştırılır (yayındaki eski API yeni kolonları okumaz, bozulmaz). İdempotenttir; tekrar çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.InboxComplaints', N'IsResolved') IS NULL
    ALTER TABLE dbo.InboxComplaints ADD IsResolved BIT NOT NULL CONSTRAINT DF_InboxComplaints_IsResolved DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.InboxComplaints', N'ResolvedDate') IS NULL
    ALTER TABLE dbo.InboxComplaints ADD ResolvedDate DATETIME2 NULL;
GO

IF COL_LENGTH(N'dbo.InboxComplaints', N'ResolvedByUserId') IS NULL
    ALTER TABLE dbo.InboxComplaints ADD ResolvedByUserId UNIQUEIDENTIFIER NULL;
GO

SELECT c.name, t.name AS type_name, c.is_nullable
FROM sys.columns c
JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE c.object_id = OBJECT_ID(N'dbo.InboxComplaints') AND c.name IN (N'IsResolved', N'ResolvedDate', N'ResolvedByUserId');
GO
