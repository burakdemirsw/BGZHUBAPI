/*
    Firma veritabanı rehberi: hangi şirketin verisi hangi sunucuda, hangi veritabanında durur.
    Satırı olmayan (ya da durumu Aktif olmayan) şirketin verisi ana veritabanındadır (BgzHub).
    API, WMS bağlantısını bu tabloya göre seçer (ICompanyDatabaseDirectory).

    ServerName boşsa veritabanı ana veritabanıyla aynı sunucudadır. Kullanıcı adı / şifre burada tutulmaz;
    ana bağlantıdaki bilgiler kullanılır.
    Status: 0 Hazırlanıyor (API henüz kullanmaz), 1 Aktif, 2 Durduruldu (API ana veritabanına DÜŞMEZ, hata verir).

    Tekrar çalıştırılabilir.
*/
IF OBJECT_ID(N'dbo.CompanyDatabases', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CompanyDatabases
    (
        Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_CompanyDatabases_Id DEFAULT NEWID(),
        CompanyId      UNIQUEIDENTIFIER NOT NULL,
        ServerName     NVARCHAR(200)    NULL,
        DatabaseName   SYSNAME          NOT NULL,
        Status         TINYINT          NOT NULL CONSTRAINT DF_CompanyDatabases_Status DEFAULT 0,
        SchemaVersion  INT              NOT NULL CONSTRAINT DF_CompanyDatabases_SchemaVersion DEFAULT 1,
        Note           NVARCHAR(500)    NULL,
        ActivatedDate  DATETIME2(3)     NULL,
        CreatedDate    DATETIME2(3)     NOT NULL CONSTRAINT DF_CompanyDatabases_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate    DATETIME2(3)     NULL,
        CONSTRAINT PK_CompanyDatabases PRIMARY KEY (Id),
        CONSTRAINT UQ_CompanyDatabases_Company UNIQUE (CompanyId),
        CONSTRAINT FK_CompanyDatabases_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT CK_CompanyDatabases_Status CHECK (Status IN (0, 1, 2))
    );
END
