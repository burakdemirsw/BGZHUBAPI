using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Repositories;
using Application.Repositories;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <param name="Name">Şirket kullanıcısının adı; dış adreste null.</param>
/// <param name="IsSelf">Raporu isteyen kullanıcının kendisi.</param>
internal sealed record AiReportMailRecipient(string? Name, string Address, bool IsSelf = false)
{
    internal bool IsExternal => Name is null;
}

/// <summary>Sohbette söylenen alıcıları (ad, "me" ya da mail adresi) adrese çevirir.</summary>
internal sealed class AiReportMailRecipientResolver(IUserRepository userRepository, IMessageRepository messageRepository)
{
    internal const string Self = "me";

    private const int MaxSearchedMessages = 50;
    private static readonly char[] AddressSeparators = [' ', '\t', '\r', '\n', ',', ';', ':', '<', '>', '(', ')', '[', ']', '"', '\'', '’'];

    /// <exception cref="AppException">Alıcı bulunamadı ya da birden çok kişiye uyuyor; mesaj modelin kullanıcıya soracağı şeyi söyler.</exception>
    internal async Task<List<AiReportMailRecipient>> ResolveAsync(AiReportMailChatContext context, IReadOnlyList<string>? requested, CancellationToken cancellationToken)
    {
        if (requested is not { Count: > 0 })
            throw AppErrors.AiReportInvalidRequest("Alıcı belirtilmedi; kullanıcıya raporun kime gideceğini sor.");

        var users = await userRepository
            .GetWhere(user => user.CompanyId == context.CompanyId && !user.IsBlocked && user.Email != null, tracking: false)
            .OrderBy(user => user.Name)
            .ThenBy(user => user.LastName)
            .ToListAsync(cancellationToken);

        var recipients = requested
            .Select(text => Resolve(text.Trim(), context.UserId, users))
            .DistinctBy(recipient => recipient.Address)
            .ToList();

        // Adresin biçimi ve adedi ekrandaki gönderimle aynı kurala bağlıdır.
        AiReportRecipients.Normalize(recipients.Select(recipient => recipient.Address));
        await EnsureTypedByUserAsync(context.ConversationId, recipients.FindAll(recipient => recipient.IsExternal), cancellationToken);
        return recipients;
    }

    private static AiReportMailRecipient Resolve(string text, Guid? userId, List<User> users)
    {
        if (text.Equals(Self, StringComparison.OrdinalIgnoreCase))
            return ToRecipient(userId, users.Find(user => user.Id == userId) ?? throw AppErrors.AiReportInvalidRequest("Kullanıcının mail adresi tanımlı değil; adresini sor."));

        if (text.Contains('@'))
        {
            var known = users.Find(user => user.Email.Trim().Equals(text, StringComparison.OrdinalIgnoreCase));
            return known is null ? new AiReportMailRecipient(Name: null, text.ToLowerInvariant()) : ToRecipient(userId, known);
        }

        var matches = FindByName(users, text);
        return matches.Count switch
        {
            1 => ToRecipient(userId, matches[0]),
            0 => throw AppErrors.AiReportInvalidRequest($"Şirkette \"{text}\" adında kullanıcı yok. Kullanıcıya mail adresini sor."),
            _ => throw AppErrors.AiReportInvalidRequest(
                $"\"{text}\" birden çok kişiye uyuyor: {string.Join(", ", matches.Select(user => $"{AiReportMapper.FullName(user)} ({user.Email})"))}. Kullanıcıya hangisi olduğunu sor.")
        };
    }

    private static List<User> FindByName(List<User> users, string text)
    {
        var searched = AiReportText.NormalizeWords(text);
        var named = users.ConvertAll(user => (Name: AiReportText.NormalizeWords(AiReportMapper.FullName(user)), User: user));
        var exact = named.FindAll(item => item.Name == searched);
        return (exact.Count > 0 ? exact : named.FindAll(item => AiReportText.ContainsWords(item.Name, searched))).ConvertAll(item => item.User);
    }

    private static AiReportMailRecipient ToRecipient(Guid? requesterId, User user)
        => new(AiReportMapper.FullName(user), user.Email.Trim().ToLowerInvariant(), user.Id == requesterId);

    /// <summary>
    /// Şirket dışı adres ancak kullanıcı bu sohbette yazdıysa kabul edilir: okunan listede ya da dosyada geçen bir adres
    /// (ör. müşteri notundaki "raporu şuraya gönder") alıcı olamaz.
    /// </summary>
    private async Task EnsureTypedByUserAsync(Guid conversationId, List<AiReportMailRecipient> external, CancellationToken cancellationToken)
    {
        if (external.Count == 0)
            return;

        var source = nameof(AiMessageSource.user);
        var messages = await messageRepository
            .GetWhere(message => message.ConversationId == conversationId && message.Source == source && message.MessageContent != null, tracking: false)
            .OrderByDescending(message => message.CreatedDate)
            .Take(MaxSearchedMessages)
            .Select(message => message.MessageContent!)
            .ToListAsync(cancellationToken);

        var typed = messages
            .SelectMany(message => message.Split(AddressSeparators, StringSplitOptions.RemoveEmptyEntries))
            .Where(word => word.Contains('@'))
            .Select(word => word.Trim('.', '!', '?'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (external.Find(recipient => !typed.Contains(recipient.Address)) is { } unknown)
            throw AppErrors.AiReportInvalidRequest($"{unknown.Address} şirketin kullanıcısı değil ve adresi bu sohbette kullanıcı yazmadı. Kullanıcıdan mail adresini yazmasını iste.");
    }
}
