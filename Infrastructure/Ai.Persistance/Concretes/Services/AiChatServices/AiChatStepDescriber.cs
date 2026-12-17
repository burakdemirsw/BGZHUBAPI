#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Ai.Persistance.Concretes.Services.AiChatServices.Mail;
using Ai.Persistance.Concretes.Services.Reports;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <param name="Title">Adımı yapan: kaynağın ya da aracın ekrandaki adı.</param>
/// <param name="FallbackDetail">Model açıklama yazmadıysa gösterilecek metin.</param>
internal sealed record AiChatStepInfo(string Kind, string Title, string FallbackDetail);

/// <summary>Araç çağrısını ve sonucunu kullanıcının anlayacağı adıma çevirir; araç adı ve teknik hata ekrana yazılmaz.</summary>
internal static class AiChatStepDescriber
{
    private const string ReadingText = "Bilgi alınıyor";
    private const string WorkingText = "İşlem yapılıyor";
    private const string UnknownSourceTitle = "Veri kaynağı";

    internal const string SourceOpenedDetail = "Kaynak açıldı";
    internal const string WebSearchTitle = "İnternet";
    internal const string WebPageTitle = "Sayfa";

    internal const string ApprovalNeededResult = "Onay gerekiyor";
    private const string WaitingApprovalResult = "Onay bekliyor";
    private const string FailedResult = "Sonuç alınamadı";
    private const string EmptyResult = "Kayıt bulunamadı";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Bir kaynağa ait olmayan araçlar.</summary>
    private static readonly IReadOnlyDictionary<string, AiChatStepInfo> SharedTools = new Dictionary<string, AiChatStepInfo>(StringComparer.OrdinalIgnoreCase)
    {
        [AiReportChatTool.ToolName] = new(AiChatStepKinds.Tool, "Rapor", "Rapor hazırlanıyor"),
        [AiSavedReportChatTool.ToolName] = new(AiChatStepKinds.Tool, "Kayıtlı rapor", "Kayıtlı rapor açılıyor"),
        [AiReportMailChatTool.ToolName] = new(AiChatStepKinds.Tool, "Mail", "Mail hazırlanıyor"),
        [AiChatMailChatTool.ToolName] = new(AiChatStepKinds.Tool, "Mail", "Mail hazırlanıyor"),
        [AiMemoryChatTool.SaveToolName] = new(AiChatStepKinds.Tool, "Hafıza", "Hafızaya yazılıyor"),
        [AiMemoryChatTool.ForgetToolName] = new(AiChatStepKinds.Tool, "Hafıza", "Hafızadan siliniyor"),
        [NebimCustomQueryTools.Save] = new(AiChatStepKinds.Tool, "Kayıtlı sorgu", "Sorgu kaydediliyor"),
        [NebimCustomQueryTools.Read] = new(AiChatStepKinds.Tool, "Kayıtlı sorgu", "Sorgu inceleniyor"),
        [AiChatFileTool.ToolName] = new(AiChatStepKinds.File, "Dosya", "Dosya okunuyor"),
        [AiChatFileEditTool.ToolName] = new(AiChatStepKinds.File, "Dosya", "Dosya düzenleniyor"),
        [AppActionChatTool.ListToolName] = new(AiChatStepKinds.Tool, "Uygulamalar", "Yapılabilecek işlere bakılıyor"),
        [AppActionChatTool.DescribeToolName] = new(AiChatStepKinds.Tool, "Uygulamalar", "Ayarlar okunuyor"),
        [AppActionChatTool.ReadToolName] = new(AiChatStepKinds.Tool, "Uygulamalar", "Bilgi alınıyor"),
        [AppActionChatTool.ChangeToolName] = new(AiChatStepKinds.Tool, "Uygulamalar", "Değişiklik hazırlanıyor"),
    };

    /// <summary>Sonucu kayıt olarak sayılmayan araçlar.</summary>
    private static readonly IReadOnlyDictionary<string, string> ResultUnits = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [AiChatFileTool.ToolName] = "satır",
        [AiChatFileEditTool.ToolName] = "dosya",
    };

    /// <param name="owner">Aracın ait olduğu açık kaynak; bilinmiyorsa null.</param>
    internal static AiChatStepInfo Describe(string? toolName, AiChatExtensionInfo? owner, bool isReadOnly)
        => SharedTools.GetValueOrDefault(toolName ?? string.Empty)
            ?? new AiChatStepInfo(AiChatStepKinds.Tool, owner?.Name ?? UnknownSourceTitle, isReadOnly ? ReadingText : WorkingText);

    internal static AiChatStepInfo DescribeOpening(AiChatExtensionInfo? extension)
        => new(AiChatStepKinds.Source, extension?.Name ?? UnknownSourceTitle, "Kaynak açılıyor");

    /// <summary>Kısa sonuç, ör. "24 kayıt" ya da "24 / 310 kayıt"; sayılacak bir şey yoksa null.</summary>
    internal static string? DescribeResult(NebimToolExecutionResponse execution)
    {
        if (!execution.Success)
            return FailedResult;
        if (execution.ModelResultJson?.Contains($"\"{AiChatActionApproval.WaitingStatus}\"", StringComparison.Ordinal) == true)
            return WaitingApprovalResult;

        var unit = ResultUnits.GetValueOrDefault(execution.ToolName, "kayıt");
        return (execution.RowCount, execution.TotalCount) switch
        {
            (_, { } total) when total > 0 && !execution.IsShownOnScreen => $"{Format(total)} {unit}",
            ({ } rows, { } total) when rows > 0 && total > rows => $"{Format(rows)} / {Format(total)} {unit}",
            ({ } rows, _) when rows > 0 => $"{Format(rows)} {unit}",
            (0, _) or (_, 0) => EmptyResult,
            _ => null
        };
    }

    internal static string? DescribeWebResult(int? resultCount) => resultCount is { } count ? $"{Format(count)} sonuç" : null;

    private static string Format(int value) => value.ToString("N0", Turkish);
}
