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
  /^IF DB_ID|^    CREATE DATABASE|^USE |^GO$|^SET |^IF OBJECT_ID|^BEGIN$|^END$|^    RAISERROR|^    SET NOEXEC|^   OR OBJECT_ID/ {next}
  {print}
' CreateWmsDatabase.sql | sed -E 's/--.*$//' | perl -0 -pe 's{\A\xEF\xBB\xBF}{}; s{/\*.*?\*/}{}gs' > "$tmp_ddl"

# WMS tabloları ana DB'deki dbo.Companies / dbo.Users'a FK verir; diyagramda çözülebilmeleri için
# bu iki tablonun minimal tanımı DDL'in başına eklenir (asıl tanımları AIMessageDbContext'tedir).
cat > "$tmp_ddl.head" <<'MAINDB'
CREATE TABLE dbo.Companies (Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Companies PRIMARY KEY, Name NVARCHAR(250) NOT NULL);
CREATE TABLE dbo.Users (Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Users PRIMARY KEY, Email NVARCHAR(100) NOT NULL);
MAINDB
cat "$tmp_ddl.head" "$tmp_ddl" > "$tmp_ddl.all" && mv "$tmp_ddl.all" "$tmp_ddl" && rm -f "$tmp_ddl.head"

# 2) DDL -> DBML
npx -y -p @dbml/cli sql2dbml "$tmp_ddl" --mssql -o "$tmp_dbml" >/dev/null

# 3) Diyagram sadeleştirme: audit kolonları ve bunların dbo.Users ilişkileri gizlenir.
#    (Her tablodan Users'a giden iki ok diyagramı okunamaz hale getiriyor; ilişki SQL'de duruyor.)
{
  cat <<'HEADER'
// WMS şema diyagramı (ana veritabanı NebimAI, dbo şeması, Wms öneki) – dbdiagram.io editörüne doğrudan yapıştırılır.
// OTOMATİK ÜRETİLİR: elle düzenlemeyin; CreateWmsDatabase.sql değişince ./generate-dbml.sh çalıştırın.
// Okunabilirlik için audit kolonları (CreatedUserId, CreatedDate, LastUpdatedUserId, UpdatedDate) gösterilmez.

Project NebimAI_WMS {
  database_type: 'SQL Server'
  Note: 'WMS tabloları ana veritabanı NebimAI/dbo içinde Wms önekiyle yaşar. Tanım tabloları Id ile değil KOD ile bağlanır: (CompanyId, XxxCode). Belge tabloları başlık-satır ilişkisini Id ile kurar. Companies ve Users ana sistemin tablolarıdır.'
}

HEADER
  grep -vE '^  "(CreatedUserId|CreatedDate|LastUpdatedUserId|UpdatedDate)" ' "$tmp_dbml" \
    | grep -vE '^Ref "FK_[A-Za-z0-9]+_(CreatedUser|LastUpdatedUser)":'
  cat <<'GROUPS'

TableGroup Cografya {
  "dbo"."WmsCountry"
  "dbo"."WmsCountryDesc"
  "dbo"."WmsState"
  "dbo"."WmsStateDesc"
  "dbo"."WmsCity"
  "dbo"."WmsCityDesc"
  "dbo"."WmsDistrict"
  "dbo"."WmsDistrictDesc"
}

TableGroup Ofis_Depo {
  "dbo"."WmsOffices"
  "dbo"."WmsOfficePostalAddresses"
  "dbo"."WmsWarehouseTypes"
  "dbo"."WmsWarehouses"
  "dbo"."WmsWarehousePostalAddresses"
}

TableGroup Renk_Boyut {
  "dbo"."WmsColor"
  "dbo"."WmsColorDesc"
  "dbo"."WmsItemDim1"
  "dbo"."WmsItemDim1Desc"
}

TableGroup Doviz {
  "dbo"."WmsCurrency"
  "dbo"."WmsCurrencyDesc"
}

TableGroup Odeme {
  "dbo"."WmsPaymentMethod"
  "dbo"."WmsPaymentMethodDesc"
  "dbo"."WmsPaymentMethodMappings"
}

TableGroup Kargo {
  "dbo"."WmsDeliveryCompany"
  "dbo"."WmsDeliveryCompanyDesc"
  "dbo"."WmsDeliveryCompanyMappings"
  "dbo"."WmsShipmentMethod"
  "dbo"."WmsShipmentMethodDesc"
}

TableGroup Parti {
  "dbo"."WmsBatch"
  "dbo"."WmsBatchDesc"
}

TableGroup Urun {
  "dbo"."WmsItemTypes"
  "dbo"."WmsItems"
  "dbo"."WmsItemDescriptions"
  "dbo"."WmsItemVariants"
  "dbo"."WmsItemAttributeType"
  "dbo"."WmsItemAttributeTypeDesc"
  "dbo"."WmsItemAttribute"
  "dbo"."WmsItemAttributeDesc"
  "dbo"."WmsItemAttributes"
  "dbo"."WmsItemNotes"
  "dbo"."WmsItemTestType"
  "dbo"."WmsItemTestTypeDesc"
  "dbo"."WmsItemBarcodeTypes"
  "dbo"."WmsItemBarcodes"
  "dbo"."WmsItemBasePriceDesc"
  "dbo"."WmsItemBasePriceDescriptions"
  "dbo"."WmsItemBasePrices"
}

TableGroup Raf {
  "dbo"."WmsShelves"
  "dbo"."WmsPivotingShelves"
  "dbo"."WmsShelfStock"
  "dbo"."WmsShelfCountTypes"
  "dbo"."WmsShelfCounts"
  "dbo"."WmsShelfCountLines"
}

TableGroup Stok {
  "dbo"."WmsStock"
}

TableGroup Musteri {
  "dbo"."WmsCustomerType"
  "dbo"."WmsCustomerTypeDesc"
  "dbo"."WmsCustomers"
  "dbo"."WmsCustomerDesc"
  "dbo"."WmsCustomerAttributeType"
  "dbo"."WmsCustomerAttributeTypeDesc"
  "dbo"."WmsCustomerAttributes"
  "dbo"."WmsCustomerCommunicationTypes"
  "dbo"."WmsCustomerCommunications"
  "dbo"."WmsCustomerAddresses"
  "dbo"."WmsCustomerDefault"
}

TableGroup IcSevk {
  "dbo"."WmsInnerProcess"
  "dbo"."WmsInnerProcessDesc"
  "dbo"."WmsInnerHeaders"
  "dbo"."WmsInnerLines"
}

TableGroup Siparis {
  "dbo"."WmsOrderStatusMappings"
  "dbo"."WmsOrders"
  "dbo"."WmsOrderPostalAddresses"
  "dbo"."WmsOrderCargos"
  "dbo"."WmsOrderLines"
  "dbo"."WmsOrderLineCurrencies"
}

TableGroup Fatura {
  "dbo"."WmsInvoices"
  "dbo"."WmsInvoicePostalAddresses"
  "dbo"."WmsInvoiceLines"
  "dbo"."WmsInvoiceLineCurrencies"
}

TableGroup Iade {
  "dbo"."WmsClaims"
  "dbo"."WmsClaimLines"
}

TableGroup Emir {
  "dbo"."WmsPickingTypes"
  "dbo"."WmsPickingBaskets"
  "dbo"."WmsPickings"
  "dbo"."WmsPickingLines"
  "dbo"."WmsPickingHeaders"
}

TableGroup Etiket {
  "dbo"."WmsLabels"
  "dbo"."WmsLabelLines"
}

TableGroup AnaSistem {
  "dbo"."Companies"
  "dbo"."Users"
}

TableGroup Entegrasyon {
  "dbo"."WmsIntegrationInbox"
  "dbo"."WmsSyncStates"
}
GROUPS
} > WmsSchema.dbml

# 4) Kontrol: üretilen DBML geçerli mi?
npx -y -p @dbml/cli dbml2sql WmsSchema.dbml --mssql -o "$tmp_ddl" >/dev/null
# @dbml/cli hata olmasa da boş bir log dosyası bırakır
[ -s dbml-error.log ] || rm -f dbml-error.log
echo "WmsSchema.dbml üretildi: $(grep -c '^Table "' WmsSchema.dbml) tablo, $(grep -c '^Ref' WmsSchema.dbml) ilişki"
