-- AI Sohbet'in Nebim araçları: BgzHub.dbo.NebimQueries, NebimQueryParameters, NebimQueryCategories, NebimQueryCategoryMaps.
-- Araçlar bütün firmalar için ortaktır (CompanyId boş) ve ToolName ile eşleşir: olan güncellenir, olmayan eklenir; tekrar
-- çalıştırılabilir. Firmanın aynı adlı kendi aracı varsa dokunulmaz, o firmada o kullanılır.
-- Var olan kaydın IsActive, ExamplePrompt (doluysa) ve kategori eşleşmeleri korunur; kategori yalnız eklenir.
-- ParameterName, SP'deki parametre adıyla harfi harfine aynı olmalıdır: Integrator adı birebir arar.
-- save_custom_query açık ve onaysızdır; politikası, talimatı ve Nebim bilgisi: OzelSorgu_kayit.sql (bundan sonra çalıştırılır).
-- Önceki hâli: onceki_kayitlar.json
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Now DATETIME2 = SYSDATETIME();

DECLARE @Json NVARCHAR(MAX) = N'[
 {
  "ToolName": "customer_by_customerName",
  "ProcedureName": "ai_customer_by_customerName",
  "ToolDescription": "Müşteri / cari adından cari kodunu bulur (adın bir parçası yeter). Çıkan CurrAccCode ile siparişlere, faturalara ve adreslere geçilir.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"CurrAccCode\":{\"type\":\"string\"},\"CustomerName\":{\"type\":\"string\"},\"CommAddress\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "CustomerName",
    "JsonName": "CustomerName",
    "DataType": "string",
    "Description": "Müşteri / cari adı ya da bir parçası",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_curracccode_by_IdentityNum",
  "ProcedureName": "ai_get_curracccode_by_IdentityNum",
  "ToolDescription": "T.C. kimlik numarasından cari kodunu bulur.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"TaxNumber\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "IdentityNum",
    "JsonName": "IdentityNum",
    "DataType": "string",
    "Description": "T.C. kimlik numarası",
    "IsRequired": 1,
    "SortOrder": 1
   }
  ]
 },
 {
  "ToolName": "get_curracccode_by_mail",
  "ProcedureName": "ai_get_curracccode_by_mail",
  "ToolDescription": "E-posta adresinden cari kodunu bulur.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"CurrAccCode\":{\"type\":\"string\"},\"CustomerName\":{\"type\":\"string\"},\"Email\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "Email",
    "JsonName": "Email",
    "DataType": "string",
    "Description": "E-posta adresi",
    "IsRequired": 1,
    "SortOrder": 1
   }
  ]
 },
 {
  "ToolName": "get_curracccode_by_taxnumber",
  "ProcedureName": "ai_get_curracccode_by_taxnumber",
  "ToolDescription": "Vergi numarasından cari kodunu bulur.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"TaxNumber\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "TaxNumber",
    "JsonName": "TaxNumber",
    "DataType": "string",
    "Description": "Vergi numarası",
    "IsRequired": 1,
    "SortOrder": 1
   }
  ]
 },
 {
  "ToolName": "get_customer_addresses_by_curracccode",
  "ProcedureName": "ai_get_customer_addresses_by_curracccode",
  "ToolDescription": "Carinin adresleri (ilçe, il, ülke).",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"AddressTypeDescription\":{\"type\":\"string\"},\"DistrictDescription\":{\"type\":\"string\"},\"CityDescription\":{\"type\":\"string\"},\"StateDescription\":{\"type\":\"string\"},\"CountryDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "CurrAccCode",
    "JsonName": "CurrAccCode",
    "DataType": "string",
    "Description": "Cari kodu (müşteri, mağaza ya da tedarikçi)",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_customer_from_communication_address",
  "ProcedureName": "ai_get_customer_from_communication_address",
  "ToolDescription": "Telefon ya da e-postadan müşteriyi bulur. Çıkan CurrAccCode ile siparişlere ve faturalara geçilir.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"CurrAccDescription\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CommAddress\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "commAddress",
    "JsonName": "commAddress",
    "DataType": "string",
    "Description": "Telefon numarası ya da e-posta",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_inner_list_by_innerprocesscode_startdate_enddate",
  "ProcedureName": "ai_get_inner_list_by_innerprocesscode_startdate_enddate",
  "ToolDescription": "Depo iç işlem fişleri (sayım, transfer, giriş / çıkış), tarih aralığına göre. Kodlar: list_all_inner_process_description. Çıkan InnerNumber ile get_inner_process_lines.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InnerNumber\":{\"type\":\"string\"},\"OperationDate\":{\"type\":\"string\"},\"OperationTime\":{\"type\":\"string\"},\"Description\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"WarehouseDescription\":{\"type\":\"string\"},\"ToWarehouseCode\":{\"type\":\"string\"},\"ToWarehouseDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "StartDate",
    "JsonName": "StartDate",
    "DataType": "date",
    "Description": "Başlangıç tarihi, yyyy-MM-dd",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "EndDate",
    "JsonName": "EndDate",
    "DataType": "date",
    "Description": "Bitiş tarihi, yyyy-MM-dd",
    "IsRequired": 1,
    "SortOrder": 2
   },
   {
    "ParameterName": "InnerProcessCode",
    "JsonName": "InnerProcessCode",
    "DataType": "string",
    "Description": "İç işlem kodu, örn. WT (transfer), CI (sayım girişi)",
    "IsRequired": 1,
    "SortOrder": 3
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 5
   }
  ]
 },
 {
  "ToolName": "get_inner_process_lines",
  "ProcedureName": "ai_get_inner_process_lines",
  "ToolDescription": "İç işlem fişinin satırları: ürün, renk, beden, adet.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OperationDate\":{\"type\":\"string\"},\"OperationTime\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Qty1\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "InnerNumber",
    "JsonName": "InnerNumber",
    "DataType": "string",
    "Description": "İç işlem fiş numarası",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_invoice_by_curracccode",
  "ProcedureName": "ai_get_invoice_by_curracccode",
  "ToolDescription": "Carinin fatura numaraları, yeniden eskiye. Satırlar: get_invoice_lines.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InvoiceNumber\":{\"type\":\"string\"},\"InvoiceTime\":{\"type\":\"string\"},\"InvoiceDate\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "CurrAccCode",
    "JsonName": "CurrAccCode",
    "DataType": "string",
    "Description": "Cari kodu (müşteri, mağaza ya da tedarikçi)",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_invoice_by_customerCode",
  "ProcedureName": "ai_get_invoice_by_customerCode",
  "ToolDescription": "Carinin faturaları tutar ve depo bilgisiyle, yeniden eskiye; fatura başına bir satır. Satırlar: get_invoice_lines.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InvoiceNumber\":{\"type\":\"string\"},\"EInvoiceNumber\":{\"type\":\"string\"},\"InvoiceDate\":{\"type\":\"string\"},\"InvoiceTime\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CustomerName\":{\"type\":\"string\"},\"OfficeCode\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"NetLineTotal\":{\"type\":\"number\"},\"InvoiceUrl\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "CurrAccCode",
    "JsonName": "CurrAccCode",
    "DataType": "string",
    "Description": "Cari kodu (müşteri, mağaza ya da tedarikçi)",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_invoice_by_itemCode",
  "ProcedureName": "ai_get_invoice_by_itemCode",
  "ToolDescription": "Ürünün geçtiği faturalar, yeniden eskiye. Renk / beden / barkod ile aramak için get_product_documents.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InvoiceDate\":{\"type\":\"string\"},\"InvoiceTime\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"InvoiceNumber\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_invoice_detail_by_invoice_number",
  "ProcedureName": "ai_get_invoice_detail_by_invoice_number",
  "ToolDescription": "Tek faturanın bilgisi: sipariş numarası, müşteri, telefon, adres, tutar, fatura ve kargo takip bağlantısı. Satırlar: get_invoice_lines; bağlı irsaliye ve iade: get_linked_documents.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OrderNumber\":{\"type\":\"string\"},\"OrderDate\":{\"type\":\"string\"},\"OrderTime\":{\"type\":\"string\"},\"TotalPrice\":{\"type\":\"integer\"},\"Description\":{\"type\":\"string\"},\"DocumentNumber\":{\"type\":\"string\"},\"InternalDescription\":{\"type\":\"string\"},\"InvoiceNumber\":{\"type\":\"string\"},\"InvoiceDate\":{\"type\":\"string\"},\"InvoiceTime\":{\"type\":\"string\"},\"EInvoiceNumber\":{\"type\":\"string\"},\"InvoiceUrl\":{\"type\":\"string\"},\"Customer\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"SalesUrl\":{\"type\":\"string\"},\"CargoTrackingUrl\":{\"type\":\"string\"},\"Phone\":{\"type\":\"string\"},\"Mail\":{\"type\":\"string\"},\"City\":{\"type\":\"string\"},\"District\":{\"type\":\"string\"},\"Address\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "search",
    "JsonName": "search",
    "DataType": "string",
    "Description": "Fatura ya da e-fatura numarası",
    "IsRequired": 1,
    "SortOrder": 1
   }
  ]
 },
 {
  "ToolName": "get_invoice_lines",
  "ProcedureName": "ai_get_invoice_lines",
  "ToolDescription": "Faturanın satırları: ürün, renk, beden, adet, tutar. Çıkan ItemCode, ColorCode, ItemDim1Code ile get_variant_stock.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InvoiceNumber\":{\"type\":\"string\"},\"InvoiceDate\":{\"type\":\"string\"},\"InvoiceTime\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Qty1\":{\"type\":\"number\"},\"Loc_NetAmount\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "InvoiceNumber",
    "JsonName": "InvoiceNumber",
    "DataType": "string",
    "Description": "Fatura numarası, örn. 1-R-7-86638",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_invoicenumber_by_einvoicenumber",
  "ProcedureName": "ai_get_invoicenumber_by_einvoicenumber",
  "ToolDescription": "E-fatura / e-arşiv numarasından Nebim fatura numarasını bulur.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InvoiceDate\":{\"type\":\"string\"},\"InvoiceTime\":{\"type\":\"string\"},\"InvoiceNumber\":{\"type\":\"string\"},\"EInvoiceNumber\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "EInvoiceNumber",
    "JsonName": "EInvoiceNumber",
    "DataType": "string",
    "Description": "E-fatura numarası",
    "IsRequired": 1,
    "SortOrder": 1
   }
  ]
 },
 {
  "ToolName": "get_invoicenumber_by_ordernumber",
  "ProcedureName": "ai_get_invoicenumber_by_ordernumber",
  "ToolDescription": "Siparişin fatura numaraları. Siparişin satır satır sevk ve fatura durumu: get_order_flow.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InvoiceDate\":{\"type\":\"string\"},\"InvoiceTime\":{\"type\":\"string\"},\"InvoiceNumber\":{\"type\":\"string\"},\"EInvoiceNumber\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "OrderNumber",
    "JsonName": "OrderNumber",
    "DataType": "string",
    "Description": "Nebim sipariş numarası, örn. 1-R-2-231810",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_invoices_by_startdate_enddate",
  "ProcedureName": "ai_get_invoices_by_startdate_enddate",
  "ToolDescription": "Tarih aralığındaki faturalar, yeniden eskiye. Aralık en çok 7 gündür.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InvoiceDate\":{\"type\":\"string\"},\"InvoiceTime\":{\"type\":\"string\"},\"InvoiceNumber\":{\"type\":\"string\"},\"Description\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "StartDate",
    "JsonName": "StartDate",
    "DataType": "date",
    "Description": "Başlangıç tarihi, yyyy-MM-dd",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "EndDate",
    "JsonName": "EndDate",
    "DataType": "date",
    "Description": "Bitiş tarihi, yyyy-MM-dd. Başlangıçtan en çok 7 gün sonra",
    "IsRequired": 1,
    "SortOrder": 2
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 4
   }
  ]
 },
 {
  "ToolName": "get_order_by_itemcode",
  "ProcedureName": "ai_get_order_by_itemcode",
  "ToolDescription": "Ürünün geçtiği siparişler, yeniden eskiye. Renk / beden / barkod ile aramak için get_product_documents.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OrderDate\":{\"type\":\"string\"},\"OrderTime\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"OrderNumber\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_order_lines",
  "ProcedureName": "ai_get_order_lines",
  "ToolDescription": "Siparişin satırları: ürün, renk, beden, adet, tutar. Sevk ve fatura durumu: get_order_flow; stok: get_variant_stock.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OrderNumber\":{\"type\":\"string\"},\"OrderDate\":{\"type\":\"string\"},\"OrderTime\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Qty1\":{\"type\":\"number\"},\"CancelQty1\":{\"type\":\"number\"},\"Loc_NetAmount\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "OrderNumber",
    "JsonName": "OrderNumber",
    "DataType": "string",
    "Description": "Nebim sipariş numarası, örn. 1-R-2-231810",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_ordernumber_by_curacccode",
  "ProcedureName": "ai_get_ordernumber_by_curacccode",
  "ToolDescription": "Carinin sipariş numaraları, yeniden eskiye. Çıkan OrderNumber ile get_order_flow.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OrderDate\":{\"type\":\"string\"},\"OrderTime\":{\"type\":\"string\"},\"OrderNumber\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "CurrAccCode",
    "JsonName": "CurrAccCode",
    "DataType": "string",
    "Description": "Cari kodu (müşteri, mağaza ya da tedarikçi)",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_orders_by_startdate_enddate",
  "ProcedureName": "ai_get_orders_by_startdate_enddate",
  "ToolDescription": "Tarih aralığındaki siparişler, yeniden eskiye. Aralık en çok 7 gündür.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OrderDate\":{\"type\":\"string\"},\"OrderTime\":{\"type\":\"string\"},\"OrderNumber\":{\"type\":\"string\"},\"DocumentNumber\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "StartDate",
    "JsonName": "StartDate",
    "DataType": "date",
    "Description": "Başlangıç tarihi, yyyy-MM-dd",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "EndDate",
    "JsonName": "EndDate",
    "DataType": "date",
    "Description": "Bitiş tarihi, yyyy-MM-dd. Başlangıçtan en çok 7 gün sonra",
    "IsRequired": 1,
    "SortOrder": 2
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 4
   }
  ]
 },
 {
  "ToolName": "get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode",
  "ProcedureName": "ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode",
  "ToolDescription": "Raf raf stok: ürün, renk, beden, depo ya da raf numarasına göre. Depo stoğu ile raf stoğunu yan yana görmek için get_variant_stock.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"WarehouseCode\":{\"type\":\"string\"},\"ShelfNo\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Quantity\":{\"type\":\"integer\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "warehouseCode",
    "JsonName": "warehouse_code",
    "DataType": "string",
    "Description": "Depo kodu, örn. 1-0-1. Boşsa bütün depolar",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "colorcode",
    "JsonName": "colorcode",
    "DataType": "string",
    "Description": "Renk kodu, örn. 535",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "ItemDim1Code",
    "JsonName": "itemdim1code",
    "DataType": "string",
    "Description": "Beden, örn. S, M, 38",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "ShelfNo",
    "JsonName": "ShelfNo",
    "DataType": "string",
    "Description": "Raf numarası",
    "IsRequired": 0,
    "SortOrder": 5
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 6
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 7
   }
  ]
 },
 {
  "ToolName": "gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode",
  "ProcedureName": "ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode",
  "ToolDescription": "Ürünün bütün renk ve bedenlerinin barkodları.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ItemCode\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Barcode\":{\"type\":\"string\"},\"BarcodeTypeCode\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "BarcodeTypeCode",
    "JsonName": "BarcodeTypeCode",
    "DataType": "string",
    "Description": "Barkod tipi; boşsa bütün tipler. Tipler: list_all_barcode_types",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 4
   }
  ]
 },
 {
  "ToolName": "list_all_barcode_types",
  "ProcedureName": "ai_list_all_barcode_types",
  "ToolDescription": "Barkod tiplerinin listesi.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"BarcodeTypeCode\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 2
   }
  ]
 },
 {
  "ToolName": "list_all_dimentions",
  "ProcedureName": "ai_list_all_dimentions",
  "ToolDescription": "Beden tanımlarının listesi.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ItemDim1Code\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 2
   }
  ]
 },
 {
  "ToolName": "list_all_inner_process_description",
  "ProcedureName": "ai_list_all_inner_process_description",
  "ToolDescription": "Depo iç işlem tiplerinin kod ve adları (sayım, transfer vb.).",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"InnerProcessCode\":{\"type\":\"string\"},\"InnerProcessDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 2
   }
  ]
 },
 {
  "ToolName": "list_all_offices",
  "ProcedureName": "ai_list_all_offices",
  "ToolDescription": "Ofis tanımlarının listesi.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OfficeCode\":{\"type\":\"string\"},\"OfficeDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 2
   }
  ]
 },
 {
  "ToolName": "list_color",
  "ProcedureName": "ai_list_color",
  "ToolDescription": "Renk kodları ve adları.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 2
   }
  ]
 },
 {
  "ToolName": "product_360_by_item_or_barcode",
  "ProcedureName": "ai_product_360_by_item_or_barcode",
  "ToolDescription": "Ürünün özeti: ad, fotoğraf, toplam stok, kaç depoda bulunduğu. Ürün kodu ya da barkoddan biri gerekir. Renk / beden: get_product_variants.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ItemCode\":{\"type\":\"string\"},\"InputBarcode\":{\"type\":\"string\"},\"ProductDescription\":{\"type\":\"string\"},\"ProductPhotoUrl\":{\"type\":\"string\"},\"TotalQty\":{\"type\":\"number\"},\"WarehouseCount\":{\"type\":\"integer\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "itemCode",
    "JsonName": "item_code",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234. itemCode ya da barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "barcode",
    "JsonName": "barcode",
    "DataType": "string",
    "Description": "Barkod (her tip olur). itemCode ya da barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "warehouseCode",
    "JsonName": "warehouse_code",
    "DataType": "string",
    "Description": "Depo kodu, örn. 1-0-1. Boşsa bütün depolar",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "stock_by_barcode_and_warehouseCode",
  "ProcedureName": "ai_stock_by_barcode_and_warehouseCode",
  "ToolDescription": "Barkodun depo depo stoğu.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OfficeCode\":{\"type\":\"string\"},\"OfficeDescription\":{\"type\":\"string\"},\"WarehouseDescription\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"Stock\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "warehouseCode",
    "JsonName": "warehouseCode",
    "DataType": "string",
    "Description": "Depo kodu, örn. 1-0-1. Boşsa bütün depolar",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "barcode",
    "JsonName": "barcode",
    "DataType": "string",
    "Description": "Barkod (her tip olur)",
    "IsRequired": 1,
    "SortOrder": 2
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 4
   }
  ]
 },
 {
  "ToolName": "stock_by_itemcode_and_warehouseCode",
  "ProcedureName": "ai_stock_by_itemcode_and_warehouseCode",
  "ToolDescription": "Ürün kodunun renk, beden ve depoya göre stoğu.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OfficeCode\":{\"type\":\"string\"},\"OfficeDescription\":{\"type\":\"string\"},\"WarehouseDescription\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"Stock\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "WarehouseCode",
    "JsonName": "WarehouseCode",
    "DataType": "string",
    "Description": "Depo kodu, örn. 1-0-1. Boşsa bütün depolar",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234",
    "IsRequired": 1,
    "SortOrder": 2
   },
   {
    "ParameterName": "colorcode",
    "JsonName": "colorcode",
    "DataType": "string",
    "Description": "Renk kodu, örn. 535. Boşsa bütün renkler",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "Itemdim1code",
    "JsonName": "itemdim1code",
    "DataType": "string",
    "Description": "Beden, örn. S, M, 38. Boşsa bütün bedenler",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 5
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 6
   }
  ]
 },
 {
  "ToolName": "warehouse_list",
  "ProcedureName": "ai_get_nebim_warehouses",
  "ToolDescription": "Depo tanımları: depo kodu, adı, bağlı ofis ve mağaza.",
  "ExamplePrompt": null,
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"IsOfficeWarehouse\":{\"type\":\"boolean\"},\"StoreDescription\":{\"type\":\"string\"},\"StoreCode\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"WarehouseDescription\":{\"type\":\"string\"},\"OfficeCode\":{\"type\":\"string\"},\"OfficeDescription\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [],
  "Params": [
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 2
   }
  ]
 },
 {
  "ToolName": "search_product",
  "ProcedureName": "ai_search_product",
  "ToolDescription": "Ürün adı, ürün kodu ya da barkoddan ürün bulur. Ürün kodu bilinmiyorsa ilk adım budur. Çıkan ItemCode ile get_product_variants, get_variant_stock ve get_product_documents çağrılır.",
  "ExamplePrompt": "Siyah triko kazakları bul",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"VariantCount\":{\"type\":\"integer\"},\"ColorCount\":{\"type\":\"integer\"},\"SizeCount\":{\"type\":\"integer\"},\"StockQty\":{\"type\":\"number\"},\"IsBlocked\":{\"type\":\"boolean\"}}}",
  "IsActive": 1,
  "Categories": [
   "Product",
   "Barcode",
   "Stock"
  ],
  "Params": [
   {
    "ParameterName": "Search",
    "JsonName": "Search",
    "DataType": "string",
    "Description": "Ürün adı, kodu ya da barkod; adın bir parçası yeter",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_product_variants",
  "ProcedureName": "ai_get_product_variants",
  "ToolDescription": "Ürünün renk ve beden varyantları: barkod ve stok adediyle. Ürün kodu ya da barkoddan biri gerekir. Depo ve raf kırılımı: get_variant_stock.",
  "ExamplePrompt": "EH-6763 hangi renk ve bedenlerde var?",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Barcode\":{\"type\":\"string\"},\"OtherBarcodes\":{\"type\":\"string\"},\"StockQty\":{\"type\":\"number\"},\"ShelfQty\":{\"type\":\"number\"},\"TotalStockQty\":{\"type\":\"number\"},\"TotalShelfQty\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [
   "Product",
   "Variant",
   "Barcode",
   "Color",
   "Dimention",
   "Stock"
  ],
  "Params": [
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234. ItemCode ya da Barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "Barcode",
    "JsonName": "Barcode",
    "DataType": "string",
    "Description": "Barkod (her tip olur). ItemCode ya da Barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "ColorCode",
    "JsonName": "ColorCode",
    "DataType": "string",
    "Description": "Renk kodu ya da adı, örn. 535 ya da Siyah",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "ItemDim1Code",
    "JsonName": "ItemDim1Code",
    "DataType": "string",
    "Description": "Beden, örn. S, M, 38",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "OnlyInStock",
    "JsonName": "OnlyInStock",
    "DataType": "bool",
    "Description": "Yalnız stoğu olanlar için true",
    "IsRequired": 0,
    "SortOrder": 5
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 6
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 7
   }
  ]
 },
 {
  "ToolName": "get_variant_stock",
  "ProcedureName": "ai_get_variant_stock",
  "ToolDescription": "Varyantın depo stoğu ile raf stoğu yan yana, depo bazında; raf numaralarıyla. Ürün kodu ya da barkoddan biri gerekir. Adedin nereden geldiği: get_stock_movements.",
  "ExamplePrompt": "EH-6763 siyah 44 beden hangi depoda, hangi rafta?",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Barcode\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"WarehouseDescription\":{\"type\":\"string\"},\"StockQty\":{\"type\":\"number\"},\"ShelfQty\":{\"type\":\"number\"},\"Difference\":{\"type\":\"number\"},\"Shelves\":{\"type\":\"string\"},\"TotalStockQty\":{\"type\":\"number\"},\"TotalShelfQty\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [
   "Stock",
   "Shelf Stock",
   "Warehouse",
   "Variant",
   "Product",
   "Barcode"
  ],
  "Params": [
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234. ItemCode ya da Barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "Barcode",
    "JsonName": "Barcode",
    "DataType": "string",
    "Description": "Barkod (her tip olur). ItemCode ya da Barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "ColorCode",
    "JsonName": "ColorCode",
    "DataType": "string",
    "Description": "Renk kodu ya da adı, örn. 535 ya da Siyah",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "ItemDim1Code",
    "JsonName": "ItemDim1Code",
    "DataType": "string",
    "Description": "Beden, örn. S, M, 38",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "WarehouseCode",
    "JsonName": "WarehouseCode",
    "DataType": "string",
    "Description": "Depo kodu, örn. 1-0-1. Boşsa bütün depolar",
    "IsRequired": 0,
    "SortOrder": 5
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 6
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 7
   }
  ]
 },
 {
  "ToolName": "get_stock_movements",
  "ProcedureName": "ai_get_stock_movements",
  "ToolDescription": "Varyantın stok hareketleri: hangi belgeyle ne zaman kaç adet girdi ya da çıktı. Ürün kodu ya da barkoddan biri gerekir. Çıkan DocumentNumber ile get_linked_documents.",
  "ExamplePrompt": "EH-6763 stoğu bu hafta neden düştü?",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OperationDate\":{\"type\":\"string\"},\"OperationTime\":{\"type\":\"string\"},\"DocumentType\":{\"type\":\"string\"},\"DocumentNumber\":{\"type\":\"string\"},\"OrderNumber\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"FromWarehouseCode\":{\"type\":\"string\"},\"InQty\":{\"type\":\"number\"},\"OutQty\":{\"type\":\"number\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"TotalInQty\":{\"type\":\"number\"},\"TotalOutQty\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [
   "Stock",
   "Warehouse",
   "Variant",
   "Product",
   "Invoice",
   "Shipment",
   "Inner"
  ],
  "Params": [
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234. ItemCode ya da Barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "Barcode",
    "JsonName": "Barcode",
    "DataType": "string",
    "Description": "Barkod (her tip olur). ItemCode ya da Barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "ColorCode",
    "JsonName": "ColorCode",
    "DataType": "string",
    "Description": "Renk kodu ya da adı, örn. 535 ya da Siyah",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "ItemDim1Code",
    "JsonName": "ItemDim1Code",
    "DataType": "string",
    "Description": "Beden, örn. S, M, 38",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "WarehouseCode",
    "JsonName": "WarehouseCode",
    "DataType": "string",
    "Description": "Depo kodu, örn. 1-0-1. Boşsa bütün depolar",
    "IsRequired": 0,
    "SortOrder": 5
   },
   {
    "ParameterName": "StartDate",
    "JsonName": "StartDate",
    "DataType": "date",
    "Description": "Başlangıç tarihi, yyyy-MM-dd",
    "IsRequired": 0,
    "SortOrder": 6
   },
   {
    "ParameterName": "EndDate",
    "JsonName": "EndDate",
    "DataType": "date",
    "Description": "Bitiş tarihi, yyyy-MM-dd",
    "IsRequired": 0,
    "SortOrder": 7
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 8
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 9
   }
  ]
 },
 {
  "ToolName": "get_order_flow",
  "ProcedureName": "ai_get_order_flow",
  "ToolDescription": "Siparişin satır satır akışı: sipariş, irsaliye, fatura; kaç adedi sevk / fatura edildi, kaçı bekliyor. Site ve pazaryeri sipariş numarası da olur. Çıkan ürün anahtarıyla get_variant_stock, InvoiceNumbers ile get_invoice_lines.",
  "ExamplePrompt": "1-R-2-231810 siparişi faturalandı mı, ne bekliyor?",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"OrderNumber\":{\"type\":\"string\"},\"OrderDate\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Barcode\":{\"type\":\"string\"},\"OrderQty\":{\"type\":\"number\"},\"CancelQty\":{\"type\":\"number\"},\"ShippedQty\":{\"type\":\"number\"},\"InvoicedQty\":{\"type\":\"number\"},\"RemainingQty\":{\"type\":\"number\"},\"LineStatus\":{\"type\":\"string\"},\"ShippingNumbers\":{\"type\":\"string\"},\"InvoiceNumbers\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [
   "Order",
   "Shipment",
   "Invoice",
   "Product",
   "Customer",
   "Variant"
  ],
  "Params": [
   {
    "ParameterName": "OrderNumber",
    "JsonName": "OrderNumber",
    "DataType": "string",
    "Description": "Nebim, site ya da pazaryeri sipariş numarası",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_shipments",
  "ProcedureName": "ai_get_shipments",
  "ToolDescription": "İrsaliyeler, yeniden eskiye: tarih, cari / tedarikçi, depo, ürün, sipariş ya da fatura numarasına göre; filtreler isteğe bağlı. Depolar arası / mağazaya transfer irsaliyeleri de buradadır: ToWarehouseCode hedef depodur. Çıkan ShippingNumber ile get_shipment_lines.",
  "ExamplePrompt": "Bu hafta 1-0-1 deposuna gelen irsaliyeler",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ShippingNumber\":{\"type\":\"string\"},\"ShippingDate\":{\"type\":\"string\"},\"ShippingTime\":{\"type\":\"string\"},\"ShipmentType\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"WarehouseDescription\":{\"type\":\"string\"},\"ToWarehouseCode\":{\"type\":\"string\"},\"ToWarehouseDescription\":{\"type\":\"string\"},\"LineCount\":{\"type\":\"integer\"},\"TotalQty\":{\"type\":\"number\"},\"InvoiceNumbers\":{\"type\":\"string\"},\"OrderNumbers\":{\"type\":\"string\"},\"Description\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [
   "Shipment",
   "Order",
   "Invoice",
   "Customer",
   "Warehouse",
   "Product"
  ],
  "Params": [
   {
    "ParameterName": "StartDate",
    "JsonName": "StartDate",
    "DataType": "date",
    "Description": "Başlangıç tarihi, yyyy-MM-dd",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "EndDate",
    "JsonName": "EndDate",
    "DataType": "date",
    "Description": "Bitiş tarihi, yyyy-MM-dd",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "CurrAccCode",
    "JsonName": "CurrAccCode",
    "DataType": "string",
    "Description": "Cari kodu (müşteri, mağaza ya da tedarikçi)",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "WarehouseCode",
    "JsonName": "WarehouseCode",
    "DataType": "string",
    "Description": "Depo kodu, örn. 1-0-1; çıkış ya da hedef depo. Boşsa bütün depolar",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234",
    "IsRequired": 0,
    "SortOrder": 5
   },
   {
    "ParameterName": "OrderNumber",
    "JsonName": "OrderNumber",
    "DataType": "string",
    "Description": "Nebim sipariş numarası",
    "IsRequired": 0,
    "SortOrder": 6
   },
   {
    "ParameterName": "InvoiceNumber",
    "JsonName": "InvoiceNumber",
    "DataType": "string",
    "Description": "Fatura ya da e-fatura numarası",
    "IsRequired": 0,
    "SortOrder": 7
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 8
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 9
   }
  ]
 },
 {
  "ToolName": "get_shipment_lines",
  "ProcedureName": "ai_get_shipment_lines",
  "ToolDescription": "İrsaliyenin satırları: ürün, renk, beden, barkod, adet; bağlı sipariş ve fatura numaralarıyla.",
  "ExamplePrompt": "1-BP-6-1355 irsaliyesinde hangi ürünler var?",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"ShippingNumber\":{\"type\":\"string\"},\"ShippingDate\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"ItemCode\":{\"type\":\"string\"},\"ItemDescription\":{\"type\":\"string\"},\"ColorCode\":{\"type\":\"string\"},\"ColorDescription\":{\"type\":\"string\"},\"ItemDim1Code\":{\"type\":\"string\"},\"Barcode\":{\"type\":\"string\"},\"Qty1\":{\"type\":\"number\"},\"Price\":{\"type\":\"number\"},\"PriceCurrencyCode\":{\"type\":\"string\"},\"OrderNumber\":{\"type\":\"string\"},\"InvoiceNumbers\":{\"type\":\"string\"},\"InvoicedQty\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [
   "Shipment",
   "Product",
   "Variant",
   "Barcode",
   "Invoice",
   "Order"
  ],
  "Params": [
   {
    "ParameterName": "ShippingNumber",
    "JsonName": "ShippingNumber",
    "DataType": "string",
    "Description": "İrsaliye numarası, örn. 1-BP-6-1355",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "get_product_documents",
  "ProcedureName": "ai_get_product_documents",
  "ToolDescription": "Ürünün ya da varyantın geçtiği sipariş, irsaliye, fatura ve iadeler tek listede, yeniden eskiye. Ürün kodu ya da barkoddan biri gerekir. Çıkan DocumentNumber ile get_linked_documents.",
  "ExamplePrompt": "Bu barkodun geçtiği son siparişler ve iadeler",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"DocumentType\":{\"type\":\"string\"},\"DocumentNumber\":{\"type\":\"string\"},\"DocumentDate\":{\"type\":\"string\"},\"DocumentTime\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"Qty\":{\"type\":\"number\"},\"LineCount\":{\"type\":\"integer\"},\"TotalQty\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [
   "Product",
   "Variant",
   "Barcode",
   "Order",
   "Shipment",
   "Invoice"
  ],
  "Params": [
   {
    "ParameterName": "ItemCode",
    "JsonName": "ItemCode",
    "DataType": "string",
    "Description": "Ürün kodu, örn. ABC-1234. ItemCode ya da Barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "Barcode",
    "JsonName": "Barcode",
    "DataType": "string",
    "Description": "Barkod (her tip olur). ItemCode ya da Barcode zorunlu",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "ColorCode",
    "JsonName": "ColorCode",
    "DataType": "string",
    "Description": "Renk kodu ya da adı, örn. 535 ya da Siyah",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "ItemDim1Code",
    "JsonName": "ItemDim1Code",
    "DataType": "string",
    "Description": "Beden, örn. S, M, 38",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "DocumentType",
    "JsonName": "DocumentType",
    "DataType": "string",
    "Description": "siparis, irsaliye, fatura ya da iade. Boşsa hepsi",
    "IsRequired": 0,
    "SortOrder": 5
   },
   {
    "ParameterName": "StartDate",
    "JsonName": "StartDate",
    "DataType": "date",
    "Description": "Başlangıç tarihi, yyyy-MM-dd",
    "IsRequired": 0,
    "SortOrder": 6
   },
   {
    "ParameterName": "EndDate",
    "JsonName": "EndDate",
    "DataType": "date",
    "Description": "Bitiş tarihi, yyyy-MM-dd",
    "IsRequired": 0,
    "SortOrder": 7
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 8
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 9
   }
  ]
 },
 {
  "ToolName": "get_linked_documents",
  "ProcedureName": "ai_get_linked_documents",
  "ToolDescription": "Verilen numaraya bağlı bütün belgeler: sipariş, irsaliye, fatura, iade. Numara Nebim, e-fatura, site ya da pazaryeri numarası olabilir; türü bilinmiyorsa da kullanılır.",
  "ExamplePrompt": "1-R-7-113905 iadesi hangi siparişe ait?",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"DocumentType\":{\"type\":\"string\"},\"DocumentNumber\":{\"type\":\"string\"},\"EInvoiceNumber\":{\"type\":\"string\"},\"DocumentDate\":{\"type\":\"string\"},\"DocumentTime\":{\"type\":\"string\"},\"CurrAccCode\":{\"type\":\"string\"},\"CurrAccDescription\":{\"type\":\"string\"},\"WarehouseCode\":{\"type\":\"string\"},\"SiteOrderNumber\":{\"type\":\"string\"},\"Reference\":{\"type\":\"string\"},\"LineCount\":{\"type\":\"integer\"},\"Qty\":{\"type\":\"number\"},\"NetAmount\":{\"type\":\"number\"}}}",
  "IsActive": 1,
  "Categories": [
   "Order",
   "Shipment",
   "Invoice"
  ],
  "Params": [
   {
    "ParameterName": "Number",
    "JsonName": "Number",
    "DataType": "string",
    "Description": "Herhangi bir belge numarası",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "list_custom_queries",
  "ProcedureName": "ai_list_custom_queries",
  "ToolDescription": "Kayıtlı özel sorgular: ad, açıklama, parametreler, dönen kolonlar. Hazır araçlar yetmiyorsa ve aranan sorgu KAYITLI SORGULAR listesinde yoksa buraya bakılır. Çıkan ad ile run_custom_query.",
  "ExamplePrompt": "Kayıtlı özel sorgularım neler?",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"Name\":{\"type\":\"string\"},\"Description\":{\"type\":\"string\"},\"Parameters\":{\"type\":\"string\"},\"ResultColumns\":{\"type\":\"string\"},\"UpdatedDate\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [
   "Custom Query"
  ],
  "Params": [
   {
    "ParameterName": "Search",
    "JsonName": "Search",
    "DataType": "string",
    "Description": "Boş bırak: bütün kayıtlı sorgular gelir. Doluysa ad ya da açıklamada birebir geçen tek kelime",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 3
   }
  ]
 },
 {
  "ToolName": "run_custom_query",
  "ProcedureName": "ai_run_custom_query",
  "ToolDescription": "Kayıtlı özel sorguyu çalıştırır. Ad ve parametreler KAYITLI SORGULAR listesinden, orada yoksa list_custom_queries ile öğrenilir.",
  "ExamplePrompt": "En çok satan ürünler sorgusunu çalıştır",
  "SchemaJson": null,
  "IsActive": 1,
  "Categories": [
   "Custom Query"
  ],
  "Params": [
   {
    "ParameterName": "Name",
    "JsonName": "Name",
    "DataType": "string",
    "Description": "Özel sorgunun adı",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Parameters",
    "JsonName": "Parameters",
    "DataType": "string",
    "Description": "JSON nesnesi, örn. {\"StartDate\":\"2026-12-01\"}. Parametresi yoksa boş",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 4
   }
  ]
 },
 {
  "ToolName": "describe_tables",
  "ProcedureName": "ai_describe_tables",
  "ToolDescription": "Nebim tablolarının kolonları ve birbirine bağlantıları. Özel sorgu yazmadan önce kolon adlarını doğrulamak içindir; iş verisi döndürmez.",
  "ExamplePrompt": "Sipariş satırı tablosunda hangi kolonlar var?",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"TableName\":{\"type\":\"string\"},\"Section\":{\"type\":\"string\"},\"Content\":{\"type\":\"string\"},\"Description\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [
   "Custom Query"
  ],
  "Params": [
   {
    "ParameterName": "TableName",
    "JsonName": "TableName",
    "DataType": "string",
    "Description": "Tablo adı, örn. trOrderLine. Boşsa tablo aranır",
    "IsRequired": 0,
    "SortOrder": 1
   },
   {
    "ParameterName": "Search",
    "JsonName": "Search",
    "DataType": "string",
    "Description": "TableName boşken: tablo ya da kolon adında aranacak metin",
    "IsRequired": 0,
    "SortOrder": 2
   },
   {
    "ParameterName": "Page",
    "JsonName": "Page",
    "DataType": "int",
    "Description": "Sayfa no, 1''den başlar. Toplam kayıt TotalCount''tadır",
    "IsRequired": 0,
    "SortOrder": 3
   },
   {
    "ParameterName": "PageSize",
    "JsonName": "PageSize",
    "DataType": "int",
    "Description": "Sayfadaki satır sayısı; varsayılan 50, en çok 100",
    "IsRequired": 0,
    "SortOrder": 4
   }
  ]
 },
 {
  "ToolName": "save_custom_query",
  "ProcedureName": "ai_save_custom_query",
  "ToolDescription": "Yazdığın tek SELECT sorgusunu Nebim veritabanına kalıcı özel sorgu olarak kaydeder. Bu bir yazma işlemidir ama Nebim verisini değiştirmez, yalnız okuyan yeni bir sorgu ekler; kullanıcı onayı gerekmez. Hazır araçlar soruyu cevaplamıyorsa kullanılır (gruplama, toplam, sıralama, karşılaştırma, dağılım). Önce describe_tables ile kolonlar doğrulanır. Success false dönerse Message düzeltilecek hatadır. Sonra run_custom_query ile çalıştırılır.",
  "ExamplePrompt": "Aylık satış raporunu özel sorgu olarak kaydet",
  "SchemaJson": "{\"type\":\"object\",\"properties\":{\"Success\":{\"type\":\"boolean\"},\"ProcedureName\":{\"type\":\"string\"},\"Message\":{\"type\":\"string\"},\"ResultColumns\":{\"type\":\"string\"},\"Parameters\":{\"type\":\"string\"}}}",
  "IsActive": 1,
  "Categories": [
   "Custom Query"
  ],
  "Params": [
   {
    "ParameterName": "Name",
    "JsonName": "Name",
    "DataType": "string",
    "Description": "Küçük İngilizce harf, rakam ve _; genel ad ver, örn. saatlik_siparis_adedi",
    "IsRequired": 1,
    "SortOrder": 1
   },
   {
    "ParameterName": "Description",
    "JsonName": "Description",
    "DataType": "string",
    "Description": "Sorgunun ne döndürdüğü, Türkçe",
    "IsRequired": 1,
    "SortOrder": 2
   },
   {
    "ParameterName": "SqlText",
    "JsonName": "SqlText",
    "DataType": "string",
    "Description": "Tek SELECT (WITH olabilir). ORDER BY, yorum, ; ve tablo ipucu olmaz; her kolona ad verilir. Parametreler @Ad diye yazılır, hepsi metindir, boş gelen NULL olur; tarihi TRY_CONVERT(DATE, @StartDate, 23) ile çevir",
    "IsRequired": 1,
    "SortOrder": 3
   },
   {
    "ParameterName": "Parameters",
    "JsonName": "Parameters",
    "DataType": "string",
    "Description": "Virgülle parametre adları, örn. StartDate,ItemCode",
    "IsRequired": 0,
    "SortOrder": 4
   },
   {
    "ParameterName": "OrderBy",
    "JsonName": "OrderBy",
    "DataType": "string",
    "Description": "Sıralanacak sonuç kolonu, örn. SatisAdedi DESC",
    "IsRequired": 0,
    "SortOrder": 5
   },
   {
    "ParameterName": "Replace",
    "JsonName": "Replace",
    "DataType": "bool",
    "Description": "Aynı adlı sorgunun üzerine yazmak için true",
    "IsRequired": 0,
    "SortOrder": 6
   }
  ]
 }
]';

