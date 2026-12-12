#nullable enable

using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.DatabaseSchema;

namespace Application.Services
{
    /// <summary>
    /// Veritabanı şeması: Veritabanı Şeması sayfası tabloları uygulamalara göre gruplanmış hâlde okur.
    /// </summary>
    public interface IDatabaseSchemaService
    {
        /// <summary>
        /// API'nin bağlı olduğu veritabanının bütün tablolarını, kolonlarını ve yabancı anahtarlarını döner.
        /// </summary>
        Task<DatabaseSchemaResponse> GetAsync(CancellationToken cancellationToken = default);
    }
}
