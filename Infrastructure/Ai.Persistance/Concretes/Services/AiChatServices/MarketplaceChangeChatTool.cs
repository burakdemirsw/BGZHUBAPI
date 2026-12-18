using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Marketplace;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Eklentinin onay isteyen aracını iki adımda çalıştırır: ilk çağrı yalnız özet döner, kullanıcı sonraki mesajında onaylayınca
/// iş yapılır. Onayı sunucu denetler (<see cref="AiChatActionApproval"/>).
/// </summary>
public interface IMarketplaceChangeChatTool
{
    bool RequiresApproval(string toolName);

    /// <summary>Yapılamayan iş fırlatılmaz, nedeni modele sonuç olarak döner.</summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(
        MarketplaceChangeChatContext context, string toolName, string argumentsJson, CancellationToken cancellationToken = default);
}

/// <param name="CompanyId">Konuşmanın şirketi.</param>
/// <param name="PreviousExecutions">Bu turda daha önce çalışan araçlar.</param>
public sealed record MarketplaceChangeChatContext(Guid CompanyId, Guid ConversationId, IReadOnlyList<NebimToolExecutionResponse> PreviousExecutions);

/// <inheritdoc />
internal sealed class MarketplaceChangeChatTool(IMarketplaceToolRouter toolRouter, AiChatActionApproval approval) : IMarketplaceChangeChatTool
{
    private const string RouteType = "marketplace_change";
    private const string ReferenceProperty = "reference";
    private const string ArgumentsProperty = "arguments";
    private const string ResultProperty = "result";

    private const string ConfirmHint =
        "Henüz hiçbir şey değişmedi. Kullanıcıya ne yapılacağını yaz: hangi kayıt (adı / numarasıyla, teknik ID yazma), eski ve yeni değer, tutar, "
        + "müşteriye bildirim gidip gitmeyeceği, geri alınıp alınamayacağı. Onaylıyor mu diye sor ve cevabını bekle; onaylarsa yalnız "
        + "changeId = reference ile yeniden çağır. Bir değer değişirse yeni değerlerle changeId vermeden yeniden başla.";

    private const string UnreadableMessage = "İstek okunamadı; alanları araç tanımındaki biçimde gönder.";
    private const string WaitingMessage = "Kullanıcı bu özeti henüz görmedi. Aracı yeniden çağırma; özeti göster ve cevabını bekle.";
    private const string AlreadyDoneMessage = "Bu değişiklik bu cevapta zaten gönderildi; yeniden çağırma.";
    private const string MissingMessage = "Onaylanmış böyle bir değişiklik yok ya da onayı kullanıldı. Değişikliği changeId vermeden yeniden gönder, özeti göster ve onay iste.";

    private const string FailedHint =
        "Onay kullanıldı. Değişiklik yapılmış da olabilir yapılmamış da: yeniden denemeden önce kaydı oku, sonucu kullanıcıya söyle. "
        + "Yapılmadıysa düzeltip yeniden özet göster ve onay iste.";

    private static readonly JsonSerializerOptions ModelJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <inheritdoc />
    public bool RequiresApproval(string toolName) => toolRouter.RequiresApproval(toolName);

    /// <inheritdoc />
    public async Task<NebimToolExecutionResponse> ExecuteAsync(
        MarketplaceChangeChatContext context, string toolName, string argumentsJson, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (ParseObject(argumentsJson) is not { } arguments)
            return Failure(toolName, UnreadableMessage);

        var changeId = arguments[MarketplaceChangeApproval.ChangeIdArgument]?.ToString().Trim();
        arguments.Remove(MarketplaceChangeApproval.ChangeIdArgument);

        return string.IsNullOrEmpty(changeId)
            ? await PreviewAsync(context, toolName, arguments, cancellationToken)
            : await ApplyAsync(context, toolName, changeId, cancellationToken);
    }

    private async Task<NebimToolExecutionResponse> PreviewAsync(
        MarketplaceChangeChatContext context, string toolName, JsonObject arguments, CancellationToken cancellationToken)
    {
        var json = arguments.ToJsonString();

        // Baştan bozuk ya da yapılamayacak istek için kullanıcıdan onay istenmez.
        if (await toolRouter.FindChangeErrorAsync(context.CompanyId, toolName, json, cancellationToken) is { } error)
            return Failure(toolName, error);

        return Success(toolName, new Dictionary<string, object?>
        {
            ["success"] = true,
            ["status"] = AiChatActionApproval.WaitingStatus,
            [ReferenceProperty] = AiChatActionApproval.CreateReference(toolName, json),
            [ArgumentsProperty] = arguments,
            ["hint"] = ConfirmHint
        });
    }

    private async Task<NebimToolExecutionResponse> ApplyAsync(
        MarketplaceChangeChatContext context, string toolName, string changeId, CancellationToken cancellationToken)
    {
        if (!AiChatActionApproval.IsReference(changeId))
            return Failure(toolName, MissingMessage);

        var found = await approval.FindAsync(context.ConversationId, context.PreviousExecutions, toolName, changeId, cancellationToken);
        if (found.State != AiChatApprovalState.Given)
            return Failure(toolName, found.State switch
            {
                AiChatApprovalState.Done => AlreadyDoneMessage,
                AiChatApprovalState.WaitingUser => WaitingMessage,
                _ => MissingMessage
            });

        // Onaylanan istek özetin kaydından okunur: modelin onaydan sonra yazdığı başka bir değer uygulanmaz.
        if (ParseObject(found.PreviewJson) is not { } preview
            || preview[ReferenceProperty]?.ToString() != changeId
            || preview[ArgumentsProperty] is not JsonObject approved)
            return Failure(toolName, MissingMessage);

        var result = await toolRouter.ExecuteToolAsync(context.CompanyId, toolName, approved.ToJsonString(), cancellationToken);

        // Hata da "done" yazar: sonucu bilinmeyen değişiklik (iade, sipariş) aynı onayla ikinci kez gönderilmez. Kendi model sonucunu
        // yazmayan tool'un sonucu olduğu gibi gider (stokta yazılamayan satır, önceki / yeni fiyat).
        return Success(toolName, new Dictionary<string, object?>
        {
            ["success"] = result.Success,
            ["status"] = AiChatActionApproval.DoneStatus,
            [ReferenceProperty] = changeId,
            [ResultProperty] = ParseObject(result.ModelResultJson)?[ResultProperty] ?? ParseNode(result.DataJson),
            ["error"] = result.ErrorMessage,
            ["hint"] = result.Success ? null : FailedHint
        });
    }

    private static JsonObject? ParseObject(string? json) => ParseNode(json) as JsonObject;

    private static JsonNode? ParseNode(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // ResponseJson boş bırakılır: aynı turda okunan kayıtların tablosu ekranda kalır.
    private static NebimToolExecutionResponse Success(string toolName, Dictionary<string, object?> result)
        => new(true, toolName, toolName, RouteType, string.Empty, null, null, null)
        {
            IsShownOnScreen = false,
            ModelResultJson = JsonSerializer.Serialize(result, ModelJsonOptions)
        };

    private static NebimToolExecutionResponse Failure(string toolName, string message)
        => new(false, toolName, toolName, RouteType, string.Empty, null, null, message);
}
