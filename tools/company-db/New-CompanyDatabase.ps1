<#
    Bir şirket için firma veritabanı kurar (ya da verisini yeniler).

    Ne yapar:
      1. Veritabanını açar (yoksa): SIMPLE kurtarma modeli, okuma yazmayı beklemez (READ_COMMITTED_SNAPSHOT).
      2. WMS şemasını ana veritabanındaki (BgzHub) canlı tablolardan üretir: Sipariş Takip & İade tabloları hariç
         bütün dbo.Wms* tabloları, anahtarları, indeksleri ve görünümleri. Firma veritabanında adlar "Wms" öneksizdir
         (WmsItems -> Items, PK_WmsItems -> PK_Items); API'de aynı kural WmsFirmTableNames'tedir.
         Users / Companies / ExtensionDefinitions'a giden yabancı anahtarlar kurulmaz; bu üç tablo firma veritabanında
         ana veritabanına bakan eş adlardır (synonym).
      3. Ortak tanımları (CompanyId'siz tablolar) ve şirketin kendi kayıtlarını kopyalar.
      4. dbo.CompanyDatabases'e satırı yazar (durum: 0 Hazırlanıyor). API veritabanını ancak durum 1 olunca kullanır
         (-Activate ile ya da elle); o zamana kadar şirkette WMS kapalıdır.

    Tekrar çalıştırılabilir: var olan veritabanı / tablo yeniden kurulmaz. -RefreshData firma veritabanındaki
    WMS verisini silip ana veritabanından yeniden kopyalar (yalnız durum 0 iken; aktif veritabanında reddedilir).

    Bağlantı bilgisi API'nin appsettings.json dosyasından okunur, ekrana yazılmaz.

    Örnek:
      .\New-CompanyDatabase.ps1 -CompanyId aca432f9-ec4b-41ad-87ef-22c946769bdf
      .\New-CompanyDatabase.ps1 -CompanyId aca432f9-... -RefreshData -Activate
#>
param(
    [Parameter(Mandatory)][guid]$CompanyId,
    [string]$DatabaseName,
    [switch]$RefreshData,
    [switch]$Activate,
    [string]$SettingsPath = (Join-Path $PSScriptRoot '..\..\Presentation\Api\appsettings.json'),
    [string[]]$Servers = @('192.168.2.38,1433', '195.175.214.66,1445')
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

# Sipariş Takip & İade ayrı bir uygulamadır (Ticimax): hiçbir tablosu ve kaydı firma veritabanına girmez. Tablolarına
# giden yabancı anahtarlar kurulmaz (WMS iade belgelerinin durum kodu ana veritabanındaki tanımdan okunur).
$OrderTrackingPattern = '^Wms(ReturnClaim|OrderTracking|BeforeReturn|AfterReturn|OrderShipment)'
# WMS'in sayaç tablosunda (WmsCodeSequences) duran sipariş takip sayaçları: kopyalanmaz. RC = iade talebi numarası.
$OrderTrackingSequenceCodes = @('RC')
$MainTables = @('Users', 'Companies', 'ExtensionDefinitions')

function Test-TenantTable([string]$name) {
    $name -like 'Wms*' -and $name -notmatch $OrderTrackingPattern
}

# Firma veritabanındaki ad: "Wms" öneki atılır. Metne (CREATE scripti) uygulanınca tablo, anahtar ve indeks adlarının
# hepsini çevirir; harf / rakamdan sonra gelen "Wms" (bir sözcüğün ortası) değişmez.
function ConvertTo-FirmName([string]$text) {
    [regex]::Replace($text, '(?<![A-Za-z0-9])Wms(?=[A-Z])', '')
}

# ── Bağlantı ───────────────────────────────────────────────────────────────────
$line = Get-Content $SettingsPath -Encoding UTF8 |
    Where-Object { $_ -match '"DefaultConnection"\s*:' -and $_ -notmatch '^\s*//' } | Select-Object -First 1
if (-not $line) { throw 'DefaultConnection bulunamadı.' }
$raw = [regex]::Match($line, '"DefaultConnection"\s*:\s*"((?:[^"\\]|\\.)*)"').Groups[1].Value -replace '\\\\', '\'
$source = New-Object System.Data.SqlClient.SqlConnectionStringBuilder $raw
$MainDb = [string]$source['Initial Catalog']

function Open-Sql([string]$database) {
    foreach ($server in $Servers) {
        $b = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
        $b['Data Source'] = $server; $b['Initial Catalog'] = $database
        $b['User ID'] = $source['User ID']; $b['Password'] = $source['Password']
        $b['TrustServerCertificate'] = $true; $b['Connect Timeout'] = 8; $b['Application Name'] = 'company-db-setup'
        try { $c = New-Object System.Data.SqlClient.SqlConnection $b.ConnectionString; $c.Open(); return $c } catch { }
    }
    throw "Sunucuya bağlanılamadı ($database)."
}

function Invoke-Sql($connection, [string]$sql, [hashtable]$parameters = @{}, [int]$timeout = 600) {
    $command = $connection.CreateCommand(); $command.CommandText = $sql; $command.CommandTimeout = $timeout
    foreach ($key in $parameters.Keys) { [void]$command.Parameters.AddWithValue($key, $parameters[$key]) }
    $table = New-Object System.Data.DataTable
    $reader = $command.ExecuteReader()
    try { $table.Load($reader) } finally { $reader.Close() }
    return , $table
}

$main = Open-Sql $MainDb
Write-Output "Ana veritabanı: $MainDb ($($main.DataSource))"

try {
    if ((Invoke-Sql $main "SELECT OBJECT_ID(N'dbo.CompanyDatabases', N'U') AS Id").Rows[0].Id -is [DBNull]) {
        throw 'dbo.CompanyDatabases yok. Önce Migrations/2026-12-15/AddCompanyDatabases.sql çalıştırılmalı.'
    }

    $company = Invoke-Sql $main 'SELECT Name FROM dbo.Companies WHERE Id = @id' @{ '@id' = $CompanyId }
    if ($company.Rows.Count -eq 0) { throw "Şirket bulunamadı: $CompanyId" }
    $companyName = [string]$company.Rows[0].Name

    $registry = Invoke-Sql $main 'SELECT DatabaseName, Status, ServerName FROM dbo.CompanyDatabases WHERE CompanyId = @id' @{ '@id' = $CompanyId }
    $status = $null
    if ($registry.Rows.Count -gt 0) {
        if (-not ($registry.Rows[0].ServerName -is [DBNull])) { throw 'Bu şirketin veritabanı başka sunucuda kayıtlı; bu araç yalnız ana sunucuda kurar.' }
        $status = [int]$registry.Rows[0].Status
        if ($DatabaseName -and $DatabaseName -ne $registry.Rows[0].DatabaseName) { throw "Şirket zaten '$($registry.Rows[0].DatabaseName)' veritabanına kayıtlı." }
        $DatabaseName = [string]$registry.Rows[0].DatabaseName
    }
    if (-not $DatabaseName) {
        # Türkçe harfler ASCII'ye: işaretler ayrılıp atılır, noktasız ı ayrıca çevrilir.
        $plain = $companyName.Replace([string][char]0x131, 'i').Normalize([Text.NormalizationForm]::FormD)
        $slug = -join ($plain.ToCharArray() | Where-Object { [Globalization.CharUnicodeInfo]::GetUnicodeCategory($_) -ne 'NonSpacingMark' })
        $slug = ($slug -replace '[^A-Za-z0-9]', '')
        if ($slug.Length -gt 24) { $slug = $slug.Substring(0, 24) }
        $DatabaseName = 'BgzFirma_{0}_{1}' -f $slug, $CompanyId.ToString('N').Substring(0, 8)
    }
    if ($DatabaseName -notmatch '^[A-Za-z0-9_]{1,100}$') { throw "Geçersiz veritabanı adı: $DatabaseName" }
    if ($RefreshData -and $status -ne $null -and $status -ne 0) { throw 'Veritabanı aktif (ya da durdurulmuş); verisi yenilenmez.' }

    Write-Output "Şirket: $companyName  ->  $DatabaseName"

    # ── 1. Veritabanı ─────────────────────────────────────────────────────────
    if ((Invoke-Sql $main 'SELECT DB_ID(@n) AS Id' @{ '@n' = $DatabaseName }).Rows[0].Id -is [DBNull]) {
        [void](Invoke-Sql $main "CREATE DATABASE [$DatabaseName]")
        [void](Invoke-Sql $main "ALTER DATABASE [$DatabaseName] SET RECOVERY SIMPLE")
        [void](Invoke-Sql $main "ALTER DATABASE [$DatabaseName] SET READ_COMMITTED_SNAPSHOT ON")
        Write-Output 'Veritabanı açıldı.'
    } else { Write-Output 'Veritabanı zaten var.' }

    # Rehber satırı baştan yazılır (durum 0): yarıda kalan kurulum görünür olsun.
    [void](Invoke-Sql $main @"
IF NOT EXISTS (SELECT 1 FROM dbo.CompanyDatabases WHERE CompanyId = @id)
    INSERT INTO dbo.CompanyDatabases (CompanyId, DatabaseName, Status, Note) VALUES (@id, @db, 0, @note);
"@ @{ '@id' = $CompanyId; '@db' = $DatabaseName; '@note' = $companyName })

    $tenant = Open-Sql $DatabaseName
    try {
        # ── 2. Şema ───────────────────────────────────────────────────────────
        $existing = @((Invoke-Sql $tenant 'SELECT name FROM sys.tables').Rows | ForEach-Object { $_.name })
        [void][Reflection.Assembly]::LoadWithPartialName('Microsoft.SqlServer.Smo')
        [void][Reflection.Assembly]::LoadWithPartialName('Microsoft.SqlServer.ConnectionInfo')
        $smoConnection = New-Object Microsoft.SqlServer.Management.Common.ServerConnection $main
        $smoServer = New-Object Microsoft.SqlServer.Management.Smo.Server $smoConnection
        $smoServer.SetDefaultInitFields([Microsoft.SqlServer.Management.Smo.Table], 'Name', 'Schema', 'IsSystemObject')
        $smoDb = $smoServer.Databases[$MainDb]

        $tables = @($smoDb.Tables | Where-Object { $_.Schema -eq 'dbo' -and -not $_.IsSystemObject -and (Test-TenantTable $_.Name) })
        $tableNames = $tables | ForEach-Object { $_.Name }
        $missing = @($tables | Where-Object { $existing -notcontains (ConvertTo-FirmName $_.Name) })
        # Firma veritabanındaki ad -> ana veritabanındaki ad (veri kopyasında kaynak tablo).
        $mainNameOf = @{}
        foreach ($name in $tableNames) { $mainNameOf[(ConvertTo-FirmName $name)] = $name }

        if ($missing.Count -gt 0) {
            $options = New-Object Microsoft.SqlServer.Management.Smo.ScriptingOptions
            $options.SchemaQualify = $true; $options.NoFileGroup = $true; $options.NoCollation = $true
            $options.DriPrimaryKey = $true; $options.DriUniqueKeys = $true; $options.DriChecks = $true; $options.DriDefaults = $true
            $options.DriForeignKeys = $false; $options.Indexes = $true; $options.ClusteredIndexes = $true; $options.NonClusteredIndexes = $true
            $options.Triggers = $true; $options.AnsiPadding = $false; $options.IncludeHeaders = $false; $options.ExtendedProperties = $false

            foreach ($table in $missing) {
                foreach ($statement in $table.Script($options)) { [void](Invoke-Sql $tenant (ConvertTo-FirmName $statement)) }
            }
            Write-Output "Tablo kuruldu: $($missing.Count)"

            # Yabancı anahtarlar: yalnız firma veritabanında bulunan tablolara gidenler.
            $fkOptions = New-Object Microsoft.SqlServer.Management.Smo.ScriptingOptions
            $fkOptions.SchemaQualify = $true; $fkOptions.DriForeignKeys = $true
            $created = 0; $skipped = 0
            foreach ($table in $missing) {
                foreach ($fk in $table.ForeignKeys) {
                    if ($tableNames -contains $fk.ReferencedTable) {
                        foreach ($statement in $fk.Script($fkOptions)) { [void](Invoke-Sql $tenant (ConvertTo-FirmName $statement)) }
                        $created++
                    } else { $skipped++ }
                }
            }
            Write-Output "Yabancı anahtar: $created kuruldu, $skipped kurulmadı (ana veritabanındaki tablolara gidenler)."
        } else { Write-Output 'Tablolar zaten kurulu.' }

        # Ana veritabanının tabloları: eş ad. Firma başka sunucuya taşınırsa bunların yerine kopya tablo gelir.
        foreach ($name in $MainTables) {
            [void](Invoke-Sql $tenant "IF OBJECT_ID(N'dbo.$name') IS NULL CREATE SYNONYM dbo.[$name] FOR [$MainDb].dbo.[$name]")
        }

        $viewOptions = New-Object Microsoft.SqlServer.Management.Smo.ScriptingOptions
        $viewOptions.SchemaQualify = $true; $viewOptions.IncludeHeaders = $false
        foreach ($view in @($smoDb.Views | Where-Object { $_.Schema -eq 'dbo' -and -not $_.IsSystemObject -and $_.Name -like 'Wms*' })) {
            $viewName = ConvertTo-FirmName $view.Name
            if ((Invoke-Sql $tenant 'SELECT OBJECT_ID(@n) AS Id' @{ '@n' = "dbo.$viewName" }).Rows[0].Id -is [DBNull]) {
                foreach ($statement in $view.Script($viewOptions)) {
                    if ($statement -notmatch '^\s*SET\s') { [void](Invoke-Sql $tenant (ConvertTo-FirmName $statement)) }
                }
                Write-Output "Görünüm kuruldu: $viewName"
            }
        }

        # ── 3. Veri ───────────────────────────────────────────────────────────
        $info = Invoke-Sql $tenant @"
SELECT t.name AS TableName,
       CASE WHEN EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = t.object_id AND c.name = 'CompanyId') THEN 1 ELSE 0 END AS HasCompany,
       STUFF((SELECT ',' + QUOTENAME(c.name) FROM sys.columns c
              WHERE c.object_id = t.object_id AND c.is_computed = 0 AND c.system_type_id <> 189
              ORDER BY c.column_id FOR XML PATH('')), 1, 1, '') AS Cols,
       (SELECT COUNT(*) FROM sys.identity_columns i WHERE i.object_id = t.object_id) AS HasIdentity
FROM sys.tables t ORDER BY t.name
"@
        # CompanyId'siz tablonun şirketli bir tabloya yabancı anahtarı varsa belge alt satırıdır: üst kaydın şirketine göre kopyalanır.
        $parents = Invoke-Sql $tenant @"
SELECT p.name AS ChildTable, r.name AS ParentTable, fk.object_id AS FkId,
       STUFF((SELECT ' AND s.' + QUOTENAME(pc.name) + ' = p.' + QUOTENAME(rc.name)
              FROM sys.foreign_key_columns k
              JOIN sys.columns pc ON pc.object_id = k.parent_object_id AND pc.column_id = k.parent_column_id
              JOIN sys.columns rc ON rc.object_id = k.referenced_object_id AND rc.column_id = k.referenced_column_id
              WHERE k.constraint_object_id = fk.object_id FOR XML PATH('')), 1, 5, '') AS JoinOn
FROM sys.foreign_keys fk
JOIN sys.tables p ON p.object_id = fk.parent_object_id
JOIN sys.tables r ON r.object_id = fk.referenced_object_id
WHERE NOT EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = p.object_id AND c.name = 'CompanyId')
  AND EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = r.object_id AND c.name = 'CompanyId')
ORDER BY p.name, fk.object_id
"@
        $parentOf = @{}
        foreach ($row in $parents.Rows) { if (-not $parentOf.ContainsKey($row.ChildTable)) { $parentOf[$row.ChildTable] = $row } }

        $hasData = [int](Invoke-Sql $tenant 'SELECT COUNT(*) AS N FROM dbo.Country').Rows[0].N -gt 0
        if ($RefreshData -or -not $hasData) {
            [void](Invoke-Sql $tenant "EXEC sp_MSforeachtable @command1 = 'ALTER TABLE ? NOCHECK CONSTRAINT ALL'")
            try {
                if ($hasData) {
                    foreach ($row in $info.Rows) { [void](Invoke-Sql $tenant "DELETE FROM dbo.[$($row.TableName)]") }
                    Write-Output 'Eski veri silindi.'
                }
                $shared = 0; $own = 0
                foreach ($row in $info.Rows) {
                    $name = [string]$row.TableName; $cols = [string]$row.Cols
                    if (-not $mainNameOf.ContainsKey($name)) { throw "Firma veritabanındaki '$name' tablosunun ana veritabanında karşılığı yok." }
                    $mainName = $mainNameOf[$name]
                    if ([int]$row.HasCompany -eq 1) {
                        $where = 'WHERE s.CompanyId = @id'
                        if ($mainName -eq 'WmsCodeSequences') {
                            $where += " AND s.SequenceCode NOT IN ('" + ($OrderTrackingSequenceCodes -join "','") + "')"
                        }
                    }
                    elseif ($parentOf.ContainsKey($name)) {
                        $p = $parentOf[$name]
                        $where = "WHERE EXISTS (SELECT 1 FROM [$MainDb].dbo.[$($mainNameOf[[string]$p.ParentTable])] p WHERE $($p.JoinOn) AND p.CompanyId = @id)"
                    }
                    else { $where = '' }
                    $selectCols = ($cols -split ',' | ForEach-Object { "s.$_" }) -join ','
                    $sql = "INSERT INTO dbo.[$name] ($cols) SELECT $selectCols FROM [$MainDb].dbo.[$mainName] s $where; SELECT @@ROWCOUNT AS N;"
                    if ([int]$row.HasIdentity -gt 0) { $sql = "SET IDENTITY_INSERT dbo.[$name] ON; $sql SET IDENTITY_INSERT dbo.[$name] OFF;" }
                    $n = [long](Invoke-Sql $tenant $sql @{ '@id' = $CompanyId }).Rows[0].N
                    if ($where) { $own += $n } else { $shared += $n }
                }
                Write-Output "Kopyalandı: ortak tanım $shared satır, şirketin kaydı $own satır."
            }
            finally {
                [void](Invoke-Sql $tenant "EXEC sp_MSforeachtable @command1 = 'ALTER TABLE ? WITH CHECK CHECK CONSTRAINT ALL'")
            }
            Write-Output 'Yabancı anahtarlar veriyle doğrulandı.'
        } else { Write-Output 'Veri zaten var (yenilemek için -RefreshData).' }

        $counts = Invoke-Sql $tenant "SELECT (SELECT COUNT(*) FROM sys.tables) AS Tables, (SELECT COUNT(*) FROM sys.foreign_keys) AS ForeignKeys, (SELECT COUNT(*) FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id WHERE i.index_id > 0) AS Indexes, (SELECT COUNT(*) FROM sys.views) AS Views, (SELECT COUNT(*) FROM sys.synonyms) AS Synonyms"
        $counts | Format-Table -AutoSize | Out-String | Write-Output
    }
    finally { $tenant.Close() }

    # ── 4. Rehber ─────────────────────────────────────────────────────────────
    if ($Activate) {
        [void](Invoke-Sql $main 'UPDATE dbo.CompanyDatabases SET Status = 1, ActivatedDate = SYSUTCDATETIME(), UpdatedDate = SYSUTCDATETIME() WHERE CompanyId = @id' @{ '@id' = $CompanyId })
        Write-Output 'Durum: 1 Aktif. API en geç bir dakika içinde bu veritabanını kullanır.'
    } else {
        Write-Output 'Durum değişmedi (0 Hazırlanıyor ise API bu veritabanını henüz kullanmaz; şirkette WMS kapalıdır).'
    }
}
finally { $main.Close() }
