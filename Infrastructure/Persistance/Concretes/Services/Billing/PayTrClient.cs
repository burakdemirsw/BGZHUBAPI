#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>PayTR iFrame API (https://dev.paytr.com/iframe-api). Kart bilgisi PayTR'nin formuna girilir, bize gelmez.</summary>
    public sealed class PayTrClient(IHttpClientFactory httpClientFactory, IOptions<PayTrOptions> options, ILogger<PayTrClient> logger) : IPayTrClient
    {
        public const string HttpClientName = "paytr";
        private const string TokenUrl = "https://www.paytr.com/odeme/api/get-token";
        private const string IframeUrl = "https://www.paytr.com/odeme/guvenli/";
        private const string NoInstallment = "1";
        private const string MaxInstallment = "0";
        private const string Currency = "TL";

        private readonly PayTrOptions _options = options.Value;

        /// <inheritdoc />
        public bool IsConfigured => _options.IsConfigured;

        /// <inheritdoc />
        public async Task<string> CreateIframeUrlAsync(PayTrFormRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                using var content = new FormUrlEncodedContent(BuildForm(request));
                using var response = await httpClientFactory.CreateClient(HttpClientName).PostAsync(TokenUrl, content, cancellationToken);
                response.EnsureSuccessStatusCode();

                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (json.RootElement.GetProperty("status").GetString() == "success")
                    return IframeUrl + json.RootElement.GetProperty("token").GetString();

                var reason = json.RootElement.TryGetProperty("reason", out var value) ? value.GetString() : null;
                logger.LogWarning("PayTR ödeme formunu açmadı: {Reason} (ödeme {MerchantOid})", reason, request.MerchantOid);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException
                || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                logger.LogError(ex, "PayTR'ye ulaşılamadı (ödeme {MerchantOid})", request.MerchantOid);
            }

            throw AppErrors.PaymentFormUnavailable;
        }

        /// <inheritdoc />
        public bool IsCallbackValid(PayTrCallback callback)
        {
            if (!IsConfigured || string.IsNullOrEmpty(callback.Hash))
                return false;

            var expected = Sign(callback.MerchantOid + _options.MerchantSalt + callback.Status + callback.TotalAmount);
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(callback.Hash));
        }

        /// <summary>PayTR tutarı kuruş olarak ister: 34,56 → 3456.</summary>
        public static long ToKurus(decimal amount) => decimal.ToInt64(Math.Round(amount * 100, 0, MidpointRounding.AwayFromZero));

        private Dictionary<string, string> BuildForm(PayTrFormRequest request)
        {
            var amount = ToKurus(request.Amount).ToString(CultureInfo.InvariantCulture);
            var testMode = _options.TestMode ? "1" : "0";
            var basket = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new object[]
            {
                new object[] { request.ItemName, request.Amount.ToString("0.00", CultureInfo.InvariantCulture), 1 }
            }));

            return new Dictionary<string, string>
            {
                ["merchant_id"] = _options.MerchantId,
                ["user_ip"] = request.UserIp,
                ["merchant_oid"] = request.MerchantOid,
                ["email"] = request.Email,
                ["payment_amount"] = amount,
                ["currency"] = Currency,
                ["user_basket"] = basket,
                ["no_installment"] = NoInstallment,
                ["max_installment"] = MaxInstallment,
                ["paytr_token"] = Sign(_options.MerchantId + request.UserIp + request.MerchantOid + request.Email + amount + basket
                    + NoInstallment + MaxInstallment + Currency + testMode + _options.MerchantSalt),
                ["user_name"] = Limit(request.UserName, 60),
                ["user_address"] = Limit(request.Address, 400),
                ["user_phone"] = Limit(request.Phone, 20),
                ["merchant_ok_url"] = request.ReturnUrl,
                ["merchant_fail_url"] = request.ReturnUrl,
                ["test_mode"] = testMode,
                ["debug_on"] = testMode,
                ["lang"] = "tr"
            };
        }

        private string Sign(string value) =>
            Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(_options.MerchantKey), Encoding.UTF8.GetBytes(value)));

        private static string Limit(string value, int length) => value.Length > length ? value[..length] : value;
    }
}
