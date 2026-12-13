
/****** Object:  StoredProcedure [dbo].[ai_stock_by_itemcode_and_warehouseCode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_stock_by_itemcode_and_warehouseCode]
GO

/****** Object:  StoredProcedure [dbo].[ai_stock_by_barcode_and_warehouseCode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_stock_by_barcode_and_warehouseCode]
GO

/****** Object:  StoredProcedure [dbo].[ai_product_360_by_item_or_barcode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_product_360_by_item_or_barcode]
GO

/****** Object:  StoredProcedure [dbo].[ai_list_color]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_list_color]
GO

/****** Object:  StoredProcedure [dbo].[ai_list_all_offices]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_list_all_offices]
GO

/****** Object:  StoredProcedure [dbo].[ai_list_all_inner_process_description]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_list_all_inner_process_description]
GO

/****** Object:  StoredProcedure [dbo].[ai_list_all_dimentions]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_list_all_dimentions]
GO

/****** Object:  StoredProcedure [dbo].[ai_list_all_barcode_types]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_list_all_barcode_types]
GO

/****** Object:  StoredProcedure [dbo].[ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_orders_by_startdate_enddate]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_orders_by_startdate_enddate]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_ordernumber_by_curacccode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_ordernumber_by_curacccode]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_order_lines]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_order_lines]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_order_by_itemcode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_order_by_itemcode]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_nebim_warehouses]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_nebim_warehouses]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoices_by_startdate_enddate]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_invoices_by_startdate_enddate]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoicenumber_by_ordernumber]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_invoicenumber_by_ordernumber]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoicenumber_by_einvoicenumber]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_invoicenumber_by_einvoicenumber]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_lines]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_invoice_lines]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_detail_by_invoice_number]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_invoice_detail_by_invoice_number]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_by_itemCode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_invoice_by_itemCode]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_by_customerCode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_invoice_by_customerCode]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_by_curracccode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_invoice_by_curracccode]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_inner_process_lines]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_inner_process_lines]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_inner_list_by_innerprocesscode_startdate_enddate]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_inner_list_by_innerprocesscode_startdate_enddate]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_customer_from_communication_address]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_customer_from_communication_address]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_customer_addresses_by_curracccode]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_customer_addresses_by_curracccode]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_curracccode_by_taxnumber]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_curracccode_by_taxnumber]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_curracccode_by_mail]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_curracccode_by_mail]
GO

/****** Object:  StoredProcedure [dbo].[ai_get_curracccode_by_IdentityNum]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_get_curracccode_by_IdentityNum]
GO

/****** Object:  StoredProcedure [dbo].[ai_customer_by_customerName]    Script Date: 12.12.2026 21:37:51 ******/
DROP PROCEDURE [dbo].[ai_customer_by_customerName]
GO

