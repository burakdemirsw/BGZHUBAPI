using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Extension.Application.Services;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.ProductAlert;

namespace Storefront.Persistance.Concretes.Services.TransferFollowUp;

/// <summary>
/// Havale takibinin ziyaretçiye yazdıkları: mesaj sohbete yazılır, mağaza açtıysa SMS ile de gider. SMS'in gidememesi sohbetteki
/// mesajı bozmaz ve yeniden denenmez.
/// </summary>
public class StorefrontTransferMessenger(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontCustomerService customerService,
    ISmsSenderService smsSender,
    StorefrontAssistantMessageWriter messageWriter,
    ILogger<StorefrontTransferMessenger> logger)
{
    /// <summary>"Ödemeniz alındı" mesajı; bağlamdaki bekleyen değişiklikler (takibin durumu) aynı kayıtta yazılır.</summary>
    public Task SendPaidAsync(StorefrontWidget widget, StorefrontOrder order, CancellationToken cancellationToken)
        => SendAsync(widget, order, PaidText(order), $"{StorefrontProductAlertRules.SiteName(widget)}: {PaidText(order)}", cancellationToken);

    /// <summary>Ödemesi gelmeyen siparişin hatırlatması.</summary>
    public Task SendReminderAsync(StorefrontWidget widget, StorefrontOrder order, CancellationToken cancellationToken)
        => SendAsync(widget, order, ReminderText(widget, order), ReminderSms(widget, order), cancellationToken);

    internal static string PaidText(StorefrontOrder order)
        => $"Ödemeniz alındı, teşekkür ederiz. {OrderNumber(order)} numaralı siparişiniz işleme alındı.";

    internal static string ReminderText(StorefrontWidget widget, StorefrontOrder order)
    {
        var info = widget.BankTransferInfo?.Trim();
        return $"{OrderNumber(order)} numaralı siparişinizin {Total(order)} tutarındaki havale / EFT ödemesi henüz bize ulaşmadı."
            + (string.IsNullOrEmpty(info) ? null : $"\n\n{info}")
            + "\n\nAçıklama alanına sipariş numaranızı yazın. Ödemeyi yaptıysanız bu mesajı dikkate almayın.";
    }

    /// <summary>Banka bilgisi uzun olabildiği için SMS'e yazılmaz.</summary>
    internal static string ReminderSms(StorefrontWidget widget, StorefrontOrder order)
        => $"{StorefrontProductAlertRules.SiteName(widget)}: {OrderNumber(order)} numaralı siparişinizin {Total(order)} tutarındaki havale ödemesi "
            + "henüz ulaşmadı. Banka bilgileri sitemizdeki sohbet penceresindedir. Ödemeyi yaptıysanız dikkate almayın.";

    private static string OrderNumber(StorefrontOrder order) => order.ExternalOrderNumber ?? order.ExternalOrderId ?? string.Empty;

    private static string Total(StorefrontOrder order) => StorefrontProductAlertRules.PriceText(order.GrandTotal, order.CurrencyCode);

    private async Task SendAsync(StorefrontWidget widget, StorefrontOrder order, string chatText, string smsText, CancellationToken cancellationToken)
    {
        var session = await sessionRepository.GetWhere(s => s.Id == order.SessionId).FirstAsync(cancellationToken);
        // Temsilci bekleyen ya da arşivlenmiş sohbetin panel listesindeki yeri otomatik mesajla değişmez.
        var updatesSummary = !session.IsArchived && session.LastMessageRoleCode != StorefrontCodes.MessageRoles.Visitor;
        await messageWriter.AddAsync(session, chatText, [], isDelivered: false, updatesSummary);

        if (widget.IsTransferSmsEnabled)
            await SendSmsAsync(widget, order, smsText, cancellationToken);
    }

    private async Task SendSmsAsync(StorefrontWidget widget, StorefrontOrder order, string text, CancellationToken cancellationToken)
    {
        try
        {
            var customer = await customerRepository
                .GetWhere(c => c.Id == order.CustomerId, tracking: false)
                .Include(c => c.Communications)
                .Include(c => c.Default)
                .FirstAsync(cancellationToken);
            var terminal = widget.StockAlertSmsCompanyExtensionId is { } terminalId
                ? await referenceRepository.GetEnabledExtensionAsync(terminalId, cancellationToken)
                : null;
            if (customerService.GetMobile(customer) is not { } phone || terminal is null)
            {
                logger.LogWarning("Havale takibi SMS'i gönderilemedi: telefon ya da açık SMS terminali yok. OrderId={OrderId}", order.Id);
                return;
            }

            var result = await smsSender.SendSmsAsync(
                widget.CompanyId, AppCodes.StorefrontAssistant, "0" + phone, text, ExtensionCodeNormalizer.Normalize(terminal.Code), cancellationToken);
            if (!result.IsSuccess)
                logger.LogWarning("Havale takibi SMS'i gönderilemedi: OrderId={OrderId}, Error={Error}", order.Id, result.ErrorMessage ?? result.ErrorCode);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Havale takibi SMS'i gönderilemedi: OrderId={OrderId}", order.Id);
        }
    }
}
