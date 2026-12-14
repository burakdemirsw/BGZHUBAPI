/*
    E-Ticaret AI Asistanı — sohbetten sipariş alma açılıp kapatılabilir.

      dbo.StorefrontWidgets  IsOrderEnabled (varsayılan açık): sohbetten sepet ve sipariş alınır; kapalıyken asistan ürün
                             danışmanıdır.

    Kolon ilk kez eklenirken ikas sitelerinde kapalı yazılır: onlarda asistan bugüne kadar sipariş almıyordu, mağaza ayarlardan
    açınca almaya başlar. Ticimax sitelerinde hiçbir şey değişmez.

    İdempotenttir: kolon varsa hiçbir kayıt değişmez. API açılırken de çalışır (gömülü: StorefrontOrderEnabled.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolon olmadan sohbetleri okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim
    metni olarak okur). Yeni kolon aynı toplu işte doğrudan kullanılamadığı için güncelleme sp_executesql iledir.
    Önkoşul: CreateStorefrontTables.sql.
*/
SET XACT_ABORT ON;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsOrderEnabled') IS NULL
BEGIN
    BEGIN TRANSACTION;

    ALTER TABLE dbo.StorefrontWidgets
        ADD IsOrderEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsOrderEnabled DEFAULT 1;

    EXEC sys.sp_executesql N'
        UPDATE w
        SET w.IsOrderEnabled = 0
        FROM dbo.StorefrontWidgets AS w
        INNER JOIN dbo.CompanyExtensions AS ce ON ce.Id = w.CompanyExtensionId
        INNER JOIN dbo.ExtensionDefinitions AS d ON d.Id = ce.ExtensionId
        WHERE d.Code COLLATE Turkish_CI_AS = N''ikas'';';

    COMMIT TRANSACTION;
END
