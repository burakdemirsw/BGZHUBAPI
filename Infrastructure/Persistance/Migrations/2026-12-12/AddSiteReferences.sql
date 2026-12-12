/*
    dbo.SiteReferences: ana sayfada (/home) logosuyla gösterilen referans firmalar. Referanslar ekranından
    (/admin/site-references, yalnız Sistem Yöneticisi) yönetilir.
      SiteUrl     : firmanın sitesi; boşsa logo bağlantısız gösterilir
      LogoUrl     : logonun https adresi; boşsa firmanın adı yazıyla gösterilir
      IsLogoLight : logo beyaz / açık renkliyse 1 (koyu zeminde gösterilir)
      OrderIndex  : ana sayfadaki sıra (1'den başlar)

    İlk kayıtlar raftakip.com ve bogazicisoft.com'daki referanslardır; yalnız tablo boşken yazılır (panelden silinen
    referans script yeniden çalışınca geri gelmez). Matintech ve Brandise'ın logosu o sitelerde yoktur, adıyla görünür.

    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.SiteReferences', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SiteReferences
    (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SiteReferences PRIMARY KEY CONSTRAINT DF_SiteReferences_Id DEFAULT (NEWID()),
        Name NVARCHAR(100) NOT NULL,
        SiteUrl NVARCHAR(500) NULL,
        LogoUrl NVARCHAR(500) NULL,
        IsLogoLight BIT NOT NULL CONSTRAINT DF_SiteReferences_IsLogoLight DEFAULT (0),
        OrderIndex INT NOT NULL CONSTRAINT DF_SiteReferences_OrderIndex DEFAULT (0),
        IsActive BIT NOT NULL CONSTRAINT DF_SiteReferences_IsActive DEFAULT (1),
        CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_SiteReferences_CreatedDate DEFAULT (GETUTCDATE()),
        UpdatedDate DATETIME2 NOT NULL CONSTRAINT DF_SiteReferences_UpdatedDate DEFAULT (GETUTCDATE())
    );

    CREATE UNIQUE INDEX UX_SiteReferences_Name ON dbo.SiteReferences (Name);
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SiteReferences)
BEGIN
    INSERT INTO dbo.SiteReferences (OrderIndex, Name, SiteUrl, LogoUrl, IsLogoLight)
    VALUES
        (1, N'Esra Helvacı', N'https://www.esrahelvaci.com', N'https://raftakip.com/assets/images/customers/esra-helvaci/logo.svg', 0),
        (2, N'Void', N'https://voidtr.com', N'https://raftakip.com/assets/images/customers/void/logo.png', 1),
        (3, N'Levidor', N'https://www.levidor.com.tr', N'https://raftakip.com/assets/images/customers/levidor/logo.png', 1),
        (4, N'Antioch', N'https://www.antiochmen.com', N'https://raftakip.com/assets/images/customers/antioch/logo.png', 0),
        (5, N'Vamos', N'https://vamosclo.com', N'https://raftakip.com/assets/images/customers/vamos/logo.png', 0),
        (6, N'Assur', N'https://www.assurplus.com.tr', N'https://raftakip.com/assets/images/customers/assur/logo.png', 0),
        (7, N'Cigit', N'https://www.cigit.com.tr', N'https://raftakip.com/assets/images/customers/cigit/logo.jpg', 0),
        (8, N'Olcay Store', N'https://www.olcaystore.com', N'https://raftakip.com/assets/images/customers/olcay/logo.svg', 0),
        (9, N'Polar Star Jr', N'https://polarstarjr.com', N'https://raftakip.com/assets/images/customers/polarstar/logo.png', 0),
        (10, N'Davye', N'https://www.davye.com', N'https://raftakip.com/assets/images/customers/davye/logo.png', 0),
        (11, N'Hafka Giyim', N'https://www.hafkagiyim.com', N'https://raftakip.com/assets/images/customers/hafka/logo.png', 1),
        (12, N'Ahel Tasarım', N'https://www.aheltasarim.com.tr', N'https://raftakip.com/assets/images/customers/ahel/logo.png', 1),
        (13, N'Atlas Kırtasiye', N'https://atlaskirtasiye.com', N'https://raftakip.com/assets/images/customers/atlas/logo.svg', 1),
        (14, N'Five Scarf', N'https://www.fivescarf.com', N'https://raftakip.com/assets/images/customers/fivescarf/logo.svg', 0),
        (15, N'Lijuri', N'https://www.lijuri.com', N'https://raftakip.com/assets/images/customers/lijuri/logo.png', 0),
        (16, N'Sobe İstanbul', N'https://www.instagram.com/sobe_istanbul/', N'https://raftakip.com/assets/images/customers/sobe/logo.png', 0),
        (17, N'Outfit Man', N'https://www.outfit-man.com', N'https://raftakip.com/assets/images/customers/outfit-man/logo.jpg', 0),
        (18, N'Osteos Wear', N'https://osteoswear.com', N'https://raftakip.com/assets/images/customers/osteos/logo.jpg', 0),
        (19, N'Melih Günal Ecza Deposu', NULL, N'https://raftakip.com/assets/images/customers/melih-gunal/logo-white.png', 1),
        (20, N'Miss Rouge', N'https://www.missrouge.com.tr', N'https://raftakip.com/assets/images/customers/miss-rouge/logo.png', 1),
        (21, N'Daymod', N'https://www.daymod.com', N'https://raftakip.com/assets/images/customers/daymod/logo.jpg', 0),
        (22, N'Explosion', N'https://www.explosion.com.tr', N'https://raftakip.com/assets/images/customers/explosion/logo.png', 1),
        (23, N'Lizge', N'https://www.lizge.com.tr', N'https://raftakip.com/assets/images/customers/lizge/logo.png', 1),
        (24, N'İmza', N'https://imza.com.tr', N'https://raftakip.com/assets/images/customers/imza/logo.svg', 1),
        (25, N'Kadir Büyükkaya', N'https://kadirbuyukkayashop.com', N'https://raftakip.com/assets/images/customers/kadir-buyukkaya/logo.png', 1),
        (26, N'Manu Atelier', N'https://tr.manuatelier.com', N'https://raftakip.com/assets/images/customers/manu-atelier/logo.png', 0),
        (27, N'Monamise', N'https://www.monamise.com.tr', N'https://raftakip.com/assets/images/customers/monamise/logo.png', 1),
        (28, N'Ahlemden', N'https://ahlemden.com', N'https://raftakip.com/assets/images/customers/ahlemden/logo.png', 1),
        (29, N'Elele Baby', N'https://www.elelebaby.com', N'https://raftakip.com/assets/images/customers/elele/logo.svg', 0),
        (30, N'Erşan Giyim', N'https://ersangiyim.com', N'https://raftakip.com/assets/images/customers/ersan/logo.png', 1),
        (31, N'Matintech', NULL, NULL, 0),
        (32, N'Brandise', NULL, NULL, 0);
END;
GO

SELECT COUNT(*) AS ReferenceCount, SUM(CAST(IsLogoLight AS INT)) AS LightLogoCount FROM dbo.SiteReferences;
GO
