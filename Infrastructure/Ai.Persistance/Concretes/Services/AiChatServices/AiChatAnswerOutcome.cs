#nullable enable

using System;
using System.Collections.Generic;
using Ai.Application.DTOs.Ai;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Birden fazla LLM çağrısının token / maliyet toplamı.</summary>
internal sealed class AiChatUsageTotals
{
    public int InputTokens { get; private set; }
    public int OutputTokens { get; private set; }
    public int TotalTokens { get; private set; }
    public decimal? CostUsd { get; private set; }

    public void Add(OpenAiCallResult result) => Add(result.InputTokens, result.OutputTokens, result.CostUsd, result.TotalTokens);

    /// <param name="totalTokens">Boşsa giriş ve çıkışın toplamı.</param>
    public void Add(int? inputTokens, int? outputTokens, decimal? costUsd, int? totalTokens = null)
    {
        var input = inputTokens ?? 0;
        var output = outputTokens ?? 0;

        InputTokens += input;
        OutputTokens += output;
        TotalTokens += totalTokens ?? (input + output);

        if (costUsd.HasValue || CostUsd.HasValue)
            CostUsd = (CostUsd ?? 0m) + (costUsd ?? 0m);
    }
}

/// <summary>
/// Sorunun biriken durumu: cevap, kullanım, araç çıktıları ve henüz yazılmamış AiMessage kayıtları. Cevap yarıda durdurulsa da
/// o ana kadar toplananlar burada kalır.
/// </summary>
internal sealed class AiChatAnswerOutcome
{
    public string? FinalResponse { get; private set; }
    public List<AiAnswerSource>? Sources { get; private set; }
    public string? ResponseId { get; private set; }
    public string? FirstModel { get; private set; }
    public AiChatUsageTotals Usage { get; } = new();
    public List<NebimToolExecutionResponse> ToolExecutions { get; } = [];
    public List<CreateAiMessageRequest> PendingAiMessages { get; } = [];

    /// <summary>Bu soruda hazırlanan dosyalar; saklandı, cevaba henüz bağlanmadı.</summary>
    public List<AiChatConversationFile> PreparedFiles { get; } = [];
    public AiChatResponse? Failure { get; private set; }

    /// <summary>Model çağrılmadan sunucunun yazdığı cevap (ör. "/kısayol"); kullanım ve maliyet yoktur.</summary>
    public void AcceptLocalAnswer(string response) => FinalResponse = response;

    public void Accept(OpenAiCallResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        FirstModel ??= result.Model;
        FinalResponse = result.Response;
        Sources = result.Sources;
        ResponseId = result.ResponseId ?? ResponseId;
        Usage.Add(result);
    }

    public void Fail(OpenAiCallResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        FirstModel ??= result.Model;
        Failure = AiChatResponse.Failure(result.Error, result.Model, result.InputTokens, result.OutputTokens, result.TotalTokens, result.CostUsd);
    }
}
