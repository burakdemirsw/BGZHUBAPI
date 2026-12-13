-- AI Sohbet "Neler yapabilirim?" listesi: yeni Nebim araçlarının başlıkları. Aynı başlık varsa eklenmez; tekrar çalıştırılabilir.
-- Özel sorgu kaydetme aracı (save_custom_query) kapalı olduğu için başlığı da pasif eklenir.
SET NOCOUNT ON;
SET XACT_ABORT ON;

INSERT INTO dbo.ExtensionChatFeatures (ExtensionId, Title, ExamplePrompt, IsAction, SortOrder, IsActive)
SELECT d.Id, f.Title, f.ExamplePrompt, f.IsAction, f.SortOrder, f.IsActive
FROM dbo.ExtensionDefinitions AS d
    CROSS JOIN (VALUES
        (N'Ürün bul, renk ve bedenlerini gör', N'Siyah triko kazakları bul, hangi bedenleri stokta?', 0, 50, 1),
        (N'Depo ve raf stoğuna bak', N'Bu barkod hangi depoda, hangi rafta kaç adet?', 0, 60, 1),
        (N'Stok hareketlerini izle', N'Bu ürünün stoğu bu hafta neden düştü?', 0, 70, 1),
        (N'Siparişin sevk ve fatura durumunu gör', N'Bu siparişin neleri faturalandı, neleri bekliyor?', 0, 80, 1),
        (N'İrsaliyeleri ve bağlı belgeleri bul', N'Bu iade faturası hangi siparişe ait?', 0, 90, 1),
        (N'Özel sorgu kaydet', N'Aylık satış raporunu özel sorgu olarak kaydet', 1, 100, 0)
    ) AS f (Title, ExamplePrompt, IsAction, SortOrder, IsActive)
WHERE d.Code = 'nebim'
      AND NOT EXISTS (SELECT 1 FROM dbo.ExtensionChatFeatures AS x WHERE x.ExtensionId = d.Id AND x.Title = f.Title);

SELECT f.Title, f.IsAction, f.SortOrder, f.IsActive
FROM dbo.ExtensionChatFeatures AS f
    INNER JOIN dbo.ExtensionDefinitions AS d ON d.Id = f.ExtensionId
WHERE d.Code = 'nebim'
ORDER BY f.SortOrder;
GO
