/*
    Adres formlarının ilçe / mahalle listesi WMS'in tablolarından (WmsDistrict, WmsDistrictDesc, WmsQuarter) kendi
    tablolarına geçer:
      dbo.AddressDistricts   ilçe: kodu (TR.34.xxx), ilin kodu (TR.34), Türkçe adı
      dbo.AddressQuarters    mahalle / köy: ilçesi, adı, beldesi, posta kodu
    Kullanan: Web Sitesi AI Asistanı ve Sosyal Medya AI Asistanı'nın adres formu (StorefrontDbContext, salt okunur). WMS'in
    tabloları ana veritabanından kaldırılıyor (WMS verisi firma veritabanındadır, CLAUDE.md 5.8); WMS'in kendi kopyası
    firma veritabanında durur. Liste bütün şirketler için ortaktır.

    Yalnız ana veritabanında (BgzHub) çalışır. Tekrar çalıştırılabilir: tablolar yoksa açılır, eksik satırlar eklenir, var
    olanlara dokunulmaz. Kaynak ana veritabanındaki WMS tablolarıdır; onlar kaldırıldıysa şablon firma veritabanının
    (BgzFirma_Sablon) kopyası okunur. API yayınından ÖNCE çalıştırılır: yeni API listeyi bu tablolardan okur.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'BgzHub'
    THROW 50000, N'Bu script yalnız ana veritabanında (BgzHub) çalışır.', 1;

IF OBJECT_ID(N'dbo.AddressDistricts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AddressDistricts
    (
        DistrictCode    NVARCHAR(30)  NOT NULL CONSTRAINT PK_AddressDistricts PRIMARY KEY,
        CityCode        NVARCHAR(10)  NOT NULL,
        DistrictName    NVARCHAR(100) NOT NULL,
        IsActive        BIT           NOT NULL CONSTRAINT DF_AddressDistricts_IsActive DEFAULT (1)
    );
    CREATE INDEX IX_AddressDistricts_City ON dbo.AddressDistricts (CityCode) INCLUDE (DistrictName, IsActive);
    PRINT N'dbo.AddressDistricts açıldı.';
END

IF OBJECT_ID(N'dbo.AddressQuarters', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AddressQuarters
    (
        QuarterCode     NVARCHAR(30)  NOT NULL CONSTRAINT PK_AddressQuarters PRIMARY KEY,
        DistrictCode    NVARCHAR(30)  NOT NULL,
        QuarterName     NVARCHAR(100) NOT NULL,
        TownName        NVARCHAR(100) NULL,
        PostalCode      NVARCHAR(10)  NULL,
        IsVillage       BIT           NOT NULL CONSTRAINT DF_AddressQuarters_IsVillage DEFAULT (0),
        IsActive        BIT           NOT NULL CONSTRAINT DF_AddressQuarters_IsActive DEFAULT (1),
        CONSTRAINT FK_AddressQuarters_District FOREIGN KEY (DistrictCode) REFERENCES dbo.AddressDistricts (DistrictCode)
    );
    CREATE INDEX IX_AddressQuarters_District
        ON dbo.AddressQuarters (DistrictCode, QuarterName) INCLUDE (TownName, PostalCode, IsVillage, IsActive);
    PRINT N'dbo.AddressQuarters açıldı.';
END

-- Kaynak: ana veritabanındaki WMS tabloları, yoksa şablon firma veritabanı (orada adlar öneksizdir).
DECLARE @District NVARCHAR(200), @DistrictDesc NVARCHAR(200), @Quarter NVARCHAR(200);
IF OBJECT_ID(N'dbo.WmsDistrict', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.WmsDistrictDesc', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.WmsQuarter', N'U') IS NOT NULL
    SELECT @District = N'dbo.WmsDistrict', @DistrictDesc = N'dbo.WmsDistrictDesc', @Quarter = N'dbo.WmsQuarter';
ELSE IF OBJECT_ID(N'BgzFirma_Sablon.dbo.District', N'U') IS NOT NULL
    SELECT @District = N'BgzFirma_Sablon.dbo.District', @DistrictDesc = N'BgzFirma_Sablon.dbo.DistrictDesc',
           @Quarter = N'BgzFirma_Sablon.dbo.Quarter';
ELSE
    THROW 50001, N'Kaynak bulunamadı: ne ana veritabanında WMS ilçe / mahalle tabloları ne de BgzFirma_Sablon var.', 1;

DECLARE @Sql NVARCHAR(MAX) = N'
INSERT dbo.AddressDistricts (DistrictCode, CityCode, DistrictName, IsActive)
SELECT d.DistrictCode, d.CityCode, dd.DistrictDescription, d.IsActive
FROM ' + @District + N' d
JOIN ' + @DistrictDesc + N' dd ON dd.DistrictCode = d.DistrictCode AND dd.LangCode = N''TR''
WHERE NOT EXISTS (SELECT 1 FROM dbo.AddressDistricts a WHERE a.DistrictCode = d.DistrictCode COLLATE DATABASE_DEFAULT);
SELECT @Districts = @@ROWCOUNT;

INSERT dbo.AddressQuarters (QuarterCode, DistrictCode, QuarterName, TownName, PostalCode, IsVillage, IsActive)
SELECT q.QuarterCode, q.DistrictCode, q.QuarterName, q.TownName, q.PostalCode, q.IsVillage, q.IsActive
FROM ' + @Quarter + N' q
WHERE EXISTS (SELECT 1 FROM dbo.AddressDistricts a WHERE a.DistrictCode = q.DistrictCode COLLATE DATABASE_DEFAULT)
  AND NOT EXISTS (SELECT 1 FROM dbo.AddressQuarters a WHERE a.QuarterCode = q.QuarterCode COLLATE DATABASE_DEFAULT);
SELECT @Quarters = @@ROWCOUNT;';

DECLARE @Districts INT, @Quarters INT;
BEGIN TRANSACTION;
    EXEC sys.sp_executesql @Sql, N'@Districts INT OUTPUT, @Quarters INT OUTPUT', @Districts OUTPUT, @Quarters OUTPUT;
COMMIT TRANSACTION;

SELECT CONCAT(N'Kaynak: ', @District, N'. Eklenen: ', @Districts, N' ilçe, ', @Quarters, N' mahalle / köy. Toplam: ',
              (SELECT COUNT(*) FROM dbo.AddressDistricts), N' ilçe, ', (SELECT COUNT(*) FROM dbo.AddressQuarters),
              N' mahalle / köy.') AS Sonuc;
