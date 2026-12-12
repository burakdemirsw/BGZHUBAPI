using Application.Repositories;
using Extension.Domain.Entities;

namespace Extension.Application.Repositories
{
    /// <summary>Eklenti ↔ bağlantı tipi bağları (dbo.ExtensionDefinitionTypes).</summary>
    public interface IExtensionDefinitionTypeRepository : IRepository<ExtensionDefinitionType>
    {
    }
}
