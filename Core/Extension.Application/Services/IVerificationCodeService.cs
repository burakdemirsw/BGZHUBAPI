using System;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Extension.Application.DTOs.Verification;

namespace Extension.Application.Services
{
    /// <summary>
    /// Müşteri doğrulama kodlarının (SMS) yaşam döngüsü: üret → gönderildi olarak işaretle → doğrula.
    /// Kodun müşteriye iletilmesi (NetGsm) bu servisin işi değildir; servis yalnızca kaydı yönetir.
    /// </summary>
    public interface IVerificationCodeService
    {
        /// <summary>
        /// Belge için 6 haneli yeni kod üretir ve <c>IsActive = false</c> ile kaydeder.
        /// Aynı belgenin bekleyen eski kodları pasife çekilir; her belgenin tek geçerli kodu olur.
        /// </summary>
        Task<VerificationCodeResponse> CreateAsync(CreateVerificationCodeRequest request);

        /// <summary>
        /// SMS sağlayıcısına başarıyla iletilen kodu aktif eder (<c>IsActive = true</c>) — doğrulanmayı bekler.
        /// </summary>
        Task<VerificationCodeResponse> ActivateAsync(Guid id);

        /// <summary>
        /// Müşterinin girdiği kodu doğrular; eşleşen aktif kayıt <c>IsActive = false</c> yapılarak tüketilir.
        /// Eşleşme yoksa <c>AppErrors.VerificationCodeInvalid</c> fırlatılır.
        /// </summary>
        Task<VerificationCodeResponse> VerifyAsync(VerifyVerificationCodeRequest request);

        /// <summary>Kaydı Id ile getirir; yoksa <c>AppErrors.VerificationCodeNotFound</c> fırlatır.</summary>
        Task<VerificationCodeResponse> GetByIdAsync(Guid id);

        /// <summary>Belgenin doğrulanmayı bekleyen aktif kodunu getirir; yoksa null döner.</summary>
        Task<VerificationCodeResponse?> GetActiveAsync(Guid companyId, Guid extensionId, string referenceNumber);

        /// <summary>Şirketin doğrulama kodlarını filtreli ve sayfalı listeler.</summary>
        Task<PagedResult<VerificationCodeResponse>> GetPagedAsync(VerificationCodePagedRequest request);
    }
}
