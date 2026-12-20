# Nebim SP'leri (AI Sohbet araçları)

AI Sohbet bu SP'leri Nebim Integrator (RunProc) ya da Integrator'ı olmayan müşteride doğrudan SQL Server bağlantısı üzerinden
çağırır; yol firmanın Nebim eklentisindeki "SQL bağlantısını kullan" ayarıdır (varsayılan kapalı). Aracın adı, açıklaması ve
parametre açıklamaları SP dosyasının başlığındadır ([Araç başlığı](#araç-başlığı)); veritabanında ayrıca tanımlanmaz.

- `procedures/`: 45 SP + 5 ortak fonksiyon, konuya göre klasörlü.
- `kurucu/ai_install_object.sql`: Integrator kullanan müşterinin Nebim'inde bir kez elle çalıştırılır; gerisini API kurar (aşağıda).
- `kurucu/sql_kullanicisi.sql`: SQL bağlantısı kullanan müşteride BGZHUB'ın SQL kullanıcısını gereken en az yetkiyle açar; müşteriye
  elden verilir, API okumaz.
- `kurulum.sql`: hepsini elle, doğru sırayla basar (yalnız geliştirme; müşteride API kurar).
- `kayit/`: özel sorgunun Bilgi Bankası kayıtları ve "Neler yapabilirim?" başlıkları. Nebim Bilgi Bankası kayıtları bütün
  firmalar için ortaktır (`CompanyId` boş): yeni Nebim müşterisine kayıt kopyalanmaz. Firmanın kendi tanımladığı kodlar (ürün özelliği türleri, kargo ücreti kodu) ortak kayda değil firmanın Bilgi Bankası'na yazılır.
- [SEMA.md](SEMA.md): tablolar, anahtarlar, bağlantılar.

## Müşteriye kurulum

`procedures/` altındaki her dosya API'ye gömülüdür (eski yolun üç SP'si hariç); API eksik ve değişmiş olanları müşterinin
Nebim'ine kendisi basar (`Extension.Persistance/…/Erp/Nebim/Setup`). Nebim `RunProc` ile `sp_executesql`
çağrılmasına izin vermez; bu yüzden Integrator yolunda ilk adım elledir:

1. Müşteri AI Sohbet → Kurulum / Eklentiler'de Nebim hazırlığından kurulum dosyasını indirir, Nebim sorumlusu bir kez çalıştırır.
2. Bağlantı testi geçince, API'nin yeni sürümü açılınca, sohbette "SP bulunamadı" hatası gelince ve ekrandaki düğmeyle kurulum
   çalışır. Geliştirme ortamında yalnız ekrandaki düğme çalışır: yerel API canlı müşterilere bağlıdır.
3. Nesnenin sürümü Nebim'de `BgzHubHash` özelliğindedir; aynıysa dokunulmaz. Elle basılan nesnede özellik yoktur, ilk kurulumda
   üzerine yazılır. Son sonuç BgzHub'da `dbo.NebimProcedureSetups`'tadır.

SQL bağlantısı kullanan müşteride 1. adım yoktur, kurucuyu da API oluşturur. Onun yerine Nebim sorumlusu:

- `kurucu/sql_kullanicisi.sql` ile kullanıcıyı açar (okuma, prosedür / fonksiyon oluşturma, `ai_` prosedürlerini çalıştırma; tabloya
  yazma yetkisi yoktur),
- SQL Server portunu yalnız BGZHUB sunucusunun IP adresine açar.

SQL yolunda Nebim'e kayıt yazılmaz (sipariş, fatura); yazma yalnız Integrator iledir.

Yeni SP yazmak için dosyayı klasöre koymak yeterlidir. Kurallar:

- Dosya adı nesne adıyla aynıdır; dosyada tek nesne ve sonda tek `GO` olur; nesne `CREATE OR ALTER … [dbo].[ad]` ile başlar.
  Yardımcılar fonksiyon olarak yazılır (önce fonksiyonlar kurulur; fonksiyon fonksiyonu kullanamaz).
- Nebim'in kendi tablosu olmayan tablo (`ZTMSG_…`, `AllProductStock`) her müşteride yoktur. Nesne onsuz çalışamıyorsa başlığa
  `--#requires Tablo` yazılır. Onsuz da çalışabiliyorsa satırlar koşula alınır; dosya elle çalışsın diye tablosuz hâli yorumdur:

  ```sql
  --#if AllProductStock
             r.ShelfQty,
  --#else
  --@            ShelfQty = CAST(NULL AS FLOAT),
  --#end
  ```
- Koşullar iç içe olmaz, bir dosya tek tabloya göre değişir. En eski sunucu SQL Server 2017'dir.

## Araç başlığı

AI'a sunulan SP'nin `CREATE OR ALTER` satırından önce aracın tanımı durur; API onu dosyadan okur (`NebimToolHeader`,
`NebimToolCatalog`). Başlığı olmayan SP kurulur ama AI'a verilmez.

```sql
--#tool get_order_lines
--#description Siparişin satırları: ürün, renk, beden, adet, tutar. Stok: get_variant_stock.
--#param OrderNumber: Nebim sipariş numarası
--#param StartDate date: Başlangıç tarihi, yyyy-MM-dd
--#returns OrderNumber, ItemCode, Qty:number, IsClosed:boolean
CREATE OR ALTER PROCEDURE [dbo].[ai_get_order_lines]
```

- `--#tool`: modele verilen ad. `--#description`: ne işe yaradığı ve çıkan değerle hangi araca geçileceği; model aracı buna göre seçer.
- `--#param Ad tip: açıklama`: SP'nin her parametresi için bir satır. Tip yalnız metin değilse yazılır: `int`, `decimal`, `bool`,
  `date`. `Page` ve `PageSize` yazılmaz (hepsinde aynı, kodda). Zorunluluk imzadan gelir: varsayılan değeri olmayan parametre
  zorunludur.
- `--#returns`: dönen kolonlar; tip yalnız metin değilse yazılır (`Qty:number`).
- Başlık imzayla tutmazsa (eksik ya da yanlış yazılmış parametre) API açılışta hata verir.
- Başlık Nebim'e gitmez: yalnız başlığı değişen SP müşteride yeniden kurulmaz.
- Araç, API açılınca Araç İzinleri'ne kendiliğinden eklenir ve oradan kapatılır. Ekrandaki adı (`DisplayName`) scriptle yazılır; örnek:
  `Migrations/Extension/2026-12-20/RemoveNebimQueries_ApiSonrasi.sql`.

## Bağlantı haritası

| Elde ne var | Çağrılan | Oradan gidilen |
|---|---|---|
| Ürün adı | `ai_search_product` | ItemCode |
| ItemCode ya da barkod | `ai_get_product_variants` | renk, beden, barkod, toplam stok |
| Varyant | `ai_get_variant_stock` | depo depo stok, raf numaraları |
| Varyant | `ai_get_stock_movements` | stoğu değiştiren belge |
| Varyant | `ai_get_product_documents` | sipariş, irsaliye, fatura, iade numaraları |
| Sipariş no (Nebim, site, pazaryeri) | `ai_get_order_flow` | varyantlar, irsaliye ve fatura numaraları |
| İrsaliye no | `ai_get_shipment_lines` | varyantlar, fatura numaraları |
| Fatura no | `ai_get_invoice_lines` | varyantlar |
| Herhangi bir belge no | `ai_get_linked_documents` | bağlı bütün belgeler |
| Hazır SP yetmiyorsa | `ai_run_query` | AI'ın yazdığı tek SELECT'in sonucu |

## Kurallar

- Listeleyen her SP'nin son iki parametresi `@Page` ve `@PageSize`'dır (varsayılan 50, en çok 100). Sonuçta `TotalCount` ve
  `TotalPages` kolonları vardır; API bunları satırlardan ayırıp toplam kayıt sayısı olarak kullanır.
- Integrator bütün değerleri metin, boş parametreyi `''` gönderir; SP `''` değerini "filtre yok" sayar.
- Integrator parametreyi adıyla harfi harfine arar (`ItemDim1Code` ile `itemdim1code` farklıdır); API adı imzadan alır.
- Anahtar kolon adları bütün SP'lerde aynıdır: `ItemCode`, `ColorCode`, `ItemDim1Code`, `Barcode`, `WarehouseCode`,
  `OrderNumber`, `ShippingNumber`, `InvoiceNumber`, `CurrAccCode`. AI bir sonucu sonraki aracın girdisine böyle bağlar.
- Barkod tipi koda yazılmaz, `ZTMSG_ShelfTrackingInfos.BarcodeTypeCode`'dan okunur.
- AI sonuçtan ilk 10 satırı ve 20 kolonu görür (özel sorgu araçlarında 100 satır); SP'ler en çok 20 kolon döner.

## Özel sorgu

Hazır aracı olmayan soruda AI tek bir SELECT yazar, tabloları `ai_describe_tables` ile doğrular ve `ai_run_query` ile
çalıştırır. Sorgu metin olarak gelir; SP onu geçici bir fonksiyona (`ai_tmp_<32 karakter>`) koyup denetler, çalıştırır ve
hemen siler. **Nebim veritabanında iz kalmaz.** Veri değiştiren komutlar, başka veritabanı, sistem nesneleri ve parola / anahtar
taşıyan tablolar reddedilir. Sıralama `@OrderBy` ile virgülle birden çok kolona yapılır (`IptalTarihi DESC, SiparisNo`); boşsa
ilk kolon.

Sorgu yalnız kullanıcı sohbette "bunu kaydet" deyince saklanır; metni BgzHub'da `dbo.NebimCustomQueries`'tedir, Nebim'e yazılmaz.
Aynı bilgileri gösteren kayıt varsa AI önce sorar: onu mu güncellesin, yeni mi kaydetsin. Kayıtlı sorgular sonraki sorularda
AI'a hazır liste olarak verilir ve AI Sohbet → Nebim → **Özel Sorgular** ekranındadır (`/ai-chat/custom-queries`); oradan kapatılır ya da
silinir (özel raporun kullandığı sorgu silinmez). Kaydedilmeyen sorgu başka sohbette yeniden yazılır.

Adımlar ve sipariş / satış / iade tanımları Bilgi Bankası'ndadır (AI Sohbet, Nebim); ilk kayıtları:
[kayit/OzelSorgu_kayit.sql](kayit/OzelSorgu_kayit.sql). Tablo ve kolon bilgisi yalnız `ai_describe_tables`'tadır, Bilgi
Bankası'na yazılmaz. `run_query` ve `run_custom_query` araçlarının tanımı API'dedir; ikisi de Araç İzinleri'nden kapatılır.

**Eski yol:** API 1.0.0.35 ve öncesi her sorguyu `ai_save_custom_query` ile Nebim'e kalıcı nesne (`ai_custom_<ad>`,
`ai_custom_fn_<ad>`) olarak basar. Yeni API bu SP'leri ve `ai_list_custom_queries`, `ai_run_custom_query`'yi çağırmaz; yeni sürüm
yayınlanana kadar silinmezler.

