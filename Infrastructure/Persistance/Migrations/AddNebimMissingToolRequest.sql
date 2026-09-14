IF OBJECT_ID(N'dbo.NebimMissingToolRequests', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.NebimMissingToolRequests
	(
		Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
		CompanyId UNIQUEIDENTIFIER NOT NULL,
		ConversationId UNIQUEIDENTIFIER NOT NULL,
		UserMessageId UNIQUEIDENTIFIER NOT NULL,
		UserId UNIQUEIDENTIFIER NULL,
		AssistantId UNIQUEIDENTIFIER NULL,
		RequestText NVARCHAR(4000) NOT NULL,
		MatchedCategoryNamesJson NVARCHAR(MAX) NULL,
		CandidateToolNamesJson NVARCHAR(MAX) NULL,
		ReasonCode NVARCHAR(100) NOT NULL,
		IsResolved BIT NOT NULL CONSTRAINT DF_NebimMissingToolRequests_IsResolved DEFAULT (0),
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL
	);

	CREATE UNIQUE INDEX UX_NebimMissingToolRequests_UserMessageId
		ON dbo.NebimMissingToolRequests(UserMessageId);

	CREATE INDEX IX_NebimMissingToolRequests_CompanyId
		ON dbo.NebimMissingToolRequests(CompanyId);

	CREATE INDEX IX_NebimMissingToolRequests_ConversationId
		ON dbo.NebimMissingToolRequests(ConversationId);

	CREATE INDEX IX_NebimMissingToolRequests_IsResolved_CreatedDate
		ON dbo.NebimMissingToolRequests(IsResolved, CreatedDate);
END;