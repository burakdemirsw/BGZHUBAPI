using System.Threading;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services.Nebim;

/// <summary>
/// Read model route edilen Nebim sorgularını uygular.
/// </summary>
public interface INebimReadModelService
{
    Task<string> ExecuteAsync(NebimQuery query, string argumentsJson, CancellationToken cancellationToken = default);
}
