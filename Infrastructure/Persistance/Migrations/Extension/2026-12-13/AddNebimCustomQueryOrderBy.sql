/*
    Kayıtlı Nebim özel sorgusunun sıralaması (dbo.NebimCustomQueries.OrderBy).

    Sorgu artık müşterinin Nebim veritabanında prosedür olarak durmaz; her çalışmada metni ve sıralaması buradan gönderilir.
    NULL = eski sürümün kaydı, sırası bilinmiyor: sohbetteki son kaydetme çağrısından (dbo.AiMessages) alınır, bulunamazsa
    boş yazılır (ilk kolona göre sıralanır). Yeni sürüm hep dolu ya da boş yazar, NULL bırakmaz.

    İdempotenttir. API açılırken de çalışır (Persistance projesine gömülü, AiCostSchemaInstaller). GO ve süslü
    ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
*/

IF OBJECT_ID(N'dbo.NebimCustomQueries', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.NebimCustomQueries', N'OrderBy') IS NULL
    ALTER TABLE dbo.NebimCustomQueries ADD OrderBy NVARCHAR(200) NULL;

-- Kolon aynı batch'te eklendiği için dinamik çalışır
IF OBJECT_ID(N'dbo.NebimCustomQueries', N'U') IS NOT NULL
    EXEC sys.sp_executesql N'
    IF EXISTS (SELECT 1 FROM dbo.NebimCustomQueries WHERE OrderBy IS NULL)
        UPDATE q
        SET OrderBy = ISNULL(call.OrderBy, N'''')
        FROM dbo.NebimCustomQueries AS q
            OUTER APPLY
        (
            SELECT TOP (1) OrderBy = LEFT(args.OrderBy, 200)
            FROM dbo.AiMessages AS m
                INNER JOIN dbo.Conversations AS c
                    ON c.Id = m.ConversationId
                CROSS APPLY OPENJSON(CASE WHEN ISJSON(m.ToolArgs) = 1 THEN m.ToolArgs END)
                    WITH (Name NVARCHAR(100) N''$.Name'', OrderBy NVARCHAR(400) N''$.OrderBy'') AS args
            WHERE c.CompanyId = q.CompanyId
                  AND m.Role = N''function_call''
                  AND m.ToolName = N''save_custom_query''
                  AND REPLACE(args.Name COLLATE Latin1_General_CI_AS, N''ai_custom_'', N'''') = q.Name COLLATE Latin1_General_CI_AS
            ORDER BY m.CreatedDate DESC
        ) AS call
        WHERE q.OrderBy IS NULL;';
