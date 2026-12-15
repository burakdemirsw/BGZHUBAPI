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
using Microsoft.Extensions.Options;

namespace Api.Services.AiActions;

/// <summary>AI Sohbet'e açılan bir uç.</summary>
/// <param name="Info">Modele gösterilen bilgi.</param>
/// <param name="AppCode">Sınıfın <see cref="AppAccessRequiredAttribute"/>'ındaki uygulama kodu; yoksa null.</param>
/// <param name="MenuUrl">İşi kullanabilmek için rolde açık olması gereken menü; yoksa null.</param>
/// <param name="BodyType">Gövdeden okunan isteğin tipi; istek almayan uçta null.</param>
/// <param name="CompanyIdProperty">İstekteki şirket alanının JSON adı; sohbetin şirketi yazılır, modele gösterilmez.</param>
/// <param name="Descriptor">Çalıştırılacak uç.</param>
internal sealed record AiAppActionDefinition(
    AiAppActionInfo Info,
    string? AppCode,
    string? MenuUrl,
    Type? BodyType,
    string? CompanyIdProperty,
    ControllerActionDescriptor Descriptor);

/// <summary>
/// <see cref="AiActionAttribute"/> ile işaretli uçları ilk kullanımda bulur. Uçlar uygulama çalışırken değişmediği için liste
/// bir kez kurulur (singleton).
/// </summary>
internal sealed class AiAppActionCatalog
{
    private const string CompanyIdMember = "CompanyId";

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

            if (TryCreate(descriptor, action) is not { } definition)
            {
                logger.LogWarning(
                    "AI Sohbet işi açılmadı: uygulama adı ({Attribute}) yok ya da rotada parametre var. Action={Action}, Route={Route}",
                    nameof(AiActionAppAttribute), action.Name, descriptor.AttributeRouteInfo?.Template);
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

    private AiAppActionDefinition? TryCreate(ControllerActionDescriptor descriptor, AiActionAttribute action)
    {
        var appName = descriptor.ControllerTypeInfo.GetCustomAttribute<AiActionAppAttribute>()?.Name;
        var template = descriptor.AttributeRouteInfo?.Template;
        if (string.IsNullOrWhiteSpace(appName) || string.IsNullOrWhiteSpace(template) || template.Contains('{'))
            return null;

        var appCode = FirstArgument(descriptor.MethodInfo.GetCustomAttribute<AppAccessRequiredAttribute>())
            ?? FirstArgument(descriptor.ControllerTypeInfo.GetCustomAttribute<AppAccessRequiredAttribute>());
        var menuUrl = action.MenuUrl ?? FirstArgument(descriptor.MethodInfo.GetCustomAttribute<MenuAccessRequiredAttribute>());
        var bodyType = descriptor.Parameters
            .FirstOrDefault(parameter => parameter.BindingInfo?.BindingSource == BindingSource.Body)?
            .ParameterType;
        var companyIdProperty = bodyType?.GetProperty(CompanyIdMember)?.PropertyType is { } type && (type == typeof(Guid) || type == typeof(Guid?))
            ? SerializerOptions.PropertyNamingPolicy?.ConvertName(CompanyIdMember) ?? CompanyIdMember
            : null;

        var info = new AiAppActionInfo(
            action.Name,
            appName,
            action.Kind,
            action.Description,
            bodyType is null ? null : BuildSchema(bodyType, companyIdProperty),
            action.CurrentValueAction);
        return new AiAppActionDefinition(info, appCode, menuUrl, bodyType, companyIdProperty, descriptor);
    }

    private static string? FirstArgument(Microsoft.AspNetCore.Mvc.TypeFilterAttribute? attribute)
        => attribute?.Arguments is [string value, ..] ? value : null;

    /// <summary>İsteğin şeması; şirket alanı sohbetin şirketiyle doldurulduğu için modele gösterilmez.</summary>
    private string BuildSchema(Type bodyType, string? companyIdProperty)
    {
        var schema = SerializerOptions.GetJsonSchemaAsNode(bodyType, SchemaOptions);
        if (companyIdProperty is not null && schema is JsonObject root)
        {
            (root["properties"] as JsonObject)?.Remove(companyIdProperty);
            if (root["required"] is JsonArray required)
            {
                foreach (var item in required.Where(item => item?.GetValue<string>() == companyIdProperty).ToList())
                    required.Remove(item);
            }
        }

        return schema.ToJsonString();
    }
}
