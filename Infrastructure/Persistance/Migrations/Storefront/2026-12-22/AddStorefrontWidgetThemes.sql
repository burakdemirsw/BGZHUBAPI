/*
    Web Sitesi AI Asistanı — sohbet penceresinin temaları (Tasarım Ayarları). Temalar 2026-12-22'ye kadar widget.js'teydi;
    artık bütün şirketler için ortak tabloda durur, Sistem Yöneticisi ekrandan ekler / düzeltir, widget config'le okur.

      dbo.StorefrontWidgetThemes  Code: şirket kaydındaki değer (StorefrontWidgets.ThemeCode), değişmez
                                  Css: widget.js'in temel görünümüne eklenen CSS (kök sınıf .sf-theme); Klasik'te boş
                                  SendIcon: gönder simgesi (send / up); HasNewChat: başlıkta "Yeni sohbet" düğmesi
                                  DarkSurface: koyu temanın zemini (vurgu rengi okunur hâle getirilir); açık temada NULL
                                  ShowsFeaturedProducts: açılışta mağazanın ürünleri fotoğraf kartı olarak durur
                                  IsActive: pasif tema seçicide çıkmaz, onu seçmiş şirkette kalır

    Temalar SeedStorefrontWidgetThemes.sql ile yazılır (elle; CSS süslü ayraç içerdiğinden burada yazılamaz).
    İdempotenttir. API açılırken de çalışır (gömülü: StorefrontWidgetThemes.Tables.sql, AppSchemaInstaller). GO ve süslü
    ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: yok.
*/
IF OBJECT_ID(N'dbo.StorefrontWidgetThemes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontWidgetThemes
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontWidgetThemes PRIMARY KEY DEFAULT NEWID(),
        Code                    NVARCHAR(20)     NOT NULL,
        Name                    NVARCHAR(60)     NOT NULL,
        Description             NVARCHAR(200)    NULL,
        AccentColor             NVARCHAR(7)      NULL,
        Css                     NVARCHAR(MAX)    NOT NULL CONSTRAINT DF_StorefrontWidgetThemes_Css DEFAULT N'',
        SendIcon                NVARCHAR(10)     NOT NULL CONSTRAINT DF_StorefrontWidgetThemes_SendIcon DEFAULT N'send',
        HasNewChat              BIT              NOT NULL CONSTRAINT DF_StorefrontWidgetThemes_HasNewChat DEFAULT 0,
        DarkSurface             NVARCHAR(7)      NULL,
        ShowsFeaturedProducts   BIT              NOT NULL CONSTRAINT DF_StorefrontWidgetThemes_Featured DEFAULT 0,
        OrderIndex              INT              NOT NULL CONSTRAINT DF_StorefrontWidgetThemes_OrderIndex DEFAULT 0,
        IsActive                BIT              NOT NULL CONSTRAINT DF_StorefrontWidgetThemes_IsActive DEFAULT 1,
        CreatedDate             DATETIME2        NOT NULL CONSTRAINT DF_StorefrontWidgetThemes_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate             DATETIME2        NOT NULL CONSTRAINT DF_StorefrontWidgetThemes_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontWidgetThemes_Code'
                 AND object_id = OBJECT_ID(N'dbo.StorefrontWidgetThemes'))
    CREATE UNIQUE INDEX IX_StorefrontWidgetThemes_Code ON dbo.StorefrontWidgetThemes (Code);
