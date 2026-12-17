/*
    AI Sohbet, Nebim: get_shipments aracının kaydına hedef depo (ToWarehouseCode) eklenir; depo filtresinin çıkış ya da hedef
    depoyla eşleştiği yazılır.

    API'DEN SONRA çalıştırılır: kolonları ai_get_shipments'ın yeni hâli döndürür, onu da yeni API müşterinin Nebim'ine kurar
    (dbo.NebimProcedureSetups.Status = completed). Parametre listesi değişmediği için eski kayıt yeni prosedürle de çalışır.
    Yalnız eski metni taşıyan ortak kayıt değişir (CompanyId boş); tekrar çalıştırılabilir. Aynı metinler
    nebim-sql/kayit/NebimQueries_kayit.sql'dedir.
    Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @Now DATETIME2 = SYSDATETIME();

BEGIN TRANSACTION;

UPDATE dbo.NebimQueries
SET ToolDescription = N'İrsaliyeler, yeniden eskiye: tarih, cari / tedarikçi, depo, ürün, sipariş ya da fatura numarasına göre; filtreler isteğe bağlı. Depolar arası / mağazaya transfer irsaliyeleri de buradadır: ToWarehouseCode hedef depodur. Çıkan ShippingNumber ile get_shipment_lines.',
    UpdatedDate = @Now
WHERE CompanyId IS NULL
      AND ToolName = N'get_shipments'
      AND ToolDescription = N'İrsaliyeler, yeniden eskiye: tarih, cari / tedarikçi, depo, ürün, sipariş ya da fatura numarasına göre; filtreler isteğe bağlı. Çıkan ShippingNumber ile get_shipment_lines.';

UPDATE dbo.NebimQueries
SET SchemaJson = REPLACE(SchemaJson, N'"WarehouseDescription":{"type":"string"},', N'"WarehouseDescription":{"type":"string"},"ToWarehouseCode":{"type":"string"},"ToWarehouseDescription":{"type":"string"},'),
    UpdatedDate = @Now
WHERE CompanyId IS NULL
      AND ToolName = N'get_shipments'
      AND CHARINDEX(N'"ToWarehouseCode"', SchemaJson) = 0;

UPDATE p
SET Description = N'Depo kodu, örn. 1-0-1; çıkış ya da hedef depo. Boşsa bütün depolar',
    UpdatedDate = @Now
FROM dbo.NebimQueryParameters AS p
    INNER JOIN dbo.NebimQueries AS q ON q.Id = p.NebimQueryId
WHERE q.CompanyId IS NULL
      AND q.ToolName = N'get_shipments'
      AND p.ParameterName = N'WarehouseCode'
      AND p.Description = N'Depo kodu, örn. 1-0-1. Boşsa bütün depolar';

COMMIT TRANSACTION;

SELECT q.ToolDescription, q.SchemaJson, WarehouseCode = p.Description
FROM dbo.NebimQueries AS q
    INNER JOIN dbo.NebimQueryParameters AS p ON p.NebimQueryId = q.Id AND p.ParameterName = N'WarehouseCode'
WHERE q.CompanyId IS NULL AND q.ToolName = N'get_shipments';
