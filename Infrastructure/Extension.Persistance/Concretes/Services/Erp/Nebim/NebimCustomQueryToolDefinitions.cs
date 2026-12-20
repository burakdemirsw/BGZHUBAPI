using System.Collections.Generic;
using Ai.Application.Services;
using Extension.Application.Services.Nebim;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>Özel sorgu çalıştıran araçların modele verilen tanımları.</summary>
internal static class NebimCustomQueryToolDefinitions
{
    private const string PageDescription = "Sayfa no, 1'den başlar. Toplam kayıt totalCount'tadır";
    private const string PageSizeDescription = "Sayfadaki satır sayısı; varsayılan 50, en çok 100";

    internal static OpenAiTool RunOnce() => Build(
        NebimCustomQueryTools.RunOnce,
        "Yazdığın tek SELECT sorgusunu Nebim'de bir kez çalıştırır. Yalnız okur ve hiçbir yere kaydedilmez; onay gerekmez. Hazır araçlar ve "
            + "KAYITLI SORGULAR soruyu cevaplamıyorsa kullan (gruplama, toplam, sıralama, karşılaştırma, dağılım). Önce describe_tables ile "
            + "kolonları doğrula. Hata dönerse sorguyu düzeltip yeniden çalıştır.",
        new Dictionary<string, OpenAiPropertyDefinition>
        {
            ["Title"] = Text("Tablonun kullanıcıya görünen kısa Türkçe başlığı, ör. Saate göre sipariş adedi"),
            ["SqlText"] = Text("Tek SELECT (WITH olabilir). ORDER BY, yorum, ; ve tablo ipucu olmaz; her kolona ad verilir. Parametreler @Ad diye yazılır, "
                + "hepsi metindir, boş gelen NULL olur; tarihi TRY_CONVERT(DATE, @StartDate, 23) ile çevir"),
            ["Parameters"] = Text("SqlText'teki bütün parametreler ve değerleri, JSON nesnesi, ör. {\"StartDate\":\"2026-12-01\"}. Parametre yoksa boş"),
            ["OrderBy"] = Text("Sıralanacak sonuç kolonları, virgülle; her birine DESC eklenebilir, ör. IptalTarihi DESC, SiparisNo"),
            ["Page"] = Number(PageDescription),
            ["PageSize"] = Number(PageSizeDescription)
        },
        ["Title", "SqlText"]);

    internal static OpenAiTool Run() => Build(
        NebimCustomQueryTools.Run,
        "Kayıtlı özel sorguyu adıyla çalıştırır. Yalnız okur; onay gerekmez. Ad ve parametreler KAYITLI SORGULAR listesindedir.",
        new Dictionary<string, OpenAiPropertyDefinition>
        {
            ["Name"] = Text("Kayıtlı sorgunun adı"),
            ["Parameters"] = Text("Sorgunun parametreleri ve değerleri, JSON nesnesi, ör. {\"StartDate\":\"2026-12-01\"}. Parametresi yoksa boş"),
            ["Page"] = Number(PageDescription),
            ["PageSize"] = Number(PageSizeDescription)
        },
        ["Name"]);

    private static OpenAiTool Build(string name, string description, Dictionary<string, OpenAiPropertyDefinition> properties, List<string> required)
        => new()
        {
            Type = "function",
            Name = name,
            Description = description,
            Parameters = new OpenAiFunctionParameters { Type = "object", Properties = properties, Required = required }
        };

    private static OpenAiPropertyDefinition Text(string description) => new() { Type = "string", Description = description };

    private static OpenAiPropertyDefinition Number(string description) => new() { Type = "integer", Description = description };
}
