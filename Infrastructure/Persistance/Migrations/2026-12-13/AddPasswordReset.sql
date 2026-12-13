/*
    Şifremi Unuttum: kullanıcı e-postasına gelen kodla şifresini kendisi yeniler.

    dbo.UserPasswordResetCodes   Gönderilen şifre sıfırlama kodları. Kodun kendisi değil özeti (CodeHash) saklanır.
                                 AttemptCount deneme sayısı, ConsumedDate kodun kullanıldığı an (bir kez kullanılır).

    Giriş kodlarından (dbo.UserLoginCodes) bilerek ayrıdır: sıfırlama kodu şifre bilinmeden istenir, giriş adımında
    kabul edilmemelidir.

    API'nin yeni sürümünden ÖNCE çalıştırılır. Yalnız ekleme yapar, API'nin eski sürümü çalışmaya devam eder.
    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.UserPasswordResetCodes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserPasswordResetCodes
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_UserPasswordResetCodes PRIMARY KEY,
        UserId       UNIQUEIDENTIFIER NOT NULL,
        CodeHash     NVARCHAR(100)    NOT NULL,
        AttemptCount INT              NOT NULL CONSTRAINT DF_UserPasswordResetCodes_AttemptCount DEFAULT 0,
        ExpireDate   DATETIME2        NOT NULL,
        ConsumedDate DATETIME2        NULL,
        CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_UserPasswordResetCodes_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_UserPasswordResetCodes_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_UserPasswordResetCodes_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_UserPasswordResetCodes_User_CreatedDate ON dbo.UserPasswordResetCodes (UserId, CreatedDate);
END
GO
