using System;
using System.IO;

namespace Domain.Enums;

/// <summary>
/// E-posta şablon dosyalarının ProgramData/SellenticAI altındaki yollarını tanımlar.
/// </summary>
public static class EmailTemplatePath
{
    /// <summary>Ana kök klasör: ProgramData/SellenticAI</summary>
    public static readonly string BasePath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SellenticAI");

    /// <summary>E-posta şablonlarının tutulduğu klasör.</summary>
    public static readonly string TemplatesFolder =
        Path.Combine(BasePath, "EmailTemplates");

    /// <summary>
    /// Belirtilen şablon türüne ait .txt dosyasının tam yolunu döner.
    /// </summary>
    public static string GetTemplatePath(EmailTemplateType templateType)
    {
        return Path.Combine(TemplatesFolder, GetFileName(templateType));
    }

    private static string GetFileName(EmailTemplateType templateType) => templateType switch
    {
        EmailTemplateType.Register => "register.txt",
        EmailTemplateType.OrderReceived => "order-received.txt",
        EmailTemplateType.RequestReceived => "request-received.txt",
        EmailTemplateType.SocialMediaConnected => "social-media-connected.txt",
        EmailTemplateType.IntegrationConnected => "integration-connected.txt",
        EmailTemplateType.SubsChanged => "subs-changed.txt",
        EmailTemplateType.SubsCancelled => "subs-cancelled.txt",
        EmailTemplateType.PaymentReceived => "payment-received.txt",
        EmailTemplateType.MailConfirm => "mail-confirm.txt",
        _ => throw new ArgumentOutOfRangeException(nameof(templateType), templateType, "Bilinmeyen şablon türü.")
    };
}
