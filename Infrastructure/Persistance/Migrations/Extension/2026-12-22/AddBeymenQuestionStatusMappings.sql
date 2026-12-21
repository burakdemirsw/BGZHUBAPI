/*
    Beymen müşteri sorularının durum eşlemesi (Soru & Cevap Merkezi).

    Beymen QnAStatus sayısal döner (0-5, belgedeki sırayla); enum adları da eşlenir.
      0 PendingResponse        → WAITING   (cevap bekliyor)
      1 IssueReported          → REPORTED  (satıcı sorun bildirdi)
      2 Rejected               → REJECTED  (reddedildi)
      3 PendingPlatformReview  → ANSWERED  (cevap verildi, Beymen kontrolünde)
      4 MerchantResponded      → ANSWERED
      5 PlatformResponded      → ANSWERED  (Beymen cevapladı)

    Önkoşul: Migrations/Extension/2026-09-22/AddMarketplaceQuestions.sql.
    İdempotenttir; var olan eşlemeye dokunmaz. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

MERGE dbo.MarketplaceQuestionStatusMappings AS target
USING (
    SELECT d.Id AS ExtensionId, v.SourceStatus, v.StatusCode
    FROM (VALUES
        (N'0',                     N'WAITING'),
        (N'1',                     N'REPORTED'),
        (N'2',                     N'REJECTED'),
        (N'3',                     N'ANSWERED'),
        (N'4',                     N'ANSWERED'),
        (N'5',                     N'ANSWERED'),
        (N'PendingResponse',       N'WAITING'),
        (N'IssueReported',         N'REPORTED'),
        (N'Rejected',              N'REJECTED'),
        (N'PendingPlatformReview', N'ANSWERED'),
        (N'MerchantResponded',     N'ANSWERED'),
        (N'PlatformResponded',     N'ANSWERED')
    ) AS v (SourceStatus, StatusCode)
    INNER JOIN dbo.ExtensionDefinitions d ON d.Code = N'beymen'
) AS source
ON target.ExtensionId = source.ExtensionId AND target.SourceStatus = source.SourceStatus
WHEN NOT MATCHED THEN
    INSERT (Id, ExtensionId, SourceStatus, StatusCode, CreatedDate, UpdatedDate)
    VALUES (NEWID(), source.ExtensionId, source.SourceStatus, source.StatusCode, SYSUTCDATETIME(), SYSUTCDATETIME());
