using System.Data;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.Cargo;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Services.Cargo
{
    /// <summary>
    /// <see cref="ICargoReferenceNumberService"/> implementasyonu: numara <c>dbo.CargoReferenceNumbers</c>
    /// SEQUENCE nesnesinden alınır. SEQUENCE eşzamanlı isteklerde kilit beklemeden artar ve değeri
    /// geri almaz; böylece iki gönderi aynı referansı taşıyamaz.
    /// Repository yerine doğrudan bağlam kullanılır — sıra okuması ham sorgu ister.
    /// </summary>
    public sealed class CargoReferenceNumberService : ICargoReferenceNumberService
    {
        private readonly AIMessageDbContext _context;

        public CargoReferenceNumberService(AIMessageDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<string> NextAsync(CancellationToken cancellationToken = default)
        {
            // NEXT VALUE FOR alt sorguda çalışmaz; EF'in SqlQuery'si sorguyu sardığı için
            // komut ham bağlantı üzerinden çalıştırılır.
            var connection = _context.Database.GetDbConnection();
            var isOpenedHere = connection.State != ConnectionState.Open;

            if (isOpenedHere)
                await connection.OpenAsync(cancellationToken);

            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT NEXT VALUE FOR dbo.CargoReferenceNumbers;";
                command.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                var result = await command.ExecuteScalarAsync(cancellationToken);
                var number = System.Convert.ToInt64(result, CultureInfo.InvariantCulture);

                return number.ToString(CultureInfo.InvariantCulture);
            }
            finally
            {
                if (isOpenedHere)
                    await connection.CloseAsync();
            }
        }
    }
}