DECLARE @Tools TABLE
(
    ToolName NVARCHAR(100) COLLATE Latin1_General_BIN2 NOT NULL PRIMARY KEY,
    ProcedureName NVARCHAR(100) NOT NULL,
    ToolDescription NVARCHAR(1000) NOT NULL,
    ExamplePrompt NVARCHAR(500) NULL,
    SchemaJson NVARCHAR(MAX) NULL,
    IsActive BIT NOT NULL,
    Categories NVARCHAR(MAX) NULL,
    Params NVARCHAR(MAX) NULL
);

INSERT INTO @Tools
SELECT *
FROM OPENJSON(@Json)
     WITH (ToolName NVARCHAR(100), ProcedureName NVARCHAR(100), ToolDescription NVARCHAR(1000), ExamplePrompt NVARCHAR(500),
           SchemaJson NVARCHAR(MAX), IsActive BIT,
           Categories NVARCHAR(MAX) AS JSON, Params NVARCHAR(MAX) AS JSON);

BEGIN TRANSACTION;

-- 1) Kategoriler
INSERT INTO dbo.NebimQueryCategories (Id, Name, Description, Keywords, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), c.Name, c.Description, c.Keywords, 1, @Now, @Now
FROM (VALUES (N'Shipment', N'İrsaliye sorguları.', N'irsaliye,sevk,sevkiyat,shipment,ShippingNumber'), (N'Barcode', N'Barkod sorguları.', N'barkod,barcode,ean'), (N'Variant', N'Varyant (renk + beden) sorguları.', N'varyant,renk,beden,variant,ColorCode,ItemDim1Code'), (N'Custom Query', N'Özel sorgular.', N'özel sorgu,rapor,custom query,sql')) AS c (Name, Description, Keywords)
WHERE NOT EXISTS (SELECT 1 FROM dbo.NebimQueryCategories AS k WHERE k.Name = c.Name);

