/*!
 * Site sohbeti (Storefront) widget'ı.
 *
 * Kurulum (e-ticaret sitesine, </body> öncesine):
 *   <script src="https://<api adresi>/storefront/widget.js" data-key="<widget anahtarı>" async></script>
 * İsteğe bağlı data-api="https://<api adresi>": verilmezse script'in yüklendiği adres kullanılır.
 * Panelin önizlemesi data-preview ekler ve sayfadan çıkarken window.__bgzStorefrontChat.destroy() çağırır.
 *
 * - Bağımlılığı yoktur. Görünüm Shadow DOM içinde çizilir; sitenin stilleri widget'ı, widget'ın stilleri siteyi etkilemez.
 * - Sunucudan gelen metin her zaman metin olarak basılır (innerHTML yalnız sabit SVG simgeleri ve stil için kullanılır).
 * - Uçlar: POST {api}/storefront-chat/config | session | resume-cart | phone | message | action | history | typing | rate | feedback | click | site-order | page-tools | size-advice | delivery-estimate. Fiyat istekte gönderilmez; sunucu canlı okur.
 * - Widget ayarında "sohbetten önce telefon" açıksa (session cevabında isPhoneRequired) yazma alanı kapalı kalır; ziyaretçi
 *   ad soyadını (tek kutu) ve cep telefonunu girince (phone) açılır. Sunucu telefonsuz mesajı / kart işlemini STOREFRONT_129 ile reddeder; widget o
 *   durumda telefon kartını yeniden gösterir. Numara sitedeki üyelerde arka planda aranır (phone isteği beklemez); kayıtlı bir
 *   üyeninse sonuç yoklamada gelir (history cevabında isRecognized) ve bilgi mesajı o zaman gösterilir. Siparişte kayıtlı
 *   iletişim bilgileri (customer_form kartında saved; use_saved_customer) ve kayıtlı adres (saved_addresses) önerilir;
 *   ziyaretçi isterse yenisini girer. Telefon doğrulanmadığı için üyenin bilgileri sunucudan maskeli gelir.
 * - Telefon ilk cevaptan sonra isteniyorsa (session, message ve action cevabında isPhoneAsked) aynı form cevabın altında durur,
 *   yazma alanı açık kalır; "Şimdi değil" denince o sohbette bir daha çıkmaz (offerPhone). Telefon gerektiren düğme (yetkiliye
 *   bildirme) STOREFRONT_129 dönerse form orada istenir ve kaydedilince işlem kendiliğinden yinelenir. Formlar PHONE_GATES'tedir.
 * - KVKK: ayarda aydınlatma metni adresi varsa (config.privacyNoticeUrl) ad / telefon istenen formlarda (başlangıç kartı,
 *   siparişteki iletişim bilgileri) bağlantısı gösterilir (privacyNotice); yeni sekmede açılır. Mağaza onay istiyorsa
 *   (config.isPrivacyConsentRequired) bağlantı işaretsiz gelen zorunlu onay kutusunda durur; işaretlenmeden form gönderilmez
 *   (checkPrivacyConsent). Onay o sohbet için tarayıcıda hatırlanır, sonraki formlarda yeniden sorulmaz; sunucuya gitmez.
 * - Yarım kalan sepet: mağaza açtıysa (config.asksAdvertSms) telefon istenen formlarda kampanya ve hatırlatma SMS'i izni
 *   sorulur (işaretsiz gelir). İzin verene giden SMS'teki adres "?bgz_cart=<kod>" taşır: widget kodu okuyup adresten siler,
 *   sohbeti açar ve sepeti sunucudan ister (resume-cart). Başka cihazda yalnız ürünler yeni sohbetin sepetine gelir. Sepet
 *   kartının altındaki "Hatırlatma SMS'i istemiyorum" izni geri alır (stop_cart_reminders).
 * - Kombin ve birlikte alınanlar: mağaza açtıysa "Sepetinize eklendi" kartı sunucudan gelen ürünleri (card.suggestions)
 *   altında gösterir (suggestions); başlığı card.isCombination belirler. Tek seçenekli ürün "Ekle" ile sepete girer, beden /
 *   renk seçilecekse ürün detayı açılır.
 * - Kupon: mağazanın izin verdiği kupon "coupon" kartıyla gelir (couponCard); kime verileceğine sunucu karar verir. Kod
 *   kopyalanır; sohbetten verilen siparişte indirim özette kendiliğinden düşülür (discountTotal), düşülemediyse nedeni yazar
 *   (couponNote).
 * - Müşteri temsilcisi panelden yazabilir: oturum açıldıktan sonra yeni mesajlar history (after) ile yoklanır (sohbet
 *   açıkken 5, kapalıyken 20 sn'de bir; sekme arka plandayken yoklanmaz). Kapalıyken gelen mesaj düğmede sayı gösterir.
 * - Görüldü bilgisi: sohbet ekranda açıkken görünen son cevabın tarihi yoklamayla birlikte gider (history readUntil); panelde
 *   o tarihe kadarki cevaplar "Görüldü" olur. Pencere kapalıyken, "Mesajlar" ekranındayken ya da ürün detayı sohbeti
 *   örterken bildirilmez.
 * - Oturum token'ı tarayıcıda (localStorage) anahtar başına saklanır; görünüm ayarı 10 dakika önbellekte tutulur.
 * - "Mesajlar" ekranı: ziyaretçinin bu tarayıcıdaki sohbetleri (localStorage chats: token, başlık, son mesaj, okunmamış).
 *   Liste yalnız tarayıcıdadır; sunucudan telefona göre sohbet istenmez (telefon doğrulanmamıştır). Listeden silinen
 *   sohbetin mağazadaki kaydı kalır; süresi dolan sohbet listeden kendiliğinden düşer.
 * - "Ürünü İncele" ürün detayını sohbetin içinde alttan açar (galeri, varyant, kategori / marka); "Sitede aç" ürün
 *   sayfasına gider. Mağazada sohbetten sipariş alınamıyorsa (config.canOrder false; örn. ikas) "Sepete ekle" hiç
 *   gösterilmez, ürün kartında ve detayda ana düğme "Sitede aç" olur.
 * - Detay açıkken yazılan mesajla ürünün numarası da gider (message productId): asistan "bunun kumaşı" gibi sorunun
 *   hangi ürün için olduğunu bilir; ürün mesajın altında görünür (viewed_product).
 * - Her mesajla ziyaretçinin bulunduğu sayfanın yolu ve başlığı da gider (message pagePath, pageTitle; alan adı ve sorgu
 *   gitmez): ziyaretçi bir ürün sayfasındayken "bunun bedeni var mı" derse asistan ürünü adresten bilir. Bu ürün (kartta
 *   isPage) ve ürün sayfası olmayan sayfa ("page" kartı) ziyaretçiye gösterilmez, zaten o sayfadadır; temsilci panelde görür.
 * - Stoğu sunucu "Siparişi tamamla"da, özette ve onayda siteden okur; beklerken "Stok kontrol ediliyor…" görünür. Özette
 *   kontrolün saati (stockCheckedDate), sepet ve özet kartında kontrolde değişenler (changes) yazar. Stoğa widget karar vermez.
 * - Sohbet o ziyarette (sekmede) açılmadıysa açma düğmesi hareketlenir; ayarda balon yazısı (launcherText) varsa
 *   launcherDelaySeconds sonra düğmeden balon çıkar. Balon × ile kapatılınca ya da sohbet açılınca o sekmede bir daha çıkmaz.
 * - Sayfaya göre balon: config.pageTeasers (page, text, delaySeconds; yalnız açık olanlar). Ziyaretçi ürün sayfasında ya da
 *   sepette o kadar saniye kalınca balon çıkar (startPageTeasers); o sayfada karşılama balonunun yerine geçer, sayfa türü
 *   başına ziyarette bir kez. Beden önerilebilen üründe "Bedeninizi bulalım mı?" yazar ve Bedenimi Bul'u başlatır, diğerlerinde
 *   sohbeti açar ve balonun yazısı asistanın mesajı olarak durur (prompt); ziyaretçinin ilk mesajıyla balonun sayfası da
 *   gider (message pageTeaser), sunucu yazıyı sohbete işler. Boş sepette ve ödeme adımlarında çıkmaz.
 * - Yönlendirmeler: config.shortcuts (type, label, url, message, isShownInLauncher, isShownInHeader, isShownInChat). isShownInHeader olanlar
 *   sohbetin ve Mesajlar listesinin başlığında simge olarak durur; WhatsApp bağlantısı (wa.me, whatsapp.com) her yerde WhatsApp simgesiyle çıkar.
 *   Fare açma düğmesinin üstüne gelince
 *   (ya da klavyeyle odaklanınca) isShownInLauncher olanlar düğmenin çevresinde yelpaze gibi açılır (sf-fan); düğmeye ve
 *   balona basınca yine sohbet açılır. Dokunmatik ekranda üstüne gelme olmadığından aynı düğmeler balonun altında durur;
 *   config.isTeaserShortcutsEnabled false ise (ayarda kapalı) balonda yalnız yazı vardır.
 *   Yönlendirme ya bir sayfa açar (order_tracking: sipariş takip, link) ya da sohbeti açıp hazır soruyu sorar (message;
 *   telefon bekleniyorsa girildikten sonra). isShownInChat olanlar (alanı olmayan eski ayarda hepsi) yeni sohbetin başında da
 *   durur. Asistanın yönlendirmesi mesajda "link" kartı olarak gelir.
 * - Tıklama verileri: sohbet düğmesine, balona, yönlendirmelere, ürün düğmelerine ve alttaki "Powered by" bağlantısına her tıklama sunucuya bildirilir (click, trackClick); panelde
 *   kaç kişinin nereye tıkladığı görünür. Kişi, tarayıcıda üretilen rastgele değerle (localStorage visitor) ayırt edilir;
 *   ad / telefon gönderilmez. Sayfa değişince kendiliğinden açılan sohbet ve panelin önizlemesi sayılmaz.
 * - Sohbetten gelen satış: ziyaretçi sohbete yazınca, sohbetten sepet işlemi yapınca ya da SMS'teki sepet bağlantısıyla gelince
 *   sohbetin token'ı 30 gün tarayıcıda kalır (localStorage touch; son sohbet geçerlidir). Sohbetteki site bağlantılarına sohbet
 *   kodu eklenir (bgz_chat = token'ın SHA-256 özeti, sunucudaki TokenHash; sohbeti açmaya yaramaz): bağlantı başka tarayıcıda
 *   açılırsa (Instagram'ın içinden Safari'ye geçmek gibi) kod orada saklanır (tagLink, readChatParam).
 *   Sonraki sayfalarda sitenin satın alma bilgisi (dataLayer "purchase", watchPurchase) 30 sn aranır;
 *   bulununca sipariş numarası ve tutarı bildirilir (site-order, cevap beklenmez). Aynı sipariş bir kez gider (localStorage orders).
 *   Sohbet açık olmasa da, düğme gizliyken de çalışır; önizlemede çalışmaz. Tutarı sunucu sitenin sipariş bildirimiyle düzeltir.
 * - Sayfa penceresi: isPopup olan yönlendirme yeni sekme yerine sitenin üstünde açılan pencerede (iframe) gösterilir
 *   (openPage); asistanın metnindeki aynı adres de orada açılır. Ctrl / Shift + tık ve "Yeni sekmede aç" yine sekme açar.
 *   Mağazanın kendi sayfası pencerede açılınca widget orada ikinci kez yüklenmez. Sayfanın iframe'e izin verip vermediği
 *   tarayıcıdan anlaşılamaz (X-Frame-Options); bu yüzden "Yeni sekmede aç" hep görünür.
 * - Açma düğmesi sitenin kendi sabit düğmelerinin (WhatsApp, yukarı çık, çerez çubuğu, alt menü) üstüne binmez: duracağı
 *   alan düzenli ölçülür, doluysa düğme engelin üstüne kayar, engel kalkınca yerine iner (placeLauncher).
 * - Düğmenin biçimi: config.launcherStyle "bar" ise yuvarlak düğme yerine sohbetin başlığını taşıyan çubuk çizilir (sf-bar);
 *   balon ve yönlendirmeler çubuğun üstünde açılır. "logo" ise yuvarlak düğmede mağazanın logosu (config.logoUrl) durur,
 *   köşesinde "AI" etiketi; logo yoksa ya da açılamazsa yuvarlak düğmedir. Diğer her değer yuvarlak düğmedir.
 * - Temalar: config.themeCode (classic / boutique / soft / dark / glass; bilinmeyen değer classic) pencerenin hazır görünümünü seçer.
 *   Renk yine accentColor'dan gelir; koyu temada okunmayan renk açılır. Cam (glass) temasında sunucu açılış için mağazanın
 *   birkaç ürününü gönderir (config.featuredProducts): yeni sohbetin başında fotoğraf kartı olarak durur, basınca ürün sorulur.
 * - Logo ve alt yazı: config.logoUrl varsa asistanın simgesi yerine logo durur (avatar); görsel açılamazsa simgeye dönülür.
 *   Başlığın altında config.subtitle, boşsa DEFAULT_SUBTITLE yazar. Butik temada ikisi yalnız mağaza yazdıysa görünür.
 * - "Powered by": sohbetin ve "Mesajlar" ekranının altında config.poweredByUrl'e giden bağlantı durur, yazısı adresin alan adıdır
 *   (www'siz). config.isPoweredByEnabled false ise (ayarda kapalı) gösterilmez; adres yoksa DEFAULT_POWERED_BY_URL.
 * - Masaüstünde başlıktaki düğmeyle tam ekrana geçilir (sekmede hatırlanır, sohbet kapanınca normale döner);
 *   telefonda sohbet zaten tam ekrandır.
 * - Mesai saatleri pencerede sürekli yazmaz ("şu an mesai dışı" yazısı sohbetin kapalı olduğunu düşündürüyordu): ziyaretçi
 *   sorunca asistan söyler. Sohbeti temsilci devraldıysa mesai dışında yazılan mesaja sunucu mesai bilgisiyle cevap verir
 *   (role: operator).
 * - Test modu (config.isTestMode): sohbet sitede yayınlanmaz. Sitenin ziyaretçisine hiçbir şey çizilmez (sohbet düğmesi, balonlar,
 *   ürün sayfası düğmeleri; o sekmede sohbet açılmış olsa da); sunucu da test bayrağı taşımayan isteği reddeder. Bayrağı panelin
 *   önizlemesi ve adresi ?bgz_test=1 ile açılan tarayıcı taşır (TEST_PARAM; tarayıcıda hatırlanır, ?bgz_test=0 siler, parametre
 *   adresten silinir): istekler adreste test=1 ile gider (apiUrl). Önbellekteki ayar bayrak değişince yeniden okunur.
 * - Görünme saatleri: config.isVisible false ise düğme hiç çizilmez; visibilityChangesInSeconds dolunca ayar yeniden okunur
 *   ve düğme sayfa yenilenmeden görünür / kaybolur (applyVisibility). Sohbeti o sekmede açmış ziyaretçide ve panelin
 *   önizlemesinde saatler uygulanmaz: başlamış konuşma ya da sipariş yarıda kesilmesin.
 * - Fotoğraf: config.canSendPhoto açıksa (mağaza kapatmadıysa ve resimle arama çalışıyorsa) yazma alanında fotoğraf düğmesi çıkar.
 *   Seçilen görsel tarayıcıda küçültülüp JPEG'e çevrilir (dosyadaki konum vb. bilgiler gitmez) ve mesajla birlikte
 *   gönderilir (message photo: base64); yazı zorunlu değildir. Sunucu fotoğrafa benzeyen ürünleri arar; fotoğraf
 *   mesajda "photo" kartı olarak görünür.
 * - Puanlama (config.isRatingEnabled kapalıysa hiç yoktur): sohbetin sonunda (siparişi alınınca ya da son cevaptan sonra ziyaretçi 3 dakika yazmayınca) sohbetin altında
 *   1-5 yıldız + isteğe bağlı yorum kartı çıkar (rate); başlıktaki yıldızla her zaman açılabilir. Kart mesaj değildir,
 *   kaydedilmez: ziyaretçi yazmaya devam edince kalkar. Kapatılırsa o sohbette kendiliğinden bir daha çıkmaz. Sohbet başına
 *   tek puan vardır (session cevabında rating); yeniden verilirse öncekinin yerine geçer.
 * - Cevap değerlendirme (config.isFeedbackEnabled kapalıysa hiç yoktur): asistanın her cevabının altında Yeterli / Yetersiz düğmeleri durur (feedback, mesajda isLiked); seçili
 *   düğmeye yeniden basınca değerlendirme kalkar. Açılış mesajında ve düğme işleminin sonucunda (sepet, sipariş adımı) yoktur.
 * - Temsilcinin dosyası "attachment" kartı olarak gelir (kind: image / video / document): fotoğraf ve video sohbette görünür,
 *   belge yeni sekmede açılır. Temsilci bir mesajı alıntıladıysa (mesajda replyTo) alıntı cevabın üstünde durur, dokununca o
 *   mesaja kaydırılır.
 * - Sesli mesaj: config.canSendVoice açıksa (mağaza kapatmadıysa ve sunucuda yazıya dökme varsa) ve tarayıcı kayıt yapabiliyorsa yazma alanı boşken
 *   gönder düğmesinin yerinde mikrofon durur. Kayıt en çok config.maxVoiceSeconds sürer ve gönderilene kadar tarayıcıda kalır
 *   (message voice: base64, voiceSeconds). Asistan yazıya dökülmüş metni okur; sohbette yalnız çalar görünür ("voice" kartı).
 * - Tepki: ziyaretçi temsilcinin mesajına emoji bırakır (reaction); temsilcinin ziyaretçi mesajına bıraktığı emoji ve
 *   düzenlediği metin yoklama cevabındaki recent.changes ile gelir, mesaj yerinde yeniden çizilir (applyChanges).
 * - Yazı biçimi: *kalın*, _italik_, ~üstü çizili~ (asistan metninde **kalın** da) ve bağlantılar (formatText). Temsilcinin
 *   mesajındaki ilk bağlantının önizlemesi mesaj ekrana gelince sunucudan istenir (link-preview); tarayıcı o adrese gitmez.
 * - "location", "contact" ve "sticker" kartları: bağlanan kanallardan gelen konum, kişi kartı ve çıkartma.
 * - Yazıyor bilgisi: temsilci yazarken yoklama cevabında isOperatorTyping gelir (en geç 5 sn'de görünür). Ziyaretçi yazarken
 *   en sık 4 sn'de bir typing gönderilir; yazdığı metin gitmez.
 * - Kartla ödeme: ödeme yöntemi olarak kart seçilince "site_checkout" kartı gelir; widget sohbetteki ürünleri ziyaretçinin sitedeki
 *   sepetine ekler (üye girişi yaptıysa üyeliğindeki sepete) ve sitenin kendi ödeme sayfasını açar (startSiteCheckout). Sipariş orada
 *   verilir; kart bilgisi sohbete girilmez, sonuç sohbete yazılmaz. Sitenin sepeti platforma göre SITE_CARTS'ta tanımlıdır.
 * - Sitenin sepeti: "Sepete ekle"ye basılınca ürün ziyaretçinin sitedeki sepetine de girer (üye girişi gerekmez); adet azalınca, ürün
 *   çıkınca ya da sipariş sohbette verilince oradan da düşer. Sunucu işlemden sonra sohbetteki sepetin son hâlini gönderir
 *   (siteCart), syncSiteCart sitedekini ona göre düzeltir. Yalnız sohbetin eklediği adet geri alınır, müşterinin sitede kendi
 *   eklediğine dokunulmaz. Site kabul etmezse sohbetteki sepet yine geçerlidir.
 * - Beden önerisi: asistan boy ve kiloyu bilmiyorsa "size_form" kartını gösterir; form (recommend_size) AI çağırmadan "size_result"
 *   kartını getirir. Bedeni sunucu hesaplar; kartta neden, güven düzeyi ve o bedenin "Sepete ekle" seçenekleri vardır.
 * - Tahmini görsel: mağaza açtıysa asistan "try_on_form" kartını gösterir. Form ziyaretçinin boydan fotoğrafını ister: sohbete
 *   gönderdiği son fotoğraf (photoUrl) seçili gelir, formdan başka fotoğraf seçilebilir (photo, base64; sunucu onu sohbete
 *   ziyaretçinin mesajı olarak yazar ve yanıtta döner). Görsel fotoğrafında, yalnız giysi değiştirilerek hazırlanır (usePhoto, yalnız
 *   beden sorulur). Mağaza fotoğrafı zorunlu tutmadıysa (photoRequired false) "Fotoğrafsız, ölçülerime göre bir model üzerinde"
 *   seçilebilir: boy, kilo, beden ve vücut yapısı sorulur; fotoğrafa uygulanmayan üründe (allowsPhoto false) yalnız bu vardır.
 *   Form (create_try_on) işi sıraya alır ve "try_on_image"
 *   kartını status: pending ile getirir; görsel arka planda hazırlanınca aynı jobId'li kart (ready / failed) yeni mesajla yoklamada
 *   gelir ve bekleyen kartın yazısı değişir. expiresAt'e kadar gelmezse oluşturulamadı sayılır.
 * - Ürün sayfasındaki düğmeler: config.hasPageTools açıksa sitenin ürün sayfasında, beden seçeneklerinin altına o üründe
 *   kullanılabilen her araç için ayrı düğme yan yana konur (startPageTools; PAGE_TOOLS: "Bedenimi Bul", "Gelince Haber Ver",
 *   "Ne Zaman Gelir?", "Kombinini Gör", "Üzerimde Gör"); sığmayan alt satıra geçer. Araçları sunucu söyler (page-tools; mağaza her
 *   aracın düğmesini ayrı açıp kapatır); "Gelince Haber Ver" yalnız sayfada tükenen seçenek varsa, hepsi tükendiyse ilk sırada çıkar. Sayfanın ürünü, stoğu ve düğmenin yeri platforma göre PRODUCT_PAGES'ta
 *   tanımlıdır; tanınmayan sayfada düğme çıkmaz. Düğme sohbeti açar ve aracın formunu sohbete getirir (askTool: aracın işlemi,
 *   isProductPage). Mağaza aracı müşteriyi sohbete aktarmıyorsa (config.isSizeFinderInChat, isDeliveryEstimateInChat,
 *   isStockAlertInChat, isCombineInChat, isTryOnInChat kapalı) aracın formu ve sonucu sayfadaki küçük penceredir (PAGE_TOOLS.openWindow:
 *   size-advice / delivery-estimate / stock-alert / combination / try-on), sohbete bir şey yazılmaz; pencerede sepete eklenmez, ürün
 *   sitede açılır. Hazırlanan görseli pencere yoklayarak alır. Ad soyad ve telefon alınmadan form gelmez: mağazanın telefon ayarı
 *   ne olursa olsun istenir (mağaza her araçta kapatabilir: sunucu sormaz, form doğrudan gelir; pencerede oturum ilk gönderimde
 *   açılır). İstek ve sonuç
 *   sohbette kalır; ziyaretçi sorusuna oradan devam eder. Düğme sohbet düğmesiyle birlikte görünür / gizlenir.
 * - Gelince haber ver: asistan stokta olmayan ürün için "stock_alert" kartını gösterir; ziyaretçi bedeni seçip düğmeye basınca
 *   (create_stock_alert) ürün yeniden satışa girdiğinde haber gider. Yolu mağazanın ayarıdır (card.channel): sms (numarasına
 *   SMS; numara sohbetin başında girildiyse kartta maskeli yazar, girilmediyse kartta istenir), email (kartta e-posta adresi
 *   istenir) ya da both (ziyaretçi kartta "SMS ile" / "E-postayla" seçer). Kaydedilen istek aynı kartla (isRegistered; e-postayla
 *   kaydedildiyse maskedEmail) onaylanır.
 * - Fiyatı düşünce haber ver: aynı düzendeki "price_alert" kartı (create_price_alert); ürünün güncel fiyatını gösterir, fiyat
 *   düşünce aynı yolla haber gider.
 * - Sipariş durumu: ayarda açıksa siparişini soran ziyaretçiye "order_lookup" kartı gelir; düğmesi telefonuna SMS kodu
 *   gönderir (request_order_code), kod "order_code" kartına girilir (verify_order_code), siparişler "order_status" kartında
 *   gösterilir. Yalnız doğrulanan numaranın siparişleri döner; kartta ad, adres ve telefon yoktur. Mağaza telefonla doğrulamayı
 *   açtıysa (verifyMethod: phone / both) ziyaretçi sipariş numarasını ve siparişteki telefonu yazar (verify_order_phone, SMS
 *   gitmez); "both"ta kartın altındaki bağlantıyla iki yol arasında geçilir, isPhoneFirst kart telefon formuyla açılır.
 * - Sipariş iptali: mağaza açtıysa iptal edilebilen siparişin altında (cancelMode) "Siparişi iptal et" ya da "İptal talebi
 *   gönder" düğmesi çıkar; kartın içinde onay istenir, sonra cancel_order gider. Numara uzun süre önce doğrulandıysa sunucu yeni
 *   kod ister ("order_code" kartı). isCancel kartların yazısını iptale göre değiştirir.
 * - İade / değişim: mağaza açtıysa iade edilebilen siparişin altında (canReturn) düğme çıkar; yazısı (returnLabel) mağazanın
 *   açtığına göredir ("İade talebi", "Değişim talebi", "İade / değişim talebi"). Düğme start_return gönderir ve "return_form"
 *   kartı açılır (başlığı title): ürünler, nedenleri ve fotoğrafları, sonra ne istendiği seçilir; işlemler yalnız açık türdendir. Değişimde
 *   yerine istenebilecek beden / renkler sunucudan istenir (return-variants). Gönderilince (create_return) talep numarası ve
 *   kargo bilgisi "return_result" kartında gelir. IBAN ve fotoğraflar sohbete yazılmaz, yalnız talebe gider.
 * - Yetkiliye bildirme: asistan çözemediği konuda "operator_request" kartıyla sorar; "Evet, bildir" (request_operator)
 *   mağazanın yetkilisine bildirim gönderir, aynı kart (isSent) onay olarak döner ve cevap bu sohbete yazılır. "Hayır" yalnız
 *   kartı kaldırır, sunucuya gitmez.
 * - Talep toplama: teklif, demo ya da görüşme isteyen ziyaretçiye asistan "lead_form" kartını gösterir (konusu asistandan gelir);
 *   gönderilince (create_lead) aynı kart (isSent) onay olarak döner. Form başka mesaj yazılınca kapanmaz, yenisi gelince ya da
 *   gönderilince kalkar. Yazılanlar sohbete değil talebe gider.
 * - Ürünsüz site: config.hasProducts false ise (hizmet / yazılım sitesi, ürünleri okunamayan site) tanıtım ve fotoğraf yazıları
 *   üründen söz etmez.
 * - Engelleme: mağaza ziyaretçiyi ya da yazdığı numarayı engellediyse (session / phone / history cevabında isBlocked, mesajda
 *   STOREFRONT_143) yazma alanı kapanır; geçmiş mesajlar görünmeye devam eder.
 * - PDF (örn. havale dekontu): aynı düğmeyle seçilir (message document: base64, documentName), "attachment" kartı olarak görünür.
 *   Temsilci panelden açar, asistan içeriğini okumaz.
 * - Sohbete yalnız resim ve PDF gönderilir: tarayıcının resim olarak açamadığı dosyanın adı ve ilk baytları sunucuya sorulur (file).
 *   Dosya bunlardan biri değilse ziyaretçi engellenir (isBlocked); bozuk ya da açılamayan resimde (HEIC) yalnız uyarı çıkar.
 */
(() => {
  'use strict';

  if (window.__bgzStorefrontChat) return;
  /** Widget'ın açtığı sayfa penceresinin adı; aynı sitede gezinirken korunur. */
  const PAGE_FRAME_NAME = 'bgz-storefront-page';
  if (window.name === PAGE_FRAME_NAME && window.parent !== window) return;
  let destroyed = false;
  let host = null;
  let pollTimer = null;
  let teaserTimer = null;
  let pageTimer = null;
  let visibilityTimer = null;
  let purchaseTimer = null;
  /** Sohbetin bağlantılara yazılan kodu (token'ın SHA-256 özeti) ve hangi token için hesaplandığı. */
  let chatCode = null;
  let chatCodeFor = null;
  let stopPlacement = null;
  /** Ürün sayfasındaki düğmeler { node }. */
  let pageButton = null;
  // Panelin önizlemesi sayfadan çıkarken widget'ı kaldırır; sitede çağrılmaz.
  window.__bgzStorefrontChat = {
    destroy() {
      destroyed = true;
      clearTimeout(pollTimer);
      clearTimeout(teaserTimer);
      clearInterval(pageTimer);
      clearTimeout(visibilityTimer);
      clearTimeout(purchaseTimer);
      if (stopPlacement) stopPlacement();
      cancelRecording();
      if (host) host.remove();
      if (pageButton) pageButton.node.remove();
      delete window.__bgzStorefrontChat;
    },
  };

  const script = document.currentScript || document.querySelector('script[data-key][src*="/storefront/widget.js"]');
  const publicKey = ((script && script.getAttribute('data-key')) || '').trim();
  if (!script || !publicKey) {
    console.warn('[Sohbet] Script etiketinde data-key eksik; widget yüklenmedi.');
    return;
  }
  // data-preview: panelin önizlemesi; kaydedilen görünüm hemen görünsün diye ayar önbellekten okunmaz.
  const isPreview = script.hasAttribute('data-preview');
  const apiBase = (script.getAttribute('data-api') || script.src.replace(/\/storefront\/widget\.js(?:[?#].*)?$/i, '')).replace(/\/+$/, '');

  const DEFAULT_ACCENT = '#0b6bcb';
  /** Ayarı taşımayan eski config'de "Powered by" bağlantısının adresi (sunucuda StorefrontCodes.PoweredBy.DefaultUrl). */
  const DEFAULT_POWERED_BY_URL = 'https://bogazicisoft.com/';
  const DEFAULT_THEME = 'classic';
  /** Koyu temanın pencere zemini; vurgu rengi bunun üstünde okunur hâle getirilir. */
  const DARK_SURFACE = '#1c1e23';
  /**
   * Hazır görünümler (config.themeCode). Biçimleri CSS'teki sf-theme-* kurallarındadır. sendIcon: gönder simgesi.
   * hasNewChat: başlıkta "Yeni sohbet" düğmesi. darkSurface: vurgu rengi bu koyu zeminde okunacak kadar açılır.
   */
  const THEMES = {
    classic: { sendIcon: 'send' },
    boutique: { sendIcon: 'up', hasNewChat: true },
    soft: { sendIcon: 'send' },
    dark: { sendIcon: 'send', darkSurface: DARK_SURFACE },
    glass: { sendIcon: 'up' },
  };
  /**
   * Açılış mesajını sunucu gönderir (config.welcomeMessage): mağazanın yazdığı metin ya da asistanın o mağazada
   * yapabildiklerini sayan hazır metin. Bu yalnız mesajı taşımayan ayar içindir (tarayıcıda kalmış eski ayar).
   */
  const DEFAULT_WELCOME = 'Merhaba! Ürünlerimizle ilgili size nasıl yardımcı olabilirim?';
  const DEFAULT_SUBTITLE = 'Çevrimiçi · Hemen yanıt verir';
  const GENERIC_ERROR = 'Bir sorun oluştu; lütfen biraz sonra tekrar deneyin.';
  const CONFIG_TTL_MS = 10 * 60 * 1000;
  /** Görünme saati değişince ayar, açık sayfalar aynı anda istek atmasın diye bu süre içinde rastgele bir anda okunur. */
  const VISIBILITY_SPREAD_MS = 15000;
  const VISIBILITY_RETRY_MS = 60000;
  const MAX_MESSAGE_LENGTH = 1000;
  const MAX_QUANTITY = 99;
  const MOBILE_QUERY = '(max-width: 480px)';
  const SESSION_EXPIRED = 'STOREFRONT_102';
  /** Sepet hatırlatma SMS'indeki adresin sorgu adı (API: StorefrontCartReminderText.QueryName). */
  const CART_PARAM = 'bgz_cart';
  /** Sohbetteki site bağlantılarına eklenen sohbet kodunun sorgu adı (API: StorefrontSiteOrderRequest.ChatCode). */
  const CHAT_PARAM = 'bgz_chat';
  /** Test modundaki sohbeti bu tarayıcıda açan sorgu adı: 1 açar, 0 kapatır (API: StorefrontChatController, istekte test=1). */
  const TEST_PARAM = 'bgz_test';
  /** Temsilci mesajlarının yoklama aralığı: sohbet açıkken / kapalıyken. */
  const POLL_OPEN_MS = 5000;
  const POLL_CLOSED_MS = 20000;
  /** Ekranda yeni görülen cevap varsa yoklama öne alınır (panelde "Görüldü" gecikmesin). */
  const POLL_SEEN_MS = 1000;
  const WIDGET_UNAVAILABLE = 'STOREFRONT_101';
  /** Ayar açık ve oturumda telefon yok: önce cep telefonu girilmeli. */
  const PHONE_REQUIRED = 'STOREFRONT_129';
  /** Fotoğraf kabul edilmedi: 134 mağazada resimle arama kapalı, 135 okunamadı, 136 çok büyük, 137 sohbetin fotoğraf sınırı doldu. */
  const PHOTO_UNAVAILABLE = 'STOREFRONT_134';
  const PHOTO_REJECTED = [PHOTO_UNAVAILABLE, 'STOREFRONT_135', 'STOREFRONT_136', 'STOREFRONT_137'];
  /** Gönderilen fotoğrafın en uzun kenarı (px) ve JPEG kalitesi; arama için yeterli, yükleme küçük kalır. */
  const PHOTO_MAX_SIDE = 1280;
  const PHOTO_QUALITY = 0.85;
  /** Mağaza bu ziyaretçiyi engelledi; yazma alanı kapanır. */
  const VISITOR_BLOCKED = 'STOREFRONT_143';
  /** "Ziyaretçi yazıyor" bilgisi en sık bu aralıkla gönderilir. */
  const TYPING_REPORT_MS = 4000;
  const PHOTO_PREFIX = 'data:image/jpeg;base64,';
  const PHOTO_BUSY_LABEL = 'Fotoğraf inceleniyor…';
  const PHOTO_UNREADABLE = 'Bu görsel açılamadı; JPG ya da PNG bir fotoğraf seçin.';
  const FILE_BLOCKED = 'Bu sohbete yalnız fotoğraf ve PDF gönderilebilir. Sohbetiniz kapatıldı, artık mesaj yazamazsınız.';
  /** Dosyanın türü sunucuda bu kadar ilk baytından anlaşılır; dosyanın kendisi gönderilmez. */
  const FILE_HEAD_BYTES = 12;
  /** Sunucudaki sınırla aynıdır (StorefrontChatOptions.MaxDocumentBytes). */
  const MAX_DOCUMENT_BYTES = 10 * 1024 * 1024;
  /** PDF kabul edilmedi: 266 okunamadı, 267 çok büyük, 268 sohbetin sınırı doldu. */
  const DOCUMENT_REJECTED = ['STOREFRONT_266', 'STOREFRONT_267', 'STOREFRONT_268'];
  const DOCUMENT_BUSY_LABEL = 'PDF gönderiliyor…';
  /** Sesli mesaj: 145 mağazada kapalı, 146-148 kayıt kabul edilmedi (okunamadı, çok uzun, sohbetin sınırı doldu). */
  const VOICE_UNAVAILABLE = 'STOREFRONT_145';
  const VOICE_REJECTED = [VOICE_UNAVAILABLE, 'STOREFRONT_146', 'STOREFRONT_147', 'STOREFRONT_148'];
  /** Tercih sırası: MP4 her tarayıcıda çalınır (iPhone Safari WebM'i açamayabilir). */
  const VOICE_TYPES = ['audio/mp4;codecs=mp4a.40.2', 'audio/mp4', 'audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus'];
  /** Konuşma için yeterli; dosya küçük kalır. */
  const VOICE_BITS_PER_SECOND = 32000;
  const VOICE_MIN_SECONDS = 1;
  const VOICE_DEFAULT_MAX_SECONDS = 120;
  const VOICE_BUSY_LABEL = 'Sesli mesajınız dinleniyor…';
  /** Sunucunun kabul ettiği tepkiler (StorefrontReactions). */
  const REACTIONS = ['👍', '❤️', '😂', '😮', '😢', '🙏'];
  const DEFAULT_PLACEHOLDER = 'Bir şey sorun…';
  const PRODUCT_PLACEHOLDER = 'Bu ürün hakkında sorun…';
  const LOCKED_PLACEHOLDER = 'Önce yukarıdaki formu doldurun';
  const BLOCKED_PLACEHOLDER = 'Bu sohbete mesaj yazamazsınız';
  /** Son cevaptan bu kadar süre sonra ziyaretçi yazmadıysa sohbet bitmiş sayılır ve puan istenir. */
  const RATING_IDLE_MS = 3 * 60 * 1000;
  const MAX_RATING_COMMENT_LENGTH = 500;
  /** Puanların adı; sıra 1'den 5'e. */
  const RATING_LABELS = ['Çok kötü', 'Kötü', 'Orta', 'İyi', 'Çok iyi'];
  /** Ne beklendiği yazılan işlemler (action → metin); diğerlerinde yalnız "yazıyor" göstergesi çıkar. */
  const BUSY_LABELS = {
    start_checkout: 'Stok kontrol ediliyor…',
    confirm_order: 'Stok kontrol ediliyor, siparişiniz oluşturuluyor…',
    verify_order_code: 'Siparişinize bakılıyor…',
    verify_order_phone: 'Siparişinize bakılıyor…',
    cancel_order: 'İşleminiz yapılıyor…',
    start_return: 'Siparişinize bakılıyor…',
    create_return: 'Talebiniz oluşturuluyor…',
    request_operator: 'Yetkiliye bildiriliyor…',
    create_lead: 'Talebiniz gönderiliyor…',
    create_try_on: 'Görseliniz sıraya alınıyor…',
    recommend_size: 'Bedeninize bakılıyor…',
    estimate_delivery: 'Teslim tarihine bakılıyor…',
    show_combination: 'Kombine bakılıyor…',
  };
  /** Ürün sayfasındaki düğmeden başlayan araçta: önce ürüne bakılır, sonra aracın formu gelir. */
  const PAGE_TOOL_BUSY_LABEL = 'Ürüne bakılıyor…';
  /** "Mesajlar" listesinde tutulan en fazla sohbet. */
  const MAX_CHATS = 20;
  /** Liste açılınca en yeni kaç sohbete temsilci mesajı için bakılır ve en sık ne kadar arayla (IP başına istek sınırı var). */
  const REFRESH_CHATS = 8;
  const REFRESH_CHATS_MS = 60000;
  /** Ürün detayı bu kadar aşağı çekilince kapanır (px); kapanma animasyonunun süresi. */
  const SHEET_CLOSE_DRAG = 90;
  const SHEET_CLOSE_MS = 200;

  /** Mahallesi listede olmayanın seçtiği değer; mahalle adres metnine yazılır. */
  const QUARTER_NOT_LISTED = '-';

  /** Durumu sunucudaki sepete / sipariş adımına bağlı kartlar: yalnız son asistan mesajındaki kullanılabilir. */
  const STATEFUL_CARDS = ['cart', 'customer_form', 'phone_verification', 'address_form', 'saved_addresses', 'payment_options', 'site_checkout', 'order_summary', 'order_result', 'order_lookup', 'order_code', 'return_form'];

  /** Siparişle ilgili sonuçlar; asistanın yazdığı cevap değil, ziyaretçinin siparişi ya da talebidir. */
  const ORDER_CARDS = ['order_status', 'return_result'];

  /** Türkiye IBAN'ı; denetim basamakları sunucuda kontrol edilir. */
  const IBAN_PATTERN = /^TR\d{24}$/;

  /** "Haber ver" kartları; kaydedilen istek ziyaretçinin işlemidir, asistanın cevabı değil. */
  const ALERT_CARDS = ['stock_alert', 'price_alert'];

  const CITIES = ['Adana', 'Adıyaman', 'Afyonkarahisar', 'Ağrı', 'Aksaray', 'Amasya', 'Ankara', 'Antalya', 'Ardahan', 'Artvin',
    'Aydın', 'Balıkesir', 'Bartın', 'Batman', 'Bayburt', 'Bilecik', 'Bingöl', 'Bitlis', 'Bolu', 'Burdur', 'Bursa', 'Çanakkale',
    'Çankırı', 'Çorum', 'Denizli', 'Diyarbakır', 'Düzce', 'Edirne', 'Elazığ', 'Erzincan', 'Erzurum', 'Eskişehir', 'Gaziantep',
    'Giresun', 'Gümüşhane', 'Hakkari', 'Hatay', 'Iğdır', 'Isparta', 'İstanbul', 'İzmir', 'Kahramanmaraş', 'Karabük', 'Karaman',
    'Kars', 'Kastamonu', 'Kayseri', 'Kilis', 'Kırıkkale', 'Kırklareli', 'Kırşehir', 'Kocaeli', 'Konya', 'Kütahya', 'Malatya',
    'Manisa', 'Mardin', 'Mersin', 'Muğla', 'Muş', 'Nevşehir', 'Niğde', 'Ordu', 'Osmaniye', 'Rize', 'Sakarya', 'Samsun',
    'Şanlıurfa', 'Siirt', 'Sinop', 'Şırnak', 'Sivas', 'Tekirdağ', 'Tokat', 'Trabzon', 'Tunceli', 'Uşak', 'Van', 'Yalova',
    'Yozgat', 'Zonguldak'];

  /* Sabit simgeler (dışarıdan veri girmez). */
  const ICONS = {
    message: '<path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>',
    chat: '<path d="M21 12a8 8 0 0 1-11.6 7.1L4 20.5l1.4-5A8 8 0 1 1 21 12z"/>',
    down: '<path d="m6 9 6 6 6-6"/>',
    up: '<path d="M12 20V4"/><path d="m6 10 6-6 6 6"/>',
    plus: '<path d="M12 5v14"/><path d="M5 12h14"/>',
    left: '<path d="m15 18-6-6 6-6"/>',
    right: '<path d="m9 18 6-6-6-6"/>',
    external: '<path d="M15 3h6v6"/><path d="M10 14 21 3"/><path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/>',
    close: '<path d="M18 6 6 18M6 6l12 12"/>',
    send: '<path d="M22 2 11 13"/><path d="M22 2 15 22l-4-9-9-4 20-7z"/>',
    check: '<path d="M20 6 9 17l-5-5"/>',
    tag: '<path d="M20.6 13.4 13.4 20.6a2 2 0 0 1-2.8 0L3 13V3h10l7.6 7.6a2 2 0 0 1 0 2.8z"/><path d="M7.5 7.5h.01"/>',
    trash: '<path d="M3 6h18"/><path d="M8 6V4h8v2"/><path d="M19 6l-1 14H6L5 6"/>',
    alert: '<circle cx="12" cy="12" r="9"/><path d="M12 8v4"/><path d="M12 16h.01"/>',
    clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    spark: '<path d="M9.94 15.5a2 2 0 0 0-1.44-1.44l-6.13-1.58a.5.5 0 0 1 0-.96L8.5 9.94A2 2 0 0 0 9.94 8.5l1.58-6.13a.5.5 0 0 1 .96 0l1.58 6.13a2 2 0 0 0 1.44 1.44l6.13 1.58a.5.5 0 0 1 0 .96l-6.13 1.58a2 2 0 0 0-1.44 1.44l-1.58 6.13a.5.5 0 0 1-.96 0z"/><path d="M20 3v4"/><path d="M22 5h-4"/>',
    expand: '<path d="M15 3h6v6"/><path d="M9 21H3v-6"/><path d="M21 3l-7 7"/><path d="M3 21l7-7"/>',
    shrink: '<path d="M4 14h6v6"/><path d="M20 10h-6V4"/><path d="M14 10l7-7"/><path d="M3 21l7-7"/>',
    cart: '<circle cx="8" cy="21" r="1"/><circle cx="19" cy="21" r="1"/><path d="M2.05 2.05h2l2.66 12.42a2 2 0 0 0 2 1.58h9.78a2 2 0 0 0 1.95-1.57l1.65-7.43H5.12"/>',
    user: '<path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/>',
    shield: '<path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z"/><path d="m9 12 2 2 4-4"/>',
    ruler: '<path d="M3 8h18v8H3z"/><path d="M7 8v3"/><path d="M11 8v4"/><path d="M15 8v3"/><path d="M19 8v4"/>',
    bell: '<path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9"/><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0"/>',
    pin: '<path d="M20 10c0 5-5.54 10.19-7.4 11.8a1 1 0 0 1-1.2 0C9.54 20.19 4 15 4 10a8 8 0 0 1 16 0"/><circle cx="12" cy="10" r="3"/>',
    wallet: '<rect width="20" height="14" x="2" y="5" rx="2"/><path d="M2 10h20"/>',
    receipt: '<rect width="8" height="4" x="8" y="2" rx="1"/><path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2"/><path d="m9 14 2 2 4-4"/>',
    camera: '<path d="M14.5 4h-5L7 7H4a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V9a2 2 0 0 0-2-2h-3l-2.5-3z"/><circle cx="12" cy="13" r="3"/>',
    star: '<path d="m12 2.8 2.83 5.74 6.33.92-4.58 4.47 1.08 6.3L12 17.25l-5.66 2.98 1.08-6.3-4.58-4.47 6.33-.92z"/>',
    like: '<path d="M7 10v12"/><path d="M15 5.88 14 10h5.83a2 2 0 0 1 1.92 2.56l-2.33 8A2 2 0 0 1 17.5 22H4a2 2 0 0 1-2-2v-8a2 2 0 0 1 2-2h2.76a2 2 0 0 0 1.79-1.11L12 2a3.13 3.13 0 0 1 3 3.88Z"/>',
    dislike: '<path d="M17 14V2"/><path d="M9 18.12 10 14H4.17a2 2 0 0 1-1.92-2.56l2.33-8A2 2 0 0 1 6.5 2H20a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2h-2.76a2 2 0 0 0-1.79 1.11L12 22a3.13 3.13 0 0 1-3-3.88Z"/>',
    layers: '<path d="M12.83 2.18a2 2 0 0 0-1.66 0L2.6 6.08a1 1 0 0 0 0 1.83l8.58 3.91a2 2 0 0 0 1.66 0l8.58-3.9a1 1 0 0 0 0-1.83z"/><path d="m22 12.65-9.17 4.16a2 2 0 0 1-1.66 0L2 12.65"/><path d="m22 17.65-9.17 4.16a2 2 0 0 1-1.66 0L2 17.65"/>',
    truck: '<path d="M14 18V6a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2v11a1 1 0 0 0 1 1h2"/><path d="M15 18H9"/><path d="M19 18h2a1 1 0 0 0 1-1v-3.65a1 1 0 0 0-.22-.62l-3.48-4.35A1 1 0 0 0 17.52 8H14"/><circle cx="17" cy="18" r="2"/><circle cx="7" cy="18" r="2"/>',
    file: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><path d="M14 2v6h6"/><path d="M8 13h8"/><path d="M8 17h5"/>',
    mic: '<rect x="9" y="2" width="6" height="12" rx="3"/><path d="M5 11a7 7 0 0 0 14 0"/><path d="M12 18v4"/>',
    play: '<path d="M7 4.5v15l12-7.5z" fill="currentColor"/>',
    pause: '<path d="M8 5v14"/><path d="M16 5v14"/>',
    smile: '<circle cx="12" cy="12" r="9"/><path d="M8.5 14.5a4.5 4.5 0 0 0 7 0"/><path d="M9 9.5h.01"/><path d="M15 9.5h.01"/>',
    image: '<rect width="18" height="18" x="3" y="3" rx="2" ry="2"/><circle cx="9" cy="9" r="2"/><path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21"/>',
    whatsapp: '<path fill="currentColor" stroke="none" d="M17.472 14.382c-.297-.149-1.758-.867-2.03-.967-.273-.099-.471-.148-.67.15-.197.297-.767.966-.94 1.164-.173.199-.347.223-.644.075-.297-.15-1.255-.463-2.39-1.475-.883-.788-1.48-1.761-1.653-2.059-.173-.297-.018-.458.13-.606.134-.133.298-.347.446-.52.149-.174.198-.298.298-.497.099-.198.05-.371-.025-.52-.075-.149-.669-1.612-.916-2.207-.242-.579-.487-.5-.669-.51-.173-.008-.371-.01-.57-.01-.198 0-.52.074-.792.372-.272.297-1.04 1.016-1.04 2.479 0 1.462 1.065 2.875 1.213 3.074.149.198 2.096 3.2 5.077 4.487.709.306 1.262.489 1.694.625.712.227 1.36.195 1.871.118.571-.085 1.758-.719 2.006-1.413.248-.694.248-1.289.173-1.413-.074-.124-.272-.198-.57-.347m-5.421 7.403h-.004a9.87 9.87 0 0 1-5.031-1.378l-.361-.214-3.741.982.998-3.648-.235-.374a9.86 9.86 0 0 1-1.51-5.26c.001-5.45 4.436-9.884 9.888-9.884 2.64 0 5.122 1.03 6.988 2.898a9.825 9.825 0 0 1 2.893 6.994c-.003 5.45-4.437 9.884-9.885 9.884m8.413-18.297A11.815 11.815 0 0 0 12.05 0C5.495 0 .16 5.335.157 11.892c0 2.096.547 4.142 1.588 5.945L.057 24l6.304-1.654a11.882 11.882 0 0 0 5.683 1.448h.005c6.554 0 11.89-5.335 11.893-11.893a11.821 11.821 0 0 0-3.48-8.413z"/>',
  };

  const CSS = `
:host { all: initial; }
*, *::before, *::after { box-sizing: border-box; }
[hidden] { display: none !important; }
.sf-root {
  --sf-accent: ${DEFAULT_ACCENT}; --sf-accent-dark: rgb(9, 83, 158); --sf-accent-text: #fff;
  --sf-accent-soft: rgba(11, 107, 203, .1); --sf-accent-ring: rgba(11, 107, 203, .22); --sf-accent-shadow: rgba(11, 107, 203, .4);
  --sf-text: #111827; --sf-muted: #6b7280; --sf-border: #e5e7eb; --sf-bg: #fff; --sf-soft: #f4f5f8;
  --sf-danger: #c62828; --sf-danger-soft: #fdecec; --sf-success: #15803d; --sf-success-soft: #ecfdf3; --sf-online: #22c55e;
  --sf-shadow-sm: 0 1px 2px rgba(16, 24, 40, .05), 0 1px 3px rgba(16, 24, 40, .07);
  --sf-shadow-md: 0 10px 24px -8px rgba(16, 24, 40, .18);
  --sf-gradient: linear-gradient(135deg, var(--sf-accent) 0%, var(--sf-accent-dark) 100%);
  font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif;
  font-size: 14px; line-height: 1.5; color: var(--sf-text); -webkit-font-smoothing: antialiased; text-align: left;
}
button, input, select, textarea { font: inherit; color: inherit; margin: 0; }
button { cursor: pointer; -webkit-tap-highlight-color: transparent; }
button:disabled { cursor: default; }
.sf-icon { display: inline-flex; line-height: 0; }
.sf-icon svg { width: 20px; height: 20px; }
.sf-launcher:focus-visible, .sf-btn:focus-visible, .sf-icon-btn:focus-visible, .sf-send:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: 2px; }

/* Açma düğmesi. --sf-lift: sitenin o köşedeki sabit düğmesine binmemek için yukarı kayma; .sf-spot: kaymamış yerin ölçüsü */
.sf-spot { position: fixed; bottom: 24px; right: 24px; width: 60px; height: 60px; visibility: hidden; pointer-events: none; }
.sf-left .sf-spot { right: auto; left: 24px; }
.sf-launcher {
  position: fixed; bottom: calc(24px + var(--sf-lift, 0px)); right: 24px; z-index: 2147483000; width: 60px; height: 60px; padding: 0; border: 0; border-radius: 50%;
  background: var(--sf-gradient); color: var(--sf-accent-text);
  box-shadow: 0 12px 28px -8px var(--sf-accent-shadow), 0 4px 10px rgba(0, 0, 0, .12);
  display: flex; align-items: center; justify-content: center; transition: transform .2s ease, box-shadow .2s ease, bottom .25s ease;
}
.sf-launcher:hover { transform: translateY(-2px) scale(1.04); box-shadow: 0 16px 32px -8px var(--sf-accent-shadow), 0 6px 14px rgba(0, 0, 0, .14); }
.sf-launcher .sf-icon { animation: sf-turn .25s ease-out; }
.sf-launcher .sf-icon svg { width: 28px; height: 28px; }
.sf-launcher::after { content: ''; position: absolute; inset: 0; border-radius: 50%; pointer-events: none; animation: sf-pulse 2.4s ease-out 1s 3; }
.sf-seen .sf-launcher::after { animation: none; }
.sf-left .sf-launcher { right: auto; left: 24px; }
/* Dikkat çekme: sohbet bu ziyarette açılmadıysa düğmenin simgesi arada bir sallanır, etrafında halka dalgalanır */
.sf-attn .sf-launcher::after { animation: sf-pulse 2.4s ease-out 1s 6; }
.sf-attn .sf-launcher .sf-icon svg { animation: sf-wiggle 4s ease-in-out 1.6s 6; }
/* Logolu düğme (config.launcherStyle "logo"): logo beyaz halkalı yuvarlağı doldurur, köşesinde "AI" etiketi durur. Pencere
   açıkken düğmede yuvarlak düğmenin kapatma simgesi vardır */
.sf-launcher-face { position: absolute; inset: 0; padding: 3px; border-radius: 50%; background: #fff; animation: sf-turn .25s ease-out; }
.sf-launcher-face .sf-logo { display: block; }
.sf-ai-tag {
  position: absolute; right: -6px; bottom: -2px; min-width: 26px; height: 20px; padding: 0 6px; border-radius: 10px;
  background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: 0 0 0 2px #fff;
  font-size: 11px; font-weight: 800; line-height: 20px; letter-spacing: .03em; text-align: center;
}

/* Düğmeden çıkan balon: düğmenin ortasından büyüyerek açılır */
.sf-teaser {
  position: fixed; bottom: calc(30px + var(--sf-lift, 0px)); transition: bottom .25s ease; right: 96px; z-index: 2147483000; display: flex; flex-wrap: wrap; align-items: center; isolation: isolate;
  max-width: min(300px, calc(100vw - 120px)); background: var(--sf-bg); color: var(--sf-text); border-radius: 18px 18px 6px 18px;
  box-shadow: 0 18px 40px -12px rgba(16, 24, 40, .35), 0 0 0 1px rgba(16, 24, 40, .06);
  transform-origin: calc(100% + 42px) calc(100% - 24px); animation: sf-teaser-in .55s cubic-bezier(.18, 1.25, .4, 1) both;
}
.sf-teaser::after {
  content: ''; position: absolute; z-index: -1; right: -6px; bottom: 14px; width: 14px; height: 14px; border-radius: 3px;
  background: var(--sf-bg); transform: rotate(45deg);
}
.sf-teaser-out { animation: sf-teaser-out .2s ease-in forwards; pointer-events: none; }
.sf-teaser-body {
  flex: 1; min-width: 0; min-height: 52px; display: flex; align-items: center; gap: 10px; padding: 10px 4px 10px 12px; border: 0;
  border-radius: inherit; background: transparent; text-align: left; font-size: 14px; font-weight: 500; line-height: 1.35; overflow-wrap: anywhere;
}
.sf-teaser-icon {
  width: 32px; height: 32px; flex: none; border-radius: 50%; display: inline-flex; align-items: center; justify-content: center;
  background: var(--sf-gradient); color: var(--sf-accent-text); box-shadow: 0 4px 10px -4px var(--sf-accent-shadow);
}
.sf-teaser-icon .sf-icon svg { width: 16px; height: 16px; }
.sf-teaser-close {
  width: 36px; height: 36px; flex: none; margin-right: 6px; padding: 0; border: 0; border-radius: 50%; background: transparent; color: var(--sf-muted);
  display: inline-flex; align-items: center; justify-content: center; transition: background .15s ease, color .15s ease;
}
.sf-teaser-close:hover { background: var(--sf-soft); color: var(--sf-text); }
.sf-teaser-close .sf-icon svg { width: 16px; height: 16px; }
.sf-teaser .sf-shortcuts { flex: 0 0 100%; padding: 0 12px 12px; }
.sf-teaser-body:focus-visible, .sf-teaser-close:focus-visible, .sf-shortcut:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: 2px; }
.sf-left .sf-teaser { right: auto; left: 96px; border-radius: 18px 18px 18px 6px; transform-origin: -42px calc(100% - 24px); }
.sf-left .sf-teaser::after { right: auto; left: -6px; }
.sf-open .sf-teaser { display: none; }

/* Yelpaze: fare açma düğmesinin üstündeyken yönlendirmeler düğmenin ortasından yaprak gibi açılır; ucu düğmenin altında kalır */
.sf-fan {
  position: fixed; bottom: calc(54px + var(--sf-lift, 0px)); right: 54px; z-index: 2147482999; width: 0; height: 0;
  visibility: hidden; transition: visibility 0s .2s;
}
.sf-petal {
  position: absolute; top: 0; right: 0; display: flex; align-items: center; gap: 8px; width: max-content; max-width: 320px; min-height: 48px;
  padding: 7px 92px 7px 18px; border: 2px solid var(--sf-accent); border-radius: 26px 130px 130px 26px / 50%; background: var(--sf-bg); color: var(--sf-text);
  font-size: 13.5px; font-weight: 600; line-height: 1.25; text-align: left; text-decoration: none; overflow-wrap: anywhere; box-shadow: var(--sf-shadow-md);
  transform-origin: right top; transform: rotate(0deg) translateY(-50%) scaleX(.3); opacity: 0; transition: transform .2s ease-in, opacity .15s ease-in, background .15s ease, color .15s ease;
}
.sf-petal .sf-icon { flex: none; color: var(--sf-accent); transition: color .15s ease; }
.sf-petal .sf-icon svg { width: 18px; height: 18px; }
.sf-petal:hover, .sf-petal:focus-visible { z-index: 1; background: var(--sf-accent); color: var(--sf-accent-text); outline: none; }
.sf-petal:hover .sf-icon, .sf-petal:focus-visible .sf-icon { color: inherit; }
.sf-fan-on .sf-fan { visibility: visible; transition: none; }
.sf-fan-on .sf-petal {
  transform: rotate(var(--sf-angle)) translateY(-50%); opacity: 1;
  transition: transform .38s cubic-bezier(.18, 1.2, .4, 1) var(--sf-delay), opacity .2s ease-out var(--sf-delay), background .15s ease, color .15s ease;
}
.sf-fan-on .sf-teaser { visibility: hidden; }
.sf-left .sf-fan { right: auto; left: 54px; }
.sf-left .sf-petal { right: auto; left: 0; padding: 7px 18px 7px 92px; border-radius: 130px 26px 26px 130px / 50%; transform-origin: left top; }

/* Çubuk düğme (config.launcherStyle "bar"): başlık ve simge. .sf-spot aynı içeriği taşır, ölçüsü çubukla aynı kalır */
.sf-bar { --sf-edge: 24px; }
.sf-bar .sf-launcher, .sf-bar .sf-spot {
  width: auto; min-width: 196px; max-width: min(320px, calc(100vw - 2 * var(--sf-edge))); height: 44px; padding: 0 14px; border-radius: 0;
  display: flex; align-items: center; justify-content: space-between; gap: 20px;
}
.sf-bar .sf-launcher { background: var(--sf-accent); }
.sf-bar .sf-launcher:hover { transform: translateY(-2px); }
.sf-bar .sf-launcher::after { border-radius: 0; }
.sf-bar .sf-launcher .sf-icon, .sf-bar .sf-spot .sf-icon { flex: none; }
.sf-bar .sf-launcher .sf-icon svg, .sf-bar .sf-spot .sf-icon svg { width: 18px; height: 18px; }
.sf-launcher-title {
  min-width: 0; overflow: hidden; white-space: nowrap; text-overflow: ellipsis; font-size: 13px; font-weight: 600; line-height: 1.4;
  letter-spacing: .04em; text-transform: uppercase;
}
.sf-bar .sf-badge { top: -10px; right: -8px; }
.sf-bar .sf-teaser, .sf-bar.sf-left .sf-teaser {
  bottom: calc(var(--sf-edge) + 58px + var(--sf-lift, 0px)); max-width: min(300px, calc(100vw - 2 * var(--sf-edge)));
}
.sf-bar .sf-teaser { right: var(--sf-edge); transform-origin: calc(100% - 24px) calc(100% + 36px); }
.sf-bar.sf-left .sf-teaser { right: auto; left: var(--sf-edge); transform-origin: 24px calc(100% + 36px); }
.sf-bar .sf-teaser::after { right: 18px; bottom: -6px; }
.sf-bar.sf-left .sf-teaser::after { right: auto; left: 18px; }
/* Çubuğun çevresi yelpazeye uygun değil: yönlendirmeler üstünde alt alta açılır */
.sf-bar .sf-fan {
  bottom: calc(var(--sf-edge) + 54px + var(--sf-lift, 0px)); right: var(--sf-edge); width: auto; height: auto;
  display: flex; flex-direction: column-reverse; align-items: flex-end; gap: 8px;
}
.sf-bar.sf-left .sf-fan { right: auto; left: var(--sf-edge); align-items: flex-start; }
.sf-bar .sf-petal, .sf-bar.sf-left .sf-petal {
  position: relative; max-width: min(320px, calc(100vw - 2 * var(--sf-edge))); min-height: 44px; padding: 7px 16px; border-width: 1px; border-radius: 0;
  transform: translateY(10px);
}
.sf-bar.sf-fan-on .sf-petal { transform: none; }

/* Yönlendirme düğmeleri: balonda alt alta (yalnız dokunmatik ekranda), sohbetin başında yan yana */
.sf-shortcuts { display: flex; flex-wrap: wrap; gap: 8px; }
.sf-teaser .sf-shortcuts { flex-direction: column; flex-wrap: nowrap; }
.sf-thread > .sf-shortcuts { padding-left: 40px; }
.sf-shortcut {
  min-height: 40px; max-width: 100%; display: inline-flex; align-items: center; gap: 8px; padding: 8px 14px; border: 1px solid var(--sf-accent-ring);
  border-radius: 12px; background: var(--sf-accent-soft); color: var(--sf-accent); font-size: 13.5px; font-weight: 600; line-height: 1.3;
  text-align: left; text-decoration: none; overflow-wrap: anywhere; transition: border-color .15s ease, background .15s ease;
}
.sf-shortcut:hover { border-color: var(--sf-accent); }
.sf-shortcut .sf-icon { flex: none; }
.sf-shortcut .sf-icon svg { width: 16px; height: 16px; }
.sf-busy .sf-thread > .sf-shortcuts button { pointer-events: none; opacity: .55; }
.sf-badge {
  position: absolute; top: -3px; right: -3px; min-width: 22px; height: 22px; padding: 0 6px; border-radius: 11px;
  background: #e5484d; color: #fff; font-size: 12px; font-weight: 700; line-height: 22px; text-align: center; box-shadow: 0 0 0 2px #fff;
}

/* Pencere */
.sf-panel {
  position: fixed; bottom: 100px; right: 24px; z-index: 2147483000; width: 400px; max-width: calc(100vw - 48px);
  height: 660px; max-height: calc(100vh - 124px); max-height: calc(100dvh - 124px); background: var(--sf-bg); border-radius: 20px;
  box-shadow: 0 24px 56px -12px rgba(16, 24, 40, .3), 0 0 0 1px rgba(16, 24, 40, .06);
  display: flex; flex-direction: column; overflow: hidden; transform-origin: bottom right; animation: sf-pop .28s cubic-bezier(.16, 1, .3, 1);
}
.sf-left .sf-panel { right: auto; left: 24px; transform-origin: bottom left; }
@media (min-width: 481px) { .sf-bar .sf-panel { bottom: 82px; max-height: calc(100vh - 106px); max-height: calc(100dvh - 106px); } }
/* Düğme yukarı kaymışsa pencere köşeye oturur (kısalmasın); düğme gizlenir, başlıktaki × kapatır */
.sf-lifted .sf-panel { bottom: 24px; max-height: calc(100vh - 48px); max-height: calc(100dvh - 48px); }
.sf-lifted.sf-open .sf-launcher { display: none; }
/* Panelin iki görünümü: sohbet ve "Mesajlar" listesi. Sahne, ürün detayının örttüğü alandır (yazma alanı açıkta kalır). */
.sf-view, .sf-stage { flex: 1; min-height: 0; display: flex; flex-direction: column; }
.sf-stage { position: relative; overflow: hidden; }

.sf-header {
  position: relative; flex: none; display: flex; align-items: center; gap: 12px; padding: 14px 10px 14px 16px; overflow: hidden;
  background: var(--sf-gradient); color: var(--sf-accent-text);
}
.sf-header::before, .sf-header::after { content: ''; position: absolute; border-radius: 50%; background: currentColor; pointer-events: none; }
.sf-header::before { width: 220px; height: 220px; top: -140px; right: -40px; opacity: .08; }
.sf-header::after { width: 140px; height: 140px; bottom: -105px; left: 32%; opacity: .06; }
.sf-header > * { position: relative; }
.sf-head-text { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.sf-title { font-weight: 700; font-size: 16px; line-height: 1.3; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.sf-subtitle { font-size: 12.5px; opacity: .88; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.sf-head-actions { display: flex; gap: 2px; }
.sf-icon-btn {
  width: 36px; height: 36px; flex: none; padding: 0; border: 0; border-radius: 10px; background: transparent; color: inherit;
  display: inline-flex; align-items: center; justify-content: center; transition: background .15s ease, color .15s ease;
}
.sf-header .sf-icon-btn:hover { background: rgba(255, 255, 255, .18); }
.sf-icon-btn .sf-icon svg { width: 18px; height: 18px; }
.sf-chat-header { gap: 8px; padding-left: 8px; }
.sf-back .sf-icon svg { width: 22px; height: 22px; }
.sf-head-link { text-decoration: none; }

.sf-avatar {
  position: relative; width: 30px; height: 30px; flex: none; border-radius: 50%; display: inline-flex; align-items: center; justify-content: center;
  background: var(--sf-gradient); color: var(--sf-accent-text); box-shadow: 0 4px 10px -4px var(--sf-accent-shadow);
}
.sf-avatar .sf-icon svg { width: 16px; height: 16px; }
.sf-header .sf-avatar { width: 44px; height: 44px; background: rgba(255, 255, 255, .2); color: inherit; box-shadow: inset 0 0 0 1px rgba(255, 255, 255, .3); }
.sf-header .sf-avatar .sf-icon svg { width: 22px; height: 22px; }
/* Mağazanın logosu simgenin yerini kaplar; zemini saydam logo temanın renginde kaybolmasın diye beyazdır */
.sf-logo { width: 100%; height: 100%; border-radius: inherit; background: #fff; object-fit: contain; }
.sf-online { position: absolute; right: 0; bottom: 1px; width: 12px; height: 12px; border-radius: 50%; background: var(--sf-online); box-shadow: 0 0 0 2px var(--sf-accent-dark); }

/* "Mesajlar": sohbet listesi */
.sf-list-header { background: linear-gradient(100deg, var(--sf-accent-soft), transparent 75%), var(--sf-bg); color: var(--sf-text); border-bottom: 1px solid var(--sf-border); }
.sf-list-header::before, .sf-list-header::after { content: none; }
.sf-list-header .sf-avatar { width: 40px; height: 40px; border-radius: 12px; background: var(--sf-gradient); color: var(--sf-accent-text); box-shadow: 0 4px 10px -4px var(--sf-accent-shadow); }
.sf-list-header .sf-avatar .sf-icon svg { width: 20px; height: 20px; }
.sf-list-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-list-header .sf-icon-btn { color: var(--sf-muted); }
.sf-list-header .sf-icon-btn:hover { background: var(--sf-soft); color: var(--sf-text); }
.sf-chats { flex: 1; min-height: 0; overflow-y: auto; overscroll-behavior: contain; scrollbar-width: thin; scrollbar-color: rgba(16, 24, 40, .2) transparent; }
.sf-chats-inner { width: 100%; max-width: 720px; margin: 0 auto; padding: 6px 8px; }
.sf-chat { display: flex; align-items: center; gap: 4px; min-height: 66px; border-bottom: 1px solid var(--sf-border); }
.sf-chat-open {
  flex: 1; min-width: 0; min-height: 56px; display: flex; align-items: center; gap: 12px; padding: 8px; border: 0; border-radius: 12px;
  background: transparent; text-align: left; transition: background .15s ease;
}
.sf-chat-open:hover { background: var(--sf-soft); }
.sf-chat-open:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: -2px; }
.sf-chat .sf-avatar { width: 36px; height: 36px; }
.sf-chat-text { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.sf-chat-title { font-weight: 700; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.sf-chat-sub { display: flex; align-items: baseline; gap: 10px; color: var(--sf-muted); font-size: 12.5px; }
.sf-chat-preview { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.sf-chat-time { flex: none; font-size: 11.5px; font-weight: 600; }
.sf-chat-unread .sf-chat-preview { color: var(--sf-text); font-weight: 600; }
.sf-chat-count {
  flex: none; min-width: 20px; height: 20px; padding: 0 6px; border-radius: 10px; background: var(--sf-accent); color: var(--sf-accent-text);
  font-size: 11.5px; font-weight: 700; line-height: 20px; text-align: center;
}
.sf-chat-confirm { flex: 1; min-width: 0; display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 6px 10px; padding: 8px; }
.sf-chat-confirm .sf-btn { min-height: 36px; padding: 6px 12px; }
.sf-btn.sf-btn-danger { border-color: transparent; background: var(--sf-danger); color: #fff; }
.sf-btn.sf-btn-danger:hover:not(:disabled) { border-color: transparent; color: #fff; filter: brightness(1.08); }
.sf-chats-empty { display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 56px 24px; color: var(--sf-muted); text-align: center; }
.sf-chats-empty strong { color: var(--sf-text); font-size: 15px; }
.sf-list-foot { flex: none; padding: 12px 14px 10px; background: var(--sf-bg); border-top: 1px solid var(--sf-border); }
.sf-list-foot .sf-btn { display: flex; width: 100%; max-width: 720px; min-height: 44px; margin: 0 auto; }
.sf-busy .sf-chat:not(.sf-chat-active) .sf-chat-open, .sf-busy .sf-chat .sf-remove, .sf-busy .sf-btn-danger { pointer-events: none; opacity: .55; }

/* Mesajlar */
.sf-messages {
  position: relative; flex: 1; min-height: 0; overflow-y: auto; overscroll-behavior: contain; background: var(--sf-soft);
  scrollbar-width: thin; scrollbar-color: rgba(16, 24, 40, .2) transparent;
}
.sf-thread { width: 100%; max-width: 880px; margin: 0 auto; padding: 18px 14px 20px; display: flex; flex-direction: column; gap: 14px; }
.sf-hero { display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 10px 12px 2px; text-align: center; }
.sf-hero .sf-avatar { width: 60px; height: 60px; margin-bottom: 8px; box-shadow: 0 12px 24px -8px var(--sf-accent-shadow); }
.sf-hero .sf-avatar .sf-icon svg { width: 28px; height: 28px; }
.sf-hero-title { font-weight: 700; font-size: 16px; overflow-wrap: anywhere; }
.sf-hero-text { max-width: 310px; color: var(--sf-muted); font-size: 13px; }
.sf-hero-copy { display: contents; }
/* Açılıştaki ürün kartları (config.featuredProducts; yalnız Cam teması alır): fotoğraf gibi eğik durur, basınca ürün sorulur */
.sf-showcase { position: relative; flex: none; width: 150px; height: 182px; }
.sf-polaroid {
  position: absolute; top: 0; left: 0; width: 98px; padding: 5px 5px 7px; border: 0; border-radius: 6px; background: #fff; color: #1f2328;
  box-shadow: 0 10px 22px -8px rgba(0, 0, 0, .3), 0 0 0 1px rgba(0, 0, 0, .05); transform: rotate(-3deg); text-align: center;
  transition: transform .2s ease, box-shadow .2s ease;
}
.sf-polaroid:nth-child(2) { top: 30px; left: auto; right: 0; transform: rotate(9deg); }
.sf-polaroid:only-child { left: 26px; }
.sf-polaroid:hover, .sf-polaroid:focus-visible {
  z-index: 1; transform: translateY(-4px) scale(1.04); box-shadow: 0 16px 30px -10px rgba(0, 0, 0, .35), 0 0 0 1px rgba(0, 0, 0, .05);
}
.sf-polaroid:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: 2px; }
.sf-polaroid-img { display: block; width: 100%; aspect-ratio: 4 / 5; border-radius: 3px; background: #f4f5f8; object-fit: cover; object-position: center top; }
.sf-polaroid-name {
  display: -webkit-box; margin-top: 5px; overflow: hidden; font-size: 10px; line-height: 1.3; overflow-wrap: anywhere;
  -webkit-line-clamp: 2; -webkit-box-orient: vertical;
}
.sf-busy .sf-polaroid { pointer-events: none; }
.sf-day { display: flex; align-items: center; gap: 10px; color: var(--sf-muted); font-size: 11.5px; font-weight: 600; }
.sf-day::before, .sf-day::after { content: ''; flex: 1; height: 1px; background: var(--sf-border); }

.sf-msg { display: flex; align-items: flex-start; gap: 8px; max-width: 100%; }
.sf-msg-new { animation: sf-rise .3s ease-out; }
.sf-msg-body { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 8px; }
.sf-msg-visitor .sf-msg-body { align-items: flex-end; }
.sf-msg-assistant .sf-msg-body, .sf-msg-operator .sf-msg-body { align-items: flex-start; }
.sf-msg-operator .sf-bubble { background: var(--sf-bg); border-top-left-radius: 6px; box-shadow: var(--sf-shadow-sm); white-space: pre-wrap; }
.sf-msg-operator .sf-avatar { background: var(--sf-bg); color: var(--sf-accent); box-shadow: var(--sf-shadow-sm); }
.sf-sender { margin-bottom: -4px; padding: 0 6px; color: var(--sf-muted); font-size: 11.5px; font-weight: 600; }
.sf-bubble { max-width: 88%; padding: 10px 14px; border-radius: 18px; overflow-wrap: anywhere; }
.sf-msg-assistant .sf-bubble { background: var(--sf-bg); border-top-left-radius: 6px; box-shadow: var(--sf-shadow-sm); }
.sf-msg-visitor .sf-bubble {
  max-width: 82%; background: var(--sf-gradient); color: var(--sf-accent-text); border-bottom-right-radius: 6px; white-space: pre-wrap;
  box-shadow: 0 6px 14px -8px var(--sf-accent-shadow);
}
.sf-pending .sf-bubble { opacity: .6; }
.sf-bubble a { color: inherit; text-decoration: underline; text-underline-offset: 2px; }
.sf-msg-assistant .sf-bubble a { color: var(--sf-accent); }
.sf-meta { margin-top: -3px; padding: 0 6px; color: var(--sf-muted); font-size: 11px; }
.sf-meta-row { display: flex; align-items: center; flex-wrap: wrap; margin: -10px 0 -8px; }
.sf-meta-row .sf-meta { margin-top: 0; }
.sf-feedback { display: inline-flex; }
/* Dokunma alanı 36px'tir; satırın eksi boşluğu mesajların arasını açmaz. */
.sf-feedback-btn {
  display: inline-flex; align-items: center; gap: 4px; min-height: 36px; padding: 0 7px; border: 0; border-radius: 8px; background: transparent;
  color: var(--sf-muted); font-size: 11.5px; transition: color .15s ease;
}
.sf-feedback-btn .sf-icon svg { width: 14px; height: 14px; }
.sf-feedback-btn:hover { color: var(--sf-text); }
.sf-feedback-btn:focus-visible { outline: 2px solid var(--sf-accent-ring); outline-offset: -4px; }
.sf-feedback-btn[aria-pressed="true"] { color: var(--sf-accent); font-weight: 600; }
.sf-feedback-btn[aria-pressed="true"] .sf-icon svg { fill: var(--sf-accent-soft); }
.sf-feedback-btn.sf-feedback-no[aria-pressed="true"] { color: var(--sf-danger); }
.sf-feedback-btn.sf-feedback-no[aria-pressed="true"] .sf-icon svg { fill: var(--sf-danger-soft); }
.sf-system {
  align-self: center; max-width: 92%; display: flex; flex-wrap: wrap; align-items: center; justify-content: center; gap: 4px 8px;
  padding: 8px 12px; border-radius: 12px; background: var(--sf-danger-soft); color: var(--sf-danger); font-size: 12.5px; text-align: center;
}
.sf-typing-row { display: flex; align-items: flex-start; gap: 8px; animation: sf-rise .3s ease-out; }
.sf-typing { display: inline-flex; align-items: center; gap: 5px; padding: 15px 16px; background: var(--sf-bg); border-radius: 18px; border-top-left-radius: 6px; box-shadow: var(--sf-shadow-sm); }
.sf-typing span { width: 7px; height: 7px; border-radius: 50%; background: var(--sf-accent); opacity: .35; animation: sf-bounce 1.2s infinite ease-in-out; }
.sf-typing span:nth-child(2) { animation-delay: .15s; }
.sf-typing span:nth-child(3) { animation-delay: .3s; }
.sf-typing-label { margin-left: 5px; color: var(--sf-muted); font-size: 13px; line-height: 1.35; }

/* Yazma alanı */
.sf-composer { flex: none; padding: 12px 14px 10px; background: var(--sf-bg); border-top: 1px solid var(--sf-border); }
.sf-composer-box {
  display: flex; align-items: flex-end; gap: 8px; max-width: 880px; margin: 0 auto; padding: 5px 5px 5px 16px;
  border: 1px solid var(--sf-border); border-radius: 24px; background: var(--sf-soft);
  transition: border-color .15s ease, box-shadow .15s ease, background .15s ease;
}
.sf-composer-box:focus-within { border-color: var(--sf-accent); background: var(--sf-bg); box-shadow: 0 0 0 4px var(--sf-accent-ring); }
.sf-composer textarea {
  flex: 1; min-width: 0; max-height: 120px; padding: 8px 0; border: 0; outline: none; resize: none; background: transparent;
  font-size: 15px; line-height: 1.4;
}
.sf-composer textarea::placeholder { color: var(--sf-muted); }
.sf-locked .sf-composer-box { opacity: .6; }
.sf-gate { align-self: center; max-width: 440px; }
/* İsteğe bağlı form cevap beklenirken gizlenir: mesajla yazıyor göstergesinin arasında kalmasın */
.sf-busy .sf-gate[data-kind="offer"]:not([aria-busy]) { display: none; }
.sf-gate-done { align-self: center; display: inline-flex; align-items: center; gap: 6px; color: var(--sf-muted); font-size: 12.5px; }
.sf-gate-done .sf-icon { color: var(--sf-success); }
.sf-gate-done .sf-icon svg { width: 16px; height: 16px; }
.sf-composer textarea:disabled { cursor: not-allowed; }
.sf-send {
  width: 38px; height: 38px; flex: none; padding: 0; border: 0; border-radius: 50%; background: var(--sf-gradient); color: var(--sf-accent-text);
  display: inline-flex; align-items: center; justify-content: center; box-shadow: 0 6px 14px -6px var(--sf-accent-shadow);
  transition: transform .15s ease, opacity .15s ease;
}
.sf-send:not(:disabled):hover { transform: scale(1.07); }
.sf-send:disabled { opacity: .35; box-shadow: none; }
.sf-send .sf-icon svg { width: 18px; height: 18px; }
.sf-footnote { display: flex; align-items: center; justify-content: center; gap: 4px; max-width: 880px; margin: 8px auto 0; color: var(--sf-muted); font-size: 11px; }
.sf-footnote .sf-icon svg { width: 12px; height: 12px; }
.sf-powered { margin-top: 3px; color: var(--sf-muted); font-size: 11px; text-align: center; }
.sf-powered a { color: inherit; font-weight: 600; text-decoration: none; }
.sf-powered a:hover { text-decoration: underline; }
.sf-powered a:focus-visible { border-radius: 3px; outline: 2px solid var(--sf-accent-ring); outline-offset: 2px; }

/* Fotoğraf: ekleme düğmesi, gönderilmeyi bekleyen fotoğraf, mesajdaki fotoğraf */
.sf-composer-box.sf-has-attach { padding-left: 5px; }
.sf-attach {
  width: 38px; height: 38px; flex: none; padding: 0; border: 0; border-radius: 50%; background: transparent; color: var(--sf-muted);
  display: inline-flex; align-items: center; justify-content: center; transition: background .15s ease, color .15s ease;
}
.sf-attach:not(:disabled):hover { background: var(--sf-accent-soft); color: var(--sf-accent); }
.sf-attach:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: 2px; }
.sf-attach:disabled { opacity: .45; }
.sf-attach .sf-icon svg { width: 20px; height: 20px; }
.sf-photo-draft { display: flex; align-items: center; gap: 12px; max-width: 880px; margin: 0 auto 10px; }
.sf-photo-thumb { position: relative; flex: none; }
.sf-photo-thumb img { display: block; width: 56px; height: 56px; border: 1px solid var(--sf-border); border-radius: 12px; object-fit: cover; background: var(--sf-soft); }
.sf-doc-thumb { display: flex; align-items: center; justify-content: center; width: 56px; height: 56px; border: 1px solid var(--sf-border); border-radius: 12px; background: var(--sf-soft); color: var(--sf-accent); }
.sf-photo-remove {
  position: absolute; top: -8px; right: -8px; width: 24px; height: 24px; padding: 0; border: 2px solid var(--sf-bg); border-radius: 50%;
  background: var(--sf-text); color: var(--sf-bg); display: inline-flex; align-items: center; justify-content: center;
}
/* Görünen düğme küçük kalsın, dokunma alanı 36px olsun. */
.sf-photo-remove::after { content: ''; position: absolute; inset: -8px; }
.sf-photo-remove .sf-icon svg { width: 12px; height: 12px; stroke-width: 3; }
.sf-busy .sf-photo-remove { pointer-events: none; opacity: .55; }
.sf-photo-hint { min-width: 0; color: var(--sf-muted); font-size: 12.5px; line-height: 1.4; }
.sf-photo { display: block; width: 200px; max-width: 72%; border: 1px solid var(--sf-border); border-radius: 16px; overflow: hidden; background: var(--sf-soft); line-height: 0; }
.sf-photo img { display: block; width: 100%; max-height: 280px; object-fit: cover; }
.sf-pending .sf-photo { opacity: .6; }
.sf-photo-missing {
  display: inline-flex; align-items: center; gap: 6px; padding: 6px 10px; border: 1px solid var(--sf-border); border-radius: 10px;
  background: var(--sf-bg); color: var(--sf-muted); font-size: 12px;
}
.sf-photo-missing .sf-icon svg { width: 14px; height: 14px; }

/* Temsilcinin gönderdiği video, gönderilen belge */
.sf-video { display: block; width: 260px; max-width: 88%; max-height: 300px; border: 1px solid var(--sf-border); border-radius: 16px; background: #000; }
.sf-file {
  display: flex; align-items: center; gap: 10px; max-width: 88%; min-height: 44px; padding: 8px 14px 8px 10px; border: 1px solid var(--sf-border); border-radius: 14px;
  background: var(--sf-bg); color: var(--sf-text); text-decoration: none;
}
.sf-file:hover, .sf-file:focus-visible { border-color: var(--sf-accent); outline: none; }
.sf-file > .sf-icon { flex: none; color: var(--sf-accent); }
.sf-file-text { min-width: 0; }
.sf-file-name { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: 13px; }
.sf-file-size { color: var(--sf-muted); font-size: 11.5px; }

/* Temsilcinin alıntıladığı mesaj */
.sf-quote {
  display: block; max-width: 88%; padding: 6px 10px; border: 0; border-left: 3px solid var(--sf-accent); border-radius: 8px; background: var(--sf-accent-soft);
  color: var(--sf-text); font-size: 12.5px; line-height: 1.4; text-align: left;
}
.sf-quote-name { color: var(--sf-accent); font-weight: 600; }
.sf-quote-text { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow-wrap: anywhere; color: var(--sf-muted); }
.sf-msg-found { animation: sf-found 1.6s ease-out; border-radius: 14px; }

/* Sesli mesaj: kayıt çubuğu ve mesajdaki çalar */
.sf-recorder {
  display: flex; align-items: center; gap: 10px; max-width: 880px; margin: 0 auto; padding: 5px; border: 1px solid var(--sf-accent); border-radius: 24px;
  background: var(--sf-bg); box-shadow: 0 0 0 4px var(--sf-accent-ring);
}
.sf-record-dot { width: 10px; height: 10px; flex: none; border-radius: 50%; background: var(--sf-danger); animation: sf-blink 1.2s infinite ease-in-out; }
.sf-record-done .sf-record-dot { animation: none; background: var(--sf-muted); }
.sf-record-time { flex: none; min-width: 38px; font-variant-numeric: tabular-nums; font-weight: 600; font-size: 14px; }
.sf-record-label { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--sf-muted); font-size: 13px; }
.sf-voice {
  display: flex; align-items: center; gap: 10px; width: 236px; max-width: 88%; padding: 7px 14px 7px 7px; border: 1px solid var(--sf-border); border-radius: 22px;
  background: var(--sf-bg); color: var(--sf-text);
}
.sf-voice-btn {
  width: 36px; height: 36px; flex: none; padding: 0; border: 0; border-radius: 50%; background: var(--sf-accent); color: var(--sf-accent-text);
  display: inline-flex; align-items: center; justify-content: center;
}
.sf-voice-btn:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: 2px; }
.sf-voice-btn:disabled { opacity: .45; }
.sf-voice-btn .sf-icon svg { width: 18px; height: 18px; }
/* Çubuk incedir, tıklanan alan 36px'tir. */
.sf-voice-track { position: relative; flex: 1; min-width: 0; height: 36px; padding: 0; border: 0; background: transparent; }
.sf-voice-track::before, .sf-voice-bar { content: ''; position: absolute; top: 16px; left: 0; height: 4px; border-radius: 2px; }
.sf-voice-track::before { right: 0; background: var(--sf-border); }
.sf-voice-bar { width: 0; background: var(--sf-accent); }
.sf-voice-time { flex: none; color: var(--sf-muted); font-size: 12px; font-variant-numeric: tabular-nums; }
.sf-pending .sf-voice { opacity: .6; }

/* Tepki */
.sf-react-btn {
  display: inline-flex; align-items: center; justify-content: center; min-width: 36px; min-height: 36px; padding: 0 7px; border: 0; border-radius: 8px;
  background: transparent; color: var(--sf-muted);
}
.sf-react-btn .sf-icon svg { width: 16px; height: 16px; }
.sf-react-btn:hover { color: var(--sf-text); }
.sf-react-btn:focus-visible, .sf-reactions button:focus-visible { outline: 2px solid var(--sf-accent-ring); outline-offset: -4px; }
.sf-reactions { display: flex; flex-wrap: wrap; gap: 2px; padding: 3px 5px; border: 1px solid var(--sf-border); border-radius: 22px; background: var(--sf-bg); box-shadow: var(--sf-shadow-md); }
.sf-reactions button { width: 36px; height: 36px; padding: 0; border: 0; border-radius: 50%; background: transparent; font-size: 20px; line-height: 1; }
.sf-reactions button:hover, .sf-reactions button[aria-pressed="true"] { background: var(--sf-accent-soft); }
.sf-reacted { padding: 2px 8px; border: 1px solid var(--sf-border); border-radius: 14px; background: var(--sf-bg); font-size: 15px; line-height: 1.35; }

/* Bağlantı önizlemesi, konum, kişi kartı, çıkartma */
.sf-preview {
  display: flex; max-width: 88%; width: 320px; border: 1px solid var(--sf-border); border-radius: 14px; overflow: hidden; background: var(--sf-bg);
  color: var(--sf-text); text-decoration: none;
}
.sf-preview:hover, .sf-preview:focus-visible { border-color: var(--sf-accent); outline: none; }
.sf-preview img { width: 84px; min-height: 84px; flex: none; object-fit: cover; background: var(--sf-soft); }
.sf-preview-text { min-width: 0; padding: 9px 12px; font-size: 12.5px; line-height: 1.4; }
.sf-preview-title { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow-wrap: anywhere; font-size: 13px; font-weight: 600; }
.sf-preview-desc { display: -webkit-box; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow-wrap: anywhere; color: var(--sf-muted); }
.sf-preview-site { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--sf-muted); font-size: 11.5px; }
.sf-file-text a { display: block; padding: 2px 0; color: var(--sf-accent); font-size: 13px; overflow-wrap: anywhere; }
.sf-sticker { display: block; width: 128px; height: 128px; object-fit: contain; }

/* Kartlar */
.sf-card {
  width: 100%; background: var(--sf-bg); border: 1px solid var(--sf-border); border-radius: 16px; padding: 14px;
  display: flex; flex-direction: column; gap: 12px; box-shadow: var(--sf-shadow-sm);
}
.sf-card-title { display: flex; align-items: center; gap: 10px; font-weight: 700; font-size: 14.5px; }
.sf-card-title .sf-icon { width: 30px; height: 30px; flex: none; align-items: center; justify-content: center; border-radius: 9px; background: var(--sf-accent-soft); color: var(--sf-accent); }
.sf-card-title .sf-icon svg { width: 16px; height: 16px; }
.sf-muted { color: var(--sf-muted); font-size: 12.5px; }
.sf-row { display: flex; justify-content: space-between; align-items: baseline; gap: 8px; }
.sf-nowrap { white-space: nowrap; }
.sf-btn {
  min-height: 40px; padding: 8px 14px; border: 1px solid var(--sf-border); border-radius: 12px; background: var(--sf-bg); color: var(--sf-text);
  font-weight: 600; font-size: 13.5px; text-align: center; text-decoration: none; display: inline-flex; align-items: center; justify-content: center; gap: 6px;
  transition: background .15s ease, border-color .15s ease, color .15s ease, box-shadow .15s ease, transform .1s ease;
}
.sf-btn:hover:not(:disabled) { border-color: var(--sf-accent); color: var(--sf-accent); }
.sf-btn:active:not(:disabled) { transform: translateY(1px); }
.sf-btn .sf-icon svg { width: 16px; height: 16px; }
.sf-btn-primary { border-color: transparent; background: var(--sf-gradient); color: var(--sf-accent-text); box-shadow: 0 6px 14px -6px var(--sf-accent-shadow); }
.sf-btn-primary:hover:not(:disabled) { border-color: transparent; color: var(--sf-accent-text); box-shadow: 0 8px 18px -6px var(--sf-accent-shadow); filter: brightness(1.06); }
.sf-btn-link { min-height: 36px; padding: 6px 10px; border-color: transparent; background: transparent; color: var(--sf-accent); }
.sf-btn-link:hover:not(:disabled) { border-color: transparent; background: var(--sf-accent-soft); }
.sf-btn:disabled { opacity: .5; box-shadow: none; }
/* Basılan düğme cevabı beklerken: dönen halka + ne beklendiği; soluklaşmaz ki takılmış gibi görünmesin */
.sf-spinner { flex: none; width: 14px; height: 14px; border: 2px solid currentColor; border-right-color: transparent; border-radius: 50%; animation: sf-spin .7s linear infinite; }
.sf-busy .sf-card button.sf-waiting { opacity: 1; }
.sf-form[aria-busy="true"] .sf-input { opacity: .6; }
.sf-actions { display: flex; flex-wrap: wrap; gap: 8px; }
.sf-actions > .sf-btn { flex: 1 1 auto; }
.sf-actions-stack { flex-direction: column; margin-top: auto; }
.sf-busy .sf-card button, .sf-busy .sf-card a.sf-btn, .sf-busy .sf-system button { pointer-events: none; opacity: .55; }
.sf-error, .sf-hint { color: var(--sf-danger); font-size: 12.5px; }
.sf-stale .sf-actions, .sf-stale .sf-edit, .sf-stale .sf-stepper button, .sf-stale .sf-remove { display: none !important; }
.sf-stale { opacity: .85; box-shadow: none; }

.sf-carousel {
  display: flex; gap: 12px; width: 100%; overflow-x: auto; padding: 2px 2px 8px; scroll-snap-type: x mandatory; overscroll-behavior-x: contain;
  scrollbar-width: thin; scrollbar-color: rgba(16, 24, 40, .2) transparent;
}
.sf-product { flex: 0 0 216px; padding: 0; gap: 0; overflow: hidden; scroll-snap-align: start; transition: transform .2s ease, box-shadow .2s ease; }
.sf-product:hover { transform: translateY(-2px); box-shadow: var(--sf-shadow-md); }
.sf-carousel > .sf-product:only-child { flex-basis: 100%; }
.sf-product-media { position: relative; display: block; width: 100%; padding: 0; border: 0; overflow: hidden; background: #fff; border-bottom: 1px solid var(--sf-border); }
.sf-product-link { display: block; width: 100%; padding: 0; border: 0; background: transparent; text-align: left; }
.sf-product-link:hover { color: var(--sf-accent); }
.sf-product-media:focus-visible, .sf-product-link:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: -3px; }
.sf-product-img { display: block; width: 100%; height: 180px; object-fit: contain; transition: transform .35s ease; }
.sf-carousel > .sf-product:only-child .sf-product-img { height: 220px; }
.sf-product:hover .sf-product-img { transform: scale(1.05); }
.sf-product-out .sf-product-img { opacity: .55; filter: grayscale(.4); }
.sf-tag {
  position: absolute; top: 10px; left: 10px; padding: 3px 9px; border-radius: 999px; background: var(--sf-danger); color: #fff;
  font-size: 11.5px; font-weight: 700; box-shadow: 0 4px 10px -4px rgba(198, 40, 40, .6);
}
.sf-tag-muted { left: auto; right: 10px; background: rgba(17, 24, 39, .78); box-shadow: none; }
.sf-product-body { flex: 1; display: flex; flex-direction: column; gap: 6px; padding: 12px; }
.sf-brand { color: var(--sf-muted); font-size: 11px; font-weight: 600; letter-spacing: .05em; text-transform: uppercase; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.sf-product-name { font-weight: 600; line-height: 1.35; overflow: hidden; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; }
.sf-price-row { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0 8px; }
.sf-price { font-weight: 800; font-size: 16px; }
.sf-list-price { color: var(--sf-muted); font-size: 12.5px; text-decoration: line-through; }

/* Ürün detayı: sohbetin üstüne alttan açılır, yazma alanı açıkta kalır */
.sf-sheet-layer {
  position: absolute; inset: 0; z-index: 3; display: flex; flex-direction: column; padding-top: 12px;
  background: rgba(16, 24, 40, .5); transition: opacity .2s ease; animation: sf-fade .2s ease-out;
}
.sf-sheet-out { opacity: 0; pointer-events: none; }
.sf-sheet {
  flex: 1; min-height: 0; width: 100%; max-width: 980px; margin: 0 auto; display: flex; flex-direction: column; overflow: hidden;
  background: var(--sf-bg); border-radius: 18px 18px 0 0; transition: transform .2s ease; animation: sf-sheet-in .28s cubic-bezier(.16, 1, .3, 1);
}
.sf-sheet-drag { transition: none; }
.sf-sheet-head {
  position: relative; flex: none; padding: 20px 52px 12px; border-bottom: 1px solid var(--sf-border); font-weight: 700; text-align: center;
  touch-action: none; user-select: none; -webkit-user-select: none;
}
.sf-sheet-head::before { content: ''; position: absolute; top: 7px; left: 50%; width: 36px; height: 4px; margin-left: -18px; border-radius: 2px; background: #d1d5db; }
.sf-sheet-head .sf-icon-btn { position: absolute; top: 11px; right: 8px; color: var(--sf-muted); }
.sf-sheet-head .sf-icon-btn:hover { background: var(--sf-soft); color: var(--sf-text); }
.sf-sheet-body { flex: 1; min-height: 0; overflow-y: auto; overscroll-behavior: contain; padding: 14px 16px 18px; scrollbar-width: thin; scrollbar-color: rgba(16, 24, 40, .2) transparent; }
.sf-sheet-foot { flex: none; display: flex; flex-direction: column; gap: 8px; padding: 10px 16px; border-top: 1px solid var(--sf-border); }
.sf-busy .sf-sheet-foot .sf-btn { pointer-events: none; opacity: .55; }

/* Sayfa penceresi: yönlendirme sitenin üstünde, sayfadan çıkmadan açılır */
.sf-page-layer {
  position: fixed; inset: 0; z-index: 2147483001; display: flex; align-items: center; justify-content: center; padding: 24px;
  background: rgba(16, 24, 40, .55); animation: sf-fade .2s ease-out;
}
.sf-page {
  width: 100%; max-width: 960px; height: 100%; max-height: 860px; display: flex; flex-direction: column; overflow: hidden;
  background: var(--sf-bg); border-radius: 16px; box-shadow: 0 24px 56px -12px rgba(16, 24, 40, .45); animation: sf-pop .28s cubic-bezier(.16, 1, .3, 1);
}
.sf-page-head { flex: none; display: flex; align-items: center; gap: 8px; padding: 8px 8px 8px 16px; border-bottom: 1px solid var(--sf-border); }
.sf-page-title { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-weight: 700; }
.sf-page-head .sf-icon-btn { color: var(--sf-muted); }
.sf-page-head .sf-icon-btn:hover { background: var(--sf-soft); color: var(--sf-text); }
.sf-page-body { position: relative; flex: 1; min-height: 0; background: #fff; }
.sf-page-body iframe { position: absolute; inset: 0; width: 100%; height: 100%; border: 0; }
.sf-page-loading { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; color: var(--sf-muted); }
/* Kısa içerikli pencere ("Bedenimi Bul") */
.sf-page-fit { max-width: 420px; height: auto; max-height: 100%; }
.sf-page-fit .sf-page-body { flex: 0 1 auto; overflow-y: auto; overscroll-behavior: contain; background: var(--sf-bg); }
.sf-page-fit .sf-card { border: 0; border-radius: 0; box-shadow: none; padding: 16px; }
/* Sohbette cevap beklenirken penceredeki düğmeler kilitlenmez */
.sf-busy .sf-page-fit .sf-card button { pointer-events: auto; opacity: 1; }
.sf-detail { display: flex; flex-direction: column; gap: 14px; }
.sf-detail-info { min-width: 0; display: flex; flex-direction: column; gap: 6px; }
.sf-detail-name { font-weight: 700; font-size: 16px; line-height: 1.35; overflow-wrap: anywhere; }
.sf-detail .sf-price { font-size: 19px; }
.sf-detail .sf-brand { white-space: normal; }
.sf-detail-label { margin-top: 8px; font-size: 11.5px; font-weight: 700; letter-spacing: .04em; text-transform: uppercase; }
.sf-gallery { min-width: 0; display: flex; flex-direction: column; gap: 8px; }
.sf-gallery-frame { position: relative; }
.sf-gallery-track {
  display: flex; height: 210px; overflow-x: auto; overflow-y: hidden; border-radius: 14px; background: var(--sf-soft);
  scroll-snap-type: x mandatory; overscroll-behavior-x: contain; scrollbar-width: none;
}
.sf-gallery-track::-webkit-scrollbar { display: none; }
.sf-gallery-img { flex: 0 0 100%; min-width: 0; width: 100%; height: 100%; object-fit: contain; scroll-snap-align: center; scroll-snap-stop: always; }
.sf-gallery-nav {
  position: absolute; top: 50%; width: 36px; height: 36px; margin-top: -18px; padding: 0; border: 0; border-radius: 50%; background: #fff; color: var(--sf-text);
  display: flex; align-items: center; justify-content: center; box-shadow: 0 2px 8px rgba(16, 24, 40, .18); transition: opacity .15s ease;
}
.sf-gallery-nav:disabled { opacity: .35; }
.sf-gallery-nav .sf-icon svg { width: 18px; height: 18px; }
.sf-gallery-prev { left: 8px; }
.sf-gallery-next { right: 8px; }
.sf-thumbs { display: flex; gap: 8px; overflow-x: auto; scrollbar-width: none; }
.sf-thumbs::-webkit-scrollbar { display: none; }
.sf-thumb-btn { flex: 0 0 calc((100% - 32px) / 5); aspect-ratio: 1; padding: 0; border: 2px solid var(--sf-border); border-radius: 10px; overflow: hidden; background: var(--sf-soft); }
.sf-thumb-btn img { display: block; width: 100%; height: 100%; object-fit: cover; }
.sf-thumb-on { border-color: var(--sf-accent); }
.sf-gallery-nav:focus-visible, .sf-thumb-btn:focus-visible, .sf-chip:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: -1px; }
.sf-chips { display: flex; flex-wrap: wrap; gap: 8px; }
.sf-chip {
  min-height: 36px; padding: 6px 12px; border: 1px solid var(--sf-border); border-radius: 10px; background: var(--sf-bg); font-size: 13px; font-weight: 600;
  transition: border-color .15s ease, background .15s ease;
}
.sf-chip:hover:not(:disabled) { border-color: var(--sf-accent); }
.sf-chip:disabled { color: var(--sf-muted); text-decoration: line-through; opacity: .6; }
.sf-chip-on { border-color: var(--sf-accent); background: var(--sf-accent-soft); box-shadow: inset 0 0 0 1px var(--sf-accent); }
.sf-facts { display: flex; margin-top: 10px; border: 1px solid var(--sf-border); border-radius: 12px; overflow: hidden; }
.sf-fact { flex: 1; min-width: 0; padding: 10px 12px; font-weight: 600; font-size: 13.5px; overflow-wrap: anywhere; }
.sf-fact + .sf-fact { border-left: 1px solid var(--sf-border); }
.sf-fact-label { color: var(--sf-muted); font-size: 11px; font-weight: 700; letter-spacing: .05em; text-transform: uppercase; }

/* Ziyaretçi mesajının altında: yazarken baktığı ürün */
.sf-viewed {
  display: flex; align-items: center; gap: 8px; max-width: 82%; padding: 4px 10px 4px 4px; border: 1px solid var(--sf-border); border-radius: 10px;
  background: var(--sf-bg); color: var(--sf-muted); font-size: 12px;
}
.sf-viewed-img { width: 28px; height: 28px; flex: none; border-radius: 7px; object-fit: cover; background: var(--sf-soft); }
.sf-viewed-name { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }

.sf-input, .sf-select {
  width: 100%; min-height: 42px; padding: 9px 12px; border: 1px solid var(--sf-border); border-radius: 10px; background: var(--sf-bg); font-size: 14px;
  transition: border-color .15s ease, box-shadow .15s ease;
}
.sf-input:focus, .sf-select:focus { outline: none; border-color: var(--sf-accent); box-shadow: 0 0 0 3px var(--sf-accent-ring); }
textarea.sf-input { resize: vertical; }

.sf-line { display: flex; align-items: flex-start; gap: 12px; }
.sf-line + .sf-line { padding-top: 12px; border-top: 1px dashed var(--sf-border); }
.sf-thumb { width: 56px; height: 56px; flex: none; border: 1px solid var(--sf-border); border-radius: 10px; object-fit: cover; background: var(--sf-soft); }
.sf-line-info { flex: 1; min-width: 0; }
.sf-line-name { font-weight: 600; overflow-wrap: anywhere; }
.sf-line-controls { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-top: 8px; }
.sf-stepper { display: inline-flex; align-items: center; border: 1px solid var(--sf-border); border-radius: 10px; background: var(--sf-soft); }
.sf-stepper button { width: 34px; height: 34px; padding: 0; border: 0; border-radius: 9px; background: transparent; font-size: 18px; line-height: 1; }
.sf-stepper button:hover:not(:disabled) { background: var(--sf-bg); color: var(--sf-accent); }
.sf-stepper button:disabled { opacity: .35; }
.sf-qty { min-width: 44px; padding: 0 4px; text-align: center; font-weight: 600; font-size: 13px; }
.sf-remove { color: var(--sf-muted); }
.sf-remove:hover { color: var(--sf-danger); background: var(--sf-danger-soft); }
.sf-suggestions-title { font-size: 13px; font-weight: 700; }
.sf-suggestions { display: flex; flex-direction: column; gap: 10px; padding-top: 12px; border-top: 1px solid var(--sf-border); }
.sf-suggestion { align-items: center; }
.sf-suggestion-media { flex: none; padding: 0; border: 0; border-radius: 10px; background: none; cursor: pointer; line-height: 0; }
.sf-suggestion-media:focus-visible { outline: 3px solid var(--sf-accent-ring); outline-offset: 1px; }
.sf-suggestion-btn { flex: none; width: auto; min-width: 68px; padding-inline: 12px; }
.sf-total { display: flex; justify-content: space-between; gap: 8px; padding-top: 12px; border-top: 1px solid var(--sf-border); font-weight: 700; font-size: 15px; }

.sf-form { display: flex; flex-direction: column; gap: 12px; }
.sf-consent { align-items: flex-start; color: var(--sf-muted); cursor: pointer; display: flex; font-size: 12px; gap: 8px; line-height: 1.45; }
.sf-consent input { accent-color: var(--sf-accent); flex: none; height: 18px; margin: 0; width: 18px; }
.sf-stop-reminders { align-self: center; background: none; border: 0; color: var(--sf-muted); cursor: pointer; font: inherit; font-size: 12px; min-height: 36px; padding: 0 8px; text-decoration: underline; }
.sf-stop-reminders:focus-visible { border-radius: 3px; outline: 2px solid var(--sf-accent-ring); outline-offset: 2px; }
.sf-privacy { color: var(--sf-muted); font-size: 12px; line-height: 1.45; }
.sf-privacy a, .sf-consent a { color: inherit; font-weight: 600; text-decoration: underline; }
.sf-privacy a:focus-visible, .sf-consent a:focus-visible { border-radius: 3px; outline: 2px solid var(--sf-accent-ring); outline-offset: 2px; }
.sf-field { display: flex; flex-direction: column; gap: 5px; min-width: 0; }
.sf-field > span { color: var(--sf-muted); font-size: 12px; font-weight: 600; }
.sf-grid-2 { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
.sf-grid-3 { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
.sf-more summary { cursor: pointer; padding: 6px 0; color: var(--sf-accent); font-size: 13px; font-weight: 600; }
.sf-more summary:focus-visible { border-radius: 3px; outline: 2px solid var(--sf-accent-ring); outline-offset: 2px; }
.sf-size { display: flex; align-items: center; gap: 12px; }
.sf-size-badge {
  display: flex; align-items: center; justify-content: center; flex: none; min-width: 56px; height: 56px; padding: 0 12px;
  border-radius: 14px; background: var(--sf-accent-soft); color: var(--sf-accent); font-size: 22px; font-weight: 800;
}
.sf-size-info { min-width: 0; }
.sf-size-info .sf-line-name { overflow-wrap: anywhere; }
.sf-size-reasons { margin: 0; padding-left: 18px; color: var(--sf-muted); font-size: 12.5px; line-height: 1.5; }
.sf-size-alt { font-size: 13px; line-height: 1.45; }
.sf-delivery-date { font-size: 15px; font-weight: 700; line-height: 1.35; }
.sf-delivery-product { overflow-wrap: anywhere; }
.sf-delivery-note {
  display: flex; align-items: center; gap: 8px; padding: 8px 10px; border-radius: 10px;
  background: var(--sf-accent-soft); color: var(--sf-accent); font-size: 13px; font-weight: 600; line-height: 1.4;
}
.sf-tryon-img { display: block; width: 100%; max-width: 320px; border: 1px solid var(--sf-border); border-radius: 14px; overflow: hidden; background: var(--sf-soft); line-height: 0; }
.sf-tryon-img img { display: block; width: 100%; height: auto; max-height: 460px; object-fit: contain; }
.sf-tryon-measures { display: flex; flex-direction: column; gap: 12px; }
.sf-tryon-photo { display: flex; flex-direction: column; align-items: center; gap: 8px; text-align: center; }
.sf-tryon-preview img { display: block; max-width: 140px; max-height: 200px; border: 1px solid var(--sf-border); border-radius: 12px; object-fit: cover; background: var(--sf-soft); }
.sf-tryon-wait { display: flex; align-items: center; gap: 8px; color: var(--sf-accent); font-size: 13px; line-height: 1.4; }
.sf-tryon-done { color: var(--sf-muted); }
.sf-order { display: flex; flex-direction: column; gap: 10px; }
.sf-order + .sf-order { padding-top: 12px; border-top: 1px solid var(--sf-border); }
.sf-order-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 6px 10px; }
.sf-order-no { font-weight: 700; overflow-wrap: anywhere; }
.sf-order-state { max-width: 100%; padding: 4px 10px; border-radius: 999px; background: var(--sf-accent-soft); color: var(--sf-accent); font-size: 12.5px; font-weight: 700; overflow-wrap: anywhere; }
.sf-order-delivered { background: var(--sf-success-soft); color: var(--sf-success); }
.sf-order-cancelled, .sf-order-refunded { background: var(--sf-danger-soft); color: var(--sf-danger); }
.sf-order-cancel_requested { background: var(--sf-soft); color: var(--sf-muted); }
.sf-order-cancel { display: flex; flex-direction: column; gap: 10px; }
.sf-order-return { display: flex; flex-direction: column; gap: 10px; }
.sf-order-cancel.sf-stale, .sf-order-return.sf-stale, .sf-operator-ask.sf-stale, .sf-lead-form.sf-stale { display: none; }
.sf-return-item { border: 1px solid var(--sf-border); border-radius: 12px; transition: border-color .15s ease; }
.sf-return-selected { border-color: var(--sf-accent); }
.sf-return-head { display: flex; align-items: center; gap: 12px; padding: 10px 12px; cursor: pointer; }
.sf-return-head > input { flex: none; width: 18px; height: 18px; accent-color: var(--sf-accent); }
.sf-return-detail { padding: 0 12px 12px; }
.sf-return-quantity { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; }
.sf-return-photos { display: flex; flex-wrap: wrap; align-items: center; gap: 14px; padding-top: 6px; }
.sf-return-add { flex: none; }
.sf-return-rules { margin: 0; padding: 4px 0 0 18px; color: var(--sf-muted); font-size: 12.5px; line-height: 1.5; overflow-wrap: anywhere; }
.sf-return-rules li + li { margin-top: 4px; }
.sf-order-cancel-open { padding: 12px; border-radius: 10px; background: var(--sf-danger-soft); font-size: 13px; line-height: 1.45; overflow-wrap: anywhere; }
.sf-btn.sf-btn-cancel { color: var(--sf-danger); }
.sf-btn.sf-btn-cancel:hover:not(:disabled) { border-color: var(--sf-danger); color: var(--sf-danger); }
.sf-order-cargo { display: flex; align-items: flex-start; gap: 8px; padding: 10px 12px; border-radius: 10px; background: var(--sf-soft); font-size: 13px; overflow-wrap: anywhere; }
.sf-order-cargo .sf-icon { flex: none; margin-top: 1px; color: var(--sf-muted); }
.sf-order-cargo .sf-icon svg { width: 16px; height: 16px; }
.sf-order-cargo > div { min-width: 0; }
.sf-order-cargo-info { flex: 1; }
.sf-track { margin-top: 10px; padding-top: 10px; border-top: 1px solid var(--sf-border); }
.sf-track-title { margin-bottom: 8px; color: var(--sf-muted); font-size: 12px; font-weight: 700; letter-spacing: .02em; text-transform: uppercase; }
.sf-track-list { margin: 0; padding: 0; list-style: none; }
.sf-track-item { position: relative; display: flex; gap: 10px; padding-bottom: 12px; animation: sf-rise .25s ease both; }
.sf-track-item::before { content: ''; position: absolute; left: 5px; top: 15px; bottom: 1px; width: 2px; border-radius: 1px; background: var(--sf-border); }
.sf-track-item:last-child { padding-bottom: 0; }
.sf-track-item:last-child::before { display: none; }
.sf-track-item:has(+ .sf-track-item[hidden]) { padding-bottom: 0; }
.sf-track-item:has(+ .sf-track-item[hidden])::before { display: none; }
.sf-track-dot { flex: none; width: 12px; height: 12px; margin-top: 3px; border: 2px solid var(--sf-border); border-radius: 50%; background: var(--sf-bg); }
.sf-track-current .sf-track-dot { border-color: var(--sf-accent); background: var(--sf-accent); box-shadow: 0 0 0 3px var(--sf-accent-ring); }
.sf-track-current.sf-track-delivered .sf-track-dot { border-color: var(--sf-success); background: var(--sf-success); box-shadow: 0 0 0 3px var(--sf-success-soft); }
.sf-track-body { min-width: 0; display: flex; flex-direction: column; gap: 2px; line-height: 1.35; }
.sf-track-status { font-weight: 600; }
.sf-track-current .sf-track-status { color: var(--sf-accent); }
.sf-track-current.sf-track-delivered .sf-track-status { color: var(--sf-success); }
.sf-btn.sf-track-more { margin: 4px 0 -6px -10px; font-size: 13px; }
.sf-track-more .sf-icon svg { width: 15px; height: 15px; }
.sf-options { display: flex; flex-direction: column; gap: 8px; }
.sf-option {
  display: flex; align-items: flex-start; gap: 10px; padding: 12px; border: 1px solid var(--sf-border); border-radius: 12px; cursor: pointer;
  transition: border-color .15s ease, background .15s ease;
}
.sf-option:hover { border-color: var(--sf-accent); }
.sf-option input { margin-top: 3px; accent-color: var(--sf-accent); }
.sf-option-selected { border-color: var(--sf-accent); background: var(--sf-accent-soft); box-shadow: inset 0 0 0 1px var(--sf-accent); }
.sf-option-name { font-weight: 600; }
.sf-pre { padding: 10px 12px; border-radius: 10px; background: var(--sf-soft); white-space: pre-wrap; overflow-wrap: anywhere; }
.sf-section { display: flex; flex-direction: column; gap: 2px; padding-top: 12px; border-top: 1px solid var(--sf-border); overflow-wrap: anywhere; }
.sf-section-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.sf-section-title { color: var(--sf-muted); font-size: 11.5px; font-weight: 700; letter-spacing: .04em; text-transform: uppercase; }
.sf-coupon-code { display: flex; align-items: center; justify-content: space-between; gap: 8px; padding: 6px 6px 6px 14px; border: 1.5px dashed var(--sf-accent); border-radius: 10px; background: var(--sf-accent-soft); }
.sf-coupon-code strong { min-width: 0; overflow-wrap: anywhere; font-size: 16px; letter-spacing: .06em; user-select: all; }
.sf-coupon-code .sf-btn { flex: none; }
.sf-copy-area { position: fixed; opacity: 0; pointer-events: none; }
.sf-notice { padding: 10px 12px; border-radius: 10px; background: var(--sf-soft); color: var(--sf-muted); font-size: 12.5px; }
.sf-changes, .sf-stock { display: flex; align-items: flex-start; gap: 8px; padding: 10px 12px; border-radius: 10px; font-size: 12.5px; overflow-wrap: anywhere; }
.sf-changes { background: var(--sf-danger-soft); }
.sf-stock { background: var(--sf-success-soft); }
.sf-changes .sf-icon, .sf-stock .sf-icon { flex: none; margin-top: 1px; color: var(--sf-danger); }
.sf-stock .sf-icon { color: var(--sf-success); }
.sf-changes .sf-icon svg, .sf-stock .sf-icon svg { width: 16px; height: 16px; }
.sf-changes > div, .sf-stock > div { min-width: 0; }
.sf-changes > div > div { margin-top: 4px; }
.sf-stale .sf-stock-hint { display: none; }
.sf-result-head { display: flex; align-items: center; gap: 12px; }
.sf-result-icon { width: 44px; height: 44px; flex: none; border-radius: 50%; display: flex; align-items: center; justify-content: center; background: var(--sf-accent-soft); color: var(--sf-accent); }
.sf-result-sent .sf-result-icon { background: var(--sf-gradient); color: var(--sf-accent-text); box-shadow: 0 8px 18px -8px var(--sf-accent-shadow); }
.sf-result-failed .sf-result-icon { background: var(--sf-danger-soft); color: var(--sf-danger); }

/* Puanlama: sohbetin altındaki kart ve başlıktaki yıldız */
.sf-rating { align-self: center; width: 100%; max-width: 440px; animation: sf-rise .3s ease-out; }
.sf-rating-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.sf-rating-close { margin: -6px -6px -6px 0; color: var(--sf-muted); }
.sf-rating-close:hover { background: var(--sf-soft); color: var(--sf-text); }
.sf-stars { display: flex; justify-content: center; }
.sf-star { position: relative; display: flex; align-items: center; justify-content: center; width: 48px; height: 48px; border-radius: 12px; color: #d1d5db; transition: color .15s, transform .15s; }
label.sf-star { cursor: pointer; }
label.sf-star:hover { transform: scale(1.12); }
.sf-star .sf-icon svg { width: 32px; height: 32px; fill: currentColor; stroke-width: 1.5; }
.sf-star-on { color: #f5a524; }
.sf-star input { position: absolute; inset: 0; width: 100%; height: 100%; opacity: 0; cursor: pointer; }
.sf-star:focus-within { outline: 3px solid var(--sf-accent-ring); outline-offset: -3px; }
.sf-rating-label { min-height: 21px; text-align: center; font-weight: 600; }
.sf-rating-details { display: flex; flex-direction: column; gap: 10px; }
.sf-rating-done { align-items: center; text-align: center; }
.sf-rating-done .sf-star { width: 30px; height: 30px; }
.sf-rating-done .sf-star .sf-icon svg { width: 24px; height: 24px; }
.sf-rated .sf-icon svg { fill: currentColor; }

/* ---- Temalar (config.themeCode): Klasik yukarıdaki görünümdür, diğerleri yalnız farklarını yazar. Başlığın ve yazma
   alanının üst / alt iç boşluğu değiştirilmez: telefonda ekranın çentik payı oradadır. ---- */

/* Butik: düz renk başlık, keskin köşeler, ince yazı; asistan simgesi yok */
.sf-theme-boutique {
  --sf-text: #0a0a0a; --sf-muted: #616161; --sf-border: #d4d4d4; --sf-soft: #f6f6f6; --sf-gradient: var(--sf-accent);
  --sf-shadow-sm: none; --sf-shadow-md: none;
  font-family: "Helvetica Neue", "Segoe UI", Roboto, Helvetica, Arial, sans-serif; font-weight: 300;
}
.sf-theme-boutique :is(.sf-teaser, .sf-teaser::after, .sf-bubble, .sf-typing, .sf-card, .sf-btn, .sf-shortcut, .sf-input, .sf-select, .sf-send, .sf-attach,
  .sf-icon-btn, .sf-chip, .sf-option, .sf-return-item, .sf-stepper, .sf-stepper button, .sf-thumb, .sf-thumb-btn, .sf-gallery-track, .sf-gallery-nav, .sf-tag, .sf-facts, .sf-pre,
  .sf-notice, .sf-changes, .sf-stock, .sf-viewed, .sf-viewed-img, .sf-photo, .sf-photo-thumb img, .sf-doc-thumb, .sf-photo-missing, .sf-video, .sf-file, .sf-voice, .sf-voice-btn, .sf-recorder, .sf-reactions, .sf-reacted, .sf-preview, .sf-quote, .sf-system, .sf-sheet, .sf-page,
  .sf-chat-open, .sf-chat-count, .sf-card-title .sf-icon, .sf-composer-box) { border-radius: 0; }
.sf-theme-boutique :is(.sf-panel, .sf-page-fit, .sf-size-badge, .sf-tryon-img, .sf-tryon-preview img) { border-radius: 0; }
.sf-theme-boutique :is(.sf-btn-primary, .sf-btn-primary:hover, .sf-send, .sf-avatar, .sf-teaser-icon, .sf-tag, .sf-result-icon) { box-shadow: none; }
.sf-theme-boutique .sf-header::before, .sf-theme-boutique .sf-header::after { content: none; }
.sf-theme-boutique .sf-chat-header { padding-left: 10px; }
.sf-theme-boutique .sf-chat-header .sf-title { font-size: 16px; font-weight: 400; letter-spacing: .05em; text-transform: uppercase; }
.sf-theme-boutique :is(.sf-chat-header .sf-avatar, .sf-chat-header .sf-subtitle, .sf-list-header .sf-avatar, .sf-hero, .sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar, .sf-chat .sf-avatar) { display: none; }
.sf-theme-boutique.sf-has-logo .sf-chat-header .sf-avatar { display: inline-flex; border-radius: 0; background: transparent; }
.sf-theme-boutique.sf-has-logo .sf-chat-header .sf-online { display: none; }
.sf-theme-boutique.sf-has-subtitle .sf-chat-header .sf-subtitle { display: block; }
.sf-theme-boutique .sf-list-header { background: var(--sf-bg); }
.sf-theme-boutique .sf-icon svg { stroke-width: 1.4; }
.sf-theme-boutique .sf-messages { background: var(--sf-bg); }
.sf-theme-boutique .sf-thread { padding-left: 16px; padding-right: 16px; }
.sf-theme-boutique .sf-msg .sf-bubble { padding: 12px 14px; }
.sf-theme-boutique :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme-boutique .sf-typing { border: 1px solid var(--sf-border); }
.sf-theme-boutique .sf-msg-visitor .sf-bubble { box-shadow: none; }
.sf-theme-boutique .sf-meta, .sf-theme-boutique .sf-sender, .sf-theme-boutique .sf-feedback-btn:first-child { padding-left: 0; }
.sf-theme-boutique :is(strong, .sf-title, .sf-card-title, .sf-chat-title, .sf-product-name, .sf-line-name, .sf-detail-name, .sf-option-name, .sf-total, .sf-sheet-head, .sf-page-title) { font-weight: 500; }
.sf-theme-boutique :is(.sf-price, .sf-detail .sf-price) { font-weight: 400; }
/* Küçük gri yazı ince yazıda silik kalır. */
.sf-theme-boutique :is(.sf-muted, .sf-meta, .sf-subtitle, .sf-chat-sub, .sf-feedback-btn, .sf-footnote, .sf-powered) { font-weight: 400; }
.sf-theme-boutique :is(.sf-btn, .sf-shortcut, .sf-chip, .sf-petal, .sf-teaser-body) { font-weight: 400; letter-spacing: .04em; }
.sf-theme-boutique .sf-thread > .sf-shortcuts { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; padding-left: 0; }
.sf-theme-boutique .sf-thread > .sf-shortcuts > :last-child:nth-child(odd) { grid-column: 1 / -1; }
.sf-theme-boutique .sf-shortcut {
  min-height: 48px; justify-content: center; padding: 8px 12px; border-color: var(--sf-border); background: var(--sf-bg); color: var(--sf-text);
  font-size: 13px; text-align: center;
}
.sf-theme-boutique .sf-shortcut:hover { border-color: var(--sf-accent); }
.sf-theme-boutique .sf-thread .sf-shortcut .sf-icon { display: none; }
.sf-theme-boutique .sf-composer { border-top-color: transparent; }
.sf-theme-boutique .sf-composer-box { padding: 8px 0 0; border: 0; border-top: 1px solid var(--sf-text); background: transparent; }
.sf-theme-boutique .sf-composer-box:focus-within { border-color: var(--sf-accent); background: transparent; box-shadow: none; }
.sf-theme-boutique .sf-send { width: 44px; height: 44px; }
.sf-theme-boutique .sf-send:not(:disabled):hover { transform: none; opacity: .85; }
.sf-theme-boutique .sf-attach { height: 44px; }
.sf-theme-boutique .sf-product:hover { transform: none; border-color: var(--sf-accent); }

/* Yumuşak: açık renk başlık, çok yuvarlak hatlar */
.sf-theme-soft { --sf-soft: #f7f8fa; --sf-border: #eaecf0; --sf-gradient: var(--sf-accent); }
.sf-theme-soft .sf-chat-header { background: linear-gradient(var(--sf-accent-soft), var(--sf-accent-soft)), var(--sf-bg); color: var(--sf-text); }
.sf-theme-soft .sf-header::before, .sf-theme-soft .sf-header::after { content: none; }
.sf-theme-soft .sf-header .sf-avatar { border-radius: 50%; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme-soft .sf-online { box-shadow: 0 0 0 2px var(--sf-bg); }
.sf-theme-soft .sf-chat-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme-soft .sf-header .sf-icon-btn { border-radius: 50%; }
.sf-theme-soft .sf-chat-header .sf-icon-btn:hover { background: var(--sf-accent-soft); }
.sf-theme-soft .sf-messages { background: var(--sf-bg); }
.sf-theme-soft .sf-msg .sf-bubble { padding: 11px 16px; border-radius: 22px; }
.sf-theme-soft .sf-msg-assistant .sf-bubble, .sf-theme-soft .sf-typing { background: var(--sf-accent-soft); border-radius: 22px 22px 22px 6px; box-shadow: none; }
.sf-theme-soft .sf-msg-operator .sf-bubble { background: var(--sf-soft); border-radius: 22px 22px 22px 6px; box-shadow: none; }
.sf-theme-soft .sf-msg-visitor .sf-bubble { border-radius: 22px 22px 6px 22px; box-shadow: none; }
.sf-theme-soft :is(.sf-btn, .sf-shortcut, .sf-chip) { border-radius: 999px; }
.sf-theme-soft .sf-card { border-radius: 22px; }
.sf-theme-soft :is(.sf-input, .sf-select, .sf-option) { border-radius: 16px; }
.sf-theme-soft .sf-composer { border-top-color: transparent; }

/* Koyu: koyu zemin; vurgu rengi zeminde okunacak kadar açılır (applyAccent) */
.sf-theme-dark {
  --sf-text: #f1f3f5; --sf-muted: #a3a9b4; --sf-border: #343841; --sf-bg: ${DARK_SURFACE}; --sf-soft: #121317; --sf-gradient: var(--sf-accent);
  --sf-danger: #ff8f87; --sf-danger-soft: rgba(255, 110, 100, .14); --sf-success: #5dd39e; --sf-success-soft: rgba(93, 211, 158, .12);
  --sf-shadow-sm: none; --sf-shadow-md: 0 10px 24px -8px rgba(0, 0, 0, .6); color-scheme: dark;
}
.sf-theme-dark .sf-panel { box-shadow: 0 24px 56px -12px rgba(0, 0, 0, .55), 0 0 0 1px rgba(255, 255, 255, .1); }
.sf-theme-dark .sf-teaser { box-shadow: 0 18px 40px -12px rgba(0, 0, 0, .55), 0 0 0 1px rgba(255, 255, 255, .1); }
.sf-theme-dark .sf-chat-header { background: var(--sf-bg); color: var(--sf-text); border-bottom: 1px solid var(--sf-border); }
.sf-theme-dark .sf-header::before, .sf-theme-dark .sf-header::after { content: none; }
.sf-theme-dark .sf-header .sf-avatar { background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme-dark .sf-online { box-shadow: 0 0 0 2px var(--sf-bg); }
.sf-theme-dark :is(.sf-msg-visitor .sf-bubble, .sf-btn-primary, .sf-send, .sf-avatar) { box-shadow: none; }
.sf-theme-dark :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme-dark .sf-typing { background: #24272e; }
.sf-theme-dark .sf-msg-operator .sf-avatar { background: #24272e; }
.sf-theme-dark :is(.sf-btn-danger, .sf-tag:not(.sf-tag-muted)) { background: #c62828; color: #fff; }
.sf-theme-dark .sf-gallery-nav { color: #111827; }
.sf-theme-dark .sf-star:not(.sf-star-on) { color: #4b505b; }
.sf-theme-dark .sf-sheet-head::before { background: #4b505b; }
.sf-theme-dark :is(.sf-messages, .sf-chats, .sf-sheet-body, .sf-carousel) { scrollbar-color: rgba(255, 255, 255, .25) transparent; }

/* Cam: buzlu cam pencere (arkasındaki site bulanık görünür), renkli başlık yok, yuvarlak beyaz düğmeler, hap biçimli yazma
   alanı; açılışta ürün kartları (.sf-showcase). Düğme vurgu renginde yarı saydamdır; çubuk biçiminde simge yazının solundadır */
.sf-theme-glass { --sf-gradient: var(--sf-accent); --sf-glass: rgba(255, 255, 255, .78); --sf-hero-ink: #5b5f66; }
.sf-theme-glass .sf-launcher {
  background: var(--sf-accent); background: color-mix(in srgb, var(--sf-accent) 78%, transparent);
  -webkit-backdrop-filter: blur(12px); backdrop-filter: blur(12px);
  box-shadow: 0 2px 2px -1px rgba(0, 0, 0, .05), 0 4px 8px -2px rgba(0, 0, 0, .06), 0 5px 16px -2.5px rgba(0, 0, 0, .08), 0 0 0 1px rgba(0, 0, 0, .08);
}
.sf-theme-glass .sf-launcher:hover { box-shadow: 0 12px 26px -10px rgba(0, 0, 0, .35), 0 0 0 1px rgba(0, 0, 0, .08); }
.sf-theme-glass.sf-bar .sf-launcher, .sf-theme-glass.sf-bar .sf-spot {
  min-width: 0; height: 50px; padding: 0 18px; border-radius: 12px; flex-direction: row-reverse; justify-content: center; gap: 8px;
}
.sf-theme-glass.sf-bar .sf-launcher::after { border-radius: 12px; }
.sf-theme-glass .sf-launcher-title { font-size: 15px; font-weight: 500; letter-spacing: 0; text-transform: none; }
.sf-theme-glass .sf-panel {
  width: 440px; border-radius: 16px;
  background: radial-gradient(90% 60% at 50% 0%, rgba(255, 255, 255, .9), transparent), radial-gradient(90% 60% at 50% 100%, rgba(255, 255, 255, .9), transparent), var(--sf-glass);
  -webkit-backdrop-filter: blur(24px) saturate(1.6); backdrop-filter: blur(24px) saturate(1.6);
  box-shadow: 0 24px 56px -12px rgba(0, 0, 0, .3), inset 0 0 0 1px rgba(255, 255, 255, .7);
}
@supports not ((backdrop-filter: blur(1px)) or (-webkit-backdrop-filter: blur(1px))) { .sf-theme-glass .sf-panel { --sf-glass: rgba(255, 255, 255, .97); } }
.sf-theme-glass .sf-header { background: transparent; color: var(--sf-text); }
.sf-theme-glass .sf-header::before, .sf-theme-glass .sf-header::after { content: none; }
.sf-theme-glass .sf-list-header { border-bottom-color: rgba(0, 0, 0, .06); }
.sf-theme-glass .sf-header .sf-avatar { width: 36px; height: 36px; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme-glass .sf-header .sf-avatar .sf-icon svg { width: 18px; height: 18px; }
.sf-theme-glass .sf-online { box-shadow: 0 0 0 2px #fff; }
.sf-theme-glass .sf-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme-glass .sf-head-actions { gap: 8px; }
.sf-theme-glass .sf-header .sf-icon-btn:not(.sf-back) {
  border-radius: 50%; background: #fff; color: #3b3b3b; box-shadow: 0 2px 6px rgba(0, 0, 0, .06), 0 0 0 1px rgba(0, 0, 0, .04);
}
.sf-theme-glass .sf-header .sf-icon-btn:not(.sf-back):hover { background: #fff; color: var(--sf-text); box-shadow: 0 4px 12px rgba(0, 0, 0, .1), 0 0 0 1px rgba(0, 0, 0, .06); }
.sf-theme-glass .sf-header .sf-back:hover { background: rgba(0, 0, 0, .05); }
.sf-theme-glass .sf-header .sf-icon-btn .sf-icon svg { width: 16px; height: 16px; }
.sf-theme-glass :is(.sf-messages, .sf-composer, .sf-list-foot) { background: transparent; }
.sf-theme-glass :is(.sf-composer, .sf-list-foot) { border-top-color: transparent; }
.sf-theme-glass :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { display: none; }
.sf-theme-glass :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme-glass .sf-typing {
  background: rgba(255, 255, 255, .92); box-shadow: 0 1px 2px rgba(0, 0, 0, .04), 0 0 0 1px rgba(0, 0, 0, .04);
}
.sf-theme-glass .sf-msg-visitor .sf-bubble { box-shadow: none; }
.sf-theme-glass .sf-thread > .sf-shortcuts { padding-left: 0; }
.sf-theme-glass .sf-shortcut {
  min-height: 36px; padding: 7px 14px; border-color: rgba(0, 0, 0, .1); border-radius: 999px; background: rgba(255, 255, 255, .9);
  color: var(--sf-text); font-weight: 500; box-shadow: 0 1px 2px rgba(0, 0, 0, .04);
}
.sf-theme-glass .sf-shortcut:hover { border-color: rgba(0, 0, 0, .3); }
.sf-theme-glass .sf-shortcut .sf-icon { color: var(--sf-muted); }
.sf-theme-glass .sf-composer-box {
  padding: 6px 6px 6px 18px; border-color: rgba(0, 0, 0, .08); border-radius: 26px; background: #fff;
  box-shadow: 0 6px 20px -8px rgba(0, 0, 0, .18), inset 0 -1px 2px rgba(0, 0, 0, .04);
}
.sf-theme-glass .sf-composer-box:focus-within { border-color: rgba(0, 0, 0, .2); background: #fff; box-shadow: 0 6px 20px -8px rgba(0, 0, 0, .18), 0 0 0 4px var(--sf-accent-ring); }
.sf-theme-glass .sf-send { box-shadow: none; }
.sf-theme-glass .sf-hero { flex-direction: row; align-items: center; gap: 14px; padding: 6px 2px 4px; text-align: left; }
.sf-theme-glass .sf-hero > .sf-avatar { display: none; }
.sf-theme-glass .sf-hero-copy { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 6px; }
.sf-theme-glass .sf-hero-title { color: var(--sf-hero-ink); font-size: 22px; line-height: 1.25; letter-spacing: -.01em; }
.sf-theme-glass .sf-hero-text { max-width: none; color: var(--sf-text); font-size: 13.5px; }

/* Tam ekran (masaüstü) */
.sf-full .sf-panel, .sf-full.sf-left .sf-panel, .sf-full.sf-lifted .sf-panel {
  top: 0; right: 0; bottom: 0; left: 0; width: 100%; max-width: none; height: 100%; max-height: none; border-radius: 0; animation: sf-fade .2s ease-out;
}
.sf-open.sf-full .sf-launcher { display: none; }
@media (min-width: 481px) {
  .sf-full .sf-header { padding: 14px 16px 14px 24px; }
  .sf-full .sf-chat-header { padding-left: 12px; }
  .sf-full .sf-chats-inner { padding: 18px 24px; }
  .sf-full .sf-detail { display: grid; grid-template-columns: minmax(0, 1.1fr) minmax(0, 1fr); gap: 28px; align-items: start; }
  .sf-full .sf-gallery-track { height: min(520px, 52vh); }
  .sf-full .sf-sheet-body { padding: 22px 24px; }
  .sf-full .sf-thread { padding: 28px 24px 32px; gap: 18px; }
  .sf-full .sf-bubble { max-width: 72%; }
  .sf-full .sf-msg-body > .sf-card { max-width: 560px; }
  .sf-full .sf-carousel { flex-wrap: wrap; overflow: visible; scroll-snap-type: none; }
  .sf-full .sf-product { flex: 0 0 calc((100% - 24px) / 3); }
  .sf-full .sf-carousel > .sf-product:only-child { flex-basis: 300px; }
  .sf-full .sf-composer { padding: 14px 24px 12px; }
}

/* Dokunmatik cihazda yazı 16px: iPhone Safari daha küçük yazıda alana odaklanınca sayfayı yakınlaştırır */
@media (hover: hover) { .sf-teaser .sf-shortcuts { display: none; } }
@media (pointer: coarse) { .sf-input, .sf-select, .sf-composer textarea { font-size: 16px; } }

/* Telefon: sohbet her zaman tam ekran */
@media (max-width: 480px) {
  .sf-launcher, .sf-spot { right: 16px; width: 56px; height: 56px; }
  .sf-launcher { bottom: calc(16px + var(--sf-lift, 0px)); }
  .sf-spot { bottom: 16px; }
  .sf-bar { --sf-edge: 16px; }
  .sf-left .sf-launcher, .sf-left .sf-spot { right: auto; left: 16px; }
  .sf-fan { bottom: calc(44px + var(--sf-lift, 0px)); right: 44px; }
  .sf-left .sf-fan { right: auto; left: 44px; }
  .sf-teaser { bottom: calc(20px + var(--sf-lift, 0px)); right: 84px; max-width: calc(100vw - 100px); transform-origin: calc(100% + 40px) calc(100% - 24px); }
  .sf-left .sf-teaser { right: auto; left: 84px; transform-origin: -40px calc(100% - 24px); }
  .sf-panel, .sf-left .sf-panel, .sf-lifted .sf-panel {
    top: 0; right: 0; bottom: 0; left: 0; width: 100%; max-width: none; height: 100%; max-height: none; border-radius: 0; animation: sf-fade .2s ease-out;
  }
  .sf-open .sf-launcher { display: none; }
  .sf-expand { display: none; }
  .sf-header { padding-top: calc(14px + env(safe-area-inset-top, 0px)); }
  .sf-composer, .sf-list-foot { padding-bottom: calc(10px + env(safe-area-inset-bottom, 0px)); }
  .sf-sheet-layer { padding-top: calc(12px + env(safe-area-inset-top, 0px)); }
  .sf-page-layer { padding: 0; }
  .sf-page { max-height: none; border-radius: 0; }
  .sf-page-layer:has(> .sf-page-fit) { padding: 12px; }
  .sf-page-fit { max-height: 100%; border-radius: 16px; }
  .sf-theme-boutique .sf-page-fit { border-radius: 0; }
  .sf-page-head { padding-top: calc(8px + env(safe-area-inset-top, 0px)); }
  .sf-page-fit .sf-page-head { padding-top: 8px; }
  .sf-gallery-track, .sf-full .sf-gallery-track { height: min(calc(100vw - 32px), 38vh); }
  .sf-showcase { width: 128px; height: 170px; }
  .sf-polaroid { width: 86px; }
  .sf-polaroid:only-child { left: 21px; }
}

@keyframes sf-found { 0%, 60% { background: var(--sf-accent-ring); } 100% { background: transparent; } }
@keyframes sf-blink { 50% { opacity: .25; } }
@keyframes sf-spin { to { transform: rotate(360deg); } }
@keyframes sf-pop { from { opacity: 0; transform: translateY(16px) scale(.96); } to { opacity: 1; transform: none; } }
@keyframes sf-fade { from { opacity: 0; } to { opacity: 1; } }
@keyframes sf-sheet-in { from { transform: translateY(100%); } }
@keyframes sf-rise { from { opacity: 0; transform: translateY(8px); } to { opacity: 1; transform: none; } }
@keyframes sf-turn { from { opacity: 0; transform: rotate(-90deg) scale(.6); } to { opacity: 1; transform: none; } }
@keyframes sf-pulse { 0% { box-shadow: 0 0 0 0 var(--sf-accent-shadow); } 100% { box-shadow: 0 0 0 18px transparent; } }
@keyframes sf-bounce { 0%, 60%, 100% { transform: translateY(0); opacity: .35; } 30% { transform: translateY(-4px); opacity: 1; } }
@keyframes sf-wiggle {
  0%, 70%, 100% { transform: none; } 74% { transform: rotate(-16deg) scale(1.12); } 78% { transform: rotate(13deg) scale(1.12); }
  82% { transform: rotate(-9deg) scale(1.06); } 86% { transform: rotate(5deg); } 90% { transform: none; }
}
@keyframes sf-teaser-in { from { opacity: 0; transform: scale(.15); } 55% { opacity: 1; } to { opacity: 1; transform: none; } }
@keyframes sf-teaser-out { to { opacity: 0; transform: scale(.15); } }
@media (prefers-reduced-motion: reduce) { *, *::before, *::after { animation: none !important; transition: none !important; } }
`;

  // ---------------------------------------------------------------------------------------------------------------
  // Depolama (gizli sekme / engelli depolamada sessizce bellekte çalışır)
  // ---------------------------------------------------------------------------------------------------------------

  const prefix = `bgz-sf:${publicKey}:`;
  const storage = (area) => ({
    get: (key) => { try { return window[area].getItem(prefix + key); } catch (e) { return null; } },
    set: (key, value) => { try { window[area].setItem(prefix + key, value); } catch (e) { /* depolama kapalı */ } },
    remove: (key) => { try { window[area].removeItem(prefix + key); } catch (e) { /* depolama kapalı */ } },
  });
  const local = storage('localStorage');
  const tab = storage('sessionStorage');

  // ---------------------------------------------------------------------------------------------------------------
  // API
  // ---------------------------------------------------------------------------------------------------------------

  class ChatError extends Error {
    constructor(message, status, code) {
      super(message);
      this.status = status;
      this.code = code;
    }
  }

  /** Bu tarayıcı test modundaki sohbeti görür: panelin önizlemesi ya da sitede ?bgz_test=1 ile açıldı. */
  function isTester() {
    return isPreview || local.get('test') === '1';
  }

  /** Uç adresi; test eden tarayıcının isteği test bayrağı taşır (başlık değil: CORS ön isteği değişmesin). */
  function apiUrl(path) {
    return `${apiBase}/storefront-chat/${path}${isTester() ? '?test=1' : ''}`;
  }

  /** Adresteki ?bgz_test=1 bu tarayıcıyı test edenlere ekler, 0 çıkarır; parametre adresten silinir. */
  function readTestParam() {
    if (isPreview) return;
    try {
      const url = new URL(window.location.href);
      const value = url.searchParams.get(TEST_PARAM);
      if (value === null) return;
      if (value === '1') local.set('test', '1');
      else local.remove('test');
      url.searchParams.delete(TEST_PARAM);
      window.history.replaceState(window.history.state, '', url.pathname + url.search + url.hash);
    } catch (e) { /* adres okunamadı */ }
  }

  async function post(path, body) {
    let response;
    try {
      response = await fetch(apiUrl(path), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
        credentials: 'omit',
      });
    } catch (e) {
      throw new ChatError('Bağlantı kurulamadı; internet bağlantınızı kontrol edip tekrar deneyin.', 0, null);
    }

    let json = null;
    try { json = await response.json(); } catch (e) { json = null; }

    if (!response.ok) {
      const code = (json && json.errorCode) || null;
      if (code === WIDGET_UNAVAILABLE) local.remove('config');
      // Yalnız sohbetin kendi hata mesajları gösterilir; iç hatalar genel metinle.
      const own = (code && code.indexOf('STOREFRONT_') === 0) || response.status === 429;
      throw new ChatError(own && json && json.message ? json.message : GENERIC_ERROR, response.status, code);
    }
    return json ? json.data : null;
  }

  let visitorId = null;

  /** Tarayıcının rastgele değeri (UUID); depolama kapalıysa sayfa açıkken aynı kalır. */
  function getVisitorId() {
    if (!visitorId) visitorId = local.get('visitor');
    if (!/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/.test(visitorId || '')) {
      const hex = Array.from(crypto.getRandomValues(new Uint8Array(16)), (byte) => byte.toString(16).padStart(2, '0')).join('');
      visitorId = hex.replace(/^(.{8})(.{4})(.{4})(.{4})(.{12})$/, '$1-$2-$3-$4-$5');
      local.set('visitor', visitorId);
    }
    return visitorId;
  }

  /**
   * Tıklamayı bildirir; cevabı beklenmez, hatası ziyaretçiyi etkilemez. placement: launcher / teaser / chat / assistant /
   * product_card / product_sheet / footer ("Powered by" bağlantısı) / product_teaser / cart_teaser. target: yönlendirmenin { url } ya da { message } değeri, ürün düğmesinde { productAction, productId };
   * footer dışında verilmezse sohbet açılmıştır.
   */
  function trackClick(placement, target) {
    if (isPreview) return;
    try {
      fetch(apiUrl('click'), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(Object.assign({ publicKey, visitorId: getVisitorId(), placement }, target)),
        credentials: 'omit',
        // Sayfadan ayrılırken de gönderilsin.
        keepalive: true,
      }).catch(() => {});
    } catch (e) { /* tıklama sayılamadı */ }
  }

  let sessionToken = local.get('token');

  function setToken(token) {
    sessionToken = token || null;
    if (sessionToken) local.set('token', sessionToken);
    else local.remove('token');
    refreshChatCode();
  }

  /** Oturumu sürdürür (reuse) ya da yenisini açar. Süresi dolmuş sohbet "Mesajlar" listesinden düşer. */
  async function startSession(reuse) {
    const previous = sessionToken;
    const resumed = reuse ? await resumeCart(previous) : null;
    const data = resumed || await post('session', { publicKey, sessionToken: reuse ? previous : null });
    if (previous && previous !== data.sessionToken) forgetChat(previous);
    setToken(data.sessionToken);
    // SMS'teki sepet bağlantısıyla gelen ziyaretçinin siparişi de bu sohbete sayılır.
    if (resumed) rememberChatTouch();
    setRating(data.rating);
    setBlocked(data.isBlocked);
    return data;
  }

  /** Hatırlatma SMS'indeki sepet bağlantısının kodu; sepet istenince boşalır. */
  let cartCode = null;
  /** Bağlantıyla sepet açılamadıysa sohbet yüklenince yazılacak neden. */
  let cartNotice = null;

  /** Bağlantının kodunu adresten alır; kod adres çubuğunda, yenilemede ve paylaşılan adreste kalmaz. */
  function readCartCode() {
    if (isPreview) return;
    try {
      const url = new URL(window.location.href);
      cartCode = url.searchParams.get(CART_PARAM);
      if (cartCode === null) return;
      // Sohbet görünme saatleri dışında da açılır: ziyaretçi onu görmek için geldi.
      tab.set('view', 'chat');
      tab.set('open', '1');
      url.searchParams.delete(CART_PARAM);
      window.history.replaceState(window.history.state, '', url.pathname + url.search + url.hash);
    } catch (e) { /* adres okunamadı: sohbet her zamanki gibi açılır */ }
  }

  /** Bağlantıyla gelen sepeti bu sohbette ister. Bağlantının süresi dolduysa nedeni yazılır ve sohbet her zamanki gibi açılır. */
  async function resumeCart(token) {
    if (!cartCode) return null;
    const code = cartCode;
    cartCode = null;
    try {
      return await post('resume-cart', { publicKey, sessionToken: token, code });
    } catch (e) {
      // Bağlantı hatasında "Tekrar dene" sepeti yeniden ister.
      if (!e.code) {
        cartCode = code;
        throw e;
      }
      cartNotice = e.message;
      return null;
    }
  }

  /** Oturumlu istek. Oturumun süresi dolduysa yeni oturum açılır ve istek bir kez tekrarlanır. */
  async function call(path, extra) {
    const send = () => post(path, Object.assign({ publicKey, sessionToken }, extra));
    try {
      return await send();
    } catch (e) {
      if (e.code !== SESSION_EXPIRED) throw e;
      await startSession(false);
      return send();
    }
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Sohbetten gelen satış (Raporlar): sohbet eden ziyaretçinin sitede verdiği sipariş
  // ---------------------------------------------------------------------------------------------------------------

  /** Ziyaretçinin sohbete son yazmasından bu kadar süre içinde verdiği sipariş sohbete sayılır (API: StorefrontAttributionCodes.WindowDays). */
  const ATTRIBUTION_MS = 30 * 24 * 60 * 60 * 1000;
  /** Sipariş sayfasında satın alma bilgisi bu kadar süre, bu aralıkla aranır: site bilgiyi sayfa açıldıktan sonra yazabilir. */
  const PURCHASE_WATCH_MS = 30000;
  const PURCHASE_POLL_MS = 1000;
  /** Bildirilen son siparişler; sipariş sayfası yenilenince aynı sipariş ikinci kez gönderilmez. */
  const MAX_REPORTED_ORDERS = 20;

  /** Ziyaretçi sohbete yazdı: sohbet 30 gün bu tarayıcıda hatırlanır; son yazılan sohbet geçerlidir. */
  function rememberChatTouch() {
    if (isPreview || !sessionToken) return;
    local.set('touch', JSON.stringify({ token: sessionToken, at: Date.now() }));
  }

  function readChatTouch() {
    try {
      const touch = JSON.parse(local.get('touch') || 'null');
      const known = !!touch && (typeof touch.token === 'string' || CHAT_CODE_PATTERN.test(touch.code || ''));
      if (known && Date.now() - Number(touch.at) <= ATTRIBUTION_MS) return touch;
    } catch (e) { /* bozuk kayıt */ }
    local.remove('touch');
    return null;
  }

  const CHAT_CODE_PATTERN = /^[0-9a-f]{64}$/;

  /** Token değişince bağlantıların kodu yeniden hesaplanır; hesaplanana kadar bağlantılar kodsuz kalır. */
  async function refreshChatCode() {
    const token = sessionToken;
    if (token === chatCodeFor) return;
    chatCode = null;
    chatCodeFor = token;
    if (!token || isPreview || !window.crypto || !window.crypto.subtle) return;
    try {
      const digest = await window.crypto.subtle.digest('SHA-256', new TextEncoder().encode(token));
      if (chatCodeFor === token) chatCode = Array.from(new Uint8Array(digest), (b) => b.toString(16).padStart(2, '0')).join('');
    } catch (e) { /* tarayıcı özeti hesaplayamadı: bağlantılar kodsuz kalır */ }
  }

  /** Sitenin kendi sayfasına giden bağlantıya sohbetin kodu eklenir; başka siteye giden bağlantıya eklenmez. */
  function tagLink(href) {
    if (!href || !chatCode) return href;
    try {
      const url = new URL(href, window.location.href);
      const host = (name) => name.replace(/^www\./, '');
      if (host(url.hostname) !== host(window.location.hostname) || url.searchParams.has(CHAT_PARAM)) return href;
      url.searchParams.set(CHAT_PARAM, chatCode);
      return url.href;
    } catch (e) { return href; }
  }

  /**
   * Sohbetteki bağlantıyla gelindi: kod 30 gün saklanır, sonraki sipariş o sohbete sayılır. Kod adreste kalır; sayfa başka
   * tarayıcıda açılırsa (Instagram'ın içinden Safari'ye geçmek gibi) orada da okunur.
   */
  function readChatParam() {
    if (isPreview) return;
    try {
      const code = new URL(window.location.href).searchParams.get(CHAT_PARAM);
      if (code && CHAT_CODE_PATTERN.test(code)) local.set('touch', JSON.stringify({ code, at: Date.now() }));
    } catch (e) { /* adres okunamadı */ }
  }

  /**
   * Sitenin satın alma bilgisi (window.dataLayer): GA4 { event: 'purchase', ecommerce: { transaction_id, value, currency } }
   * (Ticimax gtag yokken event: 'purchase-UA4' yazar),
   * gtag('event', 'purchase', { transaction_id, value, currency }) ve eski { ecommerce: { purchase: { actionField: { id, revenue } } } }.
   * Bulunamazsa null; sitenin sipariş sonu sayfasında bu bilgi yoksa sipariş yalnız üye eşleşmesiyle (olası) görünür.
   */
  function findPurchase() {
    const layer = Array.isArray(window.dataLayer) ? window.dataLayer : [];
    for (let i = layer.length - 1; i >= 0; i--) {
      const entry = layer[i];
      if (!entry || typeof entry !== 'object') continue;
      let data = null;
      if (entry[0] === 'event' && entry[1] === 'purchase') data = entry[2];
      else if (entry.event === 'purchase' || entry.event === 'purchase-UA4') data = entry.ecommerce || entry;
      else if (entry.ecommerce && entry.ecommerce.purchase) {
        const field = entry.ecommerce.purchase.actionField || {};
        data = { transaction_id: field.id, value: field.revenue, currency: entry.ecommerce.currencyCode };
      }
      const id = data && (data.transaction_id != null ? data.transaction_id : data.transactionId);
      if (id != null && String(id).trim()) return { orderNumber: String(id).trim(), amount: Number(data.value), currency: data.currency };
    }
    return null;
  }

  /** Sohbet son 30 günde kullanıldıysa sipariş sonu sayfasının satın alma bilgisini bekler ve bildirir. */
  function watchPurchase() {
    if (isPreview || !readChatTouch()) return;
    const started = Date.now();
    const check = () => {
      if (destroyed) return;
      const purchase = findPurchase();
      if (purchase) reportPurchase(purchase);
      else if (Date.now() - started < PURCHASE_WATCH_MS) purchaseTimer = setTimeout(check, PURCHASE_POLL_MS);
    };
    check();
  }

  /** Siparişi sohbete bağlatır; cevabı beklenmez, hatası ziyaretçiyi etkilemez. Tutarı sunucu sitenin bildirimiyle düzeltir. */
  function reportPurchase(purchase) {
    const touch = readChatTouch();
    if (!touch) return;
    let reported;
    try { reported = JSON.parse(local.get('orders') || '[]'); } catch (e) { reported = []; }
    if (!Array.isArray(reported)) reported = [];
    if (reported.indexOf(purchase.orderNumber) >= 0) return;
    local.set('orders', JSON.stringify(reported.concat(purchase.orderNumber).slice(-MAX_REPORTED_ORDERS)));
    try {
      fetch(apiUrl('site-order'), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          publicKey,
          sessionToken: touch.token || null,
          chatCode: touch.code || null,
          orderNumber: purchase.orderNumber,
          amount: Number.isFinite(purchase.amount) ? purchase.amount : null,
          currencyCode: typeof purchase.currency === 'string' ? purchase.currency : null,
        }),
        credentials: 'omit',
        // Ziyaretçi sayfadan hemen ayrılsa da gönderilsin.
        keepalive: true,
      }).catch(() => {});
    } catch (e) { /* sipariş bildirilemedi */ }
  }

  const addressOptions = new Map();

  /** Adres formunun listesi: ilin ilçeleri ya da (ilçe verilirse) mahalleleri. Aynı liste bir kez istenir. */
  function loadAddressOptions(city, district) {
    const key = `${city}|${district || ''}`;
    if (!addressOptions.has(key)) {
      const request = post('address-options', { publicKey, city, district: district || null }).then((data) => list(data && data.options));
      request.catch(() => addressOptions.delete(key));
      addressOptions.set(key, request);
    }
    return addressOptions.get(key);
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Ziyaretçinin bu tarayıcıdaki sohbetleri ("Mesajlar" listesinin verisi)
  // ---------------------------------------------------------------------------------------------------------------

  /** Depolama kapalıysa liste yalnız sayfa açıkken yaşar. */
  let memoryChats = [];

  /** { token, title, preview, at: son mesajın tarihi (sunucunun verdiği biçimde), unread }; en yeni başta. */
  function readChats() {
    const stored = local.get('chats');
    return stored === null ? memoryChats : list(parseJson(stored)).filter((chat) => typeof chat.token === 'string' && chat.token);
  }

  function writeChats(chats) {
    memoryChats = chats.slice().sort((a, b) => messageDate(b.at) - messageDate(a.at)).slice(0, MAX_CHATS);
    local.set('chats', JSON.stringify(memoryChats));
  }

  function forgetChat(token) {
    writeChats(readChats().filter((chat) => chat.token !== token));
  }

  const isTracked = (token) => readChats().some((chat) => chat.token === token);

  /** Açık sohbetin kaydına "bir daha sorma" işareti koyar (ratingOff: puan, phoneOff: telefon). */
  function flagChat(flag) {
    const chats = readChats();
    const chat = chats.find((item) => item.token === sessionToken);
    if (!chat) return;
    chat[flag] = true;
    writeChats(chats);
  }

  /** Listede görünen tek satırlık metin. */
  function snippet(text) {
    const line = String(text || '').replace(/\*\*/g, '').replace(/(^|[^\p{L}\p{N}])([*_~])(\S|\S.*?\S)\2(?![\p{L}\p{N}])/gu, '$1$3').replace(/\s+/g, ' ').trim();
    return line.length > 90 ? `${line.slice(0, 89)}…` : line;
  }

  /** Mesajın listedeki metni; yazısı yoksa "Fotoğraf", gönderilen dosyanın adı ya da verilen ad. */
  const messageLabel = (message, fallback) => (hasVoice(message) ? 'Sesli mesaj' : snippet(message.text) || (hasPhoto(message) ? 'Fotoğraf' : attachmentLabel(message) || fallback));

  /** Yazısı olmayabilen kartların listedeki adı. */
  const CARD_LABELS = { location: 'Konum', contact: 'Kişi kartı', sticker: 'Çıkartma' };

  function attachmentLabel(message) {
    const card = list(message.cards).find((item) => item.type === 'attachment' || CARD_LABELS[item.type]);
    if (!card) return '';
    if (CARD_LABELS[card.type]) return CARD_LABELS[card.type];
    return card.kind === 'image' ? 'Fotoğraf' : card.kind === 'video' ? 'Video' : snippet(card.fileName) || 'Belge';
  }

  /**
   * Sohbetin yeni mesajlarını listeye işler: başlık ziyaretçinin ilk mesajı, önizleme son mesajdır. Mesajı olmayan
   * sohbet listeye girmez. read: mesajlar ekranda görüldü; görülmediyse asistan / temsilci mesajları okunmamış sayılır.
   * Daha önce işlenmiş mesaj (başka sekme, yeniden yükleme) tekrar sayılmaz.
   */
  function trackChat(token, messages, read) {
    const chats = readChats();
    let chat = chats.find((item) => item.token === token);
    const dated = list(messages).filter((message) => message.createdDate);
    const fresh = chat ? dated.filter((message) => messageDate(message.createdDate) > messageDate(chat.at)) : dated;
    if (!token || (!chat && !fresh.length)) return;

    if (!chat) {
      const first = fresh.find((message) => message.role === 'visitor') || fresh[0];
      chat = { token, title: messageLabel(first, 'Sohbet'), preview: '', at: null, unread: 0 };
      chats.push(chat);
    }
    if (fresh.length) {
      const last = fresh[fresh.length - 1];
      chat.preview = messageLabel(last, 'Ürün önerisi');
      chat.at = last.createdDate;
    }
    chat.unread = read ? 0 : (Number(chat.unread) || 0) + fresh.filter((message) => message.role !== 'visitor').length;
    writeChats(chats);
  }

  /** Ayarın görünme durumunun değişeceği an (tarayıcı saatiyle); hep aynıysa null. */
  function visibilityChangeAt(entry) {
    const seconds = Number(entry.data && entry.data.visibilityChangesInSeconds);
    return seconds > 0 ? entry.at + seconds * 1000 : null;
  }

  /**
   * Görünüm ayarı ve okunduğu an ({ at, data, tester }); önbellek görünme durumu değişince de, tarayıcı test edenlere
   * eklenince / çıkınca da geçersiz olur (test modunda sunucu test etmeyene kısa cevap verir).
   */
  async function loadConfig() {
    const tester = isTester();
    const cached = isPreview ? null : parseJson(local.get('config'));
    if (cached && cached.data && !!cached.tester === tester
      && Date.now() < Math.min(cached.at + CONFIG_TTL_MS, visibilityChangeAt(cached) || Infinity)) return cached;

    const entry = { at: Date.now(), data: await post('config', { publicKey }), tester };
    local.set('config', JSON.stringify(entry));
    return entry;
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Yardımcılar
  // ---------------------------------------------------------------------------------------------------------------

  function el(tag, attrs, ...children) {
    const node = document.createElement(tag);
    if (attrs) {
      Object.keys(attrs).forEach((key) => {
        const value = attrs[key];
        if (value === null || value === undefined || value === false) return;
        if (key === 'class') node.className = value;
        else if (key.indexOf('on') === 0 && typeof value === 'function') node.addEventListener(key.slice(2), value);
        else node.setAttribute(key, value === true ? '' : String(value));
      });
    }
    appendChildren(node, children);
    return node;
  }

  function appendChildren(node, children) {
    children.forEach((child) => {
      if (child === null || child === undefined || child === false) return;
      if (Array.isArray(child)) appendChildren(node, child);
      else node.append(child instanceof Node ? child : String(child));
    });
  }

  function icon(name) {
    const span = document.createElement('span');
    span.className = 'sf-icon';
    span.setAttribute('aria-hidden', 'true');
    span.innerHTML = `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${ICONS[name]}</svg>`;
    return span;
  }

  /** Yalnız http(s) adresleri kabul edilir (javascript: vb. bağlantı olarak basılmaz). */
  function safeUrl(value) {
    if (!value || typeof value !== 'string') return null;
    try {
      const url = new URL(value, window.location.href);
      return url.protocol === 'https:' || url.protocol === 'http:' ? url.href : null;
    } catch (e) {
      return null;
    }
  }

  const moneyFormats = {};
  function money(value, currency) {
    const code = String(currency || 'TRY').toUpperCase();
    const amount = Number(value) || 0;
    try {
      if (!moneyFormats[code]) moneyFormats[code] = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: code });
      return moneyFormats[code].format(amount);
    } catch (e) {
      return `${amount.toFixed(2)} ${code}`;
    }
  }

  function parseJson(value) {
    if (!value) return null;
    try { return JSON.parse(value); } catch (e) { return null; }
  }

  const pad = (n) => String(n).padStart(2, '0');
  const isMobile = () => window.matchMedia && window.matchMedia(MOBILE_QUERY).matches;
  const list = (value) => (Array.isArray(value) ? value.filter((x) => x && typeof x === 'object') : []);

  /** Mesaj tarihi. Sunucu UTC yazar; veritabanından okunan tarihte saat dilimi eki yoktur. Okunamazsa şu an. */
  function messageDate(value) {
    if (typeof value === 'string' && value) {
      const trimmed = value.replace(/(\.\d{3})\d+/, '$1');
      const date = new Date(/(?:Z|[+-]\d{2}:?\d{2})$/i.test(trimmed) ? trimmed : `${trimmed}Z`);
      if (!isNaN(date.getTime())) return date;
    }
    return new Date();
  }

  const timeLabel = (date) => `${pad(date.getHours())}:${pad(date.getMinutes())}`;

  /** Saatsiz gün ("2026-12-19…" → "19 Aralık 2026"); saat dilimine göre kaymaz. Tarih yoksa boş. */
  function dateText(value) {
    const day = /^(\d{4})-(\d{2})-(\d{2})/.exec(value || '');
    return day ? new Date(Number(day[1]), Number(day[2]) - 1, Number(day[3])).toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' }) : '';
  }

  function dayLabel(date) {
    const startOfDay = (d) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
    const days = Math.round((startOfDay(new Date()) - startOfDay(date)) / 86400000);
    if (days === 0) return 'Bugün';
    if (days === 1) return 'Dün';
    return date.toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });
  }

  /** Son mesajın üzerinden geçen süre: "az önce", "2 dk", "17 saat", "3 gün"; bir haftadan eskiyse tarih. */
  function agoLabel(date) {
    const minutes = Math.floor((Date.now() - date.getTime()) / 60000);
    if (minutes < 1) return 'az önce';
    if (minutes < 60) return `${minutes} dk`;
    if (minutes < 1440) return `${Math.floor(minutes / 60)} saat`;
    if (minutes < 10080) return `${Math.floor(minutes / 1440)} gün`;
    return date.toLocaleDateString('tr-TR', { day: 'numeric', month: 'short', year: 'numeric' });
  }

  /** Biçimli parçalar: **kalın**, http(s) bağlantısı, *kalın* / _italik_ / ~üstü çizili~. */
  const RICH_TEXT = /\*\*([^*]+)\*\*|(https?:\/\/[^\s<>()]+)|([*_~])(\S|\S.*?\S)\3/gi;
  const RICH_TAGS = { '*': 'strong', _: 'em', '~': 's' };
  const WORD_CHAR = /[\p{L}\p{N}]/u;

  /**
   * Mesaj metni: satır sonları, yazı biçimi ve http(s) bağlantıları; geri kalanı düz metin. İşaretler yalnız kelimenin dışında
   * biçim sayılır ("2*3*4" ve "urun_kodu_1" olduğu gibi kalır). isAnswer: asistanın metni; içindeki yönlendirmeye tıklama sayılır.
   */
  function formatText(text, isAnswer) {
    const fragment = document.createDocumentFragment();
    String(text).split('\n').forEach((line, index) => {
      if (index > 0) fragment.append(document.createElement('br'));
      appendRichText(fragment, line, isAnswer);
    });
    return fragment;
  }

  function appendRichText(parent, line, isAnswer) {
    const pattern = new RegExp(RICH_TEXT.source, RICH_TEXT.flags);
    let start = 0;
    let match;
    while ((match = pattern.exec(line))) {
      const [whole, strong, url, mark, inner] = match;
      const end = match.index + whole.length;
      if (mark && (WORD_CHAR.test(line[match.index - 1] || '') || WORD_CHAR.test(line[end] || ''))) {
        pattern.lastIndex = match.index + 1;
        continue;
      }
      if (match.index > start) parent.append(line.slice(start, match.index));
      start = end;
      if (url) {
        // Cümlenin noktası bağlantıya girmez.
        const address = url.replace(/[.,;:!?'"\]]+$/, '');
        parent.append(textLink(address, isAnswer));
        start = match.index + address.length;
        pattern.lastIndex = start;
      } else {
        const node = document.createElement(strong ? 'strong' : RICH_TAGS[mark]);
        appendRichText(node, strong || inner, isAnswer);
        parent.append(node);
      }
    }
    if (start < line.length) parent.append(line.slice(start));
  }

  /** Metindeki bağlantı; mağazanın yönlendirmelerinden biriyse ve pencerede açılıyorsa burada da öyle açılır. */
  function textLink(address, isAnswer) {
    const href = safeUrl(address);
    if (!href) return address;
    const page = shortcutPage(href);
    const open = page && ((e) => {
      if (isAnswer) trackClick('assistant', { url: page.url });
      if (page.isPopup) openPage(e, href, page.label);
    });
    return el('a', { href: tagLink(href), target: '_blank', rel: 'noopener noreferrer', onclick: open }, address);
  }

  const hasPhoto = (message) => list(message.cards).some((card) => card.type === 'photo');
  const hasVoice = (message) => list(message.cards).some((card) => card.type === 'voice');

  /**
   * Seçilen görseli tarayıcıda küçültüp JPEG'e çevirir (data adresi): yükleme küçülür, saydam zemin beyaz olur,
   * dosyadaki konum gibi bilgiler gönderilmez. Tarayıcının açamadığı dosyada hata verir.
   */
  function readPhoto(file) {
    return new Promise((resolve, reject) => {
      const url = URL.createObjectURL(file);
      const source = new Image();
      source.onload = () => {
        URL.revokeObjectURL(url);
        const scale = Math.min(1, PHOTO_MAX_SIDE / Math.max(source.naturalWidth, source.naturalHeight, 1));
        const canvas = document.createElement('canvas');
        canvas.width = Math.max(1, Math.round(source.naturalWidth * scale));
        canvas.height = Math.max(1, Math.round(source.naturalHeight * scale));
        const context = canvas.getContext('2d');
        if (!context) {
          reject(new Error('canvas'));
          return;
        }
        context.fillStyle = '#fff';
        context.fillRect(0, 0, canvas.width, canvas.height);
        context.drawImage(source, 0, 0, canvas.width, canvas.height);
        const data = canvas.toDataURL('image/jpeg', PHOTO_QUALITY);
        if (data.indexOf(PHOTO_PREFIX) === 0) resolve(data);
        else reject(new Error('encode'));
      };
      source.onerror = () => {
        URL.revokeObjectURL(url);
        reject(new Error('decode'));
      };
      source.src = url;
    });
  }

  /** Resim olarak açılamayan dosya: resim ya da PDF değilse ziyaretçi engellenir ve sohbet kapanır. Gösterilecek uyarıyı döner. */
  async function rejectFile(file) {
    try {
      const head = file.size ? await readBase64(file.slice(0, FILE_HEAD_BYTES)) : null;
      const result = head ? await call('file', { fileName: file.name, head }) : null;
      if (!result || !result.isBlocked) return PHOTO_UNREADABLE;
      setDraft(null, null);
      setBlocked(true);
      return FILE_BLOCKED;
    } catch (e) {
      return PHOTO_UNREADABLE;
    }
  }

  function autosize(textarea) {
    textarea.style.height = 'auto';
    textarea.style.height = `${Math.min(textarea.scrollHeight, 120)}px`;
  }

  const hexToRgb = (hex) => [1, 3, 5].map((start) => parseInt(hex.slice(start, start + 2), 16));

  /** İki rengin ([r, g, b]) okunurluk oranı (WCAG; 1-21). */
  function contrast(first, second) {
    const [light, dark] = [first, second].map((rgb) => {
      const [r, g, b] = rgb.map((c) => (c / 255 <= 0.04045 ? c / 255 / 12.92 : ((c / 255 + 0.055) / 1.055) ** 2.4));
      return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }).sort((x, y) => y - x);
    return (light + 0.05) / (dark + 0.05);
  }

  /** Rengi koyu zeminde okunana dek beyaza yaklaştırır. */
  function lightenFor(rgb, surface) {
    let color = rgb;
    while (contrast(color, surface) < 4.5) color = color.map((c) => Math.min(255, Math.ceil(c + (255 - c) * 0.08)));
    return color;
  }

  /** Firmanın rengini uygular; darkSurface (koyu tema) verilirse renk açılır, üstündeki yazı zeminin rengini alır. */
  function applyAccent(root, hex, darkSurface) {
    const [r, g, b] = darkSurface ? lightenFor(hexToRgb(hex), hexToRgb(darkSurface)) : hexToRgb(hex);
    const luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255;
    const shade = (c) => Math.round(c * 0.78);
    root.style.setProperty('--sf-accent', `rgb(${r}, ${g}, ${b})`);
    root.style.setProperty('--sf-accent-dark', `rgb(${shade(r)}, ${shade(g)}, ${shade(b)})`);
    root.style.setProperty('--sf-accent-text', darkSurface || (luminance > 0.65 ? '#1f2328' : '#ffffff'));
    root.style.setProperty('--sf-accent-soft', `rgba(${r}, ${g}, ${b}, .1)`);
    root.style.setProperty('--sf-accent-ring', `rgba(${r}, ${g}, ${b}, .22)`);
    root.style.setProperty('--sf-accent-shadow', `rgba(${r}, ${g}, ${b}, .4)`);
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Görünüm
  // ---------------------------------------------------------------------------------------------------------------

  /**
   * view: 'chat' (sohbet) ya da 'list' ("Mesajlar"); ilk açılışta belirlenir. phoneRequired: sohbetten önce telefon
   * bekleniyor (yazma alanı kapalı). confirmDelete: listede silme onayı açık olan sohbetin token'ı. rating: açık sohbete
   * verilen puan ({ score, comment }; verilmediyse null).
   */
  const state = { open: false, full: false, view: null, loaded: false, loading: false, busy: false, phoneRequired: false, blocked: false, confirmDelete: null, rating: null };
  const isChatVisible = () => state.open && state.view === 'chat';
  let ui = null;
  /** Ekrandaki mesajlar (yoklamada aynı mesaj iki kez çizilmesin) ve en yenisinin tarihi (sunucunun verdiği biçimde). */
  const seenIds = new Set();
  /** Ekrandaki kayıtlı mesajlar (kimlik → { message, node }): panelden silineni kaldırmak için. */
  const shown = new Map();
  let lastCreated = null;
  /** Ekrandaki son cevabın (asistan / temsilci) tarihi ve sunucuya "görüldü" diye bildirilen son tarih. */
  let lastAnswer = null;
  let reportedAnswer = null;
  let polling = false;
  /** Sohbetteki son hareketin (mesaj, yazma) anı; puan bundan bir süre sonra istenir. */
  let activeAt = 0;

  /** Mağazanın logosu; yoksa ya da açılamadıysa null. */
  let logoUrl = null;

  /** Asistanın yüzü: logo, yoksa simge. Açılamayan logo ekrandaki her yerde simgeye döner. */
  function face() {
    if (!logoUrl) return icon('spark');
    return el('img', {
      class: 'sf-logo', src: logoUrl, alt: '',
      onerror: (e) => {
        logoUrl = null;
        if (ui) ui.root.classList.remove('sf-has-logo');
        e.target.replaceWith(icon('spark'));
      },
    });
  }

  /** Asistanın simgesi; başlıktaki çevrimiçi noktasıyla. */
  function avatar(online) {
    return el('div', { class: 'sf-avatar', 'aria-hidden': 'true' }, face(), online ? el('span', { class: 'sf-online' }) : null);
  }

  /** "Powered by" bağlantısının adresi; mağaza kapattıysa null. */
  let poweredByUrl = null;

  /** Sohbetin ve "Mesajlar" ekranının altındaki yazı: asistan bilgisi, altında (mağaza kapatmadıysa) "Powered by" bağlantısı. */
  function footnote() {
    return [
      el('div', { class: 'sf-footnote' }, icon('spark'), 'Yapay zekâ destekli asistan'),
      poweredByUrl
        ? el('div', { class: 'sf-powered' }, 'Powered by ', el('a', { href: poweredByUrl, target: '_blank', rel: 'noopener', onclick: () => trackClick('footer') }, new URL(poweredByUrl).hostname.replace(/^www\./, '')))
        : null,
    ];
  }

  /**
   * Açma düğmesinin içi: yuvarlak düğmede yalnız simge, çubukta sohbetin başlığı ve simge, logolu düğmede logo ve "AI" etiketi
   * (pencere açıkken ya da logo yoksa yuvarlak düğmenin simgesi). Açılamayan logo simgeye döner.
   */
  function launcherContent(style, title, open) {
    if (style === 'bar') {
      // lang: büyük harfe çevirirken i, İ olsun.
      return [el('span', { class: 'sf-launcher-title', lang: 'tr' }, title), icon(open ? 'down' : 'message')];
    }
    if (style !== 'logo' || open || !logoUrl) return [icon(open ? 'down' : 'chat')];
    const tag = el('span', { class: 'sf-ai-tag', 'aria-hidden': 'true' }, 'AI');
    const box = el('span', { class: 'sf-launcher-face', 'aria-hidden': 'true' }, el('img', {
      class: 'sf-logo', src: logoUrl, alt: '',
      onerror: () => {
        logoUrl = null;
        if (ui) ui.root.classList.remove('sf-has-logo');
        tag.remove();
        box.replaceWith(icon('chat'));
      },
    }));
    return [box, tag];
  }

  function render(config) {
    if (destroyed || !document.body || ui) return;
    // div değil: içi Shadow DOM'da olan kutu sitenin gözünde boştur, Shopify temaları (Dawn) div:empty'yi gizler.
    host = document.createElement('bgz-storefront-chat');
    host.setAttribute('data-storefront-chat', '');
    if (!host.attachShadow) return;
    const shadow = host.attachShadow({ mode: 'open' });

    const style = document.createElement('style');
    style.textContent = CSS;

    const title = (config && config.title) || 'Sohbet';
    const themeCode = config && THEMES[config.themeCode] ? config.themeCode : DEFAULT_THEME;
    const theme = THEMES[themeCode];
    const launcherStyle = config && (config.launcherStyle === 'bar' || config.launcherStyle === 'logo') ? config.launcherStyle : 'round';
    const isBar = launcherStyle === 'bar';
    const subtitle = String((config && config.subtitle) || '').trim();
    logoUrl = safeUrl(config && config.logoUrl);
    // Ayarı taşımayan eski config'de bağlantı durur.
    poweredByUrl = config && config.isPoweredByEnabled === false ? null : safeUrl(config && config.poweredByUrl) || DEFAULT_POWERED_BY_URL;
    const root = el('div', { class: `sf-root sf-theme-${themeCode} ${config && config.position === 'left' ? 'sf-left' : 'sf-right'}${isBar ? ' sf-bar' : ''}${local.get('seen') ? ' sf-seen' : ''}${logoUrl ? ' sf-has-logo' : ''}${subtitle ? ' sf-has-subtitle' : ''}` });
    applyAccent(root, /^#[0-9a-f]{6}$/i.test((config && config.accentColor) || '') ? config.accentColor : DEFAULT_ACCENT, theme.darkSurface);

    const launcher = el('button', { type: 'button', class: 'sf-launcher', 'aria-label': 'Sohbeti aç', 'aria-expanded': 'false', onclick: () => { if (!state.open) trackClick('launcher'); toggle(); } }, launcherContent(launcherStyle, title, false));
    const thread = el('div', { class: 'sf-thread' });
    const messages = el('div', { class: 'sf-messages', role: 'log', 'aria-live': 'polite' }, thread);
    const textarea = el('textarea', { rows: 1, maxlength: MAX_MESSAGE_LENGTH, placeholder: DEFAULT_PLACEHOLDER, 'aria-label': 'Mesajınız' });
    const send = el('button', { type: 'submit', class: 'sf-send', 'aria-label': 'Gönder', title: 'Gönder', disabled: true }, icon(theme.sendIcon));
    // Fotoğraf düğmesi yalnız mağazada resimle arama çalışıyorsa görünür.
    const canSendPhoto = !!(config && config.canSendPhoto);
    const fileInput = el('input', { type: 'file', accept: 'image/*,application/pdf,.pdf', hidden: true, tabindex: -1, 'aria-hidden': 'true', onchange: () => pickFile() });
    const attach = el('button', {
      type: 'button', class: 'sf-attach', 'aria-label': 'Fotoğraf ya da PDF ekle', title: config && config.hasProducts === false ? 'Fotoğraf ya da PDF ekle' : 'Fotoğraf ya da PDF ekle: fotoğraftaki ürünü ya da benzerlerini bulalım',
      hidden: !canSendPhoto, onclick: () => fileInput.click(),
    }, icon('camera'));
    const photoDraft = el('div', { class: 'sf-photo-draft', hidden: true });
    // Mikrofon, yazı ve fotoğraf yokken gönder düğmesinin yerinde durur (updateSend).
    const mic = el('button', { type: 'button', class: 'sf-attach', 'aria-label': 'Sesli mesaj kaydet', title: 'Sesli mesaj kaydet', hidden: true, onclick: () => startRecording() }, icon('mic'));
    const composerBox = el('div', { class: `sf-composer-box${canSendPhoto ? ' sf-has-attach' : ''}` }, attach, textarea, mic, send);
    const recorder = el('div', { class: 'sf-recorder', hidden: true });
    const composer = el('form', { class: 'sf-composer', onsubmit: (e) => { e.preventDefault(); sendMessage(); } },
      photoDraft, composerBox, recorder, fileInput,
      footnote());
    // Tam ekran ve kapatma düğmeleri iki görünümün başlığında da vardır.
    const expands = [];
    const headActions = () => {
      const expand = el('button', { type: 'button', class: 'sf-icon-btn sf-expand', onclick: () => setFull(!state.full) });
      expands.push(expand);
      return el('div', { class: 'sf-head-actions' },
        expand,
        el('button', { type: 'button', class: 'sf-icon-btn', 'aria-label': 'Sohbeti kapat', title: 'Kapat', onclick: () => toggle(false) }, icon('close')));
    };
    const rate = el('button', { type: 'button', class: 'sf-icon-btn sf-rate', hidden: true, onclick: () => showRating(true) }, icon('star'));
    const chatActions = headActions();
    chatActions.prepend(rate);
    if (theme.hasNewChat) {
      rate.after(el('button', { type: 'button', class: 'sf-icon-btn', 'aria-label': 'Yeni sohbet', title: 'Yeni sohbet', onclick: () => startNewChat() }, icon('plus')));
    }
    const header = el('header', { class: 'sf-header sf-chat-header' },
      el('button', { type: 'button', class: 'sf-icon-btn sf-back', 'aria-label': 'Mesajlar', title: 'Mesajlar', onclick: () => showView('list') }, icon('left')),
      avatar(true),
      el('div', { class: 'sf-head-text' },
        // lang: temanın büyük harfe çevirdiği başlıkta i → İ olsun.
        el('div', { class: 'sf-title', title, lang: 'tr' }, title),
        el('div', { class: 'sf-subtitle', title: subtitle || null }, subtitle || DEFAULT_SUBTITLE)),
      chatActions);
    const stage = el('div', { class: 'sf-stage' }, header, messages);
    const chatView = el('div', { class: 'sf-view' }, stage, composer);

    const chatCount = el('div', { class: 'sf-subtitle' });
    const chats = el('div', { class: 'sf-chats-inner' });
    const newChat = el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => startNewChat() }, 'Yeni sohbet başlat');
    const listActions = headActions();
    const listView = el('div', { class: 'sf-view', hidden: true },
      el('header', { class: 'sf-header sf-list-header' },
        el('div', { class: 'sf-avatar', 'aria-hidden': 'true' }, icon('chat')),
        el('div', { class: 'sf-head-text' }, el('div', { class: 'sf-title' }, 'Mesajlar'), chatCount),
        listActions),
      el('div', { class: 'sf-chats' }, chats),
      el('div', { class: 'sf-list-foot' }, newChat, footnote()));

    const panel = el('section', { class: 'sf-panel', role: 'dialog', 'aria-label': title, hidden: true }, chatView, listView);

    const spot = el('div', { class: 'sf-spot', 'aria-hidden': 'true' }, isBar ? launcherContent('bar', title, false) : null);
    root.append(spot, panel, launcher);
    shadow.append(style, root);
    document.body.append(host);

    textarea.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) {
        e.preventDefault();
        sendMessage();
      }
    });
    textarea.addEventListener('input', () => {
      activeAt = Date.now();
      autosize(textarea);
      updateSend();
      reportTyping();
    });
    // Esc önce ürün detayını kapatır, sonra tam ekrandan çıkar, sonra sohbeti kapatır.
    panel.addEventListener('keydown', (e) => {
      if (e.key !== 'Escape') return;
      if (ui.sheet) closeDetails();
      else if (state.full && !isMobile()) setFull(false);
      else toggle(false);
    });
    // Sitenin klavye kısayolları sohbete yazılanı yakalamasın.
    ['keydown', 'keyup', 'keypress'].forEach((type) => root.addEventListener(type, (e) => e.stopPropagation()));

    ui = {
      root, spot, panel, launcher, chatView, stage, header, messages, thread, textarea, send, expands,
      listView, chats, chatCount, newChat, composerBox, attach, mic, recorder, fileInput, photoDraft, rate,
      // rating: sohbetin altındaki puanlama kartı (ya da puan sonrası teşekkür).
      rating: null,
      // photo: gönderilmeyi bekleyen fotoğraf (JPEG data adresi).
      typing: null, operatorTyping: null, phoneGate: null, teaser: null, shortcuts: null, sheet: null, page: null, lastDay: null, photo: null, title, launcherStyle, config: config || {},
    };
    // Başlıkta durması seçilen yönlendirmeler (örn. WhatsApp) iki görünümün başlığında da, öteki düğmelerin solunda simge olarak durur.
    [chatActions, listActions].forEach((actions) => actions.prepend(...shortcutNodes('sf-icon-btn sf-head-link', 'header', inHeader, null, true)));
    updateSend();

    // Sayfa değişse de (ör. "Ürünü İncele") açık sohbet açık, tam ekransa tam ekran kalır.
    setFull(tab.get('full') === '1');
    if (tab.get('open') === '1') {
      toggle(true);
    } else {
      startAttention();
      renderBadge();
    }
    startFan();
    startPlacement();
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Düğmenin yeri: sitenin sabit düğmeleriyle üst üste gelmesin
  // ---------------------------------------------------------------------------------------------------------------

  /** Engelle düğme arasında bırakılan boşluk ve bundan yakın olanın engel sayıldığı mesafe (px; boşluktan küçük olmalı). */
  const PLACE_GAP = 12;
  const PLACE_REACH = 8;
  /** Alan her yönde en çok bu kadar arayla yoklanır (px); arada küçük düğme kaçmasın. */
  const PLACE_SAMPLE_GAP = 26;
  /** Ekran yüksekliğinin bu oranından uzun öğe (perde, açılır menü) engel sayılmaz; düğme de bundan fazla yükselmez. */
  const PLACE_MAX_RATIO = 0.6;
  const PLACE_MAX_STEPS = 10;
  /** Sonradan yüklenen / kapanan düğmeler için ölçüm aralığı; kaydırma ve boyut değişiminde hemen ölçülür. */
  const PLACE_INTERVAL_MS = 1000;
  const PLACE_THROTTLE_MS = 150;
  /** Kalkan düğme ancak engel bu kadar süre hiç görülmezse yerine iner (ms); hareketli / yanıp sönen engelde oynamasın. */
  const PLACE_SETTLE_MS = 3000;

  let lift = 0;
  /** Engelin görülmediği ilk ölçümün zamanı; engel görülürken null. */
  let clearSince = null;

  function startPlacement() {
    if (!document.elementsFromPoint) return;
    let pending = null;
    const soon = () => {
      if (!pending) pending = setTimeout(() => { pending = null; placeLauncher(); }, PLACE_THROTTLE_MS);
    };
    const timer = setInterval(placeLauncher, PLACE_INTERVAL_MS);
    window.addEventListener('scroll', soon, { passive: true });
    window.addEventListener('resize', soon);
    stopPlacement = () => {
      clearInterval(timer);
      clearTimeout(pending);
      window.removeEventListener('scroll', soon);
      window.removeEventListener('resize', soon);
    };
    placeLauncher();
  }

  function placeLauncher() {
    if (destroyed || document.visibilityState === 'hidden') return;
    // Tam ekranda düğme görünmez.
    if (state.open && (state.full || isMobile())) return;
    const measured = measureLift();
    // Yukarıda boş yer yoksa olduğu yerde kalır.
    if (measured === null) return;
    // Engel zıplıyor, büyüyüp küçülüyor ya da kaydırınca çıkıp kayboluyorsa düğme onu izleyip inip çıkmaz: gerekince hemen
    // yukarı çıkar, aşağı yalnız engel PLACE_SETTLE_MS boyunca hiç görülmezse iner. Ekran kısalıp kalkma sınırı aşılırsa
    // yeni ölçüye geçer.
    const now = Date.now();
    clearSince = measured > 0 ? null : clearSince === null ? now : clearSince;
    let next = Math.max(lift, measured);
    if (measured === 0 && now - clearSince >= PLACE_SETTLE_MS) next = 0;
    if (lift > window.innerHeight * PLACE_MAX_RATIO) next = measured;
    // Sohbet açıkken pencere yerinden oynamasın: yalnız ilk kez engel görülünce köşeye oturur.
    if (next === lift || (state.open && lift > 0)) return;
    lift = next;
    ui.root.style.setProperty('--sf-lift', `${lift}px`);
    ui.root.classList.toggle('sf-lifted', lift > 0);
  }

  /** Düğmenin asıl yerinden kaç px yukarıda boş yer bulduğu (engel yoksa 0); yukarıda boş yer yoksa null. */
  function measureLift() {
    const spot = ui.spot.getBoundingClientRect();
    const maxSize = window.innerHeight * PLACE_MAX_RATIO;
    let found = 0;
    for (let step = 0; step < PLACE_MAX_STEPS; step++) {
      const top = obstacleTop(spot, found, maxSize);
      if (top === null) return found;
      found = Math.ceil(spot.bottom - top + PLACE_GAP);
      if (found > maxSize || spot.top - found < PLACE_GAP) return null;
    }
    return null;
  }

  /** Düğme `offset` kadar yukarıdayken değdiği sabit öğelerin en üst noktası; alan boşsa null. */
  function obstacleTop(spot, offset, maxSize) {
    const left = spot.left - PLACE_REACH;
    const top = spot.top - offset - PLACE_REACH;
    const width = spot.width + 2 * PLACE_REACH;
    const height = spot.height + 2 * PLACE_REACH;
    const countX = Math.ceil(width / PLACE_SAMPLE_GAP);
    const countY = Math.ceil(height / PLACE_SAMPLE_GAP);
    const hits = new Set();
    for (let x = 0; x <= countX; x++) {
      for (let y = 0; y <= countY; y++) collectAt(document, left + (x * width) / countX, top + (y * height) / countY, hits);
    }

    let highest = null;
    hits.forEach((node) => {
      const box = node.getBoundingClientRect();
      if (box.height > maxSize || (highest !== null && box.top >= highest) || !isPinned(node)) return;
      highest = box.top;
    });
    return highest;
  }

  /** Noktadaki öğeler; başka eklentilerin shadow DOM'undaki düğmeler de görülür. */
  function collectAt(scope, x, y, hits) {
    scope.elementsFromPoint(x, y).forEach((node) => {
      if (node === host || hits.has(node)) return;
      hits.add(node);
      if (node.shadowRoot) collectAt(node.shadowRoot, x, y, hits);
    });
  }

  /** Ekrana sabitlenmiş (sayfayla kaymayan) ve görünen öğe mi? Sayfanın kendi içeriği engel değildir. */
  function isPinned(node) {
    for (let current = node; current && current !== document.body && current !== document.documentElement;
      current = current.parentElement || current.getRootNode().host) {
      const style = getComputedStyle(current);
      if (Number(style.opacity) < 0.1) return false;
      // Sabit bir kutunun içinde kayan içerik (ör. sepet listesi) yer tutmaz.
      if (current !== node && /auto|scroll/.test(style.overflowY) && current.scrollHeight > current.clientHeight) return false;
      if (style.position === 'fixed' || (style.position === 'sticky' && style.bottom !== 'auto')) return true;
    }
    return false;
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Dikkat çekme: düğme animasyonu ve düğmeden çıkan balon
  // ---------------------------------------------------------------------------------------------------------------

  /** Ayar süreyi taşımıyorsa (tarayıcıda kalmış eski ayar) karşılama balonunun çıkacağı saniye. */
  const DEFAULT_TEASER_DELAY = 3;

  /**
   * Sohbet bu ziyarette (sekmede) açılmadıysa ve balon kapatılmadıysa düğme hareketlenir; ayarda balon yazısı varsa
   * ayardaki süre dolunca düğmeden balon çıkar.
   */
  function startAttention() {
    if (tab.get('teaser') === 'off') return;
    ui.root.classList.add('sf-attn');
    const text = String(ui.config.launcherText || '').trim();
    if (text) {
      teaserTimer = setTimeout(() => {
        // Sayfanın kendi balonu varsa karşılama balonu orada çıkmaz.
        // Ayarı taşımayan eski config'de yönlendirmeler balonda durur.
        const hasShortcuts = ui.config.isTeaserShortcutsEnabled !== false;
        if (!currentPageTeaser()) showTeaser({ text, onOpen: () => { trackClick('teaser'); toggle(true); }, hasShortcuts });
      }, (Number(ui.config.launcherDelaySeconds) || DEFAULT_TEASER_DELAY) * 1000);
    }
    startPageTeasers();
  }

  /** onOpen: balona basılınca. symbol: balonun simgesi. hasShortcuts: dokunmatik ekranda altında yönlendirmeler durur. */
  function showTeaser({ text, onOpen, symbol, hasShortcuts }) {
    if (destroyed || state.open || ui.teaser) return;
    const teaser = el('div', { class: 'sf-teaser', role: 'status' },
      el('button', { type: 'button', class: 'sf-teaser-body', onclick: onOpen },
        el('span', { class: 'sf-teaser-icon', 'aria-hidden': 'true' }, symbol ? icon(symbol) : face()),
        el('span', null, text)),
      el('button', { type: 'button', class: 'sf-teaser-close', 'aria-label': 'Kapat', title: 'Kapat', onclick: () => stopAttention() }, icon('close')),
      hasShortcuts ? shortcutButtons('teaser', inLauncher, () => stopAttention()) : null);
    ui.teaser = teaser;
    ui.root.append(teaser);
  }

  function hideTeaser() {
    const teaser = ui.teaser;
    if (!teaser) return;
    ui.teaser = null;
    teaser.classList.add('sf-teaser-out');
    setTimeout(() => teaser.remove(), 200);
  }

  /** Balonu düğmeye geri çekip kaldırır, düğmenin hareketini durdurur; bu ziyarette bir daha çıkmaz. */
  function stopAttention() {
    clearTimeout(teaserTimer);
    clearInterval(pageTimer);
    tab.set('teaser', 'off');
    ui.root.classList.remove('sf-attn');
    hideTeaser();
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Sayfaya göre açılan balonlar
  // ---------------------------------------------------------------------------------------------------------------

  const PAGE_TICK_MS = 1000;
  const SIZE_TEASER_TEXT = 'Bedeninizi bulalım mı?';
  /** Adresin başında dil olabilir ("/en/cart"). */
  const LANGUAGE_PREFIX = /^\/[a-z]{2}(?=\/)/i;

  /** Sitelerin sepet sayfaları. isCart: adres tek başına yetmiyorsa ek koşul. Yeni platform buraya eklenir. */
  const CART_PAGES = [
    // Ticimax: eski temada /Sepetim, yenisinde ödeme sayfasının ilk adımı. Adres ve ödeme adımlarında müşteri bölünmez.
    { path: /^\/sepetim(\.aspx)?$/i },
    {
      path: /^\/checkout$/i,
      isCart: () => 'checkout_basket' in window && /^(basket|cart)?$/i.test(new URLSearchParams(window.location.search).get('step') || ''),
    },
    // ikas, Shopify
    { path: /^\/cart$/i },
  ];

  function isCartPage() {
    const path = window.location.pathname.replace(LANGUAGE_PREFIX, '').replace(/\/+$/, '');
    return CART_PAGES.some((page) => page.path.test(path) && (!page.isCart || page.isCart()));
  }

  /** Sayfada sepetin boş olduğu yazıyor mu ("Sepetin Boş", "Sepetinizde ürün bulunmamaktadır"); büyük / küçük harf ve ı / i ayrımı yok. */
  function isCartEmpty() {
    const text = document.body.innerText.replace(/[İIı]/g, 'i').toLowerCase();
    return /sepetin(iz)?(de)?( (şu anda|henüz|hiç))* (boş|ürün (yok|bulunm))|(cart|bag) is empty/.test(text);
  }

  /** Ticimax ürünü sayfanın değişkeninde, diğer siteler arama motorlarına verdikleri bilgide (og:type, JSON-LD) söyler. */
  function isProductPage() {
    if (currentProductPage()) return true;
    const type = document.querySelector('meta[property="og:type"]');
    if (type && /^product/i.test(type.content)) return true;
    return Array.from(document.querySelectorAll('script[type="application/ld+json"]')).some((node) => {
      try { return /^Product(Group)?$/.test(JSON.parse(node.textContent)['@type']); } catch (e) { return false; }
    });
  }

  /** canShow: süre dolduğu anda sayfanın balona uygun olup olmadığı. */
  const TEASER_PAGES = {
    cart: { isPage: isCartPage, canShow: () => !isCartEmpty() },
    product: { isPage: isProductPage, canShow: () => true },
  };

  /** Ziyaretçinin bulunduğu sayfanın balonu; o sayfada balon yoksa undefined. */
  function currentPageTeaser() {
    return list(ui.config.pageTeasers).find((teaser) => TEASER_PAGES[teaser.page] && TEASER_PAGES[teaser.page].isPage());
  }

  /**
   * Sayfada geçen süreyi sayar (sekme arka plandayken durur); site sayfayı yenilemeden değiştirirse baştan başlar. Sayfaya
   * yalnız balonun süresi dolduğu anda bir kez bakılır.
   */
  function startPageTeasers() {
    const teasers = list(ui.config.pageTeasers).filter((teaser) => TEASER_PAGES[teaser.page]);
    if (isPreview || !teasers.length) return;
    let place = null;
    let seconds = 0;
    let shown = null;
    pageTimer = setInterval(() => {
      const next = window.location.pathname + window.location.search;
      if (next !== place) {
        place = next;
        seconds = 0;
        if (shown && shown === ui.teaser) hideTeaser();
        shown = null;
      }
      if (document.visibilityState === 'hidden' || host.style.display === 'none') return;
      seconds += 1;
      const teaser = teasers.find((item) => item.delaySeconds === seconds && TEASER_PAGES[item.page].isPage());
      if (!teaser || ui.page || state.open || tab.get(`teaser-${teaser.page}`) || !TEASER_PAGES[teaser.page].canShow()) return;
      // Önceki sayfadan kalan karşılama balonunun yerine geçer.
      hideTeaser();
      showTeaser(pageTeaserView(teaser));
      shown = ui.teaser;
      tab.set(`teaser-${teaser.page}`, '1');
    }, PAGE_TICK_MS);
  }

  /** Beden önerilebilen üründe balon Bedenimi Bul'u başlatır, diğerlerinde sohbeti açar. */
  function pageTeaserView(teaser) {
    const placement = `${teaser.page}_teaser`;
    if (teaser.page === 'product' && pageTools.names.indexOf('size') >= 0) {
      const { productId } = pageTools;
      return {
        text: SIZE_TEASER_TEXT,
        symbol: 'ruler',
        onOpen: () => {
          trackClick(placement, { productAction: PAGE_TOOLS.size.clickType, productId });
          openTool('size', productId, ui.launcher);
        },
      };
    }
    return { text: teaser.text, onOpen: () => { trackClick(placement); openPrompt(teaser); } };
  }

  /** Balondan açılan sohbette asistanın sorusu { page, text, node }; ziyaretçi yazınca sunucudaki kaydı yerine geçer. */
  let prompt = null;

  function openPrompt(teaser) {
    prompt = { page: teaser.page, text: teaser.text, node: null };
    state.view = 'chat';
    toggle(true);
    showPrompt();
  }

  /** Sohbet yazılmaya hazır olunca (yüklenince, telefon girilince) soruyu sohbetin sonuna ekler. */
  function showPrompt() {
    if (!prompt || (prompt.node && prompt.node.isConnected) || !state.loaded || state.phoneRequired || state.blocked) return;
    prompt.node = addMessage({ role: 'assistant', text: prompt.text }, true);
    scrollToBottom();
  }

  function clearPrompt() {
    if (prompt && prompt.node) prompt.node.remove();
    prompt = null;
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Yönlendirmeler
  // ---------------------------------------------------------------------------------------------------------------

  const SHORTCUT_ICONS = { order_tracking: 'truck', link: 'external', message: 'chat' };

  /** Bu adresi açan yönlendirme (asistan metnindeki bağlantı da aynı ayara uyar ve sayılır); yoksa undefined. */
  function shortcutPage(href) {
    return list(ui && ui.config.shortcuts).find((shortcut) => safeUrl(shortcut.url) === href);
  }

  /** Sayfayı sitenin üstündeki pencerede açar; Ctrl / Shift / orta tuşla tıklama tarayıcıya bırakılır (yeni sekme). */
  function openPage(event, href, title) {
    if (event.defaultPrevented || event.button || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    showPage(href, title, event.currentTarget);
  }

  /** opener: pencere kapanınca odağın döneceği öğe; pencere kendiliğinden açıldıysa null. */
  function showPage(href, title, opener) {
    const loading = el('div', { class: 'sf-page-loading', role: 'status' }, 'Sayfa yükleniyor…');
    const frame = el('iframe', { src: href, name: PAGE_FRAME_NAME, title, allow: 'clipboard-write', onload: () => loading.remove() });
    showLayer({
      title,
      opener,
      action: el('a', { class: 'sf-btn sf-btn-link', href, target: '_blank', rel: 'noopener' }, icon('external'), 'Yeni sekmede aç'),
      body: el('div', { class: 'sf-page-body' }, loading, frame),
    });
  }

  /** Sitenin üstünde pencere açar. action: başlıktaki ek düğme. isFit: pencere içeriği kadar yer kaplar. */
  function showLayer({ title, opener, action, body, isFit }) {
    closePage();

    const close = el('button', { type: 'button', class: 'sf-icon-btn', 'aria-label': 'Pencereyi kapat', title: 'Kapat', onclick: () => closePage() }, icon('close'));
    const layer = el('div', { class: 'sf-page-layer' },
      // Arka plana basınca kapanmaz: doldurulmakta olan form (iade talebi vb.) yanlışlıkla kaybolmasın.
      el('div', { class: `sf-page${isFit ? ' sf-page-fit' : ''}`, role: 'dialog', 'aria-modal': 'true', 'aria-label': title },
        el('div', { class: 'sf-page-head' },
          el('div', { class: 'sf-page-title', title }, title),
          action,
          close),
        body));
    layer.addEventListener('keydown', (e) => { if (e.key === 'Escape') closePage(); });

    // Pencere açıkken arkadaki sohbete klavyeyle girilmez.
    const covered = Array.from(ui.root.children);
    covered.forEach((node) => node.toggleAttribute('inert', true));
    ui.page = { layer, covered, opener };
    ui.root.append(layer);
    close.focus({ preventScroll: true });
  }

  function closePage() {
    const current = ui.page;
    if (!current) return;
    ui.page = null;
    current.layer.remove();
    current.covered.forEach((node) => node.toggleAttribute('inert', false));
    if (!isMobile() && current.opener && current.opener.isConnected) current.opener.focus({ preventScroll: true });
    schedulePoll();
  }

  /** WhatsApp sohbet bağlantısı (wa.me, api / web / chat.whatsapp.com). */
  function isWhatsApp(href) {
    try {
      return /(^|\.)(wa\.me|whatsapp\.com)$/i.test(new URL(href).hostname);
    } catch (e) {
      return false;
    }
  }

  /**
   * Süzgece uyan yönlendirmelerin düğmeleri. placement: tıklama verisindeki yeri. onOpen: sayfa açan düğmeye basılınca.
   * iconOnly: yalnız simge (sohbetin başlığı); yazı ekran okuyucuya ve fareyle üstüne gelince görünür. WhatsApp bağlantısı
   * her yerde WhatsApp simgesiyle çıkar.
   */
  function shortcutNodes(className, placement, filter, onOpen, iconOnly) {
    return list(ui.config.shortcuts).filter(filter).map((shortcut) => {
      const href = shortcut.type === 'message' ? null : safeUrl(shortcut.url);
      const symbol = icon(href && isWhatsApp(href) ? 'whatsapp' : SHORTCUT_ICONS[shortcut.type] || 'external');
      const content = iconOnly ? symbol : [symbol, el('span', null, shortcut.label)];
      const name = { 'aria-label': iconOnly ? shortcut.label : null, title: iconOnly ? shortcut.label : null };
      if (shortcut.type === 'message') {
        const send = () => {
          trackClick(placement, { message: shortcut.message });
          ask(shortcut.message);
        };
        return shortcut.message ? el('button', Object.assign({ type: 'button', class: className, onclick: send }, name), content) : null;
      }
      const open = (e) => {
        trackClick(placement, { url: shortcut.url });
        if (onOpen) onOpen();
        if (shortcut.isPopup) openPage(e, href, shortcut.label);
      };
      return href ? el('a', Object.assign({ class: className, href, target: '_blank', rel: 'noopener', onclick: open }, name), content) : null;
    }).filter(Boolean);
  }

  const inLauncher = (shortcut) => shortcut.isShownInLauncher;
  const inHeader = (shortcut) => shortcut.isShownInHeader;
  /** Alanı olmayan eski ayarda yönlendirmelerin hepsi sohbetin başındaydı. */
  const inChat = (shortcut) => shortcut.isShownInChat !== false;

  function shortcutButtons(placement, filter, onOpen) {
    const buttons = shortcutNodes('sf-shortcut', placement, filter, onOpen);
    return buttons.length ? el('div', { class: 'sf-shortcuts' }, buttons) : null;
  }

  /** Yaprakların yatayla açısı: ilki en okunur yerde (yatay), sonrakiler yukarı doğru; komşular arası en çok FAN_STEP derece. */
  const FAN_STEP = 27;
  const FAN_MAX_ANGLE = 80;
  /** Fare düğmeden yaprağa geçerken yelpaze kapanmasın. */
  const FAN_CLOSE_MS = 300;

  /** Açma düğmesinin çevresindeki yelpazeyi kurar; gösterilecek yönlendirme yoksa düğme eskisi gibi çalışır. */
  function startFan() {
    const petals = shortcutNodes('sf-petal', 'launcher', inLauncher, () => { setFan(false); stopAttention(); });
    if (!petals.length) return;
    const step = petals.length > 1 ? Math.min(FAN_STEP, FAN_MAX_ANGLE / (petals.length - 1)) : 0;
    const side = ui.root.classList.contains('sf-left') ? -1 : 1;
    petals.forEach((petal, index) => {
      petal.style.setProperty('--sf-angle', `${side * step * index}deg`);
      petal.style.setProperty('--sf-delay', `${index * 40}ms`);
    });
    const fan = el('div', { class: 'sf-fan', role: 'group', 'aria-label': 'Hızlı seçenekler' }, petals);
    ui.launcher.after(fan);

    let closing = null;
    const open = () => { clearTimeout(closing); setFan(!state.open); };
    const close = () => { clearTimeout(closing); closing = setTimeout(() => setFan(false), FAN_CLOSE_MS); };
    [ui.launcher, fan].forEach((node) => {
      // Dokunmada da pointerenter gelir; orada düğme doğrudan sohbeti açar.
      node.addEventListener('pointerenter', (e) => { if (e.pointerType === 'mouse') open(); });
      node.addEventListener('pointerleave', close);
      node.addEventListener('focusin', (e) => { if (e.target.matches(':focus-visible')) open(); });
      node.addEventListener('focusout', close);
      node.addEventListener('keydown', (e) => { if (e.key === 'Escape') setFan(false); });
    });
  }

  function setFan(open) {
    ui.root.classList.toggle('sf-fan-on', open);
  }

  /**
   * Yeni sohbetin başındaki düğmeler (ayarda "Sohbetin içinde göster" açık olanlar). Telefon beklenirken yalnız sayfa açanlar:
   * soru telefondan sonra sorulabilir.
   */
  function showShortcuts(linksOnly) {
    if (ui.shortcuts) ui.shortcuts.remove();
    ui.shortcuts = shortcutButtons('chat', (shortcut) => inChat(shortcut) && (!linksOnly || shortcut.type !== 'message'));
    if (ui.shortcuts) appendNode(ui.shortcuts);
  }

  /** Sohbet hazır olunca (yüklenince, telefon girilince) sorulacak hazır soru. */
  let question = null;
  /** Ürün sayfasındaki düğmeden istenen araç { tool (PAGE_TOOLS), productId }; sohbet hazır olunca başlatılır. */
  let pageRequest = null;

  function showChat() {
    if (state.open) showView('chat');
    else {
      state.view = 'chat';
      toggle(true);
    }
  }

  /** Sohbeti açar ve hazır soruyu ziyaretçinin mesajı olarak gönderir. */
  function ask(text) {
    question = text;
    pageRequest = null;
    showChat();
    sendQuestion();
  }

  /**
   * Ürün sayfasındaki araç düğmesine ya da beden balonuna basıldı. Araç sohbette sürer; mağaza o aracın müşterisini sohbete
   * aktarmıyorsa araç sayfadaki pencerede açılır.
   */
  function openTool(name, productId, opener) {
    const tool = PAGE_TOOLS[name];
    if (tool.openWindow && ui.config[tool.inChat] === false) {
      hideTeaser();
      tool.openWindow(productId, opener);
      return;
    }
    askTool(name, productId);
  }

  /** Sohbeti açar ve aracın formunu ürün için sohbete getirir; ad soyad ve telefon eksikse önce onlar istenir. */
  function askTool(name, productId) {
    question = null;
    pageRequest = { tool: PAGE_TOOLS[name], productId };
    showChat();
    // Başlangıç formu zaten ekrandaysa neden istendiği seçilen araca göre yeniden yazılır.
    if (state.phoneRequired && !state.busy) {
      removePhoneGate();
      showPhoneGate('start');
    }
    sendQuestion();
  }

  /** Sohbetin son mesajı aracın bu ürün için açık formuysa öğesi; değilse null. */
  function shownToolForm({ tool, productId }) {
    const last = Array.from(shown.values()).pop();
    const isOpen = (card) => card.type === tool.card && String(card.productId) === productId && !card.isRegistered;
    return last && list(last.message.cards).some(isOpen) ? last.node : null;
  }

  /** Ürün sayfasından istenen aracı ya da hazır soruyu gönderir; sohbet hazır değilse bekletir. */
  function sendQuestion() {
    showPrompt();
    if (state.busy || !state.loaded || state.phoneRequired || state.blocked) return;
    if (pageRequest) {
      const request = pageRequest;
      pageRequest = null;
      const form = shownToolForm(request);
      if (form) ui.messages.scrollTop = Math.max(0, form.offsetTop - 12);
      else runAction(request.tool.action, { productId: request.productId, isProductPage: true });
      return;
    }
    if (!question) return;
    // Yazılmakta olan mesaj kaybolmaz; hazır sorudan sonra yazma alanına geri konur.
    const draft = ui.textarea.value;
    ui.textarea.value = question;
    question = null;
    sendMessage();
    if (draft) {
      ui.textarea.value = draft;
      autosize(ui.textarea);
    }
  }

  function toggle(open) {
    const next = typeof open === 'boolean' ? open : !state.open;
    state.open = next;
    setFan(false);
    if (!next && state.full) setFull(false);
    ui.panel.hidden = !next;
    ui.root.classList.toggle('sf-open', next);
    ui.launcher.setAttribute('aria-expanded', String(next));
    ui.launcher.setAttribute('aria-label', next ? 'Sohbeti kapat' : 'Sohbeti aç');
    ui.launcher.textContent = '';
    ui.launcher.append(...launcherContent(ui.launcherStyle, ui.title, next));
    tab.set('open', next ? '1' : '0');
    renderBadge();
    schedulePoll();

    if (next) {
      stopAttention();
      // Açma düğmesindeki dikkat çekici halka yalnız sohbet hiç açılmadıysa döner.
      if (!local.get('seen')) {
        local.set('seen', '1');
        ui.root.classList.add('sf-seen');
      }
      // Bu ziyarette son bakılan görünüm; ilk açılışta önceki sohbet varsa liste, yoksa doğrudan sohbet.
      showView(state.view || tab.get('view') || (readChats().length ? 'list' : 'chat'));
    } else {
      closeDetails(true);
      cancelRecording();
      stopPlaying();
    }
  }

  /** Sohbet ile "Mesajlar" listesi arasında geçer. */
  function showView(view) {
    state.view = view === 'list' ? 'list' : 'chat';
    tab.set('view', state.view);
    const isList = state.view === 'list';
    ui.chatView.hidden = isList;
    ui.listView.hidden = !isList;
    if (isList) {
      closeDetails(true);
      cancelRecording();
      stopPlaying();
      state.confirmDelete = null;
      renderChats();
      refreshChats();
      if (!isMobile()) setTimeout(() => ui.newChat.focus({ preventScroll: true }), 50);
      return;
    }

    const chat = readChats().find((item) => item.token === sessionToken);
    if (chat && chat.unread) {
      trackChat(sessionToken, [], true);
      scrollToBottom();
    }
    ensureLoaded();
    schedulePoll();
    if (!isMobile()) setTimeout(focusInput, 50);
  }

  // ---------------------------------------------------------------------------------------------------------------
  // "Mesajlar" ekranı
  // ---------------------------------------------------------------------------------------------------------------

  function renderChats() {
    const chats = readChats();
    ui.chatCount.textContent = `${chats.length} sohbet`;
    ui.chats.textContent = '';
    if (chats.length) {
      appendChildren(ui.chats, chats.map(chatRow));
    } else {
      ui.chats.append(el('div', { class: 'sf-chats-empty' }, el('strong', null, 'Henüz sohbetiniz yok'), 'Sorularınız için yeni bir sohbet başlatın.'));
    }
    updateNewChat();
  }

  /** Cevap beklenirken başka sohbete geçilmez: gelen cevap yanlış sohbete yazılmasın. */
  function updateNewChat() {
    ui.newChat.disabled = state.busy && isTracked(sessionToken);
  }

  function chatRow(chat) {
    if (state.confirmDelete === chat.token) {
      return el('div', { class: 'sf-chat' },
        el('div', { class: 'sf-chat-confirm', role: 'group', 'aria-label': 'Sohbeti sil' },
          el('span', null, 'Sohbet listenizden silinsin mi?'),
          el('div', { class: 'sf-actions' },
            el('button', { type: 'button', class: 'sf-btn', onclick: () => confirmDelete(null) }, 'Vazgeç'),
            el('button', { type: 'button', class: 'sf-btn sf-btn-danger', onclick: () => deleteChat(chat.token) }, 'Sil'))));
    }

    const unread = Number(chat.unread) || 0;
    return el('div', { class: `sf-chat${chat.token === sessionToken ? ' sf-chat-active' : ''}${unread ? ' sf-chat-unread' : ''}` },
      el('button', { type: 'button', class: 'sf-chat-open', onclick: () => openChat(chat.token) },
        el('span', { class: 'sf-avatar', 'aria-hidden': 'true' }, icon('chat')),
        el('span', { class: 'sf-chat-text' },
          el('span', { class: 'sf-chat-title' }, chat.title),
          el('span', { class: 'sf-chat-sub' },
            el('span', { class: 'sf-chat-preview' }, chat.preview),
            el('span', { class: 'sf-chat-time' }, agoLabel(messageDate(chat.at))))),
        unread ? el('span', { class: 'sf-chat-count', 'aria-label': `${unread} yeni mesaj` }, unread > 9 ? '9+' : unread) : null),
      el('button', { type: 'button', class: 'sf-icon-btn sf-remove', 'aria-label': 'Sohbeti sil', title: 'Sil', onclick: () => confirmDelete(chat.token) }, icon('trash')));
  }

  function confirmDelete(token) {
    state.confirmDelete = token;
    renderChats();
  }

  /** Sohbeti bu tarayıcıdan kaldırır (mağazadaki kayıt silinmez). */
  function deleteChat(token) {
    if (state.busy) return;
    state.confirmDelete = null;
    forgetChat(token);
    if (token === sessionToken) switchChat(null);
    renderChats();
  }

  function openChat(token) {
    if (token !== sessionToken) {
      if (state.busy) return;
      switchChat(token);
    }
    showView('chat');
  }

  /** Yeni sohbet. Açık sohbete henüz bir şey yazılmadıysa o kullanılır (boş oturum birikmez). */
  function startNewChat() {
    if (isTracked(sessionToken)) {
      if (state.busy) return;
      switchChat(null);
    }
    showView('chat');
  }

  /** Ekrandaki sohbeti bırakır; seçilen sohbet (token boşsa yenisi) sohbet görünümü açılınca yüklenir. */
  function switchChat(token) {
    clearTimeout(pollTimer);
    question = null;
    pageRequest = null;
    closeDetails(true);
    setBlocked(false);
    setToken(token);
    state.loaded = false;
    clearThread();
    setRating(null);
    setPhoneRequired(false);
  }

  function clearThread() {
    cancelRecording();
    stopPlaying();
    ui.thread.textContent = '';
    ui.phoneGate = null;
    ui.shortcuts = null;
    ui.operatorTyping = null;
    ui.rating = null;
    ui.lastDay = null;
    seenIds.clear();
    shown.clear();
    lastCreated = null;
    lastAnswer = null;
    reportedAnswer = null;
  }

  let refreshedAt = 0;

  /** Ekranda olmayan sohbetlere yazılan temsilci mesajlarını listeye işler; süresi dolan sohbeti listeden düşürür. */
  async function refreshChats() {
    if (Date.now() - refreshedAt < REFRESH_CHATS_MS) return;
    refreshedAt = Date.now();
    for (const chat of readChats().slice(0, REFRESH_CHATS)) {
      if (destroyed) return;
      // Yüklenmiş sohbet zaten yoklanıyor.
      if (chat.token === sessionToken && state.loaded) continue;
      try {
        const data = await post('history', { publicKey, sessionToken: chat.token, after: chat.at });
        if (isTracked(chat.token)) trackChat(chat.token, data && data.messages, chat.token === sessionToken && isChatVisible());
      } catch (e) {
        if (e.code !== SESSION_EXPIRED) break;
        forgetChat(chat.token);
      }
    }
    if (!destroyed && state.view === 'list') renderChats();
  }

  /** Masaüstünde tam ekran: sohbet bütün pencereyi kaplar, içerik ortada okunur genişlikte kalır. */
  function setFull(full) {
    const atBottom = ui.messages.scrollHeight - ui.messages.scrollTop - ui.messages.clientHeight < 40;
    state.full = full;
    ui.root.classList.toggle('sf-full', full);
    const label = full ? 'Küçült' : 'Tam ekran';
    ui.expands.forEach((expand) => {
      expand.textContent = '';
      expand.append(icon(full ? 'shrink' : 'expand'));
      expand.setAttribute('aria-label', label);
      expand.setAttribute('title', label);
      expand.setAttribute('aria-pressed', String(full));
    });
    tab.set('full', full ? '1' : '0');
    if (atBottom) scrollToBottom();
    if (isChatVisible() && !isMobile()) focusInput();
  }

  /** Yazma alanına, telefon bekleniyorsa telefon alanına odaklanır (isteğe bağlı form odağı almaz). */
  function focusInput() {
    const gate = ui.phoneGate && ui.phoneGate.isConnected && ui.phoneGate.dataset.kind !== 'offer' ? ui.phoneGate : null;
    if (!gate) return ui.textarea.focus();
    // Ad yazılıysa sıra telefondadır. ("name" formun kendi özelliği de olduğundan alan namedItem ile alınır.)
    const name = gate.elements.namedItem('name');
    (name.value.trim() ? gate.elements.namedItem('phone') : name).focus();
  }

  async function ensureLoaded() {
    if (state.loaded || state.loading) return;
    state.loading = true;
    setBusy(true);
    try {
      const data = await startSession(true);
      clearThread();
      const history = list(data && data.messages);
      const needsPhone = !!(data && data.isPhoneRequired);
      if (history.length === 0) {
        appendNode(el('div', { class: 'sf-hero' },
          avatar(false),
          el('div', { class: 'sf-hero-copy' },
            el('div', { class: 'sf-hero-title' }, ui.title),
            el('div', { class: 'sf-hero-text' }, !hasProducts()
              ? 'Merak ettiklerinizi sorun, hemen yanıtlayalım.'
              : canOrder()
                ? 'Ürünlerimiz hakkında sorularınızı yanıtlar, size uygun ürünü bulur; siparişinizi de buradan verebilirsiniz.'
                : 'Ürünlerimiz hakkında sorularınızı yanıtlar, size uygun ürünü bulur.')),
          showcase()));
        // Telefon bekleniyorsa açılış mesajı telefon girildikten sonra gelir.
        if (!needsPhone) addWelcome();
        showShortcuts(needsPhone);
      } else {
        history.forEach((message) => addMessage(message, false));
        trackChat(sessionToken, history, isChatVisible());
        syncPreview();
      }
      state.loaded = true;
      activeAt = lastCreated ? messageDate(lastCreated).getTime() : Date.now();
      updateRate();
      markStale();
      if (cartNotice) appendSystem(cartNotice);
      cartNotice = null;
      if (needsPhone) {
        showPhoneGate('start');
      } else {
        setPhoneRequired(false);
        offerPhone(!!(data && data.isPhoneAsked), history.slice(-1));
      }
    } catch (e) {
      appendSystem(e.message, () => ensureLoaded());
    } finally {
      state.loading = false;
      setBusy(false);
      scrollToBottom();
      schedulePoll();
      sendQuestion();
    }
  }

  /** Cevap beklenirken düğmeleri kapatır; label verilirse göstergenin yanında ne beklendiği yazar. */
  function setBusy(busy, label) {
    state.busy = busy;
    ui.root.classList.toggle('sf-busy', busy);
    updateSend();
    updateNewChat();
    if (busy) {
      if (!ui.typing) {
        ui.typingLabel = el('div', { class: 'sf-typing-label' });
        ui.typing = el('div', { class: 'sf-typing-row', role: 'status' },
          avatar(false), el('div', { class: 'sf-typing' }, el('span'), el('span'), el('span'), ui.typingLabel));
      }
      ui.typingLabel.textContent = label || '';
      ui.typingLabel.hidden = !label;
      ui.typing.setAttribute('aria-label', label || 'Yazıyor');
      ui.thread.append(ui.typing);
      scrollToBottom();
    } else if (ui.typing) {
      ui.typing.remove();
    }
  }

  function updateSend() {
    ui.send.disabled = state.busy || state.phoneRequired || state.blocked || (!ui.textarea.value.trim() && !hasDraft());
    ui.attach.disabled = state.busy || state.phoneRequired || state.blocked;
    const showMic = canRecord() && !ui.textarea.value.trim() && !hasDraft();
    ui.mic.hidden = !showMic;
    ui.mic.disabled = ui.attach.disabled;
    ui.send.hidden = showMic;
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Fotoğraf ve PDF
  // ---------------------------------------------------------------------------------------------------------------

  /** Gönderilmeyi bekleyen fotoğrafı yazma alanının üstünde gösterir; boş değer kaldırır. */
  function setDraft(photo, doc) {
    ui.photo = photo || null;
    ui.document = doc || null;
    ui.photoDraft.textContent = '';
    ui.photoDraft.hidden = !hasDraft();
    if (hasDraft()) {
      const removeLabel = ui.photo ? 'Fotoğrafı kaldır' : 'PDF\'i kaldır';
      ui.photoDraft.append(
        el('div', { class: 'sf-photo-thumb' },
          ui.photo ? el('img', { src: ui.photo, alt: 'Eklenen fotoğraf' }) : el('div', { class: 'sf-doc-thumb' }, icon('file')),
          el('button', {
            type: 'button', class: 'sf-photo-remove', 'aria-label': removeLabel, title: removeLabel,
            onclick: () => { setDraft(null, null); if (!isMobile()) focusInput(); },
          }, icon('close'))),
        el('div', { class: 'sf-photo-hint' }, ui.document
          ? [el('div', { class: 'sf-file-name' }, ui.document.name), sizeLabel(ui.document.size)]
          : hasProducts()
            ? 'Fotoğraftaki ürünü ya da benzerlerini sizin için arayalım. İsterseniz bir not da yazabilirsiniz.'
            : 'Sorunuzu da yazarsanız daha iyi yardımcı oluruz.'));
    }
    updateSend();
  }

  const hasDraft = () => !!(ui.photo || ui.document);

  const isPdf = (file) => /^application\/(x-)?pdf$/i.test(file.type) || /\.pdf$/i.test(file.name);

  /** Seçilen dosyayı gönderilmeyi bekleyen fotoğraf ya da PDF yapar. */
  async function pickFile() {
    const file = ui.fileInput.files && ui.fileInput.files[0];
    // Aynı dosya yeniden seçilebilsin.
    ui.fileInput.value = '';
    if (!file) return;
    if (isPdf(file)) {
      await pickDocument(file);
      return;
    }
    try {
      setDraft(await readPhoto(file), null);
      if (!isMobile()) focusInput();
    } catch (e) {
      appendSystem(await rejectFile(file));
    }
  }

  async function pickDocument(file) {
    if (file.size > MAX_DOCUMENT_BYTES) {
      appendSystem(`PDF en fazla ${MAX_DOCUMENT_BYTES / 1048576} MB olabilir.`);
      return;
    }
    try {
      if (!file.size) throw new Error('empty');
      setDraft(null, { name: file.name, size: file.size, data: await readBase64(file) });
      if (!isMobile()) focusInput();
    } catch (e) {
      appendSystem('Bu PDF açılamadı; dosyayı yeniden seçin.');
    }
  }

  /** Mağazada resimle arama kapandıysa (ayar önbelleği eski) düğme kaldırılır; ayar yeniden okunur. */
  function disablePhoto() {
    setDraft(null, null);
    ui.config.canSendPhoto = false;
    ui.attach.hidden = true;
    ui.composerBox.classList.remove('sf-has-attach');
    local.remove('config');
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Sesli mesaj
  // ---------------------------------------------------------------------------------------------------------------

  const voiceType = window.MediaRecorder && navigator.mediaDevices && navigator.mediaDevices.getUserMedia && typeof MediaRecorder.isTypeSupported === 'function'
    ? VOICE_TYPES.find((type) => MediaRecorder.isTypeSupported(type)) || null
    : null;

  const canRecord = () => !!(voiceType && ui.config.canSendVoice);
  const secondsLabel = (seconds) => `${Math.floor(seconds / 60)}:${pad(Math.floor(seconds % 60))}`;

  /** Süren ya da gönderilmeyi bekleyen kayıt: { stream, recorder, chunks, startedAt, seconds, timer }; yoksa null. */
  let recording = null;

  async function startRecording() {
    if (recording || state.busy || !state.loaded || state.phoneRequired || state.blocked) return;
    const current = { stream: null, recorder: null, chunks: [], startedAt: 0, seconds: 0, timer: null };
    recording = current;
    stopPlaying();
    try {
      current.stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      // İzin penceresi açıkken sohbet kapatıldıysa.
      if (recording !== current) {
        releaseRecording(current);
        return;
      }
      current.recorder = new MediaRecorder(current.stream, { mimeType: voiceType, audioBitsPerSecond: VOICE_BITS_PER_SECOND });
      current.recorder.ondataavailable = (e) => { if (e.data && e.data.size) current.chunks.push(e.data); };
      current.recorder.start();
    } catch (e) {
      releaseRecording(current);
      if (recording !== current) return;
      recording = null;
      appendSystem(e && e.name === 'NotAllowedError'
        ? 'Mikrofon izni verilmedi; tarayıcınızın ayarlarından izin verip tekrar deneyin.'
        : 'Mikrofona ulaşılamadı; bağlı olduğunu kontrol edin ya da mesajınızı yazın.');
      return;
    }
    current.startedAt = Date.now();
    showRecorder(current);
  }

  function showRecorder(current) {
    const max = Number(ui.config.maxVoiceSeconds) || VOICE_DEFAULT_MAX_SECONDS;
    const time = el('div', { class: 'sf-record-time', role: 'timer' }, secondsLabel(0));
    const label = el('div', { class: 'sf-record-label' }, 'Kaydediliyor…');
    const sendButton = el('button', { type: 'button', class: 'sf-send', 'aria-label': 'Sesli mesajı gönder', title: 'Gönder', onclick: () => sendRecording() }, icon(THEMES[ui.config.themeCode] ? THEMES[ui.config.themeCode].sendIcon : 'send'));
    ui.recorder.textContent = '';
    ui.recorder.classList.remove('sf-record-done');
    ui.recorder.append(
      el('button', { type: 'button', class: 'sf-attach', 'aria-label': 'Kaydı sil', title: 'Kaydı sil', onclick: () => { cancelRecording(); if (!isMobile()) focusInput(); } }, icon('trash')),
      el('span', { class: 'sf-record-dot', 'aria-hidden': 'true' }), time, label, sendButton);
    ui.recorder.hidden = false;
    ui.composerBox.hidden = true;
    sendButton.focus({ preventScroll: true });
    current.timer = setInterval(() => {
      current.seconds = Math.min(max, (Date.now() - current.startedAt) / 1000);
      time.textContent = secondsLabel(current.seconds);
      if (current.seconds < max) return;
      // Süre dolunca kayıt durur, ziyaretçinin göndermesi beklenir.
      clearInterval(current.timer);
      if (current.recorder.state !== 'inactive') current.recorder.stop();
      ui.recorder.classList.add('sf-record-done');
      label.textContent = 'En uzun süreye ulaşıldı';
    }, 200);
  }

  /** Mikrofonu bırakır; tarayıcının kayıt göstergesi söner. */
  function releaseRecording(current) {
    clearInterval(current.timer);
    if (current.stream) current.stream.getTracks().forEach((track) => track.stop());
  }

  function hideRecorder() {
    ui.recorder.hidden = true;
    ui.recorder.textContent = '';
    ui.composerBox.hidden = false;
  }

  function cancelRecording() {
    if (!recording) return;
    const current = recording;
    recording = null;
    releaseRecording(current);
    if (ui) hideRecorder();
  }

  /** Kaydı bitirip gönderir; yanlışlıkla dokunmayla oluşan çok kısa kayıt gönderilmez. */
  function sendRecording() {
    const current = recording;
    if (!current || !current.recorder || state.busy) return;
    const seconds = current.recorder.state === 'inactive' ? current.seconds : (Date.now() - current.startedAt) / 1000;
    if (seconds < VOICE_MIN_SECONDS) {
      cancelRecording();
      appendSystem('Kayıt çok kısa; mikrofona dokunup konuştuktan sonra gönderin.');
      return;
    }
    const finish = () => {
      if (recording !== current) return;
      const blob = new Blob(current.chunks, { type: voiceType.split(';')[0] });
      cancelRecording();
      if (blob.size) sendVoice({ blob, url: URL.createObjectURL(blob), seconds: Math.max(1, Math.round(seconds)) });
      else appendSystem('Ses kaydedilemedi; tekrar deneyin ya da mesajınızı yazın.');
    };
    if (current.recorder.state === 'inactive') {
      finish();
      return;
    }
    // Son parça stop'tan sonra gelir.
    current.recorder.onstop = finish;
    current.recorder.stop();
  }

  const readBase64 = (blob) => new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result).slice(String(reader.result).indexOf(',') + 1));
    reader.onerror = () => reject(new ChatError('Ses kaydı okunamadı; yeniden kaydedin.', 0, null));
    reader.readAsDataURL(blob);
  });

  async function sendVoice(voice) {
    if (state.busy || !state.loaded) return;
    const product = ui.sheet ? ui.sheet.product : null;
    const token = sessionToken;
    closeDetails();
    closeRating();
    removePhoneGate('action');
    const cards = [{ type: 'voice', localUrl: voice.url, durationSeconds: voice.seconds }];
    if (product) cards.unshift({ type: 'viewed_product', name: product.name, imageUrl: product.imageUrl });
    const pending = addMessage({ role: 'visitor', cards }, true);
    pending.classList.add('sf-pending', 'sf-msg-new');
    setBusy(true, VOICE_BUSY_LABEL);
    try {
      const data = await call('message', { text: '', productId: product ? product.productId : null, pagePath: window.location.pathname, pageTitle: document.title, pageTeaser: prompt ? prompt.page : null, voice: await readBase64(voice.blob), voiceSeconds: voice.seconds });
      rememberChatTouch();
      pending.remove();
      clearPrompt();
      URL.revokeObjectURL(voice.url);
      appendMessages(data && data.messages);
      offerPhone(!!(data && data.isPhoneAsked), data && data.messages);
    } catch (e) {
      pending.remove();
      if (e.code === PHONE_REQUIRED) showPhoneGate('start');
      // Kabul edilmeyen kayıt yeniden gönderilmez; bağlantı vb. hatada kayıt kaybolmaz.
      else appendSystem(e.message, VOICE_REJECTED.indexOf(e.code) < 0 && e.code !== VISITOR_BLOCKED ? () => { if (token === sessionToken) sendVoice(voice); } : null);
      if (e.code === VOICE_UNAVAILABLE) disableVoice();
      if (e.code === VISITOR_BLOCKED) setBlocked(true);
    } finally {
      setBusy(false);
      schedulePoll();
      sendQuestion();
    }
  }

  /** Mağazada sesli mesaj kapandıysa (ayar önbelleği eski) düğme kaldırılır; ayar yeniden okunur. */
  function disableVoice() {
    ui.config.canSendVoice = false;
    local.remove('config');
    updateSend();
  }

  /** Aynı anda tek kayıt çalar. */
  let playing = null;

  function stopPlaying() {
    if (playing) playing.pause();
    playing = null;
  }

  /** Numarası sitede kayıtlı ziyaretçiye açılış mesajından sonra gösterilir; kayıtlı bilgi içermez. */
  const RECOGNIZED_TEXT = 'Tekrar hoş geldiniz! Sitemizde kayıtlısınız; sipariş verirken bilgilerinizi yeniden yazmanıza gerek yok, isterseniz kayıtlı adresinizi kullanırız.';
  /** Telefon kaydedilince numara sitedeki üyelerde arka planda aranır; sonuç bu süre içinde gelmezse artık beklenmez. */
  const MEMBER_WAIT_MS = 60 * 1000;

  /** Üye araması beklenen sohbet { token, until }; beklenmiyorsa null. */
  let memberWait = null;

  /** Yoklamanın getirdiği sonuç: aranan numara sitede kayıtlıysa bilgi mesajı bir kez gösterilir. */
  function showRecognized(isRecognized) {
    if (!memberWait) return;
    if (memberWait.token !== sessionToken || Date.now() > memberWait.until) {
      memberWait = null;
      return;
    }
    if (!isRecognized) return;
    memberWait = null;
    const node = addMessage({ role: 'assistant', text: RECOGNIZED_TEXT }, true);
    // Ziyaretçi henüz yazmadıysa bilgi açılış mesajıyla düğmelerin arasında durur.
    if (ui.shortcuts && node.previousElementSibling === ui.shortcuts) ui.thread.insertBefore(node, ui.shortcuts);
    scrollToBottom();
  }

  /** Açılıştaki ürün kartları (config.featuredProducts; sunucu yalnız Cam temasında gönderir). Karta basınca ürün asistana sorulur. */
  function showcase() {
    const cards = list(ui.config.featuredProducts).filter((product) => product && product.name && safeUrl(product.imageUrl)).slice(0, 2).map((product) =>
      el('button', { type: 'button', class: 'sf-polaroid', title: product.name, onclick: () => ask(`${product.name} hakkında bilgi alabilir miyim?`) },
        image(product.imageUrl, 'sf-polaroid-img', ''),
        el('span', { class: 'sf-polaroid-name' }, product.name)));
    return cards.length ? el('div', { class: 'sf-showcase', role: 'group', 'aria-label': 'Öne çıkan ürünler' }, cards) : null;
  }

  function addWelcome() {
    addMessage({ role: 'assistant', text: ui.config.welcomeMessage || DEFAULT_WELCOME }, true);
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Ad soyad ve telefon formu
  // ---------------------------------------------------------------------------------------------------------------

  /**
   * Formun istendiği yerler. start: sohbetten önce, yazma alanı girilene kadar kapalıdır. offer: ilk cevaptan sonra, zorunlu değildir.
   * action: telefon gerektiren düğmeye basıldı (yetkiliye bildirme). cancel: formu kapatan düğme; start kapatılamaz.
   */
  const PHONE_GATES = {
    start: {
      title: 'Sohbete başlayalım',
      text: 'Size daha iyi yardımcı olabilmemiz ve gerektiğinde ulaşabilmemiz için bilgilerinizi girin.',
      submit: 'Sohbete başla', waiting: 'Açılıyor…',
    },
    offer: {
      title: 'Size ulaşabilelim',
      text: 'İsterseniz bilgilerinizi bırakın; sohbet yarıda kalırsa size ulaşalım.',
      submit: 'Kaydet', waiting: 'Kaydediliyor…', cancel: 'Şimdi değil',
    },
    action: {
      title: 'Size nasıl ulaşalım?',
      text: 'Devam etmek için adınızı ve cep telefonunuzu girin.',
      submit: 'Devam et', waiting: 'Kaydediliyor…', cancel: 'Vazgeç',
    },
  };

  /** Ziyaretçiden zaten bir şey isteyen ya da alışverişi süren kartlar; altlarında ayrıca telefon istenmez, sonraki cevap beklenir. */
  const NO_PHONE_OFFER_CARDS = STATEFUL_CARDS.concat(ALERT_CARDS, ORDER_CARDS, ['cart_added', 'size_form', 'try_on_form', 'delivery_form', 'operator_request', 'lead_form']);

  /** Yazma alanını telefon girilene kadar kapatır / açar. */
  function setPhoneRequired(required) {
    state.phoneRequired = required;
    updateComposer();
  }

  /** Mağaza ziyaretçiyi engellediyse yazma alanını kapatır; engel kalkınca açar. */
  function setBlocked(blocked) {
    if (state.blocked === !!blocked) return;
    state.blocked = !!blocked;
    updateComposer();
  }

  function updateComposer() {
    const locked = state.phoneRequired || state.blocked;
    ui.root.classList.toggle('sf-locked', locked);
    ui.textarea.disabled = locked;
    ui.textarea.placeholder = state.blocked ? BLOCKED_PLACEHOLDER
      : state.phoneRequired ? LOCKED_PLACEHOLDER
        : ui.sheet ? PRODUCT_PLACEHOLDER : DEFAULT_PLACEHOLDER;
    updateSend();
  }

  /**
   * Cep telefonunun rakamlarını 0532 123 45 67 biçimine getirir: "+90 5..." / "905..." başı atılır, 5 ile başlayana 0
   * eklenir, en fazla 11 rakam. Asıl doğrulama sunucudadır.
   */
  function phoneDigits(value) {
    let digits = String(value || '').replace(/\D/g, '');
    if (digits.indexOf('905') === 0) digits = digits.slice(2);
    if (digits[0] === '5') digits = `0${digits}`;
    return digits;
  }

  function formatPhone(digits) {
    return [digits.slice(0, 4), digits.slice(4, 7), digits.slice(7, 9), digits.slice(9, 11)].filter(Boolean).join(' ');
  }

  /** Yazarken biçimler; imleç aynı rakamın arkasında kalır (ortada düzeltme yapılabilsin). */
  function bindPhoneFormat(control) {
    control.addEventListener('input', () => {
      const raw = control.value;
      const caret = control.selectionStart === null ? raw.length : control.selectionStart;
      const normalized = phoneDigits(raw);
      const digits = normalized.slice(0, 11);
      const formatted = formatPhone(digits);
      if (formatted === raw) return;
      // Baş değiştiyse (0 eklendi, +90 atıldı) imleç ona göre kayar; sondaysa sonda kalır.
      const shift = normalized.length - raw.replace(/\D/g, '').length;
      let before = caret >= raw.length
        ? digits.length
        : Math.min(digits.length, Math.max(0, raw.slice(0, caret).replace(/\D/g, '').length + shift));
      control.value = formatted;
      let position = 0;
      while (before > 0 && position < formatted.length) {
        if (/\d/.test(formatted[position])) before--;
        position++;
      }
      try { control.setSelectionRange(position, position); } catch (e) { /* tel alanı imleç desteklemiyor */ }
    });
  }

  /** Bu sayfada girilen ad soyad ve telefon: yeni sohbette alanlara hazır gelir (tarayıcıda saklanmaz). */
  let lastName = '';
  let lastPhone = '';
  /** Ürün haberi için yazılan son e-posta adresi; aynı sohbetteki sonraki haber kartında hazır gelir. */
  let lastEmail = '';

  /**
   * İlk cevaptan sonra telefonu ister; ziyaretçi girmeden de yazabilir. Cevabın başı görünsün diye forma kaydırılmaz. Bu sohbette
   * "Şimdi değil" denmişse ya da son cevap zaten bir şey istiyorsa göstermez.
   */
  function offerPhone(isAsked, messages) {
    const isWaiting = list(messages).some((message) => list(message.cards).some((card) => NO_PHONE_OFFER_CARDS.indexOf(card.type) >= 0));
    if (!isAsked || isWaiting) {
      removePhoneGate('offer');
      return;
    }
    const chat = readChats().find((item) => item.token === sessionToken);
    if (state.phoneRequired || state.blocked || ui.phoneGate || (chat && chat.phoneOff)) return;
    showPhoneGate('offer');
  }

  /** Formu kaldırır; yazılanlar sonraki forma hazır gelir. kind verilirse yalnız o form kaldırılır. */
  function removePhoneGate(kind) {
    const gate = ui.phoneGate;
    if (!gate || (kind && gate.dataset.kind !== kind)) return;
    lastName = gate.elements.namedItem('name').value;
    lastPhone = gate.elements.namedItem('phone').value;
    gate.remove();
    ui.phoneGate = null;
  }

  /** Ad soyad (tek kutuda), cep telefonu ve izinler; bu sayfada daha önce yazılanlar hazır gelir. */
  function contactFields() {
    const name = input('name', lastName, { autocomplete: 'name', autocapitalize: 'words', placeholder: 'Örn. Ayşe Yılmaz', maxlength: 200 });
    const phone = input('phone', lastPhone, { type: 'tel', inputmode: 'tel', autocomplete: 'tel', placeholder: '05XX XXX XX XX', maxlength: 20 });
    bindPhoneFormat(phone);
    return { name, phone, nodes: [field('Ad Soyad', name), field('Cep telefonu', phone), ui.config.asksAdvertSms ? advertSmsField() : null, privacyNotice()] };
  }

  /**
   * Ad soyad (tek kutuda) ve telefon formu (PHONE_GATES): sohbetin sonunda durur, telefon kaydedilince kalkar. onSaved: telefon
   * kaydedildikten sonra çalışır. tool: form ürün sayfasındaki düğmenin bu aracı için isteniyor (yazıları araca göre değişir).
   */
  function showPhoneGate(kind, onSaved, tool = kind === 'start' && pageRequest ? pageRequest.tool : null) {
    const gate = Object.assign({}, PHONE_GATES[kind], tool ? tool.gate : null);
    if (kind !== 'offer') closeDetails(true);
    if (kind === 'start') setPhoneRequired(true);
    if (ui.phoneGate && ui.phoneGate.dataset.kind !== kind) removePhoneGate();
    if (!ui.phoneGate) {
      const error = errorBox();
      const { name, phone, nodes } = contactFields();
      const form = el('form', { class: 'sf-card sf-form sf-gate', 'data-kind': kind, novalidate: true },
        el('div', { class: 'sf-card-title' }, icon('user'), gate.title),
        el('div', { class: 'sf-muted' }, gate.text),
        nodes,
        error,
        el('div', { class: 'sf-actions' },
          gate.cancel ? el('button', { type: 'button', class: 'sf-btn', onclick: () => dismissPhoneGate(kind) }, gate.cancel) : null,
          el('button', { type: 'submit', class: 'sf-btn sf-btn-primary' }, gate.submit)));
      form.addEventListener('submit', (e) => {
        e.preventDefault();
        savePhone(name, phone, error, onSaved);
      });
      ui.phoneGate = form;
      appendNode(form);
    }
    if (kind === 'offer') return;
    scrollToBottom();
    if (state.open && !isMobile()) setTimeout(focusInput, 50);
  }

  /** "Şimdi değil" bu sohbette hatırlanır; "Vazgeç" yalnız formu kapatır (düğmeye yeniden basılabilir). */
  function dismissPhoneGate(kind) {
    removePhoneGate();
    if (kind === 'offer') flagChat('phoneOff');
    if (!isMobile()) focusInput();
  }

  /**
   * Form gönderildi: düğme ne beklendiğini söyler, alanlar kilitlenir (yavaş bağlantıda form takılmış görünmesin).
   * Dönen işlev formu eski hâline getirir; istek hata verirse çağrılır.
   */
  function showWaiting(form, waiting) {
    const button = form.querySelector('button[type="submit"]');
    const controls = Array.from(form.querySelectorAll('input'));
    const label = button.textContent;
    button.textContent = '';
    button.append(el('span', { class: 'sf-spinner', 'aria-hidden': 'true' }), waiting);
    button.classList.add('sf-waiting');
    form.setAttribute('aria-busy', 'true');
    controls.forEach((control) => { control.readOnly = true; });
    return () => {
      button.textContent = label;
      button.classList.remove('sf-waiting');
      form.removeAttribute('aria-busy');
      controls.forEach((control) => { control.readOnly = false; });
    };
  }

  async function savePhone(nameInput, phoneInput, error, onSaved) {
    if (state.busy) return;
    const { kind } = ui.phoneGate.dataset;
    let isSaved = false;
    const fail = (control, text) => {
      error.textContent = text;
      error.hidden = false;
      control.focus();
    };
    const name = String(nameInput.value || '').trim().replace(/\s+/g, ' ');
    if (!name) return fail(nameInput, 'Adınızı ve soyadınızı girin.');
    if (!name.includes(' ')) return fail(nameInput, 'Soyadınızı da yazın.');
    const phone = String(phoneInput.value || '').trim();
    if (!phone) return fail(phoneInput, 'Cep telefonunuzu girin.');
    if (!checkPrivacyConsent(ui.phoneGate, error)) return;
    error.hidden = true;
    const consent = ui.phoneGate.elements.namedItem('acceptsAdvertSms');
    const stopWaiting = showWaiting(ui.phoneGate, PHONE_GATES[kind].waiting);
    setBusy(true);
    try {
      const saved = await call('phone', { name, phone, acceptsAdvertSms: !!(consent && consent.checked) });
      removePhoneGate();
      lastName = name;
      setPhoneRequired(false);
      if (saved && saved.isBlocked) {
        setBlocked(true);
        appendSystem(`${BLOCKED_PLACEHOLDER}.`);
        return;
      }
      isSaved = true;
      if (kind === 'offer') appendNode(el('div', { class: 'sf-gate-done', role: 'status' }, icon('check'), 'Teşekkürler, bilgileriniz kaydedildi.'));
      // Yeni sohbette açılış mesajı şimdi gelir; geçmişi olan sohbete eklenmez.
      const isNew = !ui.thread.querySelector('.sf-msg');
      if (isNew) addWelcome();
      if (saved && saved.isRecognized) addMessage({ role: 'assistant', text: RECOGNIZED_TEXT }, true);
      // Numara sitede arka planda aranır; kayıtlıysa bilgi mesajı yoklamayla gelir (showRecognized).
      else memberWait = { token: sessionToken, until: Date.now() + MEMBER_WAIT_MS };
      if (isNew) showShortcuts(false);
    } catch (e) {
      stopWaiting();
      error.textContent = e.message;
      error.hidden = false;
    } finally {
      setBusy(false);
      scrollToBottom();
      if (!isMobile()) focusInput();
      sendQuestion();
      if (isSaved && onSaved) onSaved();
    }
  }

  /** Sohbetin sonunda duran, mesaj olmayan öğeler (telefon formu, puanlama kartı, yazıyor göstergesi); yeni mesaj bunların üstüne gelir. */
  const isTail = (node) => !!node && (node === ui.phoneGate || node === ui.rating || node === ui.typing || node === ui.operatorTyping);

  function appendNode(node) {
    ui.thread.insertBefore(node, Array.from(ui.thread.children).find((item) => item !== node && isTail(item)) || null);
  }

  /** Mesajı çizip ekler; gün değiştiyse önce gün ayırıcısı ("Bugün", "Dün", tarih). Ekrandaki mesaj tekrar eklenmez. */
  function addMessage(message, fresh) {
    if (message.id) {
      if (seenIds.has(message.id)) return null;
      seenIds.add(message.id);
    }
    if (message.createdDate && (!lastCreated || messageDate(message.createdDate) > messageDate(lastCreated))) {
      lastCreated = message.createdDate;
    }
    if (message.role !== 'visitor' && message.createdDate && (!lastAnswer || messageDate(message.createdDate) > messageDate(lastAnswer))) {
      lastAnswer = message.createdDate;
    }
    const date = messageDate(message.createdDate);
    const day = date.toDateString();
    if (day !== ui.lastDay) {
      ui.lastDay = day;
      appendNode(el('div', { class: 'sf-day' }, dayLabel(date)));
    }
    const node = renderMessage(message, fresh, date);
    appendNode(node);
    if (message.id) shown.set(message.id, { message, node });
    return node;
  }

  /**
   * Panelden silinen mesajları ekrandan kaldırır. recent: sunucuda duran son mesajlar { ids, since }; since'ten eski
   * mesajın durumu bilinmez. knownIds: istek gönderilirken ekranda olanlar (sonradan eklenen mesaj listede olmayabilir).
   */
  function removeDeleted(recent, knownIds) {
    if (!recent || !Array.isArray(recent.ids)) return;
    const alive = new Set(recent.ids);
    const gone = knownIds.filter((id) => {
      const item = shown.get(id);
      return item && !alive.has(id) && (!recent.since || messageDate(item.message.createdDate) >= messageDate(recent.since));
    });
    if (!gone.length) return;

    const removed = gone.map((id) => {
      const { message, node } = shown.get(id);
      const before = node.previousElementSibling;
      node.remove();
      shown.delete(id);
      // Mesajı kalmayan günün ayırıcısı da kalkar.
      if (before && before.classList.contains('sf-day')) {
        const next = before.nextElementSibling;
        if (!next || next.classList.contains('sf-day') || isTail(next)) {
          before.remove();
          if (!next || isTail(next)) ui.lastDay = null;
        }
      }
      return message;
    });
    syncPreview(removed);
    if (state.open && state.view === 'list') renderChats();
  }

  /** Temsilcinin düzenlediği metni ve bıraktığı tepkiyi ekrandaki mesaja işler; listede olmayan mesajın tepkisi yoktur. */
  function applyChanges(recent) {
    if (!recent || !Array.isArray(recent.ids)) return;
    const changes = new Map(list(recent.changes).map((change) => [change.id, change]));
    let isEdited = false;
    recent.ids.forEach((id) => {
      const item = shown.get(id);
      if (!item) return;
      const { message } = item;
      const change = changes.get(id) || {};
      const reaction = change.operatorReaction || null;
      const hasNewText = !!change.editedDate && typeof change.text === 'string' && change.text !== message.text;
      if (!hasNewText && reaction === (message.operatorReaction || null)) return;
      message.operatorReaction = reaction;
      if (hasNewText) {
        message.text = change.text;
        message.editedDate = change.editedDate;
        isEdited = true;
      }
      const node = renderMessage(message, false, messageDate(message.createdDate));
      item.node.replaceWith(node);
      item.node = node;
    });
    if (!isEdited) return;
    syncPreview();
    if (state.open && state.view === 'list') renderChats();
  }

  /** "Mesajlar" listesindeki satır silinen mesajın metnini göstermesin: önizleme ekranda duran son mesajdan yazılır. */
  function syncPreview(removed) {
    const chats = readChats();
    const chat = chats.find((item) => item.token === sessionToken);
    if (!chat) return;
    const messages = Array.from(shown.values(), (item) => item.message);
    const last = messages[messages.length - 1];
    chat.preview = last ? messageLabel(last, 'Ürün önerisi') : '';
    if (list(removed).some((message) => message.role === 'visitor' && chat.title === messageLabel(message, 'Sohbet'))) {
      const first = messages.find((message) => message.role === 'visitor');
      chat.title = first ? messageLabel(first, 'Sohbet') : 'Sohbet';
    }
    writeChats(chats);
  }

  function appendMessages(messages) {
    let firstAnswer = null;
    list(messages).forEach((message) => {
      const node = addMessage(message, true);
      if (node && !firstAnswer && message.role !== 'visitor') firstAnswer = node;
    });
    trackChat(sessionToken, messages, isChatVisible());
    if (state.open && state.view === 'list') renderChats();
    renderBadge();
    markStale();
    activeAt = Date.now();
    updateRate();
    // Siparişi alınan ziyaretçinin işi bitmiştir; beklemeden puan istenir.
    const results = list(messages).flatMap((message) => list(message.cards)).filter((card) => card.type === 'order_result');
    if (results.some((card) => card.status === 'sent')) askRating();
    // Uzun kartlarda cevabın başı görünsün.
    if (firstAnswer) ui.messages.scrollTop = Math.max(0, firstAnswer.offsetTop - 12);
    else scrollToBottom();
  }

  function appendSystem(message, retry) {
    const node = el('div', { class: 'sf-system', role: 'alert' }, el('span', null, message || GENERIC_ERROR));
    if (retry) {
      node.append(el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: () => { node.remove(); retry(); } }, 'Tekrar dene'));
    }
    appendNode(node);
    scrollToBottom();
  }

  function scrollToBottom() {
    ui.messages.scrollTop = ui.messages.scrollHeight;
  }

  /** Son asistan mesajından önceki sepet / sipariş kartlarını salt okunur yapar (eski adım tekrar gönderilmesin). */
  function markStale() {
    const answers = ui.messages.querySelectorAll('.sf-msg-assistant');
    const last = answers[answers.length - 1];
    ui.messages.querySelectorAll('[data-stateful]').forEach((card) => {
      if (card.closest('.sf-msg') === last || card.classList.contains('sf-stale')) return;
      card.classList.add('sf-stale');
      card.querySelectorAll('button, input, select, textarea').forEach((control) => { control.disabled = true; });
    });
  }

  /** Gönderilemeyen mesaj { text, product }: aynı metin yeniden gönderilirse ürünü de gider (detay kapanmış olur). */
  let unsent = null;

  async function sendMessage() {
    const text = ui.textarea.value.trim();
    const photo = ui.photo;
    const doc = ui.document;
    if ((!text && !hasDraft()) || state.busy || !state.loaded || state.phoneRequired || state.blocked) return;

    const product = ui.sheet ? ui.sheet.product : unsent && unsent.text === text ? unsent.product : null;
    unsent = null;
    closeDetails();
    closeRating();
    removePhoneGate('action');
    ui.textarea.value = '';
    autosize(ui.textarea);
    setDraft(null, null);
    // Sunucunun kaydettiği mesaj gelince yerine konur (o artık canlandırılmaz).
    const cards = [];
    if (product) cards.push({ type: 'viewed_product', name: product.name, imageUrl: product.imageUrl });
    if (photo) cards.push({ type: 'photo', imageUrl: photo });
    if (doc) cards.push({ type: 'attachment', kind: 'document', fileName: doc.name, size: doc.size });
    const pending = addMessage({ role: 'visitor', text, cards }, true);
    pending.classList.add('sf-pending', 'sf-msg-new');
    setBusy(true, photo ? PHOTO_BUSY_LABEL : doc ? DOCUMENT_BUSY_LABEL : null);
    try {
      const data = await call('message', { text, productId: product ? product.productId : null, pagePath: window.location.pathname, pageTitle: document.title, pageTeaser: prompt ? prompt.page : null, photo: photo ? photo.slice(PHOTO_PREFIX.length) : null, document: doc ? doc.data : null, documentName: doc ? doc.name : null });
      rememberChatTouch();
      pending.remove();
      clearPrompt();
      // Fotoğraf sunucuda saklanamadıysa bu ekranda yine görünsün.
      if (photo) {
        list(data && data.messages).forEach((message) => list(message.cards).forEach((card) => {
          if (card.type === 'photo' && !card.imageUrl) card.imageUrl = photo;
        }));
      }
      appendMessages(data && data.messages);
      offerPhone(!!(data && data.isPhoneAsked), data && data.messages);
    } catch (e) {
      pending.remove();
      unsent = { text, product };
      if (!ui.textarea.value) {
        ui.textarea.value = text;
        autosize(ui.textarea);
      }
      // Kabul edilmeyen fotoğraf ya da PDF yeniden gönderilmez; başka hatada (bağlantı vb.) yazıyla birlikte geri konur.
      if (e.code === PHOTO_UNAVAILABLE) disablePhoto();
      else if ((photo || doc) && !hasDraft() && PHOTO_REJECTED.concat(DOCUMENT_REJECTED, VISITOR_BLOCKED).indexOf(e.code) < 0) setDraft(photo, doc);
      // Ayar sohbet açıkken açıldıysa: mesaj kaybolmaz, telefon girilince tekrar gönderilir.
      if (e.code === PHONE_REQUIRED) showPhoneGate('start');
      else appendSystem(e.message);
      if (e.code === VISITOR_BLOCKED) setBlocked(true);
    } finally {
      setBusy(false);
      schedulePoll();
      // Cevap beklenirken "Bedenimi Bul"a ya da hazır soruya basıldıysa sırası şimdi gelir.
      sendQuestion();
    }
  }

  let typingReportedAt = 0;

  /** Ziyaretçinin yazdığını panele bildirir (metin gitmez); sonucu önemli değildir, oturumu yenilemez. */
  function reportTyping() {
    if (!ui.textarea.value.trim() || !state.loaded || state.busy || !sessionToken) return;
    if (Date.now() - typingReportedAt < TYPING_REPORT_MS) return;
    typingReportedAt = Date.now();
    post('typing', { publicKey, sessionToken }).catch(() => {});
  }

  /** Temsilci yazarken sohbetin sonunda gösterge çıkar; mesajı gelince ya da yazmayı bırakınca kalkar. */
  function showOperatorTyping(isTyping) {
    if (!isTyping) {
      if (ui.operatorTyping) ui.operatorTyping.remove();
      ui.operatorTyping = null;
      return;
    }
    if (ui.operatorTyping) return;
    const atBottom = ui.messages.scrollHeight - ui.messages.scrollTop - ui.messages.clientHeight < 80;
    const row = el('div', { class: 'sf-typing-row sf-msg-operator', role: 'status', 'aria-label': 'Müşteri temsilcisi yazıyor' },
      el('div', { class: 'sf-avatar', 'aria-hidden': 'true' }, icon('user')),
      el('div', { class: 'sf-typing' }, el('span'), el('span'), el('span'), el('div', { class: 'sf-typing-label' }, 'Temsilci yazıyor')));
    appendNode(row);
    ui.operatorTyping = row;
    if (atBottom) scrollToBottom();
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Temsilci mesajları (yoklama)
  // ---------------------------------------------------------------------------------------------------------------

  /** Ziyaretçinin şu an ekranında gördüğü, henüz bildirilmemiş son cevabın tarihi; yoksa null. */
  function unreportedAnswer() {
    const isSeen = isChatVisible() && !ui.sheet && !ui.page && document.visibilityState === 'visible';
    return isSeen && lastAnswer !== reportedAnswer ? lastAnswer : null;
  }

  /**
   * Sonraki yoklamayı kurar: oturum açıldıysa, sohbet açıkken sık, kapalıyken seyrek; bildirilecek "görüldü" varsa hemen.
   * failed: son istek başarısız oldu; art arda istek gitmesin diye öne alınmaz.
   */
  function schedulePoll(failed) {
    clearTimeout(pollTimer);
    if (destroyed || !state.loaded) return;
    pollTimer = setTimeout(poll, !failed && unreportedAnswer() ? POLL_SEEN_MS : state.open ? POLL_OPEN_MS : POLL_CLOSED_MS);
  }

  /**
   * Son mesajdan sonra yazılanları getirir (temsilci mesajı), panelden silinen mesajı ekrandan kaldırır. Gönderim sürerken sonuç atılır: o mesajlar gönderimin
   * cevabıyla zaten gelir. Oturum düşerse burada yeni oturum açılmaz, yoklama durur; ziyaretçi yazınca oturum yenilenir
   * ve yoklama yeniden başlar.
   */
  async function poll() {
    if (destroyed) return;
    if (state.busy || polling || !sessionToken || document.visibilityState === 'hidden') {
      schedulePoll();
      return;
    }
    polling = true;
    const token = sessionToken;
    const knownIds = Array.from(shown.keys());
    const readUntil = unreportedAnswer();
    let stopped = false;
    let failed = false;
    try {
      const data = await post('history', { publicKey, sessionToken: token, after: lastCreated, readUntil });
      if (readUntil && token === sessionToken) reportedAnswer = readUntil;
      const incoming = list(data && data.messages).filter((m) => !m.id || !seenIds.has(m.id));
      // Bu sırada başka sohbete geçildiyse sonuç atılır.
      if (!state.busy && token === sessionToken) {
        removeDeleted(data && data.recent, knownIds);
        applyChanges(data && data.recent);
        setBlocked(data && data.isBlocked);
        showOperatorTyping(!!(data && data.isOperatorTyping));
        showRecognized(!!(data && data.isRecognized));
        if (incoming.length) appendMessages(incoming);
        else if (isIdle()) askRating();
      }
    } catch (e) {
      failed = true;
      stopped = token === sessionToken && (e.code === SESSION_EXPIRED || e.code === WIDGET_UNAVAILABLE);
    } finally {
      polling = false;
      if (!stopped) schedulePoll(failed);
    }
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Sohbeti puanlama
  // ---------------------------------------------------------------------------------------------------------------

  /** Ayarı taşımayan eski yanıtta puanlama ve değerlendirme açıktır. */
  const isRatingOn = () => ui.config.isRatingEnabled !== false;
  const hasVisitorMessage = () => Array.from(shown.values()).some((item) => item.message.role === 'visitor');

  function setRating(rating) {
    state.rating = rating && rating.score ? rating : null;
    updateRate();
  }

  /** Başlıktaki yıldız: ziyaretçi bir şey yazdıysa görünür, puan verildiyse doludur. */
  function updateRate() {
    const label = state.rating ? `Puanınız: ${state.rating.score} / 5 (değiştirmek için tıklayın)` : 'Sohbeti puanla';
    ui.rate.hidden = !isRatingOn() || !state.loaded || !hasVisitorMessage();
    ui.rate.classList.toggle('sf-rated', !!state.rating);
    ui.rate.setAttribute('aria-label', label);
    ui.rate.setAttribute('title', label);
  }

  /**
   * Sohbet bitmiş görünüyor: ziyaretçi sohbete bakıyor, son cevabı almış ve bir süredir yazmıyor. Cevap bekleyen, yazısı
   * yarım kalan ya da sipariş formunu dolduran ziyaretçiye puan sorulmaz.
   */
  function isIdle() {
    if (!isChatVisible() || ui.sheet || ui.page || Date.now() - activeAt < RATING_IDLE_MS) return false;
    if (ui.textarea.value.trim() || hasDraft()) return false;
    const messages = Array.from(shown.values(), (item) => item.message);
    const last = messages[messages.length - 1];
    if (!last || last.role === 'visitor') return false;
    const answer = messages.filter((message) => message.role === 'assistant').pop();
    return !list(answer && answer.cards).some((card) => STATEFUL_CARDS.indexOf(card.type) >= 0 && card.type !== 'order_result');
  }

  /** Puanı kendiliğinden ister: mağaza kapattıysa, puan verilmiş, bu sohbette kart kapatılmış ya da telefon formu açıksa istemez. */
  function askRating() {
    if (!isRatingOn()) return;
    const chat = readChats().find((item) => item.token === sessionToken);
    if (state.rating || state.phoneRequired || ui.phoneGate || ui.rating || !hasVisitorMessage() || (chat && chat.ratingOff)) return;
    showRating(false);
  }

  function closeRating() {
    if (!ui.rating) return;
    ui.rating.remove();
    ui.rating = null;
  }

  /** Ziyaretçi kartı kapattı: bu sohbette kendiliğinden bir daha çıkmaz, başlıktaki yıldızdan açılabilir. */
  function dismissRating() {
    closeRating();
    flagChat('ratingOff');
    if (!isMobile()) focusInput();
  }

  /** Puanlama kartını sohbetin altına koyar. requested: ziyaretçi yıldıza bastı; kart görünür yapılır ve odaklanır. */
  function showRating(requested) {
    const atBottom = ui.messages.scrollHeight - ui.messages.scrollTop - ui.messages.clientHeight < 40;
    if (requested) closeDetails(true);
    closeRating();
    const card = ratingCard();
    appendNode(card);
    ui.rating = card;
    if (requested || atBottom) scrollToBottom();
    if (requested) (card.querySelector('input:checked') || card.querySelector('input')).focus({ preventScroll: true });
  }

  function ratingCard() {
    const previous = state.rating;
    const error = errorBox();
    const label = el('div', { class: 'sf-rating-label', 'aria-live': 'polite' });
    const comment = el('textarea', { class: 'sf-input', name: 'comment', rows: 2, maxlength: MAX_RATING_COMMENT_LENGTH, 'aria-label': 'Yorumunuz' }, (previous && previous.comment) || '');
    const submit = el('button', { type: 'submit', class: 'sf-btn sf-btn-primary' }, 'Gönder');
    const details = el('div', { class: 'sf-rating-details' }, comment, error, el('div', { class: 'sf-actions' }, submit));
    let score = 0;

    const stars = RATING_LABELS.map((name, index) => {
      const radio = el('input', { type: 'radio', name: 'score', value: index + 1, 'aria-label': `${index + 1} yıldız, ${name}` });
      radio.addEventListener('change', () => select(index + 1));
      return el('label', { class: 'sf-star', title: name }, radio, icon('star'));
    });

    function select(value) {
      const first = !score;
      score = value;
      stars.forEach((star, index) => star.classList.toggle('sf-star-on', index < value));
      label.textContent = RATING_LABELS[value - 1];
      comment.placeholder = value <= 3 ? 'Neyi daha iyi yapabilirdik? (isteğe bağlı)' : 'Eklemek istediğiniz bir şey var mı? (isteğe bağlı)';
      details.hidden = false;
      if (first && form.isConnected) scrollToBottom();
    }

    const form = el('form', { class: 'sf-card sf-form sf-rating', novalidate: true },
      el('div', { class: 'sf-rating-head' },
        el('div', { class: 'sf-card-title' }, icon('star'), 'Sohbeti değerlendirin'),
        el('button', { type: 'button', class: 'sf-icon-btn sf-rating-close', 'aria-label': 'Şimdi değil', title: 'Şimdi değil', onclick: () => dismissRating() }, icon('close'))),
      el('div', { class: 'sf-muted' }, 'Aldığınız yardımdan ne kadar memnun kaldınız?'),
      el('div', { class: 'sf-stars', role: 'radiogroup', 'aria-label': 'Puanınız' }, stars),
      label, details);
    details.hidden = true;
    if (previous) {
      stars[previous.score - 1].querySelector('input').checked = true;
      select(previous.score);
    }

    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      if (!score || submit.disabled) return;
      // Bu arada başka sohbete geçilirse puan yine gönderildiği sohbete yazılır, ekran değişmez.
      const token = sessionToken;
      submit.disabled = true;
      error.hidden = true;
      try {
        const saved = await post('rate', { publicKey, sessionToken: token, score, comment: comment.value.trim() || null });
        if (token !== sessionToken) return;
        setRating(saved);
        if (ui.rating !== form) return;
        const thanks = ratingThanks(saved.score);
        form.replaceWith(thanks);
        ui.rating = thanks;
        scrollToBottom();
      } catch (err) {
        error.textContent = err.message;
        error.hidden = false;
      } finally {
        submit.disabled = false;
      }
    });
    return form;
  }

  function ratingThanks(score) {
    return el('div', { class: 'sf-card sf-rating sf-rating-done', role: 'status' },
      el('div', { class: 'sf-stars', role: 'img', 'aria-label': `${score} / 5` },
        RATING_LABELS.map((name, index) => el('span', { class: `sf-star${index < score ? ' sf-star-on' : ''}` }, icon('star')))),
      el('strong', null, 'Değerlendirmeniz için teşekkürler!'),
      el('div', { class: 'sf-muted' }, 'Başka bir sorunuz olursa yazmaya devam edebilirsiniz.'));
  }

  /** Pencere kapalıyken okunmamış mesaj sayısı (bütün sohbetler), açma düğmesinin köşesinde. */
  function renderBadge() {
    const old = ui.launcher.querySelector('.sf-badge');
    if (old) old.remove();
    const unread = readChats().reduce((sum, chat) => sum + (Number(chat.unread) || 0), 0);
    if (state.open || unread < 1) return;
    ui.launcher.append(el('span', { class: 'sf-badge', 'aria-hidden': 'true' }, unread > 9 ? '9+' : String(unread)));
    ui.launcher.setAttribute('aria-label', `Sohbeti aç (${unread} yeni mesaj)`);
  }

  // Sekmeye dönülünce beklemeden yoklanır.
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible' && ui && state.loaded && !destroyed) {
      clearTimeout(pollTimer);
      poll();
    }
  });

  /**
   * Kart düğmesinin işlemi. Hata, verilirse kartın içindeki kutuda, yoksa sohbette gösterilir. Sonuç sohbete yazılır;
   * işlem ürün detayından yapıldıysa sonuç görünsün diye detay kapanır.
   */
  async function runAction(action, extra, errorBox) {
    if (state.busy || !state.loaded) return;
    const pageTool = extra && extra.isProductPage ? Object.values(PAGE_TOOLS).find((tool) => tool.action === action) : null;
    if (errorBox) errorBox.hidden = true;
    closeRating();
    removePhoneGate('action');
    setBusy(true, pageTool ? PAGE_TOOL_BUSY_LABEL : BUSY_LABELS[action]);
    let siteCheckout = null;
    try {
      const data = await call('action', Object.assign({ action }, extra));
      // Sohbetten sepete ekleyip yazmadan ödemeye geçen ziyaretçinin siparişi de sohbete sayılır.
      rememberChatTouch();
      closeDetails();
      appendMessages(data && data.messages);
      offerPhone(!!(data && data.isPhoneAsked), data && data.messages);
      syncSiteCart(data && data.siteCart);
      siteCheckout = list(data && data.messages).flatMap((message) => list(message.cards)).find((card) => card.type === 'site_checkout');
    } catch (e) {
      if (e.code === PHONE_REQUIRED) {
        // Telefon girilince basılan düğmenin işlemi kendiliğinden yinelenir.
        showPhoneGate('action', () => runAction(action, extra, errorBox), pageTool);
      } else if (errorBox && errorBox.isConnected) {
        errorBox.textContent = e.message;
        errorBox.hidden = false;
      } else {
        appendSystem(e.message);
      }
    } finally {
      setBusy(false);
      schedulePoll();
    }
    // Stok kontrolünde sepet değiştiyse ziyaretçi önce değişikliği görür, düğmeye kendisi basar.
    if (siteCheckout && !(siteCheckout.changes && siteCheckout.changes.length)) startSiteCheckout(siteCheckout, null);
    else sendQuestion();
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Sitenin kendi sepeti ve ödeme sayfası
  // ---------------------------------------------------------------------------------------------------------------

  const SITE_CART_ERROR = 'Ürünler sitedeki sepetinize eklenemedi. Tekrar deneyin ya da başka bir ödeme yöntemi seçin.';
  /** Sayfa bu süre içinde değişmezse (ya da ziyaretçi geri dönerse) sohbet yeniden kullanılabilir olur. */
  const SITE_CHECKOUT_RELEASE_MS = 5000;

  /**
   * Sitelerin sepeti. isSite: sayfa bu platformda mı. add: satırları ziyaretçinin sitedeki sepetine ekler; site kabul etmezse nedeniyle
   * hata fırlatır. checkoutUrl: sitenin ödeme sayfası. Yeni platform buraya eklenir, sunucuda SupportsSiteCheckout açılır.
   * quantities: sitedeki sepette varyant başına adet (Map). remove: varyanttan verilen adet kadar düşer. refresh: sitenin sepet simgesi ve
   * açık sepet sayfası yeni hâliyle çizilir.
   */
  const SITE_CARTS = [
    // Ticimax: sitenin kendi sayfalarının da kullandığı adresler.
    {
      // Ödeme sayfası ayrı bir uygulamadır, ticimaxApi orada yoktur; site orada sepetin çereziyle tanınır.
      isSite: () => !!window.ticimaxApi || /(?:^|;\s*)Ticimax_Cart_SessionID=/.test(document.cookie),
      add: async (lines) => {
        // Sepette zaten duran ürün yeniden eklenmez, yalnız eksik adet tamamlanır: düğmeye iki kez basınca sepet büyümez.
        const current = await siteRequest(`/api/cart/GetMemberCart?c=${Date.now()}&ProductType=0`);
        const products = list(current.cart && current.cart.products);
        const missing = lines
          .map((line) => ({
            name: line.variantLabel ? `${line.productName} (${line.variantLabel})` : line.productName,
            UrunId: Number(line.variantId),
            Adet: line.quantity - products
              .filter((product) => String(product.variantId) === String(line.variantId))
              .reduce((sum, product) => sum + Number(product.piece || 0), 0),
          }))
          .filter((line) => line.Adet > 0);
        if (!missing.length) return;

        // Site, birden çok ürünlü isteği stok yüzünden reddederse ziyaretçinin sepetindeki ürünleri de siler; tek ürünlü
        // istekte silmez. Bu yüzden sepette ürün varsa tek tek eklenir. Yarıda kalırsa düğme eksik kalanları tamamlar.
        const batches = products.length ? missing.map((line) => [line]) : [missing];
        try {
          for (const batch of batches) {
            const result = await siteRequest('/api/cart/AddToCartProducts', {
              CartProducts: batch.map((line) => ({ UrunId: line.UrunId, Adet: line.Adet })),
              IsIntegral: false,
            });
            if (result.isError) {
              const reason = result.errorMessage || SITE_CART_ERROR;
              throw new ChatError(batch.length === 1 && batch[0].name ? `${batch[0].name}: ${reason}` : reason, 0, null);
            }
          }
        } finally {
          // Site sepeti tarayıcıda saklar; kopya silinmezse ödeme sayfası eski sepeti gösterebilir.
          if (window.cart && typeof window.cart.clearCache === 'function') window.cart.clearCache();
        }
      },
      checkoutUrl: () => (window.siteSettings && window.siteSettings.aktifSepetUrl) || '/checkout',
      quantities: async () => {
        const quantities = new Map();
        (await ticimaxCartProducts()).forEach((product) => {
          const id = String(product.variantId);
          quantities.set(id, (quantities.get(id) || 0) + Number(product.piece || 0));
        });
        return quantities;
      },
      remove: async (variantId, quantity) => {
        let left = quantity;
        for (const product of (await ticimaxCartProducts()).filter((item) => String(item.variantId) === variantId)) {
          if (left <= 0) return;
          const piece = Number(product.piece || 0);
          // Sitenin sepetinde adet azaltma ve ürünü çıkarma ayrı adreslerdir; azaltmada kalan adet gönderilir.
          const result = piece > left
            ? await siteRequest('/api/cart/UpdatePiece', { variantId: product.variantId, basketProductId: product.basketProductId, type: 'remove', piece: piece - left })
            : await siteRequest('/api/cart/RemoveProduct', {
              VariantId: product.variantId, BasketProductId: product.basketProductId, CampaignId: product.campaningId || 0, Quantity: piece,
              VirtualProduct: !!product.virtualProduct, VirtualProduct2: !!product.virtualProduct2,
            });
          if (result.isError) throw new ChatError(result.errorMessage || SITE_CART_ERROR, 0, null);
          left -= piece;
        }
      },
      refresh: () => {
        const { cart } = window;
        if (cart && typeof cart.clearCache === 'function') cart.clearCache();
        if (cart && cart.get && typeof cart.get.execute === 'function') cart.get.execute();
        // Ödeme sayfası sepeti yalnız açılırken okur. Yenilenince sohbet açık kalır; yazılmakta olan mesaj varsa yenilenmez.
        const isCartPage = window.location.pathname.replace(/\/+$/, '').toLowerCase() === '/checkout';
        if (!cart && isCartPage && !state.busy && !ui.textarea.value.trim()) window.location.reload();
      },
    },
    // Shopify: temaların da kullandığı sepet adresleri (Ajax API). Mağaza başka dilde açıksa adresler dilin köküyle başlar.
    {
      isSite: () => !!(window.Shopify && window.Shopify.shop),
      add: async (lines) => {
        // Sepette zaten duran ürün yeniden eklenmez, yalnız eksik adet tamamlanır: düğmeye iki kez basınca sepet büyümez.
        const quantities = await shopifyQuantities();
        const missing = lines
          .map((line) => ({
            name: line.variantLabel ? `${line.productName} (${line.variantLabel})` : line.productName,
            id: Number(line.variantId),
            quantity: line.quantity - (quantities.get(String(line.variantId)) || 0),
          }))
          .filter((line) => line.quantity > 0);
        // Tek tek eklenir: site kabul etmezse hangi ürünün eklenemediği yazılır, eklenenler sepette kalır.
        for (const line of missing) {
          try {
            await shopifyRequest('cart/add.js', { items: [{ id: line.id, quantity: line.quantity }] });
          } catch (e) {
            throw new ChatError(line.name ? `${line.name}: ${e.message}` : e.message, 0, null);
          }
        }
      },
      checkoutUrl: () => `${shopifyRoot()}checkout`,
      quantities: () => shopifyQuantities(),
      remove: async (variantId, quantity) => {
        let left = quantity;
        // Aynı varyant sepette birden çok satırda durabilir (farklı özellikle eklenmiş); satır anahtarıyla değiştirilir.
        for (const item of (await shopifyCart()).filter((line) => String(line.id) === variantId)) {
          if (left <= 0) return;
          const piece = Number(item.quantity || 0);
          await shopifyRequest('cart/change.js', { id: item.key, quantity: Math.max(0, piece - left) });
          left -= piece;
        }
      },
      // Temaların sepet simgesini yenilemenin ortak bir yolu yok; açık sepet sayfası yenilenir. Yazılmakta olan mesaj varsa yenilenmez.
      refresh: () => {
        if (isCartPage() && !state.busy && !ui.textarea.value.trim()) window.location.reload();
      },
    },
  ];

  /** Ziyaretçinin Ticimax sitesindeki sepetinde duran ürünler. */
  async function ticimaxCartProducts() {
    const data = await siteRequest(`/api/cart/GetMemberCart?c=${Date.now()}&ProductType=0`);
    return list(data.cart && data.cart.products);
  }

  /** Shopify adreslerinin kökü: mağaza başka dilde açıksa dilin kökü ("/en/"). */
  function shopifyRoot() {
    const root = window.Shopify && window.Shopify.routes && window.Shopify.routes.root;
    return typeof root === 'string' && root.startsWith('/') ? root.replace(/\/?$/, '/') : '/';
  }

  /** Shopify'ın sepet adresine istek (body verilirse POST). Site kabul etmezse nedeni (description) ile hata fırlatır. */
  async function shopifyRequest(path, body) {
    let response;
    try {
      response = await fetch(shopifyRoot() + path, body
        ? { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json' }, body: JSON.stringify(body), credentials: 'same-origin' }
        : { headers: { Accept: 'application/json' }, credentials: 'same-origin' });
    } catch (e) {
      throw new ChatError(SITE_CART_ERROR, 0, null);
    }
    const data = await response.json().catch(() => null);
    if (!response.ok) {
      const reason = data && typeof data.description === 'string' && data.description.trim();
      throw new ChatError(reason || SITE_CART_ERROR, 0, null);
    }
    return data || {};
  }

  /** Ziyaretçinin Shopify sepetindeki satırlar (id: varyant, key: satır anahtarı). */
  async function shopifyCart() {
    return list((await shopifyRequest(`cart.js?c=${Date.now()}`)).items);
  }

  /** Shopify sepetinde varyant başına adet. */
  async function shopifyQuantities() {
    const quantities = new Map();
    (await shopifyCart()).forEach((item) => {
      const id = String(item.id);
      quantities.set(id, (quantities.get(id) || 0) + Number(item.quantity || 0));
    });
    return quantities;
  }

  /** Site kısa sürede çok sepet isteğini reddeder; yapılamayan değişiklik bu süre sonra bir kez daha denenir. */
  const SITE_CART_RETRY_MS = 15000;

  /** Süren sepet eşitlemesi: işlemler sırayla yapılır, ödeme sayfası açılmadan önce bitmesi beklenir. */
  let siteCartSync = Promise.resolve();
  /** Sohbetteki sepetin sunucudan gelen son hâli { token, lines }. */
  let lastCart = null;

  /** Sohbetteki sepetin son hâlini sitenin sepetine uygular; sohbeti bekletmez. lines: sunucunun gönderdiği satırlar, yoksa sepet değişmemiştir. */
  function syncSiteCart(lines) {
    const site = !isPreview && Array.isArray(lines) ? SITE_CARTS.find((item) => item.isSite()) : null;
    if (!site) return;
    const cart = { token: sessionToken, lines };
    lastCart = cart;
    const isLatest = () => !destroyed && (lastCart === cart || lastCart.token !== cart.token);
    // Adet düğmesine art arda basılınca ara adetler siteye gönderilmez. Site kabul etmezse sohbetteki sepet yine geçerlidir;
    // kartla ödemede eksik kalan ürün yeniden eklenir.
    const run = () => {
      const result = siteCartSync.then(() => (isLatest() ? matchSiteCart(site, cart) : true)).catch(() => false);
      siteCartSync = result;
      return result;
    };
    run().then((isDone) => { if (!isDone) setTimeout(run, SITE_CART_RETRY_MS); });
  }

  /**
   * Sohbetin kaydında varyant başına iki adet tutulur (siteCart): wanted, sohbetteki sepette en son istenen; added, sitenin sepetine
   * sohbetin eklediği. Yalnız wanted'daki değişiklik uygulanır ve en çok added kadarı geri alınır: müşterinin sitede kendi eklediği
   * ürün silinmez, sitede kendi çıkardığı ürün geri konmaz. Site bir değişikliği kabul etmediyse false.
   */
  async function matchSiteCart(site, { token, lines }) {
    const chat = readChats().find((item) => item.token === token);
    const known = Object.assign({}, chat && chat.siteCart);
    const current = new Map(lines.map((line) => [String(line.variantId), line]));
    const changed = Array.from(new Set(Array.from(current.keys()).concat(Object.keys(known))))
      .filter((id) => (current.has(id) ? current.get(id).quantity : 0) !== (known[id] ? known[id].wanted : 0));
    if (!changed.length) return true;

    const quantities = await site.quantities();
    let isUpdated = false;
    let isDone = true;
    for (const id of changed) {
      const line = current.get(id);
      const wanted = line ? line.quantity : 0;
      const last = known[id] || { wanted: 0, added: 0 };
      const present = quantities.get(id) || 0;
      const missing = Math.min(wanted - last.wanted, wanted - present);
      const extra = Math.min(last.wanted - wanted, last.added, present);
      try {
        if (missing > 0) await site.add([{ variantId: id, productName: line.productName, quantity: present + missing }]);
        else if (extra > 0) await site.remove(id, extra);
        isUpdated = isUpdated || missing > 0 || extra > 0;
        if (wanted) known[id] = { wanted, added: Math.max(0, last.added + Math.max(missing, 0) - Math.max(extra, 0)) };
        else delete known[id];
      } catch (e) {
        // Kaydı değişmediği için bu ürün yeniden denenir; diğerleri eklenmeye devam eder.
        isDone = false;
      }
    }

    const chats = readChats();
    const saved = chats.find((item) => item.token === token);
    if (saved) {
      saved.siteCart = known;
      writeChats(chats);
    }
    if (isUpdated) site.refresh();
    return isDone;
  }

  /** Sitenin kendi adresine istek (ziyaretçinin sitedeki oturumuyla); body verilirse POST. */
  async function siteRequest(path, body) {
    try {
      const response = await fetch(path, body
        ? { method: 'POST', headers: { 'Content-Type': 'application/json; charset=utf-8' }, body: JSON.stringify(body), credentials: 'same-origin' }
        : { credentials: 'same-origin' });
      if (!response.ok) throw new Error(String(response.status));
      return (await response.json()) || {};
    } catch (e) {
      throw new ChatError(SITE_CART_ERROR, 0, null);
    }
  }

  /** Ürünleri sitenin sepetine ekler ve sitenin ödeme sayfasını açar. Hata, verilirse kartın kutusunda, yoksa sohbette gösterilir. */
  async function startSiteCheckout(card, errorBox) {
    if (state.busy) return;
    if (errorBox) errorBox.hidden = true;
    setBusy(true, 'Ürünleriniz sitedeki sepetinize ekleniyor…');
    try {
      if (isPreview) throw new ChatError('Bu bir önizleme: sitenizde bu adımda ürünler müşterinin sitedeki sepetine eklenir ve sitenizin ödeme sayfası açılır.', 0, null);
      const site = SITE_CARTS.find((item) => item.isSite());
      if (!site) throw new ChatError(SITE_CART_ERROR, 0, null);
      await siteCartSync;
      await site.add(list(card.lines));
      // Ödeme sayfasının üstünü sohbet kapatmasın.
      tab.set('open', '0');
      window.location.assign(site.checkoutUrl());
      setTimeout(() => setBusy(false), SITE_CHECKOUT_RELEASE_MS);
    } catch (e) {
      setBusy(false);
      const message = e instanceof ChatError ? e.message : SITE_CART_ERROR;
      if (errorBox && errorBox.isConnected) {
        errorBox.textContent = message;
        errorBox.hidden = false;
      } else {
        appendSystem(message);
      }
    }
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Mesaj ve kartlar
  // ---------------------------------------------------------------------------------------------------------------

  function renderMessage(message, fresh, date) {
    const visitor = message.role === 'visitor';
    // Temsilci mesajı asistan mesajı sayılmaz: son asistan kartı (sepet, sipariş adımı) kullanılabilir kalır.
    const operator = message.role === 'operator';
    const body = el('div', { class: 'sf-msg-body' });
    if (operator) body.append(el('div', { class: 'sf-sender' }, 'Müşteri Temsilcisi'));
    const cards = list(message.cards);
    if (message.replyTo) body.append(quote(message.replyTo));
    // Fotoğraf, dosya ve ses yazının üstünde durur.
    cards.forEach((card) => {
      const renderer = MEDIA_RENDERERS[card.type];
      if (renderer) body.append(renderer(card));
    });
    // Sesli mesajın metni yazıya dökülmüş hâlidir; asistan ve temsilci okur, sohbette yalnız ses durur.
    if (message.text && !hasVoice(message)) body.append(el('div', { class: 'sf-bubble' }, formatText(message.text, !visitor && !operator)));

    const products = cards.filter((card) => card.type === 'product');
    if (products.length) body.append(el('div', { class: 'sf-carousel' }, products.map(productCard)));

    cards.forEach((card) => {
      const renderer = CARD_RENDERERS[card.type];
      if (!renderer) return;
      const view = renderer(card, fresh);
      if (!view) return;
      if (STATEFUL_CARDS.indexOf(card.type) >= 0) view.setAttribute('data-stateful', '');
      body.append(view);
    });
    if (operator && message.id && message.text && !hasVoice(message) && /https?:\/\//i.test(message.text)) body.append(linkPreview(message));
    if (visitor && message.operatorReaction) {
      body.append(el('div', { class: 'sf-reacted', title: 'Müşteri temsilcisinin tepkisi', role: 'img', 'aria-label': `Müşteri temsilcisinin tepkisi: ${message.operatorReaction}` }, message.operatorReaction));
    }
    const meta = el('div', { class: 'sf-meta' }, timeLabel(date || new Date()), message.editedDate ? ' · düzenlendi' : null);
    if (operator && message.id) body.append(reactionBar(message, meta));
    else body.append(canRate(message) ? el('div', { class: 'sf-meta-row' }, meta, feedbackButtons(message)) : meta);

    const role = visitor ? 'sf-msg-visitor' : operator ? 'sf-msg-operator' : 'sf-msg-assistant';
    return el('div', { class: `sf-msg ${role}${fresh && !visitor ? ' sf-msg-new' : ''}` },
      visitor ? null : operator ? el('div', { class: 'sf-avatar', 'aria-hidden': 'true' }, icon('user')) : avatar(false),
      body);
  }

  /** Temsilcinin alıntıladığı mesaj; ekrandaysa dokununca ona kaydırılır. Silinen mesajın yalnız yeri gösterilir. */
  function quote(replyTo) {
    const name = replyTo.role === 'visitor' ? 'Siz' : replyTo.role === 'operator' ? 'Müşteri Temsilcisi' : 'Asistan';
    return el('button', { type: 'button', class: 'sf-quote', onclick: () => showMessage(replyTo.messageId) },
      replyTo.role ? el('span', { class: 'sf-quote-name' }, name) : null,
      el('span', { class: 'sf-quote-text' }, replyTo.role ? replyTo.text || 'Mesaj' : 'Mesaj silindi'));
  }

  function showMessage(id) {
    const item = shown.get(id);
    if (!item) return;
    ui.messages.scrollTop = Math.max(0, item.node.offsetTop - 24);
    item.node.classList.remove('sf-msg-found', 'sf-msg-new');
    // Aynı alıntıya yeniden dokununca vurgu baştan oynasın.
    void item.node.offsetWidth;
    item.node.classList.add('sf-msg-found');
  }

  /** Asistanın yazdığı cevap değerlendirilir; kaydı olmayan açılış mesajı ve düğme işleminin sonucu (sepet, sipariş adımı) değil. */
  function canRate(message) {
    return ui.config.isFeedbackEnabled !== false && message.role === 'assistant' && !!message.id && !!message.text
      && !list(message.cards).some((card) => card.type === 'cart_added' || ORDER_CARDS.indexOf(card.type) >= 0 || (['operator_request', 'lead_form'].indexOf(card.type) >= 0 && card.isSent) || (ALERT_CARDS.indexOf(card.type) >= 0 && card.isRegistered) || STATEFUL_CARDS.indexOf(card.type) >= 0);
  }

  /** Cevabın altındaki Yeterli / Yetersiz düğmeleri; seçili olana yeniden basınca değerlendirme kalkar. */
  function feedbackButtons(message) {
    let saving = false;
    const button = (value, label, iconName, className) => {
      const node = el('button', { type: 'button', class: `sf-feedback-btn ${className}`, onclick: () => save(message.isLiked === value ? null : value) }, icon(iconName), label);
      return { value, node };
    };
    const buttons = [button(true, 'Yeterli', 'like', 'sf-feedback-yes'), button(false, 'Yetersiz', 'dislike', 'sf-feedback-no')];

    function show(isLiked) {
      message.isLiked = isLiked;
      buttons.forEach(({ value, node }) => node.setAttribute('aria-pressed', String(isLiked === value)));
    }

    async function save(isLiked) {
      if (saving) return;
      const previous = message.isLiked;
      const token = sessionToken;
      saving = true;
      show(isLiked);
      try {
        await post('feedback', { publicKey, sessionToken: token, messageId: message.id, isLiked });
      } catch (e) {
        show(previous);
        if (token === sessionToken) appendSystem(e.message);
      } finally {
        saving = false;
      }
    }

    show(typeof message.isLiked === 'boolean' ? message.isLiked : null);
    return el('div', { class: 'sf-feedback', role: 'group', 'aria-label': 'Bu cevap yeterli mi?' }, buttons.map(({ node }) => node));
  }

  /** Temsilci mesajının saati ve tepki düğmesi; düğme altı emojiyi açar, seçili emojiye yeniden basınca tepki kalkar. */
  function reactionBar(message, meta) {
    const chosen = el('button', { type: 'button', class: 'sf-reacted', onclick: () => open(choices.hidden) });
    const add = el('button', { type: 'button', class: 'sf-react-btn', 'aria-label': 'Tepki ver', title: 'Tepki ver', onclick: () => open(choices.hidden) }, icon('smile'));
    const choices = el('div', { class: 'sf-reactions', role: 'group', 'aria-label': 'Tepki seçin', hidden: true },
      REACTIONS.map((emoji) => el('button', { type: 'button', 'aria-label': `Tepki: ${emoji}`, 'data-emoji': emoji, onclick: () => save(message.visitorReaction === emoji ? null : emoji) }, emoji)));
    let saving = false;

    function open(isOpen) {
      choices.hidden = !isOpen;
      add.setAttribute('aria-expanded', String(isOpen));
    }

    function show(emoji) {
      message.visitorReaction = emoji;
      chosen.textContent = emoji || '';
      chosen.hidden = !emoji;
      chosen.setAttribute('aria-label', `Tepkiniz: ${emoji}; değiştir`);
      add.hidden = !!emoji;
      choices.querySelectorAll('button').forEach((button) => button.setAttribute('aria-pressed', String(button.getAttribute('data-emoji') === emoji)));
    }

    async function save(emoji) {
      if (saving) return;
      const previous = message.visitorReaction || null;
      const token = sessionToken;
      saving = true;
      open(false);
      show(emoji);
      try {
        await post('reaction', { publicKey, sessionToken: token, messageId: message.id, emoji });
      } catch (e) {
        show(previous);
        if (token === sessionToken) appendSystem(e.message);
      } finally {
        saving = false;
      }
    }

    show(message.visitorReaction || null);
    open(false);
    return [choices, el('div', { class: 'sf-meta-row' }, meta, chosen, add)].reduce((box, node) => { box.append(node); return box; }, document.createDocumentFragment());
  }

  /** Okunan önizlemeler (mesaj + metin → istek): mesaj yeniden çizilince tekrar istenmez. */
  const linkPreviews = new Map();

  /** Temsilcinin mesajındaki bağlantının önizlemesi; mesaj ekrana gelince istenir, önizlemesi olmayan adreste boş kalır. */
  function linkPreview(message) {
    const slot = el('div', { hidden: true });
    const key = `${message.id}|${message.text}`;

    async function load() {
      if (!linkPreviews.has(key)) linkPreviews.set(key, post('link-preview', { publicKey, sessionToken, messageId: message.id }).catch(() => null));
      const preview = await linkPreviews.get(key);
      const href = preview && safeUrl(preview.url);
      if (!href || !slot.isConnected) return;
      const picture = safeUrl(preview.imageUrl);
      const atBottom = ui.messages.scrollHeight - ui.messages.scrollTop - ui.messages.clientHeight < 80;
      slot.replaceWith(el('a', { class: 'sf-preview', href, target: '_blank', rel: 'noopener noreferrer' },
        picture ? el('img', { src: picture, alt: '', loading: 'lazy', onerror: (e) => e.target.remove() }) : null,
        el('div', { class: 'sf-preview-text' },
          el('div', { class: 'sf-preview-title' }, preview.title),
          preview.description ? el('div', { class: 'sf-preview-desc' }, preview.description) : null,
          el('div', { class: 'sf-preview-site' }, preview.siteName))));
      if (atBottom) scrollToBottom();
    }

    // Uzun geçmişteki bütün bağlantılar birden istenmesin.
    if (window.IntersectionObserver) {
      const observer = new IntersectionObserver((entries) => {
        if (!entries.some((entry) => entry.isIntersecting)) return;
        observer.disconnect();
        load();
      }, { root: ui.messages, rootMargin: '100px' });
      slot.hidden = false;
      slot.style.height = '1px';
      observer.observe(slot);
    } else {
      setTimeout(load, 0);
    }
    return slot;
  }

  const errorBox = () => el('div', { class: 'sf-error', role: 'alert', hidden: true });

  function image(url, className, alt) {
    const src = safeUrl(url);
    return src ? el('img', { class: className, src, alt: alt || '', loading: 'lazy' }) : el('div', { class: className });
  }

  /**
   * Ürünün seçimi (varyant). Kart ve detay aynı seçimi kullanır: birinde seçilen beden / renk ötekinde de seçilidir.
   * watch: hemen ve her seçimde çağrılır; dönen fonksiyon izlemeyi bırakır.
   */
  function productChoice(product) {
    const variants = list(product.variants);
    const inStock = variants.filter((v) => v.isInStock);
    const watchers = new Set();
    const choice = {
      product,
      variants,
      selected: variants.length === 1 ? variants[0] : inStock.length === 1 ? inStock[0] : null,
      select(variantId) {
        choice.selected = variants.find((v) => v.variantId === variantId) || null;
        watchers.forEach((watcher) => watcher());
      },
      watch(watcher) {
        watchers.add(watcher);
        watcher();
        return () => watchers.delete(watcher);
      },
      price() {
        const { price, listPrice } = choice.selected || product;
        return { price, listPrice, discount: listPrice && listPrice > price ? Math.round((1 - price / listPrice) * 100) : 0 };
      },
    };
    return choice;
  }

  /** Fiyat satırını seçime göre yazar: güncel fiyat ve indirim varsa üstü çizili eski fiyat. */
  function fillPrice(row, choice) {
    const { price, listPrice, discount } = choice.price();
    row.textContent = '';
    row.append(el('span', { class: 'sf-price' }, money(price, choice.product.currencyCode)));
    if (discount > 0) row.append(el('span', { class: 'sf-list-price' }, money(listPrice, choice.product.currencyCode)));
  }

  const hintBox = () => el('div', { class: 'sf-hint', role: 'alert', hidden: true });

  function addToCartButton(choice, hint, placement) {
    const { product, variants } = choice;
    const onAdd = () => {
      if (variants.length > 1 && !choice.selected) {
        hint.textContent = 'Lütfen önce beden / renk seçin.';
        hint.hidden = false;
        return;
      }
      trackClick(placement, { productAction: 'product_cart', productId: product.productId });
      runAction('add_to_cart', { productId: product.productId, variantId: choice.selected ? choice.selected.variantId : null, quantity: 1 }, hint);
    };
    return el('button', { type: 'button', class: 'sf-btn sf-btn-primary', disabled: !product.isInStock, onclick: onAdd }, icon('cart'), 'Sepete ekle');
  }

  /** Sohbetten sepete ekleme ve sipariş yapılabilir; sunucu belirtmediyse (eski önbellek) yapılabilir sayılır. */
  const canOrder = () => ui.config.canOrder !== false;
  /** Asistan ürün gösterebiliyor; ürünsüz sitede (hizmet, yazılım) yazılar üründen söz etmez. */
  const hasProducts = () => ui.config.hasProducts !== false;

  /**
   * "Sitede aç": ürünün sayfası aynı sekmede açılır. Telefonda sohbet tam ekran olduğundan yeni sayfada kapalı açılır;
   * masaüstünde tam ekrandaysa ürün görünsün diye normal boyutta açılır. Ürünün adresi yoksa null.
   */
  function visitButton(product, placement) {
    const url = safeUrl(product.productUrl);
    if (!url) return null;
    const onVisit = () => {
      trackClick(placement, { productAction: 'product_site', productId: product.productId });
      if (isMobile()) tab.set('open', '0');
      else if (state.full) tab.set('full', '0');
    };
    return el('a', { class: `sf-btn${canOrder() ? '' : ' sf-btn-primary'}`, href: tagLink(url), onclick: onVisit }, icon('external'), 'Sitede aç');
  }

  /** Ürün kartı: varyant seçimi, ana düğme ("Sepete ekle"; sipariş alınmayan mağazada "Sitede aç") ve "Ürünü İncele" (görsel ve ad da ürün detayını açar). */
  function productCard(product) {
    const choice = productChoice(product);
    const { variants } = choice;
    const hint = hintBox();
    const priceRow = el('div', { class: 'sf-price-row' });
    const discountTag = el('span', { class: 'sf-tag', hidden: true });

    let select = null;
    if (variants.length > 1) {
      select = el('select', { class: 'sf-select', 'aria-label': 'Beden / renk', onchange: () => choice.select(select.value) },
        el('option', { value: '' }, 'Beden / renk seçin'),
        variants.map((v) => el('option', { value: v.variantId, disabled: !v.isInStock }, v.isInStock ? v.label : `${v.label} (tükendi)`)));
    }

    choice.watch(() => {
      const { discount } = choice.price();
      fillPrice(priceRow, choice);
      discountTag.textContent = `%${discount} indirim`;
      discountTag.hidden = discount < 1;
      hint.hidden = true;
      if (select) select.value = choice.selected ? choice.selected.variantId : '';
    });

    const open = (e) => {
      trackClick('product_card', { productAction: 'product_details', productId: product.productId });
      openDetails(choice, e.currentTarget);
    };
    return el('div', { class: `sf-card sf-product${product.isInStock ? '' : ' sf-product-out'}` },
      el('button', { type: 'button', class: 'sf-product-media', 'aria-label': `${product.name}: ürün detayları`, onclick: open },
        image(product.imageUrl, 'sf-product-img', product.name),
        discountTag,
        product.isInStock ? null : el('span', { class: 'sf-tag sf-tag-muted' }, 'Stokta yok')),
      el('div', { class: 'sf-product-body' },
        product.brand ? el('div', { class: 'sf-brand' }, product.brand) : null,
        el('button', { type: 'button', class: 'sf-product-link', title: product.name, onclick: open }, el('span', { class: 'sf-product-name' }, product.name)),
        priceRow,
        select,
        hint,
        el('div', { class: 'sf-actions sf-actions-stack' },
          canOrder() ? addToCartButton(choice, hint, 'product_card') : visitButton(product, 'product_card'),
          el('button', { type: 'button', class: 'sf-btn', onclick: open }, 'Ürünü İncele'))));
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Ürün detayı
  // ---------------------------------------------------------------------------------------------------------------

  /** Ürünün görselleri; galerisi olmayan eski mesajlarda yalnız kartın görseli. */
  function productImages(product) {
    const urls = [product.imageUrl].concat(Array.isArray(product.imageUrls) ? product.imageUrls : []);
    return Array.from(new Set(urls.map(safeUrl).filter(Boolean)));
  }

  /** Galeri: parmakla kaydırılan görseller, oklar ve küçük görseller. Görsel yoksa null. */
  function gallery(product) {
    const urls = productImages(product);
    if (!urls.length) return null;
    const soldOut = product.isInStock ? null : el('span', { class: 'sf-tag sf-tag-muted' }, 'Stokta yok');
    const track = el('div', { class: 'sf-gallery-track' },
      urls.map((src, i) => el('img', { class: 'sf-gallery-img', src, alt: `${product.name} (${i + 1} / ${urls.length})`, loading: i ? 'lazy' : null, draggable: 'false' })));
    if (urls.length === 1) return el('div', { class: 'sf-gallery' }, el('div', { class: 'sf-gallery-frame' }, track, soldOut));

    let index = 0;
    const behavior = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth';
    const go = (target) => track.scrollTo({ left: target * track.clientWidth, behavior });
    const prev = el('button', { type: 'button', class: 'sf-gallery-nav sf-gallery-prev', 'aria-label': 'Önceki görsel', onclick: () => go(index - 1) }, icon('left'));
    const next = el('button', { type: 'button', class: 'sf-gallery-nav sf-gallery-next', 'aria-label': 'Sonraki görsel', onclick: () => go(index + 1) }, icon('right'));
    const thumbs = urls.map((src, i) => el('button', { type: 'button', class: 'sf-thumb-btn', 'aria-label': `${i + 1}. görsel`, onclick: () => go(i) },
      el('img', { src, alt: '', loading: 'lazy' })));
    const strip = el('div', { class: 'sf-thumbs' }, thumbs);

    const sync = () => {
      prev.disabled = index === 0;
      next.disabled = index === urls.length - 1;
      thumbs.forEach((thumb, i) => {
        thumb.classList.toggle('sf-thumb-on', i === index);
        thumb.setAttribute('aria-current', String(i === index));
      });
      const active = thumbs[index];
      strip.scrollLeft = active.offsetLeft - strip.offsetLeft - (strip.clientWidth - active.offsetWidth) / 2;
    };
    track.addEventListener('scroll', () => {
      if (!track.clientWidth) return;
      const current = Math.min(urls.length - 1, Math.max(0, Math.round(track.scrollLeft / track.clientWidth)));
      if (current === index) return;
      index = current;
      sync();
    });
    sync();
    return el('div', { class: 'sf-gallery' }, el('div', { class: 'sf-gallery-frame' }, track, prev, next, soldOut), strip);
  }

  /** "Mevcut varyantlar": seçilebilir beden / renkler; tek ve adsız varyantta null. */
  function variantChips(choice) {
    const { variants } = choice;
    if (!variants.length || (variants.length === 1 && variants[0].label === 'Standart')) return null;
    const chips = variants.map((v) => el('button', {
      type: 'button', class: 'sf-chip', disabled: !v.isInStock, title: v.isInStock ? null : 'Tükendi', onclick: () => choice.select(v.variantId),
    }, v.label));
    const sync = () => chips.forEach((chip, i) => {
      const on = variants[i] === choice.selected;
      chip.classList.toggle('sf-chip-on', on);
      chip.setAttribute('aria-pressed', String(on));
    });
    return { nodes: [el('div', { class: 'sf-detail-label' }, 'Mevcut varyantlar'), el('div', { class: 'sf-chips' }, chips)], sync };
  }

  /**
   * Ürün detayı: sohbetin üstüne alttan açılır, yazma alanı açıkta kalır (mesaj gönderilince kapanır). ×, Esc, karartılan
   * alana dokunma ya da başlıktan aşağı çekme kapatır. opener: kapanınca odağın döneceği düğme.
   */
  function openDetails(choice, opener) {
    closeDetails(true);
    const { product } = choice;
    const hint = hintBox();
    const priceRow = el('div', { class: 'sf-price-row' });
    const chips = variantChips(choice);
    const facts = [['Kategori', product.category], ['Marka', product.brand]].filter((fact) => fact[1]);
    const unwatch = choice.watch(() => {
      fillPrice(priceRow, choice);
      hint.hidden = true;
      if (chips) chips.sync();
    });

    const close = el('button', { type: 'button', class: 'sf-icon-btn', 'aria-label': 'Ürün detaylarını kapat', title: 'Kapat', onclick: () => closeDetails() }, icon('close'));
    const head = el('div', { class: 'sf-sheet-head' }, 'Ürün Detayları', close);
    const sheet = el('div', { class: 'sf-sheet', role: 'dialog', 'aria-label': `Ürün detayları: ${product.name}` },
      head,
      el('div', { class: 'sf-sheet-body' },
        el('div', { class: 'sf-detail' },
          gallery(product),
          el('div', { class: 'sf-detail-info' },
            product.brand ? el('div', { class: 'sf-brand' }, product.brand) : null,
            el('div', { class: 'sf-detail-name' }, product.name),
            priceRow,
            chips ? chips.nodes : null,
            facts.length
              ? el('div', { class: 'sf-facts' }, facts.map((fact) => el('div', { class: 'sf-fact' }, el('div', { class: 'sf-fact-label' }, fact[0]), fact[1])))
              : null))),
      el('div', { class: 'sf-sheet-foot' },
        hint,
        el('div', { class: 'sf-actions' },
          canOrder() ? addToCartButton(choice, hint, 'product_sheet') : null,
          visitButton(product, 'product_sheet'))));
    const layer = el('div', { class: 'sf-sheet-layer', onclick: (e) => { if (e.target === layer) closeDetails(); } }, sheet);
    bindSheetDrag(head, sheet);

    ui.sheet = { layer, sheet, product, opener, unwatch };
    updateComposer();
    setCovered(true);
    ui.stage.append(layer);
    if (!isMobile()) close.focus({ preventScroll: true });
  }

  /** Detay açıkken arkada kalan başlık ve mesajlara klavyeyle / ekran okuyucuyla girilmez. */
  function setCovered(covered) {
    [ui.header, ui.messages].forEach((node) => node.toggleAttribute('inert', covered));
  }

  /** instant: animasyonsuz kapatır (görünüm ya da sohbet değişirken). */
  function closeDetails(instant) {
    const current = ui.sheet;
    if (!current) return;
    ui.sheet = null;
    updateComposer();
    current.unwatch();
    setCovered(false);
    if (instant) {
      current.layer.remove();
      return;
    }
    // Yazma alanından mesaj gönderilerek kapandıysa odak orada kalır.
    const hadFocus = current.layer.contains(host.shadowRoot.activeElement);
    current.sheet.classList.remove('sf-sheet-drag');
    current.sheet.style.transform = 'translateY(100%)';
    current.layer.classList.add('sf-sheet-out');
    setTimeout(() => current.layer.remove(), SHEET_CLOSE_MS);
    if (hadFocus && !isMobile() && current.opener.isConnected) current.opener.focus({ preventScroll: true });
  }

  /** Başlıktan aşağı çekme: yeterince çekilirse kapanır, yoksa yerine döner. */
  function bindSheetDrag(head, sheet) {
    let startY = null;
    const offset = (e) => Math.max(0, e.clientY - startY);
    head.addEventListener('pointerdown', (e) => {
      if (e.button || e.target.closest('button')) return;
      startY = e.clientY;
      head.setPointerCapture(e.pointerId);
      sheet.classList.add('sf-sheet-drag');
    });
    head.addEventListener('pointermove', (e) => {
      if (startY !== null) sheet.style.transform = `translateY(${offset(e)}px)`;
    });
    const end = (e) => {
      if (startY === null) return;
      const close = e.type === 'pointerup' && offset(e) > SHEET_CLOSE_DRAG;
      startY = null;
      sheet.classList.remove('sf-sheet-drag');
      if (close) closeDetails();
      else sheet.style.transform = '';
    };
    head.addEventListener('pointerup', end);
    head.addEventListener('pointercancel', end);
  }

  /** "Sepetinize eklendi": "Sepete git" ve "Alışverişe devam" (sohbeti kapatır). */
  function cartAddedCard(card) {
    return el('div', { class: 'sf-card' },
      el('div', { class: 'sf-card-title' }, icon('check'), 'Sepetinize eklendi'),
      el('div', { class: 'sf-line' },
        image(card.imageUrl, 'sf-thumb'),
        el('div', { class: 'sf-line-info' },
          el('div', { class: 'sf-line-name' }, card.productName),
          card.variantLabel ? el('div', { class: 'sf-muted' }, card.variantLabel) : null,
          el('div', { class: 'sf-muted' }, `${card.quantity} × ${money(card.unitPrice, card.currencyCode)}`))),
      el('div', { class: 'sf-row sf-muted' },
        el('span', null, `Sepette ${card.cartItemCount} ürün`),
        el('span', null, `Toplam ${money(card.cartTotal, card.currencyCode)}`)),
      el('div', { class: 'sf-actions' },
        el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => runAction('view_cart', {}) }, 'Sepete git'),
        el('button', { type: 'button', class: 'sf-btn', onclick: () => toggle(false) }, 'Alışverişe devam')),
      suggestions(card));
  }

  /**
   * Sepete eklenen ürünün yanında önerilenler: mağazanın tanımladığı kombin (isCombination) ya da sitenin siparişlerinde
   * birlikte alınanlar. Tek seçenekli ürün doğrudan sepete eklenir, beden / renk seçilecekse ürün detayı açılır. Öneri yoksa null.
   */
  function suggestions(card) {
    const products = list(card.suggestions);
    if (!products.length) return null;
    const error = errorBox();
    return el('div', { class: 'sf-suggestions' },
      el('div', { class: 'sf-suggestions-title' }, card.isCombination ? 'Kombini tamamlayın' : 'Bununla birlikte alınanlar'),
      products.map((product) => suggestionRow(product, error)),
      error);
  }

  /** Önerilen ürünün satırı; placement: tıklamanın sayıldığı yer. Sipariş alınmayan sitede "Ekle" yerine ürün detayı açılır. */
  function suggestionRow(product, error, placement = 'cart_added') {
    const choice = productChoice(product);
    const price = el('div', { class: 'sf-price-row' });
    fillPrice(price, choice);
    const open = (e) => {
      trackClick(placement, { productAction: 'product_details', productId: product.productId });
      openDetails(choice, e.currentTarget);
    };
    const add = () => {
      trackClick(placement, { productAction: 'product_cart', productId: product.productId });
      runAction('add_to_cart', { productId: product.productId, variantId: choice.selected.variantId, quantity: 1 }, error);
    };
    return el('div', { class: 'sf-line sf-suggestion' },
      el('button', { type: 'button', class: 'sf-suggestion-media', 'aria-label': `${product.name}: ürün detayları`, onclick: open }, image(product.imageUrl, 'sf-thumb')),
      el('div', { class: 'sf-line-info' },
        el('button', { type: 'button', class: 'sf-product-link', title: product.name, onclick: open }, el('span', { class: 'sf-product-name' }, product.name)),
        price),
      !canOrder()
        ? el('button', { type: 'button', class: 'sf-btn sf-suggestion-btn', 'aria-label': `${product.name}: ürün detayları`, onclick: open }, 'İncele')
        : choice.selected
          ? el('button', { type: 'button', class: 'sf-btn sf-suggestion-btn', 'aria-label': `${product.name}: sepete ekle`, onclick: add }, icon('cart'), 'Ekle')
          : el('button', { type: 'button', class: 'sf-btn sf-suggestion-btn', 'aria-label': `${product.name}: beden / renk seç`, onclick: open }, 'Seç'));
  }

  /** Sepet: adet artır / azalt, çıkar ve "Siparişi tamamla". */
  function cartCard(card) {
    const lines = list(card.lines);
    const error = errorBox();
    const view = el('div', { class: 'sf-card' }, el('div', { class: 'sf-card-title' }, icon('cart'), 'Sepetiniz'), cartChanges(card));
    const stopReminders = card.canStopReminders
      ? el('button', { type: 'button', class: 'sf-stop-reminders', onclick: () => runAction('stop_cart_reminders', {}, error) }, "Hatırlatma SMS'i istemiyorum")
      : null;
    if (lines.length === 0) {
      view.append(el('div', { class: 'sf-muted' }, 'Sepetiniz boş.'), error);
      if (stopReminders) view.append(stopReminders);
      return view;
    }

    lines.forEach((line) => {
      view.append(el('div', { class: 'sf-line' },
        image(line.imageUrl, 'sf-thumb'),
        el('div', { class: 'sf-line-info' },
          el('div', { class: 'sf-line-name' }, line.productName),
          line.variantLabel ? el('div', { class: 'sf-muted' }, line.variantLabel) : null,
          el('div', { class: 'sf-muted' }, money(line.unitPrice, card.currencyCode)),
          el('div', { class: 'sf-line-controls' },
            el('div', { class: 'sf-stepper' },
              el('button', { type: 'button', 'aria-label': 'Adedi azalt', onclick: () => runAction('update_cart_quantity', { lineId: line.lineId, quantity: line.quantity - 1 }, error) }, '−'),
              el('span', { class: 'sf-qty' }, `${line.quantity} adet`),
              el('button', { type: 'button', 'aria-label': 'Adedi artır', disabled: line.quantity >= MAX_QUANTITY, onclick: () => runAction('update_cart_quantity', { lineId: line.lineId, quantity: line.quantity + 1 }, error) }, '+')),
            el('span', { class: 'sf-nowrap' }, money(line.lineTotal, card.currencyCode)),
            el('button', { type: 'button', class: 'sf-icon-btn sf-remove', 'aria-label': 'Sepetten çıkar', onclick: () => runAction('remove_from_cart', { lineId: line.lineId }, error) }, icon('trash'))))));
    });

    view.append(
      el('div', { class: 'sf-total' }, el('span', null, `Toplam (${card.itemCount} ürün)`), el('span', null, money(card.total, card.currencyCode))),
      error,
      el('div', { class: 'sf-actions' },
        el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => runAction('start_checkout', {}, error) }, 'Siparişi tamamla')));
    if (stopReminders) view.append(stopReminders);
    return view;
  }

  function field(label, control) {
    return el('label', { class: 'sf-field' }, el('span', null, label), control);
  }

  /**
   * Mağazanın KVKK aydınlatma metni; adresi ayarda girilmediyse hiç gösterilmez. Mağaza onay istiyorsa ve bu sohbette henüz
   * onaylanmadıysa işaretsiz gelen zorunlu onay kutusudur (privacyConsent); formlar göndermeden checkPrivacyConsent'e sorar.
   */
  function privacyNotice() {
    const href = safeUrl(ui.config.privacyNoticeUrl);
    if (!href) return null;
    const link = el('a', { href, target: '_blank', rel: 'noopener' }, 'KVKK Aydınlatma Metni');
    if (ui.config.isPrivacyConsentRequired && !hasPrivacyConsent()) {
      return el('label', { class: 'sf-consent' },
        el('input', { type: 'checkbox', name: 'privacyConsent', 'aria-required': 'true' }),
        el('span', null, link, "'ni okudum ve onaylıyorum."));
    }
    return el('div', { class: 'sf-privacy' }, 'Kişisel verilerinizin nasıl işlendiğini ', link, "'nde okuyabilirsiniz.");
  }

  /** KVKK onayının verildiği sohbet (token); depolama kapalıysa yalnız sayfa açıkken hatırlanır. */
  let privacyConsentToken = null;
  const hasPrivacyConsent = () => !!sessionToken && (local.get('privacyConsent') || privacyConsentToken) === sessionToken;

  /**
   * Formda KVKK onay kutusu varsa işaretlenmiş olmalı; değilse hatayı kartın kutusuna yazar ve false döner. İşaretliyse onay bu
   * sohbet için hatırlanır.
   */
  function checkPrivacyConsent(form, error) {
    const box = form.elements.namedItem('privacyConsent');
    if (!box) return true;
    if (!box.checked) {
      error.textContent = "Devam etmek için KVKK Aydınlatma Metni'ni onaylayın.";
      error.hidden = false;
      box.focus();
      return false;
    }
    rememberPrivacyConsent();
    return true;
  }

  function rememberPrivacyConsent() {
    if (!sessionToken) return;
    privacyConsentToken = sessionToken;
    local.set('privacyConsent', sessionToken);
  }

  function input(name, value, attrs) {
    return el('input', Object.assign({ class: 'sf-input', name, value: value || '' }, attrs));
  }

  /**
   * Form kartı. body / secondary, kartın hata kutusunu alan fonksiyonlardır. Zorunlu alan boşsa istek gönderilmez (when verilen
   * alan yalnız when(values) doğruysa zorunludur); ayrıntılı doğrulama sunucudadır, hata aynı kutuda gösterilir. submit verilirse
   * sohbetin işlemi yerine o çağrılır (sohbet dışındaki form).
   */
  function formCard(options) {
    const error = errorBox();
    const form = el('form', { class: 'sf-card sf-form', novalidate: true },
      options.title ? el('div', { class: 'sf-card-title' }, options.icon ? icon(options.icon) : null, options.title) : null,
      options.intro ? el('div', { class: 'sf-muted' }, options.intro) : null,
      options.body(error),
      error,
      el('div', { class: 'sf-actions' },
        el('button', { type: 'submit', class: 'sf-btn sf-btn-primary' }, options.submitLabel),
        options.secondary ? options.secondary(error) : null));

    form.addEventListener('submit', (e) => {
      e.preventDefault();
      const values = {};
      Array.prototype.forEach.call(form.elements, (control) => {
        if (!control.name) return;
        if (control.type === 'radio') {
          if (control.checked) values[control.name] = control.value;
        } else if (control.type === 'checkbox') {
          values[control.name] = control.checked;
        } else {
          values[control.name] = String(control.value || '').trim();
        }
      });

      const missing = (options.required || []).find((item) => (!item.when || item.when(values)) && !values[item.name]);
      if (missing) {
        error.textContent = missing.message || `${missing.label} boş olamaz.`;
        error.hidden = false;
        const control = form.elements[missing.name];
        if (control && typeof control.focus === 'function') control.focus();
        return;
      }
      if (!checkPrivacyConsent(form, error)) return;
      if (options.submit) options.submit(options.payload(values), error, form);
      else runAction(options.action, options.payload(values), error);
    });
    return form;
  }

  /** Kampanya ve hatırlatma SMS'i izni; hiç işaretli gelmez, zorunlu değildir. */
  function advertSmsField() {
    return el('label', { class: 'sf-consent' },
      el('input', { type: 'checkbox', name: 'acceptsAdvertSms' }),
      el('span', null, "Kampanyalar ve sepetimde kalan ürünler için bu numaraya SMS gönderilmesini kabul ediyorum. (İsteğe bağlı)"));
  }

  /**
   * İletişim bilgileri adımı. Sitede kayıtlı ziyaretçiye (card.saved) önce kayıtlı bilgileri önerilir; değiştirmek isterse form
   * aynı kartın yerinde açılır, "Kayıtlı bilgilerimi kullan" öneriye döner.
   */
  function customerFormCard(card) {
    if (!card.saved) return customerForm(card, null);
    const swap = (current, next) => {
      next.setAttribute('data-stateful', '');
      current.replaceWith(next);
      (Array.from(next.elements).find((control) => control.name && !control.value) || next.elements[0]).focus();
    };
    const saved = savedCustomerForm(card.saved, () => swap(saved, form));
    const form = customerForm(card, () => swap(form, saved));
    return saved;
  }

  /** Kayıtlı bilgiler seçili gelir; telefon doğrulanmadıysa ad ve e-posta maskelidir. */
  function savedCustomerForm(saved, onEdit) {
    return formCard({
      title: 'İletişim bilgileriniz',
      icon: 'user',
      body: () => optionGroup('Kayıtlı bilgileriniz', 'savedCustomer', [{
        value: 'saved', name: saved.name, description: [saved.phone, saved.email].filter(Boolean).join(' · '), checked: true,
      }]),
      submitLabel: 'Bu bilgilerle devam et',
      action: 'use_saved_customer',
      payload: () => ({}),
      secondary: () => el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: onEdit }, 'Bilgilerimi değiştir'),
    });
  }

  function customerForm(card, onUseSaved) {
    return formCard({
      title: 'İletişim bilgileriniz',
      icon: 'user',
      intro: 'Siparişiniz için ad, soyad, cep telefonu ve e-posta adresinizi girin.',
      body: () => [
        el('div', { class: 'sf-grid-2' },
          field('Ad', input('firstName', card.firstName, { autocomplete: 'given-name', maxlength: 100 })),
          field('Soyad', input('lastName', card.lastName, { autocomplete: 'family-name', maxlength: 100 }))),
        field('Cep telefonu', input('phone', card.phone, { type: 'tel', inputmode: 'tel', autocomplete: 'tel', placeholder: '05XX XXX XX XX', maxlength: 20 })),
        field('E-posta', input('email', card.email, { type: 'email', inputmode: 'email', autocomplete: 'email', maxlength: 150 })),
        card.asksAdvertSms ? advertSmsField() : null,
        privacyNotice(),
      ],
      required: [
        { name: 'firstName', label: 'Ad' },
        { name: 'lastName', label: 'Soyad' },
        { name: 'phone', label: 'Cep telefonu' },
        { name: 'email', label: 'E-posta' },
      ],
      submitLabel: 'Devam',
      action: 'save_customer',
      payload: (v) => ({ customer: { firstName: v.firstName, lastName: v.lastName, phone: v.phone, email: v.email, acceptsAdvertSms: !!v.acceptsAdvertSms } }),
      secondary: onUseSaved ? () => el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: onUseSaved }, 'Kayıtlı bilgilerimi kullan') : null,
    });
  }

  /** Beklenen ürünün görseli, adı ve seçeneği. */
  function stockAlertLine(card, label) {
    return el('div', { class: 'sf-line' },
      image(card.imageUrl, 'sf-thumb'),
      el('div', { class: 'sf-line-info' },
        el('div', { class: 'sf-line-name' }, card.productName),
        label ? el('div', { class: 'sf-muted' }, label) : null));
  }

  /** Haber SMS'inin gideceği numara; sohbetin başında girildiyse sorulmaz. */
  function alertPhoneField(card) {
    if (card.maskedPhone) return null;
    const phone = input('phone', lastPhone, { type: 'tel', inputmode: 'tel', autocomplete: 'tel', placeholder: '05XX XXX XX XX', maxlength: 20 });
    bindPhoneFormat(phone);
    return field('Cep telefonu', phone);
  }

  /** Ürün haberinin yolu (mağazanın ayarı): sms, email ya da both (ziyaretçi seçer); kartta yoksa SMS. */
  const alertChannelOf = (card) => (card.channel === 'email' || card.channel === 'both' ? card.channel : 'sms');

  /** Gönderilen formda haber SMS ile mi gidecek; değilse e-postayla. */
  function alertUsesSms(card, values) {
    const channel = alertChannelOf(card);
    return channel === 'sms' || (channel === 'both' && values.alertChannel !== 'email');
  }

  /** Kartın girişi: haberin nereye gideceği. when: "Ürün yeniden satışa girince" gibi. */
  function alertIntro(card, when) {
    const channel = alertChannelOf(card);
    if (channel === 'email') return `${when} e-posta adresinize bir kez haber göndeririz.`;
    if (channel === 'both') return `${when} size bir kez SMS ya da e-postayla haber veririz.`;
    return card.maskedPhone ? `${when} ${card.maskedPhone} numarasına bir kez SMS göndeririz.` : `${when} telefonunuza bir kez SMS göndeririz.`;
  }

  /** Kaydedilen isteğin özeti: e-postayla kaydedildiyse maskeli adres, değilse numara. */
  function alertDoneText(card, when) {
    return card.maskedEmail
      ? `${when} ${card.maskedEmail} adresine bir kez e-posta gönderilir.`
      : `${when} ${card.maskedPhone || 'telefonunuza'} numarasına bir kez SMS gönderilir.`;
  }

  /**
   * Haberin gideceği numara ya da adres. İkisi de açıksa ziyaretçi seçer (alertChannel); seçilmeyenin alanı gizlenir. SMS'te
   * sohbetin başında girilen numara yeniden sorulmaz.
   */
  function alertContactFields(card) {
    const channel = alertChannelOf(card);
    const emailField = () => field('E-posta', input('email', lastEmail, { type: 'email', inputmode: 'email', autocomplete: 'email', maxlength: 150 }));
    if (channel === 'sms') return alertPhoneField(card);
    if (channel === 'email') return emailField();

    const phone = alertPhoneField(card);
    const email = emailField();
    const startsWithEmail = !!lastEmail && !card.maskedPhone;
    const group = optionGroup('Nasıl haber verelim?', 'alertChannel', [
      { value: 'sms', name: 'SMS ile', description: card.maskedPhone ? `${card.maskedPhone} numarasına` : null, checked: !startsWithEmail },
      { value: 'email', name: 'E-postayla', checked: startsWithEmail },
    ]);
    const sync = (value) => {
      if (phone) phone.hidden = value === 'email';
      email.hidden = value !== 'email';
    };
    group.addEventListener('change', (e) => { if (e.target && e.target.name === 'alertChannel') sync(e.target.value); });
    sync(startsWithEmail ? 'email' : 'sms');
    return [group, phone, email];
  }

  /** Numara / adres zorunluluğu: yalnız seçilen yolun alanı (bilinen numara sorulmaz). */
  function alertContactRequired(card) {
    return [
      card.maskedPhone ? null : { name: 'phone', label: 'Cep telefonu', when: (v) => alertUsesSms(card, v) },
      alertChannelOf(card) === 'sms' ? null : { name: 'email', label: 'E-posta', when: (v) => !alertUsesSms(card, v) },
    ].filter(Boolean);
  }

  /** İsteğe giden numara ya da adres; e-posta aynı sohbette sonraki kartta hazır gelir. */
  function alertContactPayload(card, values) {
    if (alertUsesSms(card, values)) return { phone: values.phone || null };
    lastEmail = values.email;
    return { email: values.email };
  }

  const stockAlertCard = (card) => stockAlertForm(card, null);

  /**
   * "Gelince haber ver": stokta olmayan seçenek seçilir; kaydedilen istek aynı kartla onaylanır. onSubmit: form sohbette değil ürün
   * sayfasındaki pencerede; başlığı pencere yazar.
   */
  function stockAlertForm(card, onSubmit) {
    const variants = list(card.variants);
    const single = variants.length === 1 ? variants[0] : null;
    if (card.isRegistered) {
      return el('div', { class: 'sf-card' },
        el('div', { class: 'sf-card-title' }, icon('check'), 'Gelince haber vereceğiz'),
        stockAlertLine(card, single && single.label),
        el('div', { class: 'sf-muted' }, alertDoneText(card, 'Ürün yeniden satışa girince')));
    }

    return formCard({
      title: onSubmit ? null : 'Gelince haber ver',
      icon: 'bell',
      submit: onSubmit,
      intro: alertIntro(card, 'Ürün yeniden satışa girince'),
      body: () => {
        const parts = [stockAlertLine(card, single && single.label)];
        if (!single) {
          parts.push(field('Beklediğiniz seçenek', el('select', { class: 'sf-select', name: 'variantId' },
            el('option', { value: '' }, 'Seçin'),
            variants.map((variant) => el('option', { value: variant.variantId }, variant.label)))));
        }
        parts.push(alertContactFields(card), privacyNotice());
        return parts;
      },
      required: [
        single ? null : { name: 'variantId', message: 'Lütfen beklediğiniz seçeneği seçin.' },
        ...alertContactRequired(card),
      ].filter(Boolean),
      submitLabel: 'Gelince haber ver',
      action: 'create_stock_alert',
      payload: (v) => Object.assign({ productId: card.productId, variantId: single ? single.variantId : v.variantId }, alertContactPayload(card, v)),
    });
  }

  /** "Fiyatı düşünce haber ver": ürünün bugünkü fiyatı gösterilir; kaydedilen istek aynı kartla onaylanır. */
  function priceAlertCard(card) {
    const line = stockAlertLine(card, `Şu anki fiyatı: ${money(card.price, card.currencyCode)}`);
    if (card.isRegistered) {
      return el('div', { class: 'sf-card' },
        el('div', { class: 'sf-card-title' }, icon('check'), 'Fiyatı düşünce haber vereceğiz'),
        line,
        el('div', { class: 'sf-muted' }, alertDoneText(card, 'Ürünün fiyatı düşerse')));
    }

    return formCard({
      title: 'Fiyatı düşünce haber ver',
      icon: 'bell',
      intro: alertIntro(card, 'Ürünün fiyatı düşerse'),
      body: () => [line, alertContactFields(card), privacyNotice()],
      required: alertContactRequired(card),
      submitLabel: 'Fiyatı düşünce haber ver',
      action: 'create_price_alert',
      payload: (v) => Object.assign({ productId: card.productId }, alertContactPayload(card, v)),
    });
  }

  /** Yazılan sayı ("1,58", "68 kg"); sayı yoksa null. */
  function numberOf(value) {
    const match = /\d+(?:[.,]\d+)?/.exec(value || '');
    return match ? Number(match[0].replace(',', '.')) : null;
  }

  /** Boy metre olarak yazıldıysa (1,58) santimetreye çevrilir. */
  function heightOf(value) {
    const height = numberOf(value);
    return height && height < 3 ? Math.round(height * 100) : height;
  }

  const sizeFormCard = (card) => sizeForm(card, null);

  /**
   * Beden formu: boy ve kilo zorunlu, vücut ölçüleri isteğe bağlı. Sonucu sunucu hesaplar, AI çağrılmaz. Sohbette yazılan ölçüler
   * ziyaretçinin mesajı olarak geçer, asistan sonraki soruda yeniden sormaz. onSubmit: form sohbette değil ürün sayfasındaki
   * pencerede; başlığı pencere yazar. KVKK metni / onay kutusu bu formda yoktur (kullanıcı kararı, 2026-12-18); ad ve telefon
   * isteniyorsa onların formunda durur.
   */
  function sizeForm(card, onSubmit) {
    const measure = (label, name) => field(label, input(name, '', { inputmode: 'decimal', autocomplete: 'off', maxlength: 5 }));
    const choice = (label, name, options) => field(label, el('select', { class: 'sf-select', name }, options.map((option) => el('option', { value: option[0] }, option[1]))));
    return formCard({
      title: onSubmit ? null : 'Bedenimi bul',
      icon: 'ruler',
      submit: onSubmit,
      body: () => [
        stockAlertLine(card, null),
        el('div', { class: 'sf-grid-2' },
          field('Boy (cm)', input('height', card.heightCm, { inputmode: 'decimal', autocomplete: 'off', placeholder: '165', maxlength: 6 })),
          field('Kilo (kg)', input('weight', card.weightKg, { inputmode: 'decimal', autocomplete: 'off', placeholder: '60', maxlength: 6 }))),
        card.asksGender ? choice('Kim giyecek?', 'gender', [['', 'Seçin'], ['female', 'Kadın'], ['male', 'Erkek']]) : null,
        choice('Nasıl dursun?', 'preference', [['regular', 'Normal'], ['slim', 'Vücuda otursun'], ['loose', 'Rahat / bol olsun']]),
        el('details', { class: 'sf-more' },
          el('summary', null, 'Ölçülerimi biliyorum (isteğe bağlı)'),
          el('div', { class: 'sf-grid-3' }, measure('Göğüs (cm)', 'chest'), measure('Bel (cm)', 'waist'), measure('Basen (cm)', 'hip'))),
        el('div', { class: 'sf-privacy' }, onSubmit ? 'Ölçüleriniz yalnız size beden önermek için kullanılır, kaydedilmez.' : 'Bu bilgiler yalnız bu sohbette, size beden önermek için kullanılır.'),
      ],
      required: [
        { name: 'height', message: 'Lütfen boyunuzu yazın.' },
        { name: 'weight', message: 'Lütfen kilonuzu yazın.' },
        card.asksGender ? { name: 'gender', message: 'Lütfen ürünü kimin giyeceğini seçin.' } : null,
      ].filter(Boolean),
      submitLabel: 'Bedenimi göster',
      action: 'recommend_size',
      payload: (v) => ({
        productId: card.productId,
        size: {
          heightCm: heightOf(v.height),
          weightKg: numberOf(v.weight),
          chestCm: numberOf(v.chest),
          waistCm: numberOf(v.waist),
          hipCm: numberOf(v.hip),
          gender: v.gender || null,
          preference: v.preference || null,
        },
      }),
    });
  }

  const SIZE_CONFIDENCES = { high: 'Güven: yüksek', medium: 'Güven: orta', low: 'Güven: düşük, emin olmak için ölçülerinizi karşılaştırın' };

  /** Önerilen beden. Seçenekler önerilen (ve varsa diğer) bedenindir; önerilen bedenin stokta tek seçeneği varsa seçili gelir. */
  function sizeResultCard(card) {
    const reasons = Array.isArray(card.reasons) ? card.reasons.filter(Boolean) : [];
    const nodes = [
      el('div', { class: 'sf-size' },
        card.size ? el('div', { class: 'sf-size-badge' }, card.size) : null,
        el('div', { class: 'sf-size-info' },
          el('div', { class: 'sf-line-name' }, card.productName),
          el('div', { class: 'sf-muted' }, card.size ? (card.isInStock ? 'Size önerilen beden' : 'Size önerilen beden (tükendi)') : 'Uygun beden bulunamadı'),
          card.size ? el('div', { class: 'sf-muted' }, SIZE_CONFIDENCES[card.confidence] || null) : null)),
      reasons.length ? el('ul', { class: 'sf-size-reasons' }, reasons.map((reason) => el('li', null, reason))) : null,
      card.alternativeSize ? el('div', { class: 'sf-size-alt' }, el('strong', null, `Diğer seçenek ${card.alternativeSize}: `), card.alternativeNote) : null,
    ];

    if (card.product) nodes.push(sizedProductActions(card.product, card.size));
    nodes.push(el('div', { class: 'sf-privacy' }, 'Öneri tahminidir; vücut tipine göre değişebilir.'));
    return el('div', { class: 'sf-card sf-form' }, nodes);
  }

  /** Ürünün seçenekleri ve "Sepete ekle" / "Ürünü İncele"; verilen bedenin stokta tek seçeneği varsa seçili gelir. */
  function sizedProductActions(product, size) {
    const choice = productChoice(product);
    const hint = hintBox();
    const chips = variantChips(choice);
    const matching = size ? choice.variants.filter((v) => v.isInStock && String(v.label).split(' / ').some((part) => part.trim().toUpperCase() === String(size).toUpperCase())) : [];
    if (matching.length === 1) choice.select(matching[0].variantId);
    choice.watch(() => {
      hint.hidden = true;
      if (chips) chips.sync();
    });
    return [
      chips && choice.variants.length > 1 ? el('div', null, chips.nodes) : null,
      hint,
      el('div', { class: 'sf-actions' },
        canOrder() ? addToCartButton(choice, hint, 'product_card') : visitButton(product, 'product_card'),
        el('button', { type: 'button', class: 'sf-btn', onclick: (e) => openDetails(choice, e.currentTarget) }, 'Ürünü İncele')),
    ];
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Ne Zaman Gelir? ve Kombinini Gör
  // ---------------------------------------------------------------------------------------------------------------

  /**
   * "Ne Zaman Gelir?": il seçilince (estimate_delivery) tahmini teslim günleri gelir. Seçilen il bu sekmede hatırlanır. onSubmit: form
   * sohbette değil ürün sayfasındaki pencerede; başlığı pencere yazar.
   */
  function deliveryFormCard(card, onSubmit) {
    const city = el('select', { class: 'sf-select', name: 'city', autocomplete: 'address-level1' });
    fillSelect(city, 'İl seçin', CITIES, tab.get('deliveryCity'));
    return formCard({
      title: onSubmit ? null : 'Ne zaman gelir?',
      icon: 'truck',
      submit: onSubmit,
      body: () => [stockAlertLine(card, null), field('Teslimat ili', city)],
      required: [{ name: 'city', message: 'Lütfen teslimat ilini seçin.' }],
      submitLabel: 'Tarihi göster',
      action: 'estimate_delivery',
      payload: (v) => {
        tab.set('deliveryCity', v.city);
        return { productId: card.productId, city: v.city };
      },
    });
  }

  /**
   * Seçilen ile tahmini teslim günleri (sunucu hesaplar), yaklaşan özel gün ve ürünün "Sepete ekle" seçenekleri. inWindow: ürün
   * sayfasındaki pencerede; "Başka il seç" formu yeniden gösterir (otherCity), done pencereyi kapatır.
   */
  function deliveryEstimateCard(card, inWindow) {
    const nodes = [
      el('div', { class: 'sf-size' },
        el('div', { class: 'sf-size-badge' }, icon('truck')),
        el('div', { class: 'sf-size-info' },
          el('div', { class: 'sf-muted' }, `${card.city} için tahmini teslim`),
          el('div', { class: 'sf-delivery-date' }, card.rangeText),
          el('div', { class: 'sf-muted sf-delivery-product' }, card.productName))),
      card.occasionNote ? el('div', { class: 'sf-delivery-note' }, icon('check'), card.occasionNote) : null,
    ];
    if (card.product) nodes.push(sizedProductActions(card.product, null));
    nodes.push(
      inWindow
        ? el('div', { class: 'sf-actions' }, el('button', { type: 'button', class: 'sf-btn', onclick: () => inWindow.otherCity() }, 'Başka il seç'), inWindow.done)
        : el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: () => runAction('estimate_delivery', { productId: card.productId }) }, 'Başka il seç'),
      el('div', { class: 'sf-privacy' }, 'Bugün verilen sipariş için tahmindir; kargo yoğunluğuna göre değişebilir.'));
    return el('div', { class: 'sf-card sf-form' }, nodes);
  }

  /** "Kombinini Gör": mağazanın kombini (isCombination) ya da ürünle birlikte alınanlar; her biri buradan sepete eklenir. */
  function combinationCard(card) {
    const error = errorBox();
    return el('div', { class: 'sf-card sf-form' },
      el('div', { class: 'sf-card-title' }, icon('layers'), card.isCombination ? 'Kombini tamamlayın' : 'Bununla birlikte alınanlar'),
      list(card.products).map((product) => suggestionRow(product, error, 'product_card')),
      error);
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Tahmini görsel
  // ---------------------------------------------------------------------------------------------------------------

  /** Vücut yapısı seçenekleri (değerler sunucudaki BodyShapes ile aynı). */
  const BODY_SHAPES = [
    ['', 'Belirtmek istemiyorum'],
    ['balanced', 'Orantılı'],
    ['hourglass', 'Bel ince, göğüs ve kalça dengeli'],
    ['pear', 'Kalça geniş, üst taraf ince'],
    ['apple', 'Karın ve bel bölgesi dolgun'],
    ['inverted', 'Omuz geniş, kalça dar'],
    ['rectangle', 'Bel belirgin değil, düz'],
  ];

  /**
   * Tahmini görselin formu. Görsel ziyaretçinin boydan fotoğrafında hazırlanır (yalnız giysi değişir): sohbete gönderdiği son fotoğraf
   * (card.photoUrl) seçili gelir, formdan başka fotoğraf seçilebilir; seçilen fotoğraf gönderilince sohbete ziyaretçinin mesajı olarak
   * yazılır. Mağaza fotoğrafı zorunlu tuttuysa (card.photoRequired) yalnız fotoğraf istenir; tutmadıysa ziyaretçi fotoğrafsız, ölçülerine
   * göre bir model üzerinde hazırlanmasını seçebilir (boy ve kilo zorunlu, vücut yapısı isteğe bağlı). Fotoğrafa uygulanmayan üründe
   * (card.allowsPhoto false) yalnız ölçüler sorulur. Beden her durumda isteğe bağlıdır. Asistan sohbette yazılanlarla doldurur.
   * Gönderilince (create_try_on) görsel arka planda hazırlanır; sonuç ayrı mesajla gelir. onSubmit: form sohbette değil ürün sayfasındaki
   * pencerede; başlığı pencere yazar, fotoğraf sohbete yazılmaz.
   */
  function tryOnForm(card, onSubmit) {
    const sizes = Array.isArray(card.sizes) ? card.sizes.filter((size) => typeof size === 'string' && size) : [];
    const chatPhoto = safeUrl(card.photoUrl);
    const allowsPhoto = card.allowsPhoto !== false;
    const photoRequired = allowsPhoto && card.photoRequired === true;
    // Formdan seçilen fotoğraf (JPEG data adresi); gönderilene kadar yalnız burada durur.
    let picked = null;
    const usesPhoto = (values) => allowsPhoto && (photoRequired || values.mode !== 'model');
    const needsMeasures = (values) => !usesPhoto(values);
    const choice = (label, name, options, selected) => field(label, el('select', { class: 'sf-select', name },
      options.map((option) => el('option', { value: option[0], selected: !!selected && option[0] === selected }, option[1]))));
    return formCard({
      title: onSubmit ? null : 'Üzerimde nasıl durur?',
      icon: 'spark',
      submit: onSubmit,
      intro: !allowsPhoto
        ? 'Bilgilerinize göre ürünü giymiş bir model görseli hazırlayalım.'
        : photoRequired
          ? 'Boydan bir fotoğrafınızı seçin; ürünü fotoğrafınızda üzerinizde gösterelim.'
          : 'Ürünü fotoğrafınızda ya da ölçülerinize göre bir model üzerinde gösterelim.',
      body: (error) => {
        const measures = el('div', { class: 'sf-tryon-measures' },
          el('div', { class: 'sf-grid-2' },
            field('Boy (cm)', input('height', card.heightCm, { inputmode: 'decimal', autocomplete: 'off', placeholder: '165', maxlength: 6 })),
            field('Kilo (kg)', input('weight', card.weightKg, { inputmode: 'decimal', autocomplete: 'off', placeholder: '60', maxlength: 6 }))),
          card.asksGender ? choice('Kim giyecek?', 'gender', [['', 'Seçin'], ['female', 'Kadın'], ['male', 'Erkek']], null) : null,
          choice('Vücut yapınız (isteğe bağlı)', 'bodyShape', BODY_SHAPES, card.bodyShape));

        let photoBox = null;
        if (allowsPhoto) {
          // Zorunlu alan denetimi için: chat (sohbetteki fotoğraf), new (formdan seçilen) ya da boş.
          const state = el('input', { type: 'hidden', name: 'photo', value: chatPhoto ? 'chat' : '' });
          const preview = el('div', { class: 'sf-tryon-preview' });
          const pickLabel = el('span');
          const file = el('input', { type: 'file', accept: 'image/*', hidden: true, tabindex: -1, 'aria-hidden': 'true' });
          const showPhoto = () => {
            const src = picked || chatPhoto;
            preview.replaceChildren(src
              ? el('img', { src, alt: picked ? 'Seçtiğiniz fotoğraf' : 'Sohbete gönderdiğiniz fotoğraf' })
              : el('div', { class: 'sf-photo-missing' }, icon('image'), 'Fotoğraf seçilmedi'));
            pickLabel.textContent = src ? 'Başka fotoğraf seç' : 'Fotoğraf seç';
          };
          file.addEventListener('change', async () => {
            const item = file.files && file.files[0];
            // Aynı dosya yeniden seçilebilsin.
            file.value = '';
            if (!item) return;
            error.hidden = true;
            try {
              picked = await readPhoto(item);
              state.value = 'new';
            } catch (e) {
              error.textContent = await rejectFile(item);
              error.hidden = false;
            }
            showPhoto();
          });
          showPhoto();
          photoBox = el('div', { class: 'sf-tryon-photo' },
            preview,
            el('button', { type: 'button', class: 'sf-btn', onclick: () => file.click() }, icon('camera'), pickLabel),
            el('div', { class: 'sf-muted' }, 'En iyi sonuç için boydan, tek başınıza olduğunuz bir fotoğraf seçin.'),
            file,
            state);
        }

        const privacy = el('div', { class: 'sf-privacy' });
        const sync = (mode) => {
          const withPhoto = allowsPhoto && (photoRequired || mode !== 'model');
          if (photoBox) photoBox.hidden = !withPhoto;
          measures.hidden = withPhoto;
          if (onSubmit) {
            privacy.textContent = withPhoto
              ? 'Fotoğrafınız yalnız bu görseli hazırlamak için yapay zekâya gönderilir; fotoğrafınızda yalnız bu ürün değişir.'
              : 'Görsel bu bilgilerle yapay zekâyla oluşturulur.';
            return;
          }
          privacy.textContent = withPhoto
            ? 'Fotoğrafınız yalnız bu görseli hazırlamak için yapay zekâya gönderilir ve bu sohbette kalır; fotoğrafınızda yalnız bu ürün değişir.'
            : 'Görsel bu bilgilerle yapay zekâyla oluşturulur. Bilgileriniz yalnız bu sohbette kalır.';
        };
        let modes = null;
        if (allowsPhoto && !photoRequired) {
          modes = optionGroup('Görsel nasıl hazırlansın?', 'mode', [
            { value: 'photo', name: 'Fotoğrafımda', description: 'Fotoğrafınızda yalnız bu ürün değişir.', checked: true },
            { value: 'model', name: 'Fotoğrafsız, ölçülerime göre bir model üzerinde', description: 'Boy ve kilonuzu yazarsınız.' },
          ]);
          modes.addEventListener('change', (e) => { if (e.target && e.target.name === 'mode') sync(e.target.value); });
        }
        sync(allowsPhoto ? 'photo' : 'model');
        return [
          stockAlertLine(card, null),
          modes,
          photoBox,
          sizes.length ? choice('Beden', 'size', [['', 'Seçin (isteğe bağlı)']].concat(sizes.map((size) => [size, size])), card.size) : null,
          measures,
          privacy,
          privacyNotice(),
        ];
      },
      required: [
        { name: 'photo', message: 'Lütfen boydan bir fotoğrafınızı seçin.', when: usesPhoto },
        { name: 'height', message: 'Lütfen boyunuzu yazın.', when: needsMeasures },
        { name: 'weight', message: 'Lütfen kilonuzu yazın.', when: needsMeasures },
        card.asksGender ? { name: 'gender', message: 'Lütfen ürünü kimin giyeceğini seçin.', when: needsMeasures } : null,
      ].filter(Boolean),
      submitLabel: 'Görseli oluştur',
      action: 'create_try_on',
      payload: (v) => ({
        productId: card.productId,
        tryOn: usesPhoto(v)
          ? { usePhoto: true, size: v.size || null, photo: v.photo === 'new' ? picked : null }
          : {
            heightCm: heightOf(v.height),
            weightKg: numberOf(v.weight),
            size: v.size || null,
            gender: v.gender || null,
            bodyShape: v.bodyShape || null,
          },
      }),
    });
  }

  const tryOnFormCard = (card) => tryOnForm(card, null);

  /** Görsel hazırlanırken gösterilen kartların bitirme fonksiyonları (jobId → fonksiyon); sonuç gelince "hazırlanıyor" yazısı kalkar. */
  const tryOnWaits = {};
  /** Sonucu gelen işler (jobId → yazı): geçmiş yeniden çizilince bekleme kartı yeniden beklemez. */
  const tryOnResults = {};

  function settleTryOn(jobId, text) {
    if (!jobId) return;
    tryOnResults[jobId] = text;
    if (tryOnWaits[jobId]) tryOnWaits[jobId](text);
  }

  const decimalText = (value) => String(value).replace('.', ',');

  /** "162 cm · 63 kg · M beden"; ziyaretçinin fotoğrafında hazırlandıysa "Fotoğrafınızda · M beden". */
  function tryOnMeasures(card) {
    const size = card.size ? `${card.size} beden` : null;
    if (card.usesPhoto) return ['Fotoğrafınızda', size].filter(Boolean).join(' · ');
    return [card.heightCm ? `${decimalText(card.heightCm)} cm` : null, card.weightKg ? `${decimalText(card.weightKg)} kg` : null, size]
      .filter(Boolean).join(' · ');
  }

  const TRY_ON_READY = 'Görseliniz hazırlandı.';
  const TRY_ON_FAILED = 'Görsel oluşturulamadı. Biraz sonra yeniden deneyebilirsiniz.';

  /**
   * Tahmini görsel. pending: hazırlanıyor (sonuç ayrı mesajla gelir; expiresAt'e kadar gelmezse oluşturulamadı sayılır), ready: görsel ve
   * ürünün "Sepete ekle" seçenekleri, failed: oluşturulamadı.
   */
  function tryOnImageCard(card) {
    if (card.status === 'ready') return tryOnReadyCard(card);
    const line = stockAlertLine({ imageUrl: card.productImageUrl, productName: card.productName }, tryOnMeasures(card));
    if (card.status === 'failed') {
      settleTryOn(card.jobId, TRY_ON_FAILED);
      return el('div', { class: 'sf-card' }, el('div', { class: 'sf-card-title' }, icon('alert'), 'Görsel oluşturulamadı'), line,
        el('div', { class: 'sf-muted' }, 'Biraz sonra yeniden deneyebilirsiniz.'));
    }

    const status = el('div', { class: 'sf-tryon-wait', role: 'status' },
      el('span', { class: 'sf-spinner', 'aria-hidden': 'true' }), 'Görseliniz hazırlanıyor, genellikle bir dakika sürer…');
    let timer = null;
    const finish = (text) => {
      clearTimeout(timer);
      delete tryOnWaits[card.jobId];
      status.classList.add('sf-tryon-done');
      status.replaceChildren(text);
    };
    if (tryOnResults[card.jobId]) finish(tryOnResults[card.jobId]);
    else {
      tryOnWaits[card.jobId] = finish;
      // Süresi geçmiş kart da bir an bekler: sonucu aynı geçmişte hemen sonra çizilebilir.
      const left = Date.parse(card.expiresAt) - Date.now();
      timer = setTimeout(() => finish(TRY_ON_FAILED), left > 0 ? left : 0);
    }
    return el('div', { class: 'sf-card' }, el('div', { class: 'sf-card-title' }, icon('spark'), 'Tahmini görsel'), line, status);
  }

  function tryOnReadyCard(card) {
    settleTryOn(card.jobId, TRY_ON_READY);
    const src = safeUrl(card.imageUrl);
    const nodes = [
      src
        ? el('a', { class: 'sf-tryon-img', href: src, target: '_blank', rel: 'noopener noreferrer', title: 'Görseli büyüt' },
          el('img', { src, alt: `${card.productName || 'Ürün'} için tahmini görsel`, loading: 'lazy' }))
        : el('div', { class: 'sf-photo-missing' }, icon('image'), 'Görsel'),
      el('div', null,
        el('div', { class: 'sf-line-name' }, card.productName),
        el('div', { class: 'sf-muted' }, tryOnMeasures(card))),
    ];
    if (card.product) nodes.push(sizedProductActions(card.product, card.size));
    nodes.push(el('div', { class: 'sf-privacy' }, 'Yapay zekâyla oluşturulmuş tahmini görseldir; ürünün üzerinizdeki gerçek duruşu farklı olabilir.'));
    return el('div', { class: 'sf-card sf-form' }, nodes);
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Ürün sayfasındaki düğme: "Bedenimi Bul", "Gelince Haber Ver", "Üzerimde Gör"
  // ---------------------------------------------------------------------------------------------------------------

  /**
   * Ürün sayfasındaki düğmelerin araçları; adları sunucununkilerle aynıdır (StorefrontCodes.PageTools). action: aracı sohbette başlatan işlem, card: gelen
   * form. gate: ad soyad ve telefon formunun neden istendiği. inChat: mağaza müşteriyi sohbete aktarmıyorsa (config'teki bu alan false)
   * araç sayfadaki pencerede açılır (openWindow). Yeni araç buraya eklenir.
   */
  const PAGE_TOOLS = {
    size: {
      label: 'Bedenimi Bul', icon: 'ruler', clickType: 'product_size', action: 'recommend_size', card: 'size_form',
      inChat: 'isSizeFinderInChat', openWindow: (productId, opener) => openSizeWindow(productId, opener),
      gate: {
        title: 'Bedeninizi bulalım',
        text: 'Önce adınızı ve cep telefonunuzu yazın; sonra boyunuza ve kilonuza göre bedeninizi söyleyelim.',
        submit: 'Devam et',
      },
    },
    stock_alert: {
      label: 'Gelince Haber Ver', icon: 'bell', clickType: 'product_alert', action: 'create_stock_alert', card: 'stock_alert',
      inChat: 'isStockAlertInChat', openWindow: (productId, opener) => openStockAlertWindow(productId, opener),
      gate: {
        title: 'Ürün gelince haber verelim',
        text: 'Adınızı ve cep telefonunuzu yazın; beklediğiniz seçenek yeniden satışa girince size SMS gönderelim.',
        submit: 'Devam et',
      },
    },
    delivery: {
      label: 'Ne Zaman Gelir?', icon: 'truck', clickType: 'product_delivery', action: 'estimate_delivery', card: 'delivery_form',
      inChat: 'isDeliveryEstimateInChat', openWindow: (productId, opener) => openDeliveryWindow(productId, opener),
      gate: {
        title: 'Ne zaman elinizde olur?',
        text: 'Adınızı ve cep telefonunuzu yazın; sonra ilinizi seçin, ürünün ne zaman elinizde olacağını söyleyelim.',
        submit: 'Devam et',
      },
    },
    combine: {
      label: 'Kombinini Gör', icon: 'layers', clickType: 'product_combine', action: 'show_combination', card: 'combination',
      inChat: 'isCombineInChat', openWindow: (productId, opener) => openCombineWindow(productId, opener),
      gate: {
        title: 'Kombinini gösterelim',
        text: 'Adınızı ve cep telefonunuzu yazın; bu ürünle birlikte en çok tercih edilenleri gösterelim.',
        submit: 'Devam et',
      },
    },
    try_on: {
      label: 'Üzerimde Gör', icon: 'spark', clickType: 'product_try_on', action: 'create_try_on', card: 'try_on_form',
      inChat: 'isTryOnInChat', openWindow: (productId, opener) => openTryOnWindow(productId, opener),
      gate: {
        title: 'Üzerinizde nasıl duracağını gösterelim',
        text: 'Önce adınızı ve cep telefonunuzu yazın; sonra ürünün üzerinizde nasıl duracağını gösteren tahmini bir görsel hazırlayalım.',
        submit: 'Devam et',
      },
    },
  };

  const NO_SIZE_ADVICE = 'Bu ürün için beden önerilemiyor.';
  const NO_DELIVERY_ESTIMATE = 'Bu ürün için teslim tarihi söylenemiyor.';
  const NO_STOCK_ALERT = 'Bu ürün için haber isteği alınamıyor.';
  const NO_TRY_ON = 'Bu ürün için görsel hazırlanamıyor.';
  const NO_COMBINATION = 'Bu ürün için kombin önerisi bulunamadı.';
  /** Penceredeki görsel bu aralıkla yoklanır (hazırlanması genellikle bir dakika sürer). */
  const TRY_ON_POLL_MS = 4000;

  /**
   * Sitelerin ürün sayfaları. productId: sayfadaki ürünün numarası (ürün sayfası değilse boş). soldOut: satışta olmayan seçenekler
   * ('none' / 'some' / 'all'). places: düğmenin konabileceği yerler [seçici, yanındaki konum]; görünen ilk yer kullanılır. Yeni
   * platform buraya eklenir.
   */
  const PRODUCT_PAGES = [
    // Ticimax: renk / beden seçenekleri, yoksa "Sepete Ekle"nin üstü, ikisi de yoksa "stokta yok" yazısının altı. Seçenekler sonradan
    // çizildiği için düğme içlerine konmaz.
    {
      productId: () => window.productDetailModel && window.productDetailModel.productId,
      soldOut: () => {
        const variants = list(window.productDetailModel.products).filter((variant) => variant.aktif !== false);
        const missing = variants.filter((variant) => !(Number(variant.stokAdedi) > 0)).length;
        if (!missing) return 'none';
        return missing === variants.length ? 'all' : 'some';
      },
      places: [['#divUrunEkSecenek', 'afterend'], ['#divSatinAl', 'beforebegin'], ['#divStokYok', 'afterend']],
    },
  ];

  /**
   * Düğmeler sitenin yazı tipini ve rengini alır; köşesi sohbet temasınınkiyle aynıdır. Boşluk içeridedir: site dış boşluğu
   * sıfırlayabilir. Düğmeler yan yana durur, sığmayan alt satıra geçer.
   */
  const PAGE_TOOLS_CSS = `
:host { display: block; clear: both; }
:host([hidden]) { display: none !important; }
.sf-place { display: flex; flex-wrap: wrap; gap: 8px; padding: 14px 0; }
button {
  display: inline-flex; align-items: center; justify-content: center; gap: 8px; min-height: 40px; max-width: 100%; box-sizing: border-box; margin: 0;
  padding: 8px 16px;
  border: 1px solid; border-radius: 10px; background: transparent; color: inherit; font: inherit; font-size: 14px; line-height: 1.3; cursor: pointer;
  transition: opacity .15s ease; -webkit-tap-highlight-color: transparent;
}
button:hover { opacity: .7; }
button:focus-visible { outline: 2px solid; outline-offset: 2px; }
.sf-boutique { border-radius: 0; }
.sf-soft { border-radius: 999px; }
.sf-icon { display: inline-flex; line-height: 0; }
svg { width: 18px; height: 18px; }
`;

  /** Ürün sayfa başına bir kez sorulur. */
  let pageToolsStarted = false;
  /** Sayfanın ürünü (sitedeki numarası) ve düğmesi konan araçların adları. */
  let pageTools = { productId: null, names: [] };

  /** Sayfanın ürünü, stoğu ve düğmenin yerleri; ürün sayfası değilse ya da platform tanınmıyorsa undefined. */
  function currentProductPage() {
    return PRODUCT_PAGES.map((item) => Object.assign({}, item, { productId: item.productId() })).find((item) => item.productId);
  }

  /** Düğmesi konacak araçlar: tükenen seçenek yoksa "Gelince Haber Ver" çıkmaz, hepsi tükendiyse ilk sıradadır. */
  function sortPageTools(names, soldOut) {
    const known = names.filter((name) => PAGE_TOOLS[name]);
    const others = known.filter((name) => name !== 'stock_alert');
    if (soldOut === 'none' || others.length === known.length) return others;
    return soldOut === 'all' ? ['stock_alert'].concat(others) : known;
  }

  /** Sayfanın ürününde kullanılabilen her araç için düğme koyar; araç yoksa ya da hata olursa sayfa düğmesiz kalır. */
  async function startPageTools() {
    if (!ui || isPreview || pageToolsStarted || !ui.config.hasPageTools) return;
    pageToolsStarted = true;
    const page = currentProductPage();
    if (!page) return;

    const productId = String(page.productId);
    let names;
    try { names = sortPageTools((await post('page-tools', { publicKey, productId })).tools || [], page.soldOut()); } catch (e) { return; }
    if (!names.length || destroyed) return;
    pageTools = { productId, names };

    const place = page.places
      .map(([selector, position]) => ({ node: document.querySelector(selector), position }))
      .find(({ node }) => node && node.offsetParent);
    if (!place) return;

    const open = (name, opener) => {
      trackClick('product_page', { productAction: PAGE_TOOLS[name].clickType, productId });
      openTool(name, productId, opener);
    };
    const buttons = names.map((name) => pageToolButton(name, open));

    // div değil (sohbet kutusundaki gibi): Shopify temalarının div:empty kuralı düğmeleri gizler.
    const node = document.createElement('bgz-storefront-tools');
    node.setAttribute('data-storefront-tools', '');
    node.hidden = host.style.display === 'none';
    const style = document.createElement('style');
    style.textContent = PAGE_TOOLS_CSS;
    node.attachShadow({ mode: 'open' }).append(style, el('div', { class: 'sf-place' }, buttons));
    place.node.insertAdjacentElement(place.position, node);
    pageButton = { node };
  }

  /** Bir aracın düğmesi; basılınca araç açılır (open). */
  function pageToolButton(name, open) {
    const tool = PAGE_TOOLS[name];
    return el('button', {
      type: 'button',
      class: `sf-${ui.config.themeCode || DEFAULT_THEME}`,
      onclick: (e) => open(name, e.currentTarget),
    }, icon(tool.icon), tool.label);
  }

  /**
   * Ürün sayfasındaki pencerenin içi (sohbet açılmaz). show: içeriği koyar, odaklanacak öğeyi verir. showContact: aracın gate yazısıyla
   * ad soyad ve telefonu alır, oturuma kaydeder (bir kez istenir), sonra next çalışır.
   */
  function pageWindowBody(gate) {
    const body = el('div', { class: 'sf-page-body', 'aria-live': 'polite' }, el('div', { class: 'sf-card sf-muted' }, 'Yükleniyor…'));
    const show = (node, focused) => {
      body.replaceChildren(node);
      if (focused && !isMobile()) focused.focus({ preventScroll: true });
    };
    const showContact = (next) => {
      const { name, phone, nodes } = contactFields();
      show(formCard({
        title: gate.title,
        icon: 'user',
        intro: gate.text,
        body: () => nodes,
        required: [
          { name: 'name', message: 'Adınızı ve soyadınızı girin.' },
          { name: 'phone', message: 'Cep telefonunuzu girin.' },
        ],
        submitLabel: gate.submit,
        payload: (v) => ({ name: v.name, phone: v.phone, acceptsAdvertSms: !!v.acceptsAdvertSms }),
        submit: submitting('Kaydediliyor…', async (contact) => {
          await saveContact(contact);
          next();
        }),
      }), name.value ? phone : name);
    };
    return { body, show, showContact };
  }

  /**
   * "Bedenimi Bul" penceresi (config.isSizeFinderInChat kapalı): bilinmiyorsa ad soyad ve telefon, sonra beden formu, yerinde sonuç.
   * Sohbet açılmaz, sohbete bir şey yazılmaz; ad ve telefon sohbet oturumuna kaydedilir, bir kez istenir.
   */
  async function openSizeWindow(productId, opener) {
    const { body, show, showContact } = pageWindowBody(PAGE_TOOLS.size.gate);
    const showSizes = (form) => show(form, form.elements.namedItem('height'));
    const submitSizes = submitting('Hesaplanıyor…', async (payload, form) => {
      let advice;
      try {
        advice = await call('size-advice', payload);
      } catch (e) {
        // Oturumun süresi dolmuş: ad ve telefon yeniden alınır, yazılan ölçüler kalır.
        if (e.code !== PHONE_REQUIRED) throw e;
        showContact(() => showSizes(form));
        return;
      }
      if (!advice.result) throw new ChatError(NO_SIZE_ADVICE, 0, null);
      const done = el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => closePage() }, 'Tamam');
      const result = sizeResultCard(advice.result);
      result.append(el('div', { class: 'sf-actions' },
        el('button', { type: 'button', class: 'sf-btn', onclick: () => showSizes(form) }, 'Ölçülerimi değiştir'), done));
      show(result, done);
    });

    showLayer({ title: PAGE_TOOLS.size.label, opener, body, isFit: true });
    try {
      const page = await post('size-advice', { publicKey, sessionToken, productId });
      if (!body.isConnected) return;
      if (!page.form) throw new ChatError(NO_SIZE_ADVICE, 0, null);
      const showForm = () => showSizes(sizeForm(page.form, submitSizes));
      if (page.isContactMissing) showContact(showForm);
      else showForm();
    } catch (e) {
      show(el('div', { class: 'sf-card' }, e.message), null);
    }
  }

  /**
   * "Ne Zaman Gelir?" penceresi (config.isDeliveryEstimateInChat kapalı): mağaza istiyorsa ve bilinmiyorsa ad soyad ve telefon, sonra
   * il, yerinde tahmini teslim. Sohbet açılmaz, sohbete bir şey yazılmaz; sepete müşteri sayfanın kendi düğmesiyle ekler.
   */
  async function openDeliveryWindow(productId, opener) {
    const { body, show, showContact } = pageWindowBody(PAGE_TOOLS.delivery.gate);
    let cityForm = null;
    const showCities = () => show(cityForm, cityForm.elements.namedItem('city'));
    const submitCity = submitting('Hesaplanıyor…', async (payload) => {
      let page;
      try {
        page = await call('delivery-estimate', payload);
      } catch (e) {
        // Oturumun süresi dolmuş: ad ve telefon yeniden alınır, seçilen il kalır.
        if (e.code !== PHONE_REQUIRED) throw e;
        showContact(showCities);
        return;
      }
      if (!page.result) throw new ChatError(NO_DELIVERY_ESTIMATE, 0, null);
      const done = el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => closePage() }, 'Tamam');
      show(deliveryEstimateCard(page.result, { otherCity: showCities, done }), done);
    });

    showLayer({ title: PAGE_TOOLS.delivery.label, opener, body, isFit: true });
    try {
      const page = await post('delivery-estimate', { publicKey, sessionToken, productId });
      if (!body.isConnected) return;
      if (!page.form) throw new ChatError(NO_DELIVERY_ESTIMATE, 0, null);
      cityForm = deliveryFormCard(page.form, submitCity);
      if (page.isContactMissing) showContact(showCities);
      else showCities();
    } catch (e) {
      show(el('div', { class: 'sf-card' }, e.message), null);
    }
  }

  /** Pencereyi kapatan "Tamam" düğmesi. */
  function windowDone() {
    return el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => closePage() }, 'Tamam');
  }

  /**
   * "Gelince Haber Ver" penceresi (config.isStockAlertInChat kapalı): mağaza istiyorsa ve bilinmiyorsa ad soyad ve telefon, sonra
   * tükenen seçenek (numara bilinmiyorsa SMS için telefon da; mağaza e-postayı açtıysa e-posta adresi), yerinde onay. Sohbet açılmaz, sohbete bir şey yazılmaz.
   */
  async function openStockAlertWindow(productId, opener) {
    const { body, show, showContact } = pageWindowBody(PAGE_TOOLS.stock_alert.gate);
    const showError = (e) => show(el('div', { class: 'sf-card' }, e.message), null);
    let form = null;
    const showForm = () => show(form, form.elements.namedItem('variantId') || form.elements.namedItem('phone') || form.elements.namedItem('email'));
    const submitVariant = submitting('Kaydediliyor…', async (payload) => {
      let page;
      try {
        page = await call('stock-alert', payload);
      } catch (e) {
        // Oturumun süresi dolmuş: ad ve telefon yeniden alınır, seçilen seçenek kalır.
        if (e.code !== PHONE_REQUIRED) throw e;
        showContact(showForm);
        return;
      }
      const done = windowDone();
      const result = stockAlertForm(page.result, null);
      result.append(el('div', { class: 'sf-actions' }, done));
      show(result, done);
    });
    // Ad ve telefon alındıysa form yeniden istenir: numara artık bilinir, kartta yeniden sorulmaz.
    const load = async () => {
      const page = await post('stock-alert', { publicKey, sessionToken, productId });
      if (!body.isConnected) return null;
      if (!page.form) throw new ChatError(NO_STOCK_ALERT, 0, null);
      form = stockAlertForm(page.form, submitVariant);
      return page;
    };

    showLayer({ title: PAGE_TOOLS.stock_alert.label, opener, body, isFit: true });
    try {
      const page = await load();
      if (!page) return;
      if (!page.isContactMissing) showForm();
      else {
        showContact(async () => {
          try {
            if (await load()) showForm();
          } catch (e) {
            showError(e);
          }
        });
      }
    } catch (e) {
      showError(e);
    }
  }

  /**
   * "Kombinini Gör" penceresi (config.isCombineInChat kapalı): mağaza istiyorsa ve bilinmiyorsa ad soyad ve telefon, sonra önerilen
   * ürünler. Sohbet açılmaz, sohbete bir şey yazılmaz; ürün sitede açılır, sepete ürünün sayfasından eklenir.
   */
  async function openCombineWindow(productId, opener) {
    const { body, show, showContact } = pageWindowBody(PAGE_TOOLS.combine.gate);
    const load = async (afterContact) => {
      try {
        const page = await post('combination', { publicKey, sessionToken, productId });
        if (!body.isConnected) return;
        if (page.isContactMissing && !afterContact) {
          showContact(() => load(true));
          return;
        }
        if (!page.card) throw new ChatError(NO_COMBINATION, 0, null);
        const done = windowDone();
        show(combinationWindowCard(page.card, done), done);
      } catch (e) {
        show(el('div', { class: 'sf-card' }, e.message), null);
      }
    };

    showLayer({ title: PAGE_TOOLS.combine.label, opener, body, isFit: true });
    await load(false);
  }

  /** Penceredeki kombin: önerilen ürünler sitede açılır ("İncele"), sepete eklenmez. */
  function combinationWindowCard(card, done) {
    return el('div', { class: 'sf-card sf-form' },
      el('div', { class: 'sf-card-title' }, icon('layers'), card.isCombination ? 'Kombini tamamlayın' : 'Bununla birlikte alınanlar'),
      list(card.products).map((product) => windowProductRow(product)),
      el('div', { class: 'sf-actions' }, done));
  }

  /** Penceredeki önerilen ürün: görseli, adı, fiyatı ve ürünün sitedeki sayfası. */
  function windowProductRow(product) {
    const price = el('div', { class: 'sf-price-row' });
    fillPrice(price, productChoice(product));
    const url = safeUrl(product.productUrl);
    const visit = () => trackClick('product_page', { productAction: 'product_site', productId: product.productId });
    return el('div', { class: 'sf-line sf-suggestion' },
      image(product.imageUrl, 'sf-thumb'),
      el('div', { class: 'sf-line-info' }, el('div', { class: 'sf-product-name', title: product.name }, product.name), price),
      url
        ? el('a', { class: 'sf-btn sf-suggestion-btn', href: tagLink(url), onclick: visit, 'aria-label': `${product.name}: sitede aç` }, 'İncele')
        : null);
  }

  /**
   * "Üzerimde Gör" penceresi (config.isTryOnInChat kapalı): mağaza istiyorsa ve bilinmiyorsa ad soyad ve telefon, sonra fotoğraf ya da
   * ölçüler. Görsel arka planda hazırlanır; pencere açıkken yoklanır ve yerinde gösterilir. Sohbet açılmaz, sohbete bir şey yazılmaz.
   */
  async function openTryOnWindow(productId, opener) {
    const { body, show, showContact } = pageWindowBody(PAGE_TOOLS.try_on.gate);
    let form = null;
    const showForm = () => show(form, null);
    const showResult = (card) => {
      const done = windowDone();
      if (card.status === 'ready') {
        const result = tryOnReadyCard(card);
        result.append(el('div', { class: 'sf-actions' }, done));
        show(result, done);
        return;
      }
      show(el('div', { class: 'sf-card' },
        el('div', { class: 'sf-card-title' }, icon('alert'), 'Görsel oluşturulamadı'),
        el('div', { class: 'sf-muted' }, 'Biraz sonra yeniden deneyebilirsiniz.'),
        el('div', { class: 'sf-actions' }, el('button', { type: 'button', class: 'sf-btn', onclick: showForm }, 'Yeniden dene'), done)), done);
    };
    // Görsel hazırlanırken: pencere kapanana ya da süresi dolana kadar yoklanır.
    const wait = (pending) => {
      show(el('div', { class: 'sf-card' },
        stockAlertLine({ imageUrl: pending.productImageUrl, productName: pending.productName }, tryOnMeasures(pending)),
        el('div', { class: 'sf-tryon-wait', role: 'status' },
          el('span', { class: 'sf-spinner', 'aria-hidden': 'true' }), 'Görseliniz hazırlanıyor, genellikle bir dakika sürer…')), null);
      const expiresAt = Date.parse(pending.expiresAt) || Date.now() + 5 * 60 * 1000;
      const poll = async () => {
        if (!body.isConnected) return;
        let image;
        try {
          image = (await post('try-on', { publicKey, sessionToken, productId, jobId: pending.jobId })).image;
        } catch (e) {
          // Bağlantı koptu: sonraki yoklamada yeniden sorulur.
          image = undefined;
        }
        if (!body.isConnected) return;
        const status = image === null ? 'failed' : image ? image.status : 'pending';
        if (status === 'pending' && Date.now() < expiresAt) {
          setTimeout(poll, TRY_ON_POLL_MS);
          return;
        }
        showResult(Object.assign({}, pending, {
          status: status === 'ready' ? 'ready' : 'failed',
          imageUrl: image ? image.imageUrl : null,
        }));
      };
      setTimeout(poll, TRY_ON_POLL_MS);
    };
    const submitTryOn = submitting('Gönderiliyor…', async (payload) => {
      let page;
      try {
        page = await call('try-on', payload);
      } catch (e) {
        // Oturumun süresi dolmuş: ad ve telefon yeniden alınır, form kalır.
        if (e.code !== PHONE_REQUIRED) throw e;
        showContact(showForm);
        return;
      }
      wait(page.image);
    });

    showLayer({ title: PAGE_TOOLS.try_on.label, opener, body, isFit: true });
    try {
      const page = await post('try-on', { publicKey, sessionToken, productId });
      if (!body.isConnected) return;
      if (!page.form) throw new ChatError(NO_TRY_ON, 0, null);
      form = tryOnForm(page.form, submitTryOn);
      if (page.isContactMissing) showContact(showForm);
      else showForm();
    } catch (e) {
      show(el('div', { class: 'sf-card' }, e.message), null);
    }
  }

  /** Pencere formunun gönderimi: düğme bekler, hata formun kutusuna yazılır. */
  function submitting(waiting, send) {
    return async (payload, error, form) => {
      if (form.hasAttribute('aria-busy')) return;
      error.hidden = true;
      const stopWaiting = showWaiting(form, waiting);
      try {
        await send(payload, form);
      } catch (e) {
        error.textContent = e.message;
        error.hidden = false;
      } finally {
        stopWaiting();
      }
    };
  }

  /** Ad soyad ve telefonu sohbet açılmadan oturuma kaydeder. Sohbette bekleyen telefon formu kalksın diye sohbet yeniden yüklenir. */
  async function saveContact(contact) {
    if (!sessionToken) await startSession(false);
    // Form onay kutusu işaretlenmeden gönderilemez; onay oturum açılınca hatırlanır.
    if (ui.config.isPrivacyConsentRequired) rememberPrivacyConsent();
    const saved = await call('phone', contact);
    if (ui.phoneGate) {
      removePhoneGate();
      state.loaded = false;
      if (isChatVisible()) ensureLoaded();
    }
    lastName = contact.name;
    lastPhone = contact.phone;
    if (saved && saved.isBlocked) setBlocked(true);
  }

  /** SMS kodunun kalan süresi. Geri sayım yalnız yeni gönderilen kodda gösterilir (geçmişten yüklenen kartın süresi bilinmez). */
  function codeTimer(card, fresh) {
    const timer = el('div', { class: 'sf-muted' }, 'Kod 5 dakika geçerlidir.');
    const seconds = Math.max(0, Number(card.expireSeconds) || 0);
    if (fresh && seconds > 0) {
      const expiresAt = Date.now() + seconds * 1000;
      const tick = () => {
        const left = Math.max(0, Math.round((expiresAt - Date.now()) / 1000));
        timer.textContent = left > 0 ? `Kalan süre ${pad(Math.floor(left / 60))}:${pad(left % 60)}` : 'Kodun süresi doldu; yeni kod isteyin.';
        return left > 0;
      };
      tick();
      const interval = setInterval(() => {
        if (!timer.isConnected || !tick()) clearInterval(interval);
      }, 1000);
    }
    return timer;
  }

  function codeField() {
    return field('Doğrulama kodu', input('code', '', { inputmode: 'numeric', autocomplete: 'one-time-code', maxlength: 6, pattern: '[0-9]*' }));
  }

  function phoneVerificationCard(card, fresh) {
    return formCard({
      title: 'Telefon doğrulama',
      icon: 'shield',
      intro: `${card.maskedPhone || 'Telefonunuza'} numarasına gönderilen 6 haneli kodu girin.`,
      body: () => [codeField(), codeTimer(card, fresh)],
      required: [{ name: 'code', label: 'Doğrulama kodu' }],
      submitLabel: 'Doğrula',
      action: 'verify_phone',
      payload: (v) => ({ code: v.code }),
      secondary: (error) => [
        card.canResend ? el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: () => runAction('resend_code', {}, error) }, 'Kodu tekrar gönder') : null,
        el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: () => runAction('edit_customer', {}, error) }, 'Bilgilerimi düzenle'),
      ],
    });
  }

  /**
   * Sipariş durumu kartı. Mağazanın ayarına göre (verifyMethod) SMS kodu, sipariş numarası + telefon ya da ikisi sunulur; ikisinde
   * kartın altındaki bağlantı öteki yolu aynı yerde açar. Numara doğrulanmışsa kod gönderilmez, yalnız düğmeye basılır.
   */
  function orderLookupCard(card) {
    const method = card.verifyMethod || 'sms';
    if (card.isVerified || method === 'sms') return orderSmsCard(card, null);
    if (method === 'phone') return orderPhoneCard(card, null);
    const swap = (current, next, focus) => {
      next.setAttribute('data-stateful', '');
      current.replaceWith(next);
      if (next.elements[focus]) next.elements[focus].focus();
    };
    const sms = orderSmsCard(card, () => swap(sms, phone, 'orderNumber'));
    const phone = orderPhoneCard(card, () => swap(phone, sms, 'phone'));
    return card.isPhoneFirst ? phone : sms;
  }

  /** Sipariş numarası + siparişi verirken yazılan cep telefonu; uyuşursa sipariş gösterilir, SMS gönderilmez. */
  function orderPhoneCard(card, toSms) {
    const phone = input('phone', lastPhone, { type: 'tel', inputmode: 'tel', autocomplete: 'tel', placeholder: '05XX XXX XX XX', maxlength: 20 });
    bindPhoneFormat(phone);
    return formCard({
      title: orderTitle(card),
      icon: 'truck',
      intro: 'Sipariş numaranızı ve siparişi verirken yazdığınız cep telefonunu girin; eşleşirse siparişinizi gösteririz.',
      body: () => [
        field('Sipariş numarası', input('orderNumber', card.orderNumber, { autocomplete: 'off', maxlength: 50 })),
        field('Siparişi verdiğiniz cep telefonu', phone),
        privacyNotice(),
      ],
      required: [{ name: 'orderNumber', label: 'Sipariş numarası' }, { name: 'phone', label: 'Cep telefonu' }],
      submitLabel: 'Siparişimi göster',
      action: 'verify_order_phone',
      payload: (v) => Object.assign({ orderNumber: v.orderNumber, phone: v.phone }, orderPurpose(card)),
      secondary: toSms ? () => [el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: toSms }, 'SMS koduyla doğrula')] : null,
    });
  }

  /**
   * SMS koduyla doğrulama. Numara sohbette girildiyse maskeli yazar ve yalnız düğmeye basılır; siparişini başka numarayla veren ya da
   * sipariş numarasını bilen alttaki bölümü açar.
   */
  function orderSmsCard(card, toPhone) {
    const known = !!card.maskedPhone;
    const phone = input('phone', known ? '' : lastPhone, { type: 'tel', inputmode: 'tel', autocomplete: 'tel', placeholder: '05XX XXX XX XX', maxlength: 20 });
    bindPhoneFormat(phone);
    const phoneField = field(known ? 'Siparişi verdiğiniz cep telefonu (farklıysa)' : 'Siparişi verdiğiniz cep telefonu', phone);
    const numberField = field(card.isOrderNumberRequired ? 'Sipariş numarası' : 'Sipariş numarası (isteğe bağlı)',
      input('orderNumber', card.orderNumber, { autocomplete: 'off', maxlength: 50 }));
    const extras = [known ? phoneField : null, card.isOrderNumberRequired ? null : numberField].filter(Boolean);
    return formCard({
      title: orderTitle(card),
      icon: 'truck',
      intro: card.isVerified
        ? `${card.maskedPhone} numarası doğrulandı.`
        : `${card.isCancel || card.isReturn ? 'Siparişin size ait olduğunu doğrulamak' : 'Siparişlerinizi yalnız size gösterebilmemiz'} için ${known ? card.maskedPhone : 'telefon'} numaranıza SMS ile kod göndereceğiz.`,
      body: () => [
        known ? null : phoneField,
        card.isOrderNumberRequired ? numberField : null,
        // Numara doğrulandığı hâlde kart yeniden geldiyse sipariş bulunamamıştır; değiştirilecek alanlar açık gelir.
        el('details', { class: 'sf-more', open: !!(card.isVerified || card.orderNumber) },
          el('summary', null, known ? 'Başka numara ya da sipariş numarası' : 'Sipariş numaramı biliyorum'),
          el('div', { class: 'sf-form' }, extras)),
        card.isVerified ? null : privacyNotice(),
      ],
      required: [
        known ? null : { name: 'phone', label: 'Cep telefonu' },
        card.isOrderNumberRequired ? { name: 'orderNumber', label: 'Sipariş numarası' } : null,
      ].filter(Boolean),
      submitLabel: card.isVerified ? 'Siparişimi göster' : 'Kod gönder',
      action: 'request_order_code',
      payload: (v) => Object.assign({ phone: v.phone || null, orderNumber: v.orderNumber || null }, orderPurpose(card)),
      secondary: toPhone ? () => [el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: toPhone }, 'Telefon numarasıyla doğrula')] : null,
    });
  }

  /** Siparişe neden bakıldığı; düğmelerin isteğiyle geri gider, kartların yazısı buna göredir. */
  const orderPurpose = (card) => ({ isCancel: !!card.isCancel, isReturn: !!card.isReturn });
  const orderTitle = (card) => card.isCancel ? 'Sipariş iptali' : card.isReturn ? 'İade / değişim' : 'Sipariş durumu';

  /** Sipariş durumu için gönderilen kodun girildiği kart. */
  function orderCodeCard(card, fresh) {
    const orderNumber = card.orderNumber || null;
    const purpose = orderPurpose(card);
    const view = formCard({
      title: orderTitle(card),
      icon: 'shield',
      intro: `${card.maskedPhone || 'Telefonunuza'} numarasına gönderilen 6 haneli kodu girin.`,
      body: () => [codeField(), codeTimer(card, fresh)],
      required: [{ name: 'code', label: 'Doğrulama kodu' }],
      submitLabel: 'Siparişimi göster',
      action: 'verify_order_code',
      payload: (v) => Object.assign({ code: v.code, orderNumber }, purpose),
      secondary: (error) => [
        card.canResend ? el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: () => runAction('resend_order_code', Object.assign({ orderNumber }, purpose), error) }, 'Kodu tekrar gönder') : null,
        el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: changeNumber }, 'Numarayı değiştir'),
      ],
    });

    function changeNumber() {
      const next = orderLookupCard(Object.assign({ orderNumber }, purpose));
      next.setAttribute('data-stateful', '');
      view.replaceWith(next);
      next.elements.phone.focus();
    }
    return view;
  }

  /**
   * Siparişin altındaki iptal düğmesi. Basınca aynı yerde onay istenir; mode "request" ise sipariş iptal edilmez, mağazaya talep
   * gider. Yalnız son mesajdaki sipariş iptal edilebilir: eski kartın durumu değişmiş olabilir, düğmesi gizlenir.
   */
  function orderCancel(order) {
    const text = order.cancelMode === 'request'
      ? {
        button: 'İptal talebi gönder',
        question: `${order.orderNumber} numaralı siparişiniz için mağazaya iptal talebi gönderilsin mi? Siparişiniz, mağaza onaylayınca iptal edilir.`,
        confirm: 'Evet, gönder',
      }
      : {
        button: 'Siparişi iptal et',
        question: `${order.orderNumber} numaralı siparişiniz iptal edilsin mi? Bu işlem geri alınamaz.`,
        confirm: 'Evet, iptal et',
      };
    const view = el('div', { class: 'sf-order-cancel', 'data-stateful': '' });

    function showButton(focus) {
      const button = el('button', { type: 'button', class: 'sf-btn sf-btn-cancel', onclick: showConfirm }, text.button);
      view.classList.remove('sf-order-cancel-open');
      view.replaceChildren(el('div', { class: 'sf-actions' }, button));
      if (focus) button.focus();
    }

    function showConfirm() {
      const error = errorBox();
      const back = el('button', { type: 'button', class: 'sf-btn', onclick: () => showButton(true) }, 'Vazgeç');
      view.classList.add('sf-order-cancel-open');
      view.replaceChildren(
        el('div', null, text.question),
        error,
        el('div', { class: 'sf-actions' }, back,
          el('button', { type: 'button', class: 'sf-btn sf-btn-danger', onclick: () => runAction('cancel_order', { orderNumber: order.orderNumber }, error) }, text.confirm)));
      back.focus();
    }

    showButton(false);
    return view;
  }

  /** Siparişin altındaki iade düğmesi; iptal gibi yalnız son mesajdaki siparişte durur. */
  function orderReturn(order) {
    const error = errorBox();
    return el('div', { class: 'sf-order-return', 'data-stateful': '' },
      error,
      el('div', { class: 'sf-actions' },
        el('button', { type: 'button', class: 'sf-btn', onclick: () => runAction('start_return', { orderNumber: order.orderNumber }, error) }, order.returnLabel || 'İade / değişim talebi')));
  }

  /** Kargo hareketinin zamanı; kargo firması saat dilimsiz Türkiye saati yazar, tarayıcının saat dilimine çevrilmez. */
  function movementTimeText(value) {
    const parts = /^(\d{4})-(\d{2})-(\d{2})(?:T(\d{2}):(\d{2}))?/.exec(value || '');
    if (!parts) return '';
    const date = new Date(Number(parts[1]), Number(parts[2]) - 1, Number(parts[3]));
    const options = date.getFullYear() === new Date().getFullYear() ? { day: 'numeric', month: 'long' } : { day: 'numeric', month: 'long', year: 'numeric' };
    const day = date.toLocaleDateString('tr-TR', options);
    return parts[4] ? `${day} ${parts[4]}:${parts[5]}` : day;
  }

  /**
   * Kargo firmasından okunan hareketler (sipariş takip sayfasındaki iade kargosu gibi): en yeni üstte ve vurgulu, ilk üçünden
   * sonrası "Tüm hareketler" ile açılır. Hareket yoksa ya da okunamadıysa tek satır yazar.
   */
  function cargoTimeline(track) {
    if (!track) return null;
    const title = el('div', { class: 'sf-track-title' }, 'Kargo hareketleri');
    const movements = list(track.movements);
    if (track.isQueryFailed || !movements.length) {
      return el('div', { class: 'sf-track' }, title,
        el('div', { class: 'sf-muted' }, track.isQueryFailed
          ? 'Kargo hareketleri şu anda alınamıyor; takip numarasıyla kargo firmasından bakabilirsiniz.'
          : 'Gönderi henüz kargo firmasında hareket görmedi.'));
    }

    const visible = 3;
    const items = movements.map((movement, index) => el('li', {
      class: `sf-track-item${index === 0 ? ' sf-track-current' : ''}${movement.isDelivered ? ' sf-track-delivered' : ''}`,
      hidden: index >= visible,
    },
    el('span', { class: 'sf-track-dot', 'aria-hidden': 'true' }),
    el('div', { class: 'sf-track-body' },
      el('div', { class: 'sf-track-status' }, movement.status),
      [movement.location, movementTimeText(movement.date)].some(Boolean)
        ? el('div', { class: 'sf-muted' }, [movement.location, movementTimeText(movement.date)].filter(Boolean).join(' · '))
        : null)));

    let more = null;
    if (movements.length > visible) {
      let isOpen = false;
      more = el('button', {
        type: 'button', class: 'sf-btn sf-btn-link sf-track-more', 'aria-expanded': 'false',
        onclick: () => {
          isOpen = !isOpen;
          items.forEach((item, index) => { item.hidden = !isOpen && index >= visible; });
          more.setAttribute('aria-expanded', String(isOpen));
          more.replaceChildren(icon(isOpen ? 'up' : 'down'), isOpen ? 'Daha az göster' : `Tüm hareketler (${movements.length})`);
        },
      }, icon('down'), `Tüm hareketler (${movements.length})`);
    }
    return el('div', { class: 'sf-track' }, title, el('ol', { class: 'sf-track-list' }, items), more);
  }

  /** Siparişin durumu ve kargosu. Tek siparişte ürünler görseliyle, birden çok siparişte yalnız adıyla yazar. */
  function orderStatusCard(card) {
    const orders = list(card.orders);
    const states = ['received', 'in_progress', 'delivered', 'cancelled', 'cancel_requested', 'refunded'];
    const orderView = (order) => {
      const lines = list(order.lines);
      const rest = (Number(order.lineCount) || 0) - lines.length;
      const day = dateText(order.orderDate);
      const trackingUrl = safeUrl(order.cargoTrackingUrl);
      const name = (line) => `${line.productName}${line.options ? ` (${line.options})` : ''} × ${line.quantity}`;
      return el('div', { class: 'sf-order' },
        el('div', { class: 'sf-order-head' },
          el('div', null,
            el('div', { class: 'sf-order-no' }, `Sipariş ${order.orderNumber}`),
            day ? el('div', { class: 'sf-muted' }, day) : null),
          el('span', { class: `sf-order-state${states.indexOf(order.state) >= 0 ? ` sf-order-${order.state}` : ''}` }, order.statusName)),
        order.cargoCompanyName || order.cargoTrackingNumber
          ? el('div', { class: 'sf-order-cargo' }, icon('truck'),
            el('div', { class: 'sf-order-cargo-info' },
              order.cargoCompanyName ? el('div', null, el('strong', null, order.cargoCompanyName)) : null,
              order.cargoTrackingNumber ? el('div', null, `Takip no: ${order.cargoTrackingNumber}`) : null,
              cargoTimeline(order.cargoTrack)))
          : null,
        orders.length === 1
          ? lines.map((line) => el('div', { class: 'sf-line' },
            image(line.imageUrl, 'sf-thumb'),
            el('div', { class: 'sf-line-info' },
              el('div', { class: 'sf-line-name' }, line.productName),
              el('div', { class: 'sf-muted' }, [line.options, `${line.quantity} adet`].filter(Boolean).join(' · ')))))
          : el('div', { class: 'sf-muted' }, lines.map(name).join(', ')),
        rest > 0 ? el('div', { class: 'sf-muted' }, `ve ${rest} ürün daha`) : null,
        trackingUrl
          ? el('div', { class: 'sf-actions' }, el('a', { class: 'sf-btn', href: trackingUrl, target: '_blank', rel: 'noopener noreferrer' }, icon('external'), 'Kargoyu takip et'))
          : null,
        order.cancelMode ? orderCancel(order) : null,
        order.canReturn ? orderReturn(order) : null);
    };
    return el('div', { class: 'sf-card' },
      el('div', { class: 'sf-card-title' }, icon('truck'), orders.length > 1 ? 'Son siparişleriniz' : 'Sipariş durumu'),
      orders.map(orderView));
  }

  /** Seçim kutusu. options: { value, label }. */
  function choiceSelect(placeholder, options, selected, onChange) {
    const select = el('select', { class: 'sf-select' },
      el('option', { value: '' }, placeholder),
      options.map((option) => el('option', { value: option.value }, option.label)));
    select.value = options.some((option) => option.value === selected) ? selected : '';
    select.addEventListener('change', () => onChange(select.value || null));
    return select;
  }

  /**
   * Ürünün fotoğrafları: en çok max tane; seçilen dosya tarayıcıda küçültülür ve talep gönderilene kadar burada kalır.
   * photos yerinde değiştirilir.
   */
  function photoPicker(photos, max, label) {
    const error = errorBox();
    const thumbs = el('div', { class: 'sf-return-photos' });
    const file = el('input', { type: 'file', accept: 'image/*', multiple: true, hidden: true });
    const add = el('button', { type: 'button', class: 'sf-btn sf-return-add', onclick: () => file.click() }, icon('camera'), 'Fotoğraf ekle');

    function show() {
      thumbs.replaceChildren(...photos.map((photo, index) => el('div', { class: 'sf-photo-thumb' },
        el('img', { src: photo, alt: `${index + 1}. fotoğraf` }),
        el('button', {
          type: 'button', class: 'sf-photo-remove', 'aria-label': 'Fotoğrafı kaldır', title: 'Fotoğrafı kaldır',
          onclick: () => { photos.splice(index, 1); show(); },
        }, icon('close')))));
      add.hidden = photos.length >= max;
      thumbs.append(add);
    }

    file.addEventListener('change', async () => {
      const files = Array.prototype.slice.call(file.files || []);
      // Aynı dosya yeniden seçilebilsin.
      file.value = '';
      error.hidden = true;
      for (const item of files) {
        if (photos.length >= max) break;
        try {
          photos.push(await readPhoto(item));
        } catch (e) {
          error.textContent = await rejectFile(item);
          error.hidden = false;
          if (state.blocked) break;
        }
      }
      show();
    });
    show();
    return el('div', { class: 'sf-field' }, el('span', null, label), thumbs, file, error);
  }

  /** Yazarken IBAN'ı dörderli gruplar; kopyalanan boşluklu / küçük harfli değer de kabul edilir. */
  function ibanInput(value, onChange) {
    const format = (text) => text.replace(/[^0-9a-z]/gi, '').toUpperCase().slice(0, 26).replace(/(.{4})(?=.)/g, '$1 ');
    const control = input('iban', format(value), { autocomplete: 'off', autocapitalize: 'characters', spellcheck: 'false', placeholder: 'TR00 0000 0000 0000 0000 0000 00', maxlength: 40 });
    control.addEventListener('input', () => {
      const atEnd = control.selectionStart === control.value.length;
      const text = format(control.value);
      // Ortadan düzeltirken imleç yerinde kalsın.
      if (atEnd) control.value = text;
      onChange(text.replace(/ /g, ''));
    });
    control.addEventListener('blur', () => { control.value = format(control.value); });
    return control;
  }

  /**
   * İade / değişim formu, aynı kartta iki adım: önce ürünler (adet, neden, fotoğraf), sonra ne istendiği (para iadesi, değişim,
   * hediye çeki…). Adımlar arasında girilenler korunur; talep yalnız ikinci adımdaki düğmeyle gider.
   */
  function returnFormCard(card) {
    const reasons = list(card.reasons);
    const actions = list(card.actions);
    const cargoCompanies = list(card.cargoCompanies);
    const choices = list(card.lines).map((line, index, all) => ({ line, isSelected: all.length === 1, quantity: 1, reasonCode: null, photos: [], variantId: null }));
    const request = { actionCode: actions.length === 1 ? actions[0].code : null, cargoId: null, note: '', iban: '', ibanOwner: '' };
    const variantsByLines = new Map();

    const selected = () => choices.filter((choice) => choice.isSelected);
    const action = () => actions.find((item) => item.code === request.actionCode) || null;
    const asksPhoto = (choice) => card.isPhotoEnabled
      && (reasons.length === 0 || reasons.some((reason) => reason.code === choice.reasonCode && reason.isPhotoAsked));
    const productName = (choice) => `${choice.line.productName}${choice.line.options ? ` (${choice.line.options})` : ''}`;

    const step = el('div', { class: 'sf-muted' });
    const content = el('div', { class: 'sf-form' });
    const error = errorBox();
    const buttons = el('div', { class: 'sf-actions' });
    const view = el('form', { class: 'sf-card sf-form', novalidate: true },
      el('div', { class: 'sf-card-title' }, icon('receipt'), card.title || 'İade / değişim'), step, content, error, buttons);
    let next = null;
    view.addEventListener('submit', (e) => {
      e.preventDefault();
      if (!state.busy && next) next();
    });

    function fail(text, control) {
      error.textContent = text;
      error.hidden = false;
      if (control && typeof control.focus === 'function') control.focus();
    }

    /** Adım değişince kartın başı görünsün; ilk çizimde kaydırmayı mesaj listesi yapar. */
    function showStep(number, nodes, controls, onNext) {
      next = onNext;
      error.hidden = true;
      step.textContent = `${card.orderNumber} numaralı sipariş · Adım ${number} / 2: ${number === 1 ? 'ürün ve neden' : 'talebiniz'}`;
      content.replaceChildren(...nodes.filter(Boolean));
      buttons.replaceChildren(...controls);
      const message = view.closest('.sf-msg');
      if (message) ui.messages.scrollTop = Math.min(ui.messages.scrollTop, Math.max(0, message.offsetTop - 12));
    }

    function productView(choice) {
      const { line } = choice;
      const photos = el('div');
      const showPhotos = () => {
        photos.replaceChildren(...(asksPhoto(choice) ? [photoPicker(choice.photos, card.maxPhotosPerLine, card.isPhotoRequired ? 'Ürünün fotoğrafı' : 'Ürünün fotoğrafı (isteğe bağlı)')] : []));
        photos.hidden = !photos.childElementCount;
      };
      choice.control = reasons.length
        ? choiceSelect('Neden seçin', reasons.map((option) => ({ value: option.code, label: option.name })), choice.reasonCode, (value) => {
          choice.reasonCode = value;
          showPhotos();
        })
        : null;
      const detail = el('div', { class: 'sf-form sf-return-detail' },
        line.maxQuantity > 1 ? quantityField(choice) : null,
        choice.control ? field('Neden', choice.control) : null,
        photos);
      const hasDetail = line.maxQuantity > 1 || reasons.length > 0 || card.isPhotoEnabled;
      const check = el('input', { type: 'checkbox', checked: choice.isSelected });
      const item = el('div', { class: 'sf-return-item' },
        el('label', { class: 'sf-return-head' }, check,
          image(line.imageUrl, 'sf-thumb'),
          el('div', { class: 'sf-line-info' },
            el('div', { class: 'sf-line-name' }, line.productName),
            line.options ? el('div', { class: 'sf-muted' }, line.options) : null)),
        detail);

      function showDetail() {
        item.classList.toggle('sf-return-selected', choice.isSelected);
        detail.hidden = !choice.isSelected || !hasDetail;
      }

      check.addEventListener('change', () => {
        choice.isSelected = check.checked;
        showDetail();
      });
      showPhotos();
      showDetail();
      return item;
    }

    function quantityField(choice) {
      const label = el('span', { class: 'sf-qty' });
      const change = (by) => {
        choice.quantity = Math.min(choice.line.maxQuantity, Math.max(1, choice.quantity + by));
        label.textContent = `${choice.quantity} adet`;
        less.disabled = choice.quantity <= 1;
        more.disabled = choice.quantity >= choice.line.maxQuantity;
      };
      const less = el('button', { type: 'button', 'aria-label': 'Adedi azalt', onclick: () => change(-1) }, '−');
      const more = el('button', { type: 'button', 'aria-label': 'Adedi artır', onclick: () => change(1) }, '+');
      change(0);
      return el('div', { class: 'sf-return-quantity' }, el('span', { class: 'sf-muted' }, 'Kaç adet?'), el('div', { class: 'sf-stepper' }, less, label, more));
    }

    const submitButton = (label) => el('button', { type: 'submit', class: 'sf-btn sf-btn-primary' }, label);

    function showProducts() {
      showStep(1,
        [
          el('div', null, choices.length > 1 ? 'Hangi ürün için talep açmak istiyorsunuz?' : 'Talep açacağınız ürün:'),
          el('div', { class: 'sf-options' }, choices.map(productView)),
        ],
        [submitButton('Devam')],
        () => {
          if (selected().length === 0) return fail('Lütfen en az bir ürün seçin.');
          const noReason = reasons.length ? selected().find((choice) => !choice.reasonCode) : null;
          if (noReason) return fail(`"${productName(noReason)}" için neden seçin.`, noReason.control);
          const noPhoto = card.isPhotoRequired ? selected().find((choice) => asksPhoto(choice) && choice.photos.length === 0) : null;
          if (noPhoto) return fail(`"${productName(noPhoto)}" için en az bir fotoğraf ekleyin.`);
          return showRequest();
        });
    }

    /** Seçilen ürünlerin yerine istenebilecekler; aynı ürünler için bir kez istenir. */
    function loadVariants(lineIds) {
      const key = lineIds.join('|');
      if (!variantsByLines.has(key)) {
        const loading = call('return-variants', { orderNumber: card.orderNumber, lineIds }).then((data) => list(data && data.lines));
        loading.catch(() => variantsByLines.delete(key));
        variantsByLines.set(key, loading);
      }
      return variantsByLines.get(key);
    }

    async function showVariants(container) {
      const lines = selected();
      container.replaceChildren(el('div', { class: 'sf-muted' }, 'Beden ve renkler yükleniyor…'));
      try {
        const options = await loadVariants(lines.map((choice) => choice.line.lineId));
        // Beklerken işlem değiştirildi ya da kart eskidi.
        if (!container.isConnected || view.classList.contains('sf-stale')) return;
        container.replaceChildren(...lines.map((choice) => {
          const found = options.find((item) => item.lineId === choice.line.lineId);
          const variants = list(found && found.variants).filter((variant) => variant.maxQuantity >= choice.quantity);
          if (!variants.some((variant) => variant.variantId === choice.variantId)) choice.variantId = null;
          if (variants.length === 0) {
            return el('div', { class: 'sf-notice' }, `"${productName(choice)}" için gönderilebilecek başka seçenek kalmadı; başka bir işlem seçebilirsiniz.`);
          }
          choice.control = choiceSelect('Yeni beden / renk seçin', variants.map((variant) => ({
            value: variant.variantId, label: variant.isSame ? `${variant.name} (aynı ürünün yenisi)` : variant.name,
          })), choice.variantId, (value) => { choice.variantId = value; });
          return field(`${productName(choice)} yerine`, choice.control);
        }));
      } catch (e) {
        if (!container.isConnected) return;
        container.replaceChildren(
          el('div', { class: 'sf-error', role: 'alert' }, e.message),
          el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: () => showVariants(container) }, 'Yeniden dene'));
      }
    }

    function showRequest() {
      const details = el('div', { class: 'sf-form' });
      let iban = null;
      let owner = null;

      function showDetails() {
        const current = action();
        iban = null;
        owner = null;
        details.hidden = !current || !(current.needsIban || current.needsVariant);
        details.replaceChildren();
        if (!current) return;
        if (current.needsIban) {
          iban = ibanInput(request.iban, (value) => { request.iban = value; });
          owner = input('ibanOwner', request.ibanOwner, { autocomplete: 'name', maxlength: 200 });
          owner.addEventListener('input', () => { request.ibanOwner = owner.value; });
          details.append(field('IBAN', iban), field('Hesap sahibinin adı soyadı', owner));
        }
        if (current.needsVariant) {
          const container = el('div', { class: 'sf-form' });
          details.append(container);
          showVariants(container);
        }
      }

      const group = optionGroup('Ne istersiniz?', 'returnAction', actions.map((item) => ({
        value: item.code, name: item.name, description: item.note, checked: item.code === request.actionCode,
      })));
      group.addEventListener('change', (e) => {
        request.actionCode = e.target.value;
        error.hidden = true;
        showDetails();
      });

      const cargo = cargoCompanies.length > 1
        ? choiceSelect('Kargo firması seçin', cargoCompanies.map((item) => ({ value: item.id, label: item.name })), request.cargoId, (value) => { request.cargoId = value; })
        : null;
      const note = el('textarea', { class: 'sf-input', rows: 2, maxlength: 500 });
      note.value = request.note;
      note.addEventListener('input', () => { request.note = note.value; });
      const instructions = Array.isArray(card.instructions) ? card.instructions.filter(Boolean) : [];

      showStep(2,
        [
          actions.length ? el('div', null, 'Ne istersiniz?') : null,
          actions.length ? group : null,
          details,
          cargo ? field('Paketi hangi kargoyla göndereceksiniz?', cargo) : null,
          field('Açıklama (isteğe bağlı)', note),
          instructions.length
            ? el('details', { class: 'sf-more' }, el('summary', null, 'İade koşulları'),
              el('ul', { class: 'sf-return-rules' }, instructions.map((text) => el('li', null, text))))
            : null,
          privacyNotice(),
        ],
        [el('button', { type: 'button', class: 'sf-btn', onclick: showProducts }, 'Geri'), submitButton('Talebi gönder')],
        () => {
          const current = action();
          if (actions.length && !current) return fail('Lütfen ne istediğinizi seçin.');
          if (current && current.needsIban) {
            if (!IBAN_PATTERN.test(request.iban)) return fail('IBAN, TR ile başlayan 26 haneli numara olmalı.', iban);
            if (!request.ibanOwner.trim()) return fail('Hesap sahibinin adını soyadını yazın.', owner);
          }
          const noVariant = current && current.needsVariant ? selected().find((choice) => !choice.variantId) : null;
          if (noVariant) return fail(`"${productName(noVariant)}" yerine ne istediğinizi seçin.`, noVariant.control);
          if (cargo && !request.cargoId) return fail('Lütfen kargo firması seçin.', cargo);
          if (!checkPrivacyConsent(view, error)) return;
          return send(current);
        });
      showDetails();
    }

    function send(current) {
      runAction('create_return', {
        orderNumber: card.orderNumber,
        return: {
          lines: selected().map((choice) => ({
            lineId: choice.line.lineId,
            quantity: choice.quantity,
            reasonCode: choice.reasonCode,
            variantId: current && current.needsVariant ? choice.variantId : null,
            // Nedeni sonradan değişen ürünün fotoğrafı istenmiyorsa gönderilmez.
            photos: asksPhoto(choice) ? choice.photos.map((photo) => photo.slice(PHOTO_PREFIX.length)) : [],
          })),
          actionCode: current ? current.code : null,
          cargoId: request.cargoId,
          note: request.note.trim() || null,
          iban: current && current.needsIban ? request.iban : null,
          ibanOwner: current && current.needsIban ? request.ibanOwner.trim() : null,
        },
      }, error);
    }

    showProducts();
    return view;
  }

  /** Açılan talep: numarası, paketin nasıl gönderileceği ve son günü. */
  function returnResultCard(card) {
    const company = card.cargoCompanyName || 'kargo';
    const day = dateText(card.validUntil);
    const shipment = card.cargoReference
      ? [`Paketi ${company} şubesine bu kargo numarasıyla teslim edin:`, card.cargoReference]
      : card.cargoCustomerNo
        ? [`Paketi ${company} şubesine firma kodumuzla teslim edin${card.cargoAccountTitle ? ` (${card.cargoAccountTitle})` : ''}:`, card.cargoCustomerNo]
        : null;
    return el('div', { class: 'sf-card' },
      el('div', { class: 'sf-card-title' }, icon('check'), card.isApproved ? 'Talebiniz onaylandı' : 'Talebiniz alındı'),
      copyRow('Talep numaranız', card.claimNumber),
      el('div', null,
        card.actionName ? el('div', null, el('strong', null, card.actionName)) : null,
        list(card.lines).map((line) => el('div', { class: 'sf-muted' }, `${line.productName}${line.options ? ` (${line.options})` : ''} × ${line.quantity}`))),
      shipment ? copyRow(shipment[0], shipment[1]) : null,
      el('div', { class: 'sf-order-cargo' }, icon('truck'),
        el('div', null,
          shipment ? el('div', null, 'Şubede iade gönderisi olduğunu söyleyin.') : null,
          day ? el('div', null, 'Paketi en geç ', el('strong', null, day), ' gününe kadar kargoya verin.') : null)));
  }

  /**
   * Asistanın çözemediği konuyu yetkiliye bildirme kartı: önce onay ister, bildirilince (isSent) onayı gösterir. Soru yalnız son
   * cevapta durur (sf-stale gizler); ziyaretçi "evet" yazarak da onaylayabilir.
   */
  function operatorRequestCard(card) {
    const reason = card.reason ? el('div', { class: 'sf-notice' }, card.reason) : null;
    if (card.isSent) {
      return el('div', { class: 'sf-card' },
        el('div', { class: 'sf-card-title' }, icon('check'), 'Yetkiliye bildirildi'),
        reason,
        el('div', { class: 'sf-muted' }, 'Yetkilinin cevabı bu sohbete yazılacak. Sayfadan ayrılsanız da sohbeti yeniden açınca görürsünüz.'));
    }
    const error = errorBox();
    const view = el('div', { class: 'sf-card sf-operator-ask', 'data-stateful': '' },
      el('div', { class: 'sf-card-title' }, icon('bell'), 'Yetkiliye bildireyim mi?'),
      reason,
      el('div', { class: 'sf-muted' }, `${hasProducts() ? 'Mağazanın yetkilisine' : 'Yetkilimize'} haber verilir, cevabını bu sohbete yazar.${card.isPhoneRequired ? ' Size ulaşabilmesi için önce adınızı ve telefonunuzu soracağız.' : ''}`),
      error,
      el('div', { class: 'sf-actions' },
        el('button', { type: 'button', class: 'sf-btn', onclick: () => view.remove() }, 'Hayır'),
        el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => runAction('request_operator', {}, error) }, 'Evet, bildir')));
    return view;
  }

  /**
   * Talep formu (teklif, demo, görüşme) ve gönderilen talebin onayı. Ziyaretçi soru sorup forma dönebilsin diye eski mesajda da
   * açık kalır; yeni form ya da onay gelince önceki form kalkar, aynı talep iki kez gönderilmez.
   */
  function leadFormCard(card) {
    ui.messages.querySelectorAll('.sf-lead-form').forEach((form) => form.classList.add('sf-stale'));
    const topic = card.topic ? el('div', { class: 'sf-notice' }, card.topic) : null;
    if (card.isSent) {
      return el('div', { class: 'sf-card' },
        el('div', { class: 'sf-card-title' }, icon('check'), 'Talebiniz alındı'),
        topic,
        el('div', { class: 'sf-muted' }, `Size ${card.maskedPhone ? `${card.maskedPhone} numarasından` : 'verdiğiniz numaradan'} ulaşacağız.`));
    }

    const form = formCard({
      title: 'Size ulaşalım',
      icon: 'user',
      intro: card.maskedPhone
        ? `Bilgilerinizi bırakın, size ${card.maskedPhone} numarasından ulaşalım.`
        : 'Bilgilerinizi bırakın, ekibimiz size ulaşsın.',
      body: () => [
        topic,
        field('Ad Soyad', input('fullName', card.fullName, { autocomplete: 'name', maxlength: 200 })),
        alertPhoneField(card),
        field('E-posta (isteğe bağlı)', input('email', '', { type: 'email', inputmode: 'email', autocomplete: 'email', maxlength: 150 })),
        field('Açıklama (isteğe bağlı)', el('textarea', { class: 'sf-input', name: 'message', rows: 2, maxlength: 1000 })),
        field('Size uygun zaman (isteğe bağlı)', input('preferredTime', '', { placeholder: 'Örn. hafta içi öğleden sonra', maxlength: 100 })),
        privacyNotice(),
      ],
      required: [
        { name: 'fullName', label: 'Ad Soyad' },
        card.maskedPhone ? null : { name: 'phone', label: 'Cep telefonu' },
      ].filter(Boolean),
      submitLabel: 'Talebi gönder',
      action: 'create_lead',
      payload: (v) => ({
        phone: v.phone || null,
        lead: { fullName: v.fullName, email: v.email || null, message: v.message || null, preferredTime: v.preferredTime || null, topic: card.topic || null },
      }),
    });
    form.classList.add('sf-lead-form');
    return form;
  }

  /** Panoya yazar; tarayıcı izin vermezse seçili metni kopyalar. Kopyalanamadıysa false. */
  async function copyText(text) {
    try {
      await navigator.clipboard.writeText(text);
      return true;
    } catch (e) {
      const area = el('textarea', { readonly: '', class: 'sf-copy-area', 'aria-hidden': 'true' });
      area.value = text;
      ui.root.append(area);
      area.select();
      const copied = document.execCommand('copy');
      area.remove();
      return copied;
    }
  }

  /** Kopyalanacak kod: yanındaki düğme panoya yazar, yazamazsa kodu seçtirir. */
  function copyBox(code) {
    const button = el('button', { type: 'button', class: 'sf-btn sf-btn-link' }, 'Kopyala');
    button.addEventListener('click', async () => {
      button.textContent = await copyText(code) ? 'Kopyalandı' : 'Seçip kopyalayın';
      setTimeout(() => { button.textContent = 'Kopyala'; }, 2500);
    });
    return el('div', { class: 'sf-coupon-code' }, el('strong', null, code), button);
  }

  const copyRow = (label, code) => el('div', { class: 'sf-field' }, el('span', null, label), copyBox(code));

  /** Mağazanın verdiği kupon: kodu kopyalanır. */
  function couponCard(card) {
    const rules = [
      card.minOrderAmount > 0 ? `${money(card.minOrderAmount, 'TRY')} ve üzeri alışverişte` : null,
      card.endDate ? `son gün ${dateText(card.endDate)}` : null,
    ].filter(Boolean).join(' · ');
    return el('div', { class: 'sf-card' },
      el('div', { class: 'sf-card-title' }, icon('tag'), `Size özel ${card.discountText}`),
      copyBox(card.code),
      rules ? el('div', { class: 'sf-muted' }, `${rules.charAt(0).toLocaleUpperCase('tr')}${rules.slice(1)}.`) : null,
      el('div', { class: 'sf-muted' }, canOrder()
        ? 'Siparişinizi buradan verirseniz indirim kendiliğinden düşülür; siteden verirseniz kodu ödeme adımında girin.'
        : 'Kodu sitede ödeme adımında girin.'));
  }

  /** Seçim kutusunu doldurur; seçili değer listede varsa (harf farkı önemsiz) korunur. */
  function fillSelect(select, placeholder, names, selected) {
    const key = (value) => String(value || '').trim().toLocaleLowerCase('tr');
    const match = names.find((name) => key(name) === key(selected)) || '';
    select.textContent = '';
    select.append(el('option', { value: '' }, placeholder), ...names.map((name) => el('option', { value: name }, name)));
    select.value = match;
  }

  /**
   * İl → ilçe → mahalle seçimi ve posta kodu. İlçe ve mahalleler sunucudan gelir, mahalle seçilince posta kodu dolar.
   * Liste alınamazsa ilçe elle yazılır ve mahalle sorulmaz; sipariş bu yüzden yarım kalmaz.
   */
  function addressLocation(card, onQuarterChange) {
    const select = (name, attrs) => el('select', Object.assign({ class: 'sf-select', name }, attrs));
    const city = select('city', { autocomplete: 'address-level1' });
    const district = select('district', { autocomplete: 'address-level2', disabled: true });
    const quarter = select('quarter', { disabled: true });
    const zip = input('zipCode', card.zipCode, { inputmode: 'numeric', autocomplete: 'postal-code', maxlength: 10 });
    const quarterField = field('Mahalle', quarter);
    let quarters = [];
    let autoZip = '';
    let turn = 0;
    let manual = false;

    fillSelect(city, 'İl seçin', CITIES, card.city);
    // Kayıtlı seçim liste gelmeden de görünür (geçmişteki kart için liste istenmez).
    fillSelect(district, 'Önce il seçin', card.district ? [card.district] : [], card.district);
    fillSelect(quarter, 'Önce ilçe seçin', card.quarter ? [card.quarter] : [], card.quarter);

    const isStale = () => !!city.closest('.sf-stale');
    const postalCode = () => (quarters.find((item) => item.name === quarter.value) || {}).postalCode || '';

    /** Posta kodunu müşteri elle değiştirmediyse seçilen mahalleninki olur. */
    function syncZip() {
      if (!zip.value || zip.value === autoZip) zip.value = postalCode();
      autoZip = postalCode();
      onQuarterChange(quarter.value === QUARTER_NOT_LISTED);
    }

    function addNotListed() {
      quarter.append(el('option', { value: QUARTER_NOT_LISTED }, 'Mahallem listede yok'));
    }

    function useManualDistrict(value) {
      manual = true;
      district.replaceWith(input('district', value, { autocomplete: 'address-level2', maxlength: 100 }));
      addNotListed();
      quarter.value = QUARTER_NOT_LISTED;
      quarterField.hidden = true;
      onQuarterChange(true);
    }

    /** Listeyi ister; bu arada başka seçim yapıldıysa ya da kart eskidiyse null döner, alınamazsa boş liste. */
    async function load(districtName) {
      const current = ++turn;
      let options = [];
      try { options = await loadAddressOptions(city.value, districtName); } catch (e) { options = []; }
      return current === turn && !isStale() ? options : null;
    }

    async function showQuarters(selected) {
      quarters = [];
      quarter.disabled = true;
      fillSelect(quarter, district.value ? 'Yükleniyor…' : 'Önce ilçe seçin', []);
      syncZip();
      if (!district.value) { turn++; return; }

      const options = await load(district.value);
      if (!options) return;
      quarters = options;
      fillSelect(quarter, 'Mahalle seçin', quarters.map((item) => item.name), selected);
      addNotListed();
      if (!quarters.length) quarter.value = QUARTER_NOT_LISTED;
      quarter.disabled = false;
      syncZip();
    }

    async function showDistricts(selected, selectedQuarter) {
      if (manual) return;
      district.disabled = true;
      fillSelect(district, city.value ? 'Yükleniyor…' : 'Önce il seçin', []);
      showQuarters();
      if (!city.value) return;

      const options = await load(null);
      if (!options) return;
      if (!options.length) { useManualDistrict(selected); return; }
      fillSelect(district, 'İlçe seçin', options.map((item) => item.name), selected);
      district.disabled = false;
      await showQuarters(selectedQuarter);
    }

    city.addEventListener('change', () => showDistricts());
    district.addEventListener('change', () => showQuarters());
    quarter.addEventListener('change', syncZip);
    if (city.value) setTimeout(() => { if (city.isConnected && !isStale()) showDistricts(card.district, card.quarter); }, 0);

    return {
      fields: [el('div', { class: 'sf-grid-2' }, field('İl', city), field('İlçe', district)), quarterField],
      zipField: field('Posta kodu (isteğe bağlı)', zip),
    };
  }

  function addressFormCard(card) {
    const address = el('textarea', { class: 'sf-input', name: 'address', rows: 3, maxlength: 500, autocomplete: 'street-address' }, card.address || '');
    const setHint = (withQuarter) => { address.placeholder = `${withQuarter ? 'Mahalle, cadde' : 'Cadde'} / sokak, bina ve daire no`; };
    setHint(false);
    const location = addressLocation(card, setHint);

    return formCard({
      title: 'Teslimat adresi',
      icon: 'pin',
      body: () => [
        el('div', { class: 'sf-grid-2' },
          field('Alıcı adı', input('recipientFirstName', card.recipientFirstName, { autocomplete: 'given-name', maxlength: 100 })),
          field('Alıcı soyadı', input('recipientLastName', card.recipientLastName, { autocomplete: 'family-name', maxlength: 100 }))),
        field('Alıcı telefonu', input('phone', card.phone, { type: 'tel', inputmode: 'tel', autocomplete: 'tel', placeholder: '05XX XXX XX XX', maxlength: 20 })),
        location.fields,
        field('Adres', address),
        location.zipField,
      ],
      required: [
        { name: 'recipientFirstName', label: 'Alıcı adı' },
        { name: 'recipientLastName', label: 'Alıcı soyadı' },
        { name: 'phone', label: 'Alıcı telefonu' },
        { name: 'city', label: 'İl', message: 'İl seçin.' },
        { name: 'district', label: 'İlçe', message: 'İlçe seçin.' },
        { name: 'quarter', label: 'Mahalle', message: 'Mahalle seçin.' },
        { name: 'address', label: 'Adres' },
      ],
      submitLabel: 'Adresi kaydet',
      action: 'save_address',
      payload: (v) => ({
        address: {
          recipientFirstName: v.recipientFirstName,
          recipientLastName: v.recipientLastName,
          phone: v.phone,
          city: v.city,
          district: v.district,
          quarter: v.quarter === QUARTER_NOT_LISTED ? null : v.quarter,
          address: v.address,
          zipCode: v.zipCode || null,
        },
      }),
    });
  }

  /** Tek seçimli liste (ödeme yöntemi, kayıtlı adres). items: value, name, description, checked. */
  function optionGroup(label, name, items) {
    const group = el('div', { class: 'sf-options', role: 'radiogroup', 'aria-label': label });
    items.forEach((item) => {
      const radio = el('input', { type: 'radio', name, value: item.value, checked: item.checked });
      const option = el('label', { class: `sf-option${item.checked ? ' sf-option-selected' : ''}` },
        radio,
        el('div', null,
          el('div', { class: 'sf-option-name' }, item.name),
          item.description
            ? el('div', { class: item.description.indexOf('\n') >= 0 ? 'sf-muted sf-pre' : 'sf-muted' }, item.description)
            : null));
      radio.addEventListener('change', () => {
        group.querySelectorAll('.sf-option').forEach((other) => other.classList.toggle('sf-option-selected', other === option));
      });
      group.append(option);
    });
    return group;
  }

  /** Sitede kayıtlı ziyaretçiye: kayıtlı adresi kullanılsın mı, yeni adres mi girilsin. Tek adres seçili gelir. */
  function savedAddressesCard(card) {
    const options = list(card.options);
    const selectedId = card.selectedId || (options.length === 1 ? options[0].id : null);
    return formCard({
      title: options.length === 1 ? 'Kayıtlı adresiniz' : 'Kayıtlı adresleriniz',
      icon: 'pin',
      body: () => optionGroup('Kayıtlı adresler', 'savedAddressId', options.map((option) => ({
        value: option.id, name: option.title, description: option.description, checked: option.id === selectedId,
      }))),
      required: [{ name: 'savedAddressId', message: 'Lütfen bir adres seçin ya da yeni adres girin.' }],
      submitLabel: 'Bu adrese gönder',
      action: 'use_saved_address',
      payload: (v) => ({ savedAddressId: v.savedAddressId }),
      secondary: (error) => el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: () => runAction('new_address', {}, error) }, 'Yeni adres gir'),
    });
  }

  function paymentOptionsCard(card) {
    const options = list(card.options);
    return formCard({
      title: 'Ödeme yöntemi',
      icon: 'wallet',
      body: () => [
        optionGroup('Ödeme yöntemi', 'paymentMethodCode', options.map((option) => ({
          value: option.code, name: option.name, description: option.description, checked: option.code === card.selectedCode,
        }))),
        // Sepet tutarı kapıda ödemenin üst limitini aşıyorsa neden sunulmadığı.
        card.notice ? el('div', { class: 'sf-notice' }, card.notice) : null,
      ],
      required: [{ name: 'paymentMethodCode', message: 'Lütfen bir ödeme yöntemi seçin.' }],
      submitLabel: 'Devam',
      action: 'select_payment',
      payload: (v) => ({ paymentMethodCode: v.paymentMethodCode }),
    });
  }

  /** Stok kontrolünde sepette değişenler (tükenen ürün, düşen adet, yeni fiyat); değişiklik yoksa null. */
  function cartChanges(card) {
    const changes = Array.isArray(card.changes) ? card.changes.filter(Boolean) : [];
    if (changes.length === 0) return null;
    return el('div', { class: 'sf-changes' }, icon('alert'),
      el('div', null, el('strong', null, 'Sepetiniz güncellendi'), changes.map((change) => el('div', null, change))));
  }

  /** Stoğun siteden okunduğu saat ve onayda yeniden bakılacağı; eski kartlarda bilgi yoktur. */
  function stockCheck(card) {
    if (!card.stockCheckedDate) return null;
    return el('div', { class: 'sf-stock' }, icon('check'),
      el('div', null,
        el('strong', null, `Stok kontrol edildi (${timeLabel(messageDate(card.stockCheckedDate))}): ürünler stokta`),
        el('div', { class: 'sf-muted sf-stock-hint' }, 'Onayladığınızda stok bir kez daha kontrol edilir; tükenen ürün varsa sipariş verilmez.')));
  }

  /** Sipariş özeti: stok kontrolü, düzenleme düğmeleri ve "Siparişi onayla" (özetin anahtarıyla). */
  function orderSummaryCard(card) {
    const section = (title, action, error, ...content) => el('div', { class: 'sf-section' },
      el('div', { class: 'sf-section-head' },
        el('span', { class: 'sf-section-title' }, title),
        el('button', { type: 'button', class: 'sf-btn sf-btn-link sf-edit', onclick: () => runAction(action, {}, error) }, 'Düzenle')),
      content);

    return formCard({
      title: 'Sipariş özeti',
      icon: 'receipt',
      body: (error) => [
        cartChanges(card),
        list(card.lines).map((line) => el('div', { class: 'sf-row' },
          el('span', null, `${line.productName}${line.variantLabel ? ` (${line.variantLabel})` : ''} × ${line.quantity}`),
          el('span', { class: 'sf-nowrap' }, money(line.lineTotal, card.currencyCode)))),
        el('div', { class: 'sf-row sf-muted' }, el('span', null, `Ürünler (${card.itemCount} adet)`), el('span', { class: 'sf-nowrap' }, money(card.productTotal, card.currencyCode))),
        card.discountTotal > 0 ? el('div', { class: 'sf-row sf-muted' }, el('span', null, `Kupon (${card.couponCode})`), el('span', { class: 'sf-nowrap' }, `-${money(card.discountTotal, card.currencyCode)}`)) : null,
        // Kargo ücreti girilmemiş mağazada satır yok; ücretsiz kargo sınırı aşıldıysa 0 gelir
        card.shippingFee != null ? el('div', { class: 'sf-row sf-muted' }, el('span', null, 'Kargo'), el('span', { class: 'sf-nowrap' }, card.shippingFee > 0 ? money(card.shippingFee, card.currencyCode) : 'Ücretsiz')) : null,
        card.paymentFee > 0 ? el('div', { class: 'sf-row sf-muted' }, el('span', null, 'Kapıda ödeme ücreti'), el('span', { class: 'sf-nowrap' }, money(card.paymentFee, card.currencyCode))) : null,
        el('div', { class: 'sf-total' }, el('span', null, 'Toplam'), el('span', null, money(card.grandTotal, card.currencyCode))),
        section('İletişim', 'edit_customer', error,
          el('div', null, card.customerName),
          el('div', { class: 'sf-muted' }, [card.phone, card.email].filter(Boolean).join(' · '))),
        section('Teslimat adresi', 'edit_address', error, el('div', null, card.shippingAddress)),
        section('Ödeme', 'edit_payment', error, el('div', null, card.paymentMethodName)),
        card.couponNote ? el('div', { class: 'sf-notice' }, card.couponNote) : null,
        card.notice ? el('div', { class: 'sf-notice' }, card.notice) : null,
        field('Sipariş notu (isteğe bağlı)', el('textarea', { class: 'sf-input', name: 'note', rows: 2, maxlength: 500 })),
        stockCheck(card),
      ],
      submitLabel: 'Siparişi onayla',
      action: 'confirm_order',
      payload: (v) => ({ confirmationKey: card.confirmationKey, note: v.note || null }),
    });
  }

  /** Kartla ödeme: sitenin ödeme sayfası kendiliğinden açılır; ziyaretçi sohbete dönerse buradan yeniden geçer. */
  function siteCheckoutCard(card) {
    const error = errorBox();
    return el('div', { class: 'sf-card' },
      el('div', { class: 'sf-card-title' }, icon('wallet'), 'Kartla ödeme'),
      cartChanges(card),
      list(card.lines).map((line) => el('div', { class: 'sf-row' },
        el('span', null, `${line.productName}${line.variantLabel ? ` (${line.variantLabel})` : ''} × ${line.quantity}`),
        el('span', { class: 'sf-nowrap' }, money(line.lineTotal, card.currencyCode)))),
      el('div', { class: 'sf-total' }, el('span', null, `Toplam (${card.itemCount} adet)`), el('span', null, money(card.total, card.currencyCode))),
      card.couponCode ? el('div', { class: 'sf-notice' }, `Kupon kodunuz: ${card.couponCode}. İndirim için ödeme sayfasında girin.`) : null,
      el('div', { class: 'sf-muted' }, 'Siparişinizi sitenin ödeme sayfasında tamamlarsınız. Kart bilgileriniz sohbette istenmez.'),
      error,
      el('div', { class: 'sf-actions' },
        el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => startSiteCheckout(card, error) }, 'Ödemeye geç'),
        el('button', { type: 'button', class: 'sf-btn sf-btn-link', onclick: () => runAction('edit_payment', {}, error) }, 'Ödeme yöntemini değiştir')));
  }

  /** Sipariş sonucunun görünümü (status → başlık, simge, renk); tanınmayan durum "oluşturulamadı" sayılır. */
  const ORDER_RESULTS = {
    sent: { title: 'Siparişiniz alındı', icon: 'check', tone: 'sent' },
    pending: { title: 'Siparişiniz işleniyor', icon: 'clock', tone: 'pending' },
    failed: { title: 'Sipariş oluşturulamadı', icon: 'alert', tone: 'failed' },
  };

  function orderResultCard(card) {
    const result = ORDER_RESULTS[card.status] || ORDER_RESULTS.failed;
    const failed = result.tone === 'failed';
    const error = errorBox();
    return el('div', { class: `sf-card sf-result-${result.tone}` },
      el('div', { class: 'sf-result-head' },
        el('div', { class: 'sf-result-icon' }, icon(result.icon)),
        el('div', { class: 'sf-card-title' }, result.title)),
      card.orderNumber ? el('div', { class: 'sf-row' }, el('span', { class: 'sf-muted' }, 'Sipariş no'), el('strong', null, card.orderNumber)) : null,
      el('div', { class: 'sf-row' }, el('span', { class: 'sf-muted' }, 'Toplam'), el('strong', null, money(card.grandTotal, card.currencyCode))),
      card.paymentMethodName ? el('div', { class: 'sf-row' }, el('span', { class: 'sf-muted' }, 'Ödeme'), el('span', null, card.paymentMethodName)) : null,
      card.bankTransferInfo ? el('div', { class: 'sf-pre' }, card.bankTransferInfo) : null,
      card.message ? el('div', { class: 'sf-muted' }, card.message) : null,
      failed ? error : null,
      failed ? el('div', { class: 'sf-actions' },
        el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => runAction('start_checkout', {}, error) }, 'Tekrar dene')) : null);
  }

  /** Asistanın yönlendirdiği sayfa (sipariş takip, iade koşulları vb.). */
  function linkCard(card) {
    const href = safeUrl(card.url);
    const onclick = (e) => {
      trackClick('assistant', { url: card.url });
      if (card.isPopup) openPage(e, href, card.label);
    };
    return el('div', { class: 'sf-actions' },
      href ? el('a', { class: 'sf-btn sf-btn-primary', href: tagLink(href), target: '_blank', rel: 'noopener', onclick }, card.label, card.isPopup ? null : icon('external')) : null);
  }

  /** Sohbette detayı açıkken yazılan ürün; ziyaretçinin sitede bulunduğu sayfanın ürünü (isPage) ona gösterilmez. */
  function viewedProductCard(card) {
    if (card.isPage) return null;
    return el('div', { class: 'sf-viewed', title: card.name },
      image(card.imageUrl, 'sf-viewed-img'),
      el('span', { class: 'sf-viewed-name' }, card.name));
  }

  /**
   * Ziyaretçinin gönderdiği fotoğraf. Adres sunucudan gelir (http/https) ya da gönderim sürerken tarayıcıdaki kopyadır
   * (JPEG data adresi); fotoğraf saklanamadıysa yalnız etiket görünür.
   */
  function photoCard(card) {
    const draft = typeof card.imageUrl === 'string' && card.imageUrl.indexOf(PHOTO_PREFIX) === 0;
    const src = draft ? card.imageUrl : safeUrl(card.imageUrl);
    if (!src) return el('div', { class: 'sf-photo-missing' }, icon('image'), 'Fotoğraf');
    const picture = el('img', { src, alt: 'Gönderilen fotoğraf', loading: 'lazy' });
    return draft
      ? el('div', { class: 'sf-photo' }, picture)
      : el('a', { class: 'sf-photo', href: src, target: '_blank', rel: 'noopener noreferrer', title: 'Fotoğrafı aç' }, picture);
  }

  const sizeLabel = (bytes) => (bytes >= 1048576 ? `${(bytes / 1048576).toFixed(1).replace('.', ',')} MB` : `${Math.max(1, Math.round(bytes / 1024))} KB`);

  /** Temsilcinin gönderdiği dosya ya da ziyaretçinin PDF'i: fotoğraf ve video sohbette, belge yeni sekmede açılır. */
  function attachmentCard(card) {
    const href = safeUrl(card.url);
    if (!href) return el('div', { class: 'sf-photo-missing' }, icon('file'), card.fileName || 'Dosya');
    if (card.kind === 'image') {
      return el('a', { class: 'sf-photo', href, target: '_blank', rel: 'noopener noreferrer', title: 'Fotoğrafı aç' },
        el('img', { src: href, alt: card.fileName || 'Gönderilen fotoğraf', loading: 'lazy' }));
    }
    if (card.kind === 'video') return el('video', { class: 'sf-video', src: href, controls: true, playsinline: true, preload: 'metadata', 'aria-label': card.fileName || 'Video' });
    return el('a', { class: 'sf-file', href, target: '_blank', rel: 'noopener noreferrer', title: card.fileName }, icon('file'),
      el('div', { class: 'sf-file-text' },
        el('div', { class: 'sf-file-name' }, card.fileName || 'Belge'),
        card.size ? el('div', { class: 'sf-file-size' }, sizeLabel(Number(card.size))) : null));
  }

  /** Sesli mesaj. localUrl: gönderim sürerken tarayıcıdaki kayıt. Süre karttan okunur; tarayıcı bazı kayıtların süresini bilmez. */
  function voiceCard(card) {
    const src = card.localUrl || safeUrl(card.url);
    const total = Math.max(1, Number(card.durationSeconds) || 1);
    const time = el('div', { class: 'sf-voice-time' }, secondsLabel(total));
    const bar = el('span', { class: 'sf-voice-bar' });
    const button = el('button', { type: 'button', class: 'sf-voice-btn', disabled: !src, 'aria-label': 'Sesli mesajı dinle' }, icon('play'));
    const track = el('button', { type: 'button', class: 'sf-voice-track', disabled: !src, 'aria-label': 'Kayıtta ilerle' }, bar);
    let audio = null;

    function show(isPlaying) {
      button.textContent = '';
      button.append(icon(isPlaying ? 'pause' : 'play'));
      button.setAttribute('aria-label', isPlaying ? 'Duraklat' : 'Sesli mesajı dinle');
    }

    function load() {
      if (audio) return audio;
      audio = new Audio(src);
      audio.addEventListener('play', () => show(true));
      audio.addEventListener('pause', () => show(false));
      audio.addEventListener('timeupdate', () => {
        bar.style.width = `${Math.min(100, (audio.currentTime / total) * 100)}%`;
        time.textContent = secondsLabel(audio.currentTime || total);
      });
      audio.addEventListener('ended', () => {
        bar.style.width = '0';
        time.textContent = secondsLabel(total);
      });
      audio.addEventListener('error', () => {
        show(false);
        time.textContent = 'Açılamadı';
      });
      return audio;
    }

    function play() {
      const current = load();
      if (playing && playing !== current) playing.pause();
      playing = current;
      const started = current.play();
      if (started) started.catch(() => show(false));
    }

    button.addEventListener('click', () => {
      if (audio && !audio.paused) audio.pause();
      else play();
    });
    track.addEventListener('click', (e) => {
      const box = track.getBoundingClientRect();
      // Klavyeyle basılınca konum yoktur; yalnız başlatılır.
      if (e.detail && box.width) load().currentTime = Math.min(0.98, Math.max(0, (e.clientX - box.left) / box.width)) * total;
      play();
    });
    return el('div', { class: 'sf-voice', role: 'group', 'aria-label': `Sesli mesaj, ${total} saniye` }, button, track, time);
  }

  /** Haritada açılan konum. */
  function locationCard(card) {
    const latitude = Number(card.latitude);
    const longitude = Number(card.longitude);
    const href = isFinite(latitude) && isFinite(longitude) ? `https://www.google.com/maps/search/?api=1&query=${latitude},${longitude}` : null;
    return el(href ? 'a' : 'div', { class: 'sf-file', href, target: href && '_blank', rel: href && 'noopener noreferrer' }, icon('pin'),
      el('div', { class: 'sf-file-text' },
        el('div', { class: 'sf-file-name' }, card.name || 'Konum'),
        el('div', { class: 'sf-file-size' }, card.address || 'Haritada aç')));
  }

  function contactCard(card) {
    const phone = String(card.phone || '').replace(/[^\d+]/g, '');
    return el('div', { class: 'sf-file' }, icon('user'),
      el('div', { class: 'sf-file-text' },
        el('div', { class: 'sf-file-name' }, card.name || 'Kişi kartı'),
        phone ? el('a', { href: `tel:${phone}` }, card.phone) : null,
        card.email ? el('a', { href: `mailto:${encodeURIComponent(card.email).replace('%40', '@')}` }, card.email) : null));
  }

  const stickerCard = (card) => image(card.imageUrl, 'sf-sticker', 'Çıkartma');

  /** Yazının üstünde duran kartlar. */
  const MEDIA_RENDERERS = { photo: photoCard, attachment: attachmentCard, voice: voiceCard, sticker: stickerCard };

  const CARD_RENDERERS = {
    location: locationCard,
    contact: contactCard,
    viewed_product: viewedProductCard,
    cart_added: cartAddedCard,
    cart: cartCard,
    customer_form: customerFormCard,
    phone_verification: phoneVerificationCard,
    address_form: addressFormCard,
    saved_addresses: savedAddressesCard,
    payment_options: paymentOptionsCard,
    site_checkout: siteCheckoutCard,
    order_summary: orderSummaryCard,
    order_result: orderResultCard,
    stock_alert: stockAlertCard,
    price_alert: priceAlertCard,
    order_lookup: orderLookupCard,
    order_code: orderCodeCard,
    order_status: orderStatusCard,
    return_form: returnFormCard,
    return_result: returnResultCard,
    operator_request: operatorRequestCard,
    lead_form: leadFormCard,
    coupon: couponCard,
    size_form: sizeFormCard,
    size_result: sizeResultCard,
    try_on_form: tryOnFormCard,
    try_on_image: tryOnImageCard,
    delivery_form: (card) => deliveryFormCard(card, null),
    delivery_estimate: (card) => deliveryEstimateCard(card, null),
    combination: combinationCard,
    link: linkCard,
  };

  // ---------------------------------------------------------------------------------------------------------------
  // Başlatma
  // ---------------------------------------------------------------------------------------------------------------

  /** Düğmeyi görünme saatlerine göre çizer / gizler ve durumun değişeceği ana yeniden okuma kurar. */
  function applyVisibility(entry) {
    if (destroyed) return;
    // Test modu: sitenin ziyaretçisine hiçbir şey çizilmez, açık sohbet de kalkar (sunucu bu tarayıcının isteklerini reddeder)
    if (entry.data && entry.data.isTestMode && !isTester()) {
      if (host) host.style.display = 'none';
      if (pageButton) pageButton.node.hidden = true;
      console.info('[Sohbet] Asistan test modunda; sitede ziyaretçilere görünmüyor.');
      return;
    }
    const hasChatted = !!(state.view || tab.get('view'));
    const isVisible = isPreview || hasChatted || !entry.data || entry.data.isVisible !== false;
    if (isVisible) render(entry.data);
    if (host) host.style.display = isVisible ? '' : 'none';
    if (pageButton) pageButton.node.hidden = !isVisible;
    else startPageTools();

    const changeAt = isPreview ? null : visibilityChangeAt(entry);
    if (changeAt) scheduleVisibility(Math.max(changeAt - Date.now(), 0) + Math.random() * VISIBILITY_SPREAD_MS);
  }

  function scheduleVisibility(delay) {
    clearTimeout(visibilityTimer);
    visibilityTimer = setTimeout(() => {
      loadConfig().then(applyVisibility, () => { if (!destroyed) scheduleVisibility(VISIBILITY_RETRY_MS); });
    }, delay);
  }

  function init() {
    // Ayar okunmadan önce: test bayrağı ilk istekten itibaren gitsin
    readTestParam();
    readCartCode();
    // Görünme saatleri ve ayar okunamasa da sohbetin bağlantısı saklanır, sipariş bildirilir.
    readChatParam();
    watchPurchase();
    loadConfig().then(applyVisibility, (e) => {
      console.warn(`[Sohbet] Widget yüklenemedi: ${e.message} (anahtar doğru ve bu alan adı widget ayarlarında izinli mi?)`);
    });
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
