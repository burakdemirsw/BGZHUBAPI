/*
    Paket ve AI kredisi ödemelerinin PayTR mağazası panelden yönetilir (Paketler > Kartla Ödeme); appsettings "PayTr"
    bölümü artık okunmaz.

    dbo.PayTrSettings   Mağaza no, parola, gizli anahtar, deneme modu, açık / kapalı (tek satır).

    Mağaza bilgileri bu dosyaya yazılmaz, ekrandan girilir. API'den önce çalıştırılır. İdempotenttir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.PayTrSettings', N'U') IS NULL
    CREATE TABLE dbo.PayTrSettings
    (
        Id            INT              NOT NULL CONSTRAINT PK_PayTrSettings PRIMARY KEY,
        MerchantId    NVARCHAR(50)     NOT NULL,
        MerchantKey   NVARCHAR(100)    NOT NULL,
        MerchantSalt  NVARCHAR(100)    NOT NULL,
        IsTestMode    BIT              NOT NULL CONSTRAINT DF_PayTrSettings_IsTestMode DEFAULT 1,
        IsActive      BIT              NOT NULL CONSTRAINT DF_PayTrSettings_IsActive DEFAULT 0,
        UpdatedUserId UNIQUEIDENTIFIER NULL,
        UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_PayTrSettings_UpdatedDate DEFAULT SYSDATETIME(),
        CONSTRAINT CK_PayTrSettings_Single CHECK (Id = 1)
    );
GO
