using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Application.Services.Settings;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Settings;

/// <summary>
/// E-posta şablonlarını embedded resource'dan ProgramData/SellenticAI/EmailTemplates'e kopyalar
/// ve placeholder değiştirme işlemlerini gerçekleştirir.
/// </summary>
public class EmailTemplateService : IEmailTemplateService
{
    private static readonly Assembly ResourceAssembly = typeof(EmailTemplateService).Assembly;
    private static readonly string ResourcePrefix = "Persistance.EmailTemplates.";

    private readonly ILogger<EmailTemplateService> _logger;

    public EmailTemplateService(ILogger<EmailTemplateService> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task InitializeTemplatesAsync()
    {
        var templatesFolder = EmailTemplatePath.TemplatesFolder;
        Directory.CreateDirectory(templatesFolder);

        foreach (EmailTemplateType templateType in Enum.GetValues<EmailTemplateType>())
        {
            var targetPath = EmailTemplatePath.GetTemplatePath(templateType);

            if (File.Exists(targetPath))
                continue;

            var resourceName = GetEmbeddedResourceName(templateType);
            await using var stream = ResourceAssembly.GetManifestResourceStream(resourceName);

            if (stream is null)
            {
                _logger.LogWarning("Embedded kaynak bulunamadı: {ResourceName}", resourceName);
                continue;
            }

            await using var fileStream = File.Create(targetPath);
            await stream.CopyToAsync(fileStream);

            _logger.LogInformation("Şablon kopyalandı: {TemplatePath}", targetPath);
        }
    }

    /// <inheritdoc />
    public async Task<string> GetRenderedTemplateAsync(
        EmailTemplateType templateType,
        Dictionary<string, string> placeholders)
    {
        ArgumentNullException.ThrowIfNull(placeholders);

        var templatePath = EmailTemplatePath.GetTemplatePath(templateType);

        if (!File.Exists(templatePath))
            throw new FileNotFoundException($"Şablon dosyası bulunamadı: {templatePath}");

        var html = await File.ReadAllTextAsync(templatePath);

        // {{Year}} placeholder'ını otomatik ekle
        if (!placeholders.ContainsKey("Year"))
            placeholders["Year"] = DateTime.Now.Year.ToString();

        foreach (var (key, value) in placeholders)
        {
            html = html.Replace($"{{{{{key}}}}}", value, StringComparison.Ordinal);
        }

        return html;
    }

    private static string GetEmbeddedResourceName(EmailTemplateType templateType)
    {
        var fileName = templateType switch
        {
            EmailTemplateType.Register => "register.txt",
            EmailTemplateType.OrderReceived => "order-received.txt",
            EmailTemplateType.RequestReceived => "request-received.txt",
            EmailTemplateType.SocialMediaConnected => "social-media-connected.txt",
            EmailTemplateType.IntegrationConnected => "integration-connected.txt",
            EmailTemplateType.SubsChanged => "subs-changed.txt",
            EmailTemplateType.SubsCancelled => "subs-cancelled.txt",
            EmailTemplateType.PaymentReceived => "payment-received.txt",
            _ => throw new ArgumentOutOfRangeException(nameof(templateType))
        };

        // Embedded resource adlarında tire (dash) alt çizgiye (_) dönüştürülür
        return ResourcePrefix + fileName.Replace('-', '_');
    }
}
