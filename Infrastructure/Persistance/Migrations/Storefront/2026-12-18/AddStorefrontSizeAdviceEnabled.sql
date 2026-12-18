/*
    Web Sitesi AI Asistanı — "Bedenimi Bul" ile ürün sayfasındaki düğmesi ayrı açılıp kapanır (Ayarlar > Özellikler).

      dbo.StorefrontWidgets.IsSizeAdviceEnabled   1 (varsayılan): asistan sohbette boy ve kiloya göre beden önerir; 0: beden hiç
                                                  önerilmez (sohbette de ürün sayfasında da).
      dbo.StorefrontWidgets.IsSizeFinderEnabled   (var olan kolon) artık yalnız ürün sayfasındaki "Bedenimi Bul" düğmesidir.

    Kolon 1 ile eklenir: bugün sohbette beden her asistanda öneriliyor, düğmesi kapatılmış asistanda da; davranış değişmez.
    İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken de çalışır (gömülü: StorefrontSizeAdviceEnabled.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolon olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i
    biçim metni olarak okur).
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsSizeAdviceEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsSizeAdviceEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsSizeAdviceEnabled DEFAULT (1);
