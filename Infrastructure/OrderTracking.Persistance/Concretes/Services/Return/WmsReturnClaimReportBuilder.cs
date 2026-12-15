using System;
using System.Collections.Generic;
using System.Linq;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>Raporun okuduğu talep. <paramref name="Day"/> Türkiye günüdür.</summary>
    public sealed record WmsReturnClaimReportClaim(
        Guid Id,
        string OrderNumber,
        byte StatusCode,
        DateTime ClaimDate,
        DateTime Day,
        DateTime? DecidedDate,
        string? ReturnReasonCode,
        string? AfterReturnActionCode);

    /// <summary>Raporun okuduğu talep satırı.</summary>
    public sealed record WmsReturnClaimReportLine(
        Guid ClaimId,
        string? ItemCode,
        string? ItemDim1Code,
        string? Barcode,
        string? ItemDescription,
        string? VariantDescription,
        string? ImageUrl,
        int Quantity,
        string? ReturnReasonCode);

    /// <summary>Kodların ekranda gösterilecek adları.</summary>
    public sealed record WmsReturnClaimReportNames(
        IReadOnlyDictionary<string, string> Reasons,
        IReadOnlyDictionary<string, string> Actions,
        IReadOnlyDictionary<string, string> Items);

    /// <summary>Okunan taleplerden iade raporunu hesaplar; veritabanına erişmez.</summary>
    public static class WmsReturnClaimReportBuilder
    {
        /// <summary>dbo.WmsReturnClaimStatus kodları.</summary>
        private const byte AcceptedStatusCode = 4;
        private const byte RejectedStatusCode = 5;
        private const byte CancelledStatusCode = 9;

        private const int MaxProducts = 20;
        private const int MaxSizes = 15;
        private const int MaxReasons = 15;
        private const string UnknownReason = "Neden belirtilmemiş";

        /// <summary>Bedenin sitedeki seçenek adları; kod boşsa beden "Beden: M" metninden okunur.</summary>
        private static readonly string[] SizeOptionNames = ["beden", "numara", "size"];

        public static WmsReturnClaimReportResponse Build(
            DateTime start,
            DateTime end,
            IReadOnlyCollection<WmsReturnClaimReportClaim> claims,
            IReadOnlyCollection<WmsReturnClaimReportLine> lines,
            WmsReturnClaimReportNames names)
        {
            // İptal edilen talep iade değildir: yalnız talep sayılarında görünür, dağılımlara girmez.
            var active = claims.Where(c => c.StatusCode != CancelledStatusCode).ToDictionary(c => c.Id);
            var activeLines = lines.Where(l => active.ContainsKey(l.ClaimId)).ToList();

            string ReasonOf(WmsReturnClaimReportLine line) =>
                Name(line.ReturnReasonCode ?? active[line.ClaimId].ReturnReasonCode, names.Reasons) ?? UnknownReason;

            return new WmsReturnClaimReportResponse(
                start,
                end,
                BuildTotals(claims, activeLines),
                BuildDays(start, end, active, activeLines),
                Rank(activeLines.Select(l => (ReasonOf(l), l.Quantity)), MaxReasons),
                Rank(SizeRows(activeLines), MaxSizes),
                BuildProducts(activeLines, names.Items, ReasonOf),
                Rank(active.Values
                    .Select(c => Name(c.AfterReturnActionCode, names.Actions))
                    .Where(name => name is not null)
                    .Select(name => (name!, 1)), int.MaxValue));
        }

        private static WmsReturnClaimReportTotals BuildTotals(
            IReadOnlyCollection<WmsReturnClaimReportClaim> claims,
            List<WmsReturnClaimReportLine> activeLines)
        {
            var accepted = claims.Count(c => c.StatusCode == AcceptedStatusCode);
            var rejected = claims.Count(c => c.StatusCode == RejectedStatusCode);
            var cancelled = claims.Count(c => c.StatusCode == CancelledStatusCode);

            var decisionHours = claims
                .Where(c => c.StatusCode is AcceptedStatusCode or RejectedStatusCode && c.DecidedDate >= c.ClaimDate)
                .Select(c => (c.DecidedDate!.Value - c.ClaimDate).TotalHours)
                .ToList();

            return new WmsReturnClaimReportTotals(
                claims.Count,
                claims.Count - accepted - rejected - cancelled,
                accepted,
                rejected,
                cancelled,
                activeLines.Sum(l => l.Quantity),
                claims.Where(c => c.StatusCode != CancelledStatusCode)
                    .Select(c => c.OrderNumber)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count(),
                decisionHours.Count == 0 ? null : Math.Round(decisionHours.Average(), 1));
        }

        /// <summary>Talebi olmayan günler de sıfırla döner (grafik boşluksuz çizilsin).</summary>
        private static List<WmsReturnClaimReportDay> BuildDays(
            DateTime start,
            DateTime end,
            Dictionary<Guid, WmsReturnClaimReportClaim> active,
            List<WmsReturnClaimReportLine> activeLines)
        {
            var claimCounts = active.Values.GroupBy(c => c.Day).ToDictionary(g => g.Key, g => g.Count());
            var quantities = activeLines.GroupBy(l => active[l.ClaimId].Day).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

            var days = new List<WmsReturnClaimReportDay>();
            for (var day = start; day <= end; day = day.AddDays(1))
                days.Add(new WmsReturnClaimReportDay(day, claimCounts.GetValueOrDefault(day), quantities.GetValueOrDefault(day)));

            return days;
        }

        /// <summary>Aynı ürünün bütün renk ve bedenleri tek satırda toplanır; kodu olmayan ürün adıyla, o da yoksa barkoduyla.</summary>
        private static List<WmsReturnClaimReportProduct> BuildProducts(
            List<WmsReturnClaimReportLine> lines,
            IReadOnlyDictionary<string, string> itemNames,
            Func<WmsReturnClaimReportLine, string> reasonOf) =>
            lines
                .Select(line => (Line: line, Key: line.ItemCode ?? line.ItemDescription ?? line.Barcode))
                .Where(x => x.Key is not null)
                .GroupBy(x => x.Key!, x => x.Line, StringComparer.OrdinalIgnoreCase)
                .Select(group => new WmsReturnClaimReportProduct(
                    group.First().ItemCode,
                    group.Select(l => l.ItemDescription).FirstOrDefault(name => name is not null)
                        ?? itemNames.GetValueOrDefault(group.Key)
                        ?? group.Key,
                    group.Select(l => l.ImageUrl).FirstOrDefault(url => !string.IsNullOrWhiteSpace(url)),
                    group.Sum(l => l.Quantity),
                    group.Select(l => l.ClaimId).Distinct().Count(),
                    Rank(SizeRows(group), MaxSizes),
                    Rank(group.Select(l => (reasonOf(l), l.Quantity)), 1).FirstOrDefault()?.Name))
                .OrderByDescending(p => p.ItemQuantity).ThenBy(p => p.Name, StringComparer.CurrentCulture)
                .Take(MaxProducts)
                .ToList();

        private static IEnumerable<(string Name, int Quantity)> SizeRows(IEnumerable<WmsReturnClaimReportLine> lines) =>
            lines.Select(l => (Name: SizeOf(l), l.Quantity)).Where(x => x.Name is not null).Select(x => (x.Name!, x.Quantity));

        private static string? SizeOf(WmsReturnClaimReportLine line)
        {
            if (!string.IsNullOrWhiteSpace(line.ItemDim1Code))
                return line.ItemDim1Code.Trim();

            foreach (var option in (line.VariantDescription ?? string.Empty).Split(" / "))
            {
                var separator = option.IndexOf(':');
                if (separator > 0
                    && SizeOptionNames.Any(name => option[..separator].Contains(name, StringComparison.OrdinalIgnoreCase))
                    && option[(separator + 1)..].Trim() is { Length: > 0 } size)
                    return size;
            }

            return null;
        }

        private static List<WmsReturnClaimReportRow> Rank(IEnumerable<(string Name, int Count)> rows, int max) =>
            rows
                .GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => new WmsReturnClaimReportRow(g.First().Name, g.Sum(r => r.Count)))
                .OrderByDescending(r => r.Count).ThenBy(r => r.Name, StringComparer.CurrentCulture)
                .Take(max)
                .ToList();

        private static string? Name(string? code, IReadOnlyDictionary<string, string> names) =>
            string.IsNullOrWhiteSpace(code) ? null : names.GetValueOrDefault(code) ?? code;
    }
}
