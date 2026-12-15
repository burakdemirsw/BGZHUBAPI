using System.Text.Json;
using System.Text.Json.Nodes;
using Ai.Application.Services;
using Application.Services;
using Domain.Exceptions;

namespace Api.Services.AiActions;

/// <inheritdoc />
/// <remarks>
/// Kullanıcının göremediği iş listelenmez; çalıştırırken de aynı denetim yapılır, ardından ucun kendi filtreleri çalışır.
/// Ucun hatası (AppException) sohbete mesajıyla döner, beklenmeyen hata loglanır ve ayrıntısı modele verilmez.
/// </remarks>
internal sealed class AiAppActionGateway(
    AiAppActionCatalog catalog,
    AiActionInvoker invoker,
    IRoleMenuService roleMenus,
    ISubscriptionOverviewService subscriptions,
    ILogger<AiAppActionGateway> logger) : IAiAppActionGateway
{
    private const string UnknownActionMessage = "Böyle bir iş yok.";
    private const string NotReadMessage = "Bu iş kayıt değiştirir; okuma olarak çalıştırılmaz.";
    private const string NotChangeMessage = "Bu iş yalnız okur; değişiklik olarak çalıştırılmaz.";
    private const string UnreadableArgumentsMessage = "İstek okunamadı; alanları işin şemasındaki adlarla, JSON nesnesi olarak gönder.";
    private const string UnauthorizedMessage = "Kullanıcının bu işe yetkisi yok.";
    private const string FailedMessage = "İş şu an yapılamadı.";

    /// <inheritdoc />
    public async Task<IReadOnlyList<AiAppActionInfo>> GetActionsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var access = new AccessCheck(userId, roleMenus, subscriptions, cancellationToken);
        var actions = new List<AiAppActionInfo>();
        foreach (var definition in catalog.All)
        {
            if (await access.FindDenialAsync(definition) is null)
                actions.Add(definition.Info);
        }

        return actions;
    }

    /// <inheritdoc />
    public async Task<string?> ValidateAsync(
        Guid userId, string actionName, AiAppActionKind kind, string? argumentsJson, CancellationToken cancellationToken = default)
    {
        var (_, error) = await ResolveAsync(userId, actionName, kind, argumentsJson, Guid.Empty, cancellationToken);
        return error;
    }

    /// <inheritdoc />
    public async Task<AiAppActionResult> ExecuteAsync(
        Guid userId,
        Guid companyId,
        string actionName,
        AiAppActionKind kind,
        string? argumentsJson,
        CancellationToken cancellationToken = default)
    {
        var (request, error) = await ResolveAsync(userId, actionName, kind, argumentsJson, companyId, cancellationToken);
        if (request is null)
            return Failure(error ?? UnknownActionMessage);

        var result = await InvokeAsync(request, userId, cancellationToken);
        logger.LogInformation(
            "AI Sohbet'ten uygulama işi çalıştı. Action={Action}, Kind={Kind}, UserId={UserId}, CompanyId={CompanyId}, Success={Success}",
            request.Definition.Info.Name, kind, userId, companyId, result.Success);
        return result;
    }

    private sealed record ActionRequest(AiAppActionDefinition Definition, string? BodyJson);

    /// <summary>İşi bulur, türünü, yetkiyi ve isteği denetler; uca gidecek gövdeyi kurar.</summary>
    private async Task<(ActionRequest? Request, string? Error)> ResolveAsync(
        Guid userId, string actionName, AiAppActionKind kind, string? argumentsJson, Guid companyId, CancellationToken cancellationToken)
    {
        if (catalog.Find(actionName) is not { } definition)
            return (null, UnknownActionMessage);
        if (definition.Info.Kind != kind)
            return (null, kind == AiAppActionKind.Read ? NotReadMessage : NotChangeMessage);

        var access = new AccessCheck(userId, roleMenus, subscriptions, cancellationToken);
        if (await access.FindDenialAsync(definition) is { } denial)
            return (null, denial);

        if (definition.BodyType is null)
            return (new ActionRequest(definition, null), null);

        if (BuildBody(definition, argumentsJson, companyId) is not { } body)
            return (null, UnreadableArgumentsMessage);

        // Biçimi bozuk istek uca gitmeden döner; alanların anlamını ucun kendisi doğrular
        try
        {
            JsonSerializer.Deserialize(body, definition.BodyType, catalog.SerializerOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return (null, $"{UnreadableArgumentsMessage} ({ex.Message})");
        }

        return (new ActionRequest(definition, body), null);
    }

    /// <summary>Modelin istediği alanlar; şirket alanı varsa sohbetin şirketi yazılır (model başka şirket veremez).</summary>
    private static string? BuildBody(AiAppActionDefinition definition, string? argumentsJson, Guid companyId)
    {
        JsonObject body;
        try
        {
            var node = string.IsNullOrWhiteSpace(argumentsJson) ? new JsonObject() : JsonNode.Parse(argumentsJson);
            if (node is not JsonObject parsed)
                return null;
            body = parsed;
        }
        catch (JsonException)
        {
            return null;
        }

        if (definition.CompanyIdProperty is { } companyIdProperty)
        {
            foreach (var key in body.Select(pair => pair.Key).Where(key => key.Equals(companyIdProperty, StringComparison.OrdinalIgnoreCase)).ToList())
                body.Remove(key);
            body[companyIdProperty] = companyId.ToString();
        }

        return body.ToJsonString();
    }

    private async Task<AiAppActionResult> InvokeAsync(ActionRequest request, Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            var response = await invoker.InvokeAsync(request.Definition.Descriptor, userId, request.BodyJson, cancellationToken);
            return ReadResponse(response);
        }
        catch (AppException ex)
        {
            return Failure(ex.Message);
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            // Ekranda da mesajıyla dönen iş hataları (ExceptionHandlingMiddleware ile aynı)
            return Failure(ex.Message);
        }
        catch (UnauthorizedAccessException)
        {
            return Failure(UnauthorizedMessage);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "AI Sohbet'ten uygulama işi çalıştırılamadı. Action={Action}, UserId={UserId}", request.Definition.Info.Name, userId);
            return Failure(FailedMessage);
        }
    }

    /// <summary>Ucun yanıtı: başarılıysa <c>data</c>, değilse mesajı ya da doğrulama hataları.</summary>
    private static AiAppActionResult ReadResponse(AiActionResponse response)
    {
        var node = TryParse(response.Body);
        if (response.StatusCode is >= 200 and < 300)
            return new AiAppActionResult(true, (node?["data"] ?? node)?.ToJsonString() ?? "null", null);

        return Failure(FindErrorMessage(node) ?? $"{FailedMessage} (durum {response.StatusCode})");
    }

    private static string? FindErrorMessage(JsonNode? node)
    {
        if (node?["errors"] is JsonObject errors)
        {
            var messages = errors
                .SelectMany(pair => pair.Value is JsonArray items ? items.Select(item => $"{pair.Key}: {item}") : [$"{pair.Key}: {pair.Value}"])
                .ToList();
            if (messages.Count > 0)
                return string.Join(" ", messages);
        }

        return node?["message"]?.ToString() ?? node?["title"]?.ToString();
    }

    private static JsonNode? TryParse(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            return JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static AiAppActionResult Failure(string message) => new(false, null, message);

    /// <summary>Lisans ve menü denetimi; aynı listede bir kez sorulur.</summary>
    private sealed class AccessCheck(
        Guid userId, IRoleMenuService roleMenus, ISubscriptionOverviewService subscriptions, CancellationToken cancellationToken)
    {
        private readonly Dictionary<string, bool> _apps = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, bool> _menus = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>İşin yapılamama nedeni; yapılabiliyorsa null.</summary>
        public async Task<string?> FindDenialAsync(AiAppActionDefinition definition)
        {
            if (definition.AppCode is { } appCode && !await CanUseAppAsync(appCode))
                return $"Şirketin lisansı {definition.Info.AppName} uygulamasını kapsamıyor.";

            if (definition.MenuUrl is { } menuUrl && !await HasMenuAsync(menuUrl))
                return "Kullanıcının rolünde bu işin ekranı açık değil; yöneticisinden yetki istemesi gerekir.";

            return null;
        }

        private async Task<bool> CanUseAppAsync(string appCode)
        {
            if (!_apps.TryGetValue(appCode, out var allowed))
                _apps[appCode] = allowed = await subscriptions.CanUseAppAsync(userId, appCode, cancellationToken);
            return allowed;
        }

        private async Task<bool> HasMenuAsync(string menuUrl)
        {
            if (!_menus.TryGetValue(menuUrl, out var allowed))
                _menus[menuUrl] = allowed = await roleMenus.IsUserAuthorizedMenuAsync(userId, menuUrl);
            return allowed;
        }
    }
}
