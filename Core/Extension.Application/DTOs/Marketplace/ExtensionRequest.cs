using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Extension endpoint'leri için ortak istek zarfı: yalnızca şirket kimliği taşıyan istekler.
/// </summary>
/// <param name="CompanyId">Sağlayıcı kimlik bilgilerinin çözümleneceği şirket.</param>
public record ExtensionRequest(Guid CompanyId);

/// <summary>
/// Extension endpoint'leri için ortak istek zarfı: şirket kimliği + sağlayıcıya özel sorgu/istek gövdesi.
/// Query string yerine tüm parametreler body içinde taşınır.
/// </summary>
/// <param name="CompanyId">Sağlayıcı kimlik bilgilerinin çözümleneceği şirket.</param>
/// <param name="Payload">Sağlayıcıya özel sorgu (XxxQuery) veya istek (XxxRequest) modeli.</param>
public record ExtensionRequest<TPayload>(Guid CompanyId, TPayload Payload);
