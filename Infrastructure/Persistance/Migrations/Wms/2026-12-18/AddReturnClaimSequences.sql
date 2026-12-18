/*
    Sipariş Takip & İade: iade talebi numarasının (1-RC-{sıra}) sayacı kendi tablosuna geçer: dbo.WmsReturnClaimSequences.
    Önceden WMS'in sayaç tablosundaki (dbo.WmsCodeSequences) 'RC' satırıydı. WMS'in tabloları ana veritabanından
    kaldırılıyor (WMS verisi firma veritabanındadır, CLAUDE.md 5.8); Sipariş Takip & İade ana veritabanında kalır.

    Yalnız ana veritabanında (BgzHub) çalışır, firma veritabanlarına basılmaz (Update-CompanyDatabases.ps1 de reddeder).
    Tekrar çalıştırılabilir:
      - Tablo yoksa açılır.
      - Şirket başına satır, eski 'RC' sayacı ile şirketin en büyük 1-RC-{n} numarasının büyüğüyle açılır ya da yükseltilir;
        sayaç hiçbir zaman düşürülmez.
    Sıra: API yayınından ÖNCE bir kez (yeni API tabloyu bulsun), yayından SONRA bir kez daha (yayın sırasında eski API'nin
    verdiği numaralar da sayılsın). Kod sıradaki numara kullanılmışsa zaten en büyük numaradan devam eder.
    Eski 'RC' satırı burada silinmez; dbo.WmsCodeSequences ortak tanımlarla birlikte kaldırılır.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'BgzHub'
    THROW 50000, N'Bu script yalnız ana veritabanında (BgzHub) çalışır.', 1;

IF OBJECT_ID(N'dbo.WmsReturnClaimSequences', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimSequences
    (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimSequences PRIMARY KEY DEFAULT NEWID(),
        CompanyId           UNIQUEIDENTIFIER NOT NULL,
        LastNumber          BIGINT           NOT NULL DEFAULT 0,
        CreatedUserId       UNIQUEIDENTIFIER NOT NULL,
        CreatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId   UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate         DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimSequences_Company UNIQUE (CompanyId),
        CONSTRAINT FK_WmsReturnClaimSequences_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimSequences_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimSequences_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
    PRINT N'dbo.WmsReturnClaimSequences açıldı.';
END

-- Sistem kullanıcısı: dbo.Users'taki en eski kullanıcı (WMS başlangıç verisiyle aynı kural).
DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.Users ORDER BY CreatedDate, Id);

CREATE TABLE #Source (CompanyId UNIQUEIDENTIFIER NOT NULL, LastNumber BIGINT NOT NULL);

INSERT #Source (CompanyId, LastNumber)
SELECT CompanyId, MAX(TRY_CAST(SUBSTRING(ClaimNumber, 6, 30) AS BIGINT))
FROM dbo.WmsReturnClaims
WHERE ClaimNumber LIKE N'1-RC-%' AND TRY_CAST(SUBSTRING(ClaimNumber, 6, 30) AS BIGINT) IS NOT NULL
GROUP BY CompanyId;

-- Eski sayaç, tablo henüz kaldırılmadıysa.
IF OBJECT_ID(N'dbo.WmsCodeSequences', N'U') IS NOT NULL
    EXEC (N'INSERT #Source (CompanyId, LastNumber) SELECT CompanyId, LastNumber FROM dbo.WmsCodeSequences WHERE SequenceCode = N''RC''');

DECLARE @Changes TABLE (Action NVARCHAR(10));

MERGE dbo.WmsReturnClaimSequences WITH (HOLDLOCK) AS t
USING (SELECT CompanyId, MAX(LastNumber) AS LastNumber FROM #Source GROUP BY CompanyId) AS s
    ON t.CompanyId = s.CompanyId
WHEN MATCHED AND t.LastNumber < s.LastNumber THEN
    UPDATE SET LastNumber = s.LastNumber, UpdatedDate = GETUTCDATE()
WHEN NOT MATCHED BY TARGET THEN
    INSERT (CompanyId, LastNumber, CreatedUserId, LastUpdatedUserId)
    VALUES (s.CompanyId, s.LastNumber, @SystemUserId, @SystemUserId)
OUTPUT $action INTO @Changes;

SELECT CONCAT(N'Sayaç: ', (SELECT COUNT(*) FROM @Changes WHERE Action = N'INSERT'), N' şirket açıldı, ',
              (SELECT COUNT(*) FROM @Changes WHERE Action = N'UPDATE'), N' şirket yükseltildi; toplam ',
              (SELECT COUNT(*) FROM dbo.WmsReturnClaimSequences), N' şirket.') AS Sonuc;

DROP TABLE #Source;
