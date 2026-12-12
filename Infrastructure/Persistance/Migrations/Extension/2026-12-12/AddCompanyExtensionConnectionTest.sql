/*
    Eklenti bağlantı testi: ERP, web sitesi ve pazaryeri eklentisi testi geçmeden kullanıma hazır sayılmaz.

    dbo.CompanyExtensions
        IsConnectionTestPassed  Son testin sonucu. NULL: test edilmedi ya da bağlantı bilgisi testten sonra değişti.
        ConnectionTestDate      Son testin zamanı.
        ConnectionTestMessage   Son testin müşteriye gösterilen sonucu (hata nedeni ya da başarı özeti).
        IsLegacyConnection      1: test gelmeden önce kullanımda olan bağlantı; test edilene ya da bağlantı bilgisi
                                değişene kadar hazır sayılır (canlıdaki akışlar durmaz).

    Kolon ilk eklendiğinde bağlantı bilgisi girilmiş kayıtlar IsLegacyConnection = 1 olur. Bu işaret yalnız o ilk
    çalıştırmada konur; script tekrar çalıştırıldığında sonradan sıfırlanan kayıtları yeniden işaretlemez.
*/
IF COL_LENGTH('dbo.CompanyExtensions', 'IsConnectionTestPassed') IS NULL
BEGIN
    ALTER TABLE dbo.CompanyExtensions ADD IsConnectionTestPassed bit NULL;
END
GO

IF COL_LENGTH('dbo.CompanyExtensions', 'ConnectionTestDate') IS NULL
BEGIN
    ALTER TABLE dbo.CompanyExtensions ADD ConnectionTestDate datetime2 NULL;
END
GO

IF COL_LENGTH('dbo.CompanyExtensions', 'ConnectionTestMessage') IS NULL
BEGIN
    ALTER TABLE dbo.CompanyExtensions ADD ConnectionTestMessage nvarchar(1000) NULL;
END
GO

IF COL_LENGTH('dbo.CompanyExtensions', 'IsLegacyConnection') IS NULL
BEGIN
    ALTER TABLE dbo.CompanyExtensions
        ADD IsLegacyConnection bit NOT NULL
            CONSTRAINT DF_CompanyExtensions_IsLegacyConnection DEFAULT (0);

    -- Kolon bu batch'te eklendiği için güncelleme derlemesi çalışma anına bırakılır.
    EXEC (N'
        UPDATE ce
        SET ce.IsLegacyConnection = 1
        FROM dbo.CompanyExtensions ce
        WHERE EXISTS (
            SELECT 1
            FROM dbo.CompanyExtensionSettings s
            WHERE s.CompanyId = ce.CompanyId
              AND s.ExtensionId = ce.ExtensionId
              AND NULLIF(LTRIM(RTRIM(s.Value)), N'''') IS NOT NULL);
    ');
END
GO
