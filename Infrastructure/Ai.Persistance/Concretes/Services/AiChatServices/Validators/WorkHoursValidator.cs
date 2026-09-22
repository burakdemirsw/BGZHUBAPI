using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Application.Services;
using Ai.Application.Services;
using Domain.Entities;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Validators;
/// <summary>
/// Firmanın çalışma saatleri kontrolü.
/// Şirketin work_hours_enabled ayarı açıksa, mevcut saatin work_hours_start - work_hours_end aralığında olup olmadığını doğrular.
/// </summary>
public sealed class WorkHoursValidator : IAiChatValidator
{
    private readonly ICompanySettingService _companySettingService;
    private readonly ILogger<WorkHoursValidator> _logger;

    public int Order => 3;

    public WorkHoursValidator(
        ICompanySettingService companySettingService,
        ILogger<WorkHoursValidator> logger)
    {
        _companySettingService = companySettingService;
        _logger = logger;
    }

    public async Task<AiChatValidationResult?> ValidateAsync(AiChatRequest request)
    {
        var settings = await _companySettingService.GetValuesAsync(request.CompanyId);

        if (!settings.GetBool(CompanySettingKeys.WorkHoursEnabled))
            return null;

        // Çalışma saatleri tanımlanmamışsa geç
        if (settings.GetTime(CompanySettingKeys.WorkHoursStart) is not { } start
            || settings.GetTime(CompanySettingKeys.WorkHoursEnd) is not { } end)
            return null;

        var now = DateTime.Now.TimeOfDay;

        // Gece geçişi desteği (ör. 22:00 - 06:00)
        bool isWithinWorkHours = start <= end
            ? now >= start && now <= end
            : now >= start || now <= end;

        if (isWithinWorkHours)
            return null;

        _logger.LogInformation(
            "Çalışma saatleri dışında, AI yanıt üretilmeyecek: CompanyId={CompanyId}, Now={Now}, Start={Start}, End={End}",
            request.CompanyId, now, start, end);

        return new AiChatValidationResult(
            true,
            "OUTSIDE_WORK_HOURS",
            $"CompanyId={request.CompanyId} için çalışma saatleri dışında ({start:hh\\:mm}-{end:hh\\:mm}). Şu an: {now:hh\\:mm}.",
            $"Şu anda çalışma saatleri dışındayız. Çalışma saatlerimiz: {start:hh\\:mm} - {end:hh\\:mm}",
            new AiChatResponse(
                false,
                $"Şu anda çalışma saatleri dışındayız. Çalışma saatlerimiz: {start:hh\\:mm} - {end:hh\\:mm}. Lütfen bu saatler arasında tekrar yazınız.",
                null,
                null, null, null, null, null));
    }
}
