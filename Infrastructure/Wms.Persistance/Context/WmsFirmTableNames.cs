using System;
using Microsoft.EntityFrameworkCore;

namespace Wms.Persistance.Context
{
    /// <summary>
    /// Veritabanındaki tablo adları: entity yapılandırmasındaki adın <c>Wms</c> öneki atılmış hâli (<c>WmsItems</c> →
    /// <c>Items</c>). Yapılandırmalar (üretilmiş) önekli adı yazar; tablolar firma veritabanında da ana veritabanında da
    /// (Sipariş Takip &amp; İade, 2026-12-22'den beri) öneksizdir. Aynı kuralı <c>tools/company-db</c> aracı da uygular.
    /// </summary>
    public static class WmsFirmTableNames
    {
        private const string Prefix = "Wms";

        /// <summary>Ana veritabanındaki tablo adının firma veritabanındaki karşılığı.</summary>
        public static string From(string hubTableName) =>
            hubTableName.Length > Prefix.Length && hubTableName.StartsWith(Prefix, StringComparison.Ordinal) && char.IsUpper(hubTableName[Prefix.Length])
                ? hubTableName[Prefix.Length..]
                : hubTableName;

        /// <summary>Modeldeki bütün tabloları firma veritabanındaki adlarına çevirir.</summary>
        public static void Apply(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (entityType.GetTableName() is { } tableName)
                    entityType.SetTableName(From(tableName));
            }
        }
    }
}
