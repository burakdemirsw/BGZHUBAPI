using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>Şirketin sipariş SMS ayarı ve uygulama durumu. Şirket oturumdaki kullanıcıdan çözülür.</summary>
public interface IOrderSmsSettingService
{
    /// <summary>Ayar ve seçilebilecek e-ticaret siteleri / SMS terminalleri; ayar yoksa kapalı ve boş döner.</summary>
    Task<OrderSmsSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ayarı kaydeder. Uygulama kapalıdan açığa geçerse tarama o andan başlar (önceki siparişlere SMS gitmez).
    /// </summary>
    Task<OrderSmsSettingsResponse> SaveAsync(Guid userId, SaveOrderSmsSettingsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Uygulamanın çalışmaya hazır olup olmadığı, son tarama ve gönderim sayıları.</summary>
    Task<OrderSmsStatusResponse> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ticimax bildiriminin (webhook) kullanıcı adını (yoksa) ve yeni şifresini oluşturur; şifre yalnız bu yanıtta döner.
    /// Eski şifre geçersiz olur, Ticimax panelindeki şifre de güncellenmelidir. Ayar yoksa kapalı olarak açılır.
    /// </summary>
    Task<OrderSmsWebhookCredentialsResponse> GenerateWebhookCredentialsAsync(Guid userId, CancellationToken cancellationToken = default);
}
