using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Sms;
using Extension.Application.Repositories;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.Sms
{
    /// <summary>
    /// Şirketin <c>sms</c> kategorisindeki aktif extension'ını bulur ve gönderimi o sağlayıcıya devreder.
    /// Birden fazla aktif sağlayıcı varsa <c>CompanyExtensions.Priority</c> küçük olan kazanır.
    /// Yeni bir sağlayıcı eklemek: servisini yazıp buraya tek satır eşleme eklemek yeterlidir.
    /// </summary>
    public class SmsSenderService : ISmsSenderService
    {
        /// <summary>dbo.ExtensionCategories (Code).</summary>
        private const string SmsCategoryCode = "sms";

        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly INetGsmService _netGsmService;
        private readonly ITelsamService _telsamService;

        public SmsSenderService(
            ICompanyExtensionRepository companyExtensionRepository,
            INetGsmService netGsmService,
            ITelsamService telsamService)
        {
            _companyExtensionRepository = companyExtensionRepository;
            _netGsmService = netGsmService;
            _telsamService = telsamService;
        }

        /// <summary>
        /// Numaraya mesajı şirketin aktif SMS sağlayıcısıyla gönderir.
        /// </summary>
        public async Task<SmsSendResult> SendSmsAsync(
            Guid companyId,
            string phoneNumber,
            string message,
            string? providerCode = null,
            CancellationToken cancellationToken = default)
        {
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

            return providerCode.Trim().ToLowerInvariant() switch
            {
                "netgsm" => await _netGsmService.SendSmsAsync(companyId, phoneNumber, message, cancellationToken),
                "telsam" => await _telsamService.SendSmsAsync(companyId, phoneNumber, message, cancellationToken),
                _ => new SmsSendResult(false, null, "SMS_PROVIDER", $"'{providerCode}' SMS sağlayıcısı desteklenmiyor.")
            };
        }
    }
}
