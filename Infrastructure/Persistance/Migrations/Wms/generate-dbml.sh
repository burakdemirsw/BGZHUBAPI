#!/usr/bin/env bash
# WmsSchema.dbml dosyasını CreateWmsDatabase.sql'den üretir (diyagram her zaman SQL ile birebir aynı kalsın diye).
# Kullanım (Git Bash): ./generate-dbml.sh    Gereksinim: node/npx (@dbml/cli otomatik indirilir)
set -euo pipefail
cd "$(dirname "$0")"

tmp_ddl="$(mktemp --suffix=.sql)"
tmp_dbml="$(mktemp --suffix=.dbml)"
trap 'rm -f "$tmp_ddl" "$tmp_dbml"' EXIT

# 1) Yalın DDL: varlık kontrolleri, GO/SET/USE, başlangıç verileri (MERGE) ve yorumlar çıkarılır.
awk '
  /^MERGE / {skip=1}
  skip && /^GO$/ {skip=0; next}
  skip {next}
  /^IF DB_ID|^    CREATE DATABASE|^USE |^GO$|^SET |^IF OBJECT_ID|^BEGIN$|^END$/ {next}
  {print}
' CreateWmsDatabase.sql | sed -E 's/--.*$//' | perl -0 -pe 's{/\*.*?\*/}{}gs' > "$tmp_ddl"

# 2) DDL -> DBML
npx -y -p @dbml/cli sql2dbml "$tmp_ddl" --mssql -o "$tmp_dbml" >/dev/null

