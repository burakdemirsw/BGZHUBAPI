using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimPhotoService : IWmsReturnClaimPhotoService
    {
        /// <summary>Bir ürün satırına eklenebilecek en çok fotoğraf.</summary>
        internal const int MaxPhotosPerLine = 3;

        private const int MaxPhotoMegabytes = 8;
        private const int MaxPhotoBytes = MaxPhotoMegabytes * 1024 * 1024;

        /// <summary>Kusurun görünmesine yeten, depoyu doldurmayan uzun kenar.</summary>
        private const int MaxDimension = 1600;

        private const string DataUriMarker = "base64,";

        private readonly WmsHubDbContext _context;
        private readonly IImageNormalizer _imageNormalizer;
        private readonly IFileUploadService _fileUploadService;
        private readonly ILogger<WmsReturnClaimPhotoService> _logger;

        public WmsReturnClaimPhotoService(
            WmsHubDbContext context,
            IImageNormalizer imageNormalizer,
            IFileUploadService fileUploadService,
            ILogger<WmsReturnClaimPhotoService> logger)
        {
            _context = context;
            _imageNormalizer = imageNormalizer;
            _fileUploadService = fileUploadService;
            _logger = logger;
        }

        /// <inheritdoc />
        public IReadOnlyList<byte[]> Prepare(
            WmsReturnClaimPolicyDto policy,
            string? reasonCode,
            string? productName,
            IReadOnlyList<string>? base64Photos)
        {
            if (!policy.IsPhotoReason(reasonCode))
                return [];

            var photos = base64Photos ?? [];
            if (photos.Count == 0)
                return policy.IsPhotoRequired ? throw WmsErrors.ReturnClaimPhotoRequired(productName) : [];
            if (photos.Count > MaxPhotosPerLine)
                throw InvalidPhoto();

            return photos.Select(photo => _imageNormalizer.ToJpeg(Decode(photo), MaxDimension) ?? throw InvalidPhoto()).ToList();
        }

        /// <inheritdoc />
        public async Task StoreAsync(
            Guid companyId,
            Guid claimId,
            IReadOnlyCollection<(Guid LineId, IReadOnlyList<byte[]> Photos)> lines,
            CancellationToken cancellationToken = default)
        {
            var sortOrder = 0;
            foreach (var (lineId, photos) in lines)
            {
                foreach (var photo in photos)
                {
                    using var stream = new MemoryStream(photo, writable: false);
                    var file = await _fileUploadService.UploadFileAsync(
                        stream, "iade-fotografi.jpg", "image/jpeg", companyId, FileUploadCategory.Document, claimId, cancellationToken);
                    if (!file.Success || string.IsNullOrWhiteSpace(file.Url))
                        throw new InvalidOperationException($"İade fotoğrafı saklanamadı: {file.Error}");

                    var now = DateTime.UtcNow;
                    _context.Set<WmsReturnClaimPhoto>().Add(new WmsReturnClaimPhoto
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = companyId,
                        ClaimHeaderId = claimId,
                        ClaimLineId = lineId,
                        SortOrder = ++sortOrder,
                        Url = file.Url,
                        FileId = file.FileId ?? string.Empty,
                        CreatedDate = now,
                        UpdatedDate = now
                    });

                    // Sonraki fotoğraf yüklenemese de yüklenenler talepte görünür ve silinirken bulunur.
                    await _context.SaveChangesAsync(cancellationToken);
                }
            }
        }

        /// <inheritdoc />
        public async Task<ILookup<Guid, string>> GetUrlsAsync(Guid claimId, CancellationToken cancellationToken = default)
        {
            var photos = await _context.Set<WmsReturnClaimPhoto>().AsNoTracking()
                .Where(p => p.ClaimHeaderId == claimId)
                .OrderBy(p => p.SortOrder)
                .Select(p => new { p.ClaimLineId, p.Url })
                .ToListAsync(cancellationToken);

            return photos.ToLookup(p => p.ClaimLineId, p => p.Url);
        }

        /// <inheritdoc />
        public Task<List<string>> GetFileIdsAsync(Guid claimId, CancellationToken cancellationToken = default) =>
            _context.Set<WmsReturnClaimPhoto>().AsNoTracking()
                .Where(p => p.ClaimHeaderId == claimId && p.FileId != string.Empty)
                .Select(p => p.FileId)
                .ToListAsync(cancellationToken);

        /// <inheritdoc />
        public async Task DeleteFilesAsync(IReadOnlyCollection<string> fileIds, CancellationToken cancellationToken = default)
        {
            foreach (var fileId in fileIds)
            {
                try
                {
                    await _fileUploadService.DeleteFileAsync(fileId, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Silinen iade talebinin fotoğrafı dosya deposundan silinemedi. FileId={FileId}", fileId);
                }
            }
        }

        private static byte[] Decode(string? base64)
        {
            var text = base64.AsSpan().Trim();
            var marker = text.IndexOf(DataUriMarker, StringComparison.OrdinalIgnoreCase);
            if (marker >= 0)
                text = text[(marker + DataUriMarker.Length)..];

            // base64'te her 4 karakter 3 bayttır; çok büyük dosya çözülmeden reddedilir.
            if (text.IsEmpty || (long)text.Length * 3 / 4 > MaxPhotoBytes)
                throw InvalidPhoto();

            var data = new byte[text.Length * 3 / 4 + 3];
            return Convert.TryFromBase64Chars(text, data, out var length) && length > 0
                ? data.AsSpan(0, length).ToArray()
                : throw InvalidPhoto();
        }

        private static Exception InvalidPhoto() => WmsErrors.ReturnClaimPhotoInvalid(MaxPhotosPerLine, MaxPhotoMegabytes);
    }
}
