<#
    Bir WMS göç scriptini kayıtlı bütün firma veritabanlarına ve şablon veritabanına (BgzFirma_Sablon) basar.

    Ana veritabanına (BgzHub) basılmaz: orada WMS tablosu yoktur, yalnız Sipariş Takip & İade'nin tabloları durur (onların
    scriptleri ana veritabanına elle basılır; Sipariş Takip tablosuna dokunan script burada reddedilir). Şablon da firma
    veritabanı gibi güncellenir; yeni firma veritabanı ondan kurulur (New-CompanyDatabase.ps1).

    Script dbo.Wms* adlarıyla yazılır (CreateWmsDatabase.sql ve üreteçlerle aynı adlar). Basılırken adlardaki "Wms" öneki atılır
    (WmsItems -> Items; API'de WmsFirmTableNames) ve "USE ..." satırları çıkarılır. Script idempotent olmalıdır (IF NOT EXISTS,
    CREATE OR ALTER): ikinci kez basılabilir.

    Her veritabanı kendi işleminde (transaction) çalışır: bir bölüm hata verirse o veritabanında hiçbir değişiklik kalmaz ve sonraki
    veritabanına geçilmez. Bağlantı bilgisi API'nin appsettings.json dosyasından okunur, ekrana yazılmaz.

    Örnek:
      .\Update-CompanyDatabases.ps1 -ScriptPath ..\..\Infrastructure\Persistance\Migrations\Wms\2026-12-17\AddNebimDocumentFlow.sql
      .\Update-CompanyDatabases.ps1 -ScriptPath <script> -WhatIf          # yalnız nereye basılacağını yazar
    -FirmsOnly eski addır, etkisi yoktur (araç artık hep yalnız firma veritabanlarına ve şablona basar).
#>
param(
    [Parameter(Mandatory)][string]$ScriptPath,
    [switch]$FirmsOnly,
    [switch]$WhatIf,
    [string]$SettingsPath,
    [string[]]$Servers = @('192.168.2.38,1433', '195.175.214.66,1445')
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
# PowerShell 5.1'de zorunlu parametreli betikte $PSScriptRoot varsayılan değerde boştur; yol burada kurulur.
if (-not $SettingsPath) { $SettingsPath = Join-Path $PSScriptRoot '..\..\Presentation\Api\appsettings.json' }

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
        $b['TrustServerCertificate'] = $true; $b['Connect Timeout'] = 8; $b['Application Name'] = 'company-db-update'
        try { $c = New-Object System.Data.SqlClient.SqlConnection $b.ConnectionString; $c.Open(); return $c } catch { }
    }
    throw "Sunucuya bağlanılamadı ($database)."
}

# Script "GO" satırlarından bölünür; "USE ..." satırları atılır (bağlantı zaten doğru veritabanındadır).
function Split-Batches([string]$sql) {
    $sql = [regex]::Replace($sql, '(?im)^\s*USE\s+\[?\w+\]?\s*;?\s*$', '')
    @([regex]::Split($sql, '(?im)^\s*GO\s*$') | Where-Object { $_.Trim() })
}

function Invoke-Script($connection, [string[]]$batches) {
    $transaction = $connection.BeginTransaction()
    $index = 0
    try {
        foreach ($batch in $batches) {
            $index++
            $command = $connection.CreateCommand()
            $command.Transaction = $transaction; $command.CommandText = $batch; $command.CommandTimeout = 600
            [void]$command.ExecuteNonQuery()
        }
        $transaction.Commit()
    } catch {
        $e = $_.Exception; while ($e.InnerException) { $e = $e.InnerException }
        try { $transaction.Rollback() } catch { }
        throw "Bölüm $index / $($batches.Count) hata verdi, bu veritabanındaki değişiklik geri alındı: $($e.Message)"
    }
}

