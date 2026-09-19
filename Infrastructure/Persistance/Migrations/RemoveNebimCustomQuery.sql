/*
    nebim_custom_query yapısı kaldırılır:
      1) Bilgi tabanında (AiKnowledges) modele nebim_custom_query tool'unu çağırmasını söyleyen talimat paragrafı silinir.
         Kayıt yalnızca bu paragraftan oluşuyorsa kayıt silinir; guidance override ise koddaki varsayılan metin devreye girer.
      2) NebimCustomQueryExecutionLogs tablosu kaldırılır.

    Farklı yazılmış ve hâlâ nebim_custom_query geçen kayıt kalırsa script sonunda listelenir; elle düzeltilmelidir.
    Script tekrar çalıştırılabilir ve tek transaction içinde çalışır; hata olursa hiçbir değişiklik kalmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Instruction NVARCHAR(MAX) =
        N'If built-in Nebim tools cannot fully satisfy the user request, call the nebim_custom_query tool before saying no data is available. '
      + N'Put the full request (product code, date range, customer, warehouse, and other constraints) into the tool''s request parameter as a single sentence. '
      + N'If the tool cannot return data, state that clearly and do not invent results. '
      + N'If nebim_custom_query returns a result, do not call any additional tools for the same question; generate the answer only from that result.';

    DECLARE @Crlf NCHAR(2) = NCHAR(13) + NCHAR(10);
    DECLARE @Lf NCHAR(1) = NCHAR(10);
    DECLARE @Updated TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);

    -- ══════════════════════════════════════════════════════════════
    -- 1) BİLGİ TABANI TALİMATI
    -- ══════════════════════════════════════════════════════════════

    -- Paragrafla birlikte ayırıcı boş satır da silinir ki metinde boşluk kalmasın.
    UPDATE dbo.AiKnowledges
    SET Value = REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(Value,
                    @Instruction + @Crlf + @Crlf, N''),
                    @Instruction + @Lf + @Lf, N''),
                    @Crlf + @Crlf + @Instruction, N''),
                    @Lf + @Lf + @Instruction, N''),
                    @Instruction, N''),
        UpdatedDate = SYSUTCDATETIME()
    OUTPUT inserted.Id INTO @Updated (Id)
    WHERE CHARINDEX(@Instruction, Value) > 0;

    -- Yalnızca bu talimattan oluşan (artık boş kalan) kayıtlar silinir; önceden boş olan kayıtlara dokunulmaz.
    DELETE k
    FROM dbo.AiKnowledges k
    INNER JOIN @Updated u ON u.Id = k.Id
    WHERE LEN(REPLACE(REPLACE(REPLACE(REPLACE(k.Value, NCHAR(13), N''), NCHAR(10), N''), NCHAR(9), N''), N' ', N'')) = 0;

    SELECT
        (SELECT COUNT(*) FROM @Updated) AS TemizlenenKayit,
        (SELECT COUNT(*) FROM @Updated u WHERE NOT EXISTS (SELECT 1 FROM dbo.AiKnowledges k WHERE k.Id = u.Id)) AS SilinenKayit;

    -- Metni farklı olduğu için otomatik temizlenemeyenler (boş sonuç beklenir):
    SELECT Id, Prop, LEFT(Value, 300) AS ValuePreview
    FROM dbo.AiKnowledges
    WHERE CHARINDEX(N'nebim_custom_query', Value) > 0;

    -- ══════════════════════════════════════════════════════════════
    -- 2) KALDIRILAN TABLO
    -- ══════════════════════════════════════════════════════════════

    IF OBJECT_ID(N'dbo.NebimCustomQueryExecutionLogs', N'U') IS NOT NULL
        DROP TABLE dbo.NebimCustomQueryExecutionLogs;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
