-- =============================================
-- AIMessage Database - Log Tables Creation Script
-- =============================================
-- Bu script AppLogs ve Users tablolarını oluşturur.
-- Veritabanı: AIMessage
-- =============================================

USE [AIMessage]
GO

-- =============================================
-- 1. AppLogs Tablosu
-- Uygulama hatalarını, uyarılarını ve bilgi
-- loglarını saklar.
-- =============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[AppLogs]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[AppLogs]
    (
        [Id]             UNIQUEIDENTIFIER NOT NULL DEFAULT NEWSEQUENTIALID(),
        [Level]          NVARCHAR(50)     NOT NULL,
        [Message]        NVARCHAR(MAX)    NULL,
        [StackTrace]     NVARCHAR(MAX)    NULL,
        [Source]         NVARCHAR(500)    NULL,
        [RequestPath]    NVARCHAR(1000)   NULL,
        [RequestMethod]  NVARCHAR(10)     NULL,
        [QueryString]    NVARCHAR(2000)   NULL,
        [StatusCode]     INT              NULL,
        [UserIp]         NVARCHAR(50)     NULL,
        [CreatedDate]    DATETIME2(7)     NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT [PK_AppLogs] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    -- Seviyeye göre filtreleme
    CREATE NONCLUSTERED INDEX [IX_AppLogs_Level]
        ON [dbo].[AppLogs] ([Level] ASC);

    -- Tarihe göre sıralama ve filtreleme
    CREATE NONCLUSTERED INDEX [IX_AppLogs_CreatedDate]
        ON [dbo].[AppLogs] ([CreatedDate] DESC);

    -- Endpoint bazlı log arama
    CREATE NONCLUSTERED INDEX [IX_AppLogs_RequestPath]
        ON [dbo].[AppLogs] ([RequestPath] ASC);

    PRINT 'AppLogs tablosu oluşturuldu.';
END
ELSE
BEGIN
    PRINT 'AppLogs tablosu zaten mevcut.';
END
GO

-- =============================================
-- 2. Users Tablosu
-- Kullanıcı bilgileri, şifre ve token
-- alanlarını saklar.
-- =============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Users]
    (
        [Id]                   UNIQUEIDENTIFIER NOT NULL DEFAULT NEWSEQUENTIALID(),
        [Name]                 NVARCHAR(100)    NOT NULL,
        [LastName]             NVARCHAR(100)    NOT NULL,
        [Email]                NVARCHAR(256)    NOT NULL,
        [Password]             NVARCHAR(500)    NOT NULL DEFAULT '',
        [PasswordHashed]       NVARCHAR(500)    NOT NULL,
        [LastLoginDate]        DATETIME2(7)     NOT NULL DEFAULT GETUTCDATE(),
        [RefreshToken]         NVARCHAR(500)    NULL,
        [RefreshTokenEndDate]  DATETIME2(7)     NOT NULL DEFAULT GETUTCDATE(),
        [Gender]               NVARCHAR(20)     NULL,
        [IsBlocked]            BIT              NOT NULL DEFAULT 0,
        [CreatedDate]          DATETIME2(7)     NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedDate]          DATETIME2(7)     NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT [PK_Users] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    -- E-posta benzersiz olmalı
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Users_Email]
        ON [dbo].[Users] ([Email] ASC);

    -- RefreshToken ile hızlı kullanıcı bulma
    CREATE NONCLUSTERED INDEX [IX_Users_RefreshToken]
        ON [dbo].[Users] ([RefreshToken] ASC)
        WHERE [RefreshToken] IS NOT NULL;

    PRINT 'Users tablosu oluşturuldu.';
END
ELSE
BEGIN
    PRINT 'Users tablosu zaten mevcut.';
END
GO
