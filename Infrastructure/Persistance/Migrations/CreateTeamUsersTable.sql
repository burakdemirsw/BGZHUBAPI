-- Create TeamUsers Table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TeamUsers]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[TeamUsers](
        [Id] [uniqueidentifier] NOT NULL,
        [TeamId] [uniqueidentifier] NOT NULL,
        [UserId] [uniqueidentifier] NOT NULL,
        [CompanyId] [uniqueidentifier] NOT NULL,
        [IsActive] [bit] NOT NULL,
        [CreatedDate] [datetime] NOT NULL,
        [UpdatedDate] [datetime] NOT NULL,
        CONSTRAINT [PK_TeamUsers] PRIMARY KEY CLUSTERED 
        (
            [Id] ASC
        )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
    ) ON [PRIMARY]

    -- Add Foreign Keys
    ALTER TABLE [dbo].[TeamUsers] WITH CHECK ADD CONSTRAINT [FK_TeamUsers_Teams] FOREIGN KEY([TeamId])
    REFERENCES [dbo].[Teams] ([Id])
    ON DELETE NO ACTION

    ALTER TABLE [dbo].[TeamUsers] CHECK CONSTRAINT [FK_TeamUsers_Teams]

    ALTER TABLE [dbo].[TeamUsers] WITH CHECK ADD CONSTRAINT [FK_TeamUsers_Users] FOREIGN KEY([UserId])
    REFERENCES [dbo].[Users] ([Id])
    ON DELETE NO ACTION

    ALTER TABLE [dbo].[TeamUsers] CHECK CONSTRAINT [FK_TeamUsers_Users]

    ALTER TABLE [dbo].[TeamUsers] WITH CHECK ADD CONSTRAINT [FK_TeamUsers_Companies] FOREIGN KEY([CompanyId])
    REFERENCES [dbo].[Companies] ([Id])
    ON DELETE NO ACTION

    ALTER TABLE [dbo].[TeamUsers] CHECK CONSTRAINT [FK_TeamUsers_Companies]

    -- Create Indexes
    CREATE UNIQUE NONCLUSTERED INDEX [UQ_TeamUsers_TeamId_UserId] ON [dbo].[TeamUsers]
    (
        [TeamId] ASC,
        [UserId] ASC
    ) ON [PRIMARY]

    CREATE NONCLUSTERED INDEX [idx_TeamUsers_TeamId] ON [dbo].[TeamUsers]
    (
        [TeamId] ASC
    ) ON [PRIMARY]

    CREATE NONCLUSTERED INDEX [idx_TeamUsers_UserId] ON [dbo].[TeamUsers]
    (
        [UserId] ASC
    ) ON [PRIMARY]

    CREATE NONCLUSTERED INDEX [idx_TeamUsers_CompanyId] ON [dbo].[TeamUsers]
    (
        [CompanyId] ASC
    ) ON [PRIMARY]
END
GO
