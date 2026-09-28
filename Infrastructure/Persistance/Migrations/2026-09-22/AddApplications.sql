-- Applications + ApplicationUsers (uygulama ↔ kullanıcı çapraz tablosu).
-- Login, isteğin ApplicationCode'u ile kullanıcının aktif ApplicationUsers bağını kontrol eder.
-- Mevcut kullanıcılar girişte kilitlenmesin diye varsayılan 'AIMESSAGE' uygulaması açılır ve hepsi ona bağlanır.

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Applications]') AND type = N'U')
BEGIN
    CREATE TABLE [dbo].[Applications](
        [Id]          [uniqueidentifier] NOT NULL,
        [Code]        [nvarchar](50)     NOT NULL,
        [Name]        [nvarchar](100)    NOT NULL,
        [Description] [nvarchar](500)    NULL,
        [IsActive]    [bit]              NOT NULL CONSTRAINT [DF_Applications_IsActive] DEFAULT (1),
        [CreatedDate] [datetime2]        NOT NULL,
        [UpdatedDate] [datetime2]        NOT NULL,
        CONSTRAINT [PK_Applications] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    CREATE UNIQUE NONCLUSTERED INDEX [UQ_Applications_Code] ON [dbo].[Applications] ([Code] ASC);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[ApplicationUsers]') AND type = N'U')
BEGIN
    CREATE TABLE [dbo].[ApplicationUsers](
        [Id]            [uniqueidentifier] NOT NULL,
        [ApplicationId] [uniqueidentifier] NOT NULL,
        [UserId]        [uniqueidentifier] NOT NULL,
        [IsActive]      [bit]              NOT NULL CONSTRAINT [DF_ApplicationUsers_IsActive] DEFAULT (1),
        [CreatedDate]   [datetime2]        NOT NULL,
        [UpdatedDate]   [datetime2]        NOT NULL,
        CONSTRAINT [PK_ApplicationUsers] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_ApplicationUsers_Applications] FOREIGN KEY ([ApplicationId]) REFERENCES [dbo].[Applications] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ApplicationUsers_Users] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );

    -- Login sorgusu (ApplicationId, UserId, IsActive) bu index'ten karşılanır.
    CREATE UNIQUE NONCLUSTERED INDEX [UQ_ApplicationUsers_ApplicationId_UserId]
        ON [dbo].[ApplicationUsers] ([ApplicationId] ASC, [UserId] ASC) INCLUDE ([IsActive]);

    CREATE NONCLUSTERED INDEX [IX_ApplicationUsers_UserId] ON [dbo].[ApplicationUsers] ([UserId] ASC);
END
GO

-- Varsayılan uygulama
IF NOT EXISTS (SELECT 1 FROM [dbo].[Applications] WHERE [Code] = N'AIMESSAGE')
BEGIN
    INSERT INTO [dbo].[Applications] ([Id], [Code], [Name], [Description], [IsActive], [CreatedDate], [UpdatedDate])
    VALUES (NEWID(), N'AIMESSAGE', N'AI Message', N'Varsayılan uygulama', 1, GETDATE(), GETDATE());
END
GO

-- Mevcut tüm kullanıcıları varsayılan uygulamaya bağla (tekrar çalıştırılabilir)
INSERT INTO [dbo].[ApplicationUsers] ([Id], [ApplicationId], [UserId], [IsActive], [CreatedDate], [UpdatedDate])
SELECT NEWID(), a.[Id], u.[Id], 1, GETDATE(), GETDATE()
FROM [dbo].[Users] u
CROSS JOIN [dbo].[Applications] a
WHERE a.[Code] = N'AIMESSAGE'
  AND NOT EXISTS (SELECT 1 FROM [dbo].[ApplicationUsers] au WHERE au.[ApplicationId] = a.[Id] AND au.[UserId] = u.[Id]);
GO
