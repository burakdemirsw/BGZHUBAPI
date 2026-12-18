<#
    Bir şirket için firma veritabanı kurar.

    Ne yapar:
      1. Veritabanını açar (yoksa): SIMPLE kurtarma modeli, okuma yazmayı beklemez (READ_COMMITTED_SNAPSHOT).
      2. WMS yapısını şablon veritabanından (BgzFirma_Sablon, New-TemplateDatabase.ps1) kurar: tablolar, anahtarlar,
         indeksler, görünümler. Adlar "Wms" öneksizdir (WmsItems -> Items); API'de aynı kural WmsFirmTableNames'tedir.
         Users / Companies / ExtensionDefinitions firma veritabanında ana veritabanına bakan eş adlardır (synonym); bunlara
         giden yabancı anahtar kurulmaz.
      3. Ortak tanımları (CompanyId'siz tablolar) şablondan kopyalar. Şirketin kaydı kopyalanmaz: ana veritabanında WMS
         verisi yoktur, yeni firma veritabanı boş başlar.
      4. dbo.CompanyDatabases'e satırı yazar (durum: 0 Hazırlanıyor). API veritabanını ancak durum 1 olunca kullanır
         (-Activate ile ya da elle); o zamana kadar şirkette WMS kapalıdır.

    Tekrar çalıştırılabilir: var olan veritabanı / tablo yeniden kurulmaz, eksik olan kurulur.
    Bağlantı bilgisi API'nin appsettings.json dosyasından okunur, ekrana yazılmaz.

    Örnek:
      .\New-CompanyDatabase.ps1 -CompanyId aca432f9-ec4b-41ad-87ef-22c946769bdf
      .\New-CompanyDatabase.ps1 -CompanyId aca432f9-... -Activate
#>
param(
    [Parameter(Mandatory)][guid]$CompanyId,
    [string]$DatabaseName,
    [switch]$Activate,
    [string]$Template,
    [string]$SettingsPath,
    [string[]]$Servers = @('192.168.2.38,1433', '195.175.214.66,1445')
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
. (Join-Path $PSScriptRoot 'CompanyDb.Common.ps1')
# PowerShell 5.1'de zorunlu parametreli betikte $PSScriptRoot varsayılan değerde boştur; yol burada kurulur.
if (-not $SettingsPath) { $SettingsPath = Join-Path $PSScriptRoot '..\..\Presentation\Api\appsettings.json' }
if (-not $Template) { $Template = $TemplateDatabase }

$MainDb = Initialize-CompanyDbConnection $SettingsPath $Servers
$main = Open-Sql $MainDb
Write-Output "Ana veritabanı: $MainDb ($($main.DataSource))"

try {
    if ((Invoke-Sql $main "SELECT OBJECT_ID(N'dbo.CompanyDatabases', N'U') AS Id").Rows[0].Id -is [DBNull]) {
        throw 'dbo.CompanyDatabases yok. Önce Migrations/2026-12-15/AddCompanyDatabases.sql çalıştırılmalı.'
    }
    if ((Invoke-Sql $main 'SELECT DB_ID(@n) AS Id' @{ '@n' = $Template }).Rows[0].Id -is [DBNull]) {
        throw "Şablon veritabanı yok: $Template. Önce New-TemplateDatabase.ps1 çalıştırılmalı."
    }

    $company = Invoke-Sql $main 'SELECT Name FROM dbo.Companies WHERE Id = @id' @{ '@id' = $CompanyId }
    if ($company.Rows.Count -eq 0) { throw "Şirket bulunamadı: $CompanyId" }
    $companyName = [string]$company.Rows[0].Name

    $registry = Invoke-Sql $main 'SELECT DatabaseName, Status, ServerName FROM dbo.CompanyDatabases WHERE CompanyId = @id' @{ '@id' = $CompanyId }
    if ($registry.Rows.Count -gt 0) {
        if (-not ($registry.Rows[0].ServerName -is [DBNull])) { throw 'Bu şirketin veritabanı başka sunucuda kayıtlı; bu araç yalnız ana sunucuda kurar.' }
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
    Test-FirmDatabaseName $DatabaseName
    if ($DatabaseName -eq $Template) { throw 'Şablon veritabanı bir şirkete verilemez.' }

    Write-Output "Şirket: $companyName  ->  $DatabaseName"

    # ── 1. Veritabanı ─────────────────────────────────────────────────────────
    New-FirmDatabase $main $DatabaseName

    # Rehber satırı baştan yazılır (durum 0): yarıda kalan kurulum görünür olsun.
    [void](Invoke-Sql $main @"
IF NOT EXISTS (SELECT 1 FROM dbo.CompanyDatabases WHERE CompanyId = @id)
    INSERT INTO dbo.CompanyDatabases (CompanyId, DatabaseName, Status, Note) VALUES (@id, @db, 0, @note);
"@ @{ '@id' = $CompanyId; '@db' = $DatabaseName; '@note' = $companyName })

    $tenant = Open-Sql $DatabaseName
    try {
        # ── 2. Yapı ve 3. ortak tanımlar (şablondan) ─────────────────────────
        Copy-FirmSchema $main $MainDb $Template $tenant
        Copy-SharedData $tenant $Template
        Write-Output (Get-FirmDatabaseSummary $tenant)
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
