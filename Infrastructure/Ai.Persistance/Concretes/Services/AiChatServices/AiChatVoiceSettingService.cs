#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Ai.Persistance.Concretes.Services.AiChatServices.LiveVoice;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
public sealed class AiChatVoiceSettingService(
    IAiChatVoiceSettingRepository settingRepository,
    IUserRepository userRepository,
    IRoleUserService roleUserService,
    ISpeechToTextService speechToTextService,
    OpenAiRealtimeClient realtimeClient,
    IOptions<AiChatVoiceOptions> options) : IAiChatVoiceSettingService
{
    private readonly AiChatLiveVoiceOptions _live = options.Value.Live;

    /// <inheritdoc />
    public async Task<AiChatVoiceSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var row = await FindAsync(companyId, tracking: false, cancellationToken);
        return await BuildResponseAsync(row, await CanEditAsync(userId, cancellationToken), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AiChatVoiceSettingsResponse> SaveAsync(Guid userId, SaveAiChatVoiceSettingsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        if (!await CanEditAsync(userId, cancellationToken))
            throw AppErrors.AiChatVoiceSettingDenied;

        var voice = NormalizeVoice(request.Voice);
        if (request.MaxMinutes is { } minutes && (minutes < 1 || minutes > GeneralMaxMinutes))
            throw AppErrors.AiChatVoiceSettingInvalid($"Görüşme süresi 1 ile {GeneralMaxMinutes} dakika arasında olmalı.");

        var now = DateTime.UtcNow;
        var row = await FindAsync(companyId, tracking: true, cancellationToken);
        if (row is null)
        {
            row = new AiChatVoiceSetting { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await settingRepository.AddAsync(row);
        }

        row.IsLiveEnabled = request.IsLiveEnabled;
        row.IsDictationEnabled = request.IsDictationEnabled;
        row.Voice = voice;
        row.MaxMinutes = request.MaxMinutes;
        row.UpdatedDate = now;
        await settingRepository.SaveChangesAsync();

        return await BuildResponseAsync(row, canEdit: true, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AiChatVoiceCompanyRules> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var row = await FindAsync(companyId, tracking: false, cancellationToken);
        var voice = _live.GetVoices().FirstOrDefault(v => string.Equals(v.Id, row?.Voice, StringComparison.OrdinalIgnoreCase))?.Id
            ?? _live.DefaultVoice;
        var maxMinutes = Math.Min(row?.MaxMinutes ?? GeneralMaxMinutes, GeneralMaxMinutes);
        return new AiChatVoiceCompanyRules(row?.IsLiveEnabled ?? true, row?.IsDictationEnabled ?? true, voice, Math.Max(1, maxMinutes));
    }

    /// <summary>Genel ayardaki en uzun görüşme (OpenAI'ın sınırı 60 dakikadır).</summary>
    private int GeneralMaxMinutes => Math.Clamp(_live.MaxMinutes, 1, 60);

    /// <summary>Boş ses genel ayara bırakır; listede olmayan ses kaydedilmez.</summary>
    private string? NormalizeVoice(string? voice)
    {
        if (string.IsNullOrWhiteSpace(voice))
            return null;
        return _live.GetVoices().FirstOrDefault(v => string.Equals(v.Id, voice.Trim(), StringComparison.OrdinalIgnoreCase))?.Id
            ?? throw AppErrors.AiChatVoiceSettingInvalid("Seçilen ses kullanılamıyor; listeden bir ses seçin.");
    }

    private async Task<AiChatVoiceSettingsResponse> BuildResponseAsync(AiChatVoiceSetting? row, bool canEdit, CancellationToken cancellationToken)
    {
        var values = row is null
            ? new AiChatVoiceSettingValues(true, true, null, null)
            : new AiChatVoiceSettingValues(row.IsLiveEnabled, row.IsDictationEnabled, row.Voice, row.MaxMinutes);
        var isLiveAvailable = _live.IsEnabled && await realtimeClient.IsAvailableAsync(cancellationToken);

        return new AiChatVoiceSettingsResponse(
            values,
            _live.DefaultVoice,
            GeneralMaxMinutes,
            _live.GetVoices().Select(v => new AiChatLiveVoiceChoice(v.Id, v.Name)).ToList(),
            isLiveAvailable,
            await speechToTextService.IsAvailableAsync(cancellationToken),
            canEdit);
    }

    private async Task<AiChatVoiceSetting?> FindAsync(Guid companyId, bool tracking, CancellationToken cancellationToken) =>
        await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking).FirstOrDefaultAsync(cancellationToken);

    private async Task<bool> CanEditAsync(Guid userId, CancellationToken cancellationToken) =>
        await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken)
        || await roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken);

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await userRepository
            .GetWhere(u => u.Id == userId, tracking: false)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);
        if (companyId is not { } id || id == Guid.Empty)
            throw AppErrors.CompanyAccessDenied;

        return id;
    }
}
