using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services
{
    /// <summary>
    /// <see cref="IWmsCodeSequenceService"/> implementasyonu. Sıra satırı <c>UPDLOCK, HOLDLOCK</c> ile
    /// okunur: iki aktarım aynı anda numara isterse ikincisi birincinin commit'ini bekler, böylece
    /// aynı kod iki kez üretilmez. Repository yerine doğrudan bağlam kullanılır; kilit ipucu ham sorgu ister.
    /// </summary>
    public sealed class WmsCodeSequenceService : IWmsCodeSequenceService
    {
        private readonly WmsDbContext _context;

        public WmsCodeSequenceService(WmsDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<long> NextNumberAsync(Guid companyId, string sequenceCode, Guid userId, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sequenceCode);

            var sequences = _context.Set<WmsCodeSequence>();
            var sequence = await sequences
                .FromSqlInterpolated($@"SELECT * FROM dbo.WmsCodeSequences WITH (UPDLOCK, HOLDLOCK)
                                        WHERE CompanyId = {companyId} AND SequenceCode = {sequenceCode}")
                .FirstOrDefaultAsync(cancellationToken);

            var now = DateTime.UtcNow;
            if (sequence is null)
            {
                sequence = new WmsCodeSequence
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    SequenceCode = sequenceCode,
                    LastNumber = 0,
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                };
                sequences.Add(sequence);
            }

            sequence.LastNumber += 1;
            sequence.LastUpdatedUserId = userId;
            sequence.UpdatedDate = now;
            await _context.SaveChangesAsync(cancellationToken);

            return sequence.LastNumber;
        }
    }
}
