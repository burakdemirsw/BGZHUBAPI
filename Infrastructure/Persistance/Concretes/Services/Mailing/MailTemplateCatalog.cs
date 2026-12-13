#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Application.DTOs.Mailing;

namespace Persistance.Concretes.Services.Mailing
{
    /// <param name="Trigger">Kendiliğinden giden mailin ne zaman gittiği; toplu mail için başlangıç metniyse boş.</param>
    internal sealed record MailTemplateDefinition(
        string Code, string Name, string Category, MailContentDto Content, string? Trigger, IReadOnlyList<string> Variables)
    {
        public bool IsAutomatic => Trigger is not null;
    }

    /// <summary>
    /// Hazır mail metinleri. Panelde değiştirilen metin dbo.MailTemplates'e yazılır ve buradakinin yerine geçer. Yeni hazır
    /// şablon buraya eklenir, veritabanına kayıt gerekmez.
    /// </summary>
    internal static class MailTemplateCatalog
    {
        private const string SubscriptionUrl = "/subscription";
        private const string AppsUrl = "/apps";

        /// <summary>Her mailde kullanılabilen alanlar; toplu mailde yalnız bunlar vardır.</summary>
        public static readonly IReadOnlyList<string> CommonVariables = [MailVariables.UserName, MailVariables.CompanyName];

        /// <summary>Önizleme ve deneme mailindeki örnek bilgiler.</summary>
        public static readonly IReadOnlyDictionary<string, string> SampleValues = new Dictionary<string, string>
        {
            [MailVariables.UserName] = "Ayşe",
            [MailVariables.CompanyName] = "Örnek Tekstil",
            [MailVariables.PlanName] = "Profesyonel",
            [MailVariables.PreviousPlanName] = "Başlangıç",
            [MailVariables.StartDate] = "01.03.2027",
            [MailVariables.EndDate] = "01.04.2027",
            [MailVariables.DaysLeft] = "7",
            [MailVariables.CancelDate] = "15.03.2027",
            [MailVariables.PaymentDescription] = "Profesyonel · Aylık",
            [MailVariables.PaymentAmount] = "1.200,00 TL",
            [MailVariables.PaymentMethod] = "Kredi kartı",
            [MailVariables.PaymentDate] = "01.03.2027",
            [MailVariables.RemainingCredits] = "120"
        };

