using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Microsoft.AspNetCore.Http;

namespace Api.Controllers.Extension;

/// <summary>
/// Eklenti bildiriminin HTTP gövdesini okur. Ticimax'in belgesi gövdeyi <c>user</c>, <c>pass</c> ve <c>data</c> olarak
/// tarif eder ama içerik tipini yazmaz; JSON (data nesne, liste ya da JSON metni; data yoksa kökün kendisi) ve form (data
/// JSON metni ya da alanlar tek tek: <c>SiparisNo</c>, <c>data[SiparisNo]</c>, <c>data.SiparisNo</c>) kabul edilir. Ticimax
/// ürün bildiriminde data bir listedir (<c>data=[{ ... }]</c>). Alan adları büyük / küçük harf duyarsızdır. <c>user</c> /
/// <c>pass</c> gövdede yoksa adresin sorgu kısmına bakılır.
/// </summary>
internal static class WebhookRequestReader
{
    private const int MaxBodyLength = 256 * 1024;

    private static readonly JsonNodeOptions NodeOptions = new() { PropertyNameCaseInsensitive = true };

    private static readonly string[] CredentialFields = ["user", "pass"];

    /// <summary>
    /// Kayda yazılmayan alanlar (her derinlikte): şifre ve kişisel bilgiler. Telefon gerekirse siteden okunur. ikas'ın sipariş
    /// bildirimi siparişin tamamını taşır: telefon, adres satırları ve kimlik / vergi numarası da çıkarılır. Shopify'ın sipariş
    /// bildirimi de öyledir (iletişim e-postası, adres satırları, müşterinin IP adresi).
    /// </summary>
    private static readonly HashSet<string> HiddenFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "user", "pass", "password", "sifre", "UyeMail", "UyeCep", "Mail", "Email", "EPosta", "Telefon", "Tel", "Cep",
        "CepTelefonu", "GSM", "Adres", "AcikAdres", "TCKimlikNo", "TcKimlikNo", "VergiNo",
        "phone", "addressLine1", "addressLine2", "identityNumber", "taxNumber",
        "contact_email", "address1", "address2", "browser_ip",
    };

    public static async Task<ExtensionWebhookRequest> ReadAsync(
        HttpRequest request, string provider, string resource, string token, CancellationToken cancellationToken)
    {
        string? user = null;
        string? pass = null;
        JsonObject? data = null;

        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync(cancellationToken);
            user = FormValue(form, "user");
            pass = FormValue(form, "pass");
            data = ParseData(FormValue(form, "data")) ?? DataFromForm(form);
        }
        else
        {
            var root = ParseObject(await ReadBodyAsync(request, cancellationToken));
            if (root is not null)
            {
                user = Text(root["user"]);
                pass = Text(root["pass"]);
                data = root["data"] switch
                {
                    JsonObject nested => nested,
                    JsonArray items => ExtensionWebhookData.FromList(items),
                    JsonValue value when value.GetValueKind() == JsonValueKind.String => ParseData(value.GetValue<string>()),
                    // data sarmalı olmadan gönderildiyse kökün kendisi (kimlik alanları hariç) veridir.
                    _ => WithoutCredentials(root),
                };
            }
        }

        user ??= QueryValue(request, "user");
        pass ??= QueryValue(request, "pass");

        return new ExtensionWebhookRequest(provider, resource, token, user, pass, data, data is null ? null : ToPayload(data));
    }

    private static async Task<string?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var buffer = new char[MaxBodyLength];
        var length = await reader.ReadBlockAsync(buffer.AsMemory(), cancellationToken);
        return length == 0 ? null : new string(buffer, 0, length);
    }

    private static JsonObject? ParseObject(string? text) => ParseNode(text) as JsonObject;

    /// <summary>Bildirimin verisi: nesne ya da kayıt listesi.</summary>
    private static JsonObject? ParseData(string? text) => ParseNode(text) switch
    {
        JsonObject obj => obj,
        JsonArray items => ExtensionWebhookData.FromList(items),
        _ => null,
    };

    private static JsonNode? ParseNode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        try
        {
            return JsonNode.Parse(text, NodeOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Form alanları tek tek geldiyse veri: "data[X]" ve "data.X" adları "X" olur; kimlik alanları alınmaz.</summary>
    private static JsonObject? DataFromForm(IFormCollection form)
    {
        var data = new JsonObject(NodeOptions);
        foreach (var (key, values) in form)
        {
            var name = key.StartsWith("data[", StringComparison.OrdinalIgnoreCase) && key.EndsWith(']')
                ? key[5..^1]
                : key.StartsWith("data.", StringComparison.OrdinalIgnoreCase) ? key[5..] : key;
            var value = values.FirstOrDefault();
            if (name.Length == 0 || CredentialFields.Contains(name, StringComparer.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(value))
                continue;

            data[name] = value.Trim();
        }

        return data.Count == 0 ? null : data;
    }

    private static JsonObject? WithoutCredentials(JsonObject root)
    {
        var copy = (JsonObject)JsonNode.Parse(root.ToJsonString(), NodeOptions)!;
        foreach (var field in CredentialFields)
            copy.Remove(field);
        return copy.Count == 0 ? null : copy;
    }

    /// <summary>Kayda yazılacak veri: şifre ve kişisel bilgiler her derinlikte çıkarılır.</summary>
    private static string ToPayload(JsonObject data)
    {
        var copy = JsonNode.Parse(data.ToJsonString(), NodeOptions)!;
        RemoveHidden(copy);
        return copy.ToJsonString();
    }

    private static void RemoveHidden(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).Where(HiddenFields.Contains).ToList())
                    obj.Remove(key);
                foreach (var (_, child) in obj)
                    RemoveHidden(child);
                break;
            case JsonArray array:
                foreach (var item in array)
                    RemoveHidden(item);
                break;
        }
    }

    /// <summary>Metin ya da sayı değeri metin olarak; boşsa null.</summary>
    private static string? Text(JsonNode? node)
    {
        if (node is not JsonValue value)
            return null;

        var text = value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.Number => value.ToJsonString(),
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string? FormValue(IFormCollection form, string key)
    {
        var value = form.TryGetValue(key, out var values) ? values.FirstOrDefault() : null;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? QueryValue(HttpRequest request, string key)
    {
        var value = request.Query.TryGetValue(key, out var values) ? values.FirstOrDefault() : null;
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
