using System;

namespace Wms.Domain.Entities.ReadOnly
{
    /// <summary>
    /// Ana sistemin dbo.Companies tablosunun WMS tarafındaki salt okunur görünümü.
    /// Aynı veritabanında olduğumuz için WMS sorguları şirket adına göre join / filtre / sıralama
    /// yapabilsin diye map'lenir; veri kopyalanmaz, yazma yalnızca ana sistemden yapılır.
    /// Domain.Entities.Company doğrudan kullanılmaz: navigation zinciri tüm ana şemayı
    /// WmsDbContext'e taşırdı.
    /// </summary>
    public class CompanyRef
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsBlocked { get; set; }
    }
}
