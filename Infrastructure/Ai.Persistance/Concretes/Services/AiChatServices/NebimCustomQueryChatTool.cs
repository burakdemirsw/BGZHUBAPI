using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.Reports;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
internal sealed class NebimCustomQueryChatTool(
    INebimCustomQueryService customQueryService,
    NebimLastQueryReader lastQueryReader,
    ILogger<NebimCustomQueryChatTool> logger) : INebimCustomQueryChatTool
{
    private const string RouteType = "custom_query";

    private const string SaveDescription =
        "Özel sorguyu adıyla kaydeder: Özel Sorgular ekranında görünür ve sonraki sohbetlerde adıyla çalışır. Yalnız kullanıcı kaydetmeni "
        + "(\"bunu kaydet\") ya da kayıtlı sorguyu güncellemeni isterse çağır; kendiliğinden kaydetme. Kullanıcının istemesi yeterlidir, ayrıca "
        + "onay isteme. KAYITLI SORGULAR listesinde aynı bilgileri gösteren bir sorgu varsa kaydetmeden önce kullanıcıya hangisini istediğini sor: "
        + "\"Benzeri var, onu mu güncelleyeyim, yeni mi kaydedeyim?\" "
        + "Kullanıcı \"/ad olarak kaydet\" dediyse istenen kısayoldur: sorguyu kaydettikten sonra " + AiReportChatTool.ToolName
        + " ile shortcut = ad vererek kısayolu da kaydet (kaynak " + NebimCustomQueryTools.Run + ").";

    private const string ReadDescription =
        "Özel sorgunun SQL metnini getirir. Kullanıcı gördüğü ERP sonucunun değişmesini isterse (\"raporu güncelle\", \"bunu listeden çıkar\", "
        + "\"şu kolonu ekle\") ve sorgunun metni konuşmada yoksa önce bunu çağır, sonra dönen adımları uygula. Ne değişeceği anlaşılmıyorsa sor.";

    private const string SimilarQueryHint =
        "Kaydedilmedi: aynı bilgileri gösteren kayıtlı sorgu var. Kullanıcıya ne gösterdiğini söyleyip \"Benzeri var, onu mu güncelleyeyim, yeni mi "
        + "kaydedeyim?\" diye sor ve cevabını bekle. Güncelle derse Name = o sorgunun adı ve Replace = true, yeni derse SaveAsNew = true ile yeniden çağır.";

    private const string SavedHint = "Kaydedildi. Kullanıcıya Özel Sorgular ekranında göründüğünü ve sonraki sohbetlerde de kullanılacağını kısaca söyle.";

    private const string NoQueryMessage = "Bu sohbette sonuç getirmiş özel sorgu yok. Önce sorguyu " + NebimCustomQueryTools.RunOnce + " ile çalıştır.";

    private const string ApplyChangeStep =
        "İstenen değişikliği bu SQL'e uygula, hesabın kalanını değiştirme. Bilgi Bankası'nda sonucu etkileyen kural varsa (ör. raporlara alınmayan ürün kodları) onu da uygula.";

    // Adımlar sonuçla birlikte verilir: hangisinin geçerli olduğu sorgunun kayıtlı olup olmadığına bağlıdır.
    private static readonly string[] SavedQuerySteps =
    [
        ApplyChangeStep,
        $"{NebimCustomQueryTools.Save} ile aynı Name ve Replace = true vererek kaydet; SqlText'e değişmiş sorgunun tamamını yaz. Parametre ve kolon adlarını koru, OrderBy'ı yeniden ver.",
        "Description'da sorgunun ne hesapladığını ve uyguladığı kuralı yaz (ör. \"hediye paketi hariç\").",
        $"{NebimCustomQueryTools.Run} ile kullanıcının son baktığı tarih ve değerlerle çalıştır, değişikliğin sonuca yansıdığını denetle. Cevapta neyin değiştiğini kısaca söyle."
    ];

    private static readonly string[] UnsavedQuerySteps =
    [
        ApplyChangeStep,
        $"{NebimCustomQueryTools.RunOnce} ile aynı tarih ve değerlerle çalıştır, değişikliğin sonuca yansıdığını denetle. Cevapta neyin değiştiğini kısaca söyle.",
        "Bu sorgu kayıtlı değil; kullanıcı istemedikçe kaydetme."
    ];

    private static readonly JsonSerializerOptions ArgumentJsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions ModelJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private sealed record ReadArguments(string? Name);

    private sealed record SaveArguments(string? Name, string? Description, string? SqlText, string? OrderBy, bool? Replace, bool? SaveAsNew);

    /// <summary><c>run_query</c> argümanlarından kaydedilecek ve güncellenecek kısım.</summary>
    private sealed record RunOnceArguments(string? Title, string? SqlText, JsonElement? Parameters, string? OrderBy);

    /// <inheritdoc />
    public IReadOnlyList<OpenAiTool> GetTools(NebimToolSelectionResponse toolSelection)
    {
        ArgumentNullException.ThrowIfNull(toolSelection);

        return toolSelection.CandidateToolNames.Exists(NebimCustomQueryTools.IsRunOnce) ? [BuildSaveTool(), BuildReadTool()] : [];
    }

    /// <inheritdoc />
    public bool IsCustomQueryChatTool(string toolName) => NebimCustomQueryTools.IsSave(toolName) || IsRead(toolName);

    /// <inheritdoc />
    public async Task<NebimToolExecutionResponse> ExecuteAsync(
        NebimCustomQueryChatContext context,
        string toolName,
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            return IsRead(toolName)
                ? await ReadAsync(context, Deserialize<ReadArguments>(argumentsJson)?.Name, cancellationToken)
                : await SaveAsync(context, Deserialize<SaveArguments>(argumentsJson), cancellationToken);
        }
        catch (JsonException)
        {
            return Failure(toolName, "İstek okunamadı; alanları araç tanımındaki biçimde gönder.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Beklenmeyen hata sohbet turunu düşürmez; ayrıntı modele verilmez.
            logger.LogError(ex, "Nebim özel sorgu aracı çalışmadı. CompanyId={CompanyId}, Tool={ToolName}", context.CompanyId, toolName);
            return Failure(toolName, "İşlem şu an yapılamadı.");
        }
    }

    private async Task<NebimToolExecutionResponse> SaveAsync(NebimCustomQueryChatContext context, SaveArguments? arguments, CancellationToken cancellationToken)
    {
        var sqlText = arguments?.SqlText;
        var orderBy = arguments?.OrderBy;

        // Model metni yeniden yazarken değiştirmesin diye kullanıcının gördüğü sorgu olduğu gibi kaydedilebilir.
        if (string.IsNullOrWhiteSpace(sqlText))
        {
            var lastQuery = await lastQueryReader.FindAsync(context, cancellationToken);
            if (lastQuery is null)
                return Result(NebimCustomQueryTools.Save, new { success = false, message = NoQueryMessage });

            if (NebimCustomQueryTools.IsRun(lastQuery.ToolName))
                return Result(NebimCustomQueryTools.Save, new
                {
                    success = false,
                    message = $"Son gösterilen sonuç zaten kayıtlı bir sorgudan geldi ({Deserialize<ReadArguments>(lastQuery.ArgumentsJson)?.Name}). Değiştirilecekse SqlText ile gönder."
                });

            var run = Deserialize<RunOnceArguments>(lastQuery.ArgumentsJson);
            sqlText = run?.SqlText;
            orderBy = string.IsNullOrWhiteSpace(orderBy) ? run?.OrderBy : orderBy;
        }

        var result = await customQueryService.SaveAsync(
            context.CompanyId,
            context.UserId,
            new SaveNebimCustomQueryRequest(arguments?.Name, arguments?.Description, sqlText, orderBy, arguments?.Replace ?? false, arguments?.SaveAsNew ?? false),
            cancellationToken);

        if (result.Saved is { } saved)
            return Result(NebimCustomQueryTools.Save, new { success = true, name = saved.Name, parameters = saved.Parameters, resultColumns = saved.ResultColumns, message = SavedHint });

        return result.SimilarQueries.Count > 0
            ? Result(NebimCustomQueryTools.Save, new { success = false, message = SimilarQueryHint, similarQueries = result.SimilarQueries })
            : Result(NebimCustomQueryTools.Save, new { success = false, message = $"Kaydedilmedi: {result.Reason}" });
    }

    private async Task<NebimToolExecutionResponse> ReadAsync(NebimCustomQueryChatContext context, string? name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            var lastQuery = await lastQueryReader.FindAsync(context, cancellationToken);
            if (lastQuery is null)
                return Result(NebimCustomQueryTools.Read, new { success = false, message = NoQueryMessage });

            if (NebimCustomQueryTools.IsRunOnce(lastQuery.ToolName) && Deserialize<RunOnceArguments>(lastQuery.ArgumentsJson) is { } run)
                return Result(NebimCustomQueryTools.Read, new
                {
                    success = true,
                    isSaved = false,
                    title = run.Title,
                    sqlText = run.SqlText,
                    lastParameters = run.Parameters,
                    orderBy = run.OrderBy,
                    updateSteps = UnsavedQuerySteps
                });

            name = Deserialize<ReadArguments>(lastQuery.ArgumentsJson)?.Name;
        }

        var query = await customQueryService.FindTextAsync(context.CompanyId, name, cancellationToken);
        return query is null
            ? Result(NebimCustomQueryTools.Read, new { success = false, message = "Bu adda kayıtlı sorgu yok. Adı KAYITLI SORGULAR listesinden al; bu sohbetteki son sorgu için name boş bırakılır." })
            : Result(NebimCustomQueryTools.Read, new
            {
                success = true,
                isSaved = true,
                name = query.Name,
                description = query.Description,
                sqlText = query.SqlText,
                parameters = query.Parameters,
                resultColumns = query.ResultColumns,
                orderBy = query.OrderBy,
                updateSteps = SavedQuerySteps
            });
    }

    private static OpenAiTool BuildSaveTool() => new()
    {
        Name = NebimCustomQueryTools.Save,
        Description = SaveDescription,
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["Name"] = Text("Küçük İngilizce harf, rakam ve _; dönem içermeyen genel ad, ör. saatlik_siparis_adedi. Güncellemede kayıtlı sorgunun adı."),
                ["Description"] = Text("Sorgunun ne gösterdiği ve uyguladığı kural, Türkçe, dönem yazmadan, ör. Tarih aralığında saate göre satış siparişi adedi."),
                ["SqlText"] = Text("Boş bırakılırsa bu sohbette en son sonuç getiren sorgu olduğu gibi kaydedilir. Yalnız kayıtlı sorguyu değiştirirken doldur."),
                ["OrderBy"] = Text("Sıralanacak sonuç kolonları, virgülle; her birine DESC eklenebilir, ör. SatisAdedi DESC, UrunKodu. SqlText boşsa yazılmaz."),
                ["Replace"] = Flag("Kullanıcı kayıtlı sorgunun güncellenmesini istedi: Name'deki kaydın üzerine yazılır."),
                ["SaveAsNew"] = Flag("Benzeri olduğu söylendi ve kullanıcı yine de yeni kayıt istedi.")
            },
            Required = ["Name", "Description"]
        }
    };

    private static OpenAiTool BuildReadTool() => new()
    {
        Name = NebimCustomQueryTools.Read,
        Description = ReadDescription,
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["Name"] = Text("Kayıtlı sorgunun adı. Kullanıcı hangisi olduğunu söylemediyse boş bırak: bu sohbette en son sonuç getiren sorgu gelir.")
            },
            Required = []
        }
    };

    private static OpenAiPropertyDefinition Text(string description) => new() { Type = "string", Description = description };

    private static OpenAiPropertyDefinition Flag(string description) => new() { Type = "boolean", Description = description };

    private static bool IsRead(string toolName) => NebimCustomQueryTools.Read.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    private static T? Deserialize<T>(string argumentsJson)
        => JsonSerializer.Deserialize<T>(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson, ArgumentJsonOptions);

    // ResponseJson boş bırakılır: aynı turda çizilecek bir liste varsa ekranda o kalır. Yapılamayan işlem de araç hatası
    // değildir (kullanıcıya sorulacak ya da düzeltilecek bir şey vardır), bu yüzden başarılı sonuç olarak döner.
    private static NebimToolExecutionResponse Result(string toolName, object result)
        => new(true, toolName, toolName, RouteType, string.Empty, null, null, null)
        {
            IsShownOnScreen = false,
            ModelResultJson = JsonSerializer.Serialize(result, ModelJsonOptions)
        };

    private static NebimToolExecutionResponse Failure(string toolName, string message)
        => new(false, toolName, toolName, RouteType, string.Empty, null, null, message);
}
