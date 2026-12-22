using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.ImageSearch;

/// <summary>Ürün görselinin indirilmesi (taramada ve benzer ürün aramasında aynı).</summary>
internal static class StorefrontImageDownloader
{
    /// <summary>Küçük kopyayı indirir; sitede küçük kopya yoksa (eski görsel) asıl görsele döner.</summary>
    public static async Task<byte[]> DownloadAsync(HttpClient client, StorefrontCatalogImage image, CancellationToken cancellationToken)
    {
        if (image.SmallImageUrl is not null)
        {
            try
            {
                return await client.GetByteArrayAsync(image.SmallImageUrl, cancellationToken);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
            }
        }

        return await client.GetByteArrayAsync(image.ImageUrl, cancellationToken);
    }
}
