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
        private const string CreditUrl = "/subscription?section=credit";
        private const string PaymentsUrl = "/subscription/payments";
        private const string AppsUrl = "/apps";
        private const string AutomationsUrl = "/smart-alerts";
        private const string SignInUrl = "/auth/sign-in";
        private const string ResetPasswordUrl = "/auth/reset-pw";

        /// <summary>Her mailde kullanılabilen alanlar; toplu mailde yalnız bunlar vardır.</summary>
        public static readonly IReadOnlyList<string> CommonVariables = [MailVariables.UserName, MailVariables.CompanyName];

        /// <summary>Önizleme ve deneme mailindeki örnek bilgiler.</summary>
        public static readonly IReadOnlyDictionary<string, string> SampleValues = new Dictionary<string, string>
        {
            [MailVariables.UserName] = "Ayşe",
            [MailVariables.CompanyName] = "Örnek Tekstil",
            [MailVariables.PlanName] = "Hepsi Birlikte",
            [MailVariables.PreviousPlanName] = "E-Ticaret SMS, AI Sohbet",
            [MailVariables.StartDate] = "01.03.2027",
            [MailVariables.EndDate] = "01.04.2027",
            [MailVariables.DaysLeft] = "7",
            [MailVariables.CancelDate] = "15.03.2027",
            [MailVariables.PaymentDescription] = "E-Ticaret SMS, AI Sohbet · Aylık",
            [MailVariables.PaymentAmount] = "1.200,00 TL",
            [MailVariables.PaymentMethod] = "Kredi kartı",
            [MailVariables.PaymentDate] = "01.03.2027",
            [MailVariables.FailureReason] = "Kartın limiti yetersiz.",
            [MailVariables.ChargeDate] = "30.03.2027",
            [MailVariables.CardLast4] = "4358",
            [MailVariables.LoadedCredits] = "100",
            [MailVariables.RemainingCredits] = "120",
            [MailVariables.Email] = "ayse@example.com",
            [MailVariables.TrialEndDate] = "15.03.2027",
            [MailVariables.ChangeDate] = "01.03.2027 14:30",
            [MailVariables.AttemptDate] = "01.03.2027 14:30",
            [MailVariables.WaitTime] = "1 dakika",
            [MailVariables.AppName] = "E-Ticaret SMS",
            [MailVariables.AutomationName] = "Çok satanlar azalıyor",
            [MailVariables.AutomationTrigger] = "Stok azaldı",
            [MailVariables.AutomationSummary] = "Stok 5 ve altına inince",
            [MailVariables.AutomationStatus] = "Açık",
            [MailVariables.NotificationTitle] = "Yeni iade talebi · 1-RC-125",
            [MailVariables.NotificationText] = "Sipariş 1234 · Beden uymadı · 2 ürün"
        };

        public static readonly IReadOnlyList<MailTemplateDefinition> All =
        [
            Account(MailTemplateCodes.Welcome, "Hoş geldiniz", "Yeni üye kayıt olunca, yalnız kayıt olan kişiye. Denemesi yoksa deneme satırı yazılmaz.",
                "BGZHUB'a hoş geldiniz", "BGZHUB'a hoş geldiniz",
                """
                Merhaba {{UserName}},

                Hesabınız açıldı, hemen kullanmaya başlayabilirsiniz.

                | Giriş e-postanız | {{Email}}
                | Ücretsiz deneme bitişi | {{TrialEndDate}}

                Başlamak için:
                - Uygulamalar ekranından ihtiyacınız olan uygulamayı seçin.
                - Kurulum sihirbazındaki adımları tamamlayın.
                - Takıldığınız ekranda Eğitim düğmesine basın.

                Bu hesabı siz açmadıysanız bu e-postayı dikkate almayın.
                """,
                "Uygulamaları Aç", AppsUrl, MailVariables.Email, MailVariables.TrialEndDate),

            Account(MailTemplateCodes.UserAdded, "Kullanıcı eklendi", "Şirkete yeni kullanıcı eklenince, yalnız eklenen kişiye.",
                "{{CompanyName}} sizi BGZHUB'a ekledi", "BGZHUB hesabınız açıldı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} sizi BGZHUB'a kullanıcı olarak ekledi.

                | Şirket | {{CompanyName}}
                | Giriş e-postanız | {{Email}}

                Şifrenizi hesabınızı açan yöneticinizden öğrenebilir ya da giriş ekranındaki Şifremi Unuttum bağlantısıyla kendiniz belirleyebilirsiniz.
                """,
                "Giriş Yap", SignInUrl, MailVariables.Email),

            Account(MailTemplateCodes.PasswordChanged, "Şifre değişti", "Kullanıcının şifresi değişince, yalnız o kişiye.",
                "BGZHUB şifreniz değiştirildi", "Şifreniz değiştirildi",
                """
                Merhaba {{UserName}},

                BGZHUB hesabınızın şifresi değiştirildi ve açık oturumlarınız kapatıldı. Yeni şifrenizle giriş yapabilirsiniz.

                | Hesap | {{Email}}
                | Tarih | {{ChangeDate}}

                Değişikliği siz ya da yöneticiniz yapmadıysa hemen yeni bir şifre belirleyin ve yöneticinize haber verin.
                """,
                "Yeni Şifre Belirle", ResetPasswordUrl, MailVariables.Email, MailVariables.ChangeDate),

            Account(MailTemplateCodes.LoginAttemptsExceeded, "Hatalı giriş denemeleri", "Hesaba art arda yanlış şifre girilip giriş bekletilince, yalnız hesabın sahibine. Bekleme uzasa da yeniden gitmez; doğru girişten, şifre değişiminden ya da 24 saatten sonra yeniden gidebilir.",
                "BGZHUB hesabınıza hatalı giriş denemeleri yapıldı", "Hatalı giriş denemeleri",
                """
                Merhaba {{UserName}},

                BGZHUB hesabınıza art arda yanlış şifreyle giriş denendi. Hesabınızı korumak için giriş {{WaitTime}} bekletildi; yanlış denemeler sürerse bekleme uzar.

                | Hesap | {{Email}}
                | Tarih | {{AttemptDate}}

                Denemeleri siz yaptıysanız bekleme bitince doğru şifrenizle giriş yapabilir ya da şifrenizi yenileyebilirsiniz. Siz yapmadıysanız hemen yeni bir şifre belirleyin; şifre değişince bekleme de kalkar.
                """,
                "Yeni Şifre Belirle", ResetPasswordUrl, MailVariables.Email, MailVariables.AttemptDate, MailVariables.WaitTime),

            Account(MailTemplateCodes.SetupCompleted, "Kurulum tamamlandı", "Uygulamanın kurulum sihirbazı bitince; Web Sitesi AI Asistanı'nda asistan ilk kez açılınca. Her uygulama için bir kez gider.",
                "{{AppName}} kurulumu tamamlandı", "{{AppName}} kullanıma hazır",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{AppName}} kurulumu tamamlandı, uygulamayı hemen kullanabilirsiniz.

                Bundan sonrası için:
                - Seçimlerinizi istediğiniz zaman uygulamanın Ayarlar ekranından değiştirebilirsiniz.
                - Takıldığınız ekranda Eğitim düğmesi ekranı adım adım anlatır.
                """,
                "Uygulamaları Aç", AppsUrl, MailVariables.AppName),

            Account(MailTemplateCodes.AutomationCreated, "Otomasyon kuruldu", "Otomasyonlar uygulamasında yeni otomasyon kurulunca. Var olan otomasyon düzenlenince gitmez.",
                "Otomasyonunuz kuruldu: {{AutomationName}}", "Otomasyonunuz kuruldu",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için yeni bir otomasyon kuruldu.

                | Otomasyon | {{AutomationName}}
                | Olay | {{AutomationTrigger}}
                | Koşul | {{AutomationSummary}}
                | Durum | {{AutomationStatus}}

                Otomasyon açıkken bu olay gerçekleştiğinde bildirim alırsınız; yakalanan olaylar Otomasyonlar ekranında da listelenir.
                """,
                "Otomasyonları Aç", AutomationsUrl,
                MailVariables.AutomationName, MailVariables.AutomationTrigger, MailVariables.AutomationSummary, MailVariables.AutomationStatus),

            Account(MailTemplateCodes.AppNotification, "Uygulama bildirimi", "Şirket, uygulamanın Ayarlar → Bildirimler bölümünde bir bildirimin mailini açtıysa, bildirimle birlikte. Düğme bildirimin kaydını açar; buradaki adres kullanılmaz.",
                "{{NotificationTitle}}", "{{NotificationTitle}}",
                """
                Merhaba {{UserName}},

                {{NotificationText}}

                Bu maili {{CompanyName}} için açık olduğundan aldınız. {{AppName}} uygulamasının Ayarlar ekranındaki Bildirimler bölümünden kapatılabilir.
                """,
                "Ayrıntıyı Aç", AppsUrl, MailVariables.NotificationTitle, MailVariables.NotificationText, MailVariables.AppName),

            Account(MailTemplateCodes.TrialStarted, "Deneme süresi başladı", "Sistem Yöneticisi deneme verince. Yeni üyeye denemesi Hoş geldiniz mailinde yazılır.",
                "BGZHUB deneme süreniz başladı", "Deneme süreniz başladı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için deneme süreniz açıldı. Bütün uygulamaları {{EndDate}} tarihine kadar ücretsiz kullanabilirsiniz.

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

                {{CompanyName}} deneme süresi {{EndDate}} tarihinde sona eriyor. Ara vermeden devam etmek için kullandığınız uygulamaların lisansını şimdiden alabilirsiniz.

                Ayarlarınız ve bağlantılarınız olduğu gibi kalır.
                """,
                "Lisansları Gör", SubscriptionUrl, MailVariables.PlanName, MailVariables.EndDate, MailVariables.DaysLeft),

            Account(MailTemplateCodes.SubscriptionStarted, "Lisans başladı", "Lisans verilince ya da satın alınınca.",
                "{{PlanName}} lisansınız başladı", "Lisansınız başladı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} lisansı açıldı, hemen kullanabilirsiniz.

                | Lisans | {{PlanName}}
                | Başlangıç | {{StartDate}}
                | Bitiş | {{EndDate}}
                """,
                "Aboneliğimi Aç", SubscriptionUrl, MailVariables.PlanName, MailVariables.StartDate, MailVariables.EndDate),

            Account(MailTemplateCodes.SubscriptionChanged, "Lisans değişti", "Süresi devam eden lisanslar yeni alınan lisansla birleşince (örn. Hepsi Birlikte alınınca).",
                "Lisansınız değişti: {{PlanName}}", "Lisansınız değişti",
                """
                Merhaba {{UserName}},

                {{CompanyName}} artık {{PlanName}} lisansını kullanıyor. Önceki lisansın kalan günleri yeni süreye eklendi.

                | Önceki lisans | {{PreviousPlanName}}
                | Yeni lisans | {{PlanName}}
                | Bitiş | {{EndDate}}
                """,
                "Aboneliğimi Aç", SubscriptionUrl,
                MailVariables.PlanName, MailVariables.PreviousPlanName, MailVariables.StartDate, MailVariables.EndDate),

            Account(MailTemplateCodes.SubscriptionRenewed, "Lisans uzadı", "Aynı lisansın süresi uzayınca.",
                "Lisansınız {{EndDate}} tarihine kadar uzadı", "Lisansınız uzadı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} lisansının süresi uzatıldı.

                | Lisans | {{PlanName}}
                | Yeni bitiş | {{EndDate}}
                """,
                "Aboneliğimi Aç", SubscriptionUrl, MailVariables.PlanName, MailVariables.StartDate, MailVariables.EndDate),

            Account(MailTemplateCodes.SubscriptionExpiring, "Lisans bitiyor", "Ücretli lisansın bitişine az kala (abonelik hatırlatma servisi açıksa).",
                "{{PlanName}} lisansınız {{DaysLeft}} gün içinde bitiyor", "Lisansınız {{DaysLeft}} gün içinde bitiyor",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} lisansının süresi {{EndDate}} tarihinde doluyor. Kartınızdan otomatik ödeme alınmaz; devam etmek için süreyi uzatmanız gerekir.

                Şimdi uzatırsanız kalan günleriniz yanmaz, yeni süre bitiş tarihine eklenir.
                """,
                "Süreyi Uzat", SubscriptionUrl, MailVariables.PlanName, MailVariables.EndDate, MailVariables.DaysLeft),

            Account(MailTemplateCodes.SubscriptionExpired, "Lisans süresi doldu", "Deneme ya da lisans süresi dolunca (abonelik hatırlatma servisi açıksa).",
                "{{PlanName}} lisansınızın süresi doldu", "Lisansınızın süresi doldu",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} lisansının süresi {{EndDate}} tarihinde doldu. Kullanmaya devam etmek için lisansınızı yenileyin.

                Yenilenmezse kısa bir ek sürenin sonunda bu lisanstaki uygulamaların yapay zekâsı, SMS gönderimi ve otomatik işleri durur. Diğer lisanslarınız etkilenmez. AI krediniz silinmez; lisansı yenileyince kaldığı yerden kullanırsınız.
                """,
                "Lisansı Yenile", SubscriptionUrl, MailVariables.PlanName, MailVariables.EndDate),

            Account(MailTemplateCodes.SubscriptionCancelled, "Lisans iptal edildi", "Lisans iptal edilince.",
                "{{PlanName}} lisansınız iptal edildi", "Lisansınız iptal edildi",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} lisansı {{CancelDate}} tarihinde iptal edildi. AI krediniz silinmez.

                Yeniden başlamak isterseniz lisansınızı istediğiniz zaman alabilirsiniz.
                """,
                "Lisansları Gör", SubscriptionUrl, MailVariables.PlanName, MailVariables.CancelDate),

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
                "Ödemelerimi Gör", PaymentsUrl,
                MailVariables.PaymentDescription, MailVariables.PaymentAmount, MailVariables.PaymentMethod, MailVariables.PaymentDate),

            Account(MailTemplateCodes.PaymentFailed, "Ödeme alınamadı", "Kartla ödeme tamamlanamayınca (günde en çok bir kez).",
                "Ödemeniz tamamlanamadı", "Ödemeniz tamamlanamadı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için başlattığınız ödeme tamamlanamadı. Bu ödemeyle alınacak lisans ya da kredi hesabınıza tanımlanmadı.

                | Ödeme | {{PaymentDescription}}
                | Tutar (KDV dahil) | {{PaymentAmount}}
                | Neden | {{FailureReason}}

                Kart bilgilerinizi kontrol edip yeniden deneyebilir ya da başka bir kart kullanabilirsiniz. Sorun sürerse bankanızla görüşün.
                """,
                "Yeniden Dene", SubscriptionUrl,
                MailVariables.PaymentDescription, MailVariables.PaymentAmount, MailVariables.FailureReason),

            Account(MailTemplateCodes.BankTransferRejected, "Havale onaylanmadı", "Sistem Yöneticisi müşterinin havale bildirimini reddedince.",
                "Havale bildiriminiz onaylanmadı", "Havale bildiriminiz onaylanmadı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için bildirdiğiniz havale onaylanmadı. Bu ödemeyle alınacak lisans ya da kredi hesabınıza tanımlanmadı.

                | Ödeme | {{PaymentDescription}}
                | Tutar (KDV dahil) | {{PaymentAmount}}
                | Neden | {{FailureReason}}

                Havaleyi gönderdiyseniz dekontunuzla birlikte bizimle iletişime geçin; kontrol edip ödemenizi tanımlayalım.
                """,
                "Abonelik ve Kredi", SubscriptionUrl,
                MailVariables.PaymentDescription, MailVariables.PaymentAmount, MailVariables.FailureReason),

            Account(MailTemplateCodes.AutoRenewNotice, "Otomatik yenileme yaklaşıyor",
                "Otomatik yenilemesi açık lisansın karttan çekiminden birkaç gün önce (dönemde bir kez).",
                "{{PlanName}} lisansınız {{ChargeDate}} tarihinde yenilenecek", "Lisansınız otomatik yenilenecek",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} lisansının süresi {{EndDate}} tarihinde doluyor. Otomatik yenileme açık olduğu için {{ChargeDate}} tarihinde kayıtlı kartınızdan ödeme alınacak ve lisansınız bir dönem uzayacak.

                | Kart | **** {{CardLast4}}
                | Yaklaşık tutar (KDV dahil) | {{PaymentAmount}}

                Tutar, lisansın o günkü fiyatı ve döviz kuruyla hesaplanır; küçük farklar olabilir. Yenilenmesini istemiyorsanız Abonelik ve Kredi ekranından otomatik yenilemeyi kapatabilirsiniz.
                """,
                "Otomatik Yenilemeyi Yönet", SubscriptionUrl,
                MailVariables.PlanName, MailVariables.EndDate, MailVariables.ChargeDate, MailVariables.PaymentAmount, MailVariables.CardLast4),

            Account(MailTemplateCodes.AutoRenewFailed, "Otomatik yenileme ödemesi alınamadı",
                "Kayıtlı karttan otomatik yenileme ödemesi reddedilince; yeniden denenecekse.",
                "Lisans yenileme ödemeniz alınamadı", "Yenileme ödemeniz alınamadı",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için otomatik yenileme ödemesini kayıtlı kartınızdan alamadık.

                | Ödeme | {{PaymentDescription}}
                | Tutar (KDV dahil) | {{PaymentAmount}}
                | Neden | {{FailureReason}}

                Lisansınızın bitişine ({{EndDate}}) kadar her gün bir kez yeniden deneyeceğiz. Kartınızın limitini kontrol edin; isterseniz lisansınızı Abonelik ve Kredi ekranından başka bir kartla hemen yenileyebilirsiniz.
                """,
                "Abonelik ve Kredi", SubscriptionUrl,
                MailVariables.PaymentDescription, MailVariables.PaymentAmount, MailVariables.FailureReason, MailVariables.EndDate),

            Account(MailTemplateCodes.AutoRenewStopped, "Otomatik yenileme durdu",
                "Otomatik yenileme kapanınca: ödeme alınamadı, kayıtlı kart yok ya da lisans artık yenilenemiyor.",
                "{{PlanName}} lisansınızın otomatik yenilemesi durdu", "Otomatik yenileme durdu",
                """
                Merhaba {{UserName}},

                {{CompanyName}} için {{PlanName}} lisansının otomatik yenilemesi durdu.

                | Neden | {{FailureReason}}
                | Lisansın bitişi | {{EndDate}}

                Lisansınız bitiş tarihine kadar açık kalır. Kullanmaya devam etmek için Abonelik ve Kredi ekranından yenileyin; otomatik yenilemeyi kartınızı yeniden kaydederek açabilirsiniz.
                """,
                "Lisansı Yenile", SubscriptionUrl,
                MailVariables.PlanName, MailVariables.EndDate, MailVariables.FailureReason),

            Account(MailTemplateCodes.AiCreditLoaded, "AI kredisi yüklendi", "Kredi satın alınınca ya da Sistem Yöneticisi kredi ekleyince.",
                "{{LoadedCredits}} AI kredisi hesabınıza yüklendi", "AI krediniz yüklendi",
                """
                Merhaba {{UserName}},

                {{CompanyName}} hesabına AI kredisi yüklendi, hemen kullanabilirsiniz.

                | Yüklenen kredi | {{LoadedCredits}}
                | Toplam krediniz | {{RemainingCredits}}

                Krediniz ay sonunda silinmez; kullandıkça azalır.
                """,
                "Kredimi Gör", CreditUrl, MailVariables.LoadedCredits, MailVariables.RemainingCredits),

            Account(MailTemplateCodes.AiCreditLow, "AI kredisi azalıyor", "AI kredisi, Kredi Ayarları'ndaki uyarı yüzdesine inince.",
                "AI krediniz azalıyor", "AI krediniz azalıyor",
                """
                Merhaba {{UserName}},

                {{CompanyName}} hesabında **{{RemainingCredits}} kredi** kaldı. Kredi bitince yapay zekâ cevap vermeyi durdurur.

                Kesinti yaşamamak için şimdiden kredi yükleyebilirsiniz. Krediniz ay sonunda silinmez, kullanmadığınız kredi sonraki aya geçer.
                """,
                "Kredi Yükle", CreditUrl, MailVariables.RemainingCredits),

            Account(MailTemplateCodes.AiCreditExhausted, "AI kredisi bitti", "AI kredisi bitince.",
                "AI krediniz bitti", "AI krediniz bitti",
                """
                Merhaba {{UserName}},

                {{CompanyName}} hesabındaki AI kredisi bitti; yapay zekâ şu an cevap vermiyor. Kredi yükleyince hemen yeniden çalışır.
                """,
                "Kredi Yükle", CreditUrl),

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
                | Koşul | [hangi lisanslarda geçerli]
                """,
                "Lisansları Gör", SubscriptionUrl),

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
