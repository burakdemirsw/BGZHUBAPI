/* ═══════════════════════════════════════════════════════════════════════
   Ürün aktarımı (İkas → WMS) ayar tanımları — kurulu veritabanını günceller.
   Varyant tipinin adı (ör. "Renk", "Beden") bu anahtar kelimelerle eşleşerek renk / beden
   kodlarına çevrilir. Yeni bir adlandırma için kod değişmez, şirket değeri veya varsayılan güncellenir.
   İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
   ═══════════════════════════════════════════════════════════════════════ */

SET NOCOUNT ON;

DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 u.Id FROM dbo.Users u ORDER BY u.CreatedDate, u.Id);
IF @SystemUserId IS NULL
BEGIN
    RAISERROR(N'Ayar tanımları yazılamadı: dbo.Users boş.', 16, 1);
    SET NOEXEC ON;
END

MERGE dbo.WmsSettingDefinitions AS target
USING (VALUES
    (N'INTEGRATION', N'ItemImport.ColorVariantKeywords', N'Renk varyant tipi anahtar kelimeleri', N'Ürün aktarımında adı bu kelimelerden birini içeren varyant tipi (virgüllü) renk sayılır.',  N'string', N'text', N'renk,color,colour',      NULL, NULL, 10),
    (N'INTEGRATION', N'ItemImport.SizeVariantKeywords',  N'Beden varyant tipi anahtar kelimeleri', N'Ürün aktarımında adı bu kelimelerden birini içeren varyant tipi (virgüllü) beden sayılır.', N'string', N'text', N'beden,size,numara,olcu', NULL, NULL, 20)
) AS source (CategoryCode, SettingKey, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
ON target.SettingKey = source.SettingKey
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CategoryCode, SettingKey, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CategoryCode, source.SettingKey, source.DisplayName, source.Description,
            source.DataType, source.InputType, source.DefaultValue, source.MinValue, source.MaxValue, source.SortOrder);

SET NOEXEC OFF;
