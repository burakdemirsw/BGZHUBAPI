using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Ziyaretçinin sohbetten iade / değişim talebi açması. Talep Sipariş Takip &amp; İade'nin talebidir (aynı nedenler, kurallar, kargo,
/// SMS); burada yalnız sorulur ve iletilir. Siparişin ziyaretçiye ait olduğunu ve telefonun doğrulandığını çağıran
/// (<see cref="IStorefrontOrderStatusService"/>) denetler.
/// </summary>
public interface IStorefrontReturnService
{
    /// <summary>
    /// Mağaza iade ya da değişim talebinden en az birini açmış mı; yalnız sipariş durumu açıkken çalışır. Formda yalnız açık
    /// olanın işlemleri sunulur.
    /// </summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>
    /// Ayarın bu site için açılamama nedeni (StorefrontCodes.OrderReturnBlocks); açılabiliyorsa null. Panel ayarı buna göre kilitler.
    /// </summary>
    Task<string?> FindBlockAsync(Guid userId, Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ayar açılırken: şirket Sipariş Takip &amp; İade'yi kullanabiliyor ve bağlı site orada açık mı. Değilse nedeni fırlatılır;
    /// talepler o uygulamada görülür ve sonuçlandırılır.
    /// </summary>
    Task EnsureCanEnableAsync(Guid userId, Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken = default);

    /// <summary>Siparişe talep açılabiliyorsa form kartı, açılamıyorsa nedenleri.</summary>
    Task<StorefrontReturnForm> GetFormAsync(StorefrontWidget widget, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>Değişimde seçilen ürünlerin yerine istenebilecek beden / renkler.</summary>
    Task<IReadOnlyList<StorefrontReturnLineVariants>> GetVariantsAsync(
        StorefrontWidget widget, string orderNumber, IReadOnlyCollection<string> lineIds, CancellationToken cancellationToken = default);

    /// <summary>Talebi açar; eksik ya da kurala uymayan bilgide ziyaretçiye gösterilecek mesajı fırlatır.</summary>
    Task<StorefrontActionResult> CreateAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontReturnRequest request, CancellationToken cancellationToken = default);
}
