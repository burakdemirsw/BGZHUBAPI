-- =====================================================================================
-- dbo.ReleaseNotes: client ve API sürümlerinin müşteriye yönelik değişiklik notları (Sürüm Notları sayfası).
--   Target          : 'Client' ya da 'Api'
--   Version         : sürüm numarası (ör. 1.0.0.12); aynı uygulamada bir sürümün tek notu olur
--   Content         : ekran adı başlık, altında "- " ile maddeler; girintili satır önceki maddenin devamı
--   IsEditedInPanel : panelden eklendi / düzeltildiyse 1; yayın aracı notu dosyadakiyle değiştirmez
--   IsDeleted       : panelden silindiyse 1; listede görünmez, yayın aracı dosyasından yeniden eklemez
-- Yayın aracı (client reposunda tools/publish) her yayında v<sürüm>.txt dosyalarını gönderir; olmayan not eklenir,
-- değişen güncellenir.
--
-- API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: ReleaseNotes.Tables.sql). Elle çalıştırmak da
-- güvenlidir: tablo varsa bir şey yapmaz. GO ve süslü parantez kullanılmaz (EF ExecuteSqlRaw).
-- =====================================================================================
IF OBJECT_ID(N'dbo.ReleaseNotes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ReleaseNotes
    (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ReleaseNotes PRIMARY KEY CONSTRAINT DF_ReleaseNotes_Id DEFAULT (NEWID()),
        Target NVARCHAR(10) NOT NULL,
        Version NVARCHAR(30) NOT NULL,
        ReleaseDate DATETIME2 NULL,
        Content NVARCHAR(MAX) NOT NULL,
        IsEditedInPanel BIT NOT NULL CONSTRAINT DF_ReleaseNotes_IsEditedInPanel DEFAULT (0),
        IsDeleted BIT NOT NULL CONSTRAINT DF_ReleaseNotes_IsDeleted DEFAULT (0),
        CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_ReleaseNotes_CreatedDate DEFAULT (GETDATE()),
        UpdatedDate DATETIME2 NOT NULL CONSTRAINT DF_ReleaseNotes_UpdatedDate DEFAULT (GETDATE())
    );

    CREATE UNIQUE INDEX UX_ReleaseNotes_Target_Version ON dbo.ReleaseNotes (Target, Version);
END;

-- IsDeleted sonradan eklendi: tabloyu ilk hâliyle kurmuş veritabanında kolon eklenir
IF COL_LENGTH(N'dbo.ReleaseNotes', N'IsDeleted') IS NULL
    ALTER TABLE dbo.ReleaseNotes ADD IsDeleted BIT NOT NULL CONSTRAINT DF_ReleaseNotes_IsDeleted DEFAULT (0);
