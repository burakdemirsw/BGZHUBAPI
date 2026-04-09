using Application.Constants;
using Application.DTOs.Trendyol;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Persistance.Concretes.Services;

/// <summary>
/// Trendyol marketplace entegrasyon servisi.
/// Basic Auth ile HttpClient oluşturur, Q&amp;A sorgu/cevap ve senkronizasyon işlemlerini yürütür.
/// </summary>
public class TrendyolService : ITrendyolService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string TrendyolApiBase = "https://apigw.trendyol.com/integration";
    private const string TrendyolPlatformName = "Trendyol";

    private readonly IIntegrationPropertyRepository _integrationPropertyRepository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ICustomerRepository _customerRepository;
    private readonly ICustomerDescriptionRepository _customerDescriptionRepository;
    private readonly IIntegrationCustomerRepository _integrationCustomerRepository;
    private readonly IConversationRepository _conversationRepository;
    private readonly IMessageRepository _messageRepository;
    private readonly IUserIntegrationUserSocialMediaAccountRepository _userIntSmaRepository;
    private readonly ISocialMediaAccountRepository _socialMediaAccountRepository;

    public TrendyolService(
        IIntegrationPropertyRepository integrationPropertyRepository,
        IHttpClientFactory httpClientFactory,
        ICustomerRepository customerRepository,
        ICustomerDescriptionRepository customerDescriptionRepository,
        IIntegrationCustomerRepository integrationCustomerRepository,
        IConversationRepository conversationRepository,
        IMessageRepository messageRepository,
        IUserIntegrationUserSocialMediaAccountRepository userIntSmaRepository,
        ISocialMediaAccountRepository socialMediaAccountRepository)
    {
        _integrationPropertyRepository = integrationPropertyRepository;
        _httpClientFactory = httpClientFactory;
        _customerRepository = customerRepository;
        _customerDescriptionRepository = customerDescriptionRepository;
        _integrationCustomerRepository = integrationCustomerRepository;
        _conversationRepository = conversationRepository;
        _messageRepository = messageRepository;
        _userIntSmaRepository = userIntSmaRepository;
        _socialMediaAccountRepository = socialMediaAccountRepository;
    }

    // ══════════════════════════════════════
    //  CLIENT & CONNECTION
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol API için Basic Auth ve User-Agent header'ları ayarlanmış HttpClient döndürür.
    /// IntegrationProperties'den ApiKey, ApiSecret ve SupplierId değerlerini okur.
    /// </summary>
    public async Task<HttpClient> GetTrendyolClientAsync(Guid integrationUserId, Guid companyId)
    {
        var props = await GetPropertiesAsync(integrationUserId, companyId);

        var apiKey = props.ApiKey;
        var apiSecret = props.ApiSecret;
        var supplierId = props.SupplierId;

        var client = _httpClientFactory.CreateClient("Trendyol");

        string authorizationHeader = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", authorizationHeader);

        client.DefaultRequestHeaders.Add("User-Agent", $"{supplierId}-SelfIntegration");

        return client;
    }
    /// <summary>
    /// Trendyol bağlantısını test eder.
    /// Sorular endpoint'ine istek atar, 403 dönmezse bağlantı geçerlidir.
    /// </summary>
    public async Task<bool> TestTrendyolAsync(Guid integrationUserId, Guid companyId)
    {
        try
        {
            var props = await GetPropertiesAsync(integrationUserId, companyId);

            var now = DateTimeOffset.UtcNow;
            var endDate = now.ToUnixTimeMilliseconds();
            var startDate = now.AddDays(-7).ToUnixTimeMilliseconds();

            var url = $"{TrendyolApiBase}/qna/sellers/{props.SupplierId}/questions/filter" +
                      $"?startDate={startDate}&endDate={endDate}&status=ANSWERED&page=0&size=1";

            using var client = await GetTrendyolClientAsync(integrationUserId, companyId);
            var response = await client.GetAsync(url);

            return response.StatusCode != System.Net.HttpStatusCode.Forbidden;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Trendyol marka listesini sayfalı olarak çeker.
    /// GET /sapigw/brands?page={page}&amp;size={size}
    /// </summary>
    public async Task<List<TrendyolBrand>> GetBrandsAsync(TrendyolGetBrandsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.GetAsync($"https://api.trendyol.com/sapigw/brands?page={request.Page}&size={request.Size}");
        response.EnsureSuccessStatusCode();

        var jsonResponse = await response.Content.ReadAsStringAsync();
        var result = JsonConvert.DeserializeObject<List<TrendyolBrand>>(jsonResponse);
        return result ?? [];
    }

    // ══════════════════════════════════════
    //  Q&A - MÜŞTERI SORULARI
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol müşteri sorularını filtreli olarak çeker.
    /// GET /integration/qna/sellers/{sellerId}/questions/filter
    /// </summary>
    public async Task<TrendyolQuestionsPagedResponse> GetQuestionsAsync(TrendyolQuestionsFilterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var props = await GetPropertiesAsync(request.IntegrationUserId, request.CompanyId);

        var queryParams = new List<string>
        {
            $"page={request.Page}",
            $"size={request.Size}"
        };

        if (!string.IsNullOrWhiteSpace(request.Barcode))
            queryParams.Add($"barcode={Uri.EscapeDataString(request.Barcode)}");

        if (request.StartDate.HasValue)
            queryParams.Add($"startDate={request.StartDate.Value}");

        if (request.EndDate.HasValue)
            queryParams.Add($"endDate={request.EndDate.Value}");

        if (request.Status.HasValue)
            queryParams.Add($"status={request.Status.Value}");

        if (request.OrderByField.HasValue)
            queryParams.Add($"orderByField={request.OrderByField.Value}");

        if (request.OrderByDirection.HasValue)
            queryParams.Add($"orderByDirection={request.OrderByDirection.Value}");

        var url = $"{TrendyolApiBase}/qna/sellers/{props.SupplierId}/questions/filter?{string.Join("&", queryParams)}";

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TrendyolQuestionsPagedResponse>(JsonOptions)
            ?? throw new InvalidOperationException("Trendyol soru listesi okunamadı.");

        return result;
    }

    /// <summary>
    /// Trendyol müşteri sorusunu ID ile çeker.
    /// GET /integration/qna/sellers/{sellerId}/questions/{id}
    /// </summary>
    public async Task<TrendyolQuestionDto> GetQuestionByIdAsync(TrendyolGetQuestionByIdRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var props = await GetPropertiesAsync(request.IntegrationUserId, request.CompanyId);

        var url = $"{TrendyolApiBase}/qna/sellers/{props.SupplierId}/questions/{request.QuestionId}";

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TrendyolQuestionDto>(JsonOptions)
            ?? throw new InvalidOperationException("Trendyol soru detayı okunamadı.");

        return result;
    }

    /// <summary>
    /// Trendyol müşteri sorusunu cevaplar.
    /// POST /integration/qna/sellers/{sellerId}/questions/{questionId}/answers
    /// Cevap metni 10-2000 karakter arasında olmalıdır.
    /// </summary>
    public async Task<TrendyolAnswerQuestionResponse> AnswerQuestionAsync(TrendyolAnswerQuestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Text))
            throw new ArgumentException("Cevap metni boş olamaz.", nameof(request));

        if (request.Text.Length < 10)
            throw new ArgumentException("Cevap metni en az 10 karakter olmalıdır.", nameof(request));

        if (request.Text.Length > 2000)
            throw new ArgumentException("Cevap metni en fazla 2000 karakter olmalıdır.", nameof(request));

        var props = await GetPropertiesAsync(request.IntegrationUserId, request.CompanyId);

        var url = $"{TrendyolApiBase}/qna/sellers/{props.SupplierId}/questions/{request.QuestionId}/answers";

        var body = new { text = request.Text };

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.PostAsJsonAsync(url, body, JsonOptions);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TrendyolAnswerQuestionResponse>(JsonOptions)
            ?? throw new InvalidOperationException("Trendyol cevap yanıtı okunamadı.");

        return result;
    }


 


    // ══════════════════════════════════════
    //  SYNC - SORU SENKRONİZASYONU
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol sorularını çeker, her soru için:
    /// 1. Müşteri kaydı açar (veya mevcut olanı bulur)
    /// 2. CustomerDescription oluşturur
    /// 3. IntegrationCustomer bağlantısı kurar
    /// 4. Conversation oluşturur
    /// 5. Soru metnini ilk mesaj olarak kaydeder
    /// CompanyId bazında çalışır.
    /// </summary>
    public async Task<TrendyolSyncQuestionsResponse> SyncQuestionsAsync(TrendyolSyncQuestionsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // UserIntegrationUserSocialMediaAccount'u companyId + integrationUserId ile bul
        var userIntSma = await _userIntSmaRepository
            .GetWhere(x => x.CompanyId == request.CompanyId && x.IntegrationUserId == request.IntegrationUserId, tracking: false)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Bu şirket için Trendyol UserIntegrationUserSocialMediaAccount kaydı bulunamadı.");

        // SocialMediaAccount'u bul (Trendyol platformu)
        var socialMediaAccount = await _socialMediaAccountRepository
            .GetWhere(s => s.Name == TrendyolPlatformName && !s.IsBlocked, tracking: false)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Trendyol sosyal medya hesabı bulunamadı.");

        // Soruları Trendyol API'den çek
        var filterRequest = new TrendyolQuestionsFilterRequest(
            request.IntegrationUserId,
            request.CompanyId,
            Size: request.Size,
            Page: request.Page,
            StartDate: request.StartDate,
            EndDate: request.EndDate,
            Status: request.Status);

        var questionsResponse = await GetQuestionsAsync(filterRequest);

        var details = new List<TrendyolSyncedQuestionDetail>();
        int newCustomersCreated = 0;
        int newConversationsCreated = 0;
        int newMessagesCreated = 0;
        int skippedAlreadyExists = 0;

        foreach (var question in questionsResponse.Content)
        {
            var platformAccountId = question.CustomerId.ToString();

            // Aynı soru için conversation zaten var mı kontrol et (PlatformMessageId ile)
            var existingConversationMessage = await _messageRepository
                .GetWhere(m => m.PlatformMessageId == question.Id.ToString()
                    && m.Conversation != null
                    && m.Conversation.CompanyId == request.CompanyId, tracking: false)
                .FirstOrDefaultAsync();

            if (existingConversationMessage is not null)
            {
                skippedAlreadyExists++;
                continue;
            }

            // 1. Müşteri bul veya oluştur (PlatformAccountId = Trendyol customerId)
            bool isNewCustomer = false;
            var customer = await _customerRepository
                .GetWhere(c => c.CompanyId == request.CompanyId
                    && c.PlatformAccountId == platformAccountId
                    && c.PlatformName == TrendyolPlatformName, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
            {
                isNewCustomer = true;
                var now = DateTime.Now;
                var customerName = question.ShowUserName && !string.IsNullOrWhiteSpace(question.UserName)
                    ? question.UserName
                    : $"Trendyol Müşteri #{question.CustomerId}";

                customer = new Customer
                {
                    Id = Guid.NewGuid(),
                    UserId = request.UserId,
                    SocialMediaAccountId = socialMediaAccount.Id,
                    CompanyId = request.CompanyId,
                    CustomerTypeId = CustomerTypeDefaults.Def,
                    PlatformAccountId = platformAccountId,
                    PlatformUsername = customerName,
                    PlatformName = TrendyolPlatformName,
                    Status = 1,
                    IsBlocked = false,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _customerRepository.AddAsync(customer);
                await _customerRepository.SaveChangesAsync();

                // CustomerDescription oluştur
                var nameParts = customerName.Split(' ', 2);
                var description = new CustomerDescription
                {
                    Id = Guid.NewGuid(),
                    CustomerId = customer.Id,
                    LangCode = "tr",
                    FirstName = nameParts[0],
                    LastName = nameParts.Length > 1 ? nameParts[1] : null,
                    Description = $"Trendyol üzerinden soru senkronizasyonu ile oluşturuldu",
                    IsIndividualCustomer = true,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _customerDescriptionRepository.AddAsync(description);
                await _customerDescriptionRepository.SaveChangesAsync();

                // IntegrationCustomer bağlantısı
                var integrationCustomer = new IntegrationCustomer
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    IntegrationUserId = request.IntegrationUserId,
                    CustomerId = customer.Id,
                    CreatedUserId = request.UserId.ToString(),
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _integrationCustomerRepository.AddAsync(integrationCustomer);
                await _integrationCustomerRepository.SaveChangesAsync();

                newCustomersCreated++;
            }

            // 2. Conversation oluştur
            var conversationNow = DateTime.Now;
            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                UserIntegrationUserSocialMediaAccountId = userIntSma.Id,
                CustomerId = customer.Id,
                CompanyId = request.CompanyId,
                ConversationTypeId = ConversationTypeDefaults.SocialMedia,
                IsFavorite = false,
                IsBlocked = false,
                IsArchived = false,
                IsLocked = false,
                IsEscalateToHuman = false,
                IsTest = false,
                CreatedDate = conversationNow,
                UpdatedDate = conversationNow
            };

            await _conversationRepository.AddAsync(conversation);
            await _conversationRepository.SaveChangesAsync();
            newConversationsCreated++;

            // 3. Soru metnini mesaj olarak kaydet
            Guid? messageId = null;
            if (!string.IsNullOrWhiteSpace(question.Text))
            {
                var messageContent = question.Text;
                if (!string.IsNullOrWhiteSpace(question.ProductName))
                    messageContent = $"[{question.ProductName}] {messageContent}";

                var message = new Message
                {
                    Id = Guid.NewGuid(),
                    ConversationId = conversation.Id,
                    PlatformMessageId = question.Id.ToString(),
                    MessageContent = messageContent,
                    Source = TrendyolPlatformName,
                    IsRead = false,
                    File = question.ImageUrl,
                    CreatedDate = conversationNow,
                    UpdatedDate = conversationNow
                };

                await _messageRepository.AddAsync(message);
                await _messageRepository.SaveChangesAsync();

                // Conversation'ın son mesaj bilgisini güncelle
                conversation = await _conversationRepository.GetByIdAsync(conversation.Id);
                if (conversation is not null)
                {
                    conversation.LastMessageId = message.Id;
                    conversation.LastMessageDate = conversationNow;
                    _conversationRepository.Update(conversation);
                    await _conversationRepository.SaveChangesAsync();
                }

                messageId = message.Id;
                newMessagesCreated++;
            }

            details.Add(new TrendyolSyncedQuestionDetail(
                question.Id,
                customer.Id,
                conversation.Id,
                messageId,
                isNewCustomer,
                true));
        }

        return new TrendyolSyncQuestionsResponse(
            questionsResponse.Content.Count,
            newCustomersCreated,
            newConversationsCreated,
            newMessagesCreated,
            skippedAlreadyExists,
            details);
    }

    // ══════════════════════════════════════
    //  PRIVATE HELPERS
    // ══════════════════════════════════════

    private async Task<TrendyolConnectionProps> GetPropertiesAsync(Guid integrationUserId, Guid companyId)
    {
        var properties = await _integrationPropertyRepository
            .GetWhere(p => p.IntegrationUserId == integrationUserId && p.CompanyId == companyId, tracking: false)
            .ToListAsync();

        var apiKey = properties
            .FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolApiKey.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol ApiKey bulunamadı.");

        var apiSecret = properties
            .FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolApiSecret.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol ApiSecret bulunamadı.");

        var supplierId = properties
            .FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolSupplierId.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol SupplierId bulunamadı.");

        return new TrendyolConnectionProps(supplierId, apiKey, apiSecret);
    }

    private sealed record TrendyolConnectionProps(string SupplierId, string ApiKey, string ApiSecret);
}
