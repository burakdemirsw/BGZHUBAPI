using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Ai.Application.Services;
using Api.Common;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Options;

namespace Api.Services.AiActions;

/// <summary>Ucun adresten okunan alanı: rotadaki parametre (<c>{id}</c>) ya da sorgu (<c>?page=1</c>).</summary>
/// <param name="Argument">Modelin gönderdiği alanın adı.</param>
/// <param name="Key">Rotadaki ya da sorgudaki adı.</param>
/// <param name="InRoute">Rotada mı, sorguda mı.</param>
/// <param name="Type">Alanın tipi; liste ise öğesinin tipi.</param>
/// <param name="IsList">Sorguda tekrarlanan alan mı.</param>
/// <param name="IsCompanyId">Şirket alanı: sohbetin şirketi yazılır, modele gösterilmez.</param>
internal sealed record AiActionAddressParameter(string Argument, string Key, bool InRoute, Type Type, bool IsList, bool IsCompanyId);

/// <summary>AI Sohbet'e açılan bir uç.</summary>
/// <param name="Info">Modele gösterilen bilgi.</param>
/// <param name="AppCode">Sınıfın <see cref="AppAccessRequiredAttribute"/>'ındaki uygulama kodu; yoksa null.</param>
/// <param name="MenuUrl">İşi kullanabilmek için rolde açık olması gereken menü; yoksa null.</param>
/// <param name="BodyType">Gövdeden okunan isteğin tipi; istek almayan uçta null.</param>
/// <param name="BodyProperty">Gövde nesne değilse (liste, metin) modelin onu gönderdiği alanın adı; nesneyse null.</param>
/// <param name="BodyProperties">Gövde nesnesinin alan adları (JSON); adres alanı gövdede de varsa ikisine yazılır.</param>
/// <param name="CompanyIdProperty">İstekteki şirket alanının JSON adı; sohbetin şirketi yazılır, modele gösterilmez.</param>
/// <param name="AddressParameters">Rotadan ve sorgudan okunan alanlar.</param>
/// <param name="Route">Ucun rotası; adres bundan kurulur.</param>
/// <param name="HiddenFields">Yanıtta modele gösterilmeyen alanlar (JSON adı).</param>
/// <param name="Descriptor">Çalıştırılacak uç.</param>
internal sealed record AiAppActionDefinition(
    AiAppActionInfo Info,
    string? AppCode,
    string? MenuUrl,
    Type? BodyType,
    string? BodyProperty,
    IReadOnlySet<string> BodyProperties,
    string? CompanyIdProperty,
    IReadOnlyList<AiActionAddressParameter> AddressParameters,
    RoutePattern Route,
    IReadOnlySet<string> HiddenFields,
    ControllerActionDescriptor Descriptor);

/// <summary>
/// <see cref="AiActionAttribute"/> ile işaretli uçları ilk kullanımda bulur. Uçlar uygulama çalışırken değişmediği için liste
/// bir kez kurulur (singleton). İşin alanları gövdeden, rotadan (<c>{id}</c>) ve sorgudan (<c>?page=</c>) toplanır; model
/// hepsini tek JSON nesnesinde gönderir.
/// </summary>
internal sealed class AiAppActionCatalog
{
    private const string CompanyIdMember = "CompanyId";

    /// <summary>Gövde nesne değilse (liste, metin) modelin onu gönderdiği alan.</summary>
    private const string WrappedBodyProperty = "body";

    private static readonly JsonSchemaExporterOptions SchemaOptions = new() { TreatNullObliviousAsNonNullable = true };

    private readonly Lazy<Catalog> _catalog;

    public AiAppActionCatalog(
        IActionDescriptorCollectionProvider actionDescriptors,
        IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> jsonOptions,
        ILogger<AiAppActionCatalog> logger)
    {
        // Uçların kendi JSON ayarlarının kopyası: alan adları ve şema ucun okuduğuyla aynı olur
        SerializerOptions = new JsonSerializerOptions(jsonOptions.Value.JsonSerializerOptions);
        SerializerOptions.TypeInfoResolver ??= new DefaultJsonTypeInfoResolver();
        _catalog = new Lazy<Catalog>(() => Build(actionDescriptors, logger));
    }

    public JsonSerializerOptions SerializerOptions { get; }

    /// <summary>Bütün işler: uygulama adına, sonra önce okuma işlerine göre sıralı.</summary>
    public IReadOnlyList<AiAppActionDefinition> All => _catalog.Value.Ordered;

    public AiAppActionDefinition? Find(string? name)
        => string.IsNullOrWhiteSpace(name) ? null : _catalog.Value.ByName.GetValueOrDefault(name.Trim());

    private sealed record Catalog(
        IReadOnlyList<AiAppActionDefinition> Ordered, IReadOnlyDictionary<string, AiAppActionDefinition> ByName);

