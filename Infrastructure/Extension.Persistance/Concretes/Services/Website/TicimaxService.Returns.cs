using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using TicimaxOrderService;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// İade talebinin sonucunda sitede açılan kayıtlar: değişim siparişi ve hediye çeki. İstek günlüğüne kişisel veri (ad,
/// telefon, adres) yazılmaz, yalnız numaralar ve tutarlar.
/// </summary>
public partial class TicimaxService
{
    private const string CreateExchangeOrderToolName = "ticimax_create_exchange_order";
    private const string CreateGiftVoucherToolName = "ticimax_create_gift_voucher";

    /// <inheritdoc />
    public Task<TicimaxSavedOrder> CreateExchangeOrderAsync(
        Guid companyId,
        WebSiparisSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ExecuteOrderServiceAsync(
            companyId,
            CreateExchangeOrderToolName,
            new
            {
                memberId = request.UyeId,
                note = request.SiparisNotu,
                total = request.Odeme.Tutar,
                lines = request.Urunler.Select(line => new { variantId = line.UrunID, quantity = line.Adet, unitPrice = line.Tutar })
            },
            async (client, webServiceCode) =>
            {
                var response = await client.SaveSiparisAsync(webServiceCode, request);
                if (response?.SiparisDetayi is { ID: > 0 } saved)
                    return new TicimaxSavedOrder(saved.ID, saved.SiparisNo);

                var errors = (response?.Messages ?? [])
                    .Where(message => message.IsError && !string.IsNullOrWhiteSpace(message.ErrorMessage))
                    .Select(message => message.ErrorMessage.Trim())
                    .ToList();
                throw AppErrors.TicimaxExchangeOrderRejected(errors.Count > 0 ? string.Join(" ", errors) : null);
            },
            _ => 1,
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<string> CreateGiftVoucherAsync(
        Guid companyId,
        WebHediyeCekiOlusturRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ExecuteOrderServiceAsync(
            companyId,
            CreateGiftVoucherToolName,
            new { memberId = request.UyeID, code = request.Kod, amount = request.IndirimDegeri, type = request.IndirimTipi, validUntil = request.TarihBitis },
            async (client, webServiceCode) =>
            {
                var response = await client.HediyeCekiOlusturAsync(webServiceCode, request);
                EnsureSuccess(response);

                // Site kodu kendisi değiştirmiş olabilir (büyük harf, ön ek); geçerli olan onun döndürdüğüdür.
                return string.IsNullOrWhiteSpace(response?.HediyeCekiKodu) ? request.Kod : response.HediyeCekiKodu.Trim();
            },
            _ => 1,
            cancellationToken);
    }
}