/****** Object:  StoredProcedure [dbo].[ai_customer_by_customerName]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Fuzzy name search: already capped at TOP 10 (<= 100) -> left unchanged
CREATE   PROCEDURE [dbo].[ai_customer_by_customerName] @CustomerName NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 10 CurrAccCode = ca.CurrAccCode,
           d.CurrAccDescription AS CustomerName,
           CommAddress =comm.CommAddress
    FROM cdCurrAcc ca WITH (NOLOCK)
        INNER JOIN cdCurrAccDesc d WITH (NOLOCK)
            ON d.CurrAccCode = ca.CurrAccCode
               AND d.LangCode = 'TR'
        LEFT JOIN prCurrAccCommunication comm WITH (NOLOCK)
            ON comm.CurrAccCode = ca.CurrAccCode
               and comm.CommAddress like '%@%'
    WHERE REPLACE(LOWER(d.CurrAccDescription COLLATE Turkish_CI_AI), ' ', '') LIKE '%'
                                                                                   + REPLACE(
                                                                                                LOWER(@CustomerName COLLATE Turkish_CI_AI),
                                                                                                ' ',
                                                                                                ''
                                                                                            ) + '%'
    ORDER BY d.CurrAccDescription,
             ca.CurrAccCode,
             comm.CommAddress
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_curracccode_by_IdentityNum]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Definitive lookup (unique identity number) -> already TOP 1, left unchanged
CREATE   PROCEDURE [dbo].[ai_get_curracccode_by_IdentityNum] @IdentityNum NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 1  CurrAccCode,
           CurrAccDescription,
           TaxNumber
    from CurrAcc('TR')
    where IdentityNum = @IdentityNum
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_curracccode_by_mail]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Definitive lookup (unique e-mail) -> already TOP 1, left unchanged
CREATE   PROCEDURE [dbo].[ai_get_curracccode_by_mail] @Email NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 1  ca.CurrAccCode,
           d.CurrAccDescription AS CustomerName,
           Email = comm.CommAddress
    FROM cdCurrAcc ca WITH (NOLOCK)
        INNER JOIN cdCurrAccDesc d WITH (NOLOCK)
            ON d.CurrAccCode = ca.CurrAccCode
               AND d.LangCode = 'TR'
        INNER JOIN prCurrAccCommunication comm WITH (NOLOCK)
            ON comm.CurrAccCode = ca.CurrAccCode
               AND comm.CommunicationTypeCode = 3
    WHERE LOWER(LTRIM(RTRIM(comm.CommAddress))) = LOWER(LTRIM(RTRIM(@Email)))
    ORDER BY d.CurrAccDescription,
             ca.CurrAccCode;
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_curracccode_by_taxnumber]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Definitive lookup (unique tax number) -> TOP 1 added
CREATE   PROCEDURE [dbo].[ai_get_curracccode_by_taxnumber] @TaxNumber NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 1 CurrAccCode,
           CurrAccDescription,
           TaxNumber
    from CurrAcc('TR')
    where TaxNumber = @TaxNumber
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_customer_addresses_by_curracccode]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (multiple addresses per customer) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_customer_addresses_by_curracccode] @CurrAccCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           CurrAcc.CurrAccCode,
           CurrAcc.CurrAccDescription,
           CurrAccPostalAddress.AddressTypeDescription,
           CurrAccPostalAddress.DistrictDescription,
           CurrAccPostalAddress.CityDescription,
           StateDescription,
           CountryDescription
    from CurrAccPostalAddress('TR')
        inner join CurrAcc('TR')
            on CurrAcc.CurrAccCode = CurrAccPostalAddress.CurrAccCode
    where CurrAccPostalAddress.CurrAccCode = @CurrAccCode
    group by CurrAcc.CurrAccCode,
             CurrAcc.CurrAccDescription,
             CurrAccPostalAddress.AddressTypeDescription,
             CurrAccPostalAddress.DistrictDescription,
             CurrAccPostalAddress.CityDescription,
             StateDescription,
             CountryDescription
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_customer_from_communication_address]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Fuzzy search: already capped at TOP 10 (<= 100) -> left unchanged
CREATE   PROCEDURE [dbo].[ai_get_customer_from_communication_address] @commAddress NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 10
        CurrAccDescription = cdCurrAccDesc.CurrAccDescription,
        prCurrAccCommunication.CurrAccCode,
        CommAddress
    from prCurrAccCommunication
        left outer join cdCurrAccDesc
            on cdCurrAccDesc.CurrAccCode = prCurrAccCommunication.CurrAccCode
    where CommAddress like '%' + Replace(@commAddress, ' ', '') + '%'
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_inner_list_by_innerprocesscode_startdate_enddate]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Date range query -> max 7-day range validation added; TOP 100 already present
CREATE   PROCEDURE [dbo].[ai_get_inner_list_by_innerprocesscode_startdate_enddate]
    @InnerProcessCode NVARCHAR(255),
    @StartDate NVARCHAR(20),
    @EndDate NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL
       OR CAST(@StartDate AS DATE) > CAST(@EndDate AS DATE)
       OR DATEDIFF(DAY, CAST(@StartDate AS DATE), CAST(@EndDate AS DATE)) > 7
    BEGIN
        RAISERROR('Tarih araligi en fazla 7 gun olabilir ve baslangic tarihi bitis tarihinden sonra olamaz.', 16, 1);
        RETURN;
    END

    select top 100
        trInnerHeader.InnerNumber,
        trInnerHeader.OperationDate,
        trInnerHeader.OperationTime,
        trInnerHeader.Description,
        trInnerHeader.WarehouseCode,
        Warehouse.WarehouseDescription,
        trInnerHeader.ToWarehouseCode,
        _warehouse.WarehouseDescription
    from trInnerHeader
        left join Warehouse('TR')
            on Warehouse.WarehouseCode = trInnerHeader.WarehouseCode
        left join Warehouse('TR') as _warehouse
            on Warehouse.WarehouseCode = trInnerHeader.ToWarehouseCode
    where InnerProcessCode = @InnerProcessCode
          and trInnerHeader.OperationDate >= @StartDate
          and trInnerHeader.OperationDate <= @EndDate
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_inner_process_lines]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (lines of one inner process) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_inner_process_lines] @InnerNumber NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           AllInnerLines.OperationDate,
           AllInnerLines.OperationTime,
           AllInnerLines.ItemCode,
           cdItemDesc.ItemDescription,
           AllInnerLines.ColorCode,
           cdColorDesc.ColorDescription,
           AllInnerLines.ItemDim1Code,
           AllInnerLines.Qty1
    from AllInnerLines
        left join cdItemDesc
            on cdItemDesc.ItemCode = AllInnerLines.ItemCode
        left join cdColorDesc
            on cdColorDesc.ColorCode = AllInnerLines.ColorCode
    where InnerNumber = @InnerNumber
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_by_curracccode]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (invoices of one customer) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_invoice_by_curracccode] @CurrAccCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           trInvoiceHeader.InvoiceNumber,
           trInvoiceHeader.InvoiceTime,
           trInvoiceHeader.InvoiceDate,
           CurrAcc.CurrAccCode,
           CurrAcc.CurrAccDescription
    from trInvoiceHeader
        inner join CurrAcc('TR')
            on CurrAcc.CurrAccCode = trInvoiceHeader.CurrAccCode
    where trInvoiceHeader.CurrAccCode = @CurrAccCode
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_by_customerCode]    Script Date: 12.12.2026 21:37:51 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (invoices of one customer) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_invoice_by_customerCode] @CurrAccCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 100
           i.InvoiceNumber,
           i.EInvoiceNumber,
           InvoiceDate = CAST(MIN(i.InvoiceDate) AS DATE),
           InvoiceTime = MIN(i.InvoiceTime),
           i.CurrAccCode,
           CustomerName = ISNULL(c.CurrAccDescription, ''),
           i.OfficeCode,
           i.WarehouseCode,
           NetLineTotal = i.Loc_NetAmount,
           InvoiceUrl = CASE
                            WHEN MAX(i.InvoiceHeaderId) IS NULL THEN
                                NULL
                            ELSE
                                'https://api.doganedonusum.com/v1/earchives/external/uuid/'
                                + CAST(MAX(i.InvoiceHeaderId) AS NVARCHAR(50)) + '/PDF'
                        END
    FROM AllInvoices i WITH (NOLOCK)
        LEFT JOIN cdCurrAccDesc c WITH (NOLOCK)
            ON c.CurrAccCode = i.CurrAccCode
               AND c.LangCode = 'TR'
    WHERE i.CurrAccCode = @CurrAccCode
    GROUP BY i.InvoiceNumber,
             i.EInvoiceNumber,
             i.CurrAccCode,
             c.CurrAccDescription,
             i.OfficeCode,
             i.WarehouseCode,
             i.Loc_NetAmount
    ORDER BY InvoiceDate DESC,
             InvoiceTime DESC,
             i.InvoiceNumber DESC;
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_by_itemCode]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing: already capped at TOP 10 (<= 100) -> left unchanged
CREATE   PROCEDURE [dbo].[ai_get_invoice_by_itemCode] @ItemCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 10
        trInvoiceHeader.InvoiceDate,
        trInvoiceHeader.InvoiceTime,
        CurrAcc.CurrAccCode,
        CurrAcc.CurrAccDescription,
        trInvoiceHeader.InvoiceNumber,
        trInvoiceLine.ItemCode
    from trInvoiceHeader
        inner join trInvoiceLine
            on trInvoiceLine.InvoiceHeaderID = trInvoiceHeader.InvoiceHeaderID
        inner join CurrAcc('TR')
            on CurrAcc.CurrAccCode = trInvoiceHeader.CurrAccCode
    where trInvoiceLine.ItemCode = @ItemCode
    order by InvoiceDate Desc,
             InvoiceTime desc
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_detail_by_invoice_number]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Definitive lookup (exact invoice/e-invoice number) -> TOP 1 added
CREATE   PROCEDURE [dbo].[ai_get_invoice_detail_by_invoice_number] @search NVARCHAR(255)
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
           CargoTrackingUrl = MIN(cb.CargoTrackingUrl),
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
        LEFT JOIN ZTMSG_CargoBarcodes cb WITH (NOLOCK)
            ON cb.OrderNo = AllOrders.OrderNumber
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

/****** Object:  StoredProcedure [dbo].[ai_get_invoice_lines]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (lines of one invoice) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_invoice_lines] @InvoiceNumber NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 100
           o.InvoiceNumber,
           o.InvoiceDate,
           o.InvoiceTime,
           o.ItemCode,
           ItemDescription = ISNULL(id.ItemDescription, ''),
           ColorDescription = ISNULL(cd.ColorDescription, ''),
           o.ItemDim1Code,
           o.Qty1,
           o.Loc_NetAmount
    FROM AllInvoices o WITH (NOLOCK)
        LEFT JOIN cdItemDesc id WITH (NOLOCK)
            ON id.ItemCode = o.ItemCode
               AND id.LangCode = 'TR'
        LEFT JOIN cdColorDesc cd WITH (NOLOCK)
            ON cd.ColorCode = o.ColorCode
               AND cd.LangCode = 'TR'
    WHERE o.InvoiceNumber = @InvoiceNumber
    ORDER BY o.ItemCode,
             o.ColorCode,
             o.ItemDim1Code;
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoicenumber_by_einvoicenumber]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Definitive lookup (exact e-invoice number) -> already TOP 1, left unchanged
-- NOTE: table name "trInvocieHeader" looks like a pre-existing typo for "trInvoiceHeader"
-- in the original script; left as-is since it is outside the scope of this change.
CREATE   PROCEDURE [dbo].[ai_get_invoicenumber_by_einvoicenumber] @EInvoiceNumber NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 1
        InvoiceDate,
        InvoiceTime,
        InvoiceNumber,
        EInvoiceNumber,
        CurrAccCode
    from trInvocieHeader
    where EInvoiceNumber = @EInvoiceNumber
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoicenumber_by_ordernumber]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (an order can have more than one invoice, e.g. partial shipments) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_invoicenumber_by_ordernumber] @OrderNumber NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           AllInvoices.InvoiceDate,
           AllInvoices.InvoiceTime,
           AllInvoices.InvoiceNumber,
           AllInvoices.EInvoiceNumber
    from AllInvoices
        inner join AllOrders
            on AllOrders.OrderLineId = AllInvoices.OrderLineId
    where AllOrders.OrderNumber = @OrderNumber
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_invoices_by_startdate_enddate]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Date range query -> max 7-day range validation added; TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_invoices_by_startdate_enddate]
    @EndDate NVARCHAR(20),
    @StartDate NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL
       OR CAST(@StartDate AS DATE) > CAST(@EndDate AS DATE)
       OR DATEDIFF(DAY, CAST(@StartDate AS DATE), CAST(@EndDate AS DATE)) > 7
    BEGIN
        RAISERROR('Tarih araligi en fazla 7 gun olabilir ve baslangic tarihi bitis tarihinden sonra olamaz.', 16, 1);
        RETURN;
    END

    SELECT top 100
           i.InvoiceDate,
           i.InvoiceTime,
           i.InvoiceNumber,
           i.Description,
           i.CurrAccCode,
           c.CurrAccDescription
    FROM AllInvoices i WITH (NOLOCK)
        LEFT JOIN cdCurrAccDesc c WITH (NOLOCK)
            ON c.CurrAccCode = i.CurrAccCode
               AND c.LangCode = 'TR'
    WHERE CAST(i.InvoiceDate AS DATE)
    BETWEEN @StartDate AND @EndDate
    GROUP BY i.InvoiceDate,
             i.InvoiceTime,
             i.InvoiceNumber,
             i.Description,
             i.CurrAccCode,
             c.CurrAccDescription
    ORDER BY i.InvoiceDate DESC,
             i.InvoiceTime DESC,
             i.InvoiceNumber DESC;
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_nebim_warehouses]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Reference list -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_nebim_warehouses]
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 100
           IsOfficeWarehouse = CASE
                                   WHEN cdWarehouse.CurrAccCode = '' THEN
                                       CAST(0 AS bit)
                                   ELSE
                                       CAST(1 AS bit)
                               END,
           StoreDescription = cdCurrAccDesc.CurrAccDescription,
           StoreCode = cdWarehouse.CurrAccCode,
           WarehouseCode = cdWarehouse.WarehouseCode,
           WarehouseDescription = cdWarehouseDesc.WarehouseDescription,
           OfficeCode = cdWarehouse.OfficeCode,
           OfficeDescription = cdOfficeDesc.OfficeDescription
    FROM cdWarehouse
        LEFT OUTER JOIN cdWarehouseDesc
            ON cdWarehouseDesc.WarehouseCode = cdWarehouse.WarehouseCode
        LEFT OUTER JOIN cdCurrAccDesc
            ON cdCurrAccDesc.CurrAccCode = cdWarehouse.CurrAccCode
        LEFT OUTER JOIN cdOfficeDesc
            ON cdOfficeDesc.OfficeCode = cdWarehouse.OfficeCode
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_order_by_itemcode]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing: already capped at TOP 10 (<= 100) -> left unchanged
CREATE   PROCEDURE [dbo].[ai_get_order_by_itemcode] @ItemCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 10
        trOrderHeader.OrderDate,
        trOrderHeader.OrderTime,
        cdCurrAccDesc.CurrAccCode,
        cdCurrAccDesc.CurrAccDescription,
        trOrderHeader.OrderNumber,
        trOrderLine.ItemCode
    from trOrderHeader
        inner join trOrderLine
            on trOrderLine.OrderHeaderID = trOrderHeader.OrderHeaderID
        inner join cdCurrAccDesc
            on cdCurrAccDesc.CurrAccCode = trOrderHeader.CurrAccCode
    where trOrderLine.ItemCode = @ItemCode
    order by OrderDate Desc,
             OrderTime desc
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_order_lines]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (lines of one order) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_order_lines] @OrderNumber NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 100
           o.OrderNumber,
           o.OrderDate,
           o.OrderTime,
           o.ItemCode,
           ItemDescription = ISNULL(id.ItemDescription, ''),
           ColorDescription = ISNULL(cd.ColorDescription, ''),
           o.ItemDim1Code,
           o.Qty1,
           o.CancelQty1,
           o.Loc_NetAmount
    FROM AllOrders o WITH (NOLOCK)
        LEFT JOIN cdItemDesc id WITH (NOLOCK)
            ON id.ItemCode = o.ItemCode
               AND id.LangCode = 'TR'
        LEFT JOIN cdColorDesc cd WITH (NOLOCK)
            ON cd.ColorCode = o.ColorCode
               AND cd.LangCode = 'TR'
    WHERE o.OrderNumber = @OrderNumber
    ORDER BY o.ItemCode,
             o.ColorCode,
             o.ItemDim1Code;
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_ordernumber_by_curacccode]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (orders of one customer) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_ordernumber_by_curacccode] @CurrAccCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           trOrderHeader.OrderDate,
           trOrderHeader.OrderTime,
           trOrderHeader.OrderNumber,
           CurrAcc.CurrAccCode,
           CurrAcc.CurrAccDescription
    from trOrderHeader
        inner join CurrAcc('TR')
            on CurrAcc.CurrAccCode = trOrderHeader.CurrAccCode
    where trOrderHeader.CurrAccCode = @CurrAccCode
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_orders_by_startdate_enddate]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Date range query -> max 7-day range validation added; TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_orders_by_startdate_enddate]
    @EndDate NVARCHAR(20),
    @StartDate NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL
       OR CAST(@StartDate AS DATE) > CAST(@EndDate AS DATE)
       OR DATEDIFF(DAY, CAST(@StartDate AS DATE), CAST(@EndDate AS DATE)) > 7
    BEGIN
        RAISERROR('Tarih araligi en fazla 7 gun olabilir ve baslangic tarihi bitis tarihinden sonra olamaz.', 16, 1);
        RETURN;
    END

    SELECT top 100
           o.OrderDate,
           o.OrderTime,
           o.OrderNumber,
           o.DocumentNumber,
           o.CurrAccCode,
           CurrAccDescription = ISNULL(c.CurrAccDescription, '')
    FROM AllOrders o WITH (NOLOCK)
        LEFT JOIN cdCurrAccDesc c WITH (NOLOCK)
            ON c.CurrAccCode = o.CurrAccCode
               AND c.LangCode = 'TR'
    WHERE CAST(o.OrderDate AS DATE)
    BETWEEN @StartDate AND @EndDate
    GROUP BY o.OrderDate,
             o.OrderTime,
             o.OrderNumber,
             o.DocumentNumber,
             o.CurrAccCode,
             c.CurrAccDescription
    ORDER BY o.OrderDate DESC,
             o.OrderTime DESC;
END

GO

/****** Object:  StoredProcedure [dbo].[ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (shelf stock, potentially multiple shelves/warehouses) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode]
    @warehouseCode NVARCHAR(255),
    @ItemDim1Code NVARCHAR(255),
    @ShelfNo NVARCHAR(255),
    @colorcode NVARCHAR(255),
    @ItemCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           AllProductStock.WarehouseCode,
           ShelfNo,
           AllProductStock.ItemCode,
           cdItemDesc.ItemCode,
           AllProductStock.ColorCode,
           cdColorDesc.ColorDescription,
           ItemDim1Code,
           Quantity = SUM(Quantity)
    from AllProductStock
        left join cdItemDesc
            on cdItemDesc.ItemCode = AllProductStock.ItemCode
        left join cdColorDesc
            on cdColorDesc.ColorCode = AllProductStock.ColorCode
    where (
              @ItemCode is null
              or AllProductStock.ItemCode = @ItemCode
          )
          and (
                  @ShelfNo is null
                  or AllProductStock.ShelfNo = @ShelfNo
              )
          and (
                  @ColorCode is null
                  or AllProductStock.ColorCode = @ColorCode
              )
          and (
                  @ItemDim1Code is null
                  or AllProductStock.ItemDim1Code = @ItemDim1Code
              )
          and (
                  @WarehouseCode is null
                  or AllProductStock.WarehouseCode = @WarehouseCode
              )
    group by WarehouseCode,
             ShelfNo,
             AllProductStock.ItemCode,
             cdItemDesc.ItemCode,
             AllProductStock.ColorCode,
             cdColorDesc.ColorDescription,
             ItemDim1Code
END

GO

/****** Object:  StoredProcedure [dbo].[ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (barcodes of one item/type, can span multiple colors/dims) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode]
    @ItemCode NVARCHAR(255),
    @BarcodeTypeCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           prItemBarcode.ItemCode,
           prItemBarcode.ColorCode,
           prItemBarcode.ItemDim1Code,
           prItemBarcode.Barcode,
           prItemBarcode.BarcodeTypeCode
    from prItemBarcode
    where ItemCode = @ItemCode
          and BarcodeTypeCode = @BarcodeTypeCode
END

GO

/****** Object:  StoredProcedure [dbo].[ai_list_all_barcode_types]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Reference list -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_list_all_barcode_types]
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           BarcodeTypeCode
    from cdBarcodeTypeDesc
    group by BarcodeTypeCode
END

GO

/****** Object:  StoredProcedure [dbo].[ai_list_all_dimentions]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Reference list -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_list_all_dimentions]
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           ItemDim1Code
    from cdItemDim1
    group by ItemDim1Code
END

GO

/****** Object:  StoredProcedure [dbo].[ai_list_all_inner_process_description]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Reference list -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_list_all_inner_process_description]
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           InnerProcessCode,
           InnerProcessDescription = InnerProcessDescription
    from bsInnerProcessDesc
    where LangCode = 'TR'
          and InnerProcessCode IN ( 'c', 'co', 'cı', 'oc', 'sa', 'wt' )
END

GO

/****** Object:  StoredProcedure [dbo].[ai_list_all_offices]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Reference list -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_list_all_offices]
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           cdOfficeDesc.OfficeCode,
           cdOfficeDesc.OfficeDescription
    from cdOffice
        inner join cdOfficeDesc
            on cdOfficeDesc.OfficeCode = cdOffice.OfficeCode
               and cdOfficeDesc.LangCode = 'TR'
END

GO

/****** Object:  StoredProcedure [dbo].[ai_list_color]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Reference list -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_list_color]
AS
BEGIN
    SET NOCOUNT ON;

    select top 100
           ColorCode,
           ColorDescription
    from cdColorDesc
    where LangCode = 'TR'
    group by ColorCode,
             ColorDescription
END

GO

/****** Object:  StoredProcedure [dbo].[ai_product_360_by_item_or_barcode]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Definitive lookup (360 view of a single product) -> TOP 1 made explicit on final SELECT
CREATE   PROCEDURE [dbo].[ai_product_360_by_item_or_barcode]
    @warehouseCode NVARCHAR(255),
    @itemCode NVARCHAR(255),
    @barcode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    WITH Resolved
    AS (SELECT ItemCode = COALESCE(NULLIF(@itemCode, ''),
                          (
                              SELECT TOP 1
                                  pib.ItemCode
                              FROM prItemBarcode pib
                              WHERE pib.Barcode = @barcode
                          )),
               ColorCode =
               (
                   SELECT TOP 1
                       pib.ColorCode
                   FROM prItemBarcode pib
                   WHERE pib.Barcode = @barcode
               ),
               ItemDim1Code =
               (
                   SELECT TOP 1
                       pib.ItemDim1Code
                   FROM prItemBarcode pib
                   WHERE pib.Barcode = @barcode
               )
       ),
         Base
    AS (SELECT TOP 1
            ItemCode,
            ColorCode = ISNULL(ColorCode, ''),
            ItemDim1Code = ISNULL(ItemDim1Code, '')
        FROM Resolved
        WHERE ItemCode IS NOT NULL
       )
    SELECT TOP 1
           b.ItemCode,
           InputBarcode = @barcode,
           ProductDescription =
           (
               SELECT TOP 1
                   d.ItemDescription
               FROM cdItemDesc d
               WHERE d.ItemCode = b.ItemCode
                     AND d.LangCode = 'TR'
           ),
           ProductPhotoUrl =
           (
               SELECT TOP 1
                   dbo.GetProductPhotoUrl(pib.Barcode)
               FROM prItemBarcode pib
               WHERE pib.ItemCode = b.ItemCode
               ORDER BY pib.Barcode DESC
           ),
           TotalQty = CAST(ISNULL(
                           (
                               SELECT SUM(ISNULL(s.In_Qty1, 0) - ISNULL(s.Out_Qty1, 0))
                               FROM trStock s
                               WHERE s.ItemCode = b.ItemCode
                                     AND (
                                             @warehouseCode IS NULL
                                             OR @warehouseCode = ''
                                             OR s.WarehouseCode = @warehouseCode
                                         )
                           ),
                           0
                                 ) AS DECIMAL(18, 2)),
           WarehouseCount = ISNULL(
                            (
                                SELECT COUNT(DISTINCT s.WarehouseCode)
                                FROM trStock s
                                WHERE s.ItemCode = b.ItemCode
                                      AND (
                                              @warehouseCode IS NULL
                                              OR @warehouseCode = ''
                                              OR s.WarehouseCode = @warehouseCode
                                          )
                            ),
                            0
                                  )
    FROM Base b;
END

GO

/****** Object:  StoredProcedure [dbo].[ai_stock_by_barcode_and_warehouseCode]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (stock can span multiple warehouses when @warehouseCode is not given) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_stock_by_barcode_and_warehouseCode]
    @warehouseCode NVARCHAR(255),
    @barcode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 100
           cdOfficeDesc.OfficeCode,
           cdOfficeDesc.OfficeDescription,
           cdWarehouseDesc.WarehouseDescription,
           trStock.WarehouseCode,
           trStock.ItemCode,
           trStock.ColorCode,
           trStock.ItemDim1Code,
           cdColorDesc.ColorDescription,
           SUM(trStock.In_Qty1 - trStock.Out_Qty1) AS Stock
    FROM trStock
        LEFT OUTER JOIN cdWarehouse
            ON cdWarehouse.WarehouseCode = trStock.WarehouseCode
        LEFT OUTER JOIN cdWarehouseDesc
            ON cdWarehouseDesc.WarehouseCode = trStock.WarehouseCode
        LEFT OUTER JOIN cdCurrAccDesc
            ON cdCurrAccDesc.CurrAccCode = cdWarehouse.CurrAccCode
        LEFT OUTER JOIN cdOfficeDesc
            ON cdOfficeDesc.OfficeCode = cdWarehouse.OfficeCode
        INNER JOIN cdColorDesc
            ON cdColorDesc.ColorCode = trStock.ColorCode
               AND cdColorDesc.LangCode = 'TR'
    WHERE trStock.ItemCode =
    (
        select top 1 Itemcode from prItemBarcode where Barcode = @barcode
    )
          AND trStock.ColorCode =
          (
              select top 1 ColorCode from prItemBarcode where Barcode = @barcode
          )
          AND trStock.ItemDim1Code =
          (
              select top 1 ItemDim1Code from prItemBarcode where Barcode = @barcode
          )
          AND (
                  @warehouseCode is null
                  or trStock.WarehouseCode = @warehouseCode
              )
    GROUP BY cdOfficeDesc.OfficeCode,
             cdOfficeDesc.OfficeDescription,
             cdWarehouseDesc.WarehouseDescription,
             trStock.WarehouseCode,
             trStock.ItemCode,
             cdColorDesc.ColorDescription,
             trStock.ColorCode,
             trStock.ItemDim1Code
END

GO

/****** Object:  StoredProcedure [dbo].[ai_stock_by_itemcode_and_warehouseCode]    Script Date: 12.12.2026 21:37:52 ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO


-- Listing (stock can span multiple warehouses/colors/dims) -> TOP 100 cap added
CREATE   PROCEDURE [dbo].[ai_stock_by_itemcode_and_warehouseCode]
    @Itemdim1code NVARCHAR(255),
    @WarehouseCode NVARCHAR(255),
    @colorcode NVARCHAR(255),
    @ItemCode NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    WITH StockData
    AS (SELECT cdOfficeDesc.OfficeCode,
               cdOfficeDesc.OfficeDescription,
               cdWarehouseDesc.WarehouseDescription,
               trStock.WarehouseCode,
               trStock.ItemCode,
               trStock.ColorCode,
               trStock.ItemDim1Code,
               cdColorDesc.ColorDescription,
               SUM(trStock.In_Qty1 - trStock.Out_Qty1) AS Stock
        FROM trStock
            LEFT JOIN cdWarehouse
                ON cdWarehouse.WarehouseCode = trStock.WarehouseCode
            LEFT JOIN cdWarehouseDesc
                ON cdWarehouseDesc.WarehouseCode = trStock.WarehouseCode
            LEFT JOIN cdCurrAccDesc
                ON cdCurrAccDesc.CurrAccCode = cdWarehouse.CurrAccCode
            LEFT JOIN cdOfficeDesc
                ON cdOfficeDesc.OfficeCode = cdWarehouse.OfficeCode
            INNER JOIN cdColorDesc
                ON cdColorDesc.ColorCode = trStock.ColorCode
                   AND cdColorDesc.LangCode = 'TR'
        WHERE trStock.ItemCode = @ItemCode
              AND (
                      @WarehouseCode is null
                      or trStock.WarehouseCode = @WarehouseCode
                  )
              AND (
                      @ColorCode is null
                      or trStock.ColorCode = @ColorCode
                  )
              AND (
                      @ItemDim1Code is null
                      or trStock.ItemDim1Code = @ItemDim1Code
                  )
        GROUP BY cdOfficeDesc.OfficeCode,
                 cdOfficeDesc.OfficeDescription,
                 cdWarehouseDesc.WarehouseDescription,
                 trStock.WarehouseCode,
                 trStock.ItemCode,
                 trStock.ColorCode,
                 trStock.ItemDim1Code,
                 cdColorDesc.ColorDescription
       )
    SELECT top 100 *
    FROM StockData;
END

GO