    private Catalog Build(IActionDescriptorCollectionProvider actionDescriptors, ILogger logger)
    {
        var byName = new Dictionary<string, AiAppActionDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var descriptor in actionDescriptors.ActionDescriptors.Items.OfType<ControllerActionDescriptor>())
        {
            if (descriptor.MethodInfo.GetCustomAttribute<AiActionAttribute>() is not { } action)
                continue;

            if (TryCreate(descriptor, action, out var problem) is not { } definition)
            {
                logger.LogWarning(
                    "AI Sohbet işi açılmadı: {Problem}. Action={Action}, Route={Route}",
                    problem, action.Name, descriptor.AttributeRouteInfo?.Template);
                continue;
            }

            if (!byName.TryAdd(action.Name, definition))
                logger.LogWarning("AI Sohbet işinin adı iki uçta kullanılmış; ilki geçerli. Action={Action}", action.Name);
        }

        var ordered = byName.Values
            .OrderBy(definition => definition.Info.AppName, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), true))
            .ThenBy(definition => definition.Info.Kind)
            .ThenBy(definition => definition.Info.Name, StringComparer.Ordinal)
            .ToList();
        return new Catalog(ordered, byName);
    }

    private AiAppActionDefinition? TryCreate(ControllerActionDescriptor descriptor, AiActionAttribute action, out string? problem)
    {
        problem = null;
        var appName = descriptor.ControllerTypeInfo.GetCustomAttribute<AiActionAppAttribute>()?.Name;
        if (string.IsNullOrWhiteSpace(appName))
        {
            problem = $"sınıfta {nameof(AiActionAppAttribute)} yok";
            return null;
        }

        var template = descriptor.AttributeRouteInfo?.Template;
        if (string.IsNullOrWhiteSpace(template))
        {
            problem = "ucun rotası yok";
            return null;
        }

        var route = RoutePatternFactory.Parse(template);
        if (route.Parameters.Any(parameter => parameter.IsCatchAll))
        {
            problem = "rotada joker parametre var";
            return null;
        }

        Type? bodyType = null;
        var addressParameters = new List<AiActionAddressParameter>();
        foreach (var parameter in descriptor.Parameters)
        {
            var source = parameter.BindingInfo?.BindingSource;
            var key = parameter.BindingInfo?.BinderModelName ?? parameter.Name;
            var inRoute = route.GetParameter(key) is not null;

            if (source == BindingSource.Body)
            {
                bodyType = parameter.ParameterType;
            }
            else if (source == BindingSource.Special || source == BindingSource.Services || parameter.ParameterType == typeof(CancellationToken))
            {
                // CancellationToken, [FromServices]: istekten gelmez
            }
            else if (source == BindingSource.Path || source == BindingSource.Query || source is null)
            {
                if (TryCreateAddressParameter(key, parameter.ParameterType, inRoute) is { } simple)
                {
                    addressParameters.Add(simple);
                }
                else if (!inRoute && source == BindingSource.Query)
                {
                    // [FromQuery] ile okunan nesne: alanları sorguda tek tek gönderilir
                    addressParameters.AddRange(ExpandQueryObject(parameter.ParameterType));
                }
                else
                {
                    problem = $"{key} alanı adresten okunamıyor";
                    return null;
                }
            }
            else
            {
                problem = $"{key} alanı desteklenmeyen yerden okunuyor ({source.DisplayName})";
                return null;
            }
        }

        // Aynı adla iki alan olmaz: rotadaki önce gelir
        addressParameters = addressParameters
            .GroupBy(parameter => parameter.Argument, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(parameter => parameter.InRoute).First())
            .ToList();

        var appCode = FirstArgument(descriptor.MethodInfo.GetCustomAttribute<AppAccessRequiredAttribute>())
            ?? FirstArgument(descriptor.ControllerTypeInfo.GetCustomAttribute<AppAccessRequiredAttribute>());
        var menuUrl = action.MenuUrl ?? FirstArgument(descriptor.MethodInfo.GetCustomAttribute<MenuAccessRequiredAttribute>());
        var companyIdProperty = bodyType?.GetProperty(CompanyIdMember)?.PropertyType is { } type && (type == typeof(Guid) || type == typeof(Guid?))
            ? ConvertName(CompanyIdMember)
            : null;

        var (schema, bodyProperty, bodyProperties, requiresArguments) = BuildSchema(bodyType, companyIdProperty, addressParameters, route);
        var info = new AiAppActionInfo(
            action.Name,
            appName,
            action.Kind,
            action.Description,
            schema,
            action.CurrentValueAction,
            requiresArguments,
            action.Guidance);
        var hiddenFields = new HashSet<string>(action.HiddenFields ?? [], StringComparer.OrdinalIgnoreCase);
        return new AiAppActionDefinition(
            info, appCode, menuUrl, bodyType, bodyProperty, bodyProperties, companyIdProperty, addressParameters, route, hiddenFields, descriptor);
    }

    private string ConvertName(string name) => SerializerOptions.PropertyNamingPolicy?.ConvertName(name) ?? name;

    private static string? FirstArgument(Microsoft.AspNetCore.Mvc.TypeFilterAttribute? attribute)
        => attribute?.Arguments is [string value, ..] ? value : null;

    /// <summary>Adresten okunabilen alan: metne çevrilebilen tip (Guid, sayı, tarih, metin…) ya da onların listesi.</summary>
    private static AiActionAddressParameter? TryCreateAddressParameter(string key, Type type, bool inRoute)
    {
        if (IsSimple(type))
            return new AiActionAddressParameter(key, key, inRoute, type, false, IsCompanyId(key, type));

        if (!inRoute && FindListItemType(type) is { } itemType && IsSimple(itemType))
            return new AiActionAddressParameter(key, key, false, itemType, true, false);

        return null;
    }

    private IEnumerable<AiActionAddressParameter> ExpandQueryObject(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.CanWrite))
        {
            var argument = ConvertName(property.Name);
            if (TryCreateAddressParameter(argument, property.PropertyType, inRoute: false) is { } parameter)
                yield return parameter with { IsCompanyId = IsCompanyId(property.Name, property.PropertyType) };
        }
    }

    private static bool IsCompanyId(string name, Type type)
        => name.Equals(CompanyIdMember, StringComparison.OrdinalIgnoreCase) && (type == typeof(Guid) || type == typeof(Guid?));

    /// <summary>MVC'nin "basit tip" tanımı: metinden çevrilebilen tip adresten okunur.</summary>
    private static bool IsSimple(Type type)
        => TypeDescriptor.GetConverter(Nullable.GetUnderlyingType(type) ?? type).CanConvertFrom(typeof(string));

    private static Type? FindListItemType(Type type)
    {
        if (type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type))
            return null;
        if (type.IsArray)
            return type.GetElementType();

        return type.GetInterfaces().Append(type)
            .FirstOrDefault(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>))?
            .GetGenericArguments()[0];
    }

    /// <summary>
    /// İşin şeması: gövdenin alanları ve adres alanları tek nesnede. Şirket alanı sohbetin şirketiyle doldurulduğu için modele
    /// gösterilmez. Rotadaki zorunlu alanlar zorunlu yazılır.
    /// </summary>
    private (string? Schema, string? BodyProperty, IReadOnlySet<string> BodyProperties, bool RequiresArguments) BuildSchema(
        Type? bodyType, string? companyIdProperty, IReadOnlyList<AiActionAddressParameter> addressParameters, RoutePattern route)
    {
        var visibleAddress = addressParameters.Where(parameter => !parameter.IsCompanyId).ToList();
        if (bodyType is null && visibleAddress.Count == 0)
            return (null, null, new HashSet<string>(), false);

        JsonObject root;
        string? bodyProperty = null;
        var bodyProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (bodyType is null)
        {
            root = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() };
        }
        else if (SerializerOptions.GetJsonSchemaAsNode(bodyType, SchemaOptions) is JsonObject bodySchema && bodySchema["properties"] is JsonObject bodyFields)
        {
            root = bodySchema;
            bodyProperties.UnionWith(bodyFields.Select(pair => pair.Key));
            if (companyIdProperty is not null)
            {
                bodyFields.Remove(companyIdProperty);
                RemoveRequired(root, companyIdProperty);
            }
        }
        else
        {
            // Gövde nesne değil (liste, metin): model onu tek alanda gönderir
            bodyProperty = WrappedBodyProperty;
            root = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject { [WrappedBodyProperty] = SerializerOptions.GetJsonSchemaAsNode(bodyType, SchemaOptions) },
                ["required"] = new JsonArray(WrappedBodyProperty)
            };
        }

        var properties = (JsonObject)root["properties"]!;
        foreach (var parameter in visibleAddress)
        {
            if (properties.ContainsKey(parameter.Argument))
                continue;

            var itemSchema = SerializerOptions.GetJsonSchemaAsNode(parameter.Type, SchemaOptions);
            properties[parameter.Argument] = parameter.IsList ? new JsonObject { ["type"] = "array", ["items"] = itemSchema } : itemSchema;
            if (parameter.InRoute && route.GetParameter(parameter.Key) is { IsOptional: false, Default: null })
                AddRequired(root, parameter.Argument);
        }

        var requiresArguments = root["required"] is JsonArray { Count: > 0 };
        return (root.ToJsonString(), bodyProperty, bodyProperties, requiresArguments);
    }

    private static void AddRequired(JsonObject root, string name)
    {
        if (root["required"] is not JsonArray required)
            root["required"] = required = new JsonArray();
        if (!required.Any(item => item?.GetValue<string>() == name))
            required.Add(name);
    }

    private static void RemoveRequired(JsonObject root, string name)
    {
        if (root["required"] is not JsonArray required)
            return;
        foreach (var item in required.Where(item => item?.GetValue<string>() == name).ToList())
            required.Remove(item);
    }
}