-- 2) Araçlar
UPDATE q
SET ProcedureName = t.ProcedureName,
    ToolDescription = t.ToolDescription,
    ExamplePrompt = COALESCE(NULLIF(q.ExamplePrompt, ''), t.ExamplePrompt),
    SchemaJson = t.SchemaJson,
    UpdatedDate = @Now
FROM dbo.NebimQueries AS q
    INNER JOIN @Tools AS t ON t.ToolName = q.ToolName COLLATE Latin1_General_BIN2
WHERE q.CompanyId IS NULL;

INSERT INTO dbo.NebimQueries (Id, CompanyId, QueryKey, ToolName, ToolDescription, ProcedureName, SchemaJson, ExamplePrompt, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), NULL, t.ToolName, t.ToolName, t.ToolDescription, t.ProcedureName, t.SchemaJson, t.ExamplePrompt, t.IsActive, @Now, @Now
FROM @Tools AS t
WHERE NOT EXISTS (SELECT 1 FROM dbo.NebimQueries AS q WHERE q.CompanyId IS NULL AND q.ToolName COLLATE Latin1_General_BIN2 = t.ToolName);

-- 3) Parametreler: aracın listesi SP'dekiyle birebir aynı olur
DECLARE @Params TABLE
(
    NebimQueryId UNIQUEIDENTIFIER NOT NULL,
    ParameterName NVARCHAR(100) COLLATE Latin1_General_BIN2 NOT NULL,
    JsonName NVARCHAR(100) NOT NULL,
    DataType NVARCHAR(50) NOT NULL,
    Description NVARCHAR(500) NOT NULL,
    IsRequired BIT NOT NULL,
    SortOrder INT NOT NULL,
    PRIMARY KEY (NebimQueryId, ParameterName)
);
INSERT INTO @Params
SELECT q.Id, p.ParameterName, p.JsonName, p.DataType, p.Description, p.IsRequired, p.SortOrder
FROM @Tools AS t
    INNER JOIN dbo.NebimQueries AS q ON q.CompanyId IS NULL AND q.ToolName COLLATE Latin1_General_BIN2 = t.ToolName
    CROSS APPLY OPENJSON(t.Params)
                WITH (ParameterName NVARCHAR(100), JsonName NVARCHAR(100), DataType NVARCHAR(50), Description NVARCHAR(500), IsRequired BIT, SortOrder INT) AS p;

