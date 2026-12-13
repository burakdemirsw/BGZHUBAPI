-- Bütün fonksiyon ve SP'leri sırayla basar (sqlcmd; bu klasörden çalıştırılır):
--   sqlcmd -S <sunucu> -d <veritabanı> -U <kullanıcı> -N -C -f 65001 -I -b -i kurulum.sql
-- Hepsi CREATE OR ALTER'dır, tekrar çalıştırılabilir. Önce ortak fonksiyonlar basılır; SP'ler onları kullanır.
:on error exit
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

:r procedures\00-ortak\ai_fn_paging.sql
:r procedures\00-ortak\ai_fn_date_range.sql
:r procedures\00-ortak\ai_fn_main_barcode.sql
:r procedures\00-ortak\ai_fn_variants.sql
:r procedures\00-ortak\ai_fn_blocked_objects.sql
:r procedures\00-ortak\ai_get_linked_documents.sql
:r procedures\00-ortak\ai_get_product_documents.sql
:r procedures\urun\ai_get_product_variants.sql
:r procedures\urun\ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode.sql
:r procedures\urun\ai_product_360_by_item_or_barcode.sql
:r procedures\urun\ai_search_product.sql
:r procedures\stok\ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode.sql
:r procedures\stok\ai_get_stock_movements.sql
:r procedures\stok\ai_get_variant_stock.sql
:r procedures\stok\ai_stock_by_barcode_and_warehouseCode.sql
:r procedures\stok\ai_stock_by_itemcode_and_warehouseCode.sql
:r procedures\siparis\ai_get_order_by_itemcode.sql
:r procedures\siparis\ai_get_order_flow.sql
:r procedures\siparis\ai_get_order_lines.sql
:r procedures\siparis\ai_get_ordernumber_by_curacccode.sql
:r procedures\siparis\ai_get_orders_by_startdate_enddate.sql
:r procedures\irsaliye\ai_get_shipment_lines.sql
:r procedures\irsaliye\ai_get_shipments.sql
:r procedures\fatura\ai_get_invoice_by_curracccode.sql
:r procedures\fatura\ai_get_invoice_by_customerCode.sql
:r procedures\fatura\ai_get_invoice_by_itemCode.sql
:r procedures\fatura\ai_get_invoice_detail_by_invoice_number.sql
:r procedures\fatura\ai_get_invoice_lines.sql
:r procedures\fatura\ai_get_invoicenumber_by_einvoicenumber.sql
:r procedures\fatura\ai_get_invoicenumber_by_ordernumber.sql
:r procedures\fatura\ai_get_invoices_by_startdate_enddate.sql
:r procedures\musteri\ai_customer_by_customerName.sql
:r procedures\musteri\ai_get_curracccode_by_IdentityNum.sql
:r procedures\musteri\ai_get_curracccode_by_mail.sql
:r procedures\musteri\ai_get_curracccode_by_taxnumber.sql
:r procedures\musteri\ai_get_customer_addresses_by_curracccode.sql
:r procedures\musteri\ai_get_customer_from_communication_address.sql
:r procedures\ic-islem\ai_get_inner_list_by_innerprocesscode_startdate_enddate.sql
:r procedures\ic-islem\ai_get_inner_process_lines.sql
:r procedures\tanim\ai_get_nebim_warehouses.sql
:r procedures\tanim\ai_list_all_barcode_types.sql
:r procedures\tanim\ai_list_all_dimentions.sql
:r procedures\tanim\ai_list_all_inner_process_description.sql
:r procedures\tanim\ai_list_all_offices.sql
:r procedures\tanim\ai_list_color.sql
:r procedures\ozel-sorgu\ai_describe_tables.sql
:r procedures\ozel-sorgu\ai_list_custom_queries.sql
:r procedures\ozel-sorgu\ai_run_custom_query.sql
:r procedures\ozel-sorgu\ai_run_query.sql
:r procedures\ozel-sorgu\ai_save_custom_query.sql
