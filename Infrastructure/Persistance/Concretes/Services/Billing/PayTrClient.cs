#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// PayTR iFrame API (https://dev.paytr.com/iframe-api) ve kart saklama / tekrarlayan ödeme için Direkt API
    /// (https://dev.paytr.com/direkt-api). Kart bilgisi PayTR'nin formuna ya da tarayıcıdan doğrudan PayTR'ye gider, bize gelmez.
    /// </summary>
    public sealed class PayTrClient(IHttpClientFactory httpClientFactory, ILogger<PayTrClient> logger) : IPayTrClient
    {
        public const string HttpClientName = "paytr";
        private const string TokenUrl = "https://www.paytr.com/odeme/api/get-token";
        private const string IframeUrl = "https://www.paytr.com/odeme/guvenli/";
        private const string StatusUrl = "https://www.paytr.com/odeme/durum-sorgu";
        private const string DirectUrl = "https://www.paytr.com/odeme";
        private const string CardListUrl = "https://www.paytr.com/odeme/capi/list";
        private const string CardDeleteUrl = "https://www.paytr.com/odeme/capi/delete";
        private const string Currency = "TL";
        private const string CardPaymentType = "card";
        private const string NoInstallment = "0";

        /// <inheritdoc />
        public async Task<PayTrFormResult> CreateFormAsync(PayTrAccount account, PayTrFormRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                using var content = new FormUrlEncodedContent(BuildForm(account, request));
                using var response = await httpClientFactory.CreateClient(HttpClientName).PostAsync(TokenUrl, content, cancellationToken);
                response.EnsureSuccessStatusCode();

                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (json.RootElement.GetProperty("status").GetString() == "success")
                    return new PayTrFormResult(IframeUrl + json.RootElement.GetProperty("token").GetString(), null);

                var reason = json.RootElement.TryGetProperty("reason", out var value) ? value.GetString() : null;
                logger.LogWarning("PayTR ödeme formunu açmadı: {Reason} (ödeme {MerchantOid})", reason, request.MerchantOid);
                return new PayTrFormResult(null, string.IsNullOrWhiteSpace(reason) ? "Neden bildirilmedi." : reason);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException
                || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                logger.LogError(ex, "PayTR'ye ulaşılamadı (ödeme {MerchantOid})", request.MerchantOid);
            }

            return new PayTrFormResult(null, null);
        }

        /// <inheritdoc />
        public async Task<PayTrPaymentState?> FindPaymentAsync(PayTrAccount account, string merchantOid, CancellationToken cancellationToken = default)
        {
            try
            {
                using var content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["merchant_id"] = account.MerchantId,
                    ["merchant_oid"] = merchantOid,
                    ["paytr_token"] = Sign(account, account.MerchantId + merchantOid + account.MerchantSalt)
                });
                using var response = await httpClientFactory.CreateClient(HttpClientName).PostAsync(StatusUrl, content, cancellationToken);
                response.EnsureSuccessStatusCode();

                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                // Başarılı ödemesi olmayan numarada status "error" döner
                if (Text(json.RootElement, "status") != "success")
                    return null;
                if (!decimal.TryParse(Text(json.RootElement, "payment_total"), NumberStyles.Number, CultureInfo.InvariantCulture, out var total))
                {
                    logger.LogError("PayTR durum sorgusunda tutar okunamadı (ödeme {MerchantOid})", merchantOid);
                    return null;
                }
                return new PayTrPaymentState(total, Text(json.RootElement, "test_mode") == "1");
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                logger.LogWarning(ex, "PayTR durum sorgusu yapılamadı (ödeme {MerchantOid})", merchantOid);
                return null;
            }
        }

        private static string? Text(JsonElement element, string name) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
                ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText()
                : null;

        /// <inheritdoc />
        public bool IsCallbackValid(PayTrAccount account, PayTrCallback callback)
        {
            if (string.IsNullOrEmpty(callback.Hash) || string.IsNullOrEmpty(account.MerchantKey))
                return false;

            var expected = Sign(account, callback.MerchantOid + account.MerchantSalt + callback.Status + callback.TotalAmount);
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(callback.Hash));
        }

        /// <inheritdoc />
        public PayTrDirectForm CreateCardStoreForm(PayTrAccount account, PayTrFormRequest request, string? utoken)
        {
            var fields = DirectFields(account, request, non3d: false);
            fields["store_card"] = "1";
            if (!string.IsNullOrWhiteSpace(utoken))
                fields["utoken"] = utoken;
            return new PayTrDirectForm(DirectUrl, fields);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<PayTrStoredCard>?> ListCardsAsync(PayTrAccount account, string utoken, CancellationToken cancellationToken = default)
        {
            try
            {
                using var json = await PostJsonAsync(CardListUrl, new Dictionary<string, string>
                {
                    ["merchant_id"] = account.MerchantId,
                    ["utoken"] = utoken,
                    ["paytr_token"] = Sign(account, utoken + account.MerchantSalt)
                }, cancellationToken);
                var root = json.RootElement;
                if (root.ValueKind != JsonValueKind.Array)
                {
                    // Hata nesnesi: {"status":"error","err_msg":"..."}
                    logger.LogWarning("PayTR kayıtlı kartları vermedi: {Reason}", Text(root, "err_msg") ?? Text(root, "reason"));
                    return null;
                }
                return root.EnumerateArray().Select(ToStoredCard).Where(card => card is not null).Select(card => card!).ToList();
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                logger.LogWarning(ex, "PayTR kayıtlı kartları okunamadı");
                return null;
            }
        }

        /// <inheritdoc />
        public async Task<bool> DeleteCardAsync(PayTrAccount account, string utoken, string ctoken, CancellationToken cancellationToken = default)
        {
            try
            {
                using var json = await PostJsonAsync(CardDeleteUrl, new Dictionary<string, string>
                {
                    ["merchant_id"] = account.MerchantId,
                    ["ctoken"] = ctoken,
                    ["utoken"] = utoken,
                    ["paytr_token"] = Sign(account, ctoken + utoken + account.MerchantSalt)
                }, cancellationToken);
                if (Text(json.RootElement, "status") == "success")
                    return true;
                logger.LogWarning("PayTR kartı silmedi: {Reason}", Text(json.RootElement, "err_msg") ?? Text(json.RootElement, "reason"));
                return false;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                logger.LogWarning(ex, "PayTR kart silme isteği yapılamadı");
                return false;
            }
        }

        /// <inheritdoc />
        public async Task<PayTrChargeResult> ChargeStoredCardAsync(
            PayTrAccount account, PayTrFormRequest request, string utoken, string ctoken, CancellationToken cancellationToken = default)
        {
            var fields = DirectFields(account, request, non3d: true);
            fields["utoken"] = utoken;
            fields["ctoken"] = ctoken;
            fields["recurring_payment"] = "1";
            // Sonuç yönlendirme yerine cevapta döner; kesin sonuç yine bildirimle gelir
            fields["sync_mode"] = "1";
            try
            {
                using var json = await PostJsonAsync(DirectUrl, fields, cancellationToken);
                var status = Text(json.RootElement, "status");
                var reason = Text(json.RootElement, "reason") ?? Text(json.RootElement, "err_msg") ?? Text(json.RootElement, "msg");
                switch (status)
                {
                    case PayTrChargeStatuses.Success:
                    case PayTrChargeStatuses.Waiting:
                        return new PayTrChargeResult(status, null);
                    case PayTrChargeStatuses.Failed:
                    case "error":
                        logger.LogWarning("PayTR kayıtlı karttan çekmedi: {Reason} (ödeme {MerchantOid})", reason, request.MerchantOid);
                        return new PayTrChargeResult(PayTrChargeStatuses.Failed, string.IsNullOrWhiteSpace(reason) ? "Kart reddedildi." : reason);
                    default:
                        logger.LogWarning("PayTR çekim cevabı anlaşılamadı: {Status} (ödeme {MerchantOid})", status, request.MerchantOid);
                        return new PayTrChargeResult(PayTrChargeStatuses.Unknown, null);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                logger.LogError(ex, "PayTR kayıtlı karttan çekim isteğinin sonucu alınamadı (ödeme {MerchantOid})", request.MerchantOid);
                return new PayTrChargeResult(PayTrChargeStatuses.Unknown, null);
            }
        }

        private async Task<JsonDocument> PostJsonAsync(string url, Dictionary<string, string> fields, CancellationToken cancellationToken)
        {
            using var content = new FormUrlEncodedContent(fields);
            using var response = await httpClientFactory.CreateClient(HttpClientName).PostAsync(url, content, cancellationToken);
            response.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        }

        private static PayTrStoredCard? ToStoredCard(JsonElement card)
        {
            var ctoken = Text(card, "ctoken");
            var last4 = Text(card, "last_4");
            if (string.IsNullOrWhiteSpace(ctoken) || string.IsNullOrWhiteSpace(last4))
                return null;
            return new PayTrStoredCard(
                ctoken,
                last4.Length > 4 ? last4[^4..] : last4,
                Text(card, "schema"),
                Text(card, "c_bank"),
                int.TryParse(Text(card, "month"), NumberStyles.None, CultureInfo.InvariantCulture, out var month) ? month : 0,
                int.TryParse(Text(card, "year"), NumberStyles.None, CultureInfo.InvariantCulture, out var year) ? (year < 100 ? 2000 + year : year) : 0,
                Text(card, "require_cvv") == "1");
        }

        /// <summary>Direkt API'nin kart alanları dışındaki alanları; tutar ondalıklı yazılır (iFrame'deki gibi kuruş değil).</summary>
        private static Dictionary<string, string> DirectFields(PayTrAccount account, PayTrFormRequest request, bool non3d)
        {
            var amount = request.Amount.ToString("0.00", CultureInfo.InvariantCulture);
            var testMode = account.IsTestMode ? "1" : "0";
            var non3dValue = non3d ? "1" : "0";
            return new Dictionary<string, string>
            {
                ["merchant_id"] = account.MerchantId,
                ["user_ip"] = request.UserIp,
                ["merchant_oid"] = request.MerchantOid,
                ["email"] = request.Email,
                ["payment_type"] = CardPaymentType,
                ["payment_amount"] = amount,
                ["currency"] = Currency,
                ["installment_count"] = NoInstallment,
                ["test_mode"] = testMode,
                ["non_3d"] = non3dValue,
                ["paytr_token"] = Sign(account, account.MerchantId + request.UserIp + request.MerchantOid + request.Email + amount
                    + CardPaymentType + NoInstallment + Currency + testMode + non3dValue + account.MerchantSalt),
                ["merchant_ok_url"] = request.ReturnUrl,
                ["merchant_fail_url"] = request.ReturnUrl,
                ["user_name"] = Limit(request.UserName, 60),
                ["user_address"] = Limit(request.Address, 400),
                ["user_phone"] = Limit(request.Phone, 20),
                ["user_basket"] = JsonSerializer.Serialize(BasketRows(request)),
                ["debug_on"] = testMode,
                ["client_lang"] = "tr"
            };
        }

        /// <summary>Sepet satırları: [ad, birim fiyat "0.00", adet]; verilmezse ItemName tek satır.</summary>
        private static IEnumerable<object[]> BasketRows(PayTrFormRequest request) =>
            (request.Basket ?? [new PayTrBasketItem(request.ItemName, request.Amount, 1)])
                .Select(item => new object[] { item.Name, item.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture), item.Quantity });

        /// <summary>PayTR tutarı kuruş olarak ister: 34,56 → 3456.</summary>
        public static long ToKurus(decimal amount) => decimal.ToInt64(Math.Round(amount * 100, 0, MidpointRounding.AwayFromZero));

        private static Dictionary<string, string> BuildForm(PayTrAccount account, PayTrFormRequest request)
        {
            // 1: taksit seçeneği hiç gösterilmez; 0: mağazanın PayTR'deki üst sınırı
            var noInstallment = request.MaxInstallment == 1 ? "1" : "0";
            var maxInstallment = request.MaxInstallment == 1 ? "0" : request.MaxInstallment.ToString(CultureInfo.InvariantCulture);
            var amount = ToKurus(request.Amount).ToString(CultureInfo.InvariantCulture);
            var testMode = account.IsTestMode ? "1" : "0";
            var basket = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(BasketRows(request)));

            return new Dictionary<string, string>
            {
                ["merchant_id"] = account.MerchantId,
                ["user_ip"] = request.UserIp,
                ["merchant_oid"] = request.MerchantOid,
                ["email"] = request.Email,
                ["payment_amount"] = amount,
                ["currency"] = Currency,
                ["user_basket"] = basket,
                ["no_installment"] = noInstallment,
                ["max_installment"] = maxInstallment,
                ["paytr_token"] = Sign(account, account.MerchantId + request.UserIp + request.MerchantOid + request.Email + amount + basket
                    + noInstallment + maxInstallment + Currency + testMode + account.MerchantSalt),
                ["user_name"] = Limit(request.UserName, 60),
                ["user_address"] = Limit(request.Address, 400),
                ["user_phone"] = Limit(request.Phone, 20),
                ["merchant_ok_url"] = request.ReturnUrl,
                ["merchant_fail_url"] = request.ReturnUrl,
                ["test_mode"] = testMode,
                ["debug_on"] = testMode,
                ["timeout_limit"] = request.TimeoutMinutes.ToString(CultureInfo.InvariantCulture),
                ["lang"] = "tr"
            };
        }

        private static string Sign(PayTrAccount account, string value) =>
            Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(account.MerchantKey), Encoding.UTF8.GetBytes(value)));

        private static string Limit(string value, int length) => value.Length > length ? value[..length] : value;
    }
}
