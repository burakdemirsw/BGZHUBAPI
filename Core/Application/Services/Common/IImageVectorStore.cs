#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>Bir görselin vektörü. <see cref="ItemId"/> görselin ait olduğu kaydın kimliğidir (örn. ürün numarası).</summary>
    public sealed record ImageVectorPoint(Guid Id, string ItemId, float[] Vector);

    /// <summary>Aramada bulunan kayıt; birden çok görseli eşleşse de bir kez, en yüksek benzerliğiyle (0-1) döner.</summary>
    public sealed record ImageVectorHit(string ItemId, float Score);

    /// <summary>
    /// Görsel vektörlerinin saklandığı ve benzerliğe göre arandığı veritabanı (Qdrant). Bağlantı appsettings → "Qdrant"
    /// bölümündedir; adres yazılmamışsa <see cref="IsConfigured"/> false döner ve diğer metotlar çağrılmamalıdır.
    /// </summary>
    public interface IImageVectorStore
    {
        bool IsConfigured { get; }

        /// <summary>
        /// Koleksiyon yoksa açar. True dönerse koleksiyon şimdi açılmıştır, içi boştur: daha önce yazılmış sayılan vektörler
        /// (örn. Qdrant başka sunucuya taşındıysa) yeniden yazılmalıdır.
        /// </summary>
        Task<bool> EnsureCollectionAsync(string collection, int dimension, CancellationToken cancellationToken = default);

        /// <summary>Vektörleri yazar; aynı kimlikli vektör varsa yenisiyle değişir.</summary>
        Task UpsertAsync(string collection, IReadOnlyList<ImageVectorPoint> points, CancellationToken cancellationToken = default);

        /// <summary>Vektörleri siler; olmayan kimlik hata değildir.</summary>
        Task DeleteAsync(string collection, IReadOnlyCollection<Guid> pointIds, CancellationToken cancellationToken = default);

        /// <summary>Verilen vektöre en yakın kayıtlar, en benzeri önce. Koleksiyon yoksa boş liste döner.</summary>
        Task<IReadOnlyList<ImageVectorHit>> SearchAsync(string collection, float[] vector, int limit, float minScore, CancellationToken cancellationToken = default);

        /// <summary>Kayıtlı bir görsele en yakın kayıtlar (görselin kendisi hariç). Görsel ya da koleksiyon yoksa boş liste döner.</summary>
        Task<IReadOnlyList<ImageVectorHit>> SearchByPointAsync(string collection, Guid pointId, int limit, float minScore, CancellationToken cancellationToken = default);
    }
}
