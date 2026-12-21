/*
    Beymen bağlantısından Satıcı Id (seller_id) alanı kaldırılır (2026-12-22).
    Alan yanlışlıkla eklenmişti: istenen numara Boyner'in Mağaza Id'siydi (Boyner'de seller_id zaten var); Beymen Partner
    API'si satıcı numarası istemez. Firmaların bu alana yazdığı değer de silinir. Tekrar çalıştırılabilir.
*/
SET NOCOUNT ON;

DECLARE @ExtensionId UNIQUEIDENTIFIER = (SELECT Id FROM dbo.ExtensionDefinitions WHERE Code = N'beymen');

IF @ExtensionId IS NOT NULL
BEGIN
    DELETE FROM dbo.CompanyExtensionSettings
    WHERE ExtensionId = @ExtensionId AND [Key] = N'seller_id';

    DELETE FROM dbo.ExtensionSettingDefinitions
    WHERE ExtensionId = @ExtensionId AND [Key] = N'seller_id';
END
