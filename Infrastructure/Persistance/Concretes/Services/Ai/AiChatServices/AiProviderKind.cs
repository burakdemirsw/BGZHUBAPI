using System;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// Sağlayıcı adını (AiProviders.FirmDescription veya AiChatLlm:Provider) LLM istemci türüne çevirir.
/// Ad normalize edilip içerik eşleşmesiyle bakıldığından "Open AI", "NVIDIA NIM", "Ollama (local)" gibi adlar da tanınır.
/// </summary>
public static class AiProviderKind
{
    public const string OpenAi = "openai";
    public const string Ollama = "ollama";
    public const string Nvidia = "nvidia";

    /// <summary>
    /// İstemci türünü döner; tanınmayan sağlayıcılar (ör. Anthropic) için null.
    /// </summary>
    public static string? Resolve(string? providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
            return null;

        var normalized = providerName
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        if (normalized.Contains(Nvidia, StringComparison.Ordinal))
            return Nvidia;

        if (normalized.Contains(Ollama, StringComparison.Ordinal))
            return Ollama;

        if (normalized.Contains(OpenAi, StringComparison.Ordinal))
            return OpenAi;

        return null;
    }
}
