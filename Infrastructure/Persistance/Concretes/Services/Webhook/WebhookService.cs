using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services;

/// <summary>
/// Webhook işlemlerini yöneten servis.
/// Gelen mesajları işler, gerekli entity'leri oluşturur.
/// </summary>
public class WebhookService : IWebhookService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly IConversationRepository _conversationRepository;
    private readonly IMessageRepository _messageRepository;
    private readonly ICustomerDescriptionRepository _customerDescriptionRepository;
    private readonly ICustomerContactRepository _customerContactRepository;
    private readonly ICustomerAddressRepository _customerAddressRepository;
    private readonly ICityRepository _cityRepository;
    private readonly IDistrictRepository _districtRepository;
    private readonly ICountryRepository _countryRepository;
    private readonly IAddressTypeRepository _addressTypeRepository;

    // Regex patterns
    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PhonePattern = new(@"^\+?[0-9]{10,15}$", RegexOptions.Compiled);

    public WebhookService(
        ICustomerRepository customerRepository,
        IConversationRepository conversationRepository,
        IMessageRepository messageRepository,
        ICustomerDescriptionRepository customerDescriptionRepository,
        ICustomerContactRepository customerContactRepository,
        ICustomerAddressRepository customerAddressRepository,
        ICityRepository cityRepository,
        IDistrictRepository districtRepository,
        ICountryRepository countryRepository,
        IAddressTypeRepository addressTypeRepository)
    {
        _customerRepository = customerRepository;
        _conversationRepository = conversationRepository;
        _messageRepository = messageRepository;
        _customerDescriptionRepository = customerDescriptionRepository;
        _customerContactRepository = customerContactRepository;
        _customerAddressRepository = customerAddressRepository;
        _cityRepository = cityRepository;
        _districtRepository = districtRepository;
        _countryRepository = countryRepository;
        _addressTypeRepository = addressTypeRepository;
    }

    public async Task<IncomingMessageResult> ProcessIncomingMessageAsync(IncomingMessageRequest request)
    {
        // Request validasyonu
        ValidateRequest(request);

        var isNewCustomer = false;
        var isNewConversation = false;

        // 1. Customer'ı bul veya oluştur
        var customer = await _customerRepository
            .GetWhere(c => c.SocialMediaAccountId == request.SocialMediaAccountId
                        && c.PlatformAccountId == request.CustomerPlatformAccountId,
                      tracking: true)
            .FirstOrDefaultAsync();

        if (customer == null)
        {
            isNewCustomer = true;
            customer = new Customer
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                SocialMediaAccountId = request.SocialMediaAccountId,
                PlatformAccountId = request.CustomerPlatformAccountId,
                PlatformUsername = request.CustomerPlatformUsername,
                PlatformName = request.CustomerPlatformName,
                Status = 1, // Active
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _customerRepository.AddAsync(customer);
            await _customerRepository.SaveChangesAsync();

            // CustomerDescription oluştur
            if (!string.IsNullOrWhiteSpace(request.FirstName))
            {
                var customerDescription = new CustomerDescription
                {
                    Id = Guid.NewGuid(),
                    CustomerId = customer.Id,
                    LangCode = request.LangCode,
                    FirstName = request.FirstName,
                    LastName = request.LastName,
                    Description = request.Description,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };

                await _customerDescriptionRepository.AddAsync(customerDescription);
                await _customerDescriptionRepository.SaveChangesAsync();
            }

            // CustomerContacts oluştur (validasyonlu)
            await CreateCustomerContactsAsync(customer.Id, request.Contacts);

            // CustomerAddress oluştur (adres eşleştirmesi ile)
            await CreateCustomerAddressAsync(customer.Id, request.Address);
        }
        else
        {
            // Mevcut customer bilgilerini güncelle
            customer.PlatformUsername = request.CustomerPlatformUsername;
            customer.PlatformName = request.CustomerPlatformName;
            customer.UpdatedDate = DateTime.UtcNow;

            _customerRepository.Update(customer);
            await _customerRepository.SaveChangesAsync();
        }

        // 2. Conversation'ı bul veya oluştur
        var conversation = await _conversationRepository
            .GetWhere(c => c.SocialMediaAccountId == request.SocialMediaAccountId
                        && c.CustomerId == customer.Id,
                      tracking: true)
            .FirstOrDefaultAsync();

        if (conversation == null)
        {
            isNewConversation = true;
            conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                SocialMediaAccountId = request.SocialMediaAccountId,
                CustomerId = customer.Id,
                IsFavorite = false,
                IsBlocked = false,
                IsArchived = false,
                IsLocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _conversationRepository.AddAsync(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        // 3. Mesajları oluştur (liste)
        var messageIds = await CreateMessagesAsync(conversation.Id, request.Messages);

        // 4. Conversation'ın LastMessage bilgilerini güncelle (son mesaj ile)
        if (messageIds.Count > 0)
        {
            var lastMessageId = messageIds[^1];
            conversation.LastMessageId = lastMessageId;
            conversation.LastMessageDate = DateTime.UtcNow;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        return new IncomingMessageResult(
            isNewCustomer,
            isNewConversation,
            customer.Id,
            conversation.Id,
            messageIds,
            DateTime.UtcNow
        );
    }

    #region Validasyon Metodları

    /// <summary>
    /// Request validasyonu yapar.
    /// </summary>
    private static void ValidateRequest(IncomingMessageRequest request)
    {
        if (request.SocialMediaAccountId == Guid.Empty)
        {
            throw new AppException("WEBHOOK_001", "SocialMediaAccountId zorunludur.", 400);
        }

        if (string.IsNullOrWhiteSpace(request.CustomerPlatformAccountId))
        {
            throw new AppException("WEBHOOK_002", "CustomerPlatformAccountId zorunludur.", 400);
        }

        if (request.UserId == Guid.Empty)
        {
            throw new AppException("WEBHOOK_003", "UserId zorunludur.", 400);
        }
    }

    /// <summary>
    /// Email formatı validasyonu. @ içermeli.
    /// </summary>
    private static void ValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new AppException("EMAIL_001", "E-posta adresi boş olamaz.", 400);
        }

        if (!email.Contains('@'))
        {
            throw new AppException("EMAIL_002", $"Geçersiz e-posta formatı: '{email}'. E-posta adresi '@' içermelidir.", 400);
        }

        if (!EmailPattern.IsMatch(email))
        {
            throw new AppException("EMAIL_003", $"Geçersiz e-posta formatı: '{email}'.", 400);
        }
    }

    /// <summary>
    /// Telefon numarası validasyonu. @ içermemeli.
    /// </summary>
    private static void ValidatePhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            throw new AppException("PHONE_001", "Telefon numarası boş olamaz.", 400);
        }

        if (phone.Contains('@'))
        {
            throw new AppException("PHONE_002", $"Geçersiz telefon numarası: '{phone}'. Telefon numarası '@' içeremez.", 400);
        }

        var cleanPhone = phone.Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "");

        if (!PhonePattern.IsMatch(cleanPhone))
        {
            throw new AppException("PHONE_003", $"Geçersiz telefon numarası formatı: '{phone}'.", 400);
        }

        if (cleanPhone.Length < 10)
        {
            throw new AppException("PHONE_004", $"Telefon numarası çok kısa: '{phone}'. En az 10 karakter olmalıdır.", 400);
        }
    }

    /// <summary>
    /// Contact değerine göre otomatik tip tespiti ve validasyon yapar.
    /// </summary>
    private static void ValidateContactByValue(IncomingContactItem contact)
    {
        if (string.IsNullOrWhiteSpace(contact.Value))
        {
            throw new AppException("CONTACT_001", "İletişim değeri boş olamaz.", 400);
        }

        var value = contact.Value.Trim();

        // @ içeriyorsa email olmalı
        if (value.Contains('@'))
        {
            ValidateEmail(value);
        }
        // Rakam veya + ile başlıyorsa telefon olmalı
        else if (value.StartsWith('+') || char.IsDigit(value[0]))
        {
            ValidatePhone(value);
        }
    }

    #endregion

    #region Helper Metodlar

    /// <summary>
    /// Birden fazla mesaj oluşturur.
    /// </summary>
    private async Task<List<Guid>> CreateMessagesAsync(Guid conversationId, List<IncomingMessageItem>? messages)
    {
        var messageIds = new List<Guid>();

        if (messages is not { Count: > 0 })
        {
            return messageIds;
        }

        var messageEntities = messages.Select(m => new Message
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            PlatformMessageId = m.PlatformMessageId,
            MessageContent = m.MessageText,
            File = m.FileUrl,
            FileType = m.FileType,
            StoryUrl = m.StoryUrl,
            Source = "customer",
            IsRead = false,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        }).ToList();

        foreach (var message in messageEntities)
        {
            messageIds.Add(message.Id);
        }

        await _messageRepository.AddRangeAsync(messageEntities);
        await _messageRepository.SaveChangesAsync();

        return messageIds;
    }

    /// <summary>
    /// Birden fazla iletişim bilgisi oluşturur.
    /// Her contact için validasyon yapar. Geçersiz olanlar atlanır.
    /// </summary>
    private async Task CreateCustomerContactsAsync(Guid customerId, List<IncomingContactItem>? contacts)
    {
        if (contacts is not { Count: > 0 })
        {
            return;
        }

        var validContacts = new List<CustomerContact>();

        foreach (var contact in contacts)
        {
            try
            {
                ValidateContactByValue(contact);

                validContacts.Add(new CustomerContact
                {
                    Id = Guid.NewGuid(),
                    CustomerId = customerId,
                    ContactTypeId = contact.ContactTypeId,
                    Value = contact.Value.Trim(),
                    IsDefault = contact.IsDefault,
                    IsBlocked = false,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                });
            }
            catch (AppException)
            {
                // Geçersiz contact'ları atla, devam et
            }
        }

        if (validContacts.Count > 0)
        {
            await _customerContactRepository.AddRangeAsync(validContacts);
            await _customerContactRepository.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Müşteri adresi oluşturur. City/District text eşleştirmesi yapar.
    /// Ülke ve İl varsa ama İlçe yoksa, yeni ilçe oluşturur.
    /// </summary>
    private async Task CreateCustomerAddressAsync(Guid customerId, IncomingAddressItem? address)
    {
        if (address is null || string.IsNullOrWhiteSpace(address.AddressLine))
        {
            return;
        }

        var addressType = await _addressTypeRepository
            .GetWhere(a => !a.IsBlocked, tracking: false)
            .FirstOrDefaultAsync();

        if (addressType is null)
        {
            return;
        }

        var country = await MatchCountryAsync(address.CountryName);
        if (country is null)
        {
            return;
        }

        var city = await MatchCityAsync(address.CityName, country.Id);
        if (city is null)
        {
            return;
        }

        // District eşleştir veya oluştur
        District? district = null;
        if (!string.IsNullOrWhiteSpace(address.DistrictName))
        {
            district = await MatchOrCreateDistrictAsync(address.DistrictName, city.Id);
        }

        var customerAddress = new CustomerAddress
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            AddressTypeId = addressType.Id,
            CountryId = country.Id,
            CityId = city.Id,
            DistrictId = district?.Id,
            AddressLine = address.AddressLine,
            PostalCode = address.PostalCode,
            IsDefault = address.IsDefault,
            IsBlocked = false,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        await _customerAddressRepository.AddAsync(customerAddress);
        await _customerAddressRepository.SaveChangesAsync();
    }

    #endregion

    #region Eşleştirme Metodları

    /// <summary>
    /// Country text eşleştirmesi yapar (case-insensitive, contains).
    /// </summary>
    private async Task<Country?> MatchCountryAsync(string? countryName)
    {
        if (string.IsNullOrWhiteSpace(countryName))
        {
            return await _countryRepository
                .GetWhere(c => c.Name.Contains("Türkiye") || c.Name.Contains("Turkey"), tracking: false)
                .FirstOrDefaultAsync();
        }

        var normalizedName = countryName.Trim().ToLowerInvariant();

        return await _countryRepository
            .GetWhere(c => c.Name.ToLower().Contains(normalizedName), tracking: false)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// City text eşleştirmesi yapar (case-insensitive, contains).
    /// </summary>
    private async Task<City?> MatchCityAsync(string? cityName, Guid countryId)
    {
        if (string.IsNullOrWhiteSpace(cityName))
        {
            return null;
        }

        var normalizedName = cityName.Trim().ToLowerInvariant();

        return await _cityRepository
            .GetWhere(c => c.CountryId == countryId && c.Name.ToLower().Contains(normalizedName), tracking: false)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// District text eşleştirmesi yapar. Bulunamazsa yeni district oluşturur.
    /// </summary>
    private async Task<District> MatchOrCreateDistrictAsync(string districtName, Guid cityId)
    {
        var normalizedName = districtName.Trim();

        var existingDistrict = await _districtRepository
            .GetWhere(d => d.CityId == cityId && d.Name.ToLower().Contains(normalizedName.ToLowerInvariant()), tracking: false)
            .FirstOrDefaultAsync();

        if (existingDistrict is not null)
        {
            return existingDistrict;
        }

        // İlçe bulunamadı, yeni oluştur
        var newDistrict = new District
        {
            Id = Guid.NewGuid(),
            CityId = cityId,
            Name = normalizedName,
            IsBlocked = false,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        await _districtRepository.AddAsync(newDistrict);
        await _districtRepository.SaveChangesAsync();

        return newDistrict;
    }

    #endregion
}
