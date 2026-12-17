using System.Threading;
using System.Threading.Tasks;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbete yalnız resim ve PDF gönderilebilir (kullanıcı kararı, 2026-12-17): başka türde dosya gönderen ziyaretçinin numarası
/// Engelli Numaralar'a yazılır ve sohbeti kapanır. Sesli mesaj dosya sayılmaz.
/// </summary>
public interface IStorefrontFileGuardService
{
    /// <summary>
    /// Dosya resim ya da PDF değilse ziyaretçiyi engeller ve true döner. Tür adından değil içeriğinden anlaşılır: base64'ün ilk baytları
    /// yeter. Boş ya da okunamayan içerikte kimse engellenmez. Oturum izlenen (tracking) kayıt olmalıdır.
    /// </summary>
    Task<bool> BlockIfNotAllowedAsync(StorefrontChatSession session, string? base64, string? fileName, CancellationToken cancellationToken = default);
}
