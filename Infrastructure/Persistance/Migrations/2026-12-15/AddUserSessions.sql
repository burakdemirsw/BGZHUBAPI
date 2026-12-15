/*
    Bir hesap aynı anda tek cihazda açık olur; şifre değişince bütün cihazlarda kapanır.

      dbo.UserSessions   Kullanıcının geçerli oturumu; kullanıcı başına tek satır. Her giriş SessionId'yi değiştirir, token'ı
                         başka SessionId taşıyan cihazın isteği 401 (AUTH_017) alır. Satırı olmayan kullanıcı bu sürümden
                         beri giriş yapmamıştır; elindeki token süresi dolana ya da yeni bir giriş yapılana kadar geçerlidir.
                         SessionId sıfırsa (00000000-...) şifre değişmiştir: yeniden giriş yapılana kadar her token 401
                         (AUTH_018) alır.

    İdempotenttir. API açılırken çalışır (gömülü: UserSessions.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.UserSessions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserSessions
    (
        UserId      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_UserSessions PRIMARY KEY,
        SessionId   UNIQUEIDENTIFIER NOT NULL,
        StartedDate DATETIME2        NOT NULL,
        CONSTRAINT FK_UserSessions_Users FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );
END
