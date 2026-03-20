using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Shortcut;

namespace Application.Services
{
    public interface IShortcutService
    {
        // ══════════════════════════════════════
        //  SHORTCUT TYPE
        // ══════════════════════════════════════

        Task<PagedResult<ShortcutTypeResponse>> GetShortcutTypesPagedAsync(PaginationRequest request);
        Task<ShortcutTypeResponse> GetShortcutTypeByIdAsync(Guid id);
        Task<List<ShortcutTypeResponse>> GetShortcutTypesByUserIdAsync(Guid userId);
        Task<ShortcutTypeResponse> CreateShortcutTypeAsync(CreateShortcutTypeRequest request);
        Task UpdateShortcutTypeAsync(Guid id, UpdateShortcutTypeRequest request);
        Task DeleteShortcutTypeAsync(Guid id);

        // ══════════════════════════════════════
        //  SHORTCUT
        // ══════════════════════════════════════

        Task<PagedResult<ShortcutResponse>> GetShortcutsPagedAsync(PaginationRequest request);
        Task<ShortcutResponse> GetShortcutByIdAsync(Guid id);
        Task<List<ShortcutResponse>> GetShortcutsByUserIdAsync(Guid userId);
        Task<List<ShortcutResponse>> GetShortcutsByTypeIdAsync(Guid typeId);
        Task<List<ShortcutResponse>> GetSharedShortcutsAsync();
        Task<ShortcutResponse?> GetShortcutByShortCodeAsync(Guid userId, string shortCode);
        Task<ShortcutResponse> CreateShortcutAsync(CreateShortcutRequest request);
        Task UpdateShortcutAsync(Guid id, UpdateShortcutRequest request);
        Task DeleteShortcutAsync(Guid id);
    }
}
