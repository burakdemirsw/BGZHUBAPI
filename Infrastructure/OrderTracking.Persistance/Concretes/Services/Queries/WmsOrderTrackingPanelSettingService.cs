using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Company;
using Application.Services;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using OrderTracking.Persistance.Concretes.Services.Return;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Queries
{
    /// <inheritdoc />
    public sealed class WmsOrderTrackingPanelSettingService : IWmsOrderTrackingPanelSettingService
    {
        private const int MaxBrandNameLength = 100;
        private const int MaxUrlLength = 500;
        private const int MaxTitleLength = 80;
        private const int MaxDescriptionLength = 200;
        private const int MaxEmailLength = 200;
        private const int MaxSmsLength = 600;

        // Tanım yoksa geçerli olan süreler; ayarı okuyan servislerdeki varsayılanlarla aynıdır.
        private const int DefaultCodeLifetimeSeconds = 120;
        private const int DefaultResendSeconds = 60;
        private const int DefaultLinkLifetimeDays = 30;
        private const int DefaultReturnRequestDayLimit = 30;
        private const int DefaultReturnClaimValidDayLimit = 15;

        private static readonly Regex ColorPattern = new("^#[0-9a-f]{6}$", RegexOptions.Compiled);

        /// <summary>444'lü hatlar dahil: rakam, boşluk, artı, parantez ve tire.</summary>
        private static readonly Regex PhonePattern = new(@"^\+?[0-9 ()\-]{7,20}$", RegexOptions.Compiled);

        private readonly WmsHubDbContext _context;
        private readonly ICompanySettingService _companySettingService;
        private readonly ICompanyAccessService _companyAccessService;
        private readonly IWmsReturnClaimOrderStatusSettingService _orderStatusSettingService;
        private readonly IWmsOrderTrackingPromotionService _promotionService;
        private readonly IWmsReturnClaimExcludedProductService _excludedProductService;

        public WmsOrderTrackingPanelSettingService(
            WmsHubDbContext context,
            ICompanySettingService companySettingService,
            ICompanyAccessService companyAccessService,
            IWmsReturnClaimOrderStatusSettingService orderStatusSettingService,
            IWmsOrderTrackingPromotionService promotionService,
            IWmsReturnClaimExcludedProductService excludedProductService)
        {
            _context = context;
            _companySettingService = companySettingService;
            _companyAccessService = companyAccessService;
            _orderStatusSettingService = orderStatusSettingService;
            _promotionService = promotionService;
            _excludedProductService = excludedProductService;
        }

        /// <summary>Takip ekranı ayarının kaydedilecek değeri. Fallback: tanımda varsayılan yoksa geçerli olan değer.</summary>
        private sealed record PanelValue(string Key, string Label, string? Value, string? Fallback = null);

        /// <inheritdoc />
        public async Task<WmsOrderTrackingPanelSettingsResponse> GetAsync(
            Guid userId,
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, companyId, cancellationToken);
            return await ReadAsync(companyId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<WmsOrderTrackingPanelSettingsResponse> SaveAsync(
            Guid userId,
            SaveWmsOrderTrackingPanelSettingsRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, request.CompanyId, cancellationToken);

            // İki ayar deposu ayrı bağlamlardadır: ikisi de yazmadan önce doğrulanır ki biri kaydedilip diğeri kalmasın.
            var panelValues = NormalizePanelValues(request);
            var companyValues = await ResolveChangedCompanyValuesAsync(request);
            await ApplyPanelValuesAsync(userId, request.CompanyId, panelValues, cancellationToken);
            if (request.OrderStatusSettings is not null)
                await _orderStatusSettingService.ApplyAsync(
                    userId, request.CompanyId, request.OrderStatusSettings, cancellationToken);
            if (request.Promotion is not null)
                await _promotionService.ApplyAsync(userId, request.CompanyId, request.Promotion, cancellationToken);
            if (request.ReturnExcludedProducts is not null)
                await _excludedProductService.ApplyAsync(
                    userId, request.CompanyId, request.ReturnExcludedProducts, cancellationToken);

            if (companyValues.Count > 0)
                await _companySettingService.UpdateByCompanyIdAsync(
                    request.CompanyId, new UpdateCompanySettingsRequest(companyValues));
            await _context.SaveChangesAsync(cancellationToken);

            return await ReadAsync(request.CompanyId, cancellationToken);
        }

        // ── Okuma ──

        private async Task<WmsOrderTrackingPanelSettingsResponse> ReadAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var companyName = await _context.Set<CompanyRef>().AsNoTracking()
                .Where(c => c.Id == companyId)
                .Select(c => c.Name)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.CompanyNotFound;

            var rows = await _context.Set<WmsOrderTrackingSettingDefinition>().AsNoTracking()
                .Where(d => d.IsActive)
                .Select(d => new
                {
                    d.SettingKey,
                    d.DefaultValue,
                    Value = _context.Set<WmsOrderTrackingSetting>()
                        .Where(v => v.CompanyId == companyId && v.SettingKey == d.SettingKey)
                        .Select(v => v.SettingValue)
                        .FirstOrDefault()
                })
                .ToListAsync(cancellationToken);
            var defaults = rows.ToDictionary(r => r.SettingKey, r => r.DefaultValue);
            var values = rows.ToDictionary(r => r.SettingKey, r => r.Value ?? r.DefaultValue);

            string? Text(string key) => NullIfEmpty(values.GetValueOrDefault(key));
            string DefaultText(string key, string fallback) => NullIfEmpty(defaults.GetValueOrDefault(key)) ?? fallback;
            bool IsSmsEnabled(WmsReturnClaimSmsType smsType) =>
                WmsOrderTrackingSettingQueries.IsEnabled(values.GetValueOrDefault(smsType.EnabledKey));

            var defaultSms = new WmsReturnClaimSmsTemplatesDto(
                DefaultText(WmsOrderTrackingSettingKeys.ReturnClaimCreatedSmsTemplate, WmsReturnClaimSmsDefaults.Created),
                DefaultText(WmsOrderTrackingSettingKeys.ReturnClaimApprovedSmsTemplate, WmsReturnClaimSmsDefaults.Approved),
                DefaultText(WmsOrderTrackingSettingKeys.ReturnClaimRejectedSmsTemplate, WmsReturnClaimSmsDefaults.Rejected));
            var company = await _companySettingService.GetValuesAsync(companyId);
            var orderStatusSettings = await _orderStatusSettingService.GetAsync(companyId, cancellationToken);
            var promotion = await _promotionService.GetAsync(companyId, cancellationToken);
            var excludedProducts = await _excludedProductService.GetAsync(companyId, cancellationToken);

            return new WmsOrderTrackingPanelSettingsResponse(
                companyName,
                Text(WmsOrderTrackingSettingKeys.BrandName),
                Text(WmsOrderTrackingSettingKeys.LogoUrl),
                Text(WmsOrderTrackingSettingKeys.AccentColor),
                Text(WmsOrderTrackingSettingKeys.SearchTitle),
                Text(WmsOrderTrackingSettingKeys.SearchDescription),
                Text(WmsOrderTrackingSettingKeys.SupportPhone),
                Text(WmsOrderTrackingSettingKeys.SupportWhatsapp),
                Text(WmsOrderTrackingSettingKeys.SupportEmail),
                Text(WmsOrderTrackingSettingKeys.PrivacyNoticeUrl),
                company.GetInt(CompanySettingKeys.VerificationCodeLifetimeSeconds, DefaultCodeLifetimeSeconds),
                company.GetInt(CompanySettingKeys.VerificationCodeResendIntervalSeconds, DefaultResendSeconds),
                company.GetInt(CompanySettingKeys.OrderTrackingLinkLifetimeDays, DefaultLinkLifetimeDays),
                company.GetBool(CompanySettingKeys.ReturnClaimRequestEnabled, true),
                company.GetInt(CompanySettingKeys.ReturnClaimRequestDayLimit, DefaultReturnRequestDayLimit),
                int.TryParse(Text(WmsOrderTrackingSettingKeys.ReturnClaimValidDayLimit), out var validDays) && validDays > 0
                    ? validDays
                    : DefaultReturnClaimValidDayLimit,
                new WmsReturnClaimSmsTemplatesDto(
                    Text(WmsOrderTrackingSettingKeys.ReturnClaimCreatedSmsTemplate) ?? defaultSms.Created,
                    Text(WmsOrderTrackingSettingKeys.ReturnClaimApprovedSmsTemplate) ?? defaultSms.Approved,
                    Text(WmsOrderTrackingSettingKeys.ReturnClaimRejectedSmsTemplate) ?? defaultSms.Rejected),
                defaultSms,
                new WmsReturnClaimSmsEnabledDto(
                    IsSmsEnabled(WmsReturnClaimSmsType.Created),
                    IsSmsEnabled(WmsReturnClaimSmsType.Approved),
                    IsSmsEnabled(WmsReturnClaimSmsType.Rejected)),
                orderStatusSettings,
                promotion,
                company.GetBool(CompanySettingKeys.ReturnClaimRequiresDelivery, false),
                excludedProducts,
                OrderVerifyMethods.Normalize(Text(WmsOrderTrackingSettingKeys.OrderVerifyMethod)) ?? OrderVerifyMethods.Both,
                OrderTrackingPanelThemes.Normalize(Text(WmsOrderTrackingSettingKeys.PanelTheme)) ?? OrderTrackingPanelThemes.Classic);
        }

        // ── Kayıt ──

        /// <summary>
        /// Yalnız değişen şirket ayarları yazılır: dokunulmayan süre şirketin kendi değeri gibi saklanmaz, tanımın
        /// varsayılanı sonradan değişirse şirket de onu kullanır.
        /// </summary>
        private async Task<List<CompanySettingValueRequest>> ResolveChangedCompanyValuesAsync(
            SaveWmsOrderTrackingPanelSettingsRequest request)
        {
            EnsureRange("Doğrulama kodunun süresi", request.VerificationCodeLifetimeSeconds, 30, 900, "saniye");
            EnsureRange("Yeni kod için bekleme süresi", request.VerificationResendSeconds, 0, 900, "saniye");
            EnsureRange("Sipariş bağlantısının süresi", request.LinkLifetimeDays, 1, 365, "gün");
            EnsureRange("İade talebi süresi", request.ReturnRequestDayLimit, 0, 365, "gün");

            var current = await _companySettingService.GetValuesAsync(request.CompanyId);
            var changes = new List<CompanySettingValueRequest>();

            void AddInt(string key, int value, int fallback)
            {
                if (current.GetInt(key, fallback) != value)
                    changes.Add(new CompanySettingValueRequest(key, value.ToString(CultureInfo.InvariantCulture)));
            }

            AddInt(CompanySettingKeys.VerificationCodeLifetimeSeconds, request.VerificationCodeLifetimeSeconds, DefaultCodeLifetimeSeconds);
            AddInt(CompanySettingKeys.VerificationCodeResendIntervalSeconds, request.VerificationResendSeconds, DefaultResendSeconds);
            AddInt(CompanySettingKeys.OrderTrackingLinkLifetimeDays, request.LinkLifetimeDays, DefaultLinkLifetimeDays);
            AddInt(CompanySettingKeys.ReturnClaimRequestDayLimit, request.ReturnRequestDayLimit, DefaultReturnRequestDayLimit);
            if (current.GetBool(CompanySettingKeys.ReturnClaimRequestEnabled, true) != request.IsReturnRequestEnabled)
                changes.Add(new CompanySettingValueRequest(
                    CompanySettingKeys.ReturnClaimRequestEnabled, request.IsReturnRequestEnabled ? "true" : "false"));
            if (request.ReturnRequiresDelivery is { } requiresDelivery
                && current.GetBool(CompanySettingKeys.ReturnClaimRequiresDelivery, false) != requiresDelivery)
                changes.Add(new CompanySettingValueRequest(
                    CompanySettingKeys.ReturnClaimRequiresDelivery, requiresDelivery ? "true" : "false"));

            return changes;
        }

        /// <summary>Kayıtları izlenen bağlama işler; yazma çağıranın SaveChanges'indedir.</summary>
        private async Task ApplyPanelValuesAsync(
            Guid userId,
            Guid companyId,
            List<PanelValue> panelValues,
            CancellationToken cancellationToken)
        {
            var keys = panelValues.Select(v => v.Key).ToList();
            var defaults = await _context.Set<WmsOrderTrackingSettingDefinition>().AsNoTracking()
                .Where(d => d.IsActive && keys.Contains(d.SettingKey))
                .ToDictionaryAsync(d => d.SettingKey, d => d.DefaultValue, cancellationToken);
            var rows = await _context.Set<WmsOrderTrackingSetting>()
                .Where(s => s.CompanyId == companyId && keys.Contains(s.SettingKey))
                .ToDictionaryAsync(s => s.SettingKey, cancellationToken);
            var now = DateTime.UtcNow;

            foreach (var item in panelValues)
            {
                var row = rows.GetValueOrDefault(item.Key);
                var defaultValue = NullIfEmpty(defaults.GetValueOrDefault(item.Key)) ?? item.Fallback;

                if (item.Value is null || item.Value == defaultValue)
                {
                    if (row is not null)
                        _context.Set<WmsOrderTrackingSetting>().Remove(row);
                    continue;
                }

                if (!defaults.ContainsKey(item.Key))
                    throw WmsErrors.OrderTrackingPanelSettingUndefined(item.Label);

                if (row is null)
                {
                    _context.Set<WmsOrderTrackingSetting>().Add(new WmsOrderTrackingSetting
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = companyId,
                        SettingKey = item.Key,
                        SettingValue = item.Value,
                        CreatedUserId = userId,
                        LastUpdatedUserId = userId,
                        CreatedDate = now,
                        UpdatedDate = now
                    });
                }
                else if (row.SettingValue != item.Value)
                {
                    row.SettingValue = item.Value;
                    row.LastUpdatedUserId = userId;
                    row.UpdatedDate = now;
                }
            }
        }

        // ── Doğrulama ──

        private static List<PanelValue> NormalizePanelValues(SaveWmsOrderTrackingPanelSettingsRequest request)
        {
            EnsureRange("İade talebinin geçerlilik süresi", request.ReturnClaimValidDayLimit, 1, 365, "gün");
            var sms = request.SmsTemplates ?? new WmsReturnClaimSmsTemplatesDto(null, null, null);
            List<PanelValue> smsSwitches = request.SmsEnabled is not { } enabled
                ? []
                :
                [
                    SwitchValue(WmsReturnClaimSmsType.Created, "Talep alındı SMS'i", enabled.Created),
                    SwitchValue(WmsReturnClaimSmsType.Approved, "Talep onaylandı SMS'i", enabled.Approved),
                    SwitchValue(WmsReturnClaimSmsType.Rejected, "Talep reddedildi SMS'i", enabled.Rejected)
                ];

            List<PanelValue> verifyMethod = request.VerifyMethod is null
                ? []
                :
                [
                    new(WmsOrderTrackingSettingKeys.OrderVerifyMethod, "Doğrulama yöntemi",
                        OrderVerifyMethods.Normalize(request.VerifyMethod)
                            ?? throw WmsErrors.OrderTrackingPanelSettingInvalid("Doğrulama yöntemi geçersiz."),
                        OrderVerifyMethods.Both)
                ];

            List<PanelValue> theme = request.Theme is null
                ? []
                :
                [
                    new(WmsOrderTrackingSettingKeys.PanelTheme, "Tasarım",
                        OrderTrackingPanelThemes.Normalize(request.Theme)
                            ?? throw WmsErrors.OrderTrackingPanelSettingInvalid("Tasarım geçersiz."),
                        OrderTrackingPanelThemes.Classic)
                ];

            return
            [
                ..smsSwitches,
                ..verifyMethod,
                ..theme,
                TextValue(WmsOrderTrackingSettingKeys.BrandName, "Marka adı", request.BrandName, MaxBrandNameLength),
                new(WmsOrderTrackingSettingKeys.LogoUrl, "Logo adresi",
                    NormalizeUrl("Logo adresi", request.LogoUrl, isHttpsOnly: false)),
                new(WmsOrderTrackingSettingKeys.AccentColor, "Renk", NormalizeColor(request.AccentColor)),
                TextValue(WmsOrderTrackingSettingKeys.SearchTitle, "Karşılama başlığı", request.SearchTitle, MaxTitleLength),
                TextValue(WmsOrderTrackingSettingKeys.SearchDescription, "Karşılama açıklaması", request.SearchDescription, MaxDescriptionLength),
                new(WmsOrderTrackingSettingKeys.SupportPhone, "Destek telefonu", NormalizePhone(request.SupportPhone)),
                new(WmsOrderTrackingSettingKeys.SupportWhatsapp, "WhatsApp numarası", NormalizeWhatsapp(request.SupportWhatsapp)),
                new(WmsOrderTrackingSettingKeys.SupportEmail, "Destek e-postası", NormalizeEmail(request.SupportEmail)),
                new(WmsOrderTrackingSettingKeys.PrivacyNoticeUrl, "KVKK metni",
                    NormalizeUrl("KVKK metninin adresi", request.PrivacyNoticeUrl, isHttpsOnly: true)),
                new(WmsOrderTrackingSettingKeys.ReturnClaimValidDayLimit, "İade talebinin geçerlilik süresi",
                    request.ReturnClaimValidDayLimit.ToString(CultureInfo.InvariantCulture),
                    DefaultReturnClaimValidDayLimit.ToString(CultureInfo.InvariantCulture)),
                TextValue(WmsOrderTrackingSettingKeys.ReturnClaimCreatedSmsTemplate, "Talep alındı SMS metni",
                    sms.Created, MaxSmsLength, WmsReturnClaimSmsDefaults.Created),
                TextValue(WmsOrderTrackingSettingKeys.ReturnClaimApprovedSmsTemplate, "Talep onaylandı SMS metni",
                    sms.Approved, MaxSmsLength, WmsReturnClaimSmsDefaults.Approved),
                TextValue(WmsOrderTrackingSettingKeys.ReturnClaimRejectedSmsTemplate, "Talep reddedildi SMS metni",
                    sms.Rejected, MaxSmsLength, WmsReturnClaimSmsDefaults.Rejected)
            ];
        }

        private static PanelValue SwitchValue(WmsReturnClaimSmsType smsType, string label, bool isEnabled) =>
            new(smsType.EnabledKey, label, isEnabled ? "true" : "false", "true");

        private static PanelValue TextValue(string key, string label, string? value, int maxLength, string? fallback = null)
        {
            var text = NullIfEmpty(value);
            if (text?.Length > maxLength)
                throw WmsErrors.OrderTrackingPanelSettingInvalid($"{label} en fazla {maxLength} karakter olabilir.");

            return new PanelValue(key, label, text, fallback);
        }

        private static string? NormalizeUrl(string label, string? value, bool isHttpsOnly)
        {
            var text = NullIfEmpty(value);
            if (text is null)
                return null;

            var isValid = text.Length <= MaxUrlLength
                && Uri.TryCreate(text, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || (!isHttpsOnly && uri.Scheme == Uri.UriSchemeHttp));

            return isValid
                ? text
                : throw WmsErrors.OrderTrackingPanelSettingInvalid($"{label} https:// ile başlayan geçerli bir adres olmalı.");
        }

        private static string? NormalizeColor(string? value)
        {
            var text = NullIfEmpty(value)?.ToLowerInvariant();
            return text is null || ColorPattern.IsMatch(text)
                ? text
                : throw WmsErrors.OrderTrackingPanelSettingInvalid("Renk #RRGGBB biçiminde olmalı.");
        }

        private static string? NormalizePhone(string? value)
        {
            var text = NullIfEmpty(value);
            return text is null || PhonePattern.IsMatch(text)
                ? text
                : throw WmsErrors.OrderTrackingPanelSettingInvalid("Destek telefonu geçerli bir telefon numarası olmalı.");
        }

        /// <summary>wa.me bağlantısı ülke koduyla yalnız rakam ister; ülke kodu yazılmamış numara Türkiye sayılır.</summary>
        private static string? NormalizeWhatsapp(string? value)
        {
            if (NullIfEmpty(value) is not { } text)
                return null;

            var digits = new string(text.Where(char.IsAsciiDigit).ToArray());
            if (digits.StartsWith("00", StringComparison.Ordinal))
                digits = digits[2..];
            else if (digits.Length == 11 && digits[0] == '0')
                digits = "9" + digits;
            else if (digits.Length == 10)
                digits = "90" + digits;

            return digits.Length is >= 11 and <= 15 && digits[0] != '0'
                ? digits
                : throw WmsErrors.OrderTrackingPanelSettingInvalid("WhatsApp numarası geçerli bir telefon numarası olmalı.");
        }

        private static string? NormalizeEmail(string? value)
        {
            var text = NullIfEmpty(value);
            if (text is null)
                return null;

            return text.Length <= MaxEmailLength && MailAddress.TryCreate(text, out var address) && address.Address == text
                ? text
                : throw WmsErrors.OrderTrackingPanelSettingInvalid("Destek e-postası geçerli bir e-posta adresi olmalı.");
        }

        private static void EnsureRange(string label, int value, int min, int max, string unit)
        {
            if (value < min || value > max)
                throw WmsErrors.OrderTrackingPanelSettingInvalid($"{label} {min} ile {max} {unit} arasında olmalı.");
        }

        private static string? NullIfEmpty(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
