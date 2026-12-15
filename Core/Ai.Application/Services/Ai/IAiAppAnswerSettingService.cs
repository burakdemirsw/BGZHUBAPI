using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiAppAnswer;
using Ai.Application.DTOs.AiAppModel;

namespace Ai.Application.Services
{
    /// <summary>
    /// AI uygulamalarının cevap kuralları (dbo.AiAppAnswerSettings): internette arama, düşünme düzeyi ve soru başına sınırlar.
    /// Arama hem genel ayarda hem şirkette açıksa çalışır; şirket hiç kaydetmediyse genel ayar geçerlidir.
    /// </summary>
    public interface IAiAppAnswerSettingService
    {
        /// <summary>Genel ayar, kullanıcının şirketinin ayarı ve şirkette geçerli değerler.</summary>
        Task<AiAppAnswerSettingsResponse> GetAsync(Guid userId, AiAppAnswerSettingsRequest request, CancellationToken cancellationToken = default);

        /// <summary>Ayarı kaydeder ya da siler. Genel ayar: Sistem Yöneticisi; şirketinki: Şirket Yöneticisi ve Sistem Yöneticisi.</summary>
        Task<AiAppAnswerSettingsResponse> SaveAsync(Guid userId, SaveAiAppAnswerSettingsRequest request, CancellationToken cancellationToken = default);

        /// <summary>Kullanıcının şirketinde soru sorarken seçilebilen düşünme düzeyleri; ayar değerlerini göstermez, her kullanıcıya açıktır.</summary>
        Task<AiAnswerEffortOptions> GetEffortOptionsAsync(Guid userId, AiAppAnswerSettingsRequest request, CancellationToken cancellationToken = default);

        /// <summary>Şirkette bir soruya cevap üretilirken geçerli kurallar. Kayıtlar kısa süre önbelleklenir, kaydetme bu sunucudaki önbelleği temizler.</summary>
        /// <param name="model">Uygulamanın şirkette geçerli modeli.</param>
        /// <param name="requestedEffort">Kullanıcının seçtiği düşünme düzeyi; boş, tanınmayan ya da izin verilenden yüksekse ayara göre belirlenir.</param>
        Task<AiAnswerRules> ResolveAsync(
            string appCode, Guid companyId, AiAppModelSelection model, string? requestedEffort = null, CancellationToken cancellationToken = default);
    }
}
