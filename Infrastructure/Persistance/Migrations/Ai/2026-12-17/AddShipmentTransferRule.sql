/*
    AI Sohbet, Nebim: "Depo transferi kodunun doğrulanması" talimatına transferin iki yerde (iç işlem fişi ve hedef deposu dolu
    irsaliye) aranacağı eklenir. Talimat yalnız iç işlem fişini anlattığı için AI, mağazaya irsaliyeyle gönderen firmada
    "transfer kaydı yok" diyordu.

    Bütün firmalar için ortak kayıttır (CompanyId boş). Yalnız eski cümle yenisiyle değişir; ekrandan düzeltilmiş metne
    dokunulmaz, tekrar çalıştırılabilir. API sürümüne bağlı değildir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @NebimId UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');
DECLARE @Title NVARCHAR(200) = N'Depo transferi kodunun doğrulanması';
DECLARE @OldText NVARCHAR(MAX) = N'InnerProcessCode gerektiren sorgularda (ör. depo transferi) get_inner_list_by_innerprocesscode_startdate_enddate aracını çağırmadan önce kodu doğrula.';
DECLARE @NewText NVARCHAR(MAX) = N'Depolar arası ve mağazaya transfer Nebim''de iki yerde tutulur; transfer sorusunda her zaman ikisine de bak:
- İç işlem fişi: trInnerHeader → trInnerLine, InnerProcessCode WT; hedef depo ToWarehouseCode, tarih OperationDate.
- İrsaliye: trShipmentHeader → trShipmentLine, ToWarehouseCode dolu olan irsaliyeler; hedef depo ToWarehouseCode, tarih ShippingDate.
Özel sorguda ikisini UNION ALL ile birleştir; ilk transfer tarihi ikisinin en erkenidir. İkisine de bakmadan "transfer kaydı yok" deme.

İç işlem fişlerini get_inner_list_by_innerprocesscode_startdate_enddate aracıyla listelemeden önce InnerProcessCode değerini doğrula.';

UPDATE dbo.KnowledgeBaseEntries
SET Content = REPLACE(Content, @OldText, @NewText),
    UpdatedDate = SYSDATETIME()
WHERE AppCode = N'AI_CHAT'
      AND CompanyId IS NULL
      AND ExtensionId = @NebimId
      AND Title = @Title
      AND CHARINDEX(@OldText, Content) > 0;

SELECT Degisen = @@ROWCOUNT;

SELECT Title, IsActive, UpdatedDate, Content
FROM dbo.KnowledgeBaseEntries
WHERE AppCode = N'AI_CHAT' AND CompanyId IS NULL AND ExtensionId = @NebimId AND Title = @Title;
