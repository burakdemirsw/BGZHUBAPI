-- Fatura / e-fatura numarasından fatura özeti: sipariş, müşteri, iletişim, adres, kargo (tek kayıt).
--#tool get_invoice_detail_by_invoice_number
--#description Tek faturanın bilgisi: sipariş numarası, müşteri, telefon, adres, tutar, fatura ve kargo takip bağlantısı. Satırlar: get_invoice_lines; bağlı irsaliye ve iade: get_linked_documents.
--#param search: Fatura ya da e-fatura numarası
--#returns OrderNumber, OrderDate, OrderTime, TotalPrice:integer, Description, DocumentNumber, InternalDescription, InvoiceNumber, InvoiceDate, InvoiceTime, EInvoiceNumber, InvoiceUrl, Customer, CurrAccCode, SalesUrl, CargoTrackingUrl, Phone, Mail, City, District, Address
CREATE OR ALTER PROCEDURE [dbo].[ai_get_invoice_detail_by_invoice_number] @search NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 1
           AllOrders.OrderNumber,
           AllOrders.OrderDate,
           AllOrders.OrderTime,
           TotalPrice = CAST(SUM(o.Loc_NetAmount) AS INT),
           Description = MIN(h.DocumentNumber),
           DocumentNumber = AllOrders.DocumentNumber,
           InternalDescription = o.InternalDescription,
           InvoiceNumber = o.InvoiceNumber,
           InvoiceDate = o.InvoiceDate,
           InvoiceTime = o.InvoiceTime,
           EInvoiceNumber = o.EInvoiceNumber,
           InvoiceUrl = 'https://api.doganedonusum.com/v1/earchives/external/uuid/'
                        + CAST(o.InvoiceHeaderId AS nvarchar(50)) + '/PDF',
           Customer = cust.CurrAccDescription,
           o.CurrAccCode,
           SalesUrl = MIN(i.SalesURL),
--#if ZTMSG_CargoBarcodes
           CargoTrackingUrl = MIN(cb.CargoTrackingUrl),
--#else
--@            CargoTrackingUrl = CAST('' AS NVARCHAR(250)),
--#end
           Phone = ISNULL(comm.Phone, ''),
           Mail = ISNULL(comm.Mail, ''),
           City = ct.CityDescription,
           District = dd.DistrictDescription,
           Address = addr.Address
    FROM AllInvoices o WITH (NOLOCK)
        LEFT JOIN AllOrders WITH (NOLOCK)
            ON AllOrders.OrderLineID = o.OrderLineID
        LEFT JOIN trOrderHeader h WITH (NOLOCK)
            ON h.OrderHeaderID = AllOrders.OrderHeaderID
--#if ZTMSG_CargoBarcodes
        LEFT JOIN ZTMSG_CargoBarcodes cb WITH (NOLOCK)
            ON cb.OrderNo = AllOrders.OrderNumber
--#end
        LEFT JOIN tpOrdersViaInternetInfo i WITH (NOLOCK)
            ON i.OrderHeaderID = AllOrders.OrderHeaderID
        LEFT JOIN prCurrAccPostalAddress a WITH (NOLOCK)
            ON a.PostalAddressID = o.BillingPostalAddressID
        LEFT JOIN cdCityDesc ct WITH (NOLOCK)
            ON ct.CityCode = a.CityCode
        LEFT JOIN cdDistrictDesc dd WITH (NOLOCK)
            ON dd.DistrictCode = a.DistrictCode
        OUTER APPLY
    (
        SELECT Phone = MAX(   CASE
                                  WHEN CommunicationTypeCode = 7 THEN
                                      CommAddress
                              END
                          ),
               Mail = MAX(   CASE
                                 WHEN CommunicationTypeCode = 3 THEN
                                     CommAddress
                             END
                         )
        FROM prCurrAccCommunication WITH (NOLOCK)
        WHERE CurrAccCode = o.CurrAccCode
              AND CommunicationTypeCode IN ( 3, 7 )
    ) comm
        OUTER APPLY
    (
        SELECT TOP (1)
            CurrAccDescription
        FROM cdCurrAccDesc WITH (NOLOCK)
        WHERE CurrAccCode = o.CurrAccCode
              AND LangCode = 'TR'
    ) cust
        OUTER APPLY
    (
        SELECT TOP (1)
            Address
        FROM prCurrAccPostalAddress WITH (NOLOCK)
        WHERE PostalAddressID = a.PostalAddressID
    ) addr
    WHERE o.EInvoiceNumber = @search
          OR o.InvoiceNumber = @search
    GROUP BY AllOrders.OrderNumber,
             AllOrders.OrderDate,
             AllOrders.OrderTime,
             AllOrders.DocumentNumber,
             o.InternalDescription,
             o.OfficeCode,
             o.WarehouseCode,
             o.CurrAccCode,
             comm.Phone,
             comm.Mail,
             cust.CurrAccDescription,
             ct.CityDescription,
             dd.DistrictDescription,
             addr.Address,
             o.InvoiceNumber,
             o.InvoiceDate,
             o.InvoiceTime,
             o.EInvoiceNumber,
             o.InvoiceHeaderId;
END
GO
