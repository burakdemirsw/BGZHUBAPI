-- AppLogs birikmiş kayıt temizliği (bir kerelik; tekrar çalıştırılabilir).
-- Kalanlar: hata / uyarı / bilgi kayıtlarının son 60 günü, hatalı isteklerin (400 ve üzeri) son 7 günü.
-- Satır satır silmek transaction log'u büyütür; bunun yerine kalacak satırlar kenara alınır, tablo boşaltılır, geri yazılır.
-- Çalışırken tablo kilitlidir (log yazan istekler birkaç saniye bekler). Hata olursa hiçbir şey değişmez.
-- Sonrasını APP_LOG_CLEANUP işi yapar.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.AppLogs', N'U') IS NOT NULL
BEGIN
    DECLARE @now DATETIME2(7) = SYSDATETIME();

    IF OBJECT_ID(N'tempdb..#AppLogsKeep') IS NOT NULL DROP TABLE #AppLogsKeep;

    BEGIN TRANSACTION;

    SELECT [Id], [Level], [Message], [StackTrace], [Source], [RequestPath], [RequestMethod],
           -- Eski kayıtlarda oturum anahtarı açık duruyordu
           CASE WHEN [QueryString] LIKE N'%access[_]token=%' THEN NULL ELSE [QueryString] END AS [QueryString],
           [StatusCode], [UserIp], [CreatedDate]
    INTO #AppLogsKeep
    FROM dbo.AppLogs WITH (TABLOCKX, HOLDLOCK)
    WHERE ([Level] <> N'Request' AND [CreatedDate] >= DATEADD(DAY, -60, @now))
       OR ([Level] = N'Request' AND [StatusCode] >= 400 AND [CreatedDate] >= DATEADD(DAY, -7, @now));

    TRUNCATE TABLE dbo.AppLogs;

    INSERT INTO dbo.AppLogs ([Id], [Level], [Message], [StackTrace], [Source], [RequestPath], [RequestMethod],
                             [QueryString], [StatusCode], [UserIp], [CreatedDate])
    SELECT [Id], [Level], [Message], [StackTrace], [Source], [RequestPath], [RequestMethod],
           [QueryString], [StatusCode], [UserIp], [CreatedDate]
    FROM #AppLogsKeep;

    COMMIT TRANSACTION;

    DROP TABLE #AppLogsKeep;
END
