using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Extension.Application.DTOs.Nebim;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Modelin ürettiği tool argümanlarındaki "CALLBACK_PARAM_{ad}" yer tutucularını
/// önceki tool çıktılarından gelen gerçek değerlerle değiştirir.
/// </summary>
internal static class AiToolArgumentResolver
{
    private const string CallbackPlaceholderPrefix = "CALLBACK_PARAM_";

    internal static string Resolve(string? argumentsJson, IReadOnlyList<NebimToolExecutionResponse> previousExecutions, ILogger logger)
    {
        var payload = string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson;

        JsonNode? rootNode;
        try
        {
            rootNode = JsonNode.Parse(payload);
        }
        catch (JsonException)
        {
            return payload;
        }

        if (rootNode is null)
            return payload;

        var isChanged = ResolveRecursive(rootNode, previousExecutions, logger);
        return isChanged ? rootNode.ToJsonString() : payload;
    }

    private static bool ResolveRecursive(JsonNode node, IReadOnlyList<NebimToolExecutionResponse> previousExecutions, ILogger logger)
    {
        var changed = false;

        switch (node)
        {
            case JsonObject jsonObject:
                foreach (var (key, value) in jsonObject.ToList())
                    changed |= ResolveChild(value, previousExecutions, logger, resolved => jsonObject[key] = resolved);
                break;

            case JsonArray jsonArray:
                for (var i = 0; i < jsonArray.Count; i++)
                {
                    var index = i;
                    changed |= ResolveChild(jsonArray[i], previousExecutions, logger, resolved => jsonArray[index] = resolved);
                }
                break;
        }

        return changed;
    }

    private static bool ResolveChild(JsonNode? child, IReadOnlyList<NebimToolExecutionResponse> previousExecutions, ILogger logger, Action<string> replace)
    {
        if (child is null)
            return false;

        if (child is JsonValue valueNode &&
            valueNode.TryGetValue<string>(out var placeholder) &&
            TryResolvePlaceholder(placeholder, previousExecutions, logger, out var resolvedValue))
        {
            replace(resolvedValue);
            return true;
        }

        return ResolveRecursive(child, previousExecutions, logger);
    }

    private static bool TryResolvePlaceholder(string? placeholder, IReadOnlyList<NebimToolExecutionResponse> previousExecutions, ILogger logger, out string resolvedValue)
    {
        resolvedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(placeholder) || !placeholder.StartsWith(CallbackPlaceholderPrefix, StringComparison.Ordinal))
            return false;

        var parameterName = placeholder[CallbackPlaceholderPrefix.Length..];
        if (string.IsNullOrWhiteSpace(parameterName))
            return false;

        // En son başarılı çıktıdan geriye doğru aranır.
        for (var index = previousExecutions.Count - 1; index >= 0; index--)
        {
            var execution = previousExecutions[index];
            if (!execution.Success || string.IsNullOrWhiteSpace(execution.ResponseJson))
                continue;

            if (TryResolveValueFromJson(execution.ResponseJson, parameterName, out resolvedValue))
                return true;
        }

        logger.LogWarning("Callback param resolve edilemedi. Placeholder={Placeholder}", placeholder);
        return false;
    }

    private static bool TryResolveValueFromJson(string responseJson, string parameterName, out string value)
    {
        value = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(responseJson);
            return TryResolveValueFromElement(document.RootElement, parameterName, out value);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryResolveValueFromElement(JsonElement element, string parameterName, out string value)
    {
        value = string.Empty;

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, parameterName, StringComparison.OrdinalIgnoreCase) &&
                        TryReadScalarAsString(property.Value, out value))
                        return true;

                    if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array &&
                        TryResolveValueFromElement(property.Value, parameterName, out value))
                        return true;
                }
                return false;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (TryResolveValueFromElement(item, parameterName, out value))
                        return true;
                }
                return false;

            default:
                return false;
        }
    }

    private static bool TryReadScalarAsString(JsonElement element, out string value)
    {
        value = element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => element.ToString(),
            _ => string.Empty
        };

        return !string.IsNullOrWhiteSpace(value);
    }
}
