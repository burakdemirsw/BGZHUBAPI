using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Çiçeksepeti ek tool'u: müşteriye fatura gönderme.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string CicekSepetiCredentialHint = "Gerekli ayarlar: api_key.";
    private const string CicekSepetiSendInvoiceTool = "ciceksepeti_send_invoice";

    private sealed record CicekSepetiInvoiceLinkArgs(long? OrderItemId = null, string? DocumentUrl = null);

    private sealed record CicekSepetiSendInvoiceArgs(List<CicekSepetiInvoiceLinkArgs>? Items = null);

    private ProviderToolSet CreateCicekSepetiToolSet() =>
        new(CicekSepetiService.ProviderCode,
        [
            BuildTool(CicekSepetiSendInvoiceTool,
                "Çiçeksepeti alt siparişinin faturasını (PDF linki) Çiçeksepeti'ne iletir; fatura müşteriye e-postayla gönderilir. Bu bir yazma "
                + "işlemidir ve geri alınamaz: yalnızca kullanıcı alt siparişi ve fatura linkini açıkça onayladıktan sonra çağır. orderItemId "
                + "değerini ciceksepeti_get_orders çıktısından al; linki kullanıcıdan iste, kendin üretme.",
                CicekSepetiCredentialHint,
                new()
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Fatura gönderilecek alt siparişler (en az 1).",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["orderItemId"] = new() { Type = "integer", Description = "Alt sipariş numarası (zorunlu)." },
                                ["documentUrl"] = new() { Type = "string", Description = "Faturanın herkese açık http(s) PDF linki (zorunlu)." }
                            },
                            Required = ["orderItemId", "documentUrl"]
                        }
                    }
                },
                ["items"])
        ],
        ExecuteCicekSepetiExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteCicekSepetiExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = CicekSepetiService.ProviderCode;

        if (!toolName.Equals(CicekSepetiSendInvoiceTool, StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(MarketplaceToolResult.Fail(provider, toolName, "Desteklenmeyen Çiçeksepeti tool'u."));

        var args = DeserializeOrDefault<CicekSepetiSendInvoiceArgs>(payload) ?? new CicekSepetiSendInvoiceArgs();
        var request = new CicekSepetiSendInvoiceRequest((args.Items ?? [])
            .Select(item => new CicekSepetiInvoiceItem(OrderItemId: item.OrderItemId, DocumentUrl: item.DocumentUrl))
            .ToList());

        return ExecuteTypedAsync(provider, CicekSepetiSendInvoiceTool,
            () => _cicekSepetiService.SendInvoiceAsync(companyId, request, cancellationToken), _ => request.Items?.Count);
    }
}
