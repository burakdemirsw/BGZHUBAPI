# Nebim SQL yapısı (ESRA_HELVACI)

SP'lerin dayandığı tablolar ve bağlantılar. Canlı veritabanından çıkarıldı (12.12.2026).

## Varyant anahtarı

Ürün, stok, raf ve bütün belge satırları aynı anahtarla bağlanır: `ItemTypeCode` (ürün = 1), `ItemCode`, `ColorCode`,
`ItemDim1Code` (beden).

| Tablo | Ne tutar |
|---|---|
| `cdItem`, `cdItemDesc` | Ürün kartı, adı (`LangCode = 'TR'`) |
| `prItemVariant` | Ürünün renk + beden varyantları |
| `prItemBarcode` | Barkodlar; varyant anahtarı + `BarcodeTypeCode` |
| `cdColorDesc`, `cdItemDim1` | Renk adı, beden sırası |
| `prItemAttribute` | Ürün özellikleri (1 kutu, 2 tedarikçi kodu, 3 tedarikçi, 4 sezon) |
| `prItemBasePrice` | Taban fiyatlar (2 alış, 4 ilk satış, 7 satış, 8 taksitli) |

## Belgeler

```
trOrderHeader ─ trOrderLine ──OrderLineID──► trShipmentLine ─ trShipmentHeader
                     │                             │
                     └──────OrderLineID──► trInvoiceLine ◄──ShipmentLineID──┘
                                                │
                                         trInvoiceHeader
```

| Bağlantı | Kolon |
|---|---|
| Başlık → satır | `OrderHeaderID`, `ShipmentHeaderID`, `InvoiceHeaderID`, `InnerHeaderID` |
| Sipariş → irsaliye / fatura | `trShipmentLine.OrderLineID`, `trInvoiceLine.OrderLineID` |
| İrsaliye → fatura | `trInvoiceLine.ShipmentLineID` |
| Fatura tutarı | `trInvoiceLineCurrency` (`InvoiceLineID`, `CurrencyCode`) |
| İade faturası → sipariş | Satır bağı yoktur; aynı `CurrAccCode` + aynı `Description` |

- `ProcessCode`: R perakende, WS toptan, BP alış, EP gider. `IsReturn = 1` iadedir.
- `trOrderHeader.DocumentNumber` site sipariş numarası, `Description` pazaryeri sipariş numarasıdır.

## Stok

- `trStock`: depo stoğu = `SUM(In_Qty1 - Out_Qty1)`. `ApplicationCode` + `ApplicationID` hareketi yapan belge satırını gösterir
  (`Invoi` → `InvoiceLineID`, `Shipm` → `ShipmentLineID`, `Inner` → `InnerLineID`).
- `AllProductStock`: raf stoğu (`WarehouseCode`, `ShelfNo`, `Quantity`). Depo stoğundan farklı olabilir.
- `trInnerHeader` / `trInnerLine`: sayım ve transferler (`InnerProcessCode`: WT transfer, CI / CO sayım).
- **Depolar arası / mağazaya transfer iki yerdedir:** iç işlem fişi (`trInnerHeader`, WT, `OperationDate`) ve `ToWarehouseCode`'u dolu
  irsaliye (`trShipmentHeader`, `ShippingDate`). Firma yalnız birini kullanıyor olabilir; Void mağazaya irsaliyeyle gönderir.

## Cari

- `cdCurrAcc`, `cdCurrAccDesc`: anahtar `CurrAccTypeCode` + `CurrAccCode`. Aynı kod farklı tipte bulunabilir; bağlantıda tip de
  yazılmazsa satırlar çoğalır. Tipler: 1 tedarikçi, 3 toptan müşteri, 4 perakende müşteri, 5 mağaza.
- `prCurrAccCommunication` telefon / e-posta, `prCurrAccPostalAddress` adres.

## Dikkat edilecekler

- Karşılaştırma Türkçe ve büyük / küçük harf duyarsızdır (`Turkish_CI_AS`): `I` ile `i` eşit sayılmaz. Metin aramasında
  `COLLATE Latin1_General_CI_AI` kullanılır.
- Kasım 2026'dan beri alış faturaları "MUHTELİF ÜRÜN" (EH-7688) olarak, irsaliyeye bağlanmadan giriliyor. O tarihten sonraki
  alış faturasından irsaliyeye ya da ürüne satır bağıyla gidilemez; irsaliyeden tedarikçiye gidilebilir.
- `prProductLotBarcode` boştur; `trShipmentLine.IsInvoiced` her satırda 0'dır, fatura durumu satır bağından hesaplanır.