## SP listesi

| SP | Klasör | Durum | Ne yapar |
|---|---|---|---|
| [ai_get_linked_documents](procedures/00-ortak/ai_get_linked_documents.sql) | 00-ortak | yeni | Belge zinciri: verilen numaranın bağlı olduğu bütün siparişler, irsaliyeler, faturalar ve iadeler. Sayfalı. |
| [ai_get_product_documents](procedures/00-ortak/ai_get_product_documents.sql) | 00-ortak | yeni | Ürünün / varyantın geçtiği belgeler tek listede: sipariş, irsaliye, fatura, iade. Yeniden eskiye. Sayfalı. |
| [ai_get_product_variants](procedures/urun/ai_get_product_variants.sql) | urun | yeni | Ürünün varyantları: renk + beden, ana barkod, diğer barkodlar, depo stoğu (Nebim) ve raf stoğu. Sayfalı. |
| [ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode](procedures/urun/ai_gets_all_barcodes_of_item_by_itemcode_and_barcodeTypeCode.sql) | urun | düzenlendi | Ürünün barkodları (renk ve beden bazında). @BarcodeTypeCode boşsa bütün tipler gelir. Sayfalı. |
| [ai_product_360_by_item_or_barcode](procedures/urun/ai_product_360_by_item_or_barcode.sql) | urun | düzenlendi | Ürün kodu ya da barkoddan ürün özeti: ad, fotoğraf, toplam stok, depo sayısı (tek kayıt). |
| [ai_search_product](procedures/urun/ai_search_product.sql) | urun | yeni | Ürün arama: ürün kodu, barkod ya da ürün adından kelimeler (hepsi geçmeli). Sayfalı. Zincirin başlangıcıdır. |
| [ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode](procedures/stok/ai_get_shelf_stock_by_itemcode_colorcode_itemdim1code_warehousecode.sql) | stok | düzenlendi | Raf stoğu: ürün + renk + beden hangi rafta kaç adet. Bütün filtreler isteğe bağlıdır. Sayfalı. |
| [ai_get_stock_movements](procedures/stok/ai_get_stock_movements.sql) | stok | yeni | Varyantın stok hareketleri: hangi belgeyle (fatura, irsaliye, iç işlem) ne zaman kaç adet girdi / çıktı. Sayfalı. |
| [ai_get_variant_stock](procedures/stok/ai_get_variant_stock.sql) | stok | yeni | Varyantın depo stoğu (Nebim, trStock) ile raf stoğu (AllProductStock) yan yana, depo bazında. Sayfalı. |
| [ai_stock_by_barcode_and_warehouseCode](procedures/stok/ai_stock_by_barcode_and_warehouseCode.sql) | stok | düzenlendi | Barkodu verilen varyantın depo bazında Nebim stoğu. @warehouseCode isteğe bağlıdır. Sayfalı. |
| [ai_stock_by_itemcode_and_warehouseCode](procedures/stok/ai_stock_by_itemcode_and_warehouseCode.sql) | stok | düzenlendi | Ürünün renk / beden / depo bazında Nebim stoğu. Renk, beden ve depo isteğe bağlıdır. Sayfalı. |
| [ai_get_order_by_itemcode](procedures/siparis/ai_get_order_by_itemcode.sql) | siparis | düzenlendi | Ürünün geçtiği siparişler, yeniden eskiye. Aynı ürün siparişte birden çok satırdaysa sipariş tek satırdır. Sayfalı. |
| [ai_get_order_flow](procedures/siparis/ai_get_order_flow.sql) | siparis | yeni | Siparişin satır satır akışı: sipariş → irsaliye → fatura. Ne kadarı sevk / fatura edildi, ne kadarı bekliyor. Sayfalı. |
| [ai_get_order_lines](procedures/siparis/ai_get_order_lines.sql) | siparis | düzenlendi | Siparişin satırları (ürün, renk, beden, sipariş ve iptal adedi, tutar). Sayfalı. |
| [ai_get_ordernumber_by_curacccode](procedures/siparis/ai_get_ordernumber_by_curacccode.sql) | siparis | düzenlendi | Carinin siparişleri, yeniden eskiye. Sayfalı. |
| [ai_get_orders_by_startdate_enddate](procedures/siparis/ai_get_orders_by_startdate_enddate.sql) | siparis | düzenlendi | Tarih aralığındaki siparişler, yeniden eskiye. En fazla 7 gün. Sayfalı. |
| [ai_get_shipment_lines](procedures/irsaliye/ai_get_shipment_lines.sql) | irsaliye | yeni | İrsaliyenin satırları: ürün, renk, beden, barkod, adet; bağlı sipariş ve fatura numaralarıyla. Sayfalı. |
| [ai_get_shipments](procedures/irsaliye/ai_get_shipments.sql) | irsaliye | yeni | İrsaliyeler, yeniden eskiye: tarih, cari, depo (çıkış ya da hedef), ürün, sipariş ya da fatura numarasına göre. Transferde hedef depo `ToWarehouseCode`. Sayfalı. |
| [ai_get_invoice_by_curracccode](procedures/fatura/ai_get_invoice_by_curracccode.sql) | fatura | düzenlendi | Carinin faturaları, yeniden eskiye. Sayfalı. |
| [ai_get_invoice_by_customerCode](procedures/fatura/ai_get_invoice_by_customerCode.sql) | fatura | düzenlendi | Carinin faturaları tutar ve PDF bağlantısıyla, yeniden eskiye. Her fatura tek satırdır. Sayfalı. |
| [ai_get_invoice_by_itemCode](procedures/fatura/ai_get_invoice_by_itemCode.sql) | fatura | düzenlendi | Ürünün geçtiği faturalar, yeniden eskiye. Aynı ürün faturada birden çok satırdaysa fatura tek satırdır. Sayfalı. |
| [ai_get_invoice_detail_by_invoice_number](procedures/fatura/ai_get_invoice_detail_by_invoice_number.sql) | fatura | düzenlendi | Fatura / e-fatura numarasından fatura özeti: sipariş, müşteri, iletişim, adres, kargo (tek kayıt). |
| [ai_get_invoice_lines](procedures/fatura/ai_get_invoice_lines.sql) | fatura | düzenlendi | Faturanın satırları (ürün, renk, beden, adet, tutar). Sayfalı. |
| [ai_get_invoicenumber_by_einvoicenumber](procedures/fatura/ai_get_invoicenumber_by_einvoicenumber.sql) | fatura | düzenlendi | E-fatura numarasından Nebim fatura numarası (tek kayıt). |
| [ai_get_invoicenumber_by_ordernumber](procedures/fatura/ai_get_invoicenumber_by_ordernumber.sql) | fatura | düzenlendi | Siparişin faturaları (parçalı sevkiyatta birden çok olabilir). Her fatura tek satırdır. Sayfalı. |
| [ai_get_invoices_by_startdate_enddate](procedures/fatura/ai_get_invoices_by_startdate_enddate.sql) | fatura | düzenlendi | Tarih aralığındaki faturalar, yeniden eskiye. En fazla 7 gün. Sayfalı. |
| [ai_customer_by_customerName](procedures/musteri/ai_customer_by_customerName.sql) | musteri | düzenlendi | Müşteri / cari adından cari kodu arar (boşluk ve büyük-küçük harf fark etmez). Sayfalı. |
| [ai_get_curracccode_by_IdentityNum](procedures/musteri/ai_get_curracccode_by_IdentityNum.sql) | musteri | düzenlendi | TC kimlik numarasından cari kodu (tek kayıt). |
| [ai_get_curracccode_by_mail](procedures/musteri/ai_get_curracccode_by_mail.sql) | musteri | düzenlendi | E-posta adresinden cari kodu (tek kayıt). |
| [ai_get_curracccode_by_taxnumber](procedures/musteri/ai_get_curracccode_by_taxnumber.sql) | musteri | düzenlendi | Vergi numarasından cari kodu (tek kayıt). |
| [ai_get_customer_addresses_by_curracccode](procedures/musteri/ai_get_customer_addresses_by_curracccode.sql) | musteri | düzenlendi | Carinin adresleri (adres tipi, ilçe, il, ülke). Sayfalı. |
| [ai_get_customer_from_communication_address](procedures/musteri/ai_get_customer_from_communication_address.sql) | musteri | düzenlendi | Telefon ya da e-postanın bir parçasından cari bulur (boşluklar yok sayılır). Sayfalı. |
| [ai_get_inner_list_by_innerprocesscode_startdate_enddate](procedures/ic-islem/ai_get_inner_list_by_innerprocesscode_startdate_enddate.sql) | ic-islem | düzenlendi | İç işlem fişleri (sayım, depolar arası transfer, sarf...) tarih aralığına göre. En fazla 7 gün. Sayfalı. |
| [ai_get_inner_process_lines](procedures/ic-islem/ai_get_inner_process_lines.sql) | ic-islem | düzenlendi | Bir iç işlem fişinin satırları. Sayfalı. |
| [ai_get_nebim_warehouses](procedures/tanim/ai_get_nebim_warehouses.sql) | tanim | düzenlendi | Depo tanımları (ofis ve mağaza bilgisiyle). Sayfalı. Çıkan WarehouseCode stok SP'lerinde filtredir. |
| [ai_list_all_barcode_types](procedures/tanim/ai_list_all_barcode_types.sql) | tanim | düzenlendi | Barkod tipleri (EAN13, TRD, HB...). Sayfalı. |
| [ai_list_all_dimentions](procedures/tanim/ai_list_all_dimentions.sql) | tanim | düzenlendi | Beden listesi. Sayfalı. Çıkan ItemDim1Code stok ve varyant SP'lerinde filtredir. |
| [ai_list_all_inner_process_description](procedures/tanim/ai_list_all_inner_process_description.sql) | tanim | düzenlendi | İç işlem tipleri (sayım, transfer, sarf...). Sayfalı. |
| [ai_list_all_offices](procedures/tanim/ai_list_all_offices.sql) | tanim | düzenlendi | Ofis listesi. Sayfalı. |
| [ai_list_color](procedures/tanim/ai_list_color.sql) | tanim | düzenlendi | Renk listesi (kod + ad). Sayfalı. Çıkan ColorCode stok ve varyant SP'lerinde filtredir. |
| [ai_describe_tables](procedures/ozel-sorgu/ai_describe_tables.sql) | ozel-sorgu | yeni | SQL yapısı: özel sorgu yazarken tablo, kolon ve tablolar arası bağlantılar. Sayfalı. |
| [ai_list_custom_queries](procedures/ozel-sorgu/ai_list_custom_queries.sql) | ozel-sorgu | yeni | Eski yol: Nebim'e basılmış özel sorguların listesi. Sayfalı. |
| [ai_run_custom_query](procedures/ozel-sorgu/ai_run_custom_query.sql) | ozel-sorgu | yeni | Eski yol: Nebim'e basılmış özel sorguyu (ai_custom_...) çalıştırır. Sayfalı. Başka SP çalıştıramaz. |
| [ai_run_query](procedures/ozel-sorgu/ai_run_query.sql) | ozel-sorgu | yeni | AI'ın yazdığı tek SELECT'i denetleyip çalıştırır, veritabanında iz bırakmaz. Sayfalı. |
| [ai_save_custom_query](procedures/ozel-sorgu/ai_save_custom_query.sql) | ozel-sorgu | yeni | Eski yol: özel sorguyu veritabanına kalıcı SP olarak basar (CREATE OR ALTER). Bu bir yazma işlemidir: yalnız yeni nesne açar, |