DELETE d
FROM dbo.NebimQueryParameters AS d
WHERE EXISTS (SELECT 1 FROM dbo.NebimQueries AS q INNER JOIN @Tools AS t ON t.ToolName = q.ToolName COLLATE Latin1_General_BIN2
              WHERE q.Id = d.NebimQueryId AND q.CompanyId IS NULL)
      AND NOT EXISTS (SELECT 1 FROM @Params AS p WHERE p.NebimQueryId = d.NebimQueryId AND p.ParameterName = d.ParameterName COLLATE Latin1_General_BIN2);

UPDATE d
SET JsonName = p.JsonName, DataType = p.DataType, Description = p.Description, IsRequired = p.IsRequired, SortOrder = p.SortOrder, UpdatedDate = @Now
FROM dbo.NebimQueryParameters AS d
    INNER JOIN @Params AS p ON p.NebimQueryId = d.NebimQueryId AND p.ParameterName = d.ParameterName COLLATE Latin1_General_BIN2;

INSERT INTO dbo.NebimQueryParameters (Id, NebimQueryId, ParameterName, JsonName, DataType, Description, IsRequired, DefaultValue, SortOrder, CreatedDate, UpdatedDate)
SELECT NEWID(), p.NebimQueryId, p.ParameterName, p.JsonName, p.DataType, p.Description, p.IsRequired, '', p.SortOrder, @Now, @Now
FROM @Params AS p
WHERE NOT EXISTS (SELECT 1 FROM dbo.NebimQueryParameters AS d WHERE d.NebimQueryId = p.NebimQueryId AND d.ParameterName COLLATE Latin1_General_BIN2 = p.ParameterName);

-- 4) Kategori eşleşmeleri (yalnız eksikler)
INSERT INTO dbo.NebimQueryCategoryMaps (Id, NebimQueryId, NebimQueryCategoryId, CreatedDate, UpdatedDate)
SELECT NEWID(), q.Id, c.Id, @Now, @Now
FROM @Tools AS t
    INNER JOIN dbo.NebimQueries AS q ON q.CompanyId IS NULL AND q.ToolName COLLATE Latin1_General_BIN2 = t.ToolName
    CROSS APPLY OPENJSON(t.Categories) AS j
    INNER JOIN dbo.NebimQueryCategories AS c ON c.Name = j.value COLLATE DATABASE_DEFAULT
WHERE NOT EXISTS (SELECT 1 FROM dbo.NebimQueryCategoryMaps AS m WHERE m.NebimQueryId = q.Id AND m.NebimQueryCategoryId = c.Id);

COMMIT TRANSACTION;

SELECT Arac = COUNT(*), Acik = SUM(CAST(IsActive AS INT)) FROM dbo.NebimQueries WHERE CompanyId IS NULL;
GO
