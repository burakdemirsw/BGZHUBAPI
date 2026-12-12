using Application.Repositories;
using Extension.Domain.Entities;

namespace Extension.Application.Repositories
{
    /// <summary>Eklenti bağlantı tipleri (dbo.ExtensionTypes).</summary>
    public interface IExtensionTypeRepository : IRepository<ExtensionType>
    {
    }
}
