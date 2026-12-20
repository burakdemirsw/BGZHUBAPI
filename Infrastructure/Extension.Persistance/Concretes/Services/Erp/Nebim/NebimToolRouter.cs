using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// Prosedür araçlarını (<see cref="NebimToolCatalog"/>) şirketin Nebim bağlantısıyla (Integrator ya da SQL Server) çalıştırır.
/// Dışarıya <see cref="NebimCustomQueryToolRouter"/> üzerinden açılır.
/// </summary>
public sealed class NebimToolRouter(NebimToolCatalog catalog, NebimProcedureRunner procedureRunner)
{
    public async Task<NebimToolExecutionResponse> ExecuteToolAsync(Guid companyId, string toolName, string argumentsJson, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);

        var tool = catalog.FindProcedure(toolName) ?? throw new InvalidOperationException($"Nebim tool not found: {toolName}");
        return await procedureRunner.RunAsync(companyId, tool.Name, tool.Name, () => BuildRequest(tool, argumentsJson), cancellationToken);
    }

    /// <summary>Argümanları prosedürün parametrelerine yazar; verilmeyen parametre boş metin gider (Nebim Integrator hepsini bekler).</summary>
    private static NebimRunProcRequest BuildRequest(NebimToolDefinition tool, string argumentsJson)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        var arguments = ReadArguments(document.RootElement);

        var parameters = new List<NebimProcParameter>();
        foreach (var parameter in tool.Parameters)
        {
            var value = arguments.GetValueOrDefault(NormalizeName(parameter.Name));
            if (value is null && parameter.IsRequired)
                throw new ArgumentException($"Missing required parameter: {parameter.Name}", parameter.Name);

            parameters.Add(new NebimProcParameter(parameter.Name, value ?? string.Empty));
        }

        return new NebimRunProcRequest(tool.ProcedureName, parameters);
    }

    private static Dictionary<string, string?> ReadArguments(JsonElement arguments)
    {
        var values = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (arguments.ValueKind != JsonValueKind.Object)
            return values;

        foreach (var property in arguments.EnumerateObject())
            values[NormalizeName(property.Name)] = ReadValue(property.Value);
        return values;
    }

    /// <summary>
    /// Kayıtlı raporlarda ve eski sohbetlerin Excel'inde parametre eski yazımıyla durur (<c>warehouse_code</c>, <c>itemdim1code</c>).
    /// </summary>
    private static string NormalizeName(string name) => name.Replace("_", string.Empty, StringComparison.Ordinal).ToUpperInvariant();

    private static string? ReadValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => "1",
        JsonValueKind.False => "0",
        _ => value.GetRawText()
    };
}
