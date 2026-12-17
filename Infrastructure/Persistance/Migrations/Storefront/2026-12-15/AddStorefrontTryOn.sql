/*
    E-Ticaret AI Asistanı — tahmini görsel: ziyaretçi ürünün kendisinde nasıl duracağını görür (boy, kilo, beden ve vücut tipine
    göre, ürünün kendi fotoğrafından üretilir).

      dbo.StorefrontWidgets.IsTryOnEnabled     Ayarlar → Görünüm → Sohbet araçları'ndaki anahtar (varsayılan kapalı; AI kredisi harcar)
      dbo.StorefrontWidgets.TryOnDailyLimit    mağazanın bir günde (Türkiye günü) oluşturabileceği görsel sayısı (varsayılan 20)
      dbo.StorefrontWidgets.IsTryOnPhotoRequired  görsel yalnız ziyaretçinin fotoğrafında hazırlanır (varsayılan açık; kapalıysa
                                               ölçülere göre model üzerinde de hazırlanabilir)
      dbo.StorefrontTryOnImages                istenen görseller: günlük sınır buradan sayılır (StatusCode 1 hazırlanıyor /
                                               2 hazır / 3 oluşturulamadı; 3 sayılmaz). Boy, kilo ve vücut tipi saklanmaz.

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontTryOn.Tables.sql, AppSchemaInstaller);
    API'nin bu sürümü kolonlar olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni
    olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTryOnEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsTryOnEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsTryOnEnabled DEFAULT 0;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'TryOnDailyLimit') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD TryOnDailyLimit INT NOT NULL CONSTRAINT DF_StorefrontWidgets_TryOnDailyLimit DEFAULT 20;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsTryOnPhotoRequired') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsTryOnPhotoRequired BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsTryOnPhotoRequired DEFAULT 1;

IF OBJECT_ID(N'dbo.StorefrontTryOnImages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StorefrontTryOnImages
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_StorefrontTryOnImages PRIMARY KEY DEFAULT NEWID(),
        CompanyId          UNIQUEIDENTIFIER NOT NULL,
        WidgetId           UNIQUEIDENTIFIER NOT NULL,
        SessionId          UNIQUEIDENTIFIER NOT NULL,
        ExternalProductId  NVARCHAR(50)     NOT NULL,
        StatusCode         TINYINT          NOT NULL,
        ImageUrl           NVARCHAR(1000)   NULL,
        CompletedDate      DATETIME2        NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontTryOnImages_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_StorefrontTryOnImages_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_StorefrontTryOnImages_StatusCode CHECK (StatusCode IN (1, 2, 3))
    );
    CREATE INDEX IX_StorefrontTryOnImages_Company_Created
        ON dbo.StorefrontTryOnImages (CompanyId, CreatedDate) INCLUDE (StatusCode);
    CREATE INDEX IX_StorefrontTryOnImages_Session_Status
        ON dbo.StorefrontTryOnImages (SessionId, StatusCode);
END
