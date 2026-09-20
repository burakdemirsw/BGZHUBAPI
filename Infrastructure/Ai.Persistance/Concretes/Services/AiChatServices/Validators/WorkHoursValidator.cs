using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.Repositories;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Validators;
/// <summary>
/// Firmanın çalışma saatleri kontrolü.
/// CompanySettings.IsUseWorkHours aktifse, mevcut saatin WorkHoursStart-WorkHoursEnd aralığında olup olmadığını doğrular.
/// </summary>
public sealed class WorkHoursValidator : IAiChatValidator
{
    private readonly ICompanySettingRepository _companySettingRepository;
    private readonly ILogger<WorkHoursValidator> _logger;

    public int Order => 3;

    public WorkHoursValidator(
        ICompanySettingRepository companySettingRepository,
        ILogger<WorkHoursValidator> logger)
    {
        _companySettingRepository = companySettingRepository;
        _logger = logger;
    }

    public async Task<AiChatValidationResult?> ValidateAsync(AiChatRequest request)
    {
        var setting = await _companySettingRepository
            .GetWhere(s => s.CompanyId == request.CompanyId, tracking: false)
            .FirstOrDefaultAsync();

        // Ayar yoksa veya çalışma saatleri devre dışıysa geç
        if (setting is null || !setting.IsUseWorkHours)
            return null;

        // Çalışma saatleri tanımlanmamışsa geç
        if (setting.WorkHoursStart is null || setting.WorkHoursEnd is null)
            return null;

        var now = DateTime.Now.TimeOfDay;
        var start = setting.WorkHoursStart.Value;
        var end = setting.WorkHoursEnd.Value;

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
