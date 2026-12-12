#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    public sealed class AiQuotaPackService(AIMessageDbContext context) : IAiQuotaPackService
    {
        private const int MaxNameLength = 100;

        /// <inheritdoc />
        public async Task<List<AiQuotaPackResponse>> GetListAsync(bool onlyActive, CancellationToken cancellationToken = default)
        {
            var packs = await context.AiQuotaPacks.AsNoTracking()
                .Where(p => !onlyActive || p.IsActive)
                .OrderBy(p => p.SortOrder).ThenBy(p => p.AnswerCount)
                .ToListAsync(cancellationToken);
            return packs.Select(ToResponse).ToList();
        }

        /// <inheritdoc />
        public async Task<AiQuotaPackResponse> SaveAsync(SaveAiQuotaPackRequest request, CancellationToken cancellationToken = default)
        {
            var name = (request.Name ?? string.Empty).Trim();
            if (name.Length is 0 or > MaxNameLength || request.AnswerCount <= 0 || request.Price <= 0)
                throw AppErrors.AiQuotaPackInvalid;

            var now = DateTime.Now;
            AiQuotaPack pack;
            if (request.Id is { } id)
            {
                pack = await context.AiQuotaPacks.FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw AppErrors.AiQuotaPackNotFound;
            }
            else
            {
                pack = new AiQuotaPack { Id = Guid.NewGuid(), CreatedDate = now };
                context.AiQuotaPacks.Add(pack);
            }

            pack.Name = name;
            pack.AnswerCount = request.AnswerCount;
            pack.Price = request.Price;
            pack.CurrencyCode = BillingCurrencies.Normalize(request.CurrencyCode);
            pack.SortOrder = request.SortOrder;
            pack.IsActive = request.IsActive;
            pack.UpdatedDate = now;
            await context.SaveChangesAsync(cancellationToken);
            return ToResponse(pack);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var pack = await context.AiQuotaPacks.FirstOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw AppErrors.AiQuotaPackNotFound;
            if (await context.SubscriptionPayments.AnyAsync(p => p.AiQuotaPackId == id, cancellationToken))
                throw AppErrors.AiQuotaPackInUse;

            context.AiQuotaPacks.Remove(pack);
            await context.SaveChangesAsync(cancellationToken);
        }

        private static AiQuotaPackResponse ToResponse(AiQuotaPack p) =>
            new(p.Id, p.Name, p.AnswerCount, p.Price, p.CurrencyCode, p.SortOrder, p.IsActive);
    }

    /// <summary>Fiyat yazılabilen para birimleri; tahsilat TL'dir, döviz TCMB satış kuruyla çevrilir.</summary>
    internal static class BillingCurrencies
    {
        private static readonly HashSet<string> Supported = new() { "TRY", "USD", "EUR" };

        public static string Normalize(string? code)
        {
            var value = (code ?? string.Empty).Trim().ToUpperInvariant();
            return Supported.Contains(value) ? value : throw AppErrors.BillingCurrencyInvalid;
        }
    }
}
