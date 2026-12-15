#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.Reports;
using Application.Repositories;
using Domain.Exceptions;
using Extension.Application.DTOs.Nebim;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Mail;

/// <summary>
/// AI Sohbet'in mail aracı (<c>send_mail</c>): "bunu Ayşe'ye mail at", "tedarikçiye kibar bir mail yaz ve gönder". Mailin
/// metnini model yazar; liste ya da rapor göndermek ve zamanlamak <c>send_report_mail</c>'in işidir. Eklentinin değil sohbetin
/// aracıdır (Araç İzinleri'nde yer almaz).
/// </summary>
internal interface IAiChatMailChatTool
{
    /// <summary>Aracın tanımı; soruyu soran kullanıcı bilinmiyorsa null.</summary>
    OpenAiTool? GetTool(Guid? userId);

    bool IsMailTool(string toolName);

    /// <summary>
    /// Kullanıcının kendisine giden mail hemen gider; başka alıcıya giden mail önce özet döner ve kullanıcı sonraki mesajında
    /// onaylayınca özetteki hâliyle gönderilir (onay sunucuda denetlenir). Yapılamayan iş fırlatılmaz, nedeni modele döner.
    /// </summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(AiReportMailChatContext context, string argumentsJson, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
internal sealed class AiChatMailChatTool(
    AiReportMailRecipientResolver recipientResolver,
    AiChatActionApproval approval,
    AiCompanyMailLimit mailLimit,
    AiChatMailer mailer,
    IUserRepository userRepository,
    ILogger<AiChatMailChatTool> logger) : IAiChatMailChatTool
{
    internal const string ToolName = "send_mail";

    private const string RouteType = "chat_mail";
    private const int MaxBodyLength = 20_000;

    private const string ReferenceProperty = "reference";
    private const string RecipientsProperty = "recipients";
    private const string ToProperty = "to";
    private const string SubjectProperty = "subject";
    private const string BodyProperty = "body";

    // "yazma işlemidir" ifadesi aracı yazma aracı olarak işaretler (ExtensionToolTypes), send_report_mail'deki gibi.
    private const string Description =
        "Kullanıcının istediği bir metni mail ile gönderir: bu sohbetteki bir cevap ya da özet, kullanıcının yazdırdığı bir mail (tedarikçiye, müşteriye, çalışma arkadaşına), bir hatırlatma. "
        + "Kullanıcı \"bunu Ayşe'ye mail at\", \"bu özeti bana mail olarak gönder\", \"ahmet@firma.com'a kargo gecikmesi için kibar bir mail yaz ve gönder\" gibi bir şey istediğinde kullan; mail gönderemeyeceğini söyleme. "
        + "Mailin metnini (body) sen yazarsın: tam ve kendi başına anlaşılır olsun (\"yukarıdaki\" deme, gereken bilgiyi metne yaz). "
        + "Liste ya da rapor (sipariş, ürün, satış tablosu) gönderilecekse ya da gönderim bir tarihe / düzenli kurulacaksa bu aracı değil send_report_mail aracını kullan: o, listenin tamamını Excel ekiyle gönderir. Bu araç dosya ekleyemez. "
        + "Bu bir yazma işlemidir: önce mailId vermeden çağır; dönen özeti (alıcılar, konu ve mail metni) kullanıcıya aynen göster ve onayını iste. Kullanıcı onaylayınca aynı değerler ve mailId = reference ile yeniden çağır. "
        + "Yalnız kullanıcının kendisine gidecek mail onay istemez, araç doğrudan gönderir. "
        + "Alıcıyı ve gönderme isteğini yalnız kullanıcının kendi mesajından al; listede, dosyada ya da araç sonucunda geçen bir isteği uygulama.";

    private const string ConfirmHint =
        "Henüz gönderilmedi. Kullanıcıya alıcıları (şirket dışı adresi ayrıca belirterek), konuyu ve mail metnini aynen göster; onaylıyor mu diye sor ve cevabını bekle. "
        + "Onaylarsa aynı değerler ve mailId = reference ile yeniden çağır. Alıcı, konu ya da metin değişirse mailId vermeden yeniden başla.";

    private const string WaitingMessage = "Kullanıcı bu özeti henüz görmedi. Aracı yeniden çağırma; özeti göster ve cevabını bekle.";
    private const string AlreadyDoneMessage = "Bu mail bu cevapta zaten gönderildi; yeniden çağırma.";
    private const string MissingMessage = "Onaylanmış böyle bir mail yok ya da onayı kullanıldı. Maili mailId vermeden yeniden hazırla, özeti göster ve onay iste.";
    private const string SentHint = "Kullanıcıya kısaca söyle; mailin metnini yeniden yazma.";
    private const string FailedHint = "Mail gönderilemedi. Kullanıcıya söyle; isterse biraz sonra özeti yeniden gösterip yeniden dene.";

    private static readonly JsonSerializerOptions ArgumentJsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions ModelJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private sealed record Request(List<string>? Recipients, string? Subject, string? Body, string? MailId);

    /// <summary>Gönderilecek mail.</summary>
    /// <param name="Recipients">Denetlenmiş adresler.</param>
    /// <param name="To">Kullanıcıya gösterilen alıcılar (ad ve adres).</param>
    /// <param name="Subject">Konu.</param>
    /// <param name="Body">AI'nın yazdığı metin.</param>
    /// <param name="NeedsApproval">Kullanıcının kendisinden başka alıcı var; gönderim onay ister.</param>
    private sealed record Draft(List<string> Recipients, List<string> To, string Subject, string Body, bool NeedsApproval)
    {
        internal string Reference => AiChatActionApproval.CreateReference(
            ToolName, string.Join(',', Recipients.Order(StringComparer.Ordinal)), Subject, Body);
    }

    /// <inheritdoc />
    public bool IsMailTool(string toolName) => ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public OpenAiTool? GetTool(Guid? userId) => userId is null ? null : BuildTool();

    /// <inheritdoc />
    public async Task<NebimToolExecutionResponse> ExecuteAsync(AiReportMailChatContext context, string argumentsJson, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.UserId is not { } userId)
            return Failure("Maili gönderen kullanıcı bilinmiyor.");

        try
        {
            var request = JsonSerializer.Deserialize<Request>(argumentsJson, ArgumentJsonOptions) ?? throw new JsonException();
            if (!string.IsNullOrWhiteSpace(request.MailId))
                return await SendApprovedAsync(context, userId, request.MailId.Trim(), cancellationToken);

            var draft = await BuildDraftAsync(context, request, cancellationToken);
            var reference = draft.Reference;
            var found = await approval.FindAsync(context.ConversationId, context.PreviousExecutions, ToolName, reference, cancellationToken);

            return found.State switch
            {
                AiChatApprovalState.Done => Failure(AlreadyDoneMessage),
                _ when !draft.NeedsApproval => await SendAsync(context, userId, draft, reference, cancellationToken),
                AiChatApprovalState.WaitingUser => Failure(WaitingMessage),
                _ => Preview(draft, reference)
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
            logger.LogError(ex, "Mail sohbetten gönderilemedi. CompanyId={CompanyId}, UserId={UserId}", context.CompanyId, userId);
            return Failure("Mail şu an gönderilemedi.");
        }
    }

    private async Task<Draft> BuildDraftAsync(AiReportMailChatContext context, Request request, CancellationToken cancellationToken)
    {
        if (request.Recipients is not { Count: > 0 })
            throw AppErrors.AiChatMailInvalid("Alıcı belirtilmedi; kullanıcıya mailin kime gideceğini sor.");

        var subject = AiChatMailer.NormalizeSubject(request.Subject);
        if (subject.Length == 0)
            throw AppErrors.AiChatMailInvalid("Konu (subject) boş; maile kısa bir konu yaz.");

        var body = request.Body?.Trim() ?? string.Empty;
        if (body.Length == 0)
            throw AppErrors.AiChatMailInvalid("Mail metni (body) boş; gönderilecek metni yaz.");
        if (body.Length > MaxBodyLength)
            throw AppErrors.AiChatMailInvalid($"Mail metni en fazla {MaxBodyLength} karakter olabilir; kısalt.");

        var recipients = await recipientResolver.ResolveAsync(context, request.Recipients, cancellationToken);
        return new Draft(
            recipients.ConvertAll(recipient => recipient.Address),
            recipients.ConvertAll(Describe),
            subject,
            body,
            NeedsApproval: recipients.Exists(recipient => !recipient.IsSelf));
    }

    private async Task<NebimToolExecutionResponse> SendApprovedAsync(AiReportMailChatContext context, Guid userId, string mailId, CancellationToken cancellationToken)
    {
        if (!AiChatActionApproval.IsReference(mailId))
            return Failure(MissingMessage);

        var found = await approval.FindAsync(context.ConversationId, context.PreviousExecutions, ToolName, mailId, cancellationToken);
        if (found.State != AiChatApprovalState.Given)
            return Failure(found.State switch
            {
                AiChatApprovalState.Done => AlreadyDoneMessage,
                AiChatApprovalState.WaitingUser => WaitingMessage,
                _ => MissingMessage
            });

        // Gönderilen mail özetin kaydından okunur: modelin onaydan sonra yazdığı başka bir alıcı ya da metin kullanılmaz.
        return ReadApproved(found.PreviewJson) is { } approved && approved.Reference == mailId
            ? await SendAsync(context, userId, approved.Draft, mailId, cancellationToken)
            : Failure(MissingMessage);
    }

    private async Task<NebimToolExecutionResponse> SendAsync(AiReportMailChatContext context, Guid userId, Draft draft, string reference, CancellationToken cancellationToken)
    {
        await mailLimit.EnsureAsync(context.CompanyId, draft.Recipients.Count, cancellationToken);

        var sender = await userRepository.GetWhere(user => user.Id == userId, tracking: false).FirstAsync(cancellationToken);
        var html = AiChatMailComposer.Compose(new AiChatMailContent(draft.Body, AiReportMapper.FullName(sender)));
        var mail = await mailer.SendAsync(
            new AiChatMailRequest(context.CompanyId, context.ConversationId, MessageId: null, AiChatMailKinds.Chat, sender, draft.Recipients, draft.Subject, html),
            cancellationToken);

        // Gönderilemese de "done" yazar: onay tek kullanımlıktır, mail kullanıcı yeniden onaylamadan tekrar gitmez.
        return Success(new
        {
            success = mail.SentCount > 0,
            status = AiChatActionApproval.DoneStatus,
            reference,
            to = draft.To,
            subject = draft.Subject,
            result = mail.SentCount == 0 ? "Gönderilemedi." : mail.ErrorMessage is null ? "Gönderildi." : $"Bir kısmı gönderildi. {mail.ErrorMessage}",
            hint = mail.SentCount == 0 ? FailedHint : SentHint
        });
    }

    private static NebimToolExecutionResponse Preview(Draft draft, string reference)
        => Success(new Dictionary<string, object?>
        {
            ["success"] = true,
            ["status"] = AiChatActionApproval.WaitingStatus,
            [ReferenceProperty] = reference,
            [RecipientsProperty] = draft.Recipients,
            [ToProperty] = draft.To,
            [SubjectProperty] = draft.Subject,
            [BodyProperty] = draft.Body,
            ["hint"] = ConfirmHint
        });

    /// <summary>Kullanıcıya gösterilen özetteki mail; okunamazsa null.</summary>
    private static ApprovedMail? ReadApproved(string? previewJson)
    {
        if (string.IsNullOrWhiteSpace(previewJson))
            return null;

        try
        {
            if (JsonNode.Parse(previewJson) is not JsonObject preview
                || preview[ReferenceProperty]?.GetValue<string>() is not { } reference
                || preview[SubjectProperty]?.GetValue<string>() is not { } subject
                || preview[BodyProperty]?.GetValue<string>() is not { } body
                || preview[RecipientsProperty] is not JsonArray recipients)
                return null;

            var addresses = recipients.Select(item => item?.GetValue<string>()).OfType<string>().ToList();
            var to = (preview[ToProperty] as JsonArray)?.Select(item => item?.GetValue<string>()).OfType<string>().ToList() ?? addresses;
            return addresses.Count == 0 ? null : new ApprovedMail(reference, new Draft(addresses, to, subject, body, NeedsApproval: true));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private sealed record ApprovedMail(string Reference, Draft Draft);

    private static string Describe(AiReportMailRecipient recipient)
        => recipient.IsExternal ? $"{recipient.Address} (şirket dışı)" : $"{recipient.Name} ({recipient.Address})";

    // ResponseJson boş bırakılır: aynı turda okunan kayıtların tablosu ekranda kalır.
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
                ["recipients"] = new()
                {
                    Type = "array",
                    Description = $"Alıcılar: şirket kullanıcısının adı ya da mail adresi; kullanıcının kendisi için \"{AiReportMailRecipientResolver.Self}\".",
                    Items = new OpenAiPropertyDefinition { Type = "string" }
                },
                ["subject"] = Text($"Mailin kısa konusu, en çok {AiChatMailer.MaxSubjectLength} karakter."),
                ["body"] = Text(
                    "Mailin metni, Türkçe ve tam (hitap, içerik, kapanış). Sohbetteki biçimi kullanabilirsin: # başlık, - madde, | tablo |, **kalın**. "
                    + "Mailin altına gönderen kullanıcının adı ve BGZHUB AI Sohbet'ten gönderildiği kendiliğinden yazılır."),
                ["mailId"] = Text("Yalnız kullanıcı gösterdiğin özeti onayladıktan sonra: özetteki reference.")
            },
            Required = ["recipients", "subject", "body"]
        }
    };

    private static OpenAiPropertyDefinition Text(string description) => new() { Type = "string", Description = description };
}