function Get-Summary($connection) {
    $command = $connection.CreateCommand()
    $command.CommandText = "SELECT CONCAT((SELECT COUNT(*) FROM sys.tables), ' tablo, ', (SELECT COUNT(*) FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id), ' kolon, ', (SELECT COUNT(*) FROM sys.foreign_keys), ' yabancı anahtar, ', (SELECT COUNT(*) FROM sys.views), ' görünüm')"
    [string]$command.ExecuteScalar()
}

# ── Script ve hedefler ─────────────────────────────────────────────────────────
$path = (Resolve-Path $ScriptPath).Path
$sql = [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)
# Sipariş Takip & İade ayrı bir uygulamadır: tabloları ana veritabanındadır, firma veritabanına girmez.
$orderTracking = [regex]::Match($sql, '(?<![A-Za-z0-9])Wms(ReturnClaim|OrderTracking|BeforeReturn|AfterReturn|OrderShipment)[A-Za-z]*')
if ($orderTracking.Success) {
    throw "Script Sipariş Takip & İade tablosuna dokunuyor ($($orderTracking.Value)); o tablolar firma veritabanına girmez, script ana veritabanına elle basılır."
}
$firmBatches = Split-Batches (ConvertTo-FirmName $sql)
if ($FirmsOnly) { Write-Host '-FirmsOnly eski addır: araç artık hep yalnız firma veritabanlarına ve şablona basar.' }
$TemplateDatabase = 'BgzFirma_Sablon'

$main = Open-Sql $MainDb
try {
    $command = $main.CreateCommand()
    $command.CommandText = "SELECT OBJECT_ID(N'dbo.CompanyDatabases', N'U')"
    if ($command.ExecuteScalar() -is [DBNull]) { throw 'dbo.CompanyDatabases yok. Önce Migrations/2026-12-15/AddCompanyDatabases.sql çalıştırılmalı.' }
    # Şablon da firma veritabanı gibi güncellenir (rehberde yoktur, durumu "şablon" yazılır); yeni firma ondan kurulur.
    $command.CommandText = @"
SELECT d.DatabaseName, d.ServerName, CAST(d.Status AS nvarchar(10)) AS Status, CAST(IIF(DB_ID(d.DatabaseName) IS NULL, 0, 1) AS bit) AS DbExists
FROM dbo.CompanyDatabases d
UNION ALL
SELECT N'$TemplateDatabase', NULL, N'şablon', CAST(IIF(DB_ID(N'$TemplateDatabase') IS NULL, 0, 1) AS bit)
WHERE NOT EXISTS (SELECT 1 FROM dbo.CompanyDatabases WHERE DatabaseName = N'$TemplateDatabase')
ORDER BY 1
"@
    $firms = New-Object System.Data.DataTable
    $reader = $command.ExecuteReader(); try { $firms.Load($reader) } finally { $reader.Close() }
    if (-not @($firms.Rows | Where-Object { $_.DatabaseName -eq $TemplateDatabase -and $_.DbExists }).Count) {
        throw "Şablon veritabanı yok: $TemplateDatabase. Önce New-TemplateDatabase.ps1 çalıştırılmalı (yeni firma ondan kurulur)."
    }

    Write-Host "Script : $(Split-Path $path -Leaf) ($($firmBatches.Count) bölüm)"
} finally { $main.Close() }

foreach ($firm in $firms.Rows) {
    $name = [string]$firm.DatabaseName
    if (-not [string]::IsNullOrWhiteSpace([string]$firm.ServerName)) { Write-Host "  $name : atlandı (başka sunucuda; bu araç yalnız ana sunucudaki veritabanlarına basar)"; continue }
    if (-not $firm.DbExists) { Write-Host "  $name : atlandı (veritabanı yok)"; continue }
    if ($WhatIf) { Write-Host "  $name : basılacak (durum $($firm.Status))"; continue }
    $tenant = Open-Sql $name
    try {
        Write-Host "  $name önce : $(Get-Summary $tenant)"
        Invoke-Script $tenant $firmBatches
        Write-Host "  $name sonra: $(Get-Summary $tenant)"
    } finally { $tenant.Close() }
}
