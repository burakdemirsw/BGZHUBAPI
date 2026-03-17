using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Note;

namespace Application.Services
{
    public interface INoteService
    {
        Task<List<NoteResponse>> GetAllAsync();
        Task<NoteResponse> GetByIdAsync(Guid id);
        Task<List<NoteResponse>> GetByUserIdAsync(Guid userId);
        Task<NoteResponse> CreateAsync(CreateNoteRequest request);
        Task UpdateAsync(Guid id, UpdateNoteRequest request);
        Task DeleteAsync(Guid id);
    }
}
