#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.Mailing;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services.Mailing
{
    /// <inheritdoc />
    internal sealed class MailAudienceService(AIMessageDbContext context) : IMailAudienceService
    {
        private const int SampleCompanyCount = 5;

        /// <summary>Şirketi açan yetkilinin kullanıcı tipi; sonradan eklenen kullanıcılar "U" olur.</summary>
        private const string ManagerUserType = "M";

        /// <inheritdoc />
        public async Task<MailAudienceResponse> GetSummaryAsync(MailAudienceRequest request, CancellationToken cancellationToken = default)
        {
            var people = await GetPeopleAsync(request.Audience, cancellationToken);
            var members = await RemoveUnsubscribedAsync(people, request.Category, cancellationToken);
            var companies = members.Select(m => m.CompanyName).Distinct().ToList();
            return new MailAudienceResponse(
                members.Select(m => m.CompanyId).Distinct().Count(),
                members.Count,
                people.Count - members.Count,
                companies.Take(SampleCompanyCount).ToList());
        }

        /// <inheritdoc />
        public async Task<List<MailAudienceMember>> GetMembersAsync(MailAudienceRequest request, CancellationToken cancellationToken = default) =>
            await RemoveUnsubscribedAsync(await GetPeopleAsync(request.Audience, cancellationToken), request.Category, cancellationToken);

        private async Task<List<MailAudienceMember>> GetPeopleAsync(MailAudienceDto audience, CancellationToken cancellationToken)
        {
            var companies = CompaniesOf(audience);
            var users = context.Users.AsNoTracking().Where(u => !u.IsBlocked && u.Email != "");
            if (!audience.IsAllUsers)
                users = users.Where(u => u.UserTypeCode == ManagerUserType);

            var rows = await users
                .Join(companies, u => u.CompanyId, c => c.Id, (u, c) => new { u.Id, CompanyId = c.Id, CompanyName = c.Name, u.Email, u.Name })
                .OrderBy(r => r.CompanyName).ThenBy(r => r.Email)
                .ToListAsync(cancellationToken);
            return rows
                .DistinctBy(r => MailAddresses.Normalize(r.Email))
                .Select(r => new MailAudienceMember(r.Id, r.CompanyId, r.CompanyName, r.Email.Trim(), r.Name))
                .ToList();
        }

        private async Task<List<MailAudienceMember>> RemoveUnsubscribedAsync(
            List<MailAudienceMember> people, string category, CancellationToken cancellationToken)
        {
            if (!MailCategories.CanUnsubscribe(category))
                return people;

            var unsubscribed = await context.MailUnsubscribes.AsNoTracking().Select(u => u.Email).ToHashSetAsync(cancellationToken);
            return people.Where(p => !unsubscribed.Contains(MailAddresses.Normalize(p.Email))).ToList();
        }

        private IQueryable<Company> CompaniesOf(MailAudienceDto audience)
        {
            var now = DateTime.Now; // abonelik tarihleri yerel saattir
            var companies = context.Companies.AsNoTracking().Where(c => !c.IsBlocked);
            var running = context.Subscriptions.Where(s => s.IsActive && !s.IsCancelled && s.EndDate > now);
            switch (audience.Code)
            {
                case MailAudiences.All:
                    return companies;
                case MailAudiences.Active:
                    return companies.Where(c => running.Any(s => s.CompanyId == c.Id && s.BillingPeriod != SubscriptionBillingPeriods.Trial));
                case MailAudiences.Trial:
                    // Deneme sürerken lisans alan şirket artık müşteridir
                    return companies.Where(c => running.Any(s => s.CompanyId == c.Id && s.BillingPeriod == SubscriptionBillingPeriods.Trial)
                        && !running.Any(s => s.CompanyId == c.Id && s.BillingPeriod != SubscriptionBillingPeriods.Trial));
                case MailAudiences.Ended:
                    return companies.Where(c => context.Subscriptions.Any(s => s.CompanyId == c.Id) && !running.Any(s => s.CompanyId == c.Id));
                case MailAudiences.NoPlan:
                    return companies.Where(c => !context.Subscriptions.Any(s => s.CompanyId == c.Id));
                case MailAudiences.Plan when audience.PlanId is { } planId:
                    return companies.Where(c => running.Any(s => s.CompanyId == c.Id && s.PlanId == planId));
                case MailAudiences.Selected when audience.CompanyIds is { Count: > 0 } ids:
                    return companies.Where(c => ids.Contains(c.Id));
                default:
                    throw AppErrors.MailAudienceInvalid;
            }
        }
    }

    internal static class MailAddresses
    {
        /// <summary>Karşılaştırma için küçük harfli adres (Türkçe I / ı dönüşümü uygulanmaz).</summary>
        public static string Normalize(string email) => email.Trim().ToLowerInvariant();

        /// <summary>"ayse@ornek.com" → "a***@ornek.com"</summary>
        public static string Mask(string email)
        {
            var at = email.IndexOf('@');
            return at <= 0 ? "***" : $"{email[0]}***{email[at..]}";
        }
    }
}
