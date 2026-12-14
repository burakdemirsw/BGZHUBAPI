using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>
/// İdare etme modu: yetkiliye bildirilen talebe mağaza süresinde cevap yazmazsa müşteriye talebinin iletildiğini söyleyen mesaj
/// yazılır. Talep açık kalır, sohbet "Cevap Bekleyen"den düşmez.
/// </summary>
public interface IStorefrontOperatorWaitService
{
    /// <summary>Mesajının zamanı gelen sohbetler; vaktinde yazılamamış eski mesajlar listelenmez, düşürülür.</summary>
    Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default);

    /// <summary>Mesajı yazar; talep bu arada kapandıysa yazmaz ve false döner.</summary>
    Task<bool> SendAsync(Guid sessionId, CancellationToken cancellationToken = default);
}
