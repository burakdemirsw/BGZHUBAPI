#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services;

/// <summary>
/// Şirketin AI Sohbet'teki ses ayarı (AI Sohbet Ayarları → Sesli Sohbet, dbo.AiChatVoiceSettings): sesli sohbet ve sesle
/// yazma açık / kapalı, kullanıcı kendi sesini seçmediyse konuşan ses, bir görüşmenin en uzun süresi. Genel ayar
/// appsettings'tedir (<c>AiChatVoice:Live</c>); şirket genelden uzun süre veremez, listede olmayan sesi seçemez.
/// </summary>
public interface IAiChatVoiceSettingService
{
    /// <summary>Kullanıcının şirketinin ayarı, seçenekler ve kullanıcının değiştirip değiştiremeyeceği.</summary>
    Task<AiChatVoiceSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kullanıcının şirketinin ayarını kaydeder. Yalnız Şirket Yöneticisi ve Sistem Yöneticisi (AI_064); geçersiz ses ya da
    /// süre AI_065.
    /// </summary>
    Task<AiChatVoiceSettingsResponse> SaveAsync(Guid userId, SaveAiChatVoiceSettingsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Şirkette geçerli kurallar (satır yoksa ikisi de açık, ses ve süre genel ayardan).</summary>
    Task<AiChatVoiceCompanyRules> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default);
}
