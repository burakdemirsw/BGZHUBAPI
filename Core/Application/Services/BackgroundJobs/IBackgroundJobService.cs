using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;

namespace Application.Services.BackgroundJobs;

/// <summary>
/// dbo.BackgroundJobs / BackgroundJobSettings: işlerin SQL'den yönetimi, kilit ve son çalışma takibi.
/// </summary>
public interface IBackgroundJobService
{
    /// <summary>İş satırı yoksa tanımdaki değerlerle açar; satır varsa yalnızca eksik parametre tanımlarını ekler.</summary>
    Task EnsureRegisteredAsync(BackgroundJobDefinition definition, CancellationToken cancellationToken = default);

    /// <summary>
    /// İş açık ve zamanı gelmişse kilidi alır. Kapalıysa, zamanı gelmediyse veya başka örnek çalıştırıyorsa null. Kilidin sahibi
    /// bu sunucuda kapanmış bir örnekse (yayın, yeniden başlatma) iş hemen devralınır.
    /// </summary>
    Task<BackgroundJobLease?> TryAcquireAsync(string code, string instanceName, CancellationToken cancellationToken = default);

    /// <summary>Çalışmayı bitirir: sonucu yazar, kilidi bırakır, sonraki çalışma zamanını aralığa göre kurar.</summary>
    Task CompleteAsync(BackgroundJobLease lease, bool isSuccess, int? processedCount, string? errorMessage, CancellationToken cancellationToken = default);

    /// <summary>
    /// İşin aktif parametrelerini <paramref name="defaults"/> (appsettings) üzerine uygular: anahtar options property
    /// adıdır; değer satırı, yoksa tanımın varsayılanı geçerlidir. Scope boyunca iş başına bir kez okunur.
    /// </summary>
    Task<T> BindSettingsAsync<T>(string code, T defaults, CancellationToken cancellationToken = default) where T : class, new();

    Task<List<BackgroundJobResponse>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<BackgroundJobResponse> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task UpdateAsync(string code, UpdateBackgroundJobRequest request, CancellationToken cancellationToken = default);

    /// <summary>Parametrenin değerini yazar (tanım olmalıdır; tip ve sınırlar doğrulanır).</summary>
    Task UpsertSettingAsync(string code, string settingKey, UpsertBackgroundJobSettingRequest request, CancellationToken cancellationToken = default);

    /// <summary>Parametrenin değerini siler; tanımın varsayılanı geçerli olur.</summary>
    Task DeleteSettingAsync(string code, string settingKey, CancellationToken cancellationToken = default);

    /// <summary>İşin parametre tanımlarını değerleriyle birlikte sırasına göre listeler.</summary>
    Task<List<BackgroundJobSettingResponse>> GetSettingDefinitionsAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>İşin tek parametre tanımını değeriyle birlikte getirir.</summary>
    Task<BackgroundJobSettingResponse> GetSettingDefinitionAsync(string code, string settingKey, CancellationToken cancellationToken = default);

    /// <summary>İşe yeni parametre tanımı ekler; anahtar iş içinde tekildir, varsayılan tipe ve sınırlara göre doğrulanır.</summary>
    Task<BackgroundJobSettingResponse> CreateSettingDefinitionAsync(string code, CreateBackgroundJobSettingDefinitionRequest request, CancellationToken cancellationToken = default);

    Task UpdateSettingDefinitionAsync(string code, string settingKey, UpdateBackgroundJobSettingDefinitionRequest request, CancellationToken cancellationToken = default);

    /// <summary>Parametre tanımını değeri ve extension bağlarıyla birlikte siler.</summary>
    Task DeleteSettingDefinitionAsync(string code, string settingKey, CancellationToken cancellationToken = default);

    /// <summary>Açık işi hemen sıraya alır (sonraki zamanlayıcı turunda çalışır).</summary>
    Task RunNowAsync(string code, CancellationToken cancellationToken = default);
}
