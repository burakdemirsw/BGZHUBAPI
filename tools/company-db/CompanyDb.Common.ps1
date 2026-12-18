<#
    tools/company-db araçlarının ortak parçaları. Araç bunu nokta ile yükler:
      . (Join-Path $PSScriptRoot 'CompanyDb.Common.ps1')

    Firma veritabanı şablondan kurulur. Şablon veritabanı (BgzFirma_Sablon) firma veritabanlarıyla aynı yapıdadır (öneksiz
    adlar), yalnız ortak tanımları (CompanyId'siz tablolar: il, ilçe, para birimi, işlem kodları…) taşır; hiçbir şirketin
    kaydını taşımaz ve rehberde (dbo.CompanyDatabases) yoktur, API onu kullanmaz. WMS göç scriptleri firma veritabanlarına ve
    şablona basılır (Update-CompanyDatabases.ps1); ana veritabanına (BgzHub) basılmaz.

    Bağlantı bilgisi API'nin appsettings.json dosyasından okunur, ekrana yazılmaz.
#>

$TemplateDatabase = 'BgzFirma_Sablon'
# Firma veritabanında ana veritabanına bakan eş adlar (synonym). Firma başka sunucuya taşınırsa bunların yerine kopya tablo gelir.
$MainTables = @('Users', 'Companies', 'ExtensionDefinitions')
# Sipariş Takip & İade ayrı bir uygulamadır (Ticimax): hiçbir tablosu firma veritabanına ya da şablona girmez.
$OrderTrackingTablePattern = '^(Wms)?(ReturnClaim|OrderTracking|BeforeReturn|AfterReturn|OrderShipment)'

function Initialize-CompanyDbConnection([string]$SettingsPath, [string[]]$Servers) {
    $line = Get-Content $SettingsPath -Encoding UTF8 |
        Where-Object { $_ -match '"DefaultConnection"\s*:' -and $_ -notmatch '^\s*//' } | Select-Object -First 1
    if (-not $line) { throw 'DefaultConnection bulunamadı.' }
    $raw = [regex]::Match($line, '"DefaultConnection"\s*:\s*"((?:[^"\\]|\\.)*)"').Groups[1].Value -replace '\\\\', '\'
    $script:CompanyDbSource = New-Object System.Data.SqlClient.SqlConnectionStringBuilder $raw
    $script:CompanyDbServers = $Servers
    return [string]$script:CompanyDbSource['Initial Catalog']
}

function Open-Sql([string]$database) {
    foreach ($server in $script:CompanyDbServers) {
        $b = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
        $b['Data Source'] = $server; $b['Initial Catalog'] = $database
        $b['User ID'] = $script:CompanyDbSource['User ID']; $b['Password'] = $script:CompanyDbSource['Password']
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

function Test-FirmDatabaseName([string]$name) {
    if ($name -notmatch '^BgzFirma_[A-Za-z0-9_]{1,90}$') { throw "Geçersiz firma veritabanı adı: $name (BgzFirma_ ile başlamalı)." }
}

# Veritabanını açar (yoksa): SIMPLE kurtarma modeli, okuma yazmayı beklemez (READ_COMMITTED_SNAPSHOT).
function New-FirmDatabase($main, [string]$name) {
    Test-FirmDatabaseName $name
    if ((Invoke-Sql $main 'SELECT DB_ID(@n) AS Id' @{ '@n' = $name }).Rows[0].Id -is [DBNull]) {
        [void](Invoke-Sql $main "CREATE DATABASE [$name]")
        [void](Invoke-Sql $main "ALTER DATABASE [$name] SET RECOVERY SIMPLE")
        [void](Invoke-Sql $main "ALTER DATABASE [$name] SET READ_COMMITTED_SNAPSHOT ON")
        Write-Output "Veritabanı açıldı: $name"
    } else { Write-Output "Veritabanı zaten var: $name" }
}

# Kaynaktaki (şablon ya da bir firma veritabanı, öneksiz adlar) yapıyı hedefte eksik olan kadar kurar: tablolar, anahtarlar,
# indeksler, kısıtlar, yabancı anahtarlar, görünümler; ana veritabanına bakan eş adlar. Var olan tabloya dokunmaz.
function Copy-FirmSchema($main, [string]$MainDb, [string]$SourceDb, $target) {
    Test-FirmDatabaseName $SourceDb
    $existing = @((Invoke-Sql $target 'SELECT name FROM sys.tables').Rows | ForEach-Object { $_.name })
    [void][Reflection.Assembly]::LoadWithPartialName('Microsoft.SqlServer.Smo')
    [void][Reflection.Assembly]::LoadWithPartialName('Microsoft.SqlServer.ConnectionInfo')
    $smoConnection = New-Object Microsoft.SqlServer.Management.Common.ServerConnection $main
    $smoServer = New-Object Microsoft.SqlServer.Management.Smo.Server $smoConnection
    $smoServer.SetDefaultInitFields([Microsoft.SqlServer.Management.Smo.Table], 'Name', 'Schema', 'IsSystemObject')
    $smoDb = $smoServer.Databases[$SourceDb]
    if (-not $smoDb) { throw "Kaynak veritabanı bulunamadı: $SourceDb" }

    $tables = @($smoDb.Tables | Where-Object { $_.Schema -eq 'dbo' -and -not $_.IsSystemObject })
    if ($tables.Count -eq 0) { throw "Kaynakta tablo yok: $SourceDb" }
    $bad = @($tables | Where-Object { $_.Name -cmatch '^Wms[A-Z]' -or $_.Name -match $OrderTrackingTablePattern })
    if ($bad.Count) { throw "Kaynak firma veritabanı ya da şablon olmalı: '$($bad[0].Name)' tablosu firma veritabanında bulunmaz." }
    $tableNames = $tables | ForEach-Object { $_.Name }
    $missing = @($tables | Where-Object { $existing -notcontains $_.Name })

    if ($missing.Count -gt 0) {
        $options = New-Object Microsoft.SqlServer.Management.Smo.ScriptingOptions
        $options.SchemaQualify = $true; $options.NoFileGroup = $true; $options.NoCollation = $true
        $options.DriPrimaryKey = $true; $options.DriUniqueKeys = $true; $options.DriChecks = $true; $options.DriDefaults = $true
        $options.DriForeignKeys = $false; $options.Indexes = $true; $options.ClusteredIndexes = $true; $options.NonClusteredIndexes = $true
        $options.Triggers = $true; $options.AnsiPadding = $false; $options.IncludeHeaders = $false; $options.ExtendedProperties = $false
        foreach ($table in $missing) {
            foreach ($statement in $table.Script($options)) { [void](Invoke-Sql $target $statement) }
        }
        Write-Output "Tablo kuruldu: $($missing.Count)"

        $fkOptions = New-Object Microsoft.SqlServer.Management.Smo.ScriptingOptions
        $fkOptions.SchemaQualify = $true; $fkOptions.DriForeignKeys = $true
        $created = 0
        foreach ($table in $missing) {
            foreach ($fk in $table.ForeignKeys) {
                if ($tableNames -contains $fk.ReferencedTable) {
                    foreach ($statement in $fk.Script($fkOptions)) { [void](Invoke-Sql $target $statement) }
                    $created++
                }
            }
        }
        Write-Output "Yabancı anahtar kuruldu: $created"
    } else { Write-Output 'Tablolar zaten kurulu.' }

    foreach ($name in $MainTables) {
        [void](Invoke-Sql $target "IF OBJECT_ID(N'dbo.$name') IS NULL CREATE SYNONYM dbo.[$name] FOR [$MainDb].dbo.[$name]")
    }

    # Görünüm başka bir görünüme dayanıyorsa önce o kurulmalı: kurulamayan sona bırakılıp yeniden denenir.
    $viewOptions = New-Object Microsoft.SqlServer.Management.Smo.ScriptingOptions
    $viewOptions.SchemaQualify = $true; $viewOptions.IncludeHeaders = $false
    $pending = @($smoDb.Views | Where-Object { $_.Schema -eq 'dbo' -and -not $_.IsSystemObject } | Where-Object {
        (Invoke-Sql $target 'SELECT OBJECT_ID(@n) AS Id' @{ '@n' = "dbo.$($_.Name)" }).Rows[0].Id -is [DBNull] })
    for ($round = 0; $pending.Count -gt 0 -and $round -lt 5; $round++) {
        $failed = @()
        foreach ($view in $pending) {
            try {
                foreach ($statement in $view.Script($viewOptions)) {
                    if ($statement -notmatch '^\s*SET\s') { [void](Invoke-Sql $target $statement) }
                }
                Write-Output "Görünüm kuruldu: $($view.Name)"
            } catch { $failed += $view; $lastError = $_.Exception.Message }
        }
        $pending = $failed
    }
    if ($pending.Count -gt 0) { throw "Görünüm kurulamadı: $($pending[0].Name) ($lastError)" }
}

# Ortak tanımları (CompanyId'siz ve belge alt satırı olmayan tablolar) kaynaktan hedefe kopyalar; yalnız hedefte boş olan
# tablolar doldurulur. Belge alt satırı: CompanyId'si yok ama şirketli bir tabloya yabancı anahtarı var (şirketi üst belgeden gelir).
function Copy-SharedData($target, [string]$SourceDb) {
    Test-FirmDatabaseName $SourceDb
    $info = Invoke-Sql $target @"
SELECT t.name AS TableName,
       STUFF((SELECT ',' + QUOTENAME(c.name) FROM sys.columns c
              WHERE c.object_id = t.object_id AND c.is_computed = 0 AND c.system_type_id <> 189
              ORDER BY c.column_id FOR XML PATH('')), 1, 1, '') AS Cols,
       (SELECT COUNT(*) FROM sys.identity_columns i WHERE i.object_id = t.object_id) AS HasIdentity,
       (SELECT SUM(p.rows) FROM sys.partitions p WHERE p.object_id = t.object_id AND p.index_id IN (0, 1)) AS RowCnt
FROM sys.tables t
WHERE NOT EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = t.object_id AND c.name = 'CompanyId')
  AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys fk
                  JOIN sys.columns rc ON rc.object_id = fk.referenced_object_id AND rc.name = 'CompanyId'
                  WHERE fk.parent_object_id = t.object_id)
ORDER BY t.name
"@
    $empty = @($info.Rows | Where-Object { [long]$_.RowCnt -eq 0 })
    if ($empty.Count -eq 0) { Write-Output "Ortak tanımlar zaten dolu ($($info.Rows.Count) tablo)."; return }

    [void](Invoke-Sql $target "EXEC sp_MSforeachtable @command1 = 'ALTER TABLE ? NOCHECK CONSTRAINT ALL'")
    try {
        $copied = 0
        foreach ($row in $empty) {
            $name = [string]$row.TableName; $cols = [string]$row.Cols
            $selectCols = ($cols -split ',' | ForEach-Object { "s.$_" }) -join ','
            $sql = "INSERT INTO dbo.[$name] ($cols) SELECT $selectCols FROM [$SourceDb].dbo.[$name] s; SELECT @@ROWCOUNT AS N;"
            if ([int]$row.HasIdentity -gt 0) { $sql = "SET IDENTITY_INSERT dbo.[$name] ON; $sql SET IDENTITY_INSERT dbo.[$name] OFF;" }
            $copied += [long](Invoke-Sql $target $sql).Rows[0].N
        }
        Write-Output "Ortak tanım kopyalandı: $($empty.Count) tablo, $copied satır."
    }
    finally {
        [void](Invoke-Sql $target "EXEC sp_MSforeachtable @command1 = 'ALTER TABLE ? WITH CHECK CHECK CONSTRAINT ALL'")
    }
    Write-Output 'Yabancı anahtarlar veriyle doğrulandı.'
}

function Get-FirmDatabaseSummary($connection) {
    $counts = Invoke-Sql $connection @"
SELECT (SELECT COUNT(*) FROM sys.tables) AS Tables, (SELECT COUNT(*) FROM sys.foreign_keys) AS ForeignKeys,
       (SELECT COUNT(*) FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id WHERE i.index_id > 0) AS Indexes,
       (SELECT COUNT(*) FROM sys.views) AS Views, (SELECT COUNT(*) FROM sys.synonyms) AS Synonyms
"@
    $counts | Format-Table -AutoSize | Out-String
}
