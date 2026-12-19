using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Microsoft.Extensions.Logging;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Coupon;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Kararsız müşteriye kupon: Web Sitesi AI Asistanı'nın kupon kodu ve indirim türüyle, siteden okunarak (açık mı, süresi, kullanım
/// hakkı) verilir. Kupon yazışmanın durumuna yazılır (yazışma başına bir kez): müşteri sitede alırsa kodu ödeme adımında girer;
/// sohbetten sipariş açıksa sipariş oturumunun kupon kaydına da yazılır ve indirim özette kendiliğinden düşer
/// (<see cref="SocialAssistantOrderSessions.SyncCouponAsync"/>).
/// </summary>
internal sealed class SocialAssistantCouponTools(
    StorefrontCouponSource couponSource,
    ILogger<SocialAssistantCouponTools> logger) : ISocialAssistantTools
{
    private const string OfferCouponTool = "offer_coupon";
    /// <summary>Bu kadar mesaj yazmamış müşteri kararsız sayılmaz; ilk mesajda kupon dağıtılmaz (sitedekiyle aynı).</summary>
    private const int MinUndecidedMessages = 3;

    /// <inheritdoc />
    public Task PrepareAsync(SocialAssistantTurn turn, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public void AppendRules(StringBuilder builder, SocialAssistantTurn turn)
    {
        var canOffer = CanOffer(turn);
        var offered = turn.State.CouponCode;
        if (!canOffer && offered is null)
            return;

        builder.AppendLine();
        builder.AppendLine("KUPON");
        if (canOffer)
        {
            builder.AppendLine($"- Beğendiği ürünü almaya karar veremeyen müşteriye (\"pahalı geldi\", \"emin olamadım\", \"düşüneyim\", \"sonra bakarım\") {OfferCouponTool} ile mağazanın kuponunu verebilirsin; önce sorusunu cevapla, sonra aracı çağır. Araç kodu ve indirimi döner: kodu, indirimi, varsa alt sınırı ve son günü söyle; " + (turn.HasCheckout
                ? "siparişi buradan verirse indirimin özete kendiliğinden düşeceğini, sitede alırsa kodu ödeme adımında gireceğini ekle."
                : "kodun sitede ödeme adımında girildiğini ekle."));
            builder.AppendLine("- Yalnız \"kupon / indirim var mı\" diye sorana, henüz bir ürüne bakmamış olana ya da almaya karar vermiş olana kupon verme ve verebileceğinden söz etme; indirim sözü veremeyeceğini söyle. Aynı cevapta \"fiyatı düşünce haber ver\" önerme.");
        }
        if (offered is not null)
            builder.AppendLine($"- Bu müşteriye {offered} kuponu verildi. Sorarsa kodu yeniden söyleyebilirsin: " + (turn.HasCheckout
                ? "buradan verilen siparişte özete kendiliğinden düşer, sitede ödeme adımında girilir."
                : "sitede ödeme adımında girer.") + " İndirimin tutarını hesaplama; geçerliliğine site karar verir.");
    }

    /// <inheritdoc />
    public IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn)
    {
        if (CanOffer(turn))
            yield return OfferCouponDefinition;
    }

    /// <inheritdoc />
    public async Task<string?> TryExecuteAsync(string name, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
        => name == OfferCouponTool && CanOffer(turn) ? await OfferAsync(turn, cancellationToken) : null;

    private static bool CanOffer(SocialAssistantTurn turn)
        => turn.HasProducts
           && turn.Widget is { IsCouponEnabled: true, CouponCode.Length: > 0 }
           && turn.State.CouponCode != turn.Widget.CouponCode
           && turn.Request.Thread.Messages.Count(m => m.Role == SocialMessageRole.Customer) >= MinUndecidedMessages;

    /// <summary>Kupon siteden okunur (en çok 5 dk eski); kullanılamıyorsa müşteriye kupondan söz edilmez.</summary>
    private async Task<string> OfferAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        var widget = turn.Widget;
        var code = widget.CouponCode!;
        try
        {
            var coupon = await couponSource.FindCachedAsync(widget.CompanyId, widget.CompanyExtensionId, code, cancellationToken);
            var problem = coupon is null ? "Kupon sitede bulunamadı." : StorefrontCouponRules.FindProblem(coupon, DateTime.UtcNow);
            var value = coupon is null ? null : StorefrontCouponRules.ReadValue(coupon.DiscountValue, widget.CouponDiscountType);
            if (coupon is null || problem is not null || value is null)
            {
                logger.LogWarning("Sosyal medya kuponu verilemedi: Setting={SettingId}, Code={Code}, Reason={Reason}", widget.Id, code, problem ?? "İndirim türü bilinmiyor.");
                return Unavailable;
            }

            turn.State.CouponCode = code;
            turn.State.CouponOfferedDate = DateTime.UtcNow;
            return StorefrontToolJson.Serialize(new
            {
                code,
                discount = value.Text,
                min_order = coupon.MinOrderAmount > 0 ? $"{StorefrontCouponRules.NumberText(coupon.MinOrderAmount)} TL ve üzeri siparişte" : null,
                end_date = coupon.EndDate?.ToString("yyyy-MM-dd"),
                note = turn.HasCheckout
                    ? "Buradan verilen siparişte indirim özete kendiliğinden düşer; sitede alışverişte kod ödeme adımında girilir."
                    : "Kod sitede ödeme adımında girilir.",
            });
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sosyal medya kuponu verilemedi: Setting={SettingId}, Code={Code}", widget.Id, code);
            return Unavailable;
        }
    }

    private static readonly string Unavailable = StorefrontToolJson.Serialize(new { error = "Kupon şu anda verilemiyor; kupondan söz etme." });

    private static readonly OpenAiTool OfferCouponDefinition = new()
    {
        Name = OfferCouponTool,
        Description = "Almaya karar veremeyen müşteriye mağazanın izin verdiği indirim kuponunu verir (yazışma başına bir kez). Kodu, indirimi, alt sınırı ve son günü döner.",
        Parameters = new OpenAiFunctionParameters { Properties = new Dictionary<string, OpenAiPropertyDefinition>() },
    };
}
