/*
    Web Sitesi AI Asistanı — ürün görselleri tarama işinin (STOREFRONT_IMAGE_INDEX) indeksleri. İş 2 dakikada bir çalışır;
    bu indeksler olmadan boş turda da görsel tablosunu baştan sona okuyordu (2026-12-22 ölçümü: BgzHub işlemcisinin ~%58'i).

      IX_StorefrontCatalogImages_Company    (CompanyId) INCLUDE (CompanyExtensionId): turun başında görseli olan eklentiler
                                            (aboneliği duran şirketler hariç) dar indeksten bulunur.
      IX_StorefrontCatalogProducts_Updated  (CompanyExtensionId, UpdatedDate): "değişiklik var mı" okuması; eklentinin son yazılan
                                            ürünü ve ürün sayısı ürün satırlarına gitmeden okunur. Ürün senkronu (webhook, elle
                                            güncelleme, tam tarama) ürünü her yazışında UpdatedDate'i günceller.
      IX_StorefrontCatalogProducts_Active   INCLUDE'a ExternalProductId ve MaxVariantStock eklenir: görselleri taranan (satışta
                                            ve stokta) ürün eşleştirmesi ürün satırlarına gitmeden yapılır.

    İdempotenttir; tekrar çalıştırılabilir. GO ve süslü ayraç kullanılmaz.
    Önkoşul: AddStorefrontCatalogAndKnowledge.sql, AddStorefrontCatalogImages.sql (2026-12-12).
*/
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontCatalogImages_Company'
                 AND object_id = OBJECT_ID(N'dbo.StorefrontCatalogImages'))
    CREATE INDEX IX_StorefrontCatalogImages_Company ON dbo.StorefrontCatalogImages (CompanyId) INCLUDE (CompanyExtensionId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontCatalogProducts_Updated'
                 AND object_id = OBJECT_ID(N'dbo.StorefrontCatalogProducts'))
    CREATE INDEX IX_StorefrontCatalogProducts_Updated ON dbo.StorefrontCatalogProducts (CompanyExtensionId, UpdatedDate);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontCatalogProducts_Active'
                 AND object_id = OBJECT_ID(N'dbo.StorefrontCatalogProducts'))
    CREATE INDEX IX_StorefrontCatalogProducts_Active ON dbo.StorefrontCatalogProducts (CompanyExtensionId, IsActive)
        INCLUDE (ExternalProductId, TotalStock, MaxVariantStock);
ELSE IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes i
    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 1
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE i.object_id = OBJECT_ID(N'dbo.StorefrontCatalogProducts') AND i.name = N'IX_StorefrontCatalogProducts_Active'
      AND c.name = N'MaxVariantStock')
    CREATE INDEX IX_StorefrontCatalogProducts_Active ON dbo.StorefrontCatalogProducts (CompanyExtensionId, IsActive)
        INCLUDE (ExternalProductId, TotalStock, MaxVariantStock) WITH (DROP_EXISTING = ON);
