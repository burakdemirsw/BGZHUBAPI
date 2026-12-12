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
 * - Uçlar: POST {api}/storefront-chat/config | session | message | action. Fiyat istekte gönderilmez; sunucu canlı okur.
 * - Oturum token'ı tarayıcıda (localStorage) anahtar başına saklanır; görünüm ayarı 10 dakika önbellekte tutulur.
 * - Masaüstünde başlıktaki düğmeyle tam ekrana geçilir (sekmede hatırlanır, sohbet kapanınca normale döner);
 *   telefonda sohbet zaten tam ekrandır.
 */
(() => {
  'use strict';

  if (window.__bgzStorefrontChat) return;
  let destroyed = false;
  let host = null;
  // Panelin önizlemesi sayfadan çıkarken widget'ı kaldırır; sitede çağrılmaz.
  window.__bgzStorefrontChat = {
    destroy() {
      destroyed = true;
      if (host) host.remove();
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
  const DEFAULT_WELCOME = 'Merhaba! Ürünlerimizle ilgili size nasıl yardımcı olabilirim?';
  const GENERIC_ERROR = 'Bir sorun oluştu; lütfen biraz sonra tekrar deneyin.';
  const CONFIG_TTL_MS = 10 * 60 * 1000;
  const MAX_MESSAGE_LENGTH = 1000;
  const MAX_QUANTITY = 99;
  const MOBILE_QUERY = '(max-width: 480px)';
  const SESSION_EXPIRED = 'STOREFRONT_102';
  const WIDGET_UNAVAILABLE = 'STOREFRONT_101';

  /** Durumu sunucudaki sepete / sipariş adımına bağlı kartlar: yalnız son asistan mesajındaki kullanılabilir. */
  const STATEFUL_CARDS = ['cart', 'customer_form', 'phone_verification', 'address_form', 'payment_options', 'order_summary', 'order_result'];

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
    chat: '<path d="M21 12a8 8 0 0 1-11.6 7.1L4 20.5l1.4-5A8 8 0 1 1 21 12z"/>',
    down: '<path d="m6 9 6 6 6-6"/>',
    close: '<path d="M18 6 6 18M6 6l12 12"/>',
    send: '<path d="M22 2 11 13"/><path d="M22 2 15 22l-4-9-9-4 20-7z"/>',
    check: '<path d="M20 6 9 17l-5-5"/>',
    trash: '<path d="M3 6h18"/><path d="M8 6V4h8v2"/><path d="M19 6l-1 14H6L5 6"/>',
    alert: '<circle cx="12" cy="12" r="9"/><path d="M12 8v4"/><path d="M12 16h.01"/>',
    clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    spark: '<path d="M9.94 15.5a2 2 0 0 0-1.44-1.44l-6.13-1.58a.5.5 0 0 1 0-.96L8.5 9.94A2 2 0 0 0 9.94 8.5l1.58-6.13a.5.5 0 0 1 .96 0l1.58 6.13a2 2 0 0 0 1.44 1.44l6.13 1.58a.5.5 0 0 1 0 .96l-6.13 1.58a2 2 0 0 0-1.44 1.44l-1.58 6.13a.5.5 0 0 1-.96 0z"/><path d="M20 3v4"/><path d="M22 5h-4"/>',
    expand: '<path d="M15 3h6v6"/><path d="M9 21H3v-6"/><path d="M21 3l-7 7"/><path d="M3 21l7-7"/>',
    shrink: '<path d="M4 14h6v6"/><path d="M20 10h-6V4"/><path d="M14 10l7-7"/><path d="M3 21l7-7"/>',
    cart: '<circle cx="8" cy="21" r="1"/><circle cx="19" cy="21" r="1"/><path d="M2.05 2.05h2l2.66 12.42a2 2 0 0 0 2 1.58h9.78a2 2 0 0 0 1.95-1.57l1.65-7.43H5.12"/>',
    user: '<path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/>',
    shield: '<path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z"/><path d="m9 12 2 2 4-4"/>',
    pin: '<path d="M20 10c0 5-5.54 10.19-7.4 11.8a1 1 0 0 1-1.2 0C9.54 20.19 4 15 4 10a8 8 0 0 1 16 0"/><circle cx="12" cy="10" r="3"/>',
    wallet: '<rect width="20" height="14" x="2" y="5" rx="2"/><path d="M2 10h20"/>',
    receipt: '<rect width="8" height="4" x="8" y="2" rx="1"/><path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2"/><path d="m9 14 2 2 4-4"/>',
  };

  const CSS = `
:host { all: initial; }
*, *::before, *::after { box-sizing: border-box; }
[hidden] { display: none !important; }
.sf-root {
  --sf-accent: ${DEFAULT_ACCENT}; --sf-accent-dark: rgb(9, 83, 158); --sf-accent-text: #fff;
  --sf-accent-soft: rgba(11, 107, 203, .1); --sf-accent-ring: rgba(11, 107, 203, .22); --sf-accent-shadow: rgba(11, 107, 203, .4);
  --sf-text: #111827; --sf-muted: #6b7280; --sf-border: #e5e7eb; --sf-bg: #fff; --sf-soft: #f4f5f8;
  --sf-danger: #c62828; --sf-danger-soft: #fdecec; --sf-online: #22c55e;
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

/* Açma düğmesi */
.sf-launcher {
  position: fixed; bottom: 24px; right: 24px; z-index: 2147483000; width: 60px; height: 60px; padding: 0; border: 0; border-radius: 50%;
  background: var(--sf-gradient); color: var(--sf-accent-text);
  box-shadow: 0 12px 28px -8px var(--sf-accent-shadow), 0 4px 10px rgba(0, 0, 0, .12);
  display: flex; align-items: center; justify-content: center; transition: transform .2s ease, box-shadow .2s ease;
}
.sf-launcher:hover { transform: translateY(-2px) scale(1.04); box-shadow: 0 16px 32px -8px var(--sf-accent-shadow), 0 6px 14px rgba(0, 0, 0, .14); }
.sf-launcher .sf-icon { animation: sf-turn .25s ease-out; }
.sf-launcher .sf-icon svg { width: 28px; height: 28px; }
.sf-launcher::after { content: ''; position: absolute; inset: 0; border-radius: 50%; pointer-events: none; animation: sf-pulse 2.4s ease-out 1s 3; }
.sf-seen .sf-launcher::after { animation: none; }
.sf-left .sf-launcher { right: auto; left: 24px; }

/* Pencere */
.sf-panel {
  position: fixed; bottom: 100px; right: 24px; z-index: 2147483000; width: 400px; max-width: calc(100vw - 48px);
  height: 660px; max-height: calc(100vh - 124px); max-height: calc(100dvh - 124px); background: var(--sf-bg); border-radius: 20px;
  box-shadow: 0 24px 56px -12px rgba(16, 24, 40, .3), 0 0 0 1px rgba(16, 24, 40, .06);
  display: flex; flex-direction: column; overflow: hidden; transform-origin: bottom right; animation: sf-pop .28s cubic-bezier(.16, 1, .3, 1);
}
.sf-left .sf-panel { right: auto; left: 24px; transform-origin: bottom left; }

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

.sf-avatar {
  position: relative; width: 30px; height: 30px; flex: none; border-radius: 50%; display: inline-flex; align-items: center; justify-content: center;
  background: var(--sf-gradient); color: var(--sf-accent-text); box-shadow: 0 4px 10px -4px var(--sf-accent-shadow);
}
.sf-avatar .sf-icon svg { width: 16px; height: 16px; }
.sf-header .sf-avatar { width: 44px; height: 44px; background: rgba(255, 255, 255, .2); color: inherit; box-shadow: inset 0 0 0 1px rgba(255, 255, 255, .3); }
.sf-header .sf-avatar .sf-icon svg { width: 22px; height: 22px; }
.sf-online { position: absolute; right: 0; bottom: 1px; width: 12px; height: 12px; border-radius: 50%; background: var(--sf-online); box-shadow: 0 0 0 2px var(--sf-accent-dark); }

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
.sf-day { display: flex; align-items: center; gap: 10px; color: var(--sf-muted); font-size: 11.5px; font-weight: 600; }
.sf-day::before, .sf-day::after { content: ''; flex: 1; height: 1px; background: var(--sf-border); }

.sf-msg { display: flex; align-items: flex-start; gap: 8px; max-width: 100%; }
.sf-msg-new { animation: sf-rise .3s ease-out; }
.sf-msg-body { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 8px; }
.sf-msg-visitor .sf-msg-body { align-items: flex-end; }
.sf-msg-assistant .sf-msg-body { align-items: flex-start; }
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
.sf-system {
  align-self: center; max-width: 92%; display: flex; flex-wrap: wrap; align-items: center; justify-content: center; gap: 4px 8px;
  padding: 8px 12px; border-radius: 12px; background: var(--sf-danger-soft); color: var(--sf-danger); font-size: 12.5px; text-align: center;
}
.sf-typing-row { display: flex; align-items: flex-start; gap: 8px; animation: sf-rise .3s ease-out; }
.sf-typing { display: inline-flex; align-items: center; gap: 5px; padding: 15px 16px; background: var(--sf-bg); border-radius: 18px; border-top-left-radius: 6px; box-shadow: var(--sf-shadow-sm); }
.sf-typing span { width: 7px; height: 7px; border-radius: 50%; background: var(--sf-accent); opacity: .35; animation: sf-bounce 1.2s infinite ease-in-out; }
.sf-typing span:nth-child(2) { animation-delay: .15s; }
.sf-typing span:nth-child(3) { animation-delay: .3s; }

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
.sf-product-media { position: relative; overflow: hidden; background: #fff; border-bottom: 1px solid var(--sf-border); }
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
.sf-total { display: flex; justify-content: space-between; gap: 8px; padding-top: 12px; border-top: 1px solid var(--sf-border); font-weight: 700; font-size: 15px; }

.sf-form { display: flex; flex-direction: column; gap: 12px; }
.sf-field { display: flex; flex-direction: column; gap: 5px; min-width: 0; }
.sf-field > span { color: var(--sf-muted); font-size: 12px; font-weight: 600; }
.sf-grid-2 { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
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
.sf-notice { padding: 10px 12px; border-radius: 10px; background: var(--sf-soft); color: var(--sf-muted); font-size: 12.5px; }
.sf-result-head { display: flex; align-items: center; gap: 12px; }
.sf-result-icon { width: 44px; height: 44px; flex: none; border-radius: 50%; display: flex; align-items: center; justify-content: center; background: var(--sf-accent-soft); color: var(--sf-accent); }
.sf-result-sent .sf-result-icon { background: var(--sf-gradient); color: var(--sf-accent-text); box-shadow: 0 8px 18px -8px var(--sf-accent-shadow); }
.sf-result-failed .sf-result-icon { background: var(--sf-danger-soft); color: var(--sf-danger); }

/* Tam ekran (masaüstü) */
.sf-full .sf-panel, .sf-full.sf-left .sf-panel {
  top: 0; right: 0; bottom: 0; left: 0; width: 100%; max-width: none; height: 100%; max-height: none; border-radius: 0; animation: sf-fade .2s ease-out;
}
.sf-open.sf-full .sf-launcher { display: none; }
@media (min-width: 481px) {
  .sf-full .sf-header { padding: 14px 16px 14px 24px; }
  .sf-full .sf-thread { padding: 28px 24px 32px; gap: 18px; }
  .sf-full .sf-bubble { max-width: 72%; }
  .sf-full .sf-msg-body > .sf-card { max-width: 560px; }
  .sf-full .sf-carousel { flex-wrap: wrap; overflow: visible; scroll-snap-type: none; }
  .sf-full .sf-product { flex: 0 0 calc((100% - 24px) / 3); }
  .sf-full .sf-carousel > .sf-product:only-child { flex-basis: 300px; }
  .sf-full .sf-composer { padding: 14px 24px 12px; }
}

/* Dokunmatik cihazda yazı 16px: iPhone Safari daha küçük yazıda alana odaklanınca sayfayı yakınlaştırır */
@media (pointer: coarse) { .sf-input, .sf-select, .sf-composer textarea { font-size: 16px; } }

/* Telefon: sohbet her zaman tam ekran */
@media (max-width: 480px) {
  .sf-launcher { bottom: 16px; right: 16px; width: 56px; height: 56px; }
  .sf-left .sf-launcher { left: 16px; }
  .sf-panel, .sf-left .sf-panel {
    top: 0; right: 0; bottom: 0; left: 0; width: 100%; max-width: none; height: 100%; max-height: none; border-radius: 0; animation: sf-fade .2s ease-out;
  }
  .sf-open .sf-launcher { display: none; }
  .sf-expand { display: none; }
  .sf-header { padding-top: calc(14px + env(safe-area-inset-top, 0px)); }
  .sf-composer { padding-bottom: calc(10px + env(safe-area-inset-bottom, 0px)); }
}

@keyframes sf-pop { from { opacity: 0; transform: translateY(16px) scale(.96); } to { opacity: 1; transform: none; } }
@keyframes sf-fade { from { opacity: 0; } to { opacity: 1; } }
@keyframes sf-rise { from { opacity: 0; transform: translateY(8px); } to { opacity: 1; transform: none; } }
@keyframes sf-turn { from { opacity: 0; transform: rotate(-90deg) scale(.6); } to { opacity: 1; transform: none; } }
@keyframes sf-pulse { 0% { box-shadow: 0 0 0 0 var(--sf-accent-shadow); } 100% { box-shadow: 0 0 0 18px transparent; } }
@keyframes sf-bounce { 0%, 60%, 100% { transform: translateY(0); opacity: .35; } 30% { transform: translateY(-4px); opacity: 1; } }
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

  async function post(path, body) {
    let response;
    try {
      response = await fetch(`${apiBase}/storefront-chat/${path}`, {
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

  let sessionToken = local.get('token');

  function setToken(token) {
    sessionToken = token || null;
    if (sessionToken) local.set('token', sessionToken);
    else local.remove('token');
  }

  async function startSession(reuse) {
    const data = await post('session', { publicKey, sessionToken: reuse ? sessionToken : null });
    setToken(data.sessionToken);
    return data;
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

  async function loadConfig() {
    const cached = isPreview ? null : parseJson(local.get('config'));
    if (cached && cached.data && Date.now() - cached.at < CONFIG_TTL_MS) return cached.data;

    const data = await post('config', { publicKey });
    local.set('config', JSON.stringify({ at: Date.now(), data }));
    return data;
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

  function dayLabel(date) {
    const startOfDay = (d) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
    const days = Math.round((startOfDay(new Date()) - startOfDay(date)) / 86400000);
    if (days === 0) return 'Bugün';
    if (days === 1) return 'Dün';
    return date.toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });
  }

  /** Asistan metni: satır sonları, **kalın** ve http(s) bağlantıları; geri kalanı düz metin. */
  function formatText(text) {
    const fragment = document.createDocumentFragment();
    String(text).split('\n').forEach((line, index) => {
      if (index > 0) fragment.append(document.createElement('br'));
      line.split(/(\*\*[^*]+\*\*|https?:\/\/[^\s<>()]+)/g).forEach((part) => {
        if (!part) return;
        if (part.length > 4 && part.indexOf('**') === 0 && part.lastIndexOf('**') === part.length - 2) {
          fragment.append(el('strong', null, part.slice(2, -2)));
        } else if (/^https?:\/\//i.test(part)) {
          const href = safeUrl(part);
          fragment.append(href ? el('a', { href, target: '_blank', rel: 'noopener noreferrer' }, part) : part);
        } else {
          fragment.append(part);
        }
      });
    });
    return fragment;
  }

  function autosize(textarea) {
    textarea.style.height = 'auto';
    textarea.style.height = `${Math.min(textarea.scrollHeight, 120)}px`;
  }

  function applyAccent(root, hex) {
    const r = parseInt(hex.slice(1, 3), 16);
    const g = parseInt(hex.slice(3, 5), 16);
    const b = parseInt(hex.slice(5, 7), 16);
    const luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255;
    const shade = (c) => Math.round(c * 0.78);
    root.style.setProperty('--sf-accent', hex);
    root.style.setProperty('--sf-accent-dark', `rgb(${shade(r)}, ${shade(g)}, ${shade(b)})`);
    root.style.setProperty('--sf-accent-text', luminance > 0.65 ? '#1f2328' : '#ffffff');
    root.style.setProperty('--sf-accent-soft', `rgba(${r}, ${g}, ${b}, .1)`);
    root.style.setProperty('--sf-accent-ring', `rgba(${r}, ${g}, ${b}, .22)`);
    root.style.setProperty('--sf-accent-shadow', `rgba(${r}, ${g}, ${b}, .4)`);
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Görünüm
  // ---------------------------------------------------------------------------------------------------------------

  const state = { open: false, full: false, loaded: false, loading: false, busy: false };
  let ui = null;

  /** Asistanın simgesi; başlıktaki çevrimiçi noktasıyla. */
  function avatar(online) {
    return el('div', { class: 'sf-avatar', 'aria-hidden': 'true' }, icon('spark'), online ? el('span', { class: 'sf-online' }) : null);
  }

  function render(config) {
    if (destroyed || !document.body || ui) return;
    host = document.createElement('div');
    host.setAttribute('data-storefront-chat', '');
    if (!host.attachShadow) return;
    const shadow = host.attachShadow({ mode: 'open' });

    const style = document.createElement('style');
    style.textContent = CSS;

    const title = (config && config.title) || 'Sohbet';
    const root = el('div', { class: `sf-root ${config && config.position === 'left' ? 'sf-left' : 'sf-right'}${local.get('seen') ? ' sf-seen' : ''}` });
    applyAccent(root, /^#[0-9a-f]{6}$/i.test((config && config.accentColor) || '') ? config.accentColor : DEFAULT_ACCENT);

    const launcher = el('button', { type: 'button', class: 'sf-launcher', 'aria-label': 'Sohbeti aç', 'aria-expanded': 'false', onclick: () => toggle() }, icon('chat'));
    const thread = el('div', { class: 'sf-thread' });
    const messages = el('div', { class: 'sf-messages', role: 'log', 'aria-live': 'polite' }, thread);
    const textarea = el('textarea', { rows: 1, maxlength: MAX_MESSAGE_LENGTH, placeholder: 'Bir şey sorun…', 'aria-label': 'Mesajınız' });
    const send = el('button', { type: 'submit', class: 'sf-send', 'aria-label': 'Gönder', title: 'Gönder', disabled: true }, icon('send'));
    const composer = el('form', { class: 'sf-composer', onsubmit: (e) => { e.preventDefault(); sendMessage(); } },
      el('div', { class: 'sf-composer-box' }, textarea, send),
      el('div', { class: 'sf-footnote' }, icon('spark'), 'Yapay zekâ destekli asistan'));
    const expand = el('button', { type: 'button', class: 'sf-icon-btn sf-expand', onclick: () => setFull(!state.full) });
    const panel = el('section', { class: 'sf-panel', role: 'dialog', 'aria-label': title, hidden: true },
      el('header', { class: 'sf-header' },
        avatar(true),
        el('div', { class: 'sf-head-text' },
          el('div', { class: 'sf-title', title }, title),
          el('div', { class: 'sf-subtitle' }, 'Çevrimiçi · Hemen yanıt verir')),
        el('div', { class: 'sf-head-actions' },
          expand,
          el('button', { type: 'button', class: 'sf-icon-btn', 'aria-label': 'Sohbeti kapat', title: 'Kapat', onclick: () => toggle(false) }, icon('close')))),
      messages,
      composer);
    const cities = el('datalist', { id: 'sf-cities' }, CITIES.map((city) => el('option', { value: city })));

    root.append(panel, launcher, cities);
    shadow.append(style, root);
    document.body.append(host);

    textarea.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) {
        e.preventDefault();
        sendMessage();
      }
    });
    textarea.addEventListener('input', () => {
      autosize(textarea);
      updateSend();
    });
    // Esc önce tam ekrandan çıkar, sonra sohbeti kapatır.
    panel.addEventListener('keydown', (e) => {
      if (e.key !== 'Escape') return;
      if (state.full && !isMobile()) setFull(false);
      else toggle(false);
    });
    // Sitenin klavye kısayolları sohbete yazılanı yakalamasın.
    ['keydown', 'keyup', 'keypress'].forEach((type) => root.addEventListener(type, (e) => e.stopPropagation()));

    ui = { root, panel, launcher, messages, thread, textarea, send, expand, typing: null, lastDay: null, title, config: config || {} };

    // Sayfa değişse de (ör. "Ürünü İncele") açık sohbet açık, tam ekransa tam ekran kalır.
    setFull(tab.get('full') === '1');
    if (tab.get('open') === '1') toggle(true);
  }

  function toggle(open) {
    const next = typeof open === 'boolean' ? open : !state.open;
    state.open = next;
    if (!next && state.full) setFull(false);
    ui.panel.hidden = !next;
    ui.root.classList.toggle('sf-open', next);
    ui.launcher.setAttribute('aria-expanded', String(next));
    ui.launcher.setAttribute('aria-label', next ? 'Sohbeti kapat' : 'Sohbeti aç');
    ui.launcher.textContent = '';
    ui.launcher.append(icon(next ? 'down' : 'chat'));
    tab.set('open', next ? '1' : '0');

    if (next) {
      // Açma düğmesindeki dikkat çekici halka yalnız sohbet hiç açılmadıysa döner.
      if (!local.get('seen')) {
        local.set('seen', '1');
        ui.root.classList.add('sf-seen');
      }
      ensureLoaded();
      if (!isMobile()) setTimeout(() => ui.textarea.focus(), 50);
    }
  }

  /** Masaüstünde tam ekran: sohbet bütün pencereyi kaplar, içerik ortada okunur genişlikte kalır. */
  function setFull(full) {
    const atBottom = ui.messages.scrollHeight - ui.messages.scrollTop - ui.messages.clientHeight < 40;
    state.full = full;
    ui.root.classList.toggle('sf-full', full);
    const label = full ? 'Küçült' : 'Tam ekran';
    ui.expand.textContent = '';
    ui.expand.append(icon(full ? 'shrink' : 'expand'));
    ui.expand.setAttribute('aria-label', label);
    ui.expand.setAttribute('title', label);
    ui.expand.setAttribute('aria-pressed', String(full));
    tab.set('full', full ? '1' : '0');
    if (atBottom) scrollToBottom();
    if (state.open && !isMobile()) ui.textarea.focus();
  }

  async function ensureLoaded() {
    if (state.loaded || state.loading) return;
    state.loading = true;
    setBusy(true);
    try {
      const data = await startSession(true);
      ui.thread.textContent = '';
      ui.lastDay = null;
      const history = list(data && data.messages);
      if (history.length === 0) {
        appendNode(el('div', { class: 'sf-hero' },
          avatar(false),
          el('div', { class: 'sf-hero-title' }, ui.title),
          el('div', { class: 'sf-hero-text' }, 'Ürünlerimiz hakkında sorularınızı yanıtlar, size uygun ürünü bulur; siparişinizi de buradan verebilirsiniz.')));
        addMessage({ role: 'assistant', text: ui.config.welcomeMessage || DEFAULT_WELCOME }, true);
      } else {
        history.forEach((message) => addMessage(message, false));
      }
      state.loaded = true;
      markStale();
    } catch (e) {
      appendSystem(e.message, () => ensureLoaded());
    } finally {
      state.loading = false;
      setBusy(false);
      scrollToBottom();
    }
  }

  function setBusy(busy) {
    state.busy = busy;
    ui.root.classList.toggle('sf-busy', busy);
    updateSend();
    if (busy) {
      if (!ui.typing) {
        ui.typing = el('div', { class: 'sf-typing-row', role: 'status', 'aria-label': 'Yazıyor' },
          avatar(false), el('div', { class: 'sf-typing' }, el('span'), el('span'), el('span')));
      }
      ui.thread.append(ui.typing);
      scrollToBottom();
    } else if (ui.typing) {
      ui.typing.remove();
    }
  }

  function updateSend() {
    ui.send.disabled = state.busy || !ui.textarea.value.trim();
  }

  function appendNode(node) {
    if (ui.typing && ui.typing.isConnected) ui.thread.insertBefore(node, ui.typing);
    else ui.thread.append(node);
  }

  /** Mesajı çizip ekler; gün değiştiyse önce gün ayırıcısı ("Bugün", "Dün", tarih). */
  function addMessage(message, fresh) {
    const date = messageDate(message.createdDate);
    const day = date.toDateString();
    if (day !== ui.lastDay) {
      ui.lastDay = day;
      appendNode(el('div', { class: 'sf-day' }, dayLabel(date)));
    }
    const node = renderMessage(message, fresh, date);
    appendNode(node);
    return node;
  }

  function appendMessages(messages) {
    let firstAnswer = null;
    list(messages).forEach((message) => {
      const node = addMessage(message, true);
      if (!firstAnswer && message.role !== 'visitor') firstAnswer = node;
    });
    markStale();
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

  async function sendMessage() {
    const text = ui.textarea.value.trim();
    if (!text || state.busy || !state.loaded) return;

    ui.textarea.value = '';
    autosize(ui.textarea);
    // Sunucunun kaydettiği mesaj gelince yerine konur (o artık canlandırılmaz).
    const pending = addMessage({ role: 'visitor', text }, true);
    pending.classList.add('sf-pending', 'sf-msg-new');
    setBusy(true);
    try {
      const data = await call('message', { text });
      pending.remove();
      appendMessages(data && data.messages);
    } catch (e) {
      pending.remove();
      if (!ui.textarea.value) {
        ui.textarea.value = text;
        autosize(ui.textarea);
      }
      appendSystem(e.message);
    } finally {
      setBusy(false);
    }
  }

  /** Kart düğmesinin işlemi. Hata, verilirse kartın içindeki kutuda, yoksa sohbette gösterilir. */
  async function runAction(action, extra, errorBox) {
    if (state.busy || !state.loaded) return;
    if (errorBox) errorBox.hidden = true;
    setBusy(true);
    try {
      const data = await call('action', Object.assign({ action }, extra));
      appendMessages(data && data.messages);
    } catch (e) {
      if (errorBox && errorBox.isConnected) {
        errorBox.textContent = e.message;
        errorBox.hidden = false;
      } else {
        appendSystem(e.message);
      }
    } finally {
      setBusy(false);
    }
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Mesaj ve kartlar
  // ---------------------------------------------------------------------------------------------------------------

  function renderMessage(message, fresh, date) {
    const visitor = message.role === 'visitor';
    const body = el('div', { class: 'sf-msg-body' });
    if (message.text) body.append(el('div', { class: 'sf-bubble' }, visitor ? message.text : formatText(message.text)));

    const cards = list(message.cards);
    const products = cards.filter((card) => card.type === 'product');
    if (products.length) body.append(el('div', { class: 'sf-carousel' }, products.map(productCard)));

    cards.forEach((card) => {
      const renderer = CARD_RENDERERS[card.type];
      if (!renderer) return;
      const view = renderer(card, fresh);
      if (STATEFUL_CARDS.indexOf(card.type) >= 0) view.setAttribute('data-stateful', '');
      body.append(view);
    });
    body.append(el('div', { class: 'sf-meta' }, timeLabel(date || new Date())));

    return el('div', { class: `sf-msg ${visitor ? 'sf-msg-visitor' : 'sf-msg-assistant'}${fresh && !visitor ? ' sf-msg-new' : ''}` },
      visitor ? null : avatar(false),
      body);
  }

  const errorBox = () => el('div', { class: 'sf-error', role: 'alert', hidden: true });

  function image(url, className, alt) {
    const src = safeUrl(url);
    return src ? el('img', { class: className, src, alt: alt || '', loading: 'lazy' }) : el('div', { class: className });
  }

  /** Ürün kartı: varyant seçimi, "Sepete ekle" ve "Ürünü İncele". */
  function productCard(product) {
    const variants = list(product.variants);
    const inStock = variants.filter((v) => v.isInStock);
    let selected = variants.length === 1 ? variants[0] : inStock.length === 1 ? inStock[0] : null;

    const priceRow = el('div', { class: 'sf-price-row' });
    const discountTag = el('span', { class: 'sf-tag', hidden: true });
    const showPrice = () => {
      const price = selected ? selected.price : product.price;
      const listPrice = selected ? selected.listPrice : product.listPrice;
      const discount = listPrice && listPrice > price ? Math.round((1 - price / listPrice) * 100) : 0;
      priceRow.textContent = '';
      priceRow.append(el('span', { class: 'sf-price' }, money(price, product.currencyCode)));
      if (discount > 0) priceRow.append(el('span', { class: 'sf-list-price' }, money(listPrice, product.currencyCode)));
      discountTag.textContent = `%${discount} indirim`;
      discountTag.hidden = discount < 1;
    };
    showPrice();

    const hint = el('div', { class: 'sf-hint', role: 'alert', hidden: true });
    let select = null;
    if (variants.length > 1) {
      select = el('select', { class: 'sf-select', 'aria-label': 'Beden / renk' },
        el('option', { value: '' }, 'Beden / renk seçin'),
        variants.map((v) => el('option', { value: v.variantId, disabled: !v.isInStock, selected: v === selected }, v.isInStock ? v.label : `${v.label} (tükendi)`)));
      select.addEventListener('change', () => {
        selected = variants.find((v) => v.variantId === select.value) || null;
        hint.hidden = true;
        showPrice();
      });
    }

    const add = el('button', { type: 'button', class: 'sf-btn sf-btn-primary', disabled: !product.isInStock }, icon('cart'), 'Sepete ekle');
    add.addEventListener('click', () => {
      if (variants.length > 1 && !selected) {
        hint.textContent = 'Lütfen önce beden / renk seçin.';
        hint.hidden = false;
        return;
      }
      runAction('add_to_cart', { productId: product.productId, variantId: selected ? selected.variantId : null, quantity: 1 }, hint);
    });

    const url = safeUrl(product.productUrl);
    // Ürün sayfası aynı sekmede açılır. Telefonda sohbet tam ekran olduğundan yeni sayfada kapalı açılır;
    // masaüstünde tam ekrandaysa ürün görünsün diye normal boyutta açılır.
    const onView = () => {
      if (isMobile()) tab.set('open', '0');
      else if (state.full) tab.set('full', '0');
    };
    const view = url ? el('a', { class: 'sf-btn', href: url, onclick: onView }, 'Ürünü İncele') : null;

    return el('div', { class: `sf-card sf-product${product.isInStock ? '' : ' sf-product-out'}` },
      el('div', { class: 'sf-product-media' },
        image(product.imageUrl, 'sf-product-img', product.name),
        discountTag,
        product.isInStock ? null : el('span', { class: 'sf-tag sf-tag-muted' }, 'Stokta yok')),
      el('div', { class: 'sf-product-body' },
        product.brand ? el('div', { class: 'sf-brand' }, product.brand) : null,
        el('div', { class: 'sf-product-name', title: product.name }, product.name),
        priceRow,
        select,
        hint,
        el('div', { class: 'sf-actions sf-actions-stack' }, add, view)));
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
        el('button', { type: 'button', class: 'sf-btn', onclick: () => toggle(false) }, 'Alışverişe devam')));
  }

  /** Sepet: adet artır / azalt, çıkar ve "Siparişi tamamla". */
  function cartCard(card) {
    const lines = list(card.lines);
    const error = errorBox();
    const view = el('div', { class: 'sf-card' }, el('div', { class: 'sf-card-title' }, icon('cart'), 'Sepetiniz'));
    if (lines.length === 0) {
      view.append(el('div', { class: 'sf-muted' }, 'Sepetiniz boş.'));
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
    return view;
  }

  function field(label, control) {
    return el('label', { class: 'sf-field' }, el('span', null, label), control);
  }

  function input(name, value, attrs) {
    return el('input', Object.assign({ class: 'sf-input', name, value: value || '' }, attrs));
  }

  /**
   * Form kartı. body / secondary, kartın hata kutusunu alan fonksiyonlardır. Zorunlu alan boşsa istek gönderilmez;
   * ayrıntılı doğrulama sunucudadır, hata aynı kutuda gösterilir.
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
        } else {
          values[control.name] = String(control.value || '').trim();
        }
      });

      const missing = (options.required || []).find((item) => !values[item.name]);
      if (missing) {
        error.textContent = missing.message || `${missing.label} boş olamaz.`;
        error.hidden = false;
        const control = form.elements[missing.name];
        if (control && typeof control.focus === 'function') control.focus();
        return;
      }
      runAction(options.action, options.payload(values), error);
    });
    return form;
  }

  function customerFormCard(card) {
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
      ],
      required: [
        { name: 'firstName', label: 'Ad' },
        { name: 'lastName', label: 'Soyad' },
        { name: 'phone', label: 'Cep telefonu' },
        { name: 'email', label: 'E-posta' },
      ],
      submitLabel: 'Devam',
      action: 'save_customer',
      payload: (v) => ({ customer: { firstName: v.firstName, lastName: v.lastName, phone: v.phone, email: v.email } }),
    });
  }

  function phoneVerificationCard(card, fresh) {
    // Geri sayım yalnız yeni gönderilen kodda gösterilir (geçmişten yüklenen kartın süresi bilinmez).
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

    return formCard({
      title: 'Telefon doğrulama',
      icon: 'shield',
      intro: `${card.maskedPhone || 'Telefonunuza'} numarasına gönderilen 6 haneli kodu girin.`,
      body: () => [
        field('Doğrulama kodu', input('code', '', { inputmode: 'numeric', autocomplete: 'one-time-code', maxlength: 6, pattern: '[0-9]*' })),
        timer,
      ],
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

  function addressFormCard(card) {
    return formCard({
      title: 'Teslimat adresi',
      icon: 'pin',
      body: () => [
        el('div', { class: 'sf-grid-2' },
          field('Alıcı adı', input('recipientFirstName', card.recipientFirstName, { autocomplete: 'given-name', maxlength: 100 })),
          field('Alıcı soyadı', input('recipientLastName', card.recipientLastName, { autocomplete: 'family-name', maxlength: 100 }))),
        field('Alıcı telefonu', input('phone', card.phone, { type: 'tel', inputmode: 'tel', autocomplete: 'tel', placeholder: '05XX XXX XX XX', maxlength: 20 })),
        el('div', { class: 'sf-grid-2' },
          field('İl', input('city', card.city, { list: 'sf-cities', autocomplete: 'address-level1', maxlength: 100 })),
          field('İlçe', input('district', card.district, { autocomplete: 'address-level2', maxlength: 100 }))),
        field('Adres', el('textarea', {
          class: 'sf-input', name: 'address', rows: 3, maxlength: 500, autocomplete: 'street-address',
          placeholder: 'Mahalle, cadde / sokak, bina ve daire no',
        }, card.address || '')),
        field('Posta kodu (isteğe bağlı)', input('zipCode', card.zipCode, { inputmode: 'numeric', autocomplete: 'postal-code', maxlength: 10 })),
      ],
      required: [
        { name: 'recipientFirstName', label: 'Alıcı adı' },
        { name: 'recipientLastName', label: 'Alıcı soyadı' },
        { name: 'phone', label: 'Alıcı telefonu' },
        { name: 'city', label: 'İl' },
        { name: 'district', label: 'İlçe' },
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
          address: v.address,
          zipCode: v.zipCode || null,
        },
      }),
    });
  }

  function paymentOptionsCard(card) {
    const options = list(card.options);
    return formCard({
      title: 'Ödeme yöntemi',
      icon: 'wallet',
      body: () => {
        const group = el('div', { class: 'sf-options', role: 'radiogroup', 'aria-label': 'Ödeme yöntemi' });
        options.forEach((option) => {
          const checked = option.code === card.selectedCode;
          const radio = el('input', { type: 'radio', name: 'paymentMethodCode', value: option.code, checked });
          const label = el('label', { class: `sf-option${checked ? ' sf-option-selected' : ''}` },
            radio,
            el('div', null,
              el('div', { class: 'sf-option-name' }, option.name),
              option.description
                ? el('div', { class: option.description.indexOf('\n') >= 0 ? 'sf-muted sf-pre' : 'sf-muted' }, option.description)
                : null));
          radio.addEventListener('change', () => {
            group.querySelectorAll('.sf-option').forEach((item) => item.classList.toggle('sf-option-selected', item === label));
          });
          group.append(label);
        });
        return group;
      },
      required: [{ name: 'paymentMethodCode', message: 'Lütfen bir ödeme yöntemi seçin.' }],
      submitLabel: 'Devam',
      action: 'select_payment',
      payload: (v) => ({ paymentMethodCode: v.paymentMethodCode }),
    });
  }

  /** Sipariş özeti: düzenleme düğmeleri ve "Siparişi onayla" (özetin anahtarıyla). */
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
        list(card.lines).map((line) => el('div', { class: 'sf-row' },
          el('span', null, `${line.productName}${line.variantLabel ? ` (${line.variantLabel})` : ''} × ${line.quantity}`),
          el('span', { class: 'sf-nowrap' }, money(line.lineTotal, card.currencyCode)))),
        el('div', { class: 'sf-row sf-muted' }, el('span', null, `Ürünler (${card.itemCount} adet)`), el('span', { class: 'sf-nowrap' }, money(card.productTotal, card.currencyCode))),
        el('div', { class: 'sf-total' }, el('span', null, 'Toplam'), el('span', null, money(card.grandTotal, card.currencyCode))),
        section('İletişim', 'edit_customer', error,
          el('div', null, card.customerName),
          el('div', { class: 'sf-muted' }, [card.phone, card.email].filter(Boolean).join(' · '))),
        section('Teslimat adresi', 'edit_address', error, el('div', null, card.shippingAddress)),
        section('Ödeme', 'edit_payment', error, el('div', null, card.paymentMethodName)),
        card.notice ? el('div', { class: 'sf-notice' }, card.notice) : null,
        field('Sipariş notu (isteğe bağlı)', el('textarea', { class: 'sf-input', name: 'note', rows: 2, maxlength: 500 })),
      ],
      submitLabel: 'Siparişi onayla',
      action: 'confirm_order',
      payload: (v) => ({ confirmationKey: card.confirmationKey, note: v.note || null }),
    });
  }

  function orderResultCard(card) {
    const status = card.status;
    const failed = status === 'failed';
    const title = status === 'sent' ? 'Siparişiniz alındı' : status === 'pending' ? 'Siparişiniz işleniyor' : 'Sipariş oluşturulamadı';
    const error = errorBox();
    return el('div', { class: `sf-card sf-result-${failed ? 'failed' : status === 'sent' ? 'sent' : 'pending'}` },
      el('div', { class: 'sf-result-head' },
        el('div', { class: 'sf-result-icon' }, icon(failed ? 'alert' : status === 'sent' ? 'check' : 'clock')),
        el('div', { class: 'sf-card-title' }, title)),
      card.orderNumber ? el('div', { class: 'sf-row' }, el('span', { class: 'sf-muted' }, 'Sipariş no'), el('strong', null, card.orderNumber)) : null,
      el('div', { class: 'sf-row' }, el('span', { class: 'sf-muted' }, 'Toplam'), el('strong', null, money(card.grandTotal, card.currencyCode))),
      card.paymentMethodName ? el('div', { class: 'sf-row' }, el('span', { class: 'sf-muted' }, 'Ödeme'), el('span', null, card.paymentMethodName)) : null,
      card.bankTransferInfo ? el('div', { class: 'sf-pre' }, card.bankTransferInfo) : null,
      card.message ? el('div', { class: 'sf-muted' }, card.message) : null,
      failed ? error : null,
      failed ? el('div', { class: 'sf-actions' },
        el('button', { type: 'button', class: 'sf-btn sf-btn-primary', onclick: () => runAction('start_checkout', {}, error) }, 'Tekrar dene')) : null);
  }

  const CARD_RENDERERS = {
    cart_added: cartAddedCard,
    cart: cartCard,
    customer_form: customerFormCard,
    phone_verification: phoneVerificationCard,
    address_form: addressFormCard,
    payment_options: paymentOptionsCard,
    order_summary: orderSummaryCard,
    order_result: orderResultCard,
  };

  // ---------------------------------------------------------------------------------------------------------------
  // Başlatma
  // ---------------------------------------------------------------------------------------------------------------

  function init() {
    loadConfig().then(render, (e) => {
      console.warn(`[Sohbet] Widget yüklenemedi: ${e.message} (anahtar doğru ve bu alan adı widget ayarlarında izinli mi?)`);
    });
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
