using System;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>Şirketin Sepet Hatırlatma ayarları. Her bölüm ayrı kaydedilir ve güncel ayarın tamamı döner.</summary>
public interface ICartReminderSettingService
{
    Task<CartReminderSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Uygulamayı açar / kapatır; site ve SMS terminali. Açılınca yalnız o andan sonraki siparişlere SMS gider.</summary>
    Task<CartReminderSettingsResponse> SaveAsync(Guid userId, SaveCartReminderSettingsRequest request, CancellationToken cancellationToken = default);

    Task<CartReminderSettingsResponse> SaveRulesAsync(Guid userId, SaveCartReminderRulesRequest request, CancellationToken cancellationToken = default);

    Task<CartReminderSettingsResponse> SaveTemplatesAsync(Guid userId, SaveCartReminderTemplatesRequest request, CancellationToken cancellationToken = default);
}
