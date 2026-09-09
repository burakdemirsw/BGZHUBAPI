# Sprint 6: SocialMedia + Integration + Customer kod temizliği
$dirsToDelete = @(
	'Core\Domain\Entities\Integration',
	'Core\Domain\Entities\SocialMedia',
	'Core\Application\DTOs\SocialMedia',
	'Core\Application\DTOs\Integration',
	'Core\Application\DTOs\IntegrationUser',
	'Core\Application\DTOs\IntegrationConnection',
	'Core\Application\DTOs\IntegrationConnectionType',
	'Core\Application\DTOs\IntegrationCustomer',
	'Core\Application\DTOs\IntegrationProperty',
	'Core\Application\DTOs\IntegrationType',
	'Core\Application\DTOs\UserSocialMediaAccount',
	'Core\Application\DTOs\UserIntegrationUserSocialMediaAccount',
	'Core\Application\Repositories\SocialMedia',
	'Core\Application\Repositories\Integration',
	'Core\Application\Repositories\Instagram',
	'Core\Application\Services\SocialMedia',
	'Core\Application\Services\Integration',
	'Core\Application\Services\Instagram',
	'Core\Application\Services\Customer',
	'Core\Application\Services\Order',
	'Core\Application\Services\Product',
	'Infrastructure\Persistance\Concretes\Services\Integration',
	'Infrastructure\Persistance\Concretes\Services\SocialMedia',
	'Infrastructure\Persistance\Concretes\Services\Instagram',
	'Infrastructure\Persistance\Concretes\Services\E-Commerce',
	'Infrastructure\Persistance\Concretes\Services\Product',
	'Infrastructure\Persistance\Concretes\Services\Order',
	'Infrastructure\Persistance\Concretes\Services\Customer',
	'Infrastructure\Persistance\Concretes\Services\Webhook',
	'Presentation\Api\Controllers\Instagram',
	'Presentation\Api\Controllers\Webhook'
)
foreach ($d in $dirsToDelete) { if (Test-Path $d) { Remove-Item -Recurse -Force $d; Write-Host "DIR: $d" } }

$filesToDelete = @(
	'Presentation\Api\Controllers\Communication\SocialMediaController.cs',
	'Presentation\Api\Hubs\ChatHub.cs',
	'Core\Domain\Entities\SocialMediaAccount.cs',
	'Core\Domain\Entities\UserSocialMediaAccount.cs',
	'Core\Domain\Entities\UserSocialMediaAccountProperty.cs',
	'Core\Domain\Entities\UserIntegrationUserSocialMediaAccount.cs',
	'Core\Domain\Entities\Integration.cs',
	'Core\Domain\Entities\IntegrationUser.cs',
	'Core\Domain\Entities\IntegrationProperty.cs',
	'Core\Domain\Entities\IntegrationType.cs',
	'Core\Domain\Entities\IntegrationConnection.cs',
	'Core\Domain\Entities\IntegrationConnectionType.cs',
	'Core\Domain\Entities\IntegrationCustomer.cs',
	'Core\Domain\Entities\Customer.cs',
	'Core\Domain\Entities\CustomerType.cs',
	'Core\Domain\Entities\CustomerAddress.cs',
	'Core\Domain\Entities\CustomerContact.cs',
	'Core\Domain\Entities\CustomerDescription.cs'
)
foreach ($f in $filesToDelete) { if (Test-Path $f) { Remove-Item -Force $f; Write-Host "FILE: $f" } }

# Concrete repository dosyaları
Get-ChildItem -Path 'Infrastructure\Persistance\Concretes\Repositories' -Filter '*.cs' -File -ErrorAction SilentlyContinue |
	Where-Object { $_.Name -match '^(Integration|IntegrationUser|IntegrationProperty|IntegrationConnection|IntegrationType|IntegrationCustomer|SocialMediaAccount|UserSocialMediaAccount|UserIntegrationUserSocialMediaAccount|Customer)' } |
	ForEach-Object { Remove-Item -Force $_.FullName; Write-Host "REPO: $($_.Name)" }

# Application repository interfaceleri
Get-ChildItem -Path 'Core\Application\Repositories' -Recurse -Filter '*.cs' -File -ErrorAction SilentlyContinue |
	Where-Object { $_.Name -match '(Integration|SocialMedia|UserSocialMedia|Customer)' } |
	ForEach-Object { Remove-Item -Force $_.FullName; Write-Host "IREPO: $($_.Name)" }

# Application service interfaceleri
Get-ChildItem -Path 'Core\Application\Services' -Recurse -Filter '*.cs' -File -ErrorAction SilentlyContinue |
	Where-Object { $_.Name -match '(Integration|SocialMedia|UserSocialMedia|Customer|Order|Product|Instagram|Ticimax|Trendyol)' } |
	ForEach-Object { Remove-Item -Force $_.FullName; Write-Host "ISVC: $($_.Name)" }

Write-Host "Done"
