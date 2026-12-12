using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Ideasoft ek tool'u: müşteri arama.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string IdeasoftCredentialHint = "Gerekli ayarlar: siteurl, access_token.";
    private const string IdeasoftGetCustomersTool = "ideasoft_get_customers";
    private const int IdeasoftCustomerDefaultLimit = 10;

    private sealed record IdeasoftCustomerListArgs(
        int? CustomerId = null,
        string? Email = null,
        string? Phone = null,
        string? Search = null,
        int Page = 1,
        int Limit = IdeasoftCustomerDefaultLimit);

    private ProviderToolSet CreateIdeasoftToolSet() =>
        new("ideasoft",
        [
            BuildTool(IdeasoftGetCustomersTool,
                "Ideasoft mağazasının müşterilerini ID, e-posta, telefon veya serbest aramayla bulur; filtre verilmezse sayfalı listeler. "
                + "\"Bu müşteri kayıtlı mı\", \"Ayşe Yılmaz'ın bilgileri\" gibi sorularda kullan.",
                IdeasoftCredentialHint,
                new()
                {
                    ["customerId"] = new() { Type = "integer", Description = "Ideasoft müşteri ID'si (opsiyonel); verilirse tek kayıt döner." },
                    ["email"] = new() { Type = "string", Description = "E-posta (opsiyonel)." },
                    ["phone"] = new() { Type = "string", Description = "Telefon (opsiyonel)." },
                    ["search"] = new() { Type = "string", Description = "Serbest arama, örn. ad soyad (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 10, en fazla 50." }
                })
        ],
        ExecuteIdeasoftExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteIdeasoftExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        if (!toolName.Equals(IdeasoftGetCustomersTool, StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(MarketplaceToolResult.Fail("ideasoft", toolName, "Desteklenmeyen Ideasoft tool'u."));

        var args = DeserializeOrDefault<IdeasoftCustomerListArgs>(payload) ?? new IdeasoftCustomerListArgs();

        // Servis hatayı kendisi MarketplaceToolResult.Fail olarak döner.
        return _ideasoftService.GetCustomersAsync(
            companyId,
            new IdeasoftCustomerQuery(
                args.CustomerId,
                args.Email,
                args.Phone,
                args.Search,
                Math.Max(1, args.Page),
                ExtraClampPageSize(args.Limit, IdeasoftCustomerDefaultLimit, 50)),
            cancellationToken);
    }
}
