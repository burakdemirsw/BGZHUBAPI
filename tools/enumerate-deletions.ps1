$patterns = @(
	'Integration','IntegrationUser','IntegrationProperty','IntegrationConnection','IntegrationType','IntegrationCustomer',
	'Product','ProductEmbedding','FeedSync','Qdrant','Item','ItemDescription','ItemPrice','ItemPriceType',
	'Customer','CustomerAddress','CustomerContact','CustomerDescription','CustomerType','ContactType','AddressType',
	'Order','OrderItem','OrderPayment','OrderStatus','PaymentStatus','PaymentType','InvoiceType',
	'Country','City','District','Neighbourhood','TaxOffice',
	'UserRequest','UserRequestMessage','RequestCategory','RequestPriority','RequestStatus',
	'Ticimax','Trendyol','Ikas','Shopify','Ideasoft','Instagram','SocialMedia'
)
$regex = ($patterns | ForEach-Object { [regex]::Escape($_) }) -join '|'
Get-ChildItem -Recurse -File -Include *.cs -Path Core,Infrastructure,Presentation |
	Where-Object {
		$_.Name -match "^($regex)" -or
		$_.FullName -match "\\(Ticimax|Trendyol|Ikas|Shopify|Ideasoft|Instagram|Qdrant|E-Commerce|SocialMedia|Ticimax|Order|Customer|Integration|Product|Item)\\"
	} |
	Select-Object -ExpandProperty FullName |
	Sort-Object -Unique |
	Out-File -Encoding UTF8 files-to-delete.txt
Write-Host "Count:" (Get-Content files-to-delete.txt).Count
