/*
    İki adımlı giriş: şirket ayarı two_factor_auth_enabled açıksa kullanıcı şifresinden sonra e-postasına gelen kodu girer.

    dbo.UserLoginCodes   Gönderilen giriş kodları. Kodun kendisi değil özeti (CodeHash) saklanır. Id, yarım kalan girişin
                         kimliğidir. AttemptCount deneme sayısı, ConsumedDate kodun kullanıldığı an (bir kez kullanılır).

    Ayar tanımı (AddCompanySettingDefinitions.sql ile açılmıştı, hiçbir yerde okunmuyordu) yoksa eklenir; açıklaması
    değiştirilmemişse kodun e-postayla geldiğini söyleyecek şekilde güncellenir. Şirketlerin kayıtlı değerine dokunulmaz.

    API'nin yeni sürümünden ÖNCE çalıştırılır: tablo yoksa ayarı açık şirketin kullanıcıları giriş yapamaz. Yalnız ekleme
    yapar, API'nin eski sürümü çalışmaya devam eder. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.UserLoginCodes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserLoginCodes
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_UserLoginCodes PRIMARY KEY,
        UserId       UNIQUEIDENTIFIER NOT NULL,
        CodeHash     NVARCHAR(100)    NOT NULL,
        AttemptCount INT              NOT NULL CONSTRAINT DF_UserLoginCodes_AttemptCount DEFAULT 0,
        ExpireDate   DATETIME2        NOT NULL,
        ConsumedDate DATETIME2        NULL,
        CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_UserLoginCodes_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_UserLoginCodes_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_UserLoginCodes_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_UserLoginCodes_User_CreatedDate ON dbo.UserLoginCodes (UserId, CreatedDate);
END
GO

DECLARE @description NVARCHAR(1000) =
    N'Açıksa şirketin kullanıcıları şifrelerinden sonra e-postalarına gelen 6 haneli kodu girerek giriş yapar. '
  + N'Açmadan önce bütün kullanıcıların giriş e-postasına ulaşabildiğinden emin olun; ulaşamayan giriş yapamaz.';

UPDATE dbo.CompanySettingDefinitions
SET DisplayName = N'İki adımlı doğrulama (e-posta kodu)', Description = @description, UpdatedDate = SYSUTCDATETIME()
WHERE [Key] = N'two_factor_auth_enabled'
  AND Description = N'Açıksa şirket kullanıcıları girişte ikinci doğrulama adımından geçer.';

IF NOT EXISTS (SELECT 1 FROM dbo.CompanySettingDefinitions WHERE [Key] = N'two_factor_auth_enabled')
   AND EXISTS (SELECT 1 FROM dbo.CompanySettingCategories WHERE Code = N'security')
    INSERT INTO dbo.CompanySettingDefinitions
        (Id, [Key], CategoryCode, DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'two_factor_auth_enabled', N'security', N'İki adımlı doğrulama (e-posta kodu)', @description, N'bool', N'switch', 0,
         N'false', 10, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
GO

-- Kontrol: ayarı şimdiden açık olan şirketler (yeni API sürümüyle birlikte kod adımı onlarda hemen devreye girer)
SELECT c.Name AS CompanyName, u.UserCount
FROM dbo.CompanySettings s
JOIN dbo.CompanySettingDefinitions d ON d.Id = s.CompanySettingDefinitionId AND d.[Key] = N'two_factor_auth_enabled'
JOIN dbo.Companies c ON c.Id = s.CompanyId
CROSS APPLY (SELECT COUNT(*) AS UserCount FROM dbo.Users WHERE CompanyId = c.Id AND IsBlocked = 0) u
WHERE s.[Value] = N'true';
GO