        public static readonly IReadOnlyList<MailTemplateDefinition> All =
        [
            Account(MailTemplateCodes.TrialStarted, "Deneme süresi başladı", "Deneme paketi başlayınca (abonelik hatırlatma servisi açıksa).",
                "BGZHUB deneme süreniz başladı", "Deneme süreniz başladı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} paketi açıldı. {{EndDate}} tarihine kadar ücretsiz kullanabilirsiniz.

                Başlamak için:
                - Uygulamalar ekranından ihtiyacınız olan uygulamayı seçin.
                - Kurulum sihirbazındaki adımları tamamlayın.
                - Takıldığınız ekranda Eğitim düğmesine basın.
                """,
                "Uygulamaları Aç", AppsUrl, MailVariables.PlanName, MailVariables.EndDate),

            Account(MailTemplateCodes.TrialExpiring, "Deneme süresi bitiyor", "Deneme süresinin bitişine az kala (abonelik hatırlatma servisi açıksa).",
                "Deneme süreniz {{DaysLeft}} gün içinde bitiyor", "Deneme süreniz {{DaysLeft}} gün içinde bitiyor",
                """
                Merhaba {{UserName}},

                {{CompanyName}} deneme süresi {{EndDate}} tarihinde sona eriyor. Ara vermeden devam etmek için size uygun paketi şimdiden seçebilirsiniz.

                Ayarlarınız ve bağlantılarınız olduğu gibi kalır.
                """,
                "Paketleri Gör", SubscriptionUrl, MailVariables.PlanName, MailVariables.EndDate, MailVariables.DaysLeft),

            Account(MailTemplateCodes.SubscriptionStarted, "Abonelik başladı", "Paket atanınca ya da satın alınınca.",
                "{{PlanName}} aboneliğiniz başladı", "Aboneliğiniz başladı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} paketi açıldı, hemen kullanabilirsiniz.

                | Paket | {{PlanName}}
                | Başlangıç | {{StartDate}}
                | Bitiş | {{EndDate}}
                """,
                "Aboneliğimi Aç", SubscriptionUrl, MailVariables.PlanName, MailVariables.StartDate, MailVariables.EndDate),

            Account(MailTemplateCodes.SubscriptionChanged, "Paket değişti", "Süresi devam eden şirket başka bir pakete geçince.",
                "Paketiniz değişti: {{PlanName}}", "Paketiniz değişti",
                """
                Merhaba {{UserName}},

                {{CompanyName}} artık {{PlanName}} paketini kullanıyor.

                | Önceki paket | {{PreviousPlanName}}
                | Yeni paket | {{PlanName}}
                | Bitiş | {{EndDate}}
                """,
                "Aboneliğimi Aç", SubscriptionUrl,
                MailVariables.PlanName, MailVariables.PreviousPlanName, MailVariables.StartDate, MailVariables.EndDate),

            Account(MailTemplateCodes.SubscriptionRenewed, "Abonelik uzadı", "Aynı paketin süresi uzayınca.",
                "Aboneliğiniz {{EndDate}} tarihine kadar uzadı", "Aboneliğiniz uzadı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} paketinin süresi uzatıldı.

                | Paket | {{PlanName}}
                | Yeni bitiş | {{EndDate}}
                """,
                "Aboneliğimi Aç", SubscriptionUrl, MailVariables.PlanName, MailVariables.StartDate, MailVariables.EndDate),

            Account(MailTemplateCodes.SubscriptionExpiring, "Abonelik bitiyor", "Ücretli paketin bitişine az kala (abonelik hatırlatma servisi açıksa).",
                "Aboneliğiniz {{DaysLeft}} gün içinde bitiyor", "Aboneliğiniz {{DaysLeft}} gün içinde bitiyor",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} paketinin süresi {{EndDate}} tarihinde doluyor. Kartınızdan otomatik ödeme alınmaz; devam etmek için süreyi uzatmanız gerekir.

                Şimdi uzatırsanız kalan günleriniz yanmaz, yeni süre bitiş tarihine eklenir.
                """,
                "Süreyi Uzat", SubscriptionUrl, MailVariables.PlanName, MailVariables.EndDate, MailVariables.DaysLeft),

            Account(MailTemplateCodes.SubscriptionExpired, "Abonelik süresi doldu", "Deneme ya da paket süresi dolunca (abonelik hatırlatma servisi açıksa).",
                "{{PlanName}} paketinizin süresi doldu", "Paketinizin süresi doldu",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} paketinin süresi {{EndDate}} tarihinde doldu. Kullanmaya devam etmek için paketinizi yenileyin.

                Yenilenmezse kısa bir ek sürenin sonunda yapay zekâ, SMS gönderimi ve otomatik işler durur.
                """,
                "Paketi Yenile", SubscriptionUrl, MailVariables.PlanName, MailVariables.EndDate),

            Account(MailTemplateCodes.SubscriptionCancelled, "Abonelik iptal edildi", "Abonelik iptal edilince.",
                "Aboneliğiniz iptal edildi", "Aboneliğiniz iptal edildi",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} aboneliği {{CancelDate}} tarihinde iptal edildi. Yüklediğiniz AI kredisi silinmez.

                Yeniden başlamak isterseniz paketinizi istediğiniz zaman seçebilirsiniz.
                """,
                "Paketleri Gör", SubscriptionUrl, MailVariables.PlanName, MailVariables.CancelDate),

