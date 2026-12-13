using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.SiteReference;

namespace Application.Services
{
    /// <summary>
    /// Ana sayfanın (/home) veritabanından gelen bölümleri: eklentilerdeki firmalar, referanslar ve satıştaki paketler.
    /// Giriş istemeyen sayfada okunduğu için önbellekten döner.
    /// </summary>
    public interface IHomeContentService
    {
        Task<HomeContentResponse> GetAsync(CancellationToken cancellationToken = default);

        /// <summary>Referans ya da paket değişince önbelleği boşaltır; ana sayfa değişikliği hemen gösterir.</summary>
        void Invalidate();
    }
}
