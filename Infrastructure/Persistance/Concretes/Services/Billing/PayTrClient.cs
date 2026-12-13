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
    /// <summary>PayTR iFrame API (https://dev.paytr.com/iframe-api). Kart bilgisi PayTR'nin formuna girilir, bize gelmez.</summary>
    public sealed class PayTrClient(IHttpClientFactory httpClientFactory, ILogger<PayTrClient> logger) : IPayTrClient
    {
        public const string HttpClientName = "paytr";
        private const string TokenUrl = "https://www.paytr.com/odeme/api/get-token";
        private const string IframeUrl = "https://www.paytr.com/odeme/guvenli/";
        private const string StatusUrl = "https://www.paytr.com/odeme/durum-sorgu";
        private const string Currency = "TL";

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

        /// <summary>PayTR tutarı kuruş olarak ister: 34,56 → 3456.</summary>
        public static long ToKurus(decimal amount) => decimal.ToInt64(Math.Round(amount * 100, 0, MidpointRounding.AwayFromZero));

        private static Dictionary<string, string> BuildForm(PayTrAccount account, PayTrFormRequest request)
        {
            // 1: taksit seçeneği hiç gösterilmez; 0: mağazanın PayTR'deki üst sınırı
            var noInstallment = request.MaxInstallment == 1 ? "1" : "0";
            var maxInstallment = request.MaxInstallment == 1 ? "0" : request.MaxInstallment.ToString(CultureInfo.InvariantCulture);
            var amount = ToKurus(request.Amount).ToString(CultureInfo.InvariantCulture);
            var testMode = account.IsTestMode ? "1" : "0";
            var basket = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(
                (request.Basket ?? [new PayTrBasketItem(request.ItemName, request.Amount, 1)])
                    .Select(item => new object[] { item.Name, item.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture), item.Quantity })));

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
