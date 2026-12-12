#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Application.DTOs.ReleaseNote;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Sürüm notları (dbo.ReleaseNotes). Tablo API açılırken yoksa kurulur (DeploySchema).
    /// </summary>
    public class ReleaseNoteService : IReleaseNoteService
    {
        // Build aracının notu boş kalan sürüme yazdığı satır (client: tools/build-number/release-notes.js)
        private const string EmptyNoteLine = "- Bu sürüm için değişiklik notu yazılmadı.";
        private const int MaxVersionLength = 30;
        private static readonly Regex VersionPattern = new(@"^\d+(\.\d+){1,3}$", RegexOptions.Compiled);

        // Not dosyasının ilk satırı: "Sürüm 1.0.0.12 - 30.11.2026 01:35"
        private static readonly Regex HeaderPattern = new(@"^Sürüm\s+\S+\s*-\s*(?<date>.+)$", RegexOptions.Compiled);

        private readonly IReleaseNoteRepository _releaseNoteRepository;
        private readonly AIMessageDbContext _context;
        private readonly ILogService _logService;

        public ReleaseNoteService(
            IReleaseNoteRepository releaseNoteRepository,
            AIMessageDbContext context,
            ILogService logService)
        {
            _releaseNoteRepository = releaseNoteRepository;
            _context = context;
            _logService = logService;
        }

        /// <inheritdoc />
        public async Task<List<ReleaseNoteResponse>> GetListAsync(ReleaseNoteListRequest request)
        {
            await DeploySchema.EnsureAsync(_context, _logService);

            string? target = NormalizeTarget(request.Target);
            List<ReleaseNote> notes = await _releaseNoteRepository
                .GetWhere(note => !note.IsDeleted && (target == null || note.Target == target), tracking: false)
                .ToListAsync();

            // Sürüm numarası metin olarak sıralanmaz (1.0.0.10 < 1.0.0.9 olurdu); sayı sayı karşılaştırılır
            return notes
                .OrderByDescending(note => ParseVersion(note.Version))
                .ThenBy(note => note.Target)
                .Select(MapToResponse)
                .ToList();
        }

        /// <inheritdoc />
        public async Task<ReleaseNoteResponse> SaveAsync(SaveReleaseNoteRequest request)
        {
            await DeploySchema.EnsureAsync(_context, _logService);

            string target = NormalizeTarget(request.Target) ?? throw AppErrors.ReleaseNoteInvalidTarget;
            string version = (request.Version ?? string.Empty).Trim();
            if (version.Length > MaxVersionLength || !VersionPattern.IsMatch(version))
                throw AppErrors.ReleaseNoteInvalidVersion;
            string content = NormalizeContent(request.Content);
            if (content.Length == 0)
                throw AppErrors.ReleaseNoteContentRequired;

            // Aynı uygulama + sürümde silinmiş not varsa: yeni not onun kaydını kullanır (benzersiz indeks), düzeltilen
            // not o sürüme taşınıyorsa silinmiş kayıt tamamen kaldırılır
            ReleaseNote? twin = await _releaseNoteRepository
                .GetWhere(note => note.Target == target && note.Version == version && note.Id != request.Id)
                .FirstOrDefaultAsync();
            if (twin is { IsDeleted: false })
                throw AppErrors.ReleaseNoteAlreadyExists;

            DateTime now = DateTime.Now;
            ReleaseNote? releaseNote;
            if (request.Id is Guid id)
            {
                releaseNote = await _releaseNoteRepository.GetByIdAsync(id);
                if (releaseNote is null || releaseNote.IsDeleted)
                    throw AppErrors.ReleaseNoteNotFound;
                if (twin is not null)
                {
                    _releaseNoteRepository.Remove(twin);
                    await _releaseNoteRepository.SaveChangesAsync();
                }
            }
            else if (twin is not null)
            {
                releaseNote = twin;
                releaseNote.IsDeleted = false;
            }
            else
            {
                releaseNote = new ReleaseNote { Id = Guid.NewGuid(), CreatedDate = now };
                await _releaseNoteRepository.AddAsync(releaseNote);
            }

            releaseNote.Target = target;
            releaseNote.Version = version;
            releaseNote.ReleaseDate = request.ReleaseDate;
            releaseNote.Content = content;
            releaseNote.IsEditedInPanel = true;
            releaseNote.UpdatedDate = now;
            await _releaseNoteRepository.SaveChangesAsync();

            return MapToResponse(releaseNote);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id)
        {
            ReleaseNote? releaseNote = await _releaseNoteRepository.GetByIdAsync(id);
            if (releaseNote is null || releaseNote.IsDeleted)
                throw AppErrors.ReleaseNoteNotFound;

            // Kayıt silinmez, işaretlenir: dosyası duran not bir sonraki yayında yeniden eklenmesin
            releaseNote.IsDeleted = true;
            releaseNote.UpdatedDate = DateTime.Now;
            await _releaseNoteRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task<ReleaseNoteSyncResult> SyncFromDeployAsync(string target, IReadOnlyList<DeployReleaseNote> notes)
        {
            await DeploySchema.EnsureAsync(_context, _logService);

            string normalizedTarget = NormalizeTarget(target) ?? throw AppErrors.ReleaseNoteInvalidTarget;
            Dictionary<string, ReleaseNote> existing = (await _releaseNoteRepository
                    .GetWhere(note => note.Target == normalizedTarget)
                    .ToListAsync())
                .ToDictionary(note => note.Version, StringComparer.OrdinalIgnoreCase);

            int inserted = 0, updated = 0, kept = 0;
            DateTime now = DateTime.Now;
            foreach (DeployReleaseNote file in notes)
            {
                string version = (file.Version ?? string.Empty).Trim();
                if (version.Length > MaxVersionLength || !VersionPattern.IsMatch(version))
                    continue;

                (DateTime? releaseDate, string content) = ParseFile(file.Text ?? string.Empty);
                if (content.Length == 0 || content == EmptyNoteLine)
                    continue;

                if (!existing.TryGetValue(version, out ReleaseNote? releaseNote))
                {
                    releaseNote = new ReleaseNote
                    {
                        Id = Guid.NewGuid(),
                        Target = normalizedTarget,
                        Version = version,
                        ReleaseDate = releaseDate,
                        Content = content,
                        IsEditedInPanel = false,
                        CreatedDate = now,
                        UpdatedDate = now
                    };
                    await _releaseNoteRepository.AddAsync(releaseNote);
                    existing[version] = releaseNote;
                    inserted++;
                }
                else if (releaseNote.IsDeleted)
                {
                    // Panelden silinen not dosyadan yeniden eklenmez
                }
                else if (releaseNote.IsEditedInPanel)
                {
                    kept++;
                }
                else if (releaseNote.Content != content || releaseNote.ReleaseDate != releaseDate)
                {
                    releaseNote.Content = content;
                    releaseNote.ReleaseDate = releaseDate;
                    releaseNote.UpdatedDate = now;
                    updated++;
                }
            }

            if (inserted + updated > 0)
            {
                try
                {
                    await _releaseNoteRepository.SaveChangesAsync();
                }
                catch
                {
                    // Yazılamayan kayıtlar izlemede kalırsa aynı istekteki sonraki kayıt (yayın maili logu) onları
                    // tekrar yazmaya çalışır
                    _context.ChangeTracker.Clear();
                    throw;
                }
            }

            return new ReleaseNoteSyncResult(inserted, updated, kept);
        }

        // İlk satır başlıktır (sürüm ve tarih), kalanı not metni
        private static (DateTime? ReleaseDate, string Content) ParseFile(string text)
        {
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            Match header = HeaderPattern.Match(lines[0].Trim().TrimStart('﻿'));
            if (!header.Success)
                return (null, NormalizeContent(text));

            DateTime? releaseDate = DateTime.TryParseExact(
                header.Groups["date"].Value.Trim(),
                new[] { "dd.MM.yyyy HH:mm", "dd.MM.yyyy" },
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime parsed)
                ? parsed
                : null;
            return (releaseDate, NormalizeContent(string.Join("\n", lines.Skip(1))));
        }

        // Satır sonları \n olur, sondaki boşluklar ve baştaki / sondaki boş satırlar atılır; '#' açıklama satırları
        // nota girmez
        private static string NormalizeContent(string? content) =>
            string.Join(
                    "\n",
                    (content ?? string.Empty)
                        .Replace("\r\n", "\n")
                        .Split('\n')
                        .Where(line => !line.StartsWith('#'))
                        .Select(line => line.TrimEnd()))
                .Trim('\n', ' ');

        private static string? NormalizeTarget(string? target) =>
            ReleaseNoteTargets.All.FirstOrDefault(t => string.Equals(t, target?.Trim(), StringComparison.OrdinalIgnoreCase));

        private static Version ParseVersion(string version) =>
            System.Version.TryParse(version, out Version? parsed) ? parsed : new Version(0, 0);

        private static ReleaseNoteResponse MapToResponse(ReleaseNote note) =>
            new(note.Id, note.Target, note.Version, note.ReleaseDate, note.Content, note.IsEditedInPanel, note.UpdatedDate);
    }
}
