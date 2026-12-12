using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Alıcı adreslerinin denetimi ve virgüllü metin olarak saklanması.</summary>
internal static class AiReportRecipients
{
    internal const int MaxRecipients = 10;

    private const int MaxAddressLength = 254;

    /// <summary>Adresleri küçük harfe çevirir ve tekilleştirir.</summary>
    internal static List<string> Normalize(IEnumerable<string>? recipients)
    {
        var addresses = (recipients ?? [])
            .Select(recipient => recipient?.Trim().ToLowerInvariant() ?? string.Empty)
            .Where(recipient => recipient.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (addresses.Count == 0)
            throw AppErrors.AiReportInvalidRequest("En az bir alıcı adresi yazın.");
        if (addresses.Count > MaxRecipients)
            throw AppErrors.AiReportInvalidRequest($"Bir raporu en fazla {MaxRecipients} adrese gönderebilirsiniz.");
        if (addresses.Find(address => !IsValid(address)) is { } invalid)
            throw AppErrors.AiReportInvalidRequest($"Mail adresi geçersiz: {invalid}");

        return addresses;
    }

    /// <summary>Yalnız düz adres geçerlidir; "Ad &lt;adres&gt;" biçimi ve virgül kabul edilmez.</summary>
    internal static bool IsValid(string address)
        => address.Length <= MaxAddressLength
            && !address.Contains(',')
            && MailAddress.TryCreate(address, out var parsed)
            && parsed.Address.Equals(address, StringComparison.OrdinalIgnoreCase)
            && parsed.Host.Contains('.');

    internal static string Join(IEnumerable<string> addresses) => string.Join(',', addresses);

    internal static List<string> Split(string addresses) => [.. addresses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
}
