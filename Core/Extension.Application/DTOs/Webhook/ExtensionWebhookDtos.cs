using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extension.Application.DTOs.Webhook
{
    /// <summary>
    /// Eklentiden gelen bildirim (<c>POST api/integrations/{provider}/webhook/{resource}/{token}</c>). Api katmanı gövdeyi
    /// (JSON ya da form) buna çevirir.
    /// </summary>
    /// <param name="ProviderCode">Adresteki sağlayıcı (ticimax).</param>
    /// <param name="Resource">Adresteki tür (order, order-created, product, payment, transfer-notice).</param>
    /// <param name="Token">Adresteki gizli anahtar; bağlantıyı bulur.</param>
    /// <param name="UserName">Gövdedeki kullanıcı adı (<c>user</c>); gelirse doğrulanır.</param>
    /// <param name="Password">Gövdedeki şifre (<c>pass</c>); gelirse doğrulanır.</param>
    /// <param name="Data">Bildirimin verisi (<c>data</c>); okunamazsa null.</param>
    /// <param name="Payload">Kayda yazılacak veri: şifre ve kişisel bilgiler çıkarılmış.</param>
    public sealed record ExtensionWebhookRequest(
        string ProviderCode,
        string Resource,
        string Token,
        string? UserName,
        string? Password,
        JsonObject? Data,
        string? Payload);

    /// <summary>Bildirim alındı. <see cref="IsHandled"/> false ise yalnız kaydedildi (alan uygulama yok).</summary>
    public sealed record ExtensionWebhookAckResponse(bool IsHandled, string Message);

    /// <summary>
    /// Bağlantının bildirim bilgisi (panel kartı). Adresler client'ta kurulur: dış API adresi + sağlayıcı + tür + anahtar.
    /// </summary>
    /// <param name="CompanyExtensionId">Şirketin eklenti bağlantısı.</param>
    /// <param name="ExtensionName">Eklentinin adı (ör. Ticimax).</param>
    /// <param name="ProviderCode">Adresteki sağlayıcı kodu (ticimax).</param>
    /// <param name="IsSupported">Bu eklenti bildirim gönderebiliyor mu; false ise diğer alanlar boştur.</param>
    /// <param name="IsConfigured">Anahtar, kullanıcı adı ve şifre oluşturuldu mu (şifre yalnız oluşturulunca döner).</param>
    /// <param name="Token">Adresteki gizli anahtar; oluşturulmadıysa null.</param>
    /// <param name="UserName">Sitenin webhook ekranına girilecek kullanıcı adı; oluşturulmadıysa null.</param>
    /// <param name="Resources">Sağlayıcının bildirim türleri (order, order-created, product, payment, transfer-notice).</param>
    /// <param name="LastReceivedDate">Son bildirimin zamanı (UTC).</param>
    /// <param name="TodayCount">Bugün (Türkiye saati) gelen bildirim sayısı.</param>
    /// <param name="ResourceStats">Aynı bilgiler bildirim türü başına; hiç bildirimi gelmeyen tür listede yoktur.</param>
    /// <param name="OldPassword">Hâlâ kabul edilen eski şifre; yoksa null.</param>
    /// <param name="IsAutoRegistered">
    /// Adresler sitenin API'sinden bizim tarafımızdan kaydedilir (ikas); kullanıcı sitede bir şey girmez, kullanıcı adı / şifre yoktur.
    /// Kayıt, bildirimi kullanan uygulama siteyi seçince yapılır.
    /// </param>
    public sealed record ExtensionWebhookInfoResponse(
        Guid CompanyExtensionId,
        string ExtensionName,
        string ProviderCode,
        bool IsSupported,
        bool IsConfigured,
        string? Token,
        string? UserName,
        IReadOnlyList<string> Resources,
        DateTime? LastReceivedDate,
        int TodayCount,
        IReadOnlyList<ExtensionWebhookResourceStat> ResourceStats,
        ExtensionWebhookOldPasswordInfo? OldPassword = null,
        bool IsAutoRegistered = false);

    /// <summary>
    /// Yenilendiği hâlde hâlâ kabul edilen şifre (UTC). Site onu gönderiyorsa <see cref="LastUsedDate"/> doludur: sitedeki
    /// satırlar <see cref="ValidUntil"/>'den önce güncellenmelidir.
    /// </summary>
    public sealed record ExtensionWebhookOldPasswordInfo(DateTime ValidUntil, DateTime? LastUsedDate);

    /// <summary>Bir bildirim türünün son bildirimi (UTC) ve bugünkü (Türkiye saati) sayısı.</summary>
    public sealed record ExtensionWebhookResourceStat(string Resource, DateTime LastReceivedDate, int TodayCount);

    /// <summary>
    /// Yeni oluşturulan bildirim bilgileri; şifre yalnız bu yanıtta döner. <see cref="OldPasswordValidUntil"/>: önceki şifrenin son
    /// geçerlilik anı (UTC), ilk oluşturmada null.
    /// </summary>
    public sealed record ExtensionWebhookCredentialsResponse(string Token, string UserName, string Password, DateTime? OldPasswordValidUntil = null);

    /// <summary>Sitenin API'sinden kaydedilecek bildirim adresi (<c>IExtensionWebhookSubscriber</c>'a verilir).</summary>
    /// <param name="Resource">Adresteki tür (order, product, stock).</param>
    /// <param name="Endpoint">Tam adres: dış API adresi + <c>/integrations/{provider}/webhook/{resource}/{token}</c>.</param>
    public sealed record ExtensionWebhookEndpoint(string Resource, string Endpoint);

    /// <summary>Bildirimi işleyecek uygulamaya verilen bilgi; bağlantı doğrulanmış ve bildirim kaydedilmiştir.</summary>
    public sealed record ExtensionWebhookContext(
        Guid EventId,
        Guid CompanyId,
        Guid CompanyExtensionId,
        string ProviderCode,
        string Resource,
        JsonObject? Data,
        string? Payload);

    /// <summary>Uygulamanın bildirime cevabı. <see cref="IsHandled"/> false: bildirim bu uygulamayı ilgilendirmiyor.</summary>
    public sealed record ExtensionWebhookHandleResult(bool IsHandled, string Message)
    {
        public static ExtensionWebhookHandleResult Handled(string message) => new(true, message);

        public static ExtensionWebhookHandleResult NotHandled(string message) => new(false, message);
    }

    /// <summary>
    /// Bildirim verisinden alan okuma. Sitenin gövdesi sarmalı olabilir (<c>{ "Siparis": { ... } }</c>) ya da olmayabilir;
    /// alan önce kökte, sonra bir alt nesnede aranır. Veri liste de olabilir (<see cref="FromList"/>): alan listenin ilk
    /// kaydından, bütün kayıtlar <see cref="Records"/> ile okunur. Alan adları büyük / küçük harf duyarsızdır, sayı metin
    /// olarak döner.
    /// </summary>
    public static class ExtensionWebhookData
    {
        private const string ListField = "data";

        /// <summary>Liste hâlinde gelen veri (Ticimax ürün bildirimi: <c>data=[{ ... }]</c>).</summary>
        public static JsonObject FromList(JsonArray items)
            => new(new JsonNodeOptions { PropertyNameCaseInsensitive = true }) { [ListField] = items.DeepClone() };

        /// <summary>Bildirimdeki kayıtlar: veri listeyse listenin kayıtları, değilse verinin kendisi.</summary>
        public static IReadOnlyList<JsonObject> Records(JsonObject? data)
        {
            if (data is null)
                return [];

            return data.Count == 1 && data[ListField] is JsonArray items ? items.OfType<JsonObject>().ToList() : [data];
        }

        /// <summary>İlk dolu alanın metni; hiçbiri yoksa null.</summary>
        public static string? FindText(JsonObject? data, params string[] fieldNames)
        {
            data = Records(data).FirstOrDefault();
            if (data is null)
                return null;

            foreach (var field in fieldNames)
            {
                var text = Text(Get(data, field));
                if (text is not null)
                    return text;
            }

            foreach (var (_, child) in data)
            {
                if (child is not JsonObject nested)
                    continue;

                foreach (var field in fieldNames)
                {
                    var text = Text(Get(nested, field));
                    if (text is not null)
                        return text;
                }
            }

            return null;
        }

        private static JsonNode? Get(JsonObject data, string field)
        {
            foreach (var (key, value) in data)
            {
                if (string.Equals(key, field, StringComparison.OrdinalIgnoreCase))
                    return value;
            }

            return null;
        }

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
    }
}
