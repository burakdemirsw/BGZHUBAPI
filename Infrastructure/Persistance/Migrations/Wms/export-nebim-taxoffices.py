"""Nebim cdTaxOffice / cdTaxOfficeDesc tablolarindan SeedWmsTaxOffices.sql uretir.

Kullanim (proje kokunden, Nebim sunucusuna erisim varken):
  python Infrastructure/Persistance/Migrations/Wms/export-nebim-taxoffices.py \
      --server "172.24.3.106,49337" --database VOIDTRD --user sa --password "***"

Gereksinim: sqlcmd (Microsoft ODBC Client SDK ile gelir) PATH'te olmali ya da --sqlcmd ile yolu verilmeli.
Cikti: Infrastructure/Persistance/Migrations/Wms/SeedWmsTaxOffices.sql (tekrar calistirilabilir MERGE).

Not: Nebim'de il kodu cdTaxOffice.CityCode'dur ve WmsCity kodlariyla aynidir (SeedWmsGeography.sql
ayni kaynaktan uretilmistir). WmsCity'de bulunmayan il kodlari NULL yazilir.
"""
import argparse
import io
import os
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', '..'))
OUT = os.path.join(os.path.dirname(__file__), 'SeedWmsTaxOffices.sql')

QUERY = """SET NOCOUNT ON;
SELECT t.TaxOfficeCode,
       ISNULL(t.CityCode, N''),
       ISNULL(d.TaxOfficeDescription, t.TaxOfficeCode)
FROM dbo.cdTaxOffice t
LEFT JOIN dbo.cdTaxOfficeDesc d ON d.TaxOfficeCode = t.TaxOfficeCode AND d.LangCode = N'TR'
WHERE LTRIM(RTRIM(t.TaxOfficeCode)) <> N''
ORDER BY t.TaxOfficeCode;"""

HEADER = """﻿/*
    WMS vergi dairesi baslangic verisi - Nebim (VOIDTRD) cdTaxOffice / cdTaxOfficeDesc tablolarindan
    export-nebim-taxoffices.py ile uretilmistir. Elle duzenlemeyin.

    Onkosul: CreateWmsDatabase.sql ve SeedWmsGeography.sql calistirilmis olmali (CityCode FK'si icin).
    Script tekrar calistirilabilir; var olan kodlar guncellenmez, yalnizca eksikler eklenir.

    UYARI: Dosya UTF-8 BOM'ludur. sqlcmd ile calistirirken -f 65001 verin.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 u.Id FROM dbo.Users u ORDER BY u.CreatedDate, u.Id);
IF @SystemUserId IS NULL
BEGIN
    RAISERROR(N'Vergi dairesi verisi yazilamadi: dbo.Users bos.', 16, 1);
    SET NOEXEC ON;
END

-- WmsTaxOffice: %(count)d satir
MERGE dbo.WmsTaxOffice AS target
USING (VALUES
%(offices)s
) AS source (TaxOfficeCode, CityCode)
ON target.TaxOfficeCode = source.TaxOfficeCode
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, TaxOfficeCode, CityCode, IsActive)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.TaxOfficeCode,
            CASE WHEN EXISTS (SELECT 1 FROM dbo.WmsCity c WHERE c.CityCode = source.CityCode) THEN source.CityCode END, 1);

-- WmsTaxOfficeDesc: %(count)d satir
MERGE dbo.WmsTaxOfficeDesc AS target
USING (VALUES
%(descs)s
) AS source (TaxOfficeCode, TaxOfficeDescription)
ON target.TaxOfficeCode = source.TaxOfficeCode AND target.LangCode = N'TR'
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, TaxOfficeCode, LangCode, TaxOfficeDescription)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.TaxOfficeCode, N'TR', source.TaxOfficeDescription);
GO

SET NOEXEC OFF;
GO
"""


def quote(value):
    return "N'" + value.replace("'", "''") + "'"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--server', required=True)
    parser.add_argument('--database', default='VOIDTRD')
    parser.add_argument('--user', required=True)
    parser.add_argument('--password', required=True)
    parser.add_argument('--sqlcmd', default='sqlcmd')
    args = parser.parse_args()

    result = subprocess.run(
        [args.sqlcmd, '-S', args.server, '-d', args.database, '-U', args.user, '-P', args.password,
         '-C', '-N', '-W', '-s', '|', '-h', '-1', '-Q', QUERY],
        capture_output=True, text=True, encoding='utf-8')
    if result.returncode != 0:
        sys.stderr.write(result.stdout + result.stderr)
        sys.exit('sqlcmd basarisiz.')

    offices, descs = [], []
    for line in result.stdout.splitlines():
        parts = line.split('|')
        if len(parts) != 3:
            continue
        code, city, description = (p.strip() for p in parts)
        if not code:
            continue
        offices.append('    (%s, %s),' % (quote(code), quote(city) if city else "N''"))
        descs.append('    (%s, %s),' % (quote(code), quote(description)))

    if not offices:
        sys.exit('Vergi dairesi satiri okunamadi.')

    offices[-1] = offices[-1].rstrip(',')
    descs[-1] = descs[-1].rstrip(',')

    io.open(OUT, 'w', encoding='utf-8', newline='\r\n').write(
        HEADER % {'count': len(offices), 'offices': '\n'.join(offices), 'descs': '\n'.join(descs)})
    print('yazildi: %s (%d vergi dairesi)' % (OUT, len(offices)))


if __name__ == '__main__':
    main()
