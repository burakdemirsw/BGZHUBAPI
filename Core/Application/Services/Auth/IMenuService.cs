using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Menu;

namespace Application.Services
{
    /// <summary>
    /// Menü CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IMenuService
    {
        Task<List<MenuResponse>> GetAllAsync();
        Task<MenuResponse> GetByIdAsync(Guid id);
        Task<MenuResponse> CreateAsync(CreateMenuRequest request);
        Task UpdateAsync(Guid id, UpdateMenuRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Yan menünün düzenleme modundaki ad, sıra ve başlık değişikliklerini tek seferde kaydeder.
        /// </summary>
        Task ArrangeAsync(ArrangeMenusRequest request);
    }
}
