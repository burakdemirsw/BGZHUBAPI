-- =====================================================================================
-- Terminalden yayın (DeployController) koruma tabloları:
--   dbo.DeployAllowedIps   : yayın uçlarına istek atabilecek IP'ler. Aktif kayıt yoksa ya da tablo okunamazsa yalnız
--                            DeploySettings.DefaultAllowedIps (46.1.55.247) geçer. Tablo kurulurken bu IP eklenir.
--   dbo.DeployNotifyEmails : yayın bildirimlerinin (yapılan / başarısız yayın, reddedilen istek) alıcıları. Aktif kayıt
--                            yoksa mail, varsayılan mail hesabının (MailSettings, IsFirst) kendi adresine gider.
--   dbo.BlockedIps         : API'ye erişimi kalıcı olarak kapatılan IP'ler. İzinsiz IP'den yayın isteği atan adres
--                            buraya yazılır; o IP'den gelen bütün istekler 403 ile kesilir (BlockedIpMiddleware).
-- Değişiklikler hemen geçerli olur (izinli IP ve alıcılar her istekte okunur; engel listesi en geç 1 dakikada).
--
-- API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: DeploySecurity.Tables.sql). Elle çalıştırmak da
-- güvenlidir: var olan tabloya dokunmaz. GO ve süslü parantez kullanılmaz (EF ExecuteSqlRaw).
--
-- Örnekler:
--   INSERT INTO dbo.DeployAllowedIps (IpAddress, Description) VALUES (N'1.2.3.4', N'Ofis');
--   INSERT INTO dbo.DeployNotifyEmails (Email, Description) VALUES (N'ad@alan.com', N'Yazılım');
--   UPDATE dbo.BlockedIps SET IsActive = 0, UpdatedDate = GETDATE() WHERE IpAddress = N'1.2.3.4';  -- engeli kaldırır
-- =====================================================================================
IF OBJECT_ID(N'dbo.DeployAllowedIps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeployAllowedIps
    (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_DeployAllowedIps PRIMARY KEY CONSTRAINT DF_DeployAllowedIps_Id DEFAULT (NEWID()),
        IpAddress NVARCHAR(45) NOT NULL,
        Description NVARCHAR(200) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_DeployAllowedIps_IsActive DEFAULT (1),
        CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_DeployAllowedIps_CreatedDate DEFAULT (GETDATE()),
        UpdatedDate DATETIME2 NOT NULL CONSTRAINT DF_DeployAllowedIps_UpdatedDate DEFAULT (GETDATE())
    );

    CREATE UNIQUE INDEX UX_DeployAllowedIps_IpAddress ON dbo.DeployAllowedIps (IpAddress);

    -- Yalnız tablo kurulurken eklenir: kullanıcı silerse açılışta geri gelmez
    INSERT INTO dbo.DeployAllowedIps (IpAddress, Description) VALUES (N'46.1.55.247', N'Varsayılan');
END

IF OBJECT_ID(N'dbo.DeployNotifyEmails', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeployNotifyEmails
    (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_DeployNotifyEmails PRIMARY KEY CONSTRAINT DF_DeployNotifyEmails_Id DEFAULT (NEWID()),
        Email NVARCHAR(256) NOT NULL,
        Description NVARCHAR(200) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_DeployNotifyEmails_IsActive DEFAULT (1),
        CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_DeployNotifyEmails_CreatedDate DEFAULT (GETDATE()),
        UpdatedDate DATETIME2 NOT NULL CONSTRAINT DF_DeployNotifyEmails_UpdatedDate DEFAULT (GETDATE())
    );

    CREATE UNIQUE INDEX UX_DeployNotifyEmails_Email ON dbo.DeployNotifyEmails (Email);
END

IF OBJECT_ID(N'dbo.BlockedIps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BlockedIps
    (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_BlockedIps PRIMARY KEY CONSTRAINT DF_BlockedIps_Id DEFAULT (NEWID()),
        IpAddress NVARCHAR(45) NOT NULL,
        Reason NVARCHAR(500) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_BlockedIps_IsActive DEFAULT (1),
        CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_BlockedIps_CreatedDate DEFAULT (GETDATE()),
        UpdatedDate DATETIME2 NOT NULL CONSTRAINT DF_BlockedIps_UpdatedDate DEFAULT (GETDATE())
    );

    CREATE UNIQUE INDEX UX_BlockedIps_IpAddress ON dbo.BlockedIps (IpAddress);
END
