/*
    İade raporunun (order-tracking/return-claims/report) ihtiyaç duyduğu alanlar:
      - dbo.ReturnClaims.DecidedDate          : talebin onaylandığı / reddedildiği an (UTC). Ortalama sonuçlanma süresi
                                                   buradan hesaplanır; UpdatedDate kargo açılınca da değiştiği için kullanılamaz.
      - dbo.ReturnClaimLines.ItemDescription  : ürünün sitedeki adı. Ürün WMS'e aktarılmamış olabilir; ad siparişten yazılır.
      - dbo.ReturnClaimLines.VariantDescription : ürünün sitedeki seçenekleri ("Renk: Siyah / Beden: M").
      - dbo.ReturnClaimLines.UnitPrice        : KDV dahil birim fiyat (siparişteki satırdan).

    Kolon ilk kez eklenirken daha önce sonuçlanmış taleplerin karar tarihi UpdatedDate'ten doldurulur (yaklaşık değerdir:
    karardan sonra kargosu iptal edilen talepte biraz geç görünür). Eski satırlarda ad, seçenek ve fiyat boş kalır.

    İdempotenttir. API açılırken de çalışır (gömülü: ReturnClaimReport.Fields.sql, AppSchemaInstaller); API'nin bu sürümü
    kolonlar olmadan iade taleplerini okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.ReturnClaims, dbo.ReturnClaimLines.
*/
IF COL_LENGTH(N'dbo.ReturnClaims', N'DecidedDate') IS NULL
BEGIN
    ALTER TABLE dbo.ReturnClaims ADD DecidedDate DATETIME2 NULL;

    -- Yeni kolon aynı batch'te derlenemediği için dinamik SQL. 4 Kabul, 5 Red
    EXEC (N'UPDATE dbo.ReturnClaims SET DecidedDate = UpdatedDate WHERE StatusCode IN (4, 5) AND DecidedDate IS NULL;');
END;

IF COL_LENGTH(N'dbo.ReturnClaimLines', N'ItemDescription') IS NULL
    ALTER TABLE dbo.ReturnClaimLines ADD ItemDescription NVARCHAR(250) NULL;

IF COL_LENGTH(N'dbo.ReturnClaimLines', N'VariantDescription') IS NULL
    ALTER TABLE dbo.ReturnClaimLines ADD VariantDescription NVARCHAR(250) NULL;

IF COL_LENGTH(N'dbo.ReturnClaimLines', N'UnitPrice') IS NULL
    ALTER TABLE dbo.ReturnClaimLines ADD UnitPrice DECIMAL(18, 2) NULL;
