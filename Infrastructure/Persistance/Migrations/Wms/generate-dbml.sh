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
  "dbo"."Offices"
  "dbo"."WarehouseTypes"
  "dbo"."Warehouses"
}

TableGroup Renk_Boyut {
  "dbo"."Color"
  "dbo"."ColorDesc"
  "dbo"."ItemDim1"
  "dbo"."ItemDim1Desc"
}

TableGroup Doviz {
  "dbo"."Currency"
  "dbo"."CurrencyDesc"
}

TableGroup Odeme {
  "dbo"."PaymentMethod"
  "dbo"."PaymentMethodDesc"
  "dbo"."PaymentMethodMappings"
}

TableGroup Kargo {
  "dbo"."DeliveryCompany"
  "dbo"."DeliveryCompanyDesc"
  "dbo"."DeliveryCompanyMappings"
  "dbo"."ShipmentMethod"
  "dbo"."ShipmentMethodDesc"
}

TableGroup Parti {
  "dbo"."BatchGroup"
  "dbo"."Batch"
  "dbo"."BatchDesc"
}

TableGroup Urun {
  "dbo"."ItemTypes"
  "dbo"."Items"
  "dbo"."ItemDescriptions"
  "dbo"."ItemVariants"
  "dbo"."ItemAttributeType"
  "dbo"."ItemAttributeTypeDesc"
  "dbo"."ItemAttribute"
  "dbo"."ItemAttributeDesc"
  "dbo"."ItemAttributes"
  "dbo"."ItemNotes"
  "dbo"."ItemTestType"
  "dbo"."ItemTestTypeDesc"
  "dbo"."ItemBarcodeTypes"
  "dbo"."ItemBarcodes"
  "dbo"."ItemBasePriceDesc"
  "dbo"."ItemBasePriceDescriptions"
  "dbo"."ItemBasePrices"
}

TableGroup Raf {
  "dbo"."Shelves"
  "dbo"."PivotingShelves"
  "dbo"."ShelfStock"
  "dbo"."ShelfCountTypes"
  "dbo"."ShelfCounts"
  "dbo"."ShelfCountLines"
}

TableGroup SatisElemani {
  "dbo"."Salesperson"
}

TableGroup Stok {
  "dbo"."Stock"
}

TableGroup Musteri {
  "dbo"."CurrAccType"
  "dbo"."CurrAccTypeDesc"
  "dbo"."Customers"
  "dbo"."CurrAccDesc"
  "dbo"."CurrAccAttributeType"
  "dbo"."CurrAccAttributeTypeDesc"
  "dbo"."CustomerAttributes"
  "dbo"."CustomerCommunicationTypes"
  "dbo"."CustomerCommunications"
  "dbo"."CustomerAddresses"
  "dbo"."CurrAccDefault"
}

TableGroup Siparis {
  "dbo"."OrderStatusMappings"
  "dbo"."Orders"
  "dbo"."OrderPostalAddresses"
  "dbo"."OrderCargos"
  "dbo"."OrderLines"
  "dbo"."OrderLineCurrencies"
  "dbo"."OrderDiscounts"
}

TableGroup Fatura {
  "dbo"."Invoices"
  "dbo"."InvoicePostalAddresses"
  "dbo"."InvoiceLines"
  "dbo"."InvoiceLineCurrencies"
}

TableGroup Iade {
  "dbo"."Claims"
  "dbo"."ClaimLines"
}

TableGroup Emir {
  "dbo"."PickingTypes"
  "dbo"."PickingBaskets"
  "dbo"."Pickings"
  "dbo"."PickingLines"
  "dbo"."PickingHeaders"
}

TableGroup Etiket {
  "dbo"."Labels"
  "dbo"."LabelLines"
}

TableGroup Entegrasyon {
  "dbo"."IntegrationInbox"
  "dbo"."SyncStates"
}
GROUPS
} > WmsSchema.dbml

# 4) Kontrol: üretilen DBML geçerli mi?
npx -y -p @dbml/cli dbml2sql WmsSchema.dbml --mssql -o "$tmp_ddl" >/dev/null
echo "WmsSchema.dbml üretildi: $(grep -c '^Table "' WmsSchema.dbml) tablo, $(grep -c '^Ref' WmsSchema.dbml) ilişki"
