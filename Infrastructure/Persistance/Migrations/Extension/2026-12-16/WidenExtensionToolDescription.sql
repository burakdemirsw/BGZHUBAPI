/*
    AI araç açıklaması 1000 karakteri aşabiliyor (trendyol_send_invoice_link 1211): API açılışındaki eşitleme
    (ExtensionFunctionToolSyncHostedService) bütün araçları tek kayıtla yazdığından tek uzun açıklama eşitlemenin tamamını
    düşürüyordu; yeni araç tabloya eklenmiyor, değişen açıklama / parametreler yazılmıyordu (1.0.0.115'ten beri).
    ToolDescription 4000 karaktere genişletilir (EF: AIMessageDbContext → HasMaxLength(4000)).

    İdempotenttir: kolon zaten 4000 ya da daha genişse bir şey yapmaz. Veri kaybı olmaz (yalnız genişletir).
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

IF EXISTS (
    SELECT 1
    FROM sys.columns c
    WHERE c.object_id = OBJECT_ID(N'dbo.ExtensionFunctionTools')
      AND c.name = N'ToolDescription'
      AND c.max_length <> -1
      AND c.max_length < 8000)
BEGIN
    ALTER TABLE dbo.ExtensionFunctionTools ALTER COLUMN ToolDescription NVARCHAR(4000) NOT NULL;
END;

SELECT c.name, TYPE_NAME(c.user_type_id) AS TypeName, c.max_length / 2 AS MaxChars, c.is_nullable
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'dbo.ExtensionFunctionTools') AND c.name = N'ToolDescription';
