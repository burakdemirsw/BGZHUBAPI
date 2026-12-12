using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.User;

namespace Application.Services
{
    public interface IUserService
    {
        Task<(List<UserResponse> Items, int TotalCount)> GetAllAsync(int page, int pageSize, Guid? companyId = null);
        Task<UserResponse> GetByIdAsync(Guid id);
        Task<UserResponse> GetByEmailAsync(string email);
        Task<UserResponse> CreateAsync(CreateUserRequest request);
        Task UpdateAsync(Guid id, UpdateUserRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Kullanıcıyı üyelik kayıtlarıyla (rol, uygulama, fatura bilgisi) birlikte siler. Personel yalnız kendi
        /// şirketindekini, Sistem Yöneticisi her şirketinkini siler; başka şirketin kullanıcısı
        /// <c>AppErrors.CompanyAccessDenied</c>, kendini silme <c>AppErrors.UserCannotDeleteSelf</c>; kullanıcıya bağlı
        /// geçmiş kayıt (mesaj, konuşma, talep ...) varsa <c>AppErrors.UserHasRelatedRecords</c>.
        /// </summary>
        Task DeleteCompanyUserAsync(Guid id, Guid requestedByUserId);

        /// <summary>
        /// Kullanıcıya e-posta onay maili gönderir.
        /// </summary>
        Task SendConfirmMailToUserAsync(Guid userId);

        /// <summary>
        /// Kullanıcının e-postasını token ile onaylar.
        /// </summary>
        Task ConfirmUserMailAsync(Guid userId, string token);
    }
}
