$path = "Infrastructure\Persistance\Context\AIMessageDbContext.cs"
$c = [System.IO.File]::ReadAllText($path)
$removed = @('Integration','IntegrationUser','IntegrationProperty','InvoiceType','Item','ItemDescription','ItemPrice','ItemPriceType','Product','ProductEmbedding','SocialMediaAccount','UserSocialMediaAccount','UserSocialMediaAccountProperty','IntegrationType','IntegrationConnectionType','IntegrationConnection','UserIntegrationUserSocialMediaAccount','Customer','CustomerType','ContactType','AddressType','CustomerDescription','CustomerAddress','CustomerContact','OrderStatus','PaymentType','PaymentStatus','Order','OrderItem','OrderPayment','IntegrationCustomer','FeedSyncJob','IntegrationEntity')
foreach ($t in $removed) {
	$pattern = "modelBuilder\.Entity<$t>\("
	while ($true) {
		$m = [regex]::Match($c, $pattern)
		if (-not $m.Success) { break }
		$start = $m.Index
		$i = $m.Index + $m.Length
		$depth = 1
		while ($i -lt $c.Length -and $depth -gt 0) {
			$ch = $c[$i]
			if ($ch -eq '(') { $depth++ }
			elseif ($ch -eq ')') { $depth-- }
			$i++
		}
		while ($i -lt $c.Length -and $c[$i] -ne ';') { $i++ }
		if ($i -lt $c.Length) { $i++ }
		while ($start -gt 0 -and ($c[$start-1] -eq ' ' -or $c[$start-1] -eq "`t")) { $start-- }
		if ($start -gt 0 -and $c[$start-1] -eq "`n") { $start-- }
		if ($start -gt 0 -and $c[$start-1] -eq "`r") { $start-- }
		$c = $c.Substring(0,$start) + $c.Substring($i)
	}
}
[System.IO.File]::WriteAllText($path,$c)
Write-Host "done"
