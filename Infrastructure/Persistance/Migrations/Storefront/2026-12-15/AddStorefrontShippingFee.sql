/*
    E-Ticaret AI Asistanı — sohbetten verilen siparişin kargo ücreti (Ayarlar > Sipariş ve Stok > Kargo ücreti).

      dbo.StorefrontWidgets.ShippingFee              siparişe eklenen kargo ücreti (TL, KDV dahil); NULL ya da 0: kargo ücreti alınmaz
      dbo.StorefrontWidgets.FreeShippingMinTotal     ürün toplamı (kupon indirimi düşülmüş) bu tutar ve üzerindeyse kargo ücretsiz;
                                                     NULL: her siparişte ücret alınır

    Ücret siparişin StorefrontOrders.ShippingTotal kolonuna yazılır (kolon vardır, şimdiye dek hep 0'dı) ve siteye gider
    (Ticimax KargoTutari, ikas kargo satırı). Kolonlar boş eklenir: var olan mağazalarda sipariş tutarı kendiliğinden değişmez.
    İdempotenttir (kolon varsa hiçbir şey yapmaz). API açılırken de çalışır (gömülü: StorefrontShippingFee.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan asistan ayarlarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF,
    script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'ShippingFee') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD ShippingFee DECIMAL(18, 2) NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'FreeShippingMinTotal') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD FreeShippingMinTotal DECIMAL(18, 2) NULL;
