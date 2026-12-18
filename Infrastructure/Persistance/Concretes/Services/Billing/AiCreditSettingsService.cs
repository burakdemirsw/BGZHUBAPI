#nullable enable

using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    public sealed class AiCreditSettingsService(
        AIMessageDbContext context,
        IExchangeRateService exchangeRates,
        IMemoryCache cache) : IAiCreditSettingsService
    {
        private const string CacheKey = "billing:ai-credit-settings";
        private const string UsdCurrency = "USD";
        private const string LocalCurrency = "TRY";
        private const int MaxPresetCount = 6;
        private const decimal MaxMarginPercent = 95;
        /// <summary>Gerçek ortalama bu kadar cevaptan azsa gösterilmez.</summary>
        private const int MinSampleAnswers = 20;
        private const int SampleDays = 30;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

        /// <inheritdoc />
        public async Task<AiCreditSetting> GetAsync(CancellationToken cancellationToken = default)
        {
            if (cache.TryGetValue(CacheKey, out AiCreditSetting? cached) && cached is not null)
                return cached;

            var setting = await context.AiCreditSettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == AiCreditSetting.SingleId, cancellationToken) ?? new AiCreditSetting();
            cache.Set(CacheKey, setting, CacheDuration);
            return setting;
        }

        /// <inheritdoc />
        public async Task<AiCreditSettingsResponse> GetDetailAsync(CancellationToken cancellationToken = default)
        {
            var setting = await GetAsync(cancellationToken);
            return new AiCreditSettingsResponse(
                setting.MarginPercent,
                setting.CreditsPerUsd,
                setting.MinLoadUsd,
                setting.MaxLoadUsd,
                AiCreditCalculator.ParsePresets(setting.PresetUsdAmounts),
                setting.LowCreditPercent,
                setting.AnswerCostUsd,
                setting.AllowWithoutPlan,
                await GetUsdRateAsync(cancellationToken),
                await GetActualAnswerCostAsync(cancellationToken),
                setting.ProductCode);
        }

        /// <inheritdoc />
        public async Task SaveAsync(SaveAiCreditSettingsRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            var presets = (request.PresetUsdAmounts ?? []).Distinct().Order().ToList();
            if (request.MarginPercent is < 0 or > MaxMarginPercent
                || request.CreditsPerUsd <= 0
                || request.AnswerCostUsd <= 0
                || request.MinLoadUsd <= 0
                || request.MaxLoadUsd < request.MinLoadUsd
                || request.LowCreditPercent is < 0 or > 90
                || presets.Count > MaxPresetCount
                || presets.Any(p => p < request.MinLoadUsd || p > request.MaxLoadUsd))
                throw AppErrors.AiCreditSettingsInvalid;
            var productCode = request.ProductCode is null ? null : await ResolveProductCodeAsync(request.ProductCode, cancellationToken);

            var setting = await context.AiCreditSettings.FirstOrDefaultAsync(s => s.Id == AiCreditSetting.SingleId, cancellationToken);
            if (setting is null)
            {
                setting = new AiCreditSetting();
                context.AiCreditSettings.Add(setting);
            }

            setting.ProductCode = productCode ?? setting.ProductCode;
            setting.MarginPercent = request.MarginPercent;
            setting.CreditsPerUsd = request.CreditsPerUsd;
            setting.MinLoadUsd = request.MinLoadUsd;
            setting.MaxLoadUsd = request.MaxLoadUsd;
            setting.PresetUsdAmounts = string.Join(',', presets.Select(p => p.ToString("0.##", CultureInfo.InvariantCulture)));
            setting.LowCreditPercent = request.LowCreditPercent;
            setting.AnswerCostUsd = request.AnswerCostUsd;
            setting.AllowWithoutPlan = request.AllowWithoutPlan;
            setting.UpdatedUserId = userId;
            setting.UpdatedDate = DateTime.Now;
            await context.SaveChangesAsync(cancellationToken);

            cache.Remove(CacheKey);
        }

        /// <inheritdoc />
        public async Task<AiCreditQuote> QuoteAsync(decimal amountTry, CancellationToken cancellationToken = default)
        {
            var setting = await GetAsync(cancellationToken);
            var rate = await GetUsdRateAsync(cancellationToken) ?? throw AppErrors.ExchangeRateUnavailable;
            return BuildQuote(amountTry, LocalCurrency, amountTry, AiCreditCalculator.CreditUsdOf(amountTry / rate, setting), rate, setting);
        }

        /// <inheritdoc />
        public async Task<AiCreditQuote> QuoteUsdAsync(decimal amountUsd, CancellationToken cancellationToken = default)
        {
            var setting = await GetAsync(cancellationToken);
            var rate = await GetUsdRateAsync(cancellationToken) ?? throw AppErrors.ExchangeRateUnavailable;
            var amountTry = Math.Round(amountUsd * rate, 2, MidpointRounding.AwayFromZero);
            return BuildQuote(amountUsd, UsdCurrency, amountTry, AiCreditCalculator.CreditUsdOf(amountUsd, setting), rate, setting);
        }

        /// <inheritdoc />
        public async Task<AiCreditLoadOptions?> GetLoadOptionsAsync(CancellationToken cancellationToken = default)
        {
            var setting = await GetAsync(cancellationToken);
            if (await GetUsdRateAsync(cancellationToken) is not { } rate)
                return null;

            return new AiCreditLoadOptions(
                setting.MinLoadUsd,
                setting.MaxLoadUsd,
                AiCreditCalculator.ParsePresets(setting.PresetUsdAmounts),
                AiCreditCalculator.CreditUsdOf(1, setting) * setting.CreditsPerUsd,
                rate,
                Math.Round(1 / (setting.AnswerCostUsd * setting.CreditsPerUsd), 6),
                setting.ProductCode);
        }

        private static AiCreditQuote BuildQuote(
            decimal listPrice, string listCurrency, decimal amountTry, decimal creditUsd, decimal rate, AiCreditSetting setting) =>
            new(listPrice, listCurrency, amountTry, setting.MarginPercent, rate, creditUsd, AiCreditCalculator.ToCredits(creditUsd, setting));

        /// <summary>Bir lisansta kullanılmayan, geçerli ürün kodu.</summary>
        private async Task<string> ResolveProductCodeAsync(string requestedCode, CancellationToken cancellationToken)
        {
            var code = ProductCodes.Normalize(requestedCode);
            var licence = await context.Plans.Where(p => p.Code == code).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
            return licence is null ? code : throw AppErrors.ProductCodeInUse(code, licence);
        }

        private async Task<decimal?> GetUsdRateAsync(CancellationToken cancellationToken) =>
            await exchangeRates.GetLatestAsync(UsdCurrency, cancellationToken) is { ForexSelling: > 0 } rate ? rate.ForexSelling : null;

        /// <summary>
        /// AI Sohbet cevaplarının kendi maliyetinden (dosya hazırlama dahil). Kısayol gibi modele gitmeyen cevaplar sayılmaz;
        /// sesli sohbetin ses maliyeti cevaba bağlı olmadığından girmez.
        /// </summary>
        private async Task<decimal?> GetActualAnswerCostAsync(CancellationToken cancellationToken)
        {
            var from = DateTime.Now.AddDays(-SampleDays);
            var sample = await context.Database.SqlQuery<AnswerCostSample>($"""
                SELECT ISNULL(SUM(m.CostUsd), 0) AS CostUsd, COUNT(*) AS AnswerCount
                FROM dbo.AiMessages m
                WHERE m.Role = N'assistant' AND m.ToolName IS NULL AND m.CostUsd > 0 AND m.CreatedDate >= {from}
                """).SingleAsync(cancellationToken);
            return sample.AnswerCount >= MinSampleAnswers && sample.CostUsd > 0 ? Math.Round(sample.CostUsd / sample.AnswerCount, 5) : null;
        }

        private sealed record AnswerCostSample(decimal CostUsd, int AnswerCount);
    }
}
