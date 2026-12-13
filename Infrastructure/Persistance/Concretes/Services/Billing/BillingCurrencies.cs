#nullable enable

using System.Collections.Generic;
using Domain.Exceptions;

namespace Persistance.Concretes.Services.Billing
{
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
