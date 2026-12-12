using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.SiteReference;

namespace Application.Services
{
    /// <summary>
    /// Ana sayfanın (/home) veritabanından gelen bölümleri: eklentilerdeki firmalar ve referanslar. Giriş istemeyen
    /// sayfada okunduğu için önbellekten döner.
    /// </summary>
    public interface IHomeContentService
    {
        Task<HomeContentResponse> GetAsync(CancellationToken cancellationToken = default);

        /// <summary>Referanslar değişince önbelleği boşaltır; ana sayfa değişikliği hemen gösterir.</summary>
        void Invalidate();
    }
}
