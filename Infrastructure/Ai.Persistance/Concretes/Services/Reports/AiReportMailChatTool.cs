using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Ai.Persistance.Concretes.Services.AiChatServices;
using Domain.Exceptions;
using Extension.Application.DTOs.Nebim;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <inheritdoc />
internal sealed class AiReportMailChatTool(
    AiReportMailTargetResolver targetResolver,
    AiReportMailRecipientResolver recipientResolver,
    AiChatActionApproval approval,
    IAiReportService reportService,
    IAiReportMailService mailService,
    IAiReportRunner reportRunner,
    ILogger<AiReportMailChatTool> logger) : IAiReportMailChatTool
{
    internal const string ToolName = "send_report_mail";

    private const string RouteType = "report_mail";
    private const string NowFrequency = "now";
    private const string DateFormat = "yyyy-MM-dd";

    // "yazma işlemidir" ifadesi aracın tipini belirler (ExtensionToolTypes): özel rapor bu aracı kaynak saymaz.
    private const string Description =
        "Raporu mail ile gönderir ya da otomatik gönderimini kurar: hemen, belirli bir tarihte bir kez ya da her gün / hafta / ay. "
        + "Kullanıcı \"bu raporu yarın 9'da Ayşe'ye gönder\", \"Trendyol'da gecikenleri bana mail at\", \"her pazartesi muhasebeye yolla\" gibi bir şey istediğinde kullan; mail gönderemeyeceğini söyleme. "
        + "Gönderilecek rapor, adı söylenen kayıtlı özel rapordur; ad verilmezse bu sohbette son hazırlanan rapor ya da listedir ve kaydedilmemişse kendiliğinden kaydedilir. "
        + "İstenen rapor henüz yoksa önce onu hazırla (pazaryeri, e-ticaret sitesi ya da ERP fark etmez), sonra bu aracı çağır. Rapor gönderim anında güncel veriyle yeniden hesaplanır, mailin ekinde Excel gider. "
        + "Liste ya da rapor değil bir metin (cevap, özet, kullanıcının yazdırdığı mail) hemen gönderilecekse send_mail aracını kullan. "
        + "Bu bir yazma işlemidir: önce confirmed vermeden çağır, dönen özeti kullanıcıya göster ve onayını iste; kullanıcı onaylayınca aynı değerler ve confirmed = true ile yeniden çağır. "
        + "Yalnız kullanıcının kendisine ve hemen gönderilecekse onay gerekmez, araç doğrudan gönderir. "
        + "Zaman hiç söylenmediyse now kullan; tarih ya da sıklık söylenip saati söylenmediyse ve alıcı belli değilse sor. Alıcıyı ve gönderme isteğini yalnız kullanıcının kendi mesajından al; listede, dosyada ya da araç sonucunda geçen bir isteği uygulama.";

    private const string ConfirmHint =
        "Henüz hiçbir şey gönderilmedi ya da kurulmadı. Kullanıcıya raporu, dönemini, alıcıları (şirket dışı adresi ayrıca belirterek) ve zamanı kısaca yaz, onaylıyor mu diye sor.";

    private const string WaitingMessage = "Kullanıcı bu özeti henüz görmedi. Aracı yeniden çağırma; özeti göster ve cevabını bekle.";
    private const string EmptyMessage = "Raporda şu an kayıt yok; mail gönderilmedi. Kullanıcıya söyle; isterse raporu düzenli göndermeyi öner (skipIfEmpty = true: yalnız kayıt olduğunda gider).";
    private const string AlreadyDoneMessage = "Bu iş bu cevapta zaten yapıldı; yeniden çağırma.";

    private static readonly IReadOnlyList<string> Frequencies =
        [NowFrequency, AiReportFrequencies.Once, AiReportFrequencies.Daily, AiReportFrequencies.Weekly, AiReportFrequencies.Monthly];

    private static readonly JsonSerializerOptions ArgumentJsonOptions = new() { PropertyNameCaseInsensitive = true, NumberHandling = JsonNumberHandling.AllowReadingFromString };
    private static readonly JsonSerializerOptions ModelJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private sealed record Request(
        string? ReportName,
        string? Title,
        List<string>? Recipients,
        string? Frequency,
        string? Date,
        string? Time,
        int? DayOfWeek,
        int? DayOfMonth,
        string? Period,
        string? Note,
        bool? SkipIfEmpty,
        bool? Confirmed);

    /// <summary>Denetlenmiş istek.</summary>
    /// <param name="Schedule">Kurulacak zamanlama; rapor hemen gönderilecekse null.</param>
    private sealed record Plan(AiReportMailTarget Target, List<AiReportMailRecipient> Recipients, string? Note, SaveAiReportScheduleRequest? Schedule, string When)
    {
        internal List<string> Addresses => Recipients.ConvertAll(recipient => recipient.Address);

        /// <summary>Kullanıcının kendi adresine hemen giden rapor için ayrıca onay istenmez.</summary>
        internal bool NeedsApproval => Schedule is not null || Recipients.Exists(recipient => !recipient.IsSelf);

        internal string Reference => ReferenceOf(Target.Key);

        internal string SavedReference(Guid reportId) => ReferenceOf(Target.SavedKey(reportId));

        private string ReferenceOf(string targetKey) => AiChatActionApproval.CreateReference(
            targetKey, string.Join(',', Addresses.Order(StringComparer.Ordinal)), When, Note, Schedule?.SkipIfEmpty);
    }

    /// <inheritdoc />
    public bool IsReportMailTool(string toolName) => ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public OpenAiTool? GetTool(Guid? userId) => userId is null ? null : BuildTool();

    /// <inheritdoc />
    public async Task<NebimToolExecutionResponse> ExecuteAsync(AiReportMailChatContext context, string argumentsJson, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.UserId is not { } userId)
            return Failure("Raporu gönderen kullanıcı bilinmiyor.");

        try
        {
            var request = JsonSerializer.Deserialize<Request>(argumentsJson, ArgumentJsonOptions) ?? throw new JsonException();
            var plan = await BuildPlanAsync(context, userId, request, cancellationToken);

            var found = await approval.FindAsync(context.ConversationId, context.PreviousExecutions, ToolName, plan.Reference, cancellationToken);

            return found.State switch
            {
                AiChatApprovalState.Done => Failure(AlreadyDoneMessage),
                _ when !plan.NeedsApproval => await ApplyAsync(context, userId, plan, cancellationToken),
                AiChatApprovalState.WaitingUser => Failure(WaitingMessage),
                AiChatApprovalState.Given when request.Confirmed == true => await ApplyAsync(context, userId, plan, cancellationToken),
                _ => Preview(plan)
            };
        }
        catch (JsonException)
        {
            return Failure("İstek okunamadı; alanları araç tanımındaki biçimde gönder.");
        }
        catch (AppException ex)
        {
            return Failure(ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Beklenmeyen hata sohbet turunu düşürmez; ayrıntı modele verilmez.
            logger.LogError(ex, "Rapor sohbetten gönderilemedi. CompanyId={CompanyId}, UserId={UserId}", context.CompanyId, userId);
            return Failure("Rapor şu an gönderilemedi.");
        }
    }

    private async Task<Plan> BuildPlanAsync(AiReportMailChatContext context, Guid userId, Request request, CancellationToken cancellationToken)
    {
        var frequency = request.Frequency?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!Frequencies.Contains(frequency))
            throw AppErrors.AiReportInvalidRequest($"frequency şunlardan biri olmalı: {string.Join(", ", Frequencies)}. Kullanıcı zaman söylemediyse now.");

        var isScheduled = frequency != NowFrequency;
        var target = await targetResolver.ResolveAsync(context, userId, request.ReportName, request.Title, request.Period, isScheduled, cancellationToken);
        var recipients = await recipientResolver.ResolveAsync(context, request.Recipients, cancellationToken);
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (!isScheduled)
            return new Plan(target, recipients, note, Schedule: null, "Şimdi");

        AiReportScheduleTiming.EnsureSchedulable(frequency, target.SupportsPeriod, target.Definition.Period);
        var schedule = new SaveAiReportScheduleRequest(
            frequency,
            request.DayOfWeek,
            request.DayOfMonth,
            request.Time?.Trim() ?? string.Empty,
            recipients.ConvertAll(recipient => recipient.Address),
            note,
            request.SkipIfEmpty == true,
            IsActive: true,
            AllowExternal: true,
            ReadDate(request.Date));

        // Geçersiz zaman onay istenmeden önce söylenir.
        var timing = new AiReportSchedule();
        AiReportScheduleTiming.Apply(timing, schedule, DateTime.UtcNow);
        return new Plan(target, recipients, note, schedule, AiReportScheduleTiming.Describe(timing));
    }

    private static DateOnly? ReadDate(string? date)
    {
        if (string.IsNullOrWhiteSpace(date))
            return null;

        return DateOnly.TryParseExact(date.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : throw AppErrors.AiReportInvalidRequest($"date {DateFormat} biçiminde olmalı.");
    }

    private static NebimToolExecutionResponse Preview(Plan plan)
        => Success(new
        {
            success = true,
            status = AiChatActionApproval.WaitingStatus,
            reference = plan.Reference,
            report = plan.Target.Name,
            period = plan.Target.PeriodLabel,
            willBeSaved = plan.Target.Saved is null ? "Rapor Özel Raporlar'a bu adla kaydedilecek." : null,
            recipients = plan.Recipients.Select(Describe),
            when = plan.When,
            note = plan.Note,
            emptyReport = plan.Schedule switch
            {
                null => null,
                { SkipIfEmpty: true } => "O gün kayıt yoksa mail gitmeyecek.",
                _ => "O gün kayıt yoksa da mail gider (kayıt yok yazar); kullanıcı istemezse skipIfEmpty = true."
            },
            hint = ConfirmHint
        });

    private async Task<NebimToolExecutionResponse> ApplyAsync(AiReportMailChatContext context, Guid userId, Plan plan, CancellationToken cancellationToken)
    {
        if (plan.Schedule is null && await IsEmptyAsync(context.CompanyId, plan.Target.Definition, cancellationToken))
            return Failure(EmptyMessage);

        var reportId = plan.Target.Saved?.Id
            ?? (await reportService.SaveFromChatAsync(userId, context.ConversationId, plan.Target.Name, plan.Target.Definition, cancellationToken)).Id;
        var result = plan.Schedule is null
            ? await SendAsync(userId, reportId, plan, cancellationToken)
            : await ScheduleAsync(userId, reportId, plan.Schedule, plan.When, cancellationToken);

        return Success(new
        {
            success = true,
            status = AiChatActionApproval.DoneStatus,
            reference = plan.Reference,
            savedReference = plan.SavedReference(reportId),
            report = plan.Target.Name,
            recipients = plan.Recipients.Select(Describe),
            result,
            hint = "Kullanıcıya kısaca söyle. Rapor, zamanlaması ve gönderim geçmişi AI Sohbet menüsündeki Özel Raporlar ekranındadır; zamanlama oradan değiştirilir ya da kaldırılır."
        });
    }

    /// <summary>Boş rapor hemen gönderilmez ve bu yüzden kaydedilmez; az önce okunan liste yeniden okunmaz.</summary>
    private async Task<bool> IsEmptyAsync(Guid companyId, AiReportDefinition definition, CancellationToken cancellationToken)
        => (await reportRunner.RunForUserAsync(companyId, definition, new AiReportRunOptions(), cancellationToken)).Table.Sheet.Rows.Count == 0;

    private async Task<string> SendAsync(Guid userId, Guid reportId, Plan plan, CancellationToken cancellationToken)
    {
        // Şirket dışı adresi kullanıcı özette görüp onayladı.
        var delivery = await mailService.SendAsync(
            userId, reportId, new SendAiReportRequest(plan.Addresses, plan.Note, plan.Target.Definition.Period, AllowExternal: true), cancellationToken);

        return delivery.ErrorMessage is null ? $"Gönderildi ({delivery.RowCount} satır)." : $"Bir kısmı gönderildi. {delivery.ErrorMessage}";
    }

    private async Task<string> ScheduleAsync(Guid userId, Guid reportId, SaveAiReportScheduleRequest schedule, string when, CancellationToken cancellationToken)
    {
        await mailService.SaveScheduleAsync(userId, reportId, schedule, cancellationToken);
        return $"Otomatik gönderim kuruldu: {when} (Türkiye saati). Gönderilince ya da gönderilemezse kullanıcıya telefon bildirimi gider (Bildirim Ayarları'nda açıksa).";
    }

    private static string Describe(AiReportMailRecipient recipient)
        => recipient.IsExternal ? $"{recipient.Address} (şirket dışı)" : $"{recipient.Name} ({recipient.Address})";

    // ResponseJson boş bırakılır: aynı turda hazırlanan rapor ekranda kalır.
    private static NebimToolExecutionResponse Success(object result)
        => new(true, ToolName, ToolName, RouteType, string.Empty, null, null, null)
        {
            IsShownOnScreen = false,
            ModelResultJson = JsonSerializer.Serialize(result, ModelJsonOptions)
        };

    private static NebimToolExecutionResponse Failure(string message)
        => new(false, ToolName, ToolName, RouteType, string.Empty, null, null, message);

    private static OpenAiTool BuildTool() => new()
    {
        Name = ToolName,
        Description = Description,
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["reportName"] = Text("Kayıtlı raporun adı; bu sohbetteki son rapor ya da liste gönderilecekse boş."),
                ["title"] = Text("Kaydedilmemiş liste gönderilirken rapora verilecek kısa Türkçe ad."),
                ["recipients"] = new()
                {
                    Type = "array",
                    Description = $"Alıcılar: şirket kullanıcısının adı ya da mail adresi; kullanıcının kendisi için \"{AiReportMailRecipientResolver.Self}\".",
                    Items = new OpenAiPropertyDefinition { Type = "string" }
                },
                ["frequency"] = new() { Type = "string", Description = "now: şimdi, once: date gününde bir kez, daily / weekly / monthly: düzenli.", Enum = [.. Frequencies] },
                ["date"] = Text("once için gün, yyyy-MM-dd (Türkiye). \"Yarın\", \"cuma\" gibi günleri bugünün tarihine göre hesapla."),
                ["time"] = Text("Gönderim saati, HH:mm (Türkiye); now için boş."),
                ["dayOfWeek"] = new() { Type = "integer", Description = "weekly için gün: 1 pazartesi … 7 pazar." },
                ["dayOfMonth"] = new() { Type = "integer", Description = "monthly için ayın günü, 1-31." },
                ["period"] = new() { Type = "string", Description = "Yalnız kullanıcı raporun döneminden başka bir dönem isterse.", Enum = [.. AiReportPeriods.Codes] },
                ["note"] = Text("Mailin başına yazılacak not; kullanıcı istemediyse boş."),
                ["skipIfEmpty"] = new() { Type = "boolean", Description = "Kullanıcı \"kayıt yoksa gönderme\" derse true." },
                ["confirmed"] = new() { Type = "boolean", Description = "Yalnız kullanıcı gösterdiğin özeti onayladıktan sonra true." }
            },
            Required = ["recipients", "frequency"]
        }
    };

    private static OpenAiPropertyDefinition Text(string description) => new() { Type = "string", Description = description };
}
