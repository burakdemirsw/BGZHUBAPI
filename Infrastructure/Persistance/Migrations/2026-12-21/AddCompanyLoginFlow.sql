/*
    Şirkete özel giriş akışı (kullanıcı isteği, 2026-12-21).

    dbo.Companies.LoginFlowCode    Boşsa giriş her zamanki gibidir (Genel Bakış). Doluysa client girişten sonra akışın
                                   sayfasını açar (constants/login-flows.ts). Ekranı yoktur, yalnız buradan verilir.

    instagram_review               Meta App Review incelemecisi: girişte Eklenti Ayarları'na, Instagram bağlanınca
                                   Sohbetler'e (Instagram) gider. Yalnız "Meta Review" şirketine verilir.

    API'den önce çalıştırılır (yeni API kolonu okur; eski API kolonu bilmez, zararsızdır). İdempotenttir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.Companies', N'LoginFlowCode') IS NULL
    ALTER TABLE dbo.Companies ADD LoginFlowCode NVARCHAR(50) NULL;
GO

UPDATE dbo.Companies
SET LoginFlowCode = N'instagram_review'
WHERE Name = N'Meta Review'
  AND Id IN (SELECT CompanyId FROM dbo.Users WHERE Email = N'metareview@raftakip.com')
  AND ISNULL(LoginFlowCode, N'') <> N'instagram_review';
GO
