using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.OrderImport
{
    /// <summary>
    /// Normalize edilmiş siparişi WMS tablolarına açar. Tek siparişte ~20 tabloya yazıldığı ve hepsinin
    /// tek transaction'da kalması gerektiği için repository yerine doğrudan <see cref="WmsDbContext"/> kullanır;
    /// tüm yazma yine bu servisin içindedir, controller'a sızmaz.
    ///
    /// Akış: gelen kutusu (hash ile tekrar önleme) → müşteri kartı + iletişim + adresler + varsayılanlar
    /// → ürün / renk / beden / varyant / barkod → sipariş başlığı → sipariş adres kopyaları → satırlar + tutarlar → kargo.
    /// </summary>
    public sealed class WmsOrderImportService : IWmsOrderImportService
    {
        private const string TrLang = WmsDefaults.LangCode;

        private readonly WmsDbContext _context;
        private readonly WmsOrderSyncOptions _options;
        private readonly ILogger<WmsOrderImportService> _logger;

        // Nadiren değişen kod tabloları scope ömrünce bir kez okunur (senkronda yüzlerce sipariş art arda gelir).
        private Dictionary<string, (string CityCode, string StateCode)>? _cities;
        private Dictionary<string, string>? _districts;
        private HashSet<string>? _countries;
        private HashSet<string>? _currencies;
        private HashSet<string>? _shipmentMethods;
        private Dictionary<string, WmsOrderStatusMapping>? _statusMappings;
        private Dictionary<string, WmsPaymentMethodMapping>? _paymentMappings;
        private readonly Dictionary<Guid, Dictionary<string, string>> _deliveryMappings = new();
        private readonly Dictionary<Guid, (string? OfficeCode, string? WarehouseCode)> _defaultWarehouses = new();

        public WmsOrderImportService(
            WmsDbContext context,
            IOptions<WmsOrderSyncOptions> options,
            ILogger<WmsOrderImportService> logger)
        {
            _context = context;
            _options = options.Value;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<WmsOrderImportResult> ImportAsync(Guid companyId, WmsOrderImportRequest request, Guid? userId, CancellationToken cancellationToken = default)
        {
            Validate(request);

            var provider = request.SourceProvider.Trim().ToLowerInvariant();
            var sourceOrderKey = request.SourceOrderKey.Trim();
            var payloadHash = WmsImportText.Sha256Hex(request.RawPayload ?? JsonSerializer.Serialize(request));

            // Gelen kutusu transaction dışında yazılır: aktarım patlasa da ham kayıt ve hata izi kalır.
            var inbox = await _context.Set<WmsIntegrationInbox>()
                .FirstOrDefaultAsync(x => x.CompanyId == companyId && x.SourceProvider == provider && x.PayloadHash == payloadHash, cancellationToken);

            if (inbox is not null && inbox.Status == (byte)WmsInboxStatus.Processed)
            {
                var existing = await _context.Set<WmsOrder>().AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CompanyId == companyId && x.SourceProvider == provider && x.SourceOrderKey == sourceOrderKey, cancellationToken);
                if (existing is not null)
                {
                    return new WmsOrderImportResult(existing.Id, existing.OrderNumber, provider, sourceOrderKey, false, true,
                        existing.CurrAccCode, 0, ["Aynı içerik daha önce işlendi (PayloadHash eşleşti); atlandı."]);
                }
            }

            var now = DateTime.UtcNow;
            if (inbox is null)
            {
                inbox = new WmsIntegrationInbox
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    SourceProvider = provider,
                    CompanyExtensionId = request.CompanyExtensionId,
                    SyncSource = request.SyncSource,
                    EntityType = (byte)WmsIntegrationEntityType.Order,
                    EventType = "order",
                    ExternalReference = WmsImportText.Truncate(sourceOrderKey, 100),
                    Payload = request.RawPayload ?? JsonSerializer.Serialize(request),
                    PayloadHash = payloadHash,
                    Status = (byte)WmsInboxStatus.Pending,
                    ReceivedDate = now,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                };
                _context.Add(inbox);
            }
            else
            {
                inbox.RetryCount++;
                inbox.Status = (byte)WmsInboxStatus.Pending;
                inbox.ErrorMessage = null;
                inbox.UpdatedDate = now;
                inbox.LastUpdatedUserId = userId;
            }

            await _context.SaveChangesAsync(cancellationToken);
            var inboxId = inbox.Id;
            _context.ChangeTracker.Clear();

            // EnableRetryOnFailure açık olduğu için kullanıcı transaction'ı execution strategy içinde açılmalıdır.
            var strategy = _context.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async ct =>
                {
                    _context.ChangeTracker.Clear();
                    await using var transaction = await _context.Database.BeginTransactionAsync(ct);

                    var ctx = new ImportContext(companyId, provider, sourceOrderKey, userId, DateTime.UtcNow, request);

                    await LoadLookupsAsync(ctx, ct);
                    var customer = await UpsertCustomerAsync(ctx, ct);
                    var (order, isCreated, isStale) = await UpsertOrderHeaderAsync(ctx, customer, ct);

                    if (isStale)
                    {
                        // Müşteri kartı yine tazelenir; yalnızca sipariş eski veriyle ezilmez.
                        await MarkInboxAsync(inboxId, WmsInboxStatus.Ignored, "Sağlayıcıdaki değişiklik tarihi mevcut kayıttan eski; güncellenmedi.", ct);
                        await _context.SaveChangesAsync(ct);
                        await transaction.CommitAsync(ct);
                        return new WmsOrderImportResult(order.Id, order.OrderNumber, provider, sourceOrderKey, false, true,
                            order.CurrAccCode, 0, ["Sağlayıcıdaki değişiklik tarihi mevcut kayıttan eski; güncellenmedi."]);
                    }

                    await UpsertOrderAddressesAsync(ctx, order, ct);
                    var lineCount = await UpsertLinesAsync(ctx, order, ct);
                    await UpsertCargoAsync(ctx, order, ct);
                    await MarkInboxAsync(inboxId, WmsInboxStatus.Processed, null, ct);

                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);

                    _logger.LogInformation("WMS sipariş aktarıldı. Company={CompanyId}, Provider={Provider}, Key={Key}, OrderNumber={OrderNumber}, Created={Created}",
                        companyId, provider, sourceOrderKey, order.OrderNumber, isCreated);

                    return new WmsOrderImportResult(order.Id, order.OrderNumber, provider, sourceOrderKey, isCreated, false,
                        order.CurrAccCode, lineCount, ctx.Warnings);
                }, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "WMS sipariş aktarımı başarısız. Company={CompanyId}, Provider={Provider}, Key={Key}", companyId, provider, sourceOrderKey);
                _context.ChangeTracker.Clear();
                try
                {
                    await MarkInboxAsync(inboxId, WmsInboxStatus.Error, ex.Message, cancellationToken);
                    await _context.SaveChangesAsync(cancellationToken);
                }
                catch (Exception inboxEx)
                {
                    // Gelen kutusu yazılamazsa (ör. bağlantı koptu) asıl hata gizlenmesin.
                    _logger.LogWarning(inboxEx, "Gelen kutusu hata durumu yazılamadı. InboxId={InboxId}", inboxId);
                }
                throw;
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // DOĞRULAMA ve KOD TABLOLARI
        // ══════════════════════════════════════════════════════════════════════════════

        private static void Validate(WmsOrderImportRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (string.IsNullOrWhiteSpace(request.SourceProvider))
                throw WmsErrors.OrderImportInvalidRequest("SourceProvider zorunludur.");
            if (string.IsNullOrWhiteSpace(request.SourceOrderKey))
                throw WmsErrors.OrderImportInvalidRequest("SourceOrderKey zorunludur.");
            if (string.IsNullOrWhiteSpace(request.DocumentNumber))
                throw WmsErrors.OrderImportInvalidRequest("DocumentNumber (sağlayıcı sipariş numarası) zorunludur.");
            if (request.Customer is null)
                throw WmsErrors.OrderImportInvalidRequest("Customer zorunludur.");
            if (request.Lines is null || request.Lines.Count == 0)
                throw WmsErrors.OrderImportInvalidRequest("Sipariş en az bir satır içermelidir.");
            if (request.Lines.Any(l => l.Quantity <= 0))
                throw WmsErrors.OrderImportInvalidRequest("Satır miktarı sıfırdan büyük olmalıdır.");
        }

        private async Task LoadLookupsAsync(ImportContext ctx, CancellationToken ct)
        {
            _countries ??= (await _context.Set<WmsCountry>().AsNoTracking().Where(c => c.IsActive).Select(c => c.CountryCode).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            _currencies ??= (await _context.Set<WmsCurrency>().AsNoTracking().Where(c => c.IsActive).Select(c => c.CurrencyCode).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            _shipmentMethods ??= (await _context.Set<WmsShipmentMethod>().AsNoTracking().Where(s => s.IsActive).Select(s => s.ShipmentMethodCode).ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (_cities is null)
            {
                var cities = await (from c in _context.Set<WmsCity>().AsNoTracking()
                                    join d in _context.Set<WmsCityDesc>().AsNoTracking() on c.CityCode equals d.CityCode
                                    where c.IsActive && d.LangCode == TrLang
                                    select new { c.CityCode, c.StateCode, d.CityDescription }).ToListAsync(ct);
                _cities = new Dictionary<string, (string, string)>();
                foreach (var city in cities)
                    _cities.TryAdd(WmsImportText.NormalizeKey(city.CityDescription), (city.CityCode, city.StateCode));

                var districts = await (from d in _context.Set<WmsDistrict>().AsNoTracking()
                                       join dd in _context.Set<WmsDistrictDesc>().AsNoTracking() on d.DistrictCode equals dd.DistrictCode
                                       where d.IsActive && dd.LangCode == TrLang
                                       select new { d.DistrictCode, d.CityCode, dd.DistrictDescription }).ToListAsync(ct);
                _districts = new Dictionary<string, string>();
                foreach (var district in districts)
                    _districts.TryAdd(district.CityCode + "|" + WmsImportText.NormalizeKey(district.DistrictDescription), district.DistrictCode);
            }

            if (_statusMappings is null)
            {
                var mappings = await _context.Set<WmsOrderStatusMapping>().AsNoTracking().ToListAsync(ct);
                _statusMappings = new Dictionary<string, WmsOrderStatusMapping>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in mappings)
                    _statusMappings.TryAdd(m.SourceProvider.Trim() + "|" + m.SourceStatus.Trim(), m);
            }

            if (_paymentMappings is null)
            {
                var mappings = await _context.Set<WmsPaymentMethodMapping>().AsNoTracking().ToListAsync(ct);
                _paymentMappings = new Dictionary<string, WmsPaymentMethodMapping>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in mappings)
                    _paymentMappings.TryAdd(m.SourceProvider.Trim() + "|" + m.SourcePaymentMethod.Trim(), m);
            }

            if (!_deliveryMappings.ContainsKey(ctx.CompanyId))
            {
                var mappings = await _context.Set<WmsDeliveryCompanyMapping>().AsNoTracking()
                    .Where(m => m.CompanyId == ctx.CompanyId).ToListAsync(ct);
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in mappings)
                    dict.TryAdd(m.SourceProvider.Trim() + "|" + m.SourceCargoProviderName.Trim(), m.DeliveryCompanyCode);
                _deliveryMappings[ctx.CompanyId] = dict;
            }

            if (!_defaultWarehouses.ContainsKey(ctx.CompanyId))
            {
                var warehouse = await _context.Set<WmsWarehouse>().AsNoTracking()
                    .Where(w => w.CompanyId == ctx.CompanyId && w.IsActive)
                    .OrderByDescending(w => w.IsDefault)
                    .ThenBy(w => w.WarehouseCode)
                    .FirstOrDefaultAsync(ct);
                _defaultWarehouses[ctx.CompanyId] = (warehouse?.OfficeCode, warehouse?.WarehouseCode);
            }
        }

        private WmsOrderStatusMapping? ResolveStatus(ImportContext ctx, string? sourceStatus)
        {
            var status = WmsImportText.Trim(sourceStatus);
            return status is not null && _statusMappings!.TryGetValue(ctx.Provider + "|" + status, out var mapping) ? mapping : null;
        }

        private (string? CountryCode, string? StateCode, string? CityCode, string? DistrictCode) ResolveGeography(
            ImportContext ctx, string? countryCode, string? cityName, string? districtName)
        {
            var country = WmsImportText.Trim(countryCode)?.ToUpperInvariant();
            if (country is not null && !_countries!.Contains(country))
            {
                ctx.Warn($"Ülke kodu WmsCountry'de yok: {country}");
                country = null;
            }

            string? stateCode = null, cityCode = null, districtCode = null;
            var cityKey = WmsImportText.NormalizeKey(cityName);
            if (cityKey.Length > 0)
            {
                if (_cities!.TryGetValue(cityKey, out var city))
                {
                    cityCode = city.CityCode;
                    stateCode = city.StateCode;

                    var districtKey = WmsImportText.NormalizeKey(districtName);
                    if (districtKey.Length > 0 && !_districts!.TryGetValue(cityCode + "|" + districtKey, out districtCode))
                        ctx.Warn($"İlçe eşleşmedi: {cityName} / {districtName}");
                }
                else
                {
                    ctx.Warn($"İl eşleşmedi: {cityName}");
                }
            }

            return (country, stateCode, cityCode, districtCode);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // MÜŞTERİ: kart, açıklama, iletişim, adresler, varsayılanlar
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<CustomerRef> UpsertCustomerAsync(ImportContext ctx, CancellationToken ct)
        {
            var c = ctx.Request.Customer;
            var companyId = ctx.CompanyId;
            var currAccTypeCode = (byte)WmsCurrAccTypeCode.RetailCustomer;
            var externalId = WmsImportText.Truncate(c.ExternalCustomerId, 100);
            var email = WmsImportText.NormalizeEmail(c.Email);
            var phoneKey = WmsImportText.NormalizePhone(c.Phone);
            var (firstName, lastName) = WmsImportText.SplitName(c.FirstName, c.LastName, c.FullName);
            var isCorporate = c.IsCorporate || !string.IsNullOrWhiteSpace(c.TaxNumber) || !string.IsNullOrWhiteSpace(c.CompanyName);

            var customers = _context.Set<WmsCustomer>();
            WmsCustomer? customer = null;

            // 1) Sağlayıcı müşteri kimliği
            if (externalId is not null)
                customer = await customers.FirstOrDefaultAsync(x => x.CompanyId == companyId && x.SourceProvider == ctx.Provider && x.ExternalCustomerId == externalId, ct);

            // 2) E-posta / 3) telefon ile daha önce açılmış kart
            if (customer is null && email is not null)
                customer = await FindCustomerByCommunicationAsync(companyId, WmsCommunicationType.Email, email, ct);
            if (customer is null && phoneKey is not null)
                customer = await FindCustomerByCommunicationAsync(companyId, WmsCommunicationType.Mobile, phoneKey, ct);

            if (customer is null)
            {
                var currAccCode = await BuildCustomerCodeAsync(ctx, externalId, email, phoneKey, ct);
                customer = new WmsCustomer
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    CurrAccTypeCode = currAccTypeCode,
                    CurrAccCode = currAccCode,
                    OfficeCode = _defaultWarehouses[companyId].OfficeCode,
                    FirstName = WmsImportText.Truncate(firstName, 60),
                    LastName = WmsImportText.Truncate(lastName, 60),
                    IsIndividualAcc = !isCorporate,
                    TaxOffice = WmsImportText.Truncate(c.TaxOffice, 100),
                    TaxNumber = WmsImportText.Truncate(c.TaxNumber, 20),
                    IdentityNum = WmsImportText.Truncate(c.IdentityNumber, 20),
                    IsSubjectToEInvoice = false,
                    DataLanguageCode = WmsImportText.Truncate(c.LanguageCode, 10)?.ToUpperInvariant() ?? TrLang,
                    CurrencyCode = _currencies!.Contains(ctx.Request.CurrencyCode) ? ctx.Request.CurrencyCode.ToUpperInvariant() : WmsDefaults.LocalCurrencyCode,
                    IsSendAdvertSMS = c.AcceptsMarketing ?? false,
                    IsSendAdvertMail = c.AcceptsMarketing ?? false,
                    SourceProvider = ctx.Provider,
                    ExternalCustomerId = externalId,
                    IsActive = true,
                    CreatedUserId = ctx.UserId,
                    LastUpdatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now,
                    UpdatedDate = ctx.Now
                };
                customers.Add(customer);
            }
            else
            {
                // Sağlayıcıdan gelen dolu alanlar kartı tazeler; boş alanlar mevcut değeri ezmez.
                customer.FirstName = WmsImportText.Truncate(firstName, 60) ?? customer.FirstName;
                customer.LastName = WmsImportText.Truncate(lastName, 60) ?? customer.LastName;
                customer.TaxOffice = WmsImportText.Truncate(c.TaxOffice, 100) ?? customer.TaxOffice;
                customer.TaxNumber = WmsImportText.Truncate(c.TaxNumber, 20) ?? customer.TaxNumber;
                customer.IdentityNum = WmsImportText.Truncate(c.IdentityNumber, 20) ?? customer.IdentityNum;
                if (isCorporate)
                    customer.IsIndividualAcc = false;
                if (c.AcceptsMarketing.HasValue)
                {
                    customer.IsSendAdvertSMS = c.AcceptsMarketing.Value;
                    customer.IsSendAdvertMail = c.AcceptsMarketing.Value;
                }
                if (customer.ExternalCustomerId is null && externalId is not null && customer.SourceProvider == ctx.Provider)
                    customer.ExternalCustomerId = externalId;
                customer.LastUpdatedUserId = ctx.UserId;
                customer.UpdatedDate = ctx.Now;
            }

            var reference = new CustomerRef(customer.CurrAccTypeCode, customer.CurrAccCode);

            // Ünvan / görünen ad
            var displayName = WmsImportText.Truncate(isCorporate ? WmsImportText.FirstNonEmpty(c.CompanyName, c.FullName, WmsImportText.JoinName(firstName, lastName))
                                                                  : WmsImportText.FirstNonEmpty(WmsImportText.JoinName(firstName, lastName), c.FullName, c.CompanyName), 200);
            if (displayName is not null)
                await UpsertCurrAccDescAsync(ctx, reference, displayName, ct);

            // İletişim
            Guid? emailId = email is null ? null : await UpsertCommunicationAsync(ctx, reference, WmsCommunicationType.Email, email, c.AcceptsMarketing ?? false, ct);
            Guid? mobileId = phoneKey is null ? null : await UpsertCommunicationAsync(ctx, reference, WmsCommunicationType.Mobile, phoneKey, c.AcceptsMarketing ?? false, ct);

            // Adresler (hash ile; farklı adres yeni satır açar, eskisi sipariş geçmişi için kalır)
            var shipping = ctx.Request.ShippingAddress;
            var billing = ctx.Request.BillingAddress ?? shipping;
            Guid? shippingId = shipping is null ? null : await UpsertCustomerAddressAsync(ctx, reference, WmsAddressType.Shipping, shipping, ct);
            Guid? billingId = billing is null ? null : await UpsertCustomerAddressAsync(ctx, reference, WmsAddressType.Billing, billing, ct);

            await UpsertCurrAccDefaultAsync(ctx, reference, shippingId, billingId, emailId, mobileId, ct);

            return reference with { ShippingAddressId = shippingId, BillingAddressId = billingId, DisplayName = displayName, Email = email, Phone = WmsImportText.Truncate(c.Phone, 50) };
        }

        private async Task<WmsCustomer?> FindCustomerByCommunicationAsync(Guid companyId, WmsCommunicationType type, string address, CancellationToken ct)
        {
            var code = (byte)type;
            var communication = await _context.Set<WmsCustomerCommunication>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.CommunicationTypeCode == code && x.CommAddress == address)
                .OrderByDescending(x => x.UpdatedDate)
                .FirstOrDefaultAsync(ct);
            if (communication is null)
                return null;

            return await _context.Set<WmsCustomer>()
                .FirstOrDefaultAsync(x => x.CompanyId == companyId && x.CurrAccTypeCode == communication.CurrAccTypeCode && x.CurrAccCode == communication.CurrAccCode, ct);
        }

        /// <summary>
        /// Cari kodu deterministiktir: aynı müşteri tekrar geldiğinde aynı kod üretilir.
        /// Öncelik: sağlayıcı müşteri id'si → e-posta → telefon → sipariş anahtarı (misafir).
        /// </summary>
        private async Task<string> BuildCustomerCodeAsync(ImportContext ctx, string? externalId, string? email, string? phoneKey, CancellationToken ct)
        {
            var prefix = ctx.Prefix;
            var code = externalId is not null ? WmsImportText.FitCode(prefix, externalId, 30)
                : email is not null ? prefix + "E" + WmsImportText.ShortHash(email)
                : phoneKey is not null ? WmsImportText.FitCode(prefix + "P", phoneKey, 30)
                : prefix + "G" + WmsImportText.ShortHash(ctx.SourceOrderKey);

            // Farklı bir müşteriye ait aynı kod varsa (ör. sağlayıcı id çakışması) hash'li kod üretilir.
            var exists = await _context.Set<WmsCustomer>().AsNoTracking()
                .AnyAsync(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == (byte)WmsCurrAccTypeCode.RetailCustomer && x.CurrAccCode == code, ct);
            return exists ? prefix + "X" + WmsImportText.ShortHash(code + "|" + ctx.SourceOrderKey) : code;
        }

        private async Task UpsertCurrAccDescAsync(ImportContext ctx, CustomerRef customer, string description, CancellationToken ct)
        {
            var set = _context.Set<WmsCurrAccDesc>();
            var desc = set.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == customer.CurrAccTypeCode && x.CurrAccCode == customer.CurrAccCode && x.LangCode == TrLang)
                ?? await set.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == customer.CurrAccTypeCode && x.CurrAccCode == customer.CurrAccCode && x.LangCode == TrLang, ct);

            if (desc is null)
            {
                set.Add(new WmsCurrAccDesc
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.CompanyId,
                    CurrAccTypeCode = customer.CurrAccTypeCode,
                    CurrAccCode = customer.CurrAccCode,
                    LangCode = TrLang,
                    CurrAccDescription = description,
                    CreatedUserId = ctx.UserId,
                    LastUpdatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now,
                    UpdatedDate = ctx.Now
                });
            }
            else if (!string.Equals(desc.CurrAccDescription, description, StringComparison.Ordinal))
            {
                desc.CurrAccDescription = description;
                desc.LastUpdatedUserId = ctx.UserId;
                desc.UpdatedDate = ctx.Now;
            }
        }

        private async Task<Guid> UpsertCommunicationAsync(ImportContext ctx, CustomerRef customer, WmsCommunicationType type, string address, bool canSendAdvert, CancellationToken ct)
        {
            var code = (byte)type;
            var set = _context.Set<WmsCustomerCommunication>();
            var communication = set.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == customer.CurrAccTypeCode && x.CurrAccCode == customer.CurrAccCode && x.CommunicationTypeCode == code && x.CommAddress == address)
                ?? await set.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == customer.CurrAccTypeCode && x.CurrAccCode == customer.CurrAccCode && x.CommunicationTypeCode == code && x.CommAddress == address, ct);

            if (communication is not null)
            {
                if (canSendAdvert && !communication.CanSendAdvert)
                {
                    communication.CanSendAdvert = true;
                    communication.LastUpdatedUserId = ctx.UserId;
                    communication.UpdatedDate = ctx.Now;
                }
                return communication.Id;
            }

            communication = new WmsCustomerCommunication
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                CurrAccTypeCode = customer.CurrAccTypeCode,
                CurrAccCode = customer.CurrAccCode,
                CommunicationTypeCode = code,
                CommAddress = address,
                CanSendAdvert = canSendAdvert,
                IsConfirmed = false,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            };
            set.Add(communication);
            return communication.Id;
        }

        private async Task<Guid> UpsertCustomerAddressAsync(ImportContext ctx, CustomerRef customer, WmsAddressType type, WmsImportAddress address, CancellationToken ct)
        {
            var geo = ResolveGeography(ctx, address.CountryCode, address.CityName, address.DistrictName);
            var (firstName, lastName) = WmsImportText.SplitName(address.FirstName, address.LastName, address.FullName);
            var addressLine = WmsImportText.Truncate(address.AddressLine, 1000) ?? "-";
            var hash = WmsImportText.Sha256Hex(string.Join("|",
                WmsImportText.NormalizeKey(addressLine),
                WmsImportText.NormalizeKey(address.CityName),
                WmsImportText.NormalizeKey(address.DistrictName),
                WmsImportText.NormalizeKey(address.QuarterName),
                WmsImportText.NormalizeKey(address.PostalCode),
                WmsImportText.NormalizeKey(address.CountryCode),
                WmsImportText.NormalizeKey(firstName),
                WmsImportText.NormalizeKey(lastName),
                WmsImportText.NormalizeKey(address.CompanyName),
                WmsImportText.NormalizeKey(address.TaxNumber)));

            var typeCode = (byte)type;
            var set = _context.Set<WmsCustomerAddress>();
            var existing = set.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == customer.CurrAccTypeCode && x.CurrAccCode == customer.CurrAccCode && x.AddressTypeCode == typeCode && x.AddressHash == hash)
                ?? await set.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == customer.CurrAccTypeCode && x.CurrAccCode == customer.CurrAccCode && x.AddressTypeCode == typeCode && x.AddressHash == hash, ct);

            if (existing is not null)
            {
                // Aynı adres; yalnızca telefon gibi hash dışı alanlar tazelenir.
                existing.RecipientPhone = WmsImportText.Truncate(address.Phone, 50) ?? existing.RecipientPhone;
                existing.ZipCode = WmsImportText.Truncate(address.PostalCode, 20) ?? existing.ZipCode;
                existing.TaxOffice = WmsImportText.Truncate(address.TaxOffice, 100) ?? existing.TaxOffice;
                return existing.Id;
            }

            var entity = new WmsCustomerAddress
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                CurrAccTypeCode = customer.CurrAccTypeCode,
                CurrAccCode = customer.CurrAccCode,
                AddressTypeCode = typeCode,
                ExternalAddressId = WmsImportText.Truncate(address.ExternalAddressId, 100),
                Address = addressLine,
                CountryCode = geo.CountryCode,
                StateCode = geo.StateCode,
                CityCode = geo.CityCode,
                DistrictCode = geo.DistrictCode,
                QuarterName = WmsImportText.Truncate(address.QuarterName, 200),
                CityName = WmsImportText.Truncate(address.CityName, 100),
                DistrictName = WmsImportText.Truncate(address.DistrictName, 100),
                ZipCode = WmsImportText.Truncate(address.PostalCode, 20),
                TaxOffice = WmsImportText.Truncate(address.TaxOffice, 100),
                TaxNumber = WmsImportText.Truncate(address.TaxNumber, 20),
                RecipientFirstName = WmsImportText.Truncate(firstName, 60),
                RecipientLastName = WmsImportText.Truncate(lastName, 60),
                RecipientCompanyName = WmsImportText.Truncate(address.CompanyName, 250),
                RecipientPhone = WmsImportText.Truncate(address.Phone, 50),
                AddressHash = hash,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            };
            set.Add(entity);
            return entity.Id;
        }

        private async Task UpsertCurrAccDefaultAsync(ImportContext ctx, CustomerRef customer, Guid? shippingId, Guid? billingId, Guid? emailId, Guid? mobileId, CancellationToken ct)
        {
            var set = _context.Set<WmsCurrAccDefault>();
            var entity = set.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == customer.CurrAccTypeCode && x.CurrAccCode == customer.CurrAccCode)
                ?? await set.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.CurrAccTypeCode == customer.CurrAccTypeCode && x.CurrAccCode == customer.CurrAccCode, ct);

            if (entity is null)
            {
                entity = new WmsCurrAccDefault
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.CompanyId,
                    CurrAccTypeCode = customer.CurrAccTypeCode,
                    CurrAccCode = customer.CurrAccCode,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(entity);
            }

            // Son siparişteki adres/iletişim müşterinin güncel tercihi sayılır.
            entity.ShippingAddressId = shippingId ?? entity.ShippingAddressId;
            entity.BillingAddressId = billingId ?? entity.BillingAddressId;
            entity.PostalAddressId = shippingId ?? billingId ?? entity.PostalAddressId;
            entity.CommunicationId = emailId ?? entity.CommunicationId;
            entity.EArchiveEMailCommunicationId = emailId ?? entity.EArchiveEMailCommunicationId;
            entity.PersonalMobileId = mobileId ?? entity.PersonalMobileId;
            entity.EArchiveMobileCommunicationId = mobileId ?? entity.EArchiveMobileCommunicationId;
            entity.LastUpdatedUserId = ctx.UserId;
            entity.UpdatedDate = ctx.Now;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // ÜRÜN: ürün kartı, açıklama, renk, beden, varyant, barkod
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Satırın ürününü çözer. Barkod WmsItemBarcodes'ta varsa katalog kaydı esas alınır (Nebim'den gelmiş olabilir);
        /// yoksa sağlayıcı verisinden ürün + renk + beden + varyant + barkod açılır.
        /// </summary>
        private async Task<ItemRef> ResolveItemAsync(ImportContext ctx, WmsImportLine line, CancellationToken ct)
        {
            if (line.IsServiceLine)
            {
                var serviceCode = WmsDefaults.ShippingFeeItemCode;
                await EnsureItemAsync(ctx, serviceCode, line.ProductName ?? "Kargo Ücreti", WmsItemTypeCode.Service, ct);
                await EnsureVariantAsync(ctx, serviceCode, null, null, ct);
                return new ItemRef(serviceCode, null, null);
            }

            var barcode = WmsImportText.Truncate(line.Barcode, 100);
            var barcodes = _context.Set<WmsItemBarcode>();
            if (barcode is not null)
            {
                var existing = barcodes.Local.FirstOrDefault(x => x.CompanyId == ctx.CompanyId && x.Barcode == barcode)
                    ?? await barcodes.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.Barcode == barcode, ct);
                if (existing is not null)
                    return new ItemRef(existing.ItemCode, existing.ColorCode, existing.ItemDim1Code);
            }

            var itemCode = WmsImportText.Truncate(WmsImportText.FirstNonEmpty(line.ModelCode, line.StockCode, barcode, line.ExternalProductId), 100);
            if (itemCode is null)
            {
                ctx.Warn($"Ürün kodu üretilemedi (barkod/stok kodu yok): {line.ProductName}");
                return new ItemRef(null, null, null);
            }

            var colorCode = WmsImportText.Truncate(line.ColorCode, 30) ?? WmsImportText.CodeFromName(line.ColorName, 30);
            var sizeCode = WmsImportText.CodeFromName(line.SizeName, 30);

            await EnsureItemAsync(ctx, itemCode, line.ProductName ?? itemCode, WmsItemTypeCode.Product, ct);
            if (colorCode is not null)
                await EnsureColorAsync(ctx, colorCode, line.ColorName ?? colorCode, ct);
            if (sizeCode is not null)
                await EnsureDim1Async(ctx, sizeCode, line.SizeName ?? sizeCode, ct);
            await EnsureVariantAsync(ctx, itemCode, colorCode, sizeCode, ct);

            if (barcode is not null)
            {
                var hasAnyBarcode = barcodes.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode)
                    || await barcodes.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode, ct);
                barcodes.Add(new WmsItemBarcode
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.CompanyId,
                    Barcode = barcode,
                    BarcodeTypeCode = WmsImportText.BarcodeType(barcode),
                    ItemCode = itemCode,
                    ColorCode = colorCode,
                    ItemDim1Code = sizeCode,
                    Quantity = 1,
                    SourceProvider = ctx.Provider,
                    ExternalVariantId = WmsImportText.Truncate(line.ExternalProductId, 100),
                    IsDefault = !hasAnyBarcode,
                    CreatedUserId = ctx.UserId,
                    LastUpdatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now,
                    UpdatedDate = ctx.Now
                });
            }

            return new ItemRef(itemCode, colorCode, sizeCode);
        }

        private async Task EnsureItemAsync(ImportContext ctx, string itemCode, string description, WmsItemTypeCode type, CancellationToken ct)
        {
            var items = _context.Set<WmsItem>();
            var exists = items.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode)
                || await items.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode, ct);
            if (exists)
                return;

            items.Add(new WmsItem
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemTypeCode = (byte)type,
                ItemCode = itemCode,
                IsActive = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
            _context.Set<WmsItemDescription>().Add(new WmsItemDescription
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemCode = itemCode,
                LangCode = TrLang,
                ItemDescription = WmsImportText.Truncate(description, 500) ?? itemCode,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
        }

        private async Task EnsureColorAsync(ImportContext ctx, string colorCode, string description, CancellationToken ct)
        {
            var colors = _context.Set<WmsColor>();
            var exists = colors.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ColorCode == colorCode)
                || await colors.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ColorCode == colorCode, ct);
            if (exists)
                return;

            colors.Add(new WmsColor
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ColorCode = colorCode,
                SortOrder = 0,
                IsActive = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
            _context.Set<WmsColorDesc>().Add(new WmsColorDesc
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ColorCode = colorCode,
                LangCode = TrLang,
                ColorDescription = WmsImportText.Truncate(description, 200) ?? colorCode,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
        }

        private async Task EnsureDim1Async(ImportContext ctx, string dim1Code, string description, CancellationToken ct)
        {
            var dims = _context.Set<WmsItemDim1>();
            var exists = dims.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ItemDim1Code == dim1Code)
                || await dims.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ItemDim1Code == dim1Code, ct);
            if (exists)
                return;

            dims.Add(new WmsItemDim1
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemDim1Code = dim1Code,
                SortOrder = 0,
                IsActive = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
            _context.Set<WmsItemDim1Desc>().Add(new WmsItemDim1Desc
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemDim1Code = dim1Code,
                LangCode = TrLang,
                ItemDim1Description = WmsImportText.Truncate(description, 200) ?? dim1Code,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
        }

        private async Task EnsureVariantAsync(ImportContext ctx, string itemCode, string? colorCode, string? dim1Code, CancellationToken ct)
        {
            var variants = _context.Set<WmsItemVariant>();
            var exists = variants.Local.Any(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code)
                || await variants.AnyAsync(x => x.CompanyId == ctx.CompanyId && x.ItemCode == itemCode && x.ColorCode == colorCode && x.ItemDim1Code == dim1Code, ct);
            if (exists)
                return;

            variants.Add(new WmsItemVariant
            {
                Id = Guid.NewGuid(),
                CompanyId = ctx.CompanyId,
                ItemCode = itemCode,
                ColorCode = colorCode,
                ItemDim1Code = dim1Code,
                UseInternet = true,
                IsActive = true,
                CreatedUserId = ctx.UserId,
                LastUpdatedUserId = ctx.UserId,
                CreatedDate = ctx.Now,
                UpdatedDate = ctx.Now
            });
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SİPARİŞ BAŞLIĞI
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<(WmsOrder Order, bool IsCreated, bool IsStale)> UpsertOrderHeaderAsync(ImportContext ctx, CustomerRef customer, CancellationToken ct)
        {
            var r = ctx.Request;
            var orders = _context.Set<WmsOrder>();
            var order = await orders.FirstOrDefaultAsync(x => x.CompanyId == ctx.CompanyId && x.SourceProvider == ctx.Provider && x.SourceOrderKey == ctx.SourceOrderKey, ct);
            var isCreated = order is null;

            if (order is not null
                && r.SourceLastModifiedDate.HasValue
                && order.SourceLastModifiedDate.HasValue
                && r.SourceLastModifiedDate.Value < order.SourceLastModifiedDate.Value)
            {
                return (order, false, true);
            }

            if (order is null)
            {
                order = new WmsOrder
                {
                    Id = Guid.NewGuid(),
                    CompanyId = ctx.CompanyId,
                    OrderNumber = await BuildOrderNumberAsync(ctx, ct),
                    SourceProvider = ctx.Provider,
                    SourceOrderKey = WmsImportText.Truncate(ctx.SourceOrderKey, 100)!,
                    SyncSource = r.SyncSource,
                    Status = (byte)WmsOrderStatus.New,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                orders.Add(order);
            }

            var currency = r.CurrencyCode?.Trim().ToUpperInvariant();
            if (currency is null || !_currencies!.Contains(currency))
            {
                if (currency is not null)
                    ctx.Warn($"Para birimi WmsCurrency'de yok, TRY yazıldı: {currency}");
                currency = WmsDefaults.LocalCurrencyCode;
            }
            if (currency != WmsDefaults.LocalCurrencyCode)
                ctx.Warn($"Dövizli sipariş ({currency}); kur bilgisi sağlayıcıdan gelmediği için ExchangeRate=1 yazıldı.");

            var statusMapping = ResolveStatus(ctx, r.SourceStatus);
            if (statusMapping is null && r.SourceStatus is not null)
                ctx.Warn($"Durum eşlemesi yok (WmsOrderStatusMappings): {ctx.Provider}/{r.SourceStatus}");

            var paymentKey = WmsImportText.Trim(r.SourcePaymentMethod);
            WmsPaymentMethodMapping? paymentMapping = null;
            if (paymentKey is not null && !_paymentMappings!.TryGetValue(ctx.Provider + "|" + paymentKey, out paymentMapping))
                ctx.Warn($"Ödeme yöntemi eşlemesi yok (WmsPaymentMethodMappings): {ctx.Provider}/{paymentKey}");

            var defaults = _defaultWarehouses[ctx.CompanyId];

            order.DocumentNumber = WmsImportText.Truncate(r.DocumentNumber, 100)!;
            order.OrderDate = DateOnly.FromDateTime(r.OrderDate);
            order.OrderTime = TimeOnly.FromDateTime(r.OrderDate);
            order.Description = r.CustomerNote;
            order.CurrAccTypeCode = customer.CurrAccTypeCode;
            order.CurrAccCode = customer.CurrAccCode;
            order.ShippingPostalAddressId = customer.ShippingAddressId ?? order.ShippingPostalAddressId;
            order.BillingPostalAddressId = customer.BillingAddressId ?? order.BillingPostalAddressId;
            order.CustomerFullName = WmsImportText.Truncate(customer.DisplayName, 250);
            order.CustomerEmail = WmsImportText.Truncate(customer.Email, 250);
            order.CustomerPhone = customer.Phone;
            order.IsCommercial = r.IsCommercial || !string.IsNullOrWhiteSpace(r.BillingAddress?.TaxNumber);
            // Depo ataması WMS içinde değiştirilebildiği için yalnızca ilk yazımda doldurulur.
            order.OfficeCode ??= defaults.OfficeCode;
            order.WarehouseCode ??= defaults.WarehouseCode;
            order.Doc_CurrencyCode = currency;
            order.LocalCurrencyCode = WmsDefaults.LocalCurrencyCode;
            order.ExchangeRate = 1m;
            order.SourcePaymentMethod = WmsImportText.Truncate(paymentKey, 100);
            order.PaymentMethodCode = paymentMapping?.PaymentMethodCode ?? order.PaymentMethodCode;
            order.IsVatIncluded = true;
            order.IsSalesViaInternet = true;
            order.IsCashOnDelivery = r.IsCashOnDelivery || (paymentMapping?.IsCashOnDelivery ?? false);
            order.ShipmentMethodCode = _shipmentMethods!.Contains(WmsDefaults.ShipmentMethodCargo) ? WmsDefaults.ShipmentMethodCargo : order.ShipmentMethodCode;
            order.CompanyExtensionId = r.CompanyExtensionId ?? order.CompanyExtensionId;
            order.ExternalOrderId = WmsImportText.Truncate(r.ExternalOrderId, 100) ?? order.ExternalOrderId;
            order.ExternalPackageId = WmsImportText.Truncate(r.ExternalPackageId, 100) ?? order.ExternalPackageId;
            order.SalesChannel = WmsImportText.Truncate(r.SalesChannel, 50) ?? order.SalesChannel;
            order.SourceStatus = WmsImportText.Truncate(r.SourceStatus, 100);

            if (statusMapping is not null && order.Status != statusMapping.Status)
            {
                order.Status = statusMapping.Status;
                order.StatusDate = ctx.Now;
            }
            else if (isCreated)
            {
                order.StatusDate = ctx.Now;
            }
            order.IsCancelOrder = order.Status == (byte)WmsOrderStatus.Cancelled;

            order.SourceLastModifiedDate = r.SourceLastModifiedDate ?? order.SourceLastModifiedDate;
            order.AgreedDeliveryDate = r.AgreedDeliveryDate ?? order.AgreedDeliveryDate;
            order.IsGiftBoxRequested = r.IsGiftBoxRequested;
            order.GiftMessage = WmsImportText.Truncate(r.GiftMessage, 1000);
            order.RawPayload = r.RawPayload;
            order.LastSyncedDate = ctx.Now;
            order.LastUpdatedUserId = ctx.UserId;
            order.UpdatedDate = ctx.Now;

            return (order, isCreated, false);
        }

        /// <summary>
        /// WMS sipariş numarası: sağlayıcı öneki + kaynak anahtarı (ör. TY-1234567890). Deterministik olduğu için
        /// aynı paket tekrar geldiğinde aynı numara üretilir; 30 karakteri aşarsa hash'lenir.
        /// </summary>
        private async Task<string> BuildOrderNumberAsync(ImportContext ctx, CancellationToken ct)
        {
            var candidate = WmsImportText.FitCode(ctx.Prefix + "-", ctx.SourceOrderKey, 30);
            var exists = await _context.Set<WmsOrder>().AsNoTracking().AnyAsync(x => x.CompanyId == ctx.CompanyId && x.OrderNumber == candidate, ct);
            return exists ? ctx.Prefix + "-" + WmsImportText.ShortHash(ctx.Provider + "|" + ctx.SourceOrderKey) : candidate;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SİPARİŞ ADRES KOPYALARI
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task UpsertOrderAddressesAsync(ImportContext ctx, WmsOrder order, CancellationToken ct)
        {
            var shipping = ctx.Request.ShippingAddress;
            // Fatura adresi gelmezse teslimat adresi faturaya da yazılır; fatura/kargo çıktıları boş kalmasın.
            var billing = ctx.Request.BillingAddress ?? shipping;

            if (shipping is not null)
                await UpsertOrderAddressAsync(ctx, order, WmsAddressType.Shipping, shipping, ct);
            if (billing is not null)
                await UpsertOrderAddressAsync(ctx, order, WmsAddressType.Billing, billing, ct);
        }

        private async Task UpsertOrderAddressAsync(ImportContext ctx, WmsOrder order, WmsAddressType type, WmsImportAddress address, CancellationToken ct)
        {
            var typeCode = (byte)type;
            var set = _context.Set<WmsOrderPostalAddress>();
            var entity = set.Local.FirstOrDefault(x => x.OrderHeaderId == order.Id && x.AddressTypeCode == typeCode)
                ?? await set.FirstOrDefaultAsync(x => x.OrderHeaderId == order.Id && x.AddressTypeCode == typeCode, ct);

            if (entity is null)
            {
                entity = new WmsOrderPostalAddress
                {
                    Id = Guid.NewGuid(),
                    OrderHeaderId = order.Id,
                    AddressTypeCode = typeCode,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(entity);
            }

            var geo = ResolveGeography(ctx, address.CountryCode, address.CityName, address.DistrictName);
            var (firstName, lastName) = WmsImportText.SplitName(address.FirstName, address.LastName, address.FullName);

            entity.FirstName = WmsImportText.Truncate(firstName, 60);
            entity.LastName = WmsImportText.Truncate(lastName, 60);
            entity.CompanyName = WmsImportText.Truncate(address.CompanyName, 200);
            entity.Phone = WmsImportText.Truncate(address.Phone, 50);
            entity.Address = WmsImportText.Truncate(address.AddressLine, 1000) ?? "-";
            entity.CountryCode = geo.CountryCode;
            entity.StateCode = geo.StateCode;
            entity.CityCode = geo.CityCode;
            entity.DistrictCode = geo.DistrictCode;
            entity.QuarterName = WmsImportText.Truncate(address.QuarterName, 200);
            entity.CityName = WmsImportText.Truncate(address.CityName, 100);
            entity.DistrictName = WmsImportText.Truncate(address.DistrictName, 100);
            entity.ZipCode = WmsImportText.Truncate(address.PostalCode, 20);
            entity.TaxOffice = WmsImportText.Truncate(address.TaxOffice, 100);
            entity.TaxNumber = WmsImportText.Truncate(address.TaxNumber, 20);
            entity.IdentityNum = WmsImportText.Truncate(address.IdentityNumber ?? ctx.Request.Customer.IdentityNumber, 20);
            entity.LastUpdatedUserId = ctx.UserId;
            entity.UpdatedDate = ctx.Now;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SATIRLAR ve TUTARLAR
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<int> UpsertLinesAsync(ImportContext ctx, WmsOrder order, CancellationToken ct)
        {
            var r = ctx.Request;
            var lines = _context.Set<WmsOrderLine>();
            var existingLines = await lines.Where(x => x.OrderHeaderId == order.Id).ToListAsync(ct);
            var matched = new HashSet<Guid>();
            var nextSortOrder = existingLines.Count == 0 ? 1 : existingLines.Max(x => x.SortOrder) + 1;

            var incoming = new List<WmsImportLine>(r.Lines);
            if (r.ShippingFee > 0 && !incoming.Any(l => l.IsServiceLine))
            {
                incoming.Add(new WmsImportLine(
                    ExternalLineId: "SHIPPING",
                    Barcode: null,
                    StockCode: WmsDefaults.ShippingFeeItemCode,
                    ProductName: "Kargo Ücreti",
                    Quantity: 1,
                    UnitPriceGross: r.ShippingFee,
                    VatRate: r.ShippingFeeVatRate > 0 ? r.ShippingFeeVatRate : _options.ShippingFeeVatRate)
                { IsServiceLine = true, CurrencyCode = r.CurrencyCode });
            }

            var headerStatus = order.Status;
            var count = 0;
            for (var i = 0; i < incoming.Count; i++)
            {
                var line = incoming[i];
                var externalLineId = WmsImportText.Truncate(line.ExternalLineId, 100);
                var barcode = WmsImportText.Truncate(line.Barcode, 100);

                // Eşleme: önce sağlayıcı satır id'si, yoksa barkod (+ sıra), yoksa sıra numarası.
                var existing = externalLineId is not null
                    ? existingLines.FirstOrDefault(x => x.ExternalLineId == externalLineId && !matched.Contains(x.Id))
                    : null;
                existing ??= barcode is not null
                    ? existingLines.FirstOrDefault(x => x.UsedBarcode == barcode && !matched.Contains(x.Id))
                    : null;
                existing ??= existingLines.FirstOrDefault(x => x.SortOrder == i + 1 && x.ExternalLineId is null && !matched.Contains(x.Id));

                var item = await ResolveItemAsync(ctx, line, ct);
                var lineStatus = ResolveStatus(ctx, line.SourceStatus);
                var status = lineStatus?.Status ?? headerStatus;
                var isCancelled = status == (byte)WmsOrderStatus.Cancelled;
                var cancelQuantity = Math.Min(line.Quantity, Math.Max(line.CancelledQuantity, isCancelled ? line.Quantity : 0));

                if (existing is null)
                {
                    existing = new WmsOrderLine
                    {
                        Id = Guid.NewGuid(),
                        OrderHeaderId = order.Id,
                        CompanyId = ctx.CompanyId,
                        SortOrder = nextSortOrder++,
                        ExternalLineId = externalLineId,
                        Status = status,
                        CreatedUserId = ctx.UserId,
                        CreatedDate = ctx.Now
                    };
                    lines.Add(existing);
                    existingLines.Add(existing);
                }
                matched.Add(existing.Id);

                var currency = WmsImportText.Trim(line.CurrencyCode)?.ToUpperInvariant();
                if (currency is null || !_currencies!.Contains(currency))
                    currency = order.Doc_CurrencyCode;

                existing.ExternalLineId ??= externalLineId;
                existing.ItemCode = item.ItemCode ?? existing.ItemCode;
                existing.ColorCode = item.ItemCode is null ? existing.ColorCode : item.ColorCode;
                existing.ItemDim1Code = item.ItemCode is null ? existing.ItemDim1Code : item.ItemDim1Code;
                existing.UsedBarcode = barcode ?? existing.UsedBarcode;
                existing.StockCode = WmsImportText.Truncate(line.StockCode, 100) ?? existing.StockCode;
                existing.ExternalProductId = WmsImportText.Truncate(line.ExternalProductId, 100) ?? existing.ExternalProductId;
                existing.ProductName = WmsImportText.Truncate(line.ProductName, 500) ?? existing.ProductName;
                existing.ProductColor = WmsImportText.Truncate(line.ColorName, 100) ?? existing.ProductColor;
                existing.ProductSize = WmsImportText.Truncate(line.SizeName, 100) ?? existing.ProductSize;
                existing.ProductImageUrl = WmsImportText.Truncate(line.ImageUrl, 1000) ?? existing.ProductImageUrl;
                existing.LineDescription = line.Description ?? existing.LineDescription;
                existing.Quantity = line.Quantity;
                if (cancelQuantity > existing.CancelQuantity)
                {
                    existing.CancelQuantity = cancelQuantity;
                    existing.CancelDate = ctx.Now;
                }
                existing.CancelReason = WmsImportText.Truncate(line.CancelReason, 500) ?? existing.CancelReason;
                existing.VatRate = line.VatRate > 0 ? line.VatRate : _options.DefaultVatRate;
                existing.Doc_CurrencyCode = order.Doc_CurrencyCode;
                existing.PriceCurrencyCode = currency;
                existing.PriceExchangeRate = 1m;
                existing.Price = WmsImportText.Round4(line.UnitPriceGross);
                existing.CommissionRate = line.CommissionRate ?? existing.CommissionRate;
                existing.SourceStatus = WmsImportText.Truncate(line.SourceStatus, 100) ?? existing.SourceStatus;
                if (existing.Status != status)
                    existing.Status = status;
                existing.LastUpdatedUserId = ctx.UserId;
                existing.UpdatedDate = ctx.Now;

                await UpsertLineCurrencyAsync(ctx, existing, line, currency, ct);
                count++;
            }

            foreach (var orphan in existingLines.Where(x => !matched.Contains(x.Id)))
                ctx.Warn($"Sağlayıcıdan gelmeyen mevcut satır korundu: SortOrder={orphan.SortOrder}, Barkod={orphan.UsedBarcode}");

            return count;
        }

        /// <summary>
        /// Satır tutarları KDV dahil birim fiyattan türetilir (pazaryeri fiyatları KDV dahildir).
        /// LDiscount satır indirimi, TDiscount sipariş geneli indirimden düşen pay; NetAmount ödenecek tutardır.
        /// </summary>
        private async Task UpsertLineCurrencyAsync(ImportContext ctx, WmsOrderLine orderLine, WmsImportLine line, string currency, CancellationToken ct)
        {
            var vatRate = orderLine.VatRate / 100m;
            var divisor = 1m + vatRate;

            var priceVI = WmsImportText.Round4(line.UnitPriceGross);
            var amountVI = WmsImportText.Round4(priceVI * line.Quantity);
            var lDiscountVI = WmsImportText.Round4(Math.Max(0m, line.UnitDiscount) * line.Quantity);
            var tDiscountVI = WmsImportText.Round4(Math.Max(0m, line.OrderDiscountShare));
            var netAmount = WmsImportText.Round4(Math.Max(0m, amountVI - lDiscountVI - tDiscountVI));
            var taxBase = WmsImportText.Round4(netAmount / divisor);

            var set = _context.Set<WmsOrderLineCurrency>();
            var entity = set.Local.FirstOrDefault(x => x.OrderLineId == orderLine.Id && x.CurrencyCode == currency)
                ?? await set.FirstOrDefaultAsync(x => x.OrderLineId == orderLine.Id && x.CurrencyCode == currency, ct);

            if (entity is null)
            {
                entity = new WmsOrderLineCurrency
                {
                    Id = Guid.NewGuid(),
                    OrderLineId = orderLine.Id,
                    CurrencyCode = currency,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(entity);
            }

            entity.ExchangeRate = 1m;
            entity.RelationCurrencyCode = WmsDefaults.LocalCurrencyCode;
            entity.PriceVI = priceVI;
            entity.AmountVI = amountVI;
            entity.Price = WmsImportText.Round4(priceVI / divisor);
            entity.Amount = WmsImportText.Round4(amountVI / divisor);
            entity.LDiscountVI = lDiscountVI;
            entity.LDiscount = WmsImportText.Round4(lDiscountVI / divisor);
            entity.TDiscountVI = tDiscountVI;
            entity.TDiscount = WmsImportText.Round4(tDiscountVI / divisor);
            entity.TaxBase = taxBase;
            entity.Pct = 0m;
            entity.Vat = WmsImportText.Round4(netAmount - taxBase);
            entity.VatDeduction = 0m;
            entity.NetAmount = netAmount;
            entity.LastUpdatedUserId = ctx.UserId;
            entity.UpdatedDate = ctx.Now;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // KARGO
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task UpsertCargoAsync(ImportContext ctx, WmsOrder order, CancellationToken ct)
        {
            var cargo = ctx.Request.Cargo;
            if (cargo is null || (cargo.ProviderName is null && cargo.TrackingNumber is null && cargo.TrackingLink is null))
                return;

            var providerName = WmsImportText.Truncate(cargo.ProviderName, 100);
            var trackingNumber = WmsImportText.Truncate(cargo.TrackingNumber, 100);
            string? deliveryCompanyCode = null;
            if (providerName is not null && !_deliveryMappings[ctx.CompanyId].TryGetValue(ctx.Provider + "|" + providerName, out deliveryCompanyCode))
                ctx.Warn($"Kargo firması eşlemesi yok (WmsDeliveryCompanyMappings): {ctx.Provider}/{providerName}");

            var set = _context.Set<WmsOrderCargo>();
            var current = set.Local.FirstOrDefault(x => x.OrderHeaderId == order.Id && x.IsCurrent)
                ?? await set.FirstOrDefaultAsync(x => x.OrderHeaderId == order.Id && x.IsCurrent, ct);

            // Takip numarası değiştiyse eski gönderi geçmişte kalır, yeni satır geçerli olur.
            if (current is not null && current.CargoTrackingNumber is not null && trackingNumber is not null
                && !string.Equals(current.CargoTrackingNumber, trackingNumber, StringComparison.OrdinalIgnoreCase))
            {
                current.IsCurrent = false;
                current.LastUpdatedUserId = ctx.UserId;
                current.UpdatedDate = ctx.Now;
                current = null;
            }

            if (current is null)
            {
                current = new WmsOrderCargo
                {
                    Id = Guid.NewGuid(),
                    OrderHeaderId = order.Id,
                    CompanyId = ctx.CompanyId,
                    IsCurrent = true,
                    CreatedUserId = ctx.UserId,
                    CreatedDate = ctx.Now
                };
                set.Add(current);
            }

            current.CargoProviderName = providerName ?? current.CargoProviderName;
            current.DeliveryCompanyCode = deliveryCompanyCode ?? current.DeliveryCompanyCode;
            current.CargoTrackingNumber = trackingNumber ?? current.CargoTrackingNumber;
            current.CargoTrackingLink = WmsImportText.Truncate(cargo.TrackingLink, 1000) ?? current.CargoTrackingLink;
            current.CargoSenderNumber = WmsImportText.Truncate(cargo.SenderNumber, 100) ?? current.CargoSenderNumber;
            current.CargoDeci = cargo.Deci ?? current.CargoDeci;
            current.PackageCount = Math.Max(1, cargo.PackageCount);
            current.DeliveryType = WmsImportText.Truncate(cargo.DeliveryType, 50) ?? current.DeliveryType;
            current.IsFastDelivery = cargo.IsFastDelivery;
            current.EstimatedDeliveryStartDate = cargo.EstimatedDeliveryStartDate ?? current.EstimatedDeliveryStartDate;
            current.EstimatedDeliveryEndDate = cargo.EstimatedDeliveryEndDate ?? current.EstimatedDeliveryEndDate;
            current.ShippedDate = cargo.ShippedDate ?? current.ShippedDate;
            current.DeliveredDate = cargo.DeliveredDate ?? current.DeliveredDate;
            current.LastUpdatedUserId = ctx.UserId;
            current.UpdatedDate = ctx.Now;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // GELEN KUTUSU
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task MarkInboxAsync(Guid inboxId, WmsInboxStatus status, string? errorMessage, CancellationToken ct)
        {
            var inbox = await _context.Set<WmsIntegrationInbox>().FindAsync([inboxId], ct);
            if (inbox is null)
                return;

            inbox.Status = (byte)status;
            inbox.ErrorMessage = errorMessage;
            inbox.ProcessedDate = DateTime.UtcNow;
            inbox.UpdatedDate = DateTime.UtcNow;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // İÇ TİPLER
        // ══════════════════════════════════════════════════════════════════════════════

        private sealed class ImportContext
        {
            public ImportContext(Guid companyId, string provider, string sourceOrderKey, Guid? userId, DateTime now, WmsOrderImportRequest request)
            {
                CompanyId = companyId;
                Provider = provider;
                SourceOrderKey = sourceOrderKey;
                UserId = userId;
                Now = now;
                Request = request;
                Prefix = WmsImportText.ProviderPrefix(provider);
            }

            public Guid CompanyId { get; }
            public string Provider { get; }
            public string Prefix { get; }
            public string SourceOrderKey { get; }
            public Guid? UserId { get; }
            public DateTime Now { get; }
            public WmsOrderImportRequest Request { get; }
            public List<string> Warnings { get; } = [];

            public void Warn(string message)
            {
                if (!Warnings.Contains(message))
                    Warnings.Add(message);
            }
        }

        private sealed record CustomerRef(byte CurrAccTypeCode, string CurrAccCode)
        {
            public Guid? ShippingAddressId { get; init; }
            public Guid? BillingAddressId { get; init; }
            public string? DisplayName { get; init; }
            public string? Email { get; init; }
            public string? Phone { get; init; }
        }

        private sealed record ItemRef(string? ItemCode, string? ColorCode, string? ItemDim1Code);
    }
}
