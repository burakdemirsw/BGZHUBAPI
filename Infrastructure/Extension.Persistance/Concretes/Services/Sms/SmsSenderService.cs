using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Extension.Application.DTOs.Sms;
using Extension.Application.Repositories;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.Sms
{
    /// <summary>
    /// Şirketin <c>sms</c> kategorisindeki aktif extension'ını bulur ve gönderimi o sağlayıcıya devreder.
    /// Birden fazla aktif sağlayıcı varsa <c>CompanyExtensions.Priority</c> küçük olan kazanır.
    /// Uygulamanın lisansı bittiyse SMS gönderilmez; bütün SMS'ler buradan geçtiği için kontrol yalnız buradadır.
    /// Yeni bir sağlayıcı eklemek: servisini yazıp buraya tek satır eşleme eklemek yeterlidir.
    /// </summary>
    public class SmsSenderService : ISmsSenderService
    {
        /// <summary>dbo.ExtensionCategories (Code).</summary>
        private const string SmsCategoryCode = "sms";

        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly INetGsmService _netGsmService;
        private readonly ITelsamService _telsamService;
        private readonly ISubscriptionServiceGate _serviceGate;

        public SmsSenderService(
            ICompanyExtensionRepository companyExtensionRepository,
            INetGsmService netGsmService,
            ITelsamService telsamService,
            ISubscriptionServiceGate serviceGate)
        {
            _companyExtensionRepository = companyExtensionRepository;
            _netGsmService = netGsmService;
            _telsamService = telsamService;
            _serviceGate = serviceGate;
        }

        /// <summary>
        /// Numaraya mesajı şirketin aktif SMS sağlayıcısıyla gönderir.
        /// </summary>
        public async Task<SmsSendResult> SendSmsAsync(
            Guid companyId,
            string appCode,
            string phoneNumber,
            string message,
            string? providerCode = null,
            CancellationToken cancellationToken = default)
        {
            // Metin sipariş takip sayfasında mağazanın müşterisine de görünebilir; abonelikten söz edilmez.
            if (await _serviceGate.IsStoppedAsync(companyId, appCode, cancellationToken))
                return new SmsSendResult(false, null, "SUBSCRIPTION_ENDED", "SMS gönderimi şu anda kapalı.");

            providerCode ??= await _companyExtensionRepository
                .GetWhere(x => x.CompanyId == companyId
                            && x.IsEnabled
                            && x.Extension.IsActive
                            && x.Extension.CategoryCode == SmsCategoryCode, tracking: false)
                .OrderBy(x => x.Priority)
                .Select(x => x.Extension.Code)
                .FirstOrDefaultAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(providerCode))
                return new SmsSendResult(false, null, "SMS_PROVIDER", "Şirket için aktif bir SMS sağlayıcısı tanımlı değil.");

            var code = providerCode.Trim().ToLowerInvariant();
            var result = code switch
            {
                "netgsm" => await _netGsmService.SendSmsAsync(companyId, phoneNumber, message, cancellationToken),
                "telsam" => await _telsamService.SendSmsAsync(companyId, phoneNumber, message, cancellationToken),
                _ => new SmsSendResult(false, null, "SMS_PROVIDER", $"'{providerCode}' SMS sağlayıcısı desteklenmiyor.")
            };

            return result with { ProviderCode = code };
        }
    }
}
