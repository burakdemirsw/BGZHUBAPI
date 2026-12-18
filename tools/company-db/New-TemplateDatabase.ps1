<#
    Firma veritabanlarının şablonunu (BgzFirma_Sablon) kurar: yapıyı ve ortak tanımları var olan bir firma veritabanından
    kopyalar, hiçbir şirketin kaydını kopyalamaz.

    Yeni firma veritabanı bu şablondan açılır (New-CompanyDatabase.ps1); WMS göç scriptleri firma veritabanlarıyla birlikte
    şablona da basılır (Update-CompanyDatabases.ps1), böylece şablon hep güncel kalır. Şablon rehbere (dbo.CompanyDatabases)
    yazılmaz, API onu kullanmaz.

    Tekrar çalıştırılabilir: var olan tabloya dokunulmaz; eksik tablo / görünüm kurulur, boş ortak tanım tablosu doldurulur.
    Bağlantı bilgisi API'nin appsettings.json dosyasından okunur, ekrana yazılmaz.

    Örnek:
      .\New-TemplateDatabase.ps1 -FromDatabase BgzFirma_EsraHelvaci_aca432f9
#>
param(
    [Parameter(Mandatory)][string]$FromDatabase,
    [string]$Name,
    [string]$SettingsPath,
    [string[]]$Servers = @('192.168.2.38,1433', '195.175.214.66,1445')
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
. (Join-Path $PSScriptRoot 'CompanyDb.Common.ps1')
# PowerShell 5.1'de zorunlu parametreli betikte $PSScriptRoot varsayılan değerde boştur; yol burada kurulur.
if (-not $SettingsPath) { $SettingsPath = Join-Path $PSScriptRoot '..\..\Presentation\Api\appsettings.json' }
if (-not $Name) { $Name = $TemplateDatabase }
Test-FirmDatabaseName $FromDatabase
Test-FirmDatabaseName $Name
if ($FromDatabase -eq $Name) { throw 'Kaynak ile şablon aynı veritabanı olamaz.' }

$MainDb = Initialize-CompanyDbConnection $SettingsPath $Servers
$main = Open-Sql $MainDb
Write-Output "Ana veritabanı: $MainDb ($($main.DataSource))"
try {
    if ((Invoke-Sql $main 'SELECT DB_ID(@n) AS Id' @{ '@n' = $FromDatabase }).Rows[0].Id -is [DBNull]) { throw "Kaynak veritabanı yok: $FromDatabase" }
    $registered = Invoke-Sql $main 'SELECT COUNT(*) AS N FROM dbo.CompanyDatabases WHERE DatabaseName = @n' @{ '@n' = $Name }
    if ([int]$registered.Rows[0].N -gt 0) { throw "'$Name' bir şirketin veritabanı olarak rehberde kayıtlı; şablon olamaz." }

    Write-Output "Şablon: $FromDatabase  ->  $Name"
    New-FirmDatabase $main $Name
    $target = Open-Sql $Name
    try {
        Copy-FirmSchema $main $MainDb $FromDatabase $target
        Copy-SharedData $target $FromDatabase

        # Şablonda hiçbir şirketin kaydı bulunmaz: CompanyId'li tablolar boş olmalı.
        $own = Invoke-Sql $target @"
SELECT ISNULL(SUM(p.rows), 0) AS N FROM sys.tables t
JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = t.object_id AND c.name = 'CompanyId')
"@
        if ([long]$own.Rows[0].N -gt 0) { throw "Şablonda şirket kaydı var ($($own.Rows[0].N) satır); şablon yalnız ortak tanım taşır." }
        Write-Output (Get-FirmDatabaseSummary $target)
    }
    finally { $target.Close() }
}
finally { $main.Close() }
