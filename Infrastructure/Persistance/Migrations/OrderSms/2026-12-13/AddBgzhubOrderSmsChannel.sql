/*
    E-Ticaret AI Asistanı'nın açtığı siparişlerin Ticimax'teki kaynağı "Web" yerine "BGZHUB" oldu
    (TicimaxStorefrontOrderGateway.OrderSource). E-Ticaret SMS tanımadığı kaynağa SMS göndermez; bu yüzden:
      - "bgzhub" bilinen kaynak olarak eklenir (pazaryeri değil, SMS varsayılan açık),
      - eski "web" kaynağı önceki siparişler için kalır, adı ayrışsın diye değişir,
      - şirket "web" için karar verdiyse (açık / kapalı) aynı karar "bgzhub"a taşınır.

    Yeni kaynakla sipariş gönderen API sürümü yayınlanmadan ÖNCE çalıştırılır; yoksa arada gelen asistan siparişlerine SMS
    gitmez. Önkoşul: AddOrderSmsChannels.sql. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME2 = SYSUTCDATETIME();

IF NOT EXISTS (SELECT 1 FROM dbo.OrderSmsProviderChannels WHERE ProviderCode = N'ticimax' AND ChannelKey = N'bgzhub')
    INSERT INTO dbo.OrderSmsProviderChannels (ProviderCode, ChannelKey, ChannelName, IsMarketplace, IsSmsEnabledByDefault, SortOrder)
    VALUES (N'ticimax', N'bgzhub', N'E-Ticaret AI Asistanı', 0, 1, 6);

UPDATE dbo.OrderSmsProviderChannels
SET ChannelName = N'E-Ticaret AI Asistanı (eski siparişler)', SortOrder = 8
WHERE ProviderCode = N'ticimax' AND ChannelKey = N'web' AND ChannelName = N'E-Ticaret AI Asistanı';

INSERT INTO dbo.OrderSmsChannelSettings
    (Id, CompanyId, SourceCompanyExtensionId, ChannelKey, ChannelName, IsSmsEnabled, LastSeenDate, LastUpdatedUserId, CreatedDate, UpdatedDate)
SELECT NEWID(), s.CompanyId, s.SourceCompanyExtensionId, N'bgzhub', N'BGZHUB', s.IsSmsEnabled, NULL, s.LastUpdatedUserId, @now, @now
FROM dbo.OrderSmsChannelSettings s
WHERE s.ChannelKey = N'web'
  AND s.IsSmsEnabled IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM dbo.OrderSmsChannelSettings x
      WHERE x.SourceCompanyExtensionId = s.SourceCompanyExtensionId AND x.ChannelKey = N'bgzhub');

COMMIT TRANSACTION;
GO
