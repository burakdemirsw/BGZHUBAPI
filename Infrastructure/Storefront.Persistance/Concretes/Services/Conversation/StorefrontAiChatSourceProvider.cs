using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <summary>
/// Sohbetler ekranındaki "AI'ya sor" paneli: sitedeki sohbetin müşterisini AI Sohbet'e tanıtır. Kayıt sohbetin kendisidir
/// (<see cref="StorefrontChatSession"/>).
/// </summary>
public sealed class StorefrontAiChatSourceProvider(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository) : IAiChatSourceProvider
{
    private const int MaxOrderNumbers = 10;

    /// <inheritdoc />
    public string AppCode => AppCodes.StorefrontAssistant;

    /// <inheritdoc />
    public string MenuUrl => StorefrontPushTypes.ConversationsUrl;

    /// <inheritdoc />
    public async Task<AiChatSourceCustomer?> FindCustomerAsync(Guid companyId, Guid recordId, CancellationToken cancellationToken = default)
    {
        var customers = customerRepository.GetAll(tracking: false);
        var communications = communicationRepository.GetAll(tracking: false);

        var session = await sessionRepository
            .GetWhere(s => s.Id == recordId && s.CompanyId == companyId, tracking: false)
            .Select(s => new
            {
                s.VisitorName,
                s.VisitorPhone,
                s.VerifiedPhone,
                s.IsCustomerRecognized,
                CustomerName = customers.Where(c => c.Id == s.CustomerId).Select(c => c.FirstName + " " + c.LastName).FirstOrDefault(),
                CustomerPhone = communications
                    .Where(c => c.CustomerId == s.CustomerId && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile)
                    .Select(c => c.CommAddress)
                    .FirstOrDefault(),
                CustomerEmail = communications
                    .Where(c => c.CustomerId == s.CustomerId && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Email)
                    .Select(c => c.CommAddress)
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (session is null)
            return null;

        var orderNumbers = await orderRepository
            .GetWhere(o => o.SessionId == recordId && o.ExternalOrderNumber != null, tracking: false)
            .OrderByDescending(o => o.CreatedDate)
            .Select(o => o.ExternalOrderNumber!)
            .Take(MaxOrderNumbers)
            .ToListAsync(cancellationToken);

        return new AiChatSourceCustomer(
            StorefrontConversationRules.DisplayName(session.CustomerName, session.VisitorName, session.IsCustomerRecognized),
            session.CustomerPhone ?? StorefrontConversationRules.VisitorPhone(session.VisitorPhone),
            !string.IsNullOrEmpty(session.VerifiedPhone),
            session.CustomerEmail,
            orderNumbers);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        Guid companyId, IReadOnlyCollection<Guid> recordIds, CancellationToken cancellationToken = default)
    {
        var customers = customerRepository.GetAll(tracking: false);
        var communications = communicationRepository.GetAll(tracking: false);

        var sessions = await sessionRepository
            .GetWhere(s => s.CompanyId == companyId && recordIds.Contains(s.Id), tracking: false)
            .Select(s => new
            {
                s.Id,
                s.VisitorName,
                s.VisitorPhone,
                s.IsCustomerRecognized,
                CustomerName = customers.Where(c => c.Id == s.CustomerId).Select(c => c.FirstName + " " + c.LastName).FirstOrDefault(),
                CustomerPhone = communications
                    .Where(c => c.CustomerId == s.CustomerId && c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile)
                    .Select(c => c.CommAddress)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var names = new Dictionary<Guid, string>();
        foreach (var session in sessions)
        {
            var name = StorefrontConversationRules.DisplayName(session.CustomerName, session.VisitorName, session.IsCustomerRecognized)
                ?? session.CustomerPhone
                ?? StorefrontConversationRules.VisitorPhone(session.VisitorPhone);
            if (name is not null)
                names[session.Id] = name;
        }

        return names;
    }
}