# 3) Diyagram sadeleştirme: audit kolonları gizlenir, hesaplanan kolonlar okunur hale getirilir.
{
  cat <<'HEADER'
// WMS şema diyagramı – dbdiagram.io editörüne doğrudan yapıştırılır.
// OTOMATİK ÜRETİLİR: elle düzenlemeyin; CreateWmsDatabase.sql değişince ./generate-dbml.sh çalıştırın.
// Okunabilirlik için audit kolonları (CreatedUserName, CreatedDate, LastUpdatedUserName, UpdatedDate) gösterilmez.

Project NebimAI_WMS {
  database_type: 'SQL Server'
  Note: 'Tanım tabloları Id ile değil KOD ile bağlanır: (CompanyId, XxxCode). Belge tabloları başlık-satır ilişkisini Id ile kurar.'
}

HEADER
  grep -vE '^  "(CreatedUserName|CreatedDate|LastUpdatedUserName|UpdatedDate)" ' "$tmp_dbml" \
    | sed -E 's/^  "DifferenceQuantity" "AS [^"]*"/  "DifferenceQuantity" DECIMAL(18,3) [note: '"'"'Hesaplanan: CountedQuantity - ExpectedQuantity'"'"']/' \
    | sed -E 's/^  "FirstLastName" "AS [^"]*"/  "FirstLastName" NVARCHAR(121) [note: '"'"'Hesaplanan: FirstName + LastName'"'"']/'
  cat <<'GROUPS'

TableGroup Ofis_Depo {
  "dbo"."WMS_Offices"
  "dbo"."WMS_WarehouseTypes"
  "dbo"."WMS_Warehouses"
}

TableGroup Renk_Boyut {
  "dbo"."WMS_Color"
  "dbo"."WMS_ColorDesc"
  "dbo"."WMS_ItemDim1"
  "dbo"."WMS_ItemDim1Desc"
}

TableGroup Doviz {
  "dbo"."WMS_Currency"
  "dbo"."WMS_CurrencyDesc"
}

TableGroup Odeme {
  "dbo"."WMS_PaymentMethod"
  "dbo"."WMS_PaymentMethodDesc"
  "dbo"."WMS_PaymentMethodMappings"
}

TableGroup Kargo {
  "dbo"."WMS_DeliveryCompany"
  "dbo"."WMS_DeliveryCompanyDesc"
  "dbo"."WMS_DeliveryCompanyMappings"
  "dbo"."WMS_ShipmentMethod"
  "dbo"."WMS_ShipmentMethodDesc"
}

TableGroup Parti {
  "dbo"."WMS_BatchGroup"
  "dbo"."WMS_Batch"
  "dbo"."WMS_BatchDesc"
}

TableGroup Urun {
  "dbo"."WMS_ItemTypes"
  "dbo"."WMS_Items"
  "dbo"."WMS_ItemDescriptions"
  "dbo"."WMS_ItemVariants"
  "dbo"."WMS_ItemAttributeType"
  "dbo"."WMS_ItemAttributeTypeDesc"
  "dbo"."WMS_ItemAttribute"
  "dbo"."WMS_ItemAttributeDesc"
  "dbo"."WMS_ItemAttributes"
  "dbo"."WMS_ItemNotes"
  "dbo"."WMS_ItemTestType"
  "dbo"."WMS_ItemTestTypeDesc"
  "dbo"."WMS_ItemBarcodeTypes"
  "dbo"."WMS_ItemBarcodes"
  "dbo"."WMS_ItemBasePriceDesc"
  "dbo"."WMS_ItemBasePriceDescriptions"
  "dbo"."WMS_ItemBasePrices"
}

TableGroup Raf {
  "dbo"."WMS_Shelves"
  "dbo"."WMS_PivotingShelves"
  "dbo"."WMS_ShelfStock"
  "dbo"."WMS_ShelfCountTypes"
  "dbo"."WMS_ShelfCounts"
  "dbo"."WMS_ShelfCountLines"
}

TableGroup SatisElemani {
  "dbo"."WMS_Salesperson"
}

TableGroup Stok {
  "dbo"."WMS_Stock"
}

TableGroup Musteri {
  "dbo"."WMS_CurrAccType"
  "dbo"."WMS_CurrAccTypeDesc"
  "dbo"."WMS_Customers"
  "dbo"."WMS_CurrAccDesc"
  "dbo"."WMS_CurrAccAttributeType"
  "dbo"."WMS_CurrAccAttributeTypeDesc"
  "dbo"."WMS_CustomerAttributes"
  "dbo"."WMS_CustomerCommunicationTypes"
  "dbo"."WMS_CustomerCommunications"
  "dbo"."WMS_CustomerAddresses"
  "dbo"."WMS_CurrAccDefault"
}

TableGroup Siparis {
  "dbo"."WMS_OrderStatusMappings"
  "dbo"."WMS_Orders"
  "dbo"."WMS_OrderPostalAddresses"
  "dbo"."WMS_OrderCargos"
  "dbo"."WMS_OrderLines"
  "dbo"."WMS_OrderLineCurrencies"
  "dbo"."WMS_OrderDiscounts"
}

TableGroup Fatura {
  "dbo"."WMS_Invoices"
  "dbo"."WMS_InvoicePostalAddresses"
  "dbo"."WMS_InvoiceLines"
  "dbo"."WMS_InvoiceLineCurrencies"
}

TableGroup Iade {
  "dbo"."WMS_Claims"
  "dbo"."WMS_ClaimLines"
}

TableGroup Emir {
  "dbo"."WMS_PickingTypes"
  "dbo"."WMS_PickingBaskets"
  "dbo"."WMS_Pickings"
  "dbo"."WMS_PickingLines"
  "dbo"."WMS_PickingHeaders"
}

TableGroup Etiket {
  "dbo"."WMS_Labels"
  "dbo"."WMS_LabelLines"
}

TableGroup Entegrasyon {
  "dbo"."WMS_IntegrationInbox"
  "dbo"."WMS_SyncStates"
}
GROUPS
} > WmsSchema.dbml

# 4) Kontrol: üretilen DBML geçerli mi?
npx -y -p @dbml/cli dbml2sql WmsSchema.dbml --mssql -o "$tmp_ddl" >/dev/null
# @dbml/cli hata olmasa da boş bir log dosyası bırakır
[ -s dbml-error.log ] || rm -f dbml-error.log
echo "WmsSchema.dbml üretildi: $(grep -c '^Table "' WmsSchema.dbml) tablo, $(grep -c '^Ref' WmsSchema.dbml) ilişki"
