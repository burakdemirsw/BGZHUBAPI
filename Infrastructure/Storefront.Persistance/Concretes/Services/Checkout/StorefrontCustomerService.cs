using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontCustomerService(
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontRepository<StorefrontCustomerAddress> addressRepository,
    IStorefrontRepository<StorefrontCustomerDefault> defaultRepository,
    IStorefrontRepository<StorefrontCustomerSource> sourceRepository,
    IStorefrontRepository<StorefrontCustomerAddressSource> addressSourceRepository,
    StorefrontOrderGatewayResolver gatewayResolver,
    IStorefrontGeographyService geographyService,
    StorefrontMemberCache memberCache,
    ILogger<StorefrontCustomerService> logger) : IStorefrontCustomerService
{
    private const int MaxNameLength = 100;
    private const int MaxCityLength = 100;
    private const int MaxQuarterLength = 150;
    private const int MaxAddressLength = 500;
    private const int MaxZipLength = 10;
    private const int MaxTitleLength = 50;
    private const string CountryName = "Türkiye";
    private const string AddressTitle = "Teslimat Adresi";

    /// <inheritdoc />
    public async Task<StorefrontCustomer> SaveCheckoutCustomerAsync(Guid companyId, StorefrontCheckoutCustomerInput? input, string? createdIp, CancellationToken cancellationToken = default)
    {
        var firstName = StorefrontContactRules.Required(input?.FirstName, "Ad", MaxNameLength);
        var lastName = StorefrontContactRules.Required(input?.LastName, "Soyad", MaxNameLength);
        if (string.IsNullOrWhiteSpace(input?.Phone))
            throw StorefrontErrors.FieldRequired("Cep telefonu");
        var phone = StorefrontContactRules.NormalizeMobile(input.Phone);
        var email = StorefrontContactRules.NormalizeEmail(input.Email);

        return await UpsertAsync(companyId, firstName, lastName, phone, email, createdIp, cancellationToken, input.AcceptsAdvertSms);
    }

    /// <inheritdoc />
    public async Task<StorefrontCustomer?> SaveMemberAsync(StorefrontWidget widget, string providerCode, string phone, StorefrontGatewayMember member, string? createdIp, CancellationToken cancellationToken = default)
    {
        // Sipariş adsız verilemez: sitede adı eksik üye tanınmış sayılmaz, ziyaretçiye her zamanki form gösterilir.
        if (StorefrontContactRules.Clean(member.FirstName, MaxNameLength) is not { } firstName
            || StorefrontContactRules.Clean(member.LastName, MaxNameLength) is not { } lastName)
            return null;

        var email = StorefrontContactRules.TryNormalizeEmail(member.Email);
        var customer = await UpsertAsync(widget.CompanyId, firstName, lastName, phone, email, createdIp, cancellationToken);
        await customerRepository.SaveChangesAsync();

        var source = customer.Sources.FirstOrDefault(s => s.CompanyExtensionId == widget.CompanyExtensionId);
        if (source is null)
            await LinkSourceAsync(widget, customer, providerCode, member.ExternalId, cancellationToken);
        else if (source.ExternalCustomerId != member.ExternalId)
            await MoveSourceAsync(source, member.ExternalId, cancellationToken);
        return customer;
    }

    /// <summary>
    /// Müşteriyi cep telefonuyla bulur ya da açar; ad son gelen değer olur, e-posta verilmediyse değişmez. acceptsAdvertSms
    /// kampanya SMS'i iznini yazar (işaretlenmediyse var olan izin kalkmaz). Kaydetmez.
    /// </summary>
    private async Task<StorefrontCustomer> UpsertAsync(Guid companyId, string firstName, string lastName, string phone, string? email, string? createdIp, CancellationToken cancellationToken, bool acceptsAdvertSms = false)
    {
        var now = DateTime.UtcNow;

        // Müşteri cep telefonuyla tanınır: numara kayıtlıysa aynı müşteri kullanılır, ad son girilen değer olur.
        var mobile = await communicationRepository
            .GetWhere(c => c.CompanyId == companyId
                && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile
                && c.NormalizedAddress == phone)
            .FirstOrDefaultAsync(cancellationToken);

        StorefrontCustomer customer;
        if (mobile is null)
        {
            customer = new StorefrontCustomer
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                FirstName = firstName,
                LastName = lastName,
                IsIndividual = true,
                IsActive = true,
                CreatedIp = createdIp is { Length: > 45 } ? createdIp[..45] : createdIp,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await customerRepository.AddAsync(customer);

            mobile = NewCommunication(customer, StorefrontCodes.CommunicationTypes.Mobile, "0" + phone, phone, now);
            await communicationRepository.AddAsync(mobile);
        }
        else
        {
            customer = await GetAsync(mobile.CustomerId, cancellationToken) ?? throw StorefrontErrors.CheckoutCustomerRequired;
            customer.FirstName = firstName;
            customer.LastName = lastName;
            customer.IsActive = true;
            customer.UpdatedDate = now;
        }

        if (acceptsAdvertSms)
        {
            customer.IsSendAdvertSms = true;
            mobile.CanSendAdvert = true;
        }

        var defaults = await GetOrAddDefaultAsync(customer, now);
        defaults.MobileCommunicationId = mobile.Id;
        if (email is not null)
            await SetEmailAsync(customer, defaults, email, now, cancellationToken);
        return customer;
    }

    /// <inheritdoc />
    public async Task<StorefrontCustomer?> FindMemberCustomerAsync(StorefrontWidget widget, string phone, CancellationToken cancellationToken = default)
    {
        var customerId = await communicationRepository
            .GetWhere(c => c.CompanyId == widget.CompanyId
                && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile
                && c.NormalizedAddress == phone
                && c.Customer!.Sources.Any(s => s.CompanyExtensionId == widget.CompanyExtensionId), tracking: false)
            .Select(c => (Guid?)c.CustomerId)
            .FirstOrDefaultAsync(cancellationToken);

        // Müşterinin geçerli numarası sonradan değiştiyse bilgileri eski numarayı yazana önerilmez.
        return customerId is { } id && await GetAsync(id, cancellationToken) is { } customer && GetMobile(customer) == phone
            ? customer
            : null;
    }

    /// <inheritdoc />
    public Task<StorefrontCustomer?> GetAsync(Guid customerId, CancellationToken cancellationToken = default)
        => customerRepository
            .GetWhere(c => c.Id == customerId)
            .Include(c => c.Communications)
            .Include(c => c.Default)
            .Include(c => c.Sources)
            .AsSplitQuery()
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public Task<StorefrontCustomerAddress?> GetAddressAsync(Guid customerId, Guid addressId, CancellationToken cancellationToken = default)
        => addressRepository
            .GetWhere(a => a.Id == addressId && a.CustomerId == customerId && a.IsActive)
            .Include(a => a.Sources)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<StorefrontCustomerAddress> SaveShippingAddressAsync(StorefrontCustomer customer, StorefrontCheckoutAddressInput? input, CancellationToken cancellationToken = default)
    {
        if (input is null)
            throw StorefrontErrors.FieldRequired("Adres");

        var firstName = StorefrontContactRules.Optional(input.RecipientFirstName, "Alıcı adı", MaxNameLength) ?? customer.FirstName;
        var lastName = StorefrontContactRules.Optional(input.RecipientLastName, "Alıcı soyadı", MaxNameLength) ?? customer.LastName;
        var phone = string.IsNullOrWhiteSpace(input.Phone)
            ? GetMobile(customer) ?? throw StorefrontErrors.FieldRequired("Alıcı telefonu")
            : StorefrontContactRules.NormalizeMobile(input.Phone);
        var city = StorefrontContactRules.Required(input.City, "İl", MaxCityLength);
        var district = StorefrontContactRules.Required(input.District, "İlçe", MaxCityLength);
        var line = StorefrontContactRules.Required(input.Address, "Adres", MaxAddressLength);
        var quarter = StorefrontContactRules.Optional(input.Quarter, "Mahalle", MaxQuarterLength);

        // İl, ilçe ve mahalle listedeki yazımıyla saklanır; "kadikoy" ve "KADIKÖY" aynı adres olur.
        var location = await geographyService.ResolveAsync(city, district, quarter, cancellationToken);
        (city, district, quarter) = (location.City, location.District, location.Quarter);
        var zip = StorefrontContactRules.Optional(input.ZipCode, "Posta kodu", MaxZipLength) ?? location.PostalCode;

        var hash = StorefrontContactRules.Hash(string.Join('|',
            firstName.ToLowerInvariant(), lastName.ToLowerInvariant(), phone,
            city.ToLowerInvariant(), district.ToLowerInvariant(), line.ToLowerInvariant(), zip ?? string.Empty)
            // Mahallesiz adresin özeti değişmez: önceden kaydedilen adres yeniden girilince ikinci kez açılmaz.
            + (quarter is null ? string.Empty : $"|{quarter.ToLowerInvariant()}"));
        var now = DateTime.UtcNow;

        // Aynı adres yeniden girildiyse yeni kayıt açılmaz (dış sistemde de ikinci kez eklenmez).
        var address = await addressRepository
            .GetWhere(a => a.CustomerId == customer.Id
                && a.AddressTypeCode == StorefrontCodes.AddressTypes.Shipping
                && a.AddressHash == hash)
            .Include(a => a.Sources)
            .FirstOrDefaultAsync(cancellationToken);

        if (address is null)
        {
            address = new StorefrontCustomerAddress
            {
                Id = Guid.NewGuid(),
                CompanyId = customer.CompanyId,
                CustomerId = customer.Id,
                AddressTypeCode = StorefrontCodes.AddressTypes.Shipping,
                Title = AddressTitle,
                RecipientFirstName = firstName,
                RecipientLastName = lastName,
                RecipientPhone = phone,
                CountryCode = "TR",
                CityName = city,
                DistrictName = district,
                QuarterName = quarter,
                Address = line,
                ZipCode = zip,
                AddressHash = hash,
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await addressRepository.AddAsync(address);
        }
        else
        {
            address.IsActive = true;
            address.UpdatedDate = now;
        }

        await SetDefaultAddressAsync(customer, address, now);
        return address;
    }

    /// <inheritdoc />
    public string? GetMobile(StorefrontCustomer customer)
        => FindCommunication(customer, StorefrontCodes.CommunicationTypes.Mobile, customer.Default?.MobileCommunicationId)?.NormalizedAddress;

    /// <inheritdoc />
    public string? GetEmail(StorefrontCustomer customer)
        => FindCommunication(customer, StorefrontCodes.CommunicationTypes.Email, customer.Default?.EmailCommunicationId)?.NormalizedAddress;

    /// <inheritdoc />
    public void ConfirmMobile(StorefrontCustomer customer, string phone)
    {
        var mobile = customer.Communications.FirstOrDefault(c =>
            c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile && c.NormalizedAddress == phone);
        if (mobile is null || mobile.IsConfirmed)
            return;

        var now = DateTime.UtcNow;
        mobile.IsConfirmed = true;
        mobile.ConfirmedDate = now;
        mobile.UpdatedDate = now;
    }

    /// <inheritdoc />
    public async Task<string?> EnsureSourceCustomerAsync(StorefrontWidget widget, StorefrontCustomer customer, CancellationToken cancellationToken = default)
    {
        var gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, cancellationToken);
        var mobile = GetMobile(customer) ?? throw StorefrontErrors.CheckoutCustomerRequired;
        var source = customer.Sources.FirstOrDefault(s => s.CompanyExtensionId == widget.CompanyExtensionId);

        var externalId = await gateway.EnsureCustomerAsync(
            widget.CompanyId,
            new StorefrontGatewayCustomer(customer.FirstName, customer.LastName, mobile, GetEmail(customer)),
            source?.ExternalCustomerId,
            cancellationToken);
        memberCache.RemoveMissing(widget.CompanyExtensionId, mobile);

        var now = DateTime.UtcNow;
        if (source is not null)
        {
            source.LastSyncedDate = now;
            source.UpdatedDate = now;
            await sourceRepository.SaveChangesAsync();
            return externalId;
        }

        if (externalId is not null)
            await LinkSourceAsync(widget, customer, gateway.ProviderCode, externalId, cancellationToken);
        return externalId;
    }

    /// <inheritdoc />
    public async Task LinkSourceCustomerAsync(StorefrontWidget widget, StorefrontCustomer customer, string externalCustomerId, CancellationToken cancellationToken = default)
    {
        if (customer.Sources.Any(s => s.CompanyExtensionId == widget.CompanyExtensionId))
            return;

        var gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, cancellationToken);
        await LinkSourceAsync(widget, customer, gateway.ProviderCode, externalCustomerId, cancellationToken);
    }

    /// <summary>Müşterinin dış sistemdeki karşılığını kaydeder.</summary>
    private async Task LinkSourceAsync(StorefrontWidget widget, StorefrontCustomer customer, string providerCode, string externalId, CancellationToken cancellationToken)
    {
        // Dış kayıt başka bir müşteriyle eşleşmişse (aynı e-posta, farklı telefon) karşılık yazılmaz; her seferinde
        // dış sistemde yeniden aranır.
        if (await IsLinkedAsync(widget.CompanyExtensionId, externalId, cancellationToken))
            return;

        var now = DateTime.UtcNow;
        var source = new StorefrontCustomerSource
        {
            Id = Guid.NewGuid(),
            CompanyId = customer.CompanyId,
            CustomerId = customer.Id,
            SourceProvider = providerCode,
            CompanyExtensionId = widget.CompanyExtensionId,
            ExternalCustomerId = externalId,
            LastSyncedDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await sourceRepository.AddAsync(source);
        customer.Sources.Add(source);
        await SaveSourceAsync(source, () => { customer.Sources.Remove(source); sourceRepository.Remove(source); });
    }

    /// <summary>
    /// Müşteri önceden başka bir üyeye (e-postayla bulunan ya da aynı numaranın eski üyeliği) bağlanmıştı; sipariş artık
    /// telefonuyla bulunan üyeye açılır. Adreslerin sitedeki kimliği eski üyeye ait olduğu için silinir, adres gerekirse yeni
    /// üyeye eklenir.
    /// </summary>
    private async Task MoveSourceAsync(StorefrontCustomerSource source, string externalId, CancellationToken cancellationToken)
    {
        if (await IsLinkedAsync(source.CompanyExtensionId, externalId, cancellationToken))
            return;

        var previousId = source.ExternalCustomerId;
        var now = DateTime.UtcNow;
        source.ExternalCustomerId = externalId;
        source.LastSyncedDate = now;
        source.UpdatedDate = now;

        var addressSources = await addressSourceRepository
            .GetWhere(s => s.CompanyExtensionId == source.CompanyExtensionId && s.Address!.CustomerId == source.CustomerId)
            .ToListAsync(cancellationToken);
        foreach (var addressSource in addressSources)
            addressSourceRepository.Remove(addressSource);

        await SaveSourceAsync(source, () => source.ExternalCustomerId = previousId);
    }

    /// <summary>Sitedeki üye bir müşteriyle eşleşmiş mi (üye başına tek karşılık vardır)?</summary>
    private Task<bool> IsLinkedAsync(Guid companyExtensionId, string externalId, CancellationToken cancellationToken)
        => sourceRepository
            .GetWhere(s => s.CompanyExtensionId == companyExtensionId && s.ExternalCustomerId == externalId, tracking: false)
            .AnyAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<StorefrontCustomerAddress> SaveSavedAddressAsync(StorefrontWidget widget, StorefrontCustomer customer, StorefrontGatewaySavedAddress saved, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var city = StorefrontContactRules.Collapse(saved.City);
        var district = StorefrontContactRules.Collapse(saved.District);
        var line = StorefrontContactRules.Collapse(saved.AddressLine);

        // Adres daha önce sohbetten eklenmiş ya da seçilmiş olabilir; sitede sonradan değiştirildiyse yeni kayıt açılır
        // (eski siparişlerin adresi değişmesin).
        var candidates = await addressRepository
            .GetWhere(a => a.CustomerId == customer.Id
                && a.Sources.Any(s => s.CompanyExtensionId == widget.CompanyExtensionId && s.ExternalAddressId == saved.ExternalId))
            .Include(a => a.Sources)
            .ToListAsync(cancellationToken);
        var address = candidates.FirstOrDefault(a =>
            a.CityName == city && a.DistrictName == district && StorefrontAddressText.FullLine(a) == line);

        if (address is null)
        {
            var (firstName, lastName) = StorefrontContactRules.SplitName(saved.RecipientName, MaxNameLength) ?? (customer.FirstName, customer.LastName);
            var zip = StorefrontContactRules.Collapse(saved.ZipCode);
            address = new StorefrontCustomerAddress
            {
                Id = Guid.NewGuid(),
                CompanyId = customer.CompanyId,
                CustomerId = customer.Id,
                AddressTypeCode = StorefrontCodes.AddressTypes.Shipping,
                Title = StorefrontContactRules.Clean(saved.Title, MaxTitleLength) ?? AddressTitle,
                RecipientFirstName = firstName,
                RecipientLastName = lastName,
                RecipientPhone = StorefrontContactRules.TryNormalizeMobile(saved.RecipientPhone),
                CountryCode = "TR",
                CityName = city,
                DistrictName = district,
                Address = line,
                ZipCode = zip.Length is > 0 and <= MaxZipLength ? zip : null,
                AddressHash = StorefrontContactRules.Hash(string.Join('|', widget.CompanyExtensionId, saved.ExternalId, city, district, line)),
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await addressRepository.AddAsync(address);

            // Adres sitede zaten var: karşılığı yazılır ki sipariş gönderilirken üyeye ikinci kez eklenmesin.
            var source = new StorefrontCustomerAddressSource
            {
                Id = Guid.NewGuid(),
                AddressId = address.Id,
                CompanyExtensionId = widget.CompanyExtensionId,
                ExternalAddressId = saved.ExternalId,
                LastSyncedDate = now,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await addressSourceRepository.AddAsync(source);
            if (!address.Sources.Contains(source))
                address.Sources.Add(source);
        }
        else
        {
            address.IsActive = true;
            address.UpdatedDate = now;
        }

        await SetDefaultAddressAsync(customer, address, now);
        return address;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontCustomerAddress>> GetPreviousAddressesAsync(Guid customerId, int count, CancellationToken cancellationToken = default)
        => await addressRepository
            .GetWhere(a => a.CustomerId == customerId && a.IsActive && a.AddressTypeCode == StorefrontCodes.AddressTypes.Shipping, tracking: false)
            .Include(a => a.Sources)
            .OrderByDescending(a => a.UpdatedDate)
            .Take(count)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<StorefrontCustomerAddress?> UsePreviousAddressAsync(StorefrontCustomer customer, Guid addressId, CancellationToken cancellationToken = default)
    {
        if (await GetAddressAsync(customer.Id, addressId, cancellationToken) is not { } address)
            return null;

        var now = DateTime.UtcNow;
        address.UpdatedDate = now;
        await SetDefaultAddressAsync(customer, address, now);
        return address;
    }

    /// <inheritdoc />
    public bool CanStoreAddress(StorefrontGatewaySavedAddress saved)
        => StorefrontContactRules.Collapse(saved.City).Length is > 0 and <= MaxCityLength
            && StorefrontContactRules.Collapse(saved.District).Length is > 0 and <= MaxCityLength
            && StorefrontContactRules.Collapse(saved.AddressLine).Length is > 0 and <= MaxAddressLength;

    /// <inheritdoc />
    public async Task<string?> EnsureSourceAddressAsync(StorefrontWidget widget, StorefrontCustomer customer, StorefrontCustomerAddress address, CancellationToken cancellationToken = default)
    {
        var existing = address.Sources.FirstOrDefault(s => s.CompanyExtensionId == widget.CompanyExtensionId);
        if (existing is not null)
            return existing.ExternalAddressId;

        var externalCustomerId = await EnsureSourceCustomerAsync(widget, customer, cancellationToken);
        if (externalCustomerId is null)
            return null;

        var gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, cancellationToken);
        var externalAddressId = await gateway.AddAddressAsync(
            widget.CompanyId, externalCustomerId, ToGatewayAddress(address, GetMobile(customer)), cancellationToken);
        if (externalAddressId is null)
            return null;
        memberCache.RemoveAddresses(widget.CompanyExtensionId, externalCustomerId);

        var now = DateTime.UtcNow;
        var source = new StorefrontCustomerAddressSource
        {
            Id = Guid.NewGuid(),
            AddressId = address.Id,
            CompanyExtensionId = widget.CompanyExtensionId,
            ExternalAddressId = externalAddressId,
            LastSyncedDate = now,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await addressSourceRepository.AddAsync(source);
        address.Sources.Add(source);
        await SaveSourceAsync(source, () => { address.Sources.Remove(source); addressSourceRepository.Remove(source); });
        return externalAddressId;
    }

    /// <summary>Adresin dış sisteme gönderilen biçimi (alıcı telefonu yoksa müşterinin cep telefonu).</summary>
    internal static StorefrontGatewayAddress ToGatewayAddress(StorefrontCustomerAddress address, string? fallbackPhone)
        => new(
            address.Title ?? AddressTitle,
            $"{address.RecipientFirstName} {address.RecipientLastName}".Trim(),
            address.RecipientPhone ?? fallbackPhone ?? string.Empty,
            CountryName,
            address.CityName,
            address.DistrictName,
            StorefrontAddressText.FullLine(address),
            address.ZipCode);

    /// <summary>
    /// Karşılık kaydını yazar. Aynı anda gelen iki istek aynı karşılığı yazmaya çalışırsa ikincisi benzersizlik
    /// kısıtına takılır; kayıt bağlamdan çıkarılır ki sonraki SaveChanges aynı hatayı tekrarlamasın.
    /// </summary>
    private async Task SaveSourceAsync(object source, Action detach)
    {
        try
        {
            await sourceRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            detach();
            logger.LogWarning(ex, "Storefront dış sistem karşılığı yazılamadı (eşzamanlı istek olabilir): {Type}", source.GetType().Name);
        }
    }

    private async Task SetDefaultAddressAsync(StorefrontCustomer customer, StorefrontCustomerAddress address, DateTime now)
    {
        var defaults = await GetOrAddDefaultAsync(customer, now);
        defaults.ShippingAddressId = address.Id;
        defaults.BillingAddressId = address.Id;
        defaults.UpdatedDate = now;
    }

    private async Task<StorefrontCustomerDefault> GetOrAddDefaultAsync(StorefrontCustomer customer, DateTime now)
    {
        if (customer.Default is not null)
            return customer.Default;

        var defaults = new StorefrontCustomerDefault
        {
            Id = Guid.NewGuid(),
            CustomerId = customer.Id,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await defaultRepository.AddAsync(defaults);
        customer.Default = defaults;
        return defaults;
    }

    /// <summary>
    /// Müşterinin e-postasını son girilen değer yapar. Adres başka bir müşteride kayıtlıysa (şirket içinde tekildir)
    /// bu müşteriye taşınır; böylece formda ya da özette başka bir kişinin bilgisi gösterilmez.
    /// </summary>
    private async Task SetEmailAsync(StorefrontCustomer customer, StorefrontCustomerDefault defaults, string email, DateTime now, CancellationToken cancellationToken)
    {
        var current = FindCommunication(customer, StorefrontCodes.CommunicationTypes.Email, defaults.EmailCommunicationId);
        if (current?.NormalizedAddress == email)
        {
            defaults.EmailCommunicationId = current.Id;
            return;
        }

        var owner = await communicationRepository
            .GetWhere(c => c.CompanyId == customer.CompanyId
                && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Email
                && c.NormalizedAddress == email)
            .FirstOrDefaultAsync(cancellationToken);

        if (owner is null)
        {
            if (current is null)
            {
                current = NewCommunication(customer, StorefrontCodes.CommunicationTypes.Email, email, email, now);
                await communicationRepository.AddAsync(current);
            }
            else
            {
                current.CommAddress = email;
                current.NormalizedAddress = email;
                current.IsConfirmed = false;
                current.ConfirmedDate = null;
                current.UpdatedDate = now;
            }

            defaults.EmailCommunicationId = current.Id;
            return;
        }

        if (owner.CustomerId != customer.Id)
        {
            var previousDefault = await defaultRepository
                .GetWhere(d => d.CustomerId == owner.CustomerId && d.EmailCommunicationId == owner.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (previousDefault is not null)
            {
                previousDefault.EmailCommunicationId = null;
                previousDefault.UpdatedDate = now;
            }

            owner.CustomerId = customer.Id;
            owner.IsConfirmed = false;
            owner.ConfirmedDate = null;
            owner.UpdatedDate = now;
            customer.Communications.Add(owner);
        }

        defaults.EmailCommunicationId = owner.Id;
    }

    private static StorefrontCustomerCommunication NewCommunication(StorefrontCustomer customer, byte typeCode, string address, string normalized, DateTime now)
    {
        var communication = new StorefrontCustomerCommunication
        {
            Id = Guid.NewGuid(),
            CompanyId = customer.CompanyId,
            CustomerId = customer.Id,
            CommunicationTypeCode = typeCode,
            CommAddress = address,
            NormalizedAddress = normalized,
            CreatedDate = now,
            UpdatedDate = now,
        };
        customer.Communications.Add(communication);
        return communication;
    }

    private static StorefrontCustomerCommunication? FindCommunication(StorefrontCustomer customer, byte typeCode, Guid? defaultId)
        => (defaultId is { } id ? customer.Communications.FirstOrDefault(c => c.Id == id && c.CommunicationTypeCode == typeCode) : null)
            ?? customer.Communications
                .Where(c => c.CommunicationTypeCode == typeCode)
                .OrderByDescending(c => c.UpdatedDate)
                .FirstOrDefault();
}
