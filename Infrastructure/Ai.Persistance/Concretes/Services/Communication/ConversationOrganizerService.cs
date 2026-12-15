#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Services.Communication
{
    /// <inheritdoc />
    public sealed class ConversationOrganizerService(
        AIMessageDbContext context,
        IConversationService conversationService) : IConversationOrganizerService
    {
        private const int SectionNameMaxLength = 50;
        private const int MaxSections = 30;

        /// <inheritdoc />
        public Task<List<ConversationSectionResponse>> GetSectionsAsync(Guid userId, CancellationToken cancellationToken = default)
            => context.ConversationSections
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .OrderBy(s => s.CreatedDate)
                .Select(s => new ConversationSectionResponse(s.Id, s.Name))
                .ToListAsync(cancellationToken);

        /// <inheritdoc />
        public async Task<ConversationSectionResponse> CreateSectionAsync(Guid userId, string? name, CancellationToken cancellationToken = default)
        {
            var validName = await ValidateNameAsync(userId, name, sectionId: null, cancellationToken);

            if (await context.ConversationSections.CountAsync(s => s.UserId == userId, cancellationToken) >= MaxSections)
                throw AppErrors.ConversationSectionInvalid($"En fazla {MaxSections} bölüm açabilirsiniz.");

            var now = DateTime.UtcNow;
            var section = new ConversationSection
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = validName,
                CreatedDate = now,
                UpdatedDate = now
            };
            context.ConversationSections.Add(section);
            await context.SaveChangesAsync(cancellationToken);

            return new ConversationSectionResponse(section.Id, section.Name);
        }

        /// <inheritdoc />
        public async Task<ConversationSectionResponse> RenameSectionAsync(Guid userId, Guid sectionId, string? name, CancellationToken cancellationToken = default)
        {
            var section = await GetOwnedSectionAsync(userId, sectionId, cancellationToken);
            section.Name = await ValidateNameAsync(userId, name, sectionId, cancellationToken);
            section.UpdatedDate = DateTime.UtcNow;
            await context.SaveChangesAsync(cancellationToken);

            return new ConversationSectionResponse(section.Id, section.Name);
        }

        /// <inheritdoc />
        public async Task DeleteSectionAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken = default)
        {
            var section = await GetOwnedSectionAsync(userId, sectionId, cancellationToken);
            var states = await context.ConversationUserStates
                .Where(s => s.SectionId == sectionId)
                .ToListAsync(cancellationToken);

            foreach (var state in states)
            {
                state.SectionId = null;
                RemoveIfEmpty(state);
            }

            context.ConversationSections.Remove(section);
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public Task SetPinnedAsync(Guid userId, Guid conversationId, bool isPinned, CancellationToken cancellationToken = default)
            => ChangeStateAsync(userId, conversationId, state => state.IsPinned = isPinned, cancellationToken);

        /// <inheritdoc />
        public async Task MoveToSectionAsync(Guid userId, Guid conversationId, Guid? sectionId, CancellationToken cancellationToken = default)
        {
            if (sectionId is { } id)
                await GetOwnedSectionAsync(userId, id, cancellationToken);

            await ChangeStateAsync(userId, conversationId, state => state.SectionId = sectionId, cancellationToken);
        }

        // ---- Yardımcılar ----

        private async Task ChangeStateAsync(Guid userId, Guid conversationId, Action<ConversationUserState> apply, CancellationToken cancellationToken)
        {
            await conversationService.GetAccessibleConversationCompanyIdAsync(userId, conversationId);

            var state = await context.ConversationUserStates
                .FirstOrDefaultAsync(s => s.UserId == userId && s.ConversationId == conversationId, cancellationToken);
            if (state is null)
            {
                state = new ConversationUserState { UserId = userId, ConversationId = conversationId };
                context.ConversationUserStates.Add(state);
            }

            apply(state);
            RemoveIfEmpty(state);
            await context.SaveChangesAsync(cancellationToken);
        }

        private void RemoveIfEmpty(ConversationUserState state)
        {
            if (!state.IsPinned && state.SectionId is null)
                context.ConversationUserStates.Remove(state);
        }

        private async Task<ConversationSection> GetOwnedSectionAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken)
            => await context.ConversationSections.FirstOrDefaultAsync(s => s.Id == sectionId && s.UserId == userId, cancellationToken)
                ?? throw AppErrors.ConversationSectionNotFound;

        private async Task<string> ValidateNameAsync(Guid userId, string? name, Guid? sectionId, CancellationToken cancellationToken)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length is 0 or > SectionNameMaxLength)
                throw AppErrors.ConversationSectionInvalid($"Bölüm adı boş olamaz ve en fazla {SectionNameMaxLength} karakter olabilir.");

            var isTaken = await context.ConversationSections
                .AnyAsync(s => s.UserId == userId && s.Name == trimmed && s.Id != sectionId, cancellationToken);

            return isTaken ? throw AppErrors.ConversationSectionNameExists : trimmed;
        }
    }
}
