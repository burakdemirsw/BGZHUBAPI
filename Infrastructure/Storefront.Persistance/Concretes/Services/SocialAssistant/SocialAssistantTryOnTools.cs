using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.TryOn;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Tahmini görsel: giysinin müşteride nasıl duracağı. Sitede form vardır; sosyal medyada formu olmadığından asistan bilgileri mesajla
/// alır (müşterinin fotoğrafı ya da boyu ve kilosu) ve araçla sıraya yazar. Görsel arka planda Web Sitesi AI Asistanı'yla ortak
/// üreticiyle hazırlanır (<see cref="StorefrontTryOnGenerator"/>), hazır olunca yazışmaya görsel olarak gider
/// (<see cref="SocialAssistantTryOnProcessor"/>). Günlük sınır ve "yalnız fotoğrafta" seçeneği aynı sitenin Web Sitesi AI Asistanı
/// ayarıdır, kayıtlar onunkilerle aynı tabloda sayılır. Müşterinin fotoğrafı yalnız bellekte durur, saklanmaz.
/// </summary>
internal sealed class SocialAssistantTryOnTools(
    IStorefrontTryOnService tryOnService,
    StorefrontTryOnGenerator generator,
    IStorefrontProductService productService,
    IStorefrontRepository<StorefrontTryOnImage> imageRepository,
    IAiCreditService aiCreditService,
    IAiRequestLogService aiRequestLogService,
    SocialMediaDownloader downloader,
    SocialAssistantTryOnQueue queue,
    ILogger<SocialAssistantTryOnTools> logger) : ISocialAssistantTools
{
    private const string ToolName = "create_try_on_image";
    private const string UsePhotoArgument = "use_photo";
    private const string UnavailableText = "Görsel şu anda hazırlanamıyor; müşteriye söyle, istersen beden önerisi sun.";

    /// <summary>Bu cevapta araç verilebilir mi (PrepareAsync'te bakılır: sunucuda görsel üretimi çalışıyor mu).</summary>
    private SocialAssistantTurn? _availableFor;

    /// <inheritdoc />
    public async Task PrepareAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
        => _availableFor = turn.HasProducts && turn.Widget.IsTryOnEnabled && await tryOnService.IsEnabledAsync(turn.Widget, cancellationToken)
            ? turn
            : null;

    /// <inheritdoc />
    public void AppendRules(StringBuilder builder, SocialAssistantTurn turn)
    {
        if (!IsAvailable(turn))
            return;

        builder.AppendLine();
        builder.AppendLine("TAHMİNİ GÖRSEL");
        builder.AppendLine($"- Müşteri bir giysinin kendisinde nasıl duracağını görmek isterse (\"bende nasıl durur\", \"üzerimde göster\", \"tahmini görsel\") {ToolName} kullan; \"görsel oluşturamıyorum\" deme. Ürün belli değilse önce hangisi olduğunu sor; konuşmada tek ürün konuşuluyorsa o üründür.");
        if (turn.Widget.IsTryOnPhotoRequired)
            builder.AppendLine($"- Görsel yalnız müşterinin boydan fotoğrafında hazırlanır: yalnız bu giysi değişir, yüzü, bedeni, öteki kıyafetleri ve arka plan aynı kalır. Fotoğrafsız görsel yoktur: boy ve kilo sorma, model üzerinde görsel önerme ({UsePhotoArgument} her zaman true). Fotoğraf vermek istemezse beden önerisi sunabilirsin.");
        else
            builder.AppendLine($"- Görsel müşterinin boydan fotoğrafında hazırlanır (yalnız bu giysi değişir; yüzü, bedeni, öteki kıyafetleri ve arka plan aynı kalır) ya da fotoğraf vermek istemezse boyuna ve kilosuna göre bir model üzerinde. Hangisini istediğini bilmiyorsan sor. Modelle: {UsePhotoArgument} false, boy ve kilo gerekir (yazdıysa yeniden sorma); beden ve vücut yapısını yazdıysa ver.");
        builder.AppendLine($"- Fotoğrafla: müşterinin bu yazışmaya gönderdiği son fotoğraf kullanılır. Fotoğrafın müşterinin kendisi olduğunu ve görselin onda hazırlanmasını istediğini anladıysan {UsePhotoArgument} true ver; anlamadıysan sor. Fotoğrafı yoksa boydan, tek kişinin göründüğü bir fotoğrafını göndermesini iste."
            + (HasCustomerPhoto(turn) ? " Müşteri bu yazışmada fotoğraf gönderdi." : " Müşteri bu yazışmada henüz fotoğraf göndermedi."));
        builder.AppendLine("- Araç \"pending\" dönünce görsel hazırlanmaya başlar ve bir dakika kadar sonra bu yazışmaya ayrı mesajla gönderilir: müşteriye bunu söyle; \"gönderdim\", \"işte görsel\" deme. Görselin yapay zekâyla hazırlanan tahmini bir görsel olduğunu, gerçek duruşun farklı olabileceğini belirt.");
        builder.AppendLine("- Yalnız sitedeki giysiler için kullan (ayakkabı, aksesuar ve çocuk ürünü olmaz); başka görsel isteklerini (resim çizme, fotoğrafı başka türlü düzenleme, logo vb.) nazikçe geri çevir.");
    }

    /// <inheritdoc />
    public IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn)
    {
        if (IsAvailable(turn))
            yield return Definition;
    }

    /// <inheritdoc />
    public async Task<string?> TryExecuteAsync(string name, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
        => name == ToolName && IsAvailable(turn) ? await StartAsync(args, turn, cancellationToken) : null;

    private bool IsAvailable(SocialAssistantTurn turn) => ReferenceEquals(_availableFor, turn);

    private static bool HasCustomerPhoto(SocialAssistantTurn turn) => LastCustomerPhotoUrl(turn) is not null;

    private static string? LastCustomerPhotoUrl(SocialAssistantTurn turn)
        => turn.Request.Thread.Messages
            .LastOrDefault(m => m.Role == SocialMessageRole.Customer && m.Attachment is { Kind: SocialAttachmentKind.Image, Url: not null })
            ?.Attachment?.Url;

    /// <summary>
    /// Bilgileri denetler, kaydı açar ve işi sıraya yazar. Eksik ya da uygun olmayan bilgide asistana ne yapacağını söyleyen hata döner.
    /// </summary>
    private async Task<string> StartAsync(JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var (widget, thread) = (turn.Widget, turn.Request.Thread);
        var productId = StorefrontToolJson.GetString(args, "product_id")?.Trim();
        if (string.IsNullOrEmpty(productId))
            return Error("product_id boş olamaz.");

        try
        {
            if (!await aiCreditService.HasCreditAsync(widget.CompanyId, AppCodes.SocialAssistant, cancellationToken)
                || await IsCostLimitReachedAsync(turn, cancellationToken))
                return Error(UnavailableText);

            var product = await productService.GetProductAsync(widget, productId, cancellationToken);
            if (product is not { IsActive: true })
                return Error("Ürün bulunamadı ya da satışta değil.");
            if (!StorefrontTryOnGenerator.IsWearable(product.Name, product.Category))
                return Error("Bu ürün için görsel hazırlanamaz: yalnız giysilerde (ayakkabı, aksesuar ve çocuk ürünü olmaz). İstersen beden önerisi sun.");

            var allowsPhoto = StorefrontTryOnRules.AllowsVisitorPhoto(product.Name, product.Category);
            if (widget.IsTryOnPhotoRequired && !allowsPhoto)
                return Error("Bu üründe (iç giyim, mayo, gecelik vb.) görsel hazırlanmıyor.");

            var requested = StorefrontTryOnTool.ReadInput(args) with { UsePhoto = SocialAssistantConsent.ReadBool(args, UsePhotoArgument) == true };
            var isMale = await generator.FindIsMaleAsync(widget, product, requested, cancellationToken);
            var input = StorefrontTryOnRules.Normalize(requested, StorefrontTryOnRules.SizesOf(product.ActiveVariants.Select(v => v.Label), isMale ?? false));

            byte[]? photo = null;
            if (input.UsePhoto)
            {
                if (!allowsPhoto)
                    return Error("Bu üründe (iç giyim, mayo, gecelik vb.) müşterinin fotoğrafı kullanılmaz; boyu ve kilosuyla bir model üzerinde hazırlanabilir.");
                var photoUrl = LastCustomerPhotoUrl(turn);
                if (photoUrl is null)
                    return Error("Müşteri fotoğraf göndermedi; boydan, tek kişinin göründüğü bir fotoğrafını göndermesini iste.");
                photo = await downloader.ReadPhotoAsync(photoUrl, cancellationToken);
                if (photo is null)
                    return Error("Müşterinin fotoğrafı okunamadı; boydan bir fotoğrafını yeniden göndermesini iste.");
                // Fotoğrafta kişi ve bedeni fotoğraftan anlaşılır: boy, kilo, vücut yapısı tarife girmez.
                input = input with { HeightCm = null, WeightKg = null, BodyShape = null, Gender = null };
            }
            else
            {
                if (widget.IsTryOnPhotoRequired)
                    return Error("Görsel yalnız müşterinin fotoğrafında hazırlanır; boydan bir fotoğrafını göndermesini iste.");
                if (input.HeightCm is null || input.WeightKg is null)
                    return Error("Modelle görsel için boyu ve kilosu gerekir; yazmadığını sor.");
                if (isMale is null && input.Gender is null)
                    return Error("Ürünü kimin giyeceği anlaşılamadı; kadın mı erkek mi, sor.");
            }

            var now = DateTime.UtcNow;
            var expired = now - StorefrontTryOnRules.PendingLifetime;
            if (await imageRepository
                    .GetWhere(i => i.SessionId == thread.ConversationId && i.StatusCode == StorefrontCodes.TryOnStatuses.Pending && i.CreatedDate > expired, tracking: false)
                    .AnyAsync(cancellationToken))
                return Error("Önceki görsel hâlâ hazırlanıyor, bitince gönderilecek; müşteriye biraz beklemesini söyle.");
            if (await tryOnService.CountTodayAsync(widget.CompanyId, cancellationToken) >= widget.TryOnDailyLimit)
                return Error("Bugünkü görsel sınırı doldu, görsel şu anda hazırlanamıyor; istersen beden önerisi sun.");

            var record = new StorefrontTryOnImage
            {
                Id = Guid.NewGuid(),
                CompanyId = widget.CompanyId,
                WidgetId = widget.Id,
                SessionId = thread.ConversationId,
                ExternalProductId = product.ExternalProductId,
                StatusCode = StorefrontCodes.TryOnStatuses.Pending,
                CreatedDate = now,
                UpdatedDate = now,
            };
            await imageRepository.AddAsync(record);
            // İş sıraya girmeden kayıt yazılır: işçi kaydı bulamazsa işi atlar.
            await imageRepository.SaveChangesAsync();

            var job = new SocialAssistantTryOnJob(
                record.Id, turn.State.ChannelCode, thread.ConversationId, widget, product.ExternalProductId, input, photo, turn.Setting.IsSalesTrackingEnabled);
            if (!queue.TryEnqueue(job))
            {
                logger.LogWarning("Sosyal medya tahmini görsel sırası dolu. Conversation={ConversationId}", thread.ConversationId);
                record.StatusCode = StorefrontCodes.TryOnStatuses.Failed;
                record.CompletedDate = record.UpdatedDate = DateTime.UtcNow;
                await imageRepository.SaveChangesAsync();
                return Error(UnavailableText);
            }

            return StorefrontToolJson.Serialize(new
            {
                status = "pending",
                product = product.Name,
                uses_photo = photo is not null,
                note = "Görsel hazırlanıyor, bir dakika kadar sonra bu yazışmaya gönderilecek. Müşteriye bunu ve görselin yapay zekâyla hazırlanan tahmini bir görsel olduğunu söyle; \"gönderdim\" deme.",
            });
        }
        catch (AppException ex)
        {
            return Error(ex.Message);
        }
    }

    /// <summary>Konuşmanın harcama sınırı dolduysa görsel de üretilmez (görselin maliyeti yazışmaya sayılır).</summary>
    private async Task<bool> IsCostLimitReachedAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
        => turn.Setting.MaxAiCostPerChat is { } limit
            && await aiRequestLogService.GetRecordLocalCostAsync(turn.Widget.CompanyId, turn.Request.Thread.ConversationId, cancellationToken) >= limit;

    private static string Error(string message) => StorefrontToolJson.Serialize(new { error = message });

    private static readonly OpenAiTool Definition = new()
    {
        Name = ToolName,
        Description = "Giysinin müşteride nasıl duracağını gösteren tahmini görseli hazırlatır: müşterinin bu yazışmaya gönderdiği son fotoğrafında (yalnız giysi değişir) ya da boyuna ve kilosuna göre bir model üzerinde. Görsel arka planda hazırlanır ve yaklaşık bir dakika sonra yazışmaya gönderilir.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>(StorefrontTryOnTool.Definition.Parameters!.Properties!)
            {
                [UsePhotoArgument] = new()
                {
                    Type = "boolean",
                    Description = "Görsel müşterinin gönderdiği son fotoğrafında hazırlanacaksa true (fotoğraf onun ve bunu istedi); boyu ve kilosuyla model üzerinde hazırlanacaksa false.",
                },
            },
            Required = ["product_id", UsePhotoArgument],
        },
    };
}
