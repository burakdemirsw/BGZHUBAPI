/*
    AI Sohbet'te AI'ın yazdığı Nebim özel sorgularının kaydı (dbo.NebimCustomQueries).

    Sorgunun metni yalnız bu tablodadır ve her çalışmada Nebim'e buradan gönderilir (1.0.0.35 ve öncesi sorguyu ayrıca
    Nebim'e dbo.ai_custom_<Name> olarak basıyordu). Sıralaması OrderBy kolonundadır (2026-12-13/AddNebimCustomQueryOrderBy.sql).
      - Kayıtlı sorgu (LastRunDate dolu) AI'a hazır liste olarak verilir; aynı tür soruda tablolar yeniden incelenmez, sorgu
        baştan yazılmaz.
      - Özel Sorgular ekranı (/ai-chat/custom-queries): sorgu listelenir, SQL'i görülür, kapatılır (IsActive = 0: sohbette
        kullanılmaz) ya da silinir.

    Var olan sorgular sohbet kayıtlarından (dbo.AiMessages: save_custom_query / run_custom_query çağrıları ve sonuçları)
    eklenir; tabloda olan sorguya dokunulmaz. API yayınlanana kadar yazılan sorgular için yayından sonra bir kez daha
    çalıştırılır.

    İdempotenttir; tekrar çalıştırılabilir. API'den önce çalıştırılır (sohbet bu tabloyu okur). Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.NebimCustomQueries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NebimCustomQueries
    (
        Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_NebimCustomQueries PRIMARY KEY DEFAULT NEWID(),
        CompanyId     UNIQUEIDENTIFIER NOT NULL,
        Name          NVARCHAR(100)    NOT NULL, -- kısa ad, ör. saatlik_siparis_adedi
        Description   NVARCHAR(1000)   NOT NULL,
        SqlText       NVARCHAR(MAX)    NOT NULL,
        Parameters    NVARCHAR(1000)   NULL,     -- virgülle ayrılmış adlar
        ResultColumns NVARCHAR(MAX)    NULL,     -- virgülle ayrılmış adlar
        IsActive      BIT              NOT NULL CONSTRAINT DF_NebimCustomQueries_IsActive DEFAULT 1,
        LastRunDate   DATETIME2        NULL,     -- en son kayıt döndürdüğü zaman; boşsa AI'a önerilmez
        CreatedUserId UNIQUEIDENTIFIER NULL,     -- dbo.Users; kullanıcı silinince sorgu kalsın diye FK yoktur
        CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_NebimCustomQueries_CreatedDate DEFAULT SYSDATETIME(),
        UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_NebimCustomQueries_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT FK_NebimCustomQueries_Companies
            FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id) ON DELETE CASCADE,
        CONSTRAINT UX_NebimCustomQueries_CompanyId_Name UNIQUE (CompanyId, Name)
    );
END
GO

-- Sohbetteki özel sorgu çağrıları ve hemen ardından gelen sonuçları
DROP TABLE IF EXISTS #Calls;

SELECT c.CompanyId,
       call.ConversationId,
       call.ToolName,
       call.CreatedDate,
       args.Name,
       args.Description,
       args.SqlText,
       ProcedureName = JSON_VALUE(result.MessageText, N'$.preview[0].ProcedureName'),
       Parameters = JSON_VALUE(result.MessageText, N'$.preview[0].Parameters'),
       ResultColumns = JSON_VALUE(result.MessageText, N'$.preview[0].ResultColumns'),
       IsSaved = CASE WHEN JSON_VALUE(result.MessageText, N'$.preview[0].Success') = N'true' THEN 1 ELSE 0 END,
       FoundRowCount = COALESCE(TRY_CONVERT(INT, JSON_VALUE(result.MessageText, N'$.totalCount')),
                                TRY_CONVERT(INT, JSON_VALUE(result.MessageText, N'$.rowCount')), 0)
INTO #Calls
FROM dbo.AiMessages AS call
    INNER JOIN dbo.Conversations AS c
        ON c.Id = call.ConversationId
    CROSS APPLY OPENJSON(CASE WHEN ISJSON(call.ToolArgs) = 1 THEN call.ToolArgs ELSE N'{}' END)
        WITH (Name NVARCHAR(100) N'$.Name', Description NVARCHAR(1000) N'$.Description', SqlText NVARCHAR(MAX) N'$.SqlText') AS args
    CROSS APPLY
(
    SELECT TOP (1) o.MessageText
    FROM dbo.AiMessages AS o
    WHERE o.ConversationId = call.ConversationId
          AND o.Role = N'function_call_output'
          AND o.ToolName = call.ToolName
          AND o.CreatedDate >= call.CreatedDate
          AND ISJSON(o.MessageText) = 1
    ORDER BY o.CreatedDate
) AS result
WHERE call.Role = N'function_call'
      AND call.ToolName IN ( N'save_custom_query', N'run_custom_query' );

WITH Saved
AS (SELECT s.CompanyId, Name = SUBSTRING(s.ProcedureName, LEN(N'ai_custom_') + 1, 100), s.Description, s.SqlText, s.Parameters,
           s.ResultColumns, s.CreatedDate,
           RowNo = ROW_NUMBER() OVER (PARTITION BY s.CompanyId, s.ProcedureName ORDER BY s.CreatedDate DESC)
    FROM #Calls AS s
    WHERE s.ToolName = N'save_custom_query'
          AND s.IsSaved = 1
          AND s.ProcedureName LIKE N'ai[_]custom[_]%'
          AND s.SqlText IS NOT NULL)
INSERT INTO dbo.NebimCustomQueries (Id, CompanyId, Name, Description, SqlText, Parameters, ResultColumns, IsActive, LastRunDate, CreatedDate, UpdatedDate)
SELECT NEWID(), s.CompanyId, s.Name, ISNULL(s.Description, s.Name), s.SqlText, NULLIF(s.Parameters, N''), s.ResultColumns, 1,
       (SELECT MAX(r.CreatedDate) FROM #Calls AS r
        WHERE r.CompanyId = s.CompanyId
              AND r.ToolName = N'run_custom_query'
              AND r.FoundRowCount > 0
              AND r.CreatedDate >= s.CreatedDate
              AND LOWER(REPLACE(r.Name, N'ai_custom_', N'')) = s.Name),
       s.CreatedDate, s.CreatedDate
FROM Saved AS s
WHERE s.RowNo = 1
      AND NOT EXISTS (SELECT 1 FROM dbo.NebimCustomQueries AS q WHERE q.CompanyId = s.CompanyId AND q.Name = s.Name);

DROP TABLE #Calls;
GO

SELECT q.Name, q.Description, q.Parameters, q.ResultColumns, q.IsActive, q.LastRunDate, q.CreatedDate, SqlLength = LEN(q.SqlText)
FROM dbo.NebimCustomQueries AS q
ORDER BY q.CreatedDate;
GO
