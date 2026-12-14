/*
    İade raporunun (order-tracking/return-claims/report) ihtiyaç duyduğu alanlar:
      - dbo.WmsReturnClaims.DecidedDate          : talebin onaylandığı / reddedildiği an (UTC). Ortalama sonuçlanma süresi
                                                   buradan hesaplanır; UpdatedDate kargo açılınca da değiştiği için kullanılamaz.
      - dbo.WmsReturnClaimLines.ItemDescription  : ürünün sitedeki adı. Ürün WMS'e aktarılmamış olabilir; ad siparişten yazılır.
      - dbo.WmsReturnClaimLines.VariantDescription : ürünün sitedeki seçenekleri ("Renk: Siyah / Beden: M").
      - dbo.WmsReturnClaimLines.UnitPrice        : KDV dahil birim fiyat (siparişteki satırdan).

    Kolon ilk kez eklenirken daha önce sonuçlanmış taleplerin karar tarihi UpdatedDate'ten doldurulur (yaklaşık değerdir:
    karardan sonra kargosu iptal edilen talepte biraz geç görünür). Eski satırlarda ad, seçenek ve fiyat boş kalır.

    İdempotenttir. API açılırken de çalışır (gömülü: ReturnClaimReport.Fields.sql, AppSchemaInstaller); API'nin bu sürümü
    kolonlar olmadan iade taleplerini okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.WmsReturnClaims, dbo.WmsReturnClaimLines.
*/
IF COL_LENGTH(N'dbo.WmsReturnClaims', N'DecidedDate') IS NULL
BEGIN
    ALTER TABLE dbo.WmsReturnClaims ADD DecidedDate DATETIME2 NULL;

    -- Yeni kolon aynı batch'te derlenemediği için dinamik SQL. 4 Kabul, 5 Red
    EXEC (N'UPDATE dbo.WmsReturnClaims SET DecidedDate = UpdatedDate WHERE StatusCode IN (4, 5) AND DecidedDate IS NULL;');
END;

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'ItemDescription') IS NULL
    ALTER TABLE dbo.WmsReturnClaimLines ADD ItemDescription NVARCHAR(250) NULL;

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'VariantDescription') IS NULL
    ALTER TABLE dbo.WmsReturnClaimLines ADD VariantDescription NVARCHAR(250) NULL;

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'UnitPrice') IS NULL
    ALTER TABLE dbo.WmsReturnClaimLines ADD UnitPrice DECIMAL(18, 2) NULL;