            Account(MailTemplateCodes.PaymentReceived, "Ödeme alındı", "Kartla ödeme onaylanınca ya da alınan ödeme kaydedilince.",
                "Ödemenizi aldık: {{PaymentAmount}}", "Ödemenizi aldık",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için yaptığınız ödeme hesabınıza işlendi. Teşekkür ederiz.

                | Ödenen | {{PaymentDescription}}
                | Tutar (KDV dahil) | {{PaymentAmount}}
                | Ödeme yöntemi | {{PaymentMethod}}
                | Tarih | {{PaymentDate}}

                Bu e-posta fatura yerine geçmez.
                """,
                "Ödemelerimi Gör", SubscriptionUrl,
                MailVariables.PaymentDescription, MailVariables.PaymentAmount, MailVariables.PaymentMethod, MailVariables.PaymentDate),

            Account(MailTemplateCodes.AiCreditLow, "AI kredisi azalıyor", "AI kredisi, Kredi Ayarları'ndaki uyarı yüzdesine inince.",
                "AI krediniz azalıyor", "AI krediniz azalıyor",
                """
                Merhaba {{UserName}},

                {{CompanyName}} hesabında **{{RemainingCredits}} kredi** kaldı. Kredi bitince yapay zekâ cevap vermeyi durdurur.

                Kesinti yaşamamak için şimdiden kredi yükleyebilirsiniz. Yüklediğiniz kredi ay sonunda silinmez.
                """,
                "Kredi Yükle", SubscriptionUrl, MailVariables.RemainingCredits),

            Account(MailTemplateCodes.AiCreditExhausted, "AI kredisi bitti", "AI kredisi bitince.",
                "AI krediniz bitti", "AI krediniz bitti",
                """
                Merhaba {{UserName}},

                {{CompanyName}} hesabındaki AI kredisi bitti; yapay zekâ şu an cevap vermiyor. Kredi yükleyince hemen yeniden çalışır.
                """,
                "Kredi Yükle", SubscriptionUrl),

            Campaign(MailTemplateCodes.NewFeature, "Yeni özellik duyurusu", MailCategories.Announcement,
                "BGZHUB'da yeni: [özelliğin adı]", "[Özelliğin adı] kullanıma açıldı",
                """
                Merhaba {{UserName}},

                BGZHUB'a yeni bir özellik ekledik: **[özelliğin adı]**. [Ne işe yaradığını bir cümleyle yazın.]

                Neler yapabilirsiniz:
                - [Birinci fayda]
                - [İkinci fayda]
                - [Üçüncü fayda]
                """,
                "Hemen Dene", AppsUrl),

            Campaign(MailTemplateCodes.Maintenance, "Planlı bakım bildirimi", MailCategories.Account,
                "Planlı bakım: [tarih ve saat]", "Planlı bakım yapacağız",
                """
                Merhaba {{UserName}},

                Aşağıdaki saatlerde bakım yapacağız. Bu sürede panele ulaşamayabilirsiniz.

                | Başlangıç | [tarih ve saat]
                | Tahmini süre | [süre]

                Anlayışınız için teşekkür ederiz.
                """,
                null, null),

            Campaign(MailTemplateCodes.Promotion, "Uygulama tanıtımı", MailCategories.Marketing,
                "{{CompanyName}} için bir önerimiz var", "[Uygulamanın adı] ile tanışın",
                """
                Merhaba {{UserName}},

                [Uygulamanın adı], [çözdüğü sorunu bir cümleyle yazın].

                - [Birinci fayda]
                - [İkinci fayda]

                Kurulum sihirbazıyla birkaç adımda başlayabilirsiniz.
                """,
                "Uygulamayı İncele", AppsUrl),

            Campaign(MailTemplateCodes.Discount, "İndirim / kampanya", MailCategories.Marketing,
                "[İndirim oranı] indirim, [son tarih] gününe kadar", "[Kampanyanın adı]",
                """
                Merhaba {{UserName}},

                [Kampanyayı bir cümleyle yazın.]

                | İndirim | [oran ya da tutar]
                | Son gün | [tarih]
                | Koşul | [hangi paketlerde geçerli]
                """,
                "Paketleri Gör", SubscriptionUrl),

            Campaign(MailTemplateCodes.WinBack, "Geri dönüş daveti", MailCategories.Marketing,
                "Sizi yeniden aramızda görmek isteriz", "Sizi yeniden aramızda görmek isteriz",
                """
                Merhaba {{UserName}},

                Bir süredir BGZHUB'ı kullanmıyorsunuz. Bu sürede şunları ekledik:

                - [Birinci yenilik]
                - [İkinci yenilik]

                Ayrılma nedeninizi öğrenmek bize yardımcı olur; bu e-postayı yanıtlayabilirsiniz.
                """,
                "Yeniden Başla", SubscriptionUrl)
        ];

        public static MailTemplateDefinition? Find(string? code) =>
            All.FirstOrDefault(t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase));

        private static MailTemplateDefinition Account(
            string code, string name, string trigger, string subject, string heading, string body, string buttonText, string buttonUrl,
            params string[] variables) =>
            new(code, name, MailCategories.Account, Content(subject, heading, body, buttonText, buttonUrl), trigger, [.. CommonVariables, .. variables]);

        private static MailTemplateDefinition Campaign(
            string code, string name, string category, string subject, string heading, string body, string? buttonText, string? buttonUrl) =>
            new(code, name, category, Content(subject, heading, body, buttonText, buttonUrl), null, CommonVariables);

        // Kaynak dosyanın satır sonu (CRLF) metne karışırsa panelden kaydedilen aynı metin "değiştirilmiş" görünür
        private static MailContentDto Content(string subject, string heading, string body, string? buttonText, string? buttonUrl) =>
            new(subject, heading, body.ReplaceLineEndings("\n"), null, buttonText, buttonUrl);
    }
}
