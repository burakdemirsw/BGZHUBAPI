/*
    Soru & Cevap: cevabın kaynağı ve AI Geçmişi.

    dbo.MarketplaceQuestionAnswers
        Source               manual | ai_assisted | ai_auto | marketplace (cevap gönderildiği anda yazılır; senkronla
                             gelen yeni cevap marketplace)
        IsAiDraftUnchanged   ai_assisted cevapta AI taslağı değiştirilmeden gönderildi

    dbo.MarketplaceQuestionAiAttempts   soru için yapılan her AI denemesi: AI'ın gördükleri (ürün bilgisi, bilgi kaynağı /
                                        geçmiş sayıları, ton, uzunluk), cevabı, gerekçesi ve kararı (draft / sent /
                                        auto_sent / held / failed + neden kodu). Tam metin AiRequestLogs'tadır.

    Eski kayıtlar bugüne kadarki rapor kuralıyla bir kez doldurulur:
      - Cevaplayan kullanıcısı olan cevap: soruda kullanıcının gönderdiği (otomatik olmayan) AI taslağı varsa ai_assisted,
        yoksa manual. Taslakla aynı metinse IsAiDraftUnchanged = 1.
      - Kullanıcısı olmayan cevap: otomatik gönderilmiş taslakla aynı metinse ai_auto, değilse marketplace kalır.
      - Her AI taslağı için (sorunun hiç denemesi yoksa) bir deneme satırı; AI'ın gördükleri eski kayıtta tutulmadığı için
        sayılar 0'dır. AiRequestLogs.Source kolonu varsa, son logu otomatik cevaplamadan gelen bekleyen / hatalı taslak
        otomatik deneme sayılır (bekletme nedeni raporda görünsün diye).

    Önkoşul: dbo.MarketplaceQuestions, dbo.MarketplaceQuestionAnswers, dbo.MarketplaceQuestionAiDrafts
             (Migrations/Extension/2026-12-11/AddMarketplaceQuestionAiAutoAnswer.sql).
    API'nin bu sürümü kolonlar olmadan çalışmaz: script API yayınından ÖNCE çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir, veri çoğaltmaz. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

-- ── Cevap kaynağı ──

IF COL_LENGTH(N'dbo.MarketplaceQuestionAnswers', N'Source') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAnswers
        ADD Source NVARCHAR(20) NOT NULL
            CONSTRAINT DF_MarketplaceQuestionAnswers_Source DEFAULT N'marketplace';
GO

IF COL_LENGTH(N'dbo.MarketplaceQuestionAnswers', N'IsAiDraftUnchanged') IS NULL
    ALTER TABLE dbo.MarketplaceQuestionAnswers
        ADD IsAiDraftUnchanged BIT NOT NULL
            CONSTRAINT DF_MarketplaceQuestionAnswers_IsAiDraftUnchanged DEFAULT 0;
GO

-- Uygulamadan verilen eski cevaplar (yeni kod kullanıcılı cevabı hiç marketplace yazmaz; tekrar çalışınca satır bulmaz).
UPDATE a
SET a.Source = CASE WHEN d.Id IS NOT NULL THEN N'ai_assisted' ELSE N'manual' END,
    a.IsAiDraftUnchanged = CASE
        WHEN d.Id IS NOT NULL AND LTRIM(RTRIM(a.AnswerText)) = LTRIM(RTRIM(d.AnswerText)) THEN 1 ELSE 0 END
FROM dbo.MarketplaceQuestionAnswers a
LEFT JOIN dbo.MarketplaceQuestionAiDrafts d
       ON d.QuestionId = a.QuestionId AND d.Status = N'SENT' AND d.IsAutoSent = 0
WHERE a.AnsweredByUserId IS NOT NULL
  AND a.Source = N'marketplace';
GO

-- Otomatik cevaplamanın gönderdiği eski cevaplar.
UPDATE a
SET a.Source = N'ai_auto',
    a.IsAiDraftUnchanged = 1
FROM dbo.MarketplaceQuestionAnswers a
JOIN dbo.MarketplaceQuestionAiDrafts d
  ON d.QuestionId = a.QuestionId AND d.Status = N'SENT' AND d.IsAutoSent = 1
WHERE a.AnsweredByUserId IS NULL
  AND a.Source = N'marketplace'
  AND LTRIM(RTRIM(a.AnswerText)) = LTRIM(RTRIM(d.AnswerText));
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MarketplaceQuestionAnswers_Question_Source'
               AND object_id = OBJECT_ID(N'dbo.MarketplaceQuestionAnswers'))
    CREATE INDEX IX_MarketplaceQuestionAnswers_Question_Source
        ON dbo.MarketplaceQuestionAnswers (QuestionId, Source)
        INCLUDE (IsRejected, AnswerDate, AnsweredByUserId);
GO

-- ── AI Geçmişi ──

IF OBJECT_ID(N'dbo.MarketplaceQuestionAiAttempts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MarketplaceQuestionAiAttempts
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MarketplaceQuestionAiAttempts PRIMARY KEY DEFAULT NEWID(),
        QuestionId            UNIQUEIDENTIFIER NOT NULL,
        CompanyId             UNIQUEIDENTIFIER NOT NULL,
        UserId                UNIQUEIDENTIFIER NULL,
        RequestSource         NVARCHAR(30)     NOT NULL,
        StartedDate           DATETIME2        NOT NULL,
        Model                 NVARCHAR(200)    NULL,
        Tone                  NVARCHAR(20)     NULL,
        Length                NVARCHAR(20)     NULL,
        HasProductInfo        BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiAttempts_HasProductInfo DEFAULT 0,
        KnowledgeCount        INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiAttempts_KnowledgeCount DEFAULT 0,
        CustomerHistoryCount  INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiAttempts_CustomerHistoryCount DEFAULT 0,
        ApprovedAnswerCount   INT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiAttempts_ApprovedAnswerCount DEFAULT 0,
        AnswerText            NVARCHAR(MAX)    NULL,
        Category              NVARCHAR(50)     NULL,
        NeedsReview           BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiAttempts_NeedsReview DEFAULT 0,
        ReviewReason          NVARCHAR(1000)   NULL,
        Reasoning             NVARCHAR(1000)   NULL,
        Outcome               NVARCHAR(20)     NOT NULL,
        OutcomeReason         NVARCHAR(30)     NULL,
        OutcomeNote           NVARCHAR(1000)   NULL,
        OutcomeDate           DATETIME2        NULL,
        IsSentUnchanged       BIT              NOT NULL CONSTRAINT DF_MarketplaceQuestionAiAttempts_IsSentUnchanged DEFAULT 0,
        ErrorMessage          NVARCHAR(2000)   NULL,
        DurationMs            BIGINT           NULL,
        TotalTokens           INT              NULL,
        CostUsd               DECIMAL(18, 6)   NULL,
        CreatedDate           DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiAttempts_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate           DATETIME2        NOT NULL CONSTRAINT DF_MarketplaceQuestionAiAttempts_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_MarketplaceQuestionAiAttempts_MarketplaceQuestions FOREIGN KEY (QuestionId)
            REFERENCES dbo.MarketplaceQuestions (Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_MarketplaceQuestionAiAttempts_Question_Created
        ON dbo.MarketplaceQuestionAiAttempts (QuestionId, CreatedDate);

    CREATE INDEX IX_MarketplaceQuestionAiAttempts_Company_Created
        ON dbo.MarketplaceQuestionAiAttempts (CompanyId, CreatedDate);
END
GO

-- Eski taslaklardan deneme satırı: yalnız hiç denemesi olmayan sorular (yayından sonra tekrar çalışırsa çoğaltmaz).
INSERT INTO dbo.MarketplaceQuestionAiAttempts
    (Id, QuestionId, CompanyId, UserId, RequestSource, StartedDate, Model, HasProductInfo,
     AnswerText, Category, NeedsReview, ReviewReason, Outcome, OutcomeReason, OutcomeNote, OutcomeDate,
     IsSentUnchanged, ErrorMessage, CreatedDate, UpdatedDate)
SELECT
    d.Id, d.QuestionId, d.CompanyId, NULL,
    CASE WHEN d.IsAutoSent = 1 THEN N'mq-auto-answer' ELSE N'mq-draft' END,
    d.CreatedDate, d.Model, d.HasProductInfo,
    NULLIF(d.AnswerText, N''), d.Category, d.NeedsReview, d.ReviewReason,
    CASE
        WHEN d.Status = N'SENT' AND d.IsAutoSent = 1 THEN N'auto_sent'
        WHEN d.Status = N'SENT' THEN N'sent'
        WHEN d.Status = N'FAILED' THEN N'failed'
        ELSE N'draft'
    END,
    CASE WHEN d.Status = N'FAILED' THEN N'ai_failed' END,
    N'Eski kayıttan aktarıldı; AI''ın gördükleri bu kayıtta tutulmamıştı.',
    COALESCE(d.SentDate, d.UpdatedDate),
    CASE WHEN d.Status = N'SENT' AND EXISTS (
            SELECT 1 FROM dbo.MarketplaceQuestionAnswers a
            WHERE a.QuestionId = d.QuestionId AND a.IsRejected = 0
              AND LTRIM(RTRIM(a.AnswerText)) = LTRIM(RTRIM(d.AnswerText)))
         THEN 1 ELSE 0 END,
    d.ErrorMessage, d.CreatedDate, d.UpdatedDate
FROM dbo.MarketplaceQuestionAiDrafts d
WHERE NOT EXISTS (SELECT 1 FROM dbo.MarketplaceQuestionAiAttempts x WHERE x.QuestionId = d.QuestionId);
GO

-- Son AI logu otomatik cevaplamadan gelen bekleyen / hatalı eski taslak otomatik denemedir. AiRequestLogs.Source yoksa atlanır
-- (dinamik SQL: kolon yokken batch derlenemez).
IF COL_LENGTH(N'dbo.AiRequestLogs', N'Source') IS NOT NULL
    EXEC sp_executesql N'
        UPDATE t
        SET t.RequestSource = N''mq-auto-answer'',
            t.Outcome = CASE WHEN t.Outcome = N''draft'' THEN N''held'' ELSE t.Outcome END,
            t.OutcomeReason = CASE
                WHEN t.Outcome = N''failed'' THEN t.OutcomeReason
                WHEN t.NeedsReview = 1 THEN N''needs_review''
                ELSE N''category_not_allowed'' END
        FROM dbo.MarketplaceQuestionAiAttempts t
        JOIN dbo.MarketplaceQuestionAiDrafts d ON d.Id = t.Id
        CROSS APPLY (
            SELECT TOP (1) l.Source
            FROM dbo.AiRequestLogs l
            WHERE l.SourceRecordId = t.QuestionId
            ORDER BY l.CreatedDate DESC) lastLog
        WHERE t.RequestSource = N''mq-draft''
          AND t.Outcome IN (N''draft'', N''failed'')
          AND t.OutcomeNote LIKE N''Eski kayıttan aktarıldı%''
          AND lastLog.Source = N''mq-auto-answer'';';
GO
