using System.ComponentModel;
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

    private sealed record ActionRequest(AiAppActionDefinition Definition, AiActionCall Call);

    /// <summary>İşi bulur, türünü, yetkiyi ve isteği denetler; uca gidecek gövdeyi ve adresi kurar.</summary>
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

        if (ParseArguments(argumentsJson) is not { } arguments)
            return (null, UnreadableArgumentsMessage);

        var routeValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var query = new List<KeyValuePair<string, string>>();
        foreach (var parameter in definition.AddressParameters)
        {
            if (parameter.IsCompanyId)
            {
                AddAddressValue(parameter, companyId.ToString(), routeValues, query);
                continue;
            }

            var value = FindArgument(arguments, parameter.Argument);
            if (value is null)
            {
                if (parameter.InRoute && definition.Route.GetParameter(parameter.Key) is { IsOptional: false, Default: null })
                    return (null, $"{parameter.Argument} alanı gerekli.");
                continue;
            }

            if (ReadAddressValues(value, parameter) is not { } texts)
                return (null, $"{parameter.Argument} alanının değeri geçersiz.");
            foreach (var text in texts)
                AddAddressValue(parameter, text, routeValues, query);
        }

        string? body = null;
        if (definition.BodyType is not null)
        {
            if (BuildBody(definition, arguments, companyId) is not { } built)
                return (null, UnreadableArgumentsMessage);
            body = built;

            // Biçimi bozuk istek uca gitmeden döner; alanların anlamını ucun kendisi doğrular
            try
            {
                JsonSerializer.Deserialize(body, definition.BodyType, catalog.SerializerOptions);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                return (null, $"{UnreadableArgumentsMessage} ({ex.Message})");
            }
        }

        return (new ActionRequest(definition, new AiActionCall(body, routeValues, query)), null);
    }

    private static JsonObject? ParseArguments(string? argumentsJson)
    {
        if (string.IsNullOrWhiteSpace(argumentsJson))
            return new JsonObject();

        try
        {
            return JsonNode.Parse(argumentsJson) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonNode? FindArgument(JsonObject arguments, string name)
        => arguments.FirstOrDefault(pair => pair.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    private static void AddAddressValue(
        AiActionAddressParameter parameter, string value, Dictionary<string, string> routeValues, List<KeyValuePair<string, string>> query)
    {
        if (parameter.InRoute)
            routeValues[parameter.Key] = value;
        else
            query.Add(new KeyValuePair<string, string>(parameter.Key, value));
    }

    /// <summary>Adres alanının metin değerleri; alanın tipine çevrilemeyen değer varsa null.</summary>
    private static List<string>? ReadAddressValues(JsonNode value, AiActionAddressParameter parameter)
    {
        var items = parameter.IsList && value is JsonArray array ? array.ToList() : [value];
        var converter = TypeDescriptor.GetConverter(Nullable.GetUnderlyingType(parameter.Type) ?? parameter.Type);
        var texts = new List<string>();
        foreach (var item in items)
        {
            if (item is not JsonValue scalar)
                return null;

            var text = scalar.TryGetValue<string>(out var stringValue) ? stringValue : scalar.ToJsonString();
            try
            {
                converter.ConvertFromInvariantString(text);
            }
            catch (Exception ex) when (ex is FormatException or NotSupportedException or ArgumentException or OverflowException)
            {
                return null;
            }

            texts.Add(text);
        }

        return texts;
    }

    /// <summary>
    /// Uca gidecek gövde: modelin gönderdiği alanlar (yalnız adreste olanlar çıkarılır); gövde nesne değilse onu taşıyan alan.
    /// Şirket alanı varsa sohbetin şirketi yazılır (model başka şirket veremez).
    /// </summary>
    private static string? BuildBody(AiAppActionDefinition definition, JsonObject arguments, Guid companyId)
    {
        if (definition.BodyProperty is { } bodyProperty)
            return FindArgument(arguments, bodyProperty)?.ToJsonString();

        var body = (JsonObject)arguments.DeepClone();
        foreach (var parameter in definition.AddressParameters.Where(parameter => !definition.BodyProperties.Contains(parameter.Argument)))
        {
            foreach (var key in body.Select(pair => pair.Key).Where(key => key.Equals(parameter.Argument, StringComparison.OrdinalIgnoreCase)).ToList())
                body.Remove(key);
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
            var response = await invoker.InvokeAsync(
                request.Definition.Descriptor, request.Definition.Route, userId, request.Call, cancellationToken);
            return ReadResponse(response, request.Definition.HiddenFields);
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

    /// <summary>Ucun yanıtı: başarılıysa <c>data</c> (gizli alanları çıkarılmış), değilse mesajı ya da doğrulama hataları.</summary>
    private static AiAppActionResult ReadResponse(AiActionResponse response, IReadOnlySet<string> hiddenFields)
    {
        var node = TryParse(response.Body);
        if (response.StatusCode is >= 200 and < 300)
        {
            var data = node?["data"] ?? node;
            if (hiddenFields.Count > 0)
                RemoveFields(data, hiddenFields);
            return new AiAppActionResult(true, data?.ToJsonString() ?? "null", null);
        }

        return Failure(FindErrorMessage(node) ?? $"{FailedMessage} (durum {response.StatusCode})");
    }

    /// <summary>Gizli alanları her derinlikte çıkarır.</summary>
    private static void RemoveFields(JsonNode? node, IReadOnlySet<string> fields)
    {
        switch (node)
        {
            case JsonObject item:
                foreach (var key in item.Select(pair => pair.Key).Where(fields.Contains).ToList())
                    item.Remove(key);
                foreach (var (_, value) in item)
                    RemoveFields(value, fields);
                break;
            case JsonArray items:
                foreach (var value in items)
                    RemoveFields(value, fields);
                break;
        }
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
