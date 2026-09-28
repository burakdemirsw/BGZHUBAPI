IF OBJECT_ID(N'dbo.ConversationMessageExtensions', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ConversationMessageExtensions
	(
		Id UNIQUEIDENTIFIER NOT NULL,
		MessageId UNIQUEIDENTIFIER NOT NULL,
		ExtensionId UNIQUEIDENTIFIER NOT NULL,
		MentionText NVARCHAR(80) NOT NULL,
		MentionOrder INT NOT NULL,
		StartIndex INT NULL,
		[Length] INT NULL,
		SelectionSource NVARCHAR(20) NOT NULL,
		Confidence DECIMAL(5,2) NULL,
		IsPrimary BIT NOT NULL CONSTRAINT DF_ConversationMessageExtensions_IsPrimary DEFAULT(0),
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT PK_ConversationMessageExtensions PRIMARY KEY (Id),
		CONSTRAINT FK_ConversationMessageExtensions_Messages_MessageId FOREIGN KEY (MessageId) REFERENCES dbo.Messages(Id) ON DELETE CASCADE,
		CONSTRAINT FK_ConversationMessageExtensions_ExtensionDefinitions_ExtensionId FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id)
	);

	CREATE INDEX idx_ConversationMessageExtensions_MessageId_MentionOrder ON dbo.ConversationMessageExtensions(MessageId, MentionOrder);
	CREATE UNIQUE INDEX UQ_ConversationMessageExtensions_MessageId_ExtensionId_MentionOrder ON dbo.ConversationMessageExtensions(MessageId, ExtensionId, MentionOrder);
END;

IF OBJECT_ID(N'dbo.ConversationToolCalls', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ConversationToolCalls
	(
		Id UNIQUEIDENTIFIER NOT NULL,
		ConversationMessageExtensionId UNIQUEIDENTIFIER NOT NULL,
		ToolName NVARCHAR(120) NOT NULL,
		RequestJson NVARCHAR(MAX) NULL,
		ResponseJson NVARCHAR(MAX) NULL,
		[Status] NVARCHAR(30) NOT NULL,
		LatencyMs INT NULL,
		ErrorCode NVARCHAR(80) NULL,
		ErrorMessage NVARCHAR(1000) NULL,
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT PK_ConversationToolCalls PRIMARY KEY (Id),
		CONSTRAINT FK_ConversationToolCalls_ConversationMessageExtensions_ConversationMessageExtensionId FOREIGN KEY (ConversationMessageExtensionId) REFERENCES dbo.ConversationMessageExtensions(Id) ON DELETE CASCADE
	);

	CREATE INDEX idx_ConversationToolCalls_MessageExtensionId_CreatedDate ON dbo.ConversationToolCalls(ConversationMessageExtensionId, CreatedDate);
END;