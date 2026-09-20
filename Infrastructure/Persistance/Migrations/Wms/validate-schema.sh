#!/usr/bin/env bash
# Kullanim (Git Bash): ./validate-schema.sh   — LocalDB gerektirir, sunucudaki veritabanlarina dokunmaz.
# CreateWmsDatabase.sql'i LocalDB'de iki kez calistirip dogrular (idempotency + FK gecerliligi).
set -uo pipefail
cd "$(dirname "$0")"

SQLCMD="/c/Program Files/Microsoft SQL Server/Client SDK/ODBC/170/Tools/Binn/sqlcmd"
SRV='(localdb)\MSSQLLocalDB'
DB='WmsSchemaTest'

tmp="_tmp_validate.sql"
trap 'rm -f "$tmp"' EXIT

# Test DB'sinde USE NebimAI yerine test veritabani kullanilir.
sed "s/^USE NebimAI;$/USE ${DB};/" CreateWmsDatabase.sql > "$tmp"

echo "--- test veritabani yeniden olusturuluyor ---"
"$SQLCMD" -S "$SRV" -d master -b -Q "
IF DB_ID(N'${DB}') IS NOT NULL
BEGIN
    ALTER DATABASE [${DB}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [${DB}];
END
CREATE DATABASE [${DB}];" || exit 1

echo "--- ana sistem tablolarinin taslagi ---"
"$SQLCMD" -S "$SRV" -d "$DB" -b -Q "
CREATE TABLE dbo.Companies (Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Companies PRIMARY KEY, Name NVARCHAR(250) NOT NULL);
CREATE TABLE dbo.Users (Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Users PRIMARY KEY, Email NVARCHAR(100) NOT NULL, CreatedDate DATETIME NOT NULL DEFAULT GETUTCDATE());
-- Audit kolonlari NOT NULL: seed bir kullaniciya yazilir, ofis/depo seed'i icin de bir sirket gerekir.
INSERT dbo.Users (Id, Email, CreatedDate) VALUES (NEWID(), N'validate@test', GETUTCDATE());
INSERT dbo.Companies (Id, Name) VALUES (NEWID(), N'Test Sirketi');
CREATE TABLE dbo.ExtensionDefinitions (Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ExtensionDefinitions PRIMARY KEY, Code NVARCHAR(50) NOT NULL, Name NVARCHAR(150) NOT NULL, IsActive BIT NOT NULL DEFAULT 1, CONSTRAINT UQ_ExtensionDefinitions_Code UNIQUE (Code));
INSERT dbo.ExtensionDefinitions (Id, Code, Name) VALUES (NEWID(), N'trendyol', N'Trendyol'), (NEWID(), N'hepsiburada', N'Hepsiburada');" || exit 1

for run in 1 2; do
    echo "--- ${run}. calistirma ---"
    "$SQLCMD" -S "$SRV" -d "$DB" -b -f 65001 -i "$tmp" || { echo "HATA: ${run}. calistirma basarisiz"; exit 1; }
done

echo "--- sonuc ---"
"$SQLCMD" -S "$SRV" -d "$DB" -h -1 -W -Q "
SET NOCOUNT ON;
SELECT CONCAT('tablo: ', COUNT(*)) FROM sys.tables WHERE name LIKE 'Wms%';
SELECT CONCAT('foreign key: ', COUNT(*)) FROM sys.foreign_keys fk WHERE OBJECT_NAME(fk.parent_object_id) LIKE 'Wms%';
SELECT CONCAT('-> dbo.Users: ', COUNT(*)) FROM sys.foreign_keys WHERE OBJECT_NAME(referenced_object_id) = 'Users';
SELECT CONCAT('-> dbo.Companies: ', COUNT(*)) FROM sys.foreign_keys WHERE OBJECT_NAME(referenced_object_id) = 'Companies';
SELECT CONCAT('index: ', COUNT(*)) FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id WHERE t.name LIKE 'Wms%' AND i.type > 0;
SELECT CONCAT('ofis: ', COUNT(*)) FROM dbo.WmsOffices;
SELECT CONCAT('depo: ', COUNT(*)) FROM dbo.WmsWarehouses;
SELECT CONCAT('siparis durumu: ', COUNT(*)) FROM dbo.WmsOrderStatus;
SELECT CONCAT('kullanicisiz satir: ', COUNT(*)) FROM dbo.WmsOrderStatus WHERE CreatedUserId IS NULL;"
