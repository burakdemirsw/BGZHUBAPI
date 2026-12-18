#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>Şirketin SMS terminali eklentisi (NetGSM, Telsam).</summary>
    /// <param name="CompanyExtensionId">Şirketin eklenti kaydı (dbo.CompanyExtensions).</param>
    /// <param name="Name">Eklentinin adı (Eklenti Tanımları).</param>
    /// <param name="Code">Sağlayıcı kodu, küçük harf (netgsm, telsam).</param>
    /// <param name="IsEnabled">Eklenti şirkette açık; kapalıysa SMS gönderilmez.</param>
    public sealed record NotificationSmsTerminal(Guid CompanyExtensionId, string Code, string Name, bool IsEnabled);

    /// <summary>
    /// Bildirim SMS'lerinin terminalleri: şirketin SMS terminali eklentileri ve uygulama başına seçilen terminal
    /// (dbo.NotificationSmsSettings). Seçim kaydı çağıranın kaydıyla birlikte yazılır (aynı veritabanı bağlamı).
    /// </summary>
    public sealed class NotificationSmsTerminalStore(AIMessageDbContext context)
    {
        /// <summary>Şirketin SMS gönderebilen terminalleri; tanımı sistemde kapalı olan eklenti listelenmez.</summary>
        public async Task<List<NotificationSmsTerminal>> GetTerminalsAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var rows = await context.CompanyExtensions.AsNoTracking()
                .Where(ce => ce.CompanyId == companyId && ce.Extension.IsActive && ce.Extension.CategoryCode == NotificationSmsPolicy.TerminalCategoryCode)
                .OrderBy(ce => ce.Priority).ThenBy(ce => ce.Extension.Name)
                .Select(ce => new { ce.Id, ce.Extension.Code, ce.Extension.Name, ce.IsEnabled })
                .ToListAsync(cancellationToken);

            // Kodlar veritabanında serbest yazılır ("NetGSM"); gönderilemeyen santral eklentisi listelenmez.
            return rows
                .Where(r => NotificationSmsPolicy.IsTerminal(r.Code))
                .Select(r => new NotificationSmsTerminal(r.Id, NotificationSmsPolicy.NormalizeCode(r.Code), r.Name, r.IsEnabled))
                .ToList();
        }

        /// <summary>Uygulamaların seçimleri (uygulama koduna göre); seçimi olmayan uygulama listede yoktur.</summary>
        public async Task<Dictionary<string, NotificationSmsSetting>> GetSelectionsAsync(
            Guid companyId, IReadOnlyCollection<string> appCodes, bool tracking, CancellationToken cancellationToken = default)
        {
            var codes = appCodes.ToList();
            var query = context.NotificationSmsSettings.Where(s => s.CompanyId == companyId && codes.Contains(s.AppCode));
            if (!tracking)
                query = query.AsNoTracking();
            return await query.ToDictionaryAsync(s => s.AppCode, StringComparer.OrdinalIgnoreCase, cancellationToken);
        }

        /// <summary>
        /// Uygulamanın seçili terminali; seçilmemişse, eklenti silinmiş ya da şirkette kapalıysa boş (o zaman SMS gönderilmez).
        /// </summary>
        public async Task<NotificationSmsTerminal?> FindSelectedAsync(Guid companyId, string appCode, CancellationToken cancellationToken = default)
        {
            var selectedId = await context.NotificationSmsSettings.AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.AppCode == appCode)
                .Select(s => s.CompanyExtensionId)
                .FirstOrDefaultAsync(cancellationToken);
            if (selectedId is null)
                return null;

            return (await GetTerminalsAsync(companyId, cancellationToken))
                .FirstOrDefault(t => t.CompanyExtensionId == selectedId && t.IsEnabled);
        }

        /// <summary>Uygulamanın seçimini yazar (kayıt yoksa ekler); kaydetmez, çağıranın kaydıyla birlikte yazılır.</summary>
        public void Select(Dictionary<string, NotificationSmsSetting> selections, Guid companyId, string appCode,
            Guid? companyExtensionId, Guid userId, DateTime now)
        {
            if (!selections.TryGetValue(appCode, out var setting))
            {
                setting = new NotificationSmsSetting { Id = Guid.NewGuid(), CompanyId = companyId, AppCode = appCode, CreatedDate = now };
                context.NotificationSmsSettings.Add(setting);
                selections[appCode] = setting;
            }
            else if (setting.CompanyExtensionId == companyExtensionId)
            {
                return;
            }

            setting.CompanyExtensionId = companyExtensionId;
            setting.UpdatedByUserId = userId;
            setting.UpdatedDate = now;
        }
    }
}
