/*
    Web Sitesi AI Asistanı — sohbet penceresinin temaları (Tasarım Ayarları): ilk temalar.

      Klasik, Butik, Yumuşak, Koyu, Cam: 2026-12-22'ye kadar widget.js'te duran temalar; CSS'leri aynen taşındı (kök sınıf
      .sf-theme-<kod> yerine .sf-theme). Klasik widget'ın temel görünümüdür, CSS'i boştur. Cam'ın genişliği telefonda tam ekrana
      bırakıldı (eskiden telefonda da 440px kalıyordu).
      Rafine / Çerçeve / Editoryal / Pastel / Kartlar / Dumanlı: yeni temalar (tasarım çizimlerindeki A / B seçenekleri).

    Tema kodu varsa yazılmaz: Tasarım Ayarları'nda değiştirilen tema korunur. İdempotenttir.
    ELLE ÇALIŞTIRILIR, API açılışında çalışmaz: CSS süslü ayraç içerir, EF script'i biçim metni olarak okur
    (AppSchemaInstaller'a eklenmez).
    Önkoşul: AddStorefrontWidgetThemes.sql (dbo.StorefrontWidgetThemes).
*/
IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'classic')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'classic', N'Klasik', N'Renkli başlık, yuvarlak balonlar', N'#0b6bcb',
         N'',
         N'send', 0, NULL, 0, 1, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'boutique')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'boutique', N'Butik', N'Düz başlık, keskin köşeler, ince yazı', N'#0a0a0a',
         N'/* Butik: düz renk başlık, keskin köşeler, ince yazı; asistan simgesi yok */
.sf-theme {
  --sf-text: #0a0a0a; --sf-muted: #616161; --sf-border: #d4d4d4; --sf-soft: #f6f6f6; --sf-gradient: var(--sf-accent);
  --sf-shadow-sm: none; --sf-shadow-md: none;
  font-family: "Helvetica Neue", "Segoe UI", Roboto, Helvetica, Arial, sans-serif; font-weight: 300;
}
.sf-theme :is(.sf-teaser, .sf-teaser::after, .sf-bubble, .sf-typing, .sf-card, .sf-btn, .sf-shortcut, .sf-input, .sf-select, .sf-send, .sf-attach,
  .sf-icon-btn, .sf-chip, .sf-option, .sf-return-item, .sf-stepper, .sf-stepper button, .sf-thumb, .sf-thumb-btn, .sf-gallery-track, .sf-gallery-nav, .sf-tag, .sf-facts, .sf-pre,
  .sf-notice, .sf-changes, .sf-stock, .sf-viewed, .sf-viewed-img, .sf-photo, .sf-photo-thumb img, .sf-doc-thumb, .sf-photo-missing, .sf-video, .sf-file, .sf-voice, .sf-voice-btn, .sf-recorder, .sf-reactions, .sf-reacted, .sf-preview, .sf-quote, .sf-system, .sf-sheet, .sf-page,
  .sf-chat-open, .sf-chat-count, .sf-card-title .sf-icon, .sf-composer-box) { border-radius: 0; }
.sf-theme :is(.sf-panel, .sf-page-fit, .sf-size-badge, .sf-tryon-img, .sf-tryon-preview img) { border-radius: 0; }
.sf-theme :is(.sf-btn-primary, .sf-btn-primary:hover, .sf-send, .sf-avatar, .sf-teaser-icon, .sf-tag, .sf-result-icon) { box-shadow: none; }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-chat-header { padding-left: 10px; }
.sf-theme .sf-chat-header .sf-title { font-size: 16px; font-weight: 400; letter-spacing: .05em; text-transform: uppercase; }
.sf-theme :is(.sf-chat-header .sf-avatar, .sf-chat-header .sf-subtitle, .sf-list-header .sf-avatar, .sf-hero, .sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar, .sf-chat .sf-avatar) { display: none; }
.sf-theme.sf-has-logo .sf-chat-header .sf-avatar { display: inline-flex; border-radius: 0; background: transparent; }
.sf-theme.sf-has-logo .sf-chat-header .sf-online { display: none; }
.sf-theme.sf-has-subtitle .sf-chat-header .sf-subtitle { display: block; }
.sf-theme .sf-list-header { background: var(--sf-bg); }
.sf-theme .sf-icon svg { stroke-width: 1.4; }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme .sf-thread { padding-left: 16px; padding-right: 16px; }
.sf-theme .sf-msg .sf-bubble { padding: 12px 14px; }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing { border: 1px solid var(--sf-border); }
.sf-theme .sf-msg-visitor .sf-bubble { box-shadow: none; }
.sf-theme .sf-meta, .sf-theme .sf-sender, .sf-theme .sf-feedback-btn:first-child { padding-left: 0; }
.sf-theme :is(strong, .sf-title, .sf-card-title, .sf-chat-title, .sf-product-name, .sf-line-name, .sf-detail-name, .sf-option-name, .sf-total, .sf-sheet-head, .sf-page-title) { font-weight: 500; }
.sf-theme :is(.sf-price, .sf-detail .sf-price) { font-weight: 400; }
/* Küçük gri yazı ince yazıda silik kalır. */
.sf-theme :is(.sf-muted, .sf-meta, .sf-subtitle, .sf-chat-sub, .sf-feedback-btn, .sf-footnote, .sf-powered) { font-weight: 400; }
.sf-theme :is(.sf-btn, .sf-shortcut, .sf-chip, .sf-petal, .sf-teaser-body) { font-weight: 400; letter-spacing: .04em; }
.sf-theme .sf-thread > .sf-shortcuts { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; padding-left: 0; }
.sf-theme .sf-thread > .sf-shortcuts > :last-child:nth-child(odd) { grid-column: 1 / -1; }
.sf-theme .sf-shortcut {
  min-height: 48px; justify-content: center; padding: 8px 12px; border-color: var(--sf-border); background: var(--sf-bg); color: var(--sf-text);
  font-size: 13px; text-align: center;
}
.sf-theme .sf-shortcut:hover { border-color: var(--sf-accent); }
.sf-theme .sf-thread .sf-shortcut .sf-icon { display: none; }
.sf-theme .sf-composer { border-top-color: transparent; }
.sf-theme .sf-composer-box { padding: 8px 0 0; border: 0; border-top: 1px solid var(--sf-text); background: transparent; }
.sf-theme .sf-composer-box:focus-within { border-color: var(--sf-accent); background: transparent; box-shadow: none; }
.sf-theme .sf-send { width: 44px; height: 44px; }
.sf-theme .sf-send:not(:disabled):hover { transform: none; opacity: .85; }
.sf-theme .sf-attach { height: 44px; }
.sf-theme .sf-product:hover { transform: none; border-color: var(--sf-accent); }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 0; }
',
         N'up', 1, NULL, 0, 2, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'soft')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'soft', N'Yumuşak', N'Açık renk başlık, yuvarlak hatlar', N'#0e7c7b',
         N'/* Yumuşak: açık renk başlık, çok yuvarlak hatlar */
.sf-theme { --sf-soft: #f7f8fa; --sf-border: #eaecf0; --sf-gradient: var(--sf-accent); }
.sf-theme .sf-chat-header { background: linear-gradient(var(--sf-accent-soft), var(--sf-accent-soft)), var(--sf-bg); color: var(--sf-text); }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-header .sf-avatar { border-radius: 50%; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px var(--sf-bg); }
.sf-theme .sf-chat-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme .sf-header .sf-icon-btn { border-radius: 50%; }
.sf-theme .sf-chat-header .sf-icon-btn:hover { background: var(--sf-accent-soft); }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme .sf-msg .sf-bubble { padding: 11px 16px; border-radius: 22px; }
.sf-theme .sf-msg-assistant .sf-bubble, .sf-theme .sf-typing { background: var(--sf-accent-soft); border-radius: 22px 22px 22px 6px; box-shadow: none; }
.sf-theme .sf-msg-operator .sf-bubble { background: var(--sf-soft); border-radius: 22px 22px 22px 6px; box-shadow: none; }
.sf-theme .sf-msg-visitor .sf-bubble { border-radius: 22px 22px 6px 22px; box-shadow: none; }
.sf-theme :is(.sf-btn, .sf-shortcut, .sf-chip) { border-radius: 999px; }
.sf-theme .sf-card { border-radius: 22px; }
.sf-theme :is(.sf-input, .sf-select, .sf-option) { border-radius: 16px; }
.sf-theme .sf-composer { border-top-color: transparent; }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 999px; }
',
         N'send', 0, NULL, 0, 3, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'dark')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'dark', N'Koyu', N'Koyu zemin, açık yazı', N'#4f9cf0',
         N'/* Koyu: koyu zemin; vurgu rengi zeminde okunacak kadar açılır (applyAccent) */
.sf-theme {
  --sf-text: #f1f3f5; --sf-muted: #a3a9b4; --sf-border: #343841; --sf-bg: #1c1e23; --sf-soft: #121317; --sf-gradient: var(--sf-accent);
  --sf-danger: #ff8f87; --sf-danger-soft: rgba(255, 110, 100, .14); --sf-success: #5dd39e; --sf-success-soft: rgba(93, 211, 158, .12);
  --sf-shadow-sm: none; --sf-shadow-md: 0 10px 24px -8px rgba(0, 0, 0, .6); color-scheme: dark;
}
.sf-theme .sf-panel { box-shadow: 0 24px 56px -12px rgba(0, 0, 0, .55), 0 0 0 1px rgba(255, 255, 255, .1); }
.sf-theme .sf-teaser { box-shadow: 0 18px 40px -12px rgba(0, 0, 0, .55), 0 0 0 1px rgba(255, 255, 255, .1); }
.sf-theme .sf-chat-header { background: var(--sf-bg); color: var(--sf-text); border-bottom: 1px solid var(--sf-border); }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-header .sf-avatar { background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px var(--sf-bg); }
.sf-theme :is(.sf-msg-visitor .sf-bubble, .sf-btn-primary, .sf-send, .sf-avatar) { box-shadow: none; }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing { background: #24272e; }
.sf-theme .sf-msg-operator .sf-avatar { background: #24272e; }
.sf-theme :is(.sf-btn-danger, .sf-tag:not(.sf-tag-muted)) { background: #c62828; color: #fff; }
.sf-theme .sf-gallery-nav { color: #111827; }
.sf-theme .sf-star:not(.sf-star-on) { color: #4b505b; }
.sf-theme .sf-sheet-head::before { background: #4b505b; }
.sf-theme :is(.sf-messages, .sf-chats, .sf-sheet-body, .sf-carousel) { scrollbar-color: rgba(255, 255, 255, .25) transparent; }
',
         N'send', 0, N'#1c1e23', 0, 4, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'glass')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'glass', N'Cam', N'Buzlu cam pencere, açılışta ürün kartları', N'#111111',
         N'/* Cam: buzlu cam pencere (arkasındaki site bulanık görünür), renkli başlık yok, yuvarlak beyaz düğmeler, hap biçimli yazma
   alanı; açılışta ürün kartları (.sf-showcase). Düğme vurgu renginde yarı saydamdır; çubuk biçiminde simge yazının solundadır */
.sf-theme { --sf-gradient: var(--sf-accent); --sf-glass: rgba(255, 255, 255, .78); --sf-hero-ink: #5b5f66; }
.sf-theme .sf-launcher {
  background: var(--sf-accent); background: color-mix(in srgb, var(--sf-accent) 78%, transparent);
  -webkit-backdrop-filter: blur(12px); backdrop-filter: blur(12px);
  box-shadow: 0 2px 2px -1px rgba(0, 0, 0, .05), 0 4px 8px -2px rgba(0, 0, 0, .06), 0 5px 16px -2.5px rgba(0, 0, 0, .08), 0 0 0 1px rgba(0, 0, 0, .08);
}
.sf-theme .sf-launcher:hover { box-shadow: 0 12px 26px -10px rgba(0, 0, 0, .35), 0 0 0 1px rgba(0, 0, 0, .08); }
.sf-theme.sf-bar .sf-launcher, .sf-theme.sf-bar .sf-spot {
  min-width: 0; height: 50px; padding: 0 18px; border-radius: 12px; flex-direction: row-reverse; justify-content: center; gap: 8px;
}
.sf-theme.sf-bar .sf-launcher::after { border-radius: 12px; }
.sf-theme .sf-launcher-title { font-size: 15px; font-weight: 500; letter-spacing: 0; text-transform: none; }
@media (min-width: 481px) { .sf-theme .sf-panel { width: 440px; border-radius: 16px; } }
.sf-theme .sf-panel {
  background: radial-gradient(90% 60% at 50% 0%, rgba(255, 255, 255, .9), transparent), radial-gradient(90% 60% at 50% 100%, rgba(255, 255, 255, .9), transparent), var(--sf-glass);
  -webkit-backdrop-filter: blur(24px) saturate(1.6); backdrop-filter: blur(24px) saturate(1.6);
  box-shadow: 0 24px 56px -12px rgba(0, 0, 0, .3), inset 0 0 0 1px rgba(255, 255, 255, .7);
}
@supports not ((backdrop-filter: blur(1px)) or (-webkit-backdrop-filter: blur(1px))) { .sf-theme .sf-panel { --sf-glass: rgba(255, 255, 255, .97); } }
.sf-theme .sf-header { background: transparent; color: var(--sf-text); }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-list-header { border-bottom-color: rgba(0, 0, 0, .06); }
.sf-theme .sf-header .sf-avatar { width: 36px; height: 36px; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme .sf-header .sf-avatar .sf-icon svg { width: 18px; height: 18px; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px #fff; }
.sf-theme .sf-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme .sf-head-actions { gap: 8px; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back) {
  border-radius: 50%; background: #fff; color: #3b3b3b; box-shadow: 0 2px 6px rgba(0, 0, 0, .06), 0 0 0 1px rgba(0, 0, 0, .04);
}
.sf-theme .sf-header .sf-icon-btn:not(.sf-back):hover { background: #fff; color: var(--sf-text); box-shadow: 0 4px 12px rgba(0, 0, 0, .1), 0 0 0 1px rgba(0, 0, 0, .06); }
.sf-theme .sf-header .sf-back:hover { background: rgba(0, 0, 0, .05); }
.sf-theme .sf-header .sf-icon-btn .sf-icon svg { width: 16px; height: 16px; }
.sf-theme :is(.sf-messages, .sf-composer, .sf-list-foot) { background: transparent; }
.sf-theme :is(.sf-composer, .sf-list-foot) { border-top-color: transparent; }
.sf-theme :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { display: none; }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing {
  background: rgba(255, 255, 255, .92); box-shadow: 0 1px 2px rgba(0, 0, 0, .04), 0 0 0 1px rgba(0, 0, 0, .04);
}
.sf-theme .sf-msg-visitor .sf-bubble { box-shadow: none; }
.sf-theme .sf-thread > .sf-shortcuts { padding-left: 0; }
.sf-theme .sf-shortcut {
  min-height: 36px; padding: 7px 14px; border-color: rgba(0, 0, 0, .1); border-radius: 999px; background: rgba(255, 255, 255, .9);
  color: var(--sf-text); font-weight: 500; box-shadow: 0 1px 2px rgba(0, 0, 0, .04);
}
.sf-theme .sf-shortcut:hover { border-color: rgba(0, 0, 0, .3); }
.sf-theme .sf-shortcut .sf-icon { color: var(--sf-muted); }
.sf-theme .sf-composer-box {
  padding: 6px 6px 6px 18px; border-color: rgba(0, 0, 0, .08); border-radius: 26px; background: #fff;
  box-shadow: 0 6px 20px -8px rgba(0, 0, 0, .18), inset 0 -1px 2px rgba(0, 0, 0, .04);
}
.sf-theme .sf-composer-box:focus-within { border-color: rgba(0, 0, 0, .2); background: #fff; box-shadow: 0 6px 20px -8px rgba(0, 0, 0, .18), 0 0 0 4px var(--sf-accent-ring); }
.sf-theme .sf-send { box-shadow: none; }
.sf-theme .sf-hero { flex-direction: row; align-items: center; gap: 14px; padding: 6px 2px 4px; text-align: left; }
.sf-theme .sf-hero > .sf-avatar { display: none; }
.sf-theme .sf-hero-copy { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 6px; }
.sf-theme .sf-hero-title { color: var(--sf-hero-ink); font-size: 22px; line-height: 1.25; letter-spacing: -.01em; }
.sf-theme .sf-hero-text { max-width: none; color: var(--sf-text); font-size: 13.5px; }
',
         N'up', 0, NULL, 1, 5, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'classic-refined')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'classic-refined', N'Klasik Rafine', N'Düz renk başlık, balonsuz cevaplar', N'#0b6bcb',
         N'/* Klasik Rafine: düz renk başlık, balonsuz cevaplar, kapsül yönlendirmeler ve yüzen yazma alanı */
.sf-theme { --sf-gradient: var(--sf-accent); }
@media (min-width: 481px) {
  .sf-theme .sf-panel { border-radius: 24px; box-shadow: 0 30px 60px -20px rgba(16, 24, 40, .35), 0 0 0 1px rgba(16, 24, 40, .06); }
}
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-chat-header .sf-avatar { width: 40px; height: 40px; background: rgba(255, 255, 255, .16); box-shadow: none; }
.sf-theme .sf-chat-header .sf-online { box-shadow: 0 0 0 2px var(--sf-accent); }
.sf-theme .sf-chat-header .sf-title { font-size: 15.5px; font-weight: 650; letter-spacing: -.01em; }
.sf-theme .sf-header .sf-icon-btn { border-radius: 50%; }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme .sf-thread { gap: 16px; }
.sf-theme :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { width: 28px; height: 28px; background: var(--sf-accent-soft); color: var(--sf-accent); box-shadow: none; }
.sf-theme .sf-msg-operator > .sf-avatar { background: var(--sf-soft); color: var(--sf-text); }
.sf-theme .sf-msg-assistant .sf-bubble { max-width: 100%; padding: 3px 0 0; border-radius: 0; background: transparent; box-shadow: none; font-size: 14.5px; line-height: 1.55; }
.sf-theme .sf-typing { padding-left: 0; padding-right: 0; background: transparent; box-shadow: none; }
.sf-theme .sf-msg-operator .sf-bubble { background: var(--sf-soft); box-shadow: none; }
.sf-theme .sf-msg-visitor .sf-bubble { padding: 10px 15px; border-radius: 20px 20px 6px 20px; box-shadow: none; font-size: 14.5px; }
.sf-theme .sf-thread > .sf-shortcuts { padding-left: 38px; }
.sf-theme .sf-shortcut { min-height: 36px; padding: 7px 14px; border-color: #e1e4ea; border-radius: 999px; background: var(--sf-bg); color: var(--sf-text); font-weight: 500; }
.sf-theme .sf-shortcut .sf-icon { color: var(--sf-accent); }
.sf-theme .sf-shortcut:hover { border-color: var(--sf-accent); }
.sf-theme :is(.sf-btn, .sf-chip) { border-radius: 999px; }
.sf-theme :is(.sf-btn-primary, .sf-send, .sf-avatar, .sf-teaser-icon) { box-shadow: none; }
.sf-theme .sf-card { border-color: #eceef2; border-radius: 18px; box-shadow: none; }
.sf-theme .sf-product { padding: 6px; }
.sf-theme .sf-product-media { border-bottom: 0; border-radius: 13px; }
.sf-theme .sf-product-body { padding: 10px 6px 4px; }
.sf-theme .sf-composer { padding-top: 8px; border-top-color: transparent; }
.sf-theme .sf-composer-box { border-color: #e1e4ea; background: var(--sf-bg); box-shadow: 0 10px 24px -14px rgba(16, 24, 40, .35); }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 999px; }
',
         N'up', 0, NULL, 0, 6, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'classic-frame')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'classic-frame', N'Klasik Çerçeve', N'Renkli çerçeve, içinde beyaz sayfa', N'#0b6bcb',
         N'/* Klasik Çerçeve: pencere firmanın renginde, sohbet içinde beyaz bir sayfa gibi durur */
.sf-theme { --sf-gradient: var(--sf-accent); --sf-soft: #f1f3f6; }
.sf-theme .sf-panel { background: var(--sf-accent); }
@media (min-width: 481px) { .sf-theme .sf-panel { border-radius: 24px; } }
.sf-theme :is(.sf-chat-header, .sf-list-header) { background: transparent; color: var(--sf-accent-text); border-bottom-color: transparent; }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-header .sf-avatar { border-radius: 14px; background: #fff; color: var(--sf-accent); box-shadow: none; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px var(--sf-accent); }
.sf-theme .sf-list-header .sf-subtitle { color: inherit; opacity: .88; }
.sf-theme .sf-head-actions { gap: 6px; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back) { border-radius: 12px; background: rgba(255, 255, 255, .14); color: inherit; }
.sf-theme .sf-header .sf-icon-btn:hover { background: rgba(255, 255, 255, .24); color: inherit; }
.sf-theme :is(.sf-messages, .sf-chats) { margin: 0 8px; border-radius: 20px 20px 0 0; background: var(--sf-bg); }
.sf-theme :is(.sf-composer, .sf-list-foot) { margin: 0 8px 8px; border-top-color: transparent; border-radius: 0 0 20px 20px; }
.sf-theme :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { display: none; }
.sf-theme .sf-thread > .sf-shortcuts { padding-left: 0; }
.sf-theme .sf-msg-assistant .sf-bubble, .sf-theme .sf-typing { background: var(--sf-soft); border-radius: 18px 18px 18px 6px; box-shadow: none; }
.sf-theme .sf-msg-operator .sf-bubble { background: var(--sf-soft); box-shadow: none; }
.sf-theme .sf-msg-visitor .sf-bubble { border-radius: 18px 18px 6px 18px; box-shadow: none; }
.sf-theme .sf-shortcut { min-height: 36px; padding: 7px 14px; border-color: transparent; border-radius: 999px; }
.sf-theme :is(.sf-btn-primary, .sf-send, .sf-teaser-icon) { box-shadow: none; }
.sf-theme .sf-card { border-color: #eceef2; box-shadow: none; }
.sf-theme .sf-composer-box { border-color: transparent; border-radius: 16px; background: var(--sf-soft); }
.sf-theme .sf-composer-box:focus-within { border-color: var(--sf-accent); background: var(--sf-bg); }
.sf-theme :is(.sf-send, .sf-attach) { border-radius: 12px; }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 12px; }
',
         N'send', 0, NULL, 0, 7, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'boutique-refined')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'boutique-refined', N'Butik Rafine', N'Beyaz başlık, liste yönlendirmeler', N'#0a0a0a',
         N'/* Butik: düz renk başlık, keskin köşeler, ince yazı; asistan simgesi yok */
.sf-theme {
  --sf-text: #0a0a0a; --sf-muted: #616161; --sf-border: #d4d4d4; --sf-soft: #f6f6f6; --sf-gradient: var(--sf-accent);
  --sf-shadow-sm: none; --sf-shadow-md: none;
  font-family: "Helvetica Neue", "Segoe UI", Roboto, Helvetica, Arial, sans-serif; font-weight: 300;
}
.sf-theme :is(.sf-teaser, .sf-teaser::after, .sf-bubble, .sf-typing, .sf-card, .sf-btn, .sf-shortcut, .sf-input, .sf-select, .sf-send, .sf-attach,
  .sf-icon-btn, .sf-chip, .sf-option, .sf-return-item, .sf-stepper, .sf-stepper button, .sf-thumb, .sf-thumb-btn, .sf-gallery-track, .sf-gallery-nav, .sf-tag, .sf-facts, .sf-pre,
  .sf-notice, .sf-changes, .sf-stock, .sf-viewed, .sf-viewed-img, .sf-photo, .sf-photo-thumb img, .sf-doc-thumb, .sf-photo-missing, .sf-video, .sf-file, .sf-voice, .sf-voice-btn, .sf-recorder, .sf-reactions, .sf-reacted, .sf-preview, .sf-quote, .sf-system, .sf-sheet, .sf-page,
  .sf-chat-open, .sf-chat-count, .sf-card-title .sf-icon, .sf-composer-box) { border-radius: 0; }
.sf-theme :is(.sf-panel, .sf-page-fit, .sf-size-badge, .sf-tryon-img, .sf-tryon-preview img) { border-radius: 0; }
.sf-theme :is(.sf-btn-primary, .sf-btn-primary:hover, .sf-send, .sf-avatar, .sf-teaser-icon, .sf-tag, .sf-result-icon) { box-shadow: none; }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-chat-header { padding-left: 10px; }
.sf-theme .sf-chat-header .sf-title { font-size: 16px; font-weight: 400; letter-spacing: .05em; text-transform: uppercase; }
.sf-theme :is(.sf-chat-header .sf-avatar, .sf-chat-header .sf-subtitle, .sf-list-header .sf-avatar, .sf-hero, .sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar, .sf-chat .sf-avatar) { display: none; }
.sf-theme.sf-has-logo .sf-chat-header .sf-avatar { display: inline-flex; border-radius: 0; background: transparent; }
.sf-theme.sf-has-logo .sf-chat-header .sf-online { display: none; }
.sf-theme.sf-has-subtitle .sf-chat-header .sf-subtitle { display: block; }
.sf-theme .sf-list-header { background: var(--sf-bg); }
.sf-theme .sf-icon svg { stroke-width: 1.4; }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme .sf-thread { padding-left: 16px; padding-right: 16px; }
.sf-theme .sf-msg .sf-bubble { padding: 12px 14px; }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing { border: 1px solid var(--sf-border); }
.sf-theme .sf-msg-visitor .sf-bubble { box-shadow: none; }
.sf-theme .sf-meta, .sf-theme .sf-sender, .sf-theme .sf-feedback-btn:first-child { padding-left: 0; }
.sf-theme :is(strong, .sf-title, .sf-card-title, .sf-chat-title, .sf-product-name, .sf-line-name, .sf-detail-name, .sf-option-name, .sf-total, .sf-sheet-head, .sf-page-title) { font-weight: 500; }
.sf-theme :is(.sf-price, .sf-detail .sf-price) { font-weight: 400; }
/* Küçük gri yazı ince yazıda silik kalır. */
.sf-theme :is(.sf-muted, .sf-meta, .sf-subtitle, .sf-chat-sub, .sf-feedback-btn, .sf-footnote, .sf-powered) { font-weight: 400; }
.sf-theme :is(.sf-btn, .sf-shortcut, .sf-chip, .sf-petal, .sf-teaser-body) { font-weight: 400; letter-spacing: .04em; }
.sf-theme .sf-thread > .sf-shortcuts { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; padding-left: 0; }
.sf-theme .sf-thread > .sf-shortcuts > :last-child:nth-child(odd) { grid-column: 1 / -1; }
.sf-theme .sf-shortcut {
  min-height: 48px; justify-content: center; padding: 8px 12px; border-color: var(--sf-border); background: var(--sf-bg); color: var(--sf-text);
  font-size: 13px; text-align: center;
}
.sf-theme .sf-shortcut:hover { border-color: var(--sf-accent); }
.sf-theme .sf-thread .sf-shortcut .sf-icon { display: none; }
.sf-theme .sf-composer { border-top-color: transparent; }
.sf-theme .sf-composer-box { padding: 8px 0 0; border: 0; border-top: 1px solid var(--sf-text); background: transparent; }
.sf-theme .sf-composer-box:focus-within { border-color: var(--sf-accent); background: transparent; box-shadow: none; }
.sf-theme .sf-send { width: 44px; height: 44px; }
.sf-theme .sf-send:not(:disabled):hover { transform: none; opacity: .85; }
.sf-theme .sf-attach { height: 44px; }
.sf-theme .sf-product:hover { transform: none; border-color: var(--sf-accent); }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 0; }

/* Butik Rafine: beyaz başlık ve ortalı ad, yönlendirmeler liste satırı, balonsuz cevaplar, çerçeveli yazma alanı */
.sf-theme .sf-chat-header { background: var(--sf-bg); color: var(--sf-text); border-bottom: 1px solid var(--sf-border); }
.sf-theme .sf-chat-header .sf-icon-btn:hover { background: var(--sf-soft); }
.sf-theme .sf-chat-header .sf-head-text { align-items: center; text-align: center; }
.sf-theme .sf-chat-header .sf-title { font-size: 13px; font-weight: 500; letter-spacing: .16em; }
.sf-theme .sf-msg-assistant .sf-bubble { padding: 0; border: 0; background: transparent; font-size: 14.5px; line-height: 1.6; }
.sf-theme .sf-typing { padding-left: 0; border: 0; background: transparent; }
.sf-theme .sf-thread > .sf-shortcuts { display: flex; flex-direction: column; gap: 0; border-top: 1px solid var(--sf-border); }
.sf-theme .sf-thread .sf-shortcut {
  min-height: 44px; justify-content: space-between; padding: 0 2px; border: 0; border-bottom: 1px solid var(--sf-border); background: transparent;
  font-size: 12px; font-weight: 500; letter-spacing: .1em; text-align: left; text-transform: uppercase;
}
.sf-theme .sf-thread .sf-shortcut::after { content: ''→''; flex: none; color: var(--sf-muted); letter-spacing: 0; }
.sf-theme .sf-thread .sf-shortcut:hover { border-color: var(--sf-border); color: var(--sf-accent); }
.sf-theme .sf-product .sf-btn-primary { border-color: var(--sf-text); background: var(--sf-bg); color: var(--sf-text); font-size: 11px; font-weight: 500; letter-spacing: .14em; text-transform: uppercase; }
.sf-theme .sf-product .sf-btn-primary:hover:not(:disabled) { border-color: var(--sf-text); background: var(--sf-text); color: var(--sf-bg); filter: none; }
.sf-theme .sf-composer-box { padding: 0 0 0 12px; border: 1px solid var(--sf-text); background: transparent; }
.sf-theme .sf-composer-box.sf-has-attach { padding-left: 0; }
.sf-theme .sf-composer-box:focus-within { border-color: var(--sf-accent); }
',
         N'up', 1, NULL, 0, 8, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'boutique-editorial')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'boutique-editorial', N'Butik Editoryal', N'Serif başlık, kâğıt zemin', N'#1a1a1a',
         N'/* Butik: düz renk başlık, keskin köşeler, ince yazı; asistan simgesi yok */
.sf-theme {
  --sf-text: #0a0a0a; --sf-muted: #616161; --sf-border: #d4d4d4; --sf-soft: #f6f6f6; --sf-gradient: var(--sf-accent);
  --sf-shadow-sm: none; --sf-shadow-md: none;
  font-family: "Helvetica Neue", "Segoe UI", Roboto, Helvetica, Arial, sans-serif; font-weight: 300;
}
.sf-theme :is(.sf-teaser, .sf-teaser::after, .sf-bubble, .sf-typing, .sf-card, .sf-btn, .sf-shortcut, .sf-input, .sf-select, .sf-send, .sf-attach,
  .sf-icon-btn, .sf-chip, .sf-option, .sf-return-item, .sf-stepper, .sf-stepper button, .sf-thumb, .sf-thumb-btn, .sf-gallery-track, .sf-gallery-nav, .sf-tag, .sf-facts, .sf-pre,
  .sf-notice, .sf-changes, .sf-stock, .sf-viewed, .sf-viewed-img, .sf-photo, .sf-photo-thumb img, .sf-doc-thumb, .sf-photo-missing, .sf-video, .sf-file, .sf-voice, .sf-voice-btn, .sf-recorder, .sf-reactions, .sf-reacted, .sf-preview, .sf-quote, .sf-system, .sf-sheet, .sf-page,
  .sf-chat-open, .sf-chat-count, .sf-card-title .sf-icon, .sf-composer-box) { border-radius: 0; }
.sf-theme :is(.sf-panel, .sf-page-fit, .sf-size-badge, .sf-tryon-img, .sf-tryon-preview img) { border-radius: 0; }
.sf-theme :is(.sf-btn-primary, .sf-btn-primary:hover, .sf-send, .sf-avatar, .sf-teaser-icon, .sf-tag, .sf-result-icon) { box-shadow: none; }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-chat-header { padding-left: 10px; }
.sf-theme .sf-chat-header .sf-title { font-size: 16px; font-weight: 400; letter-spacing: .05em; text-transform: uppercase; }
.sf-theme :is(.sf-chat-header .sf-avatar, .sf-chat-header .sf-subtitle, .sf-list-header .sf-avatar, .sf-hero, .sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar, .sf-chat .sf-avatar) { display: none; }
.sf-theme.sf-has-logo .sf-chat-header .sf-avatar { display: inline-flex; border-radius: 0; background: transparent; }
.sf-theme.sf-has-logo .sf-chat-header .sf-online { display: none; }
.sf-theme.sf-has-subtitle .sf-chat-header .sf-subtitle { display: block; }
.sf-theme .sf-list-header { background: var(--sf-bg); }
.sf-theme .sf-icon svg { stroke-width: 1.4; }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme .sf-thread { padding-left: 16px; padding-right: 16px; }
.sf-theme .sf-msg .sf-bubble { padding: 12px 14px; }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing { border: 1px solid var(--sf-border); }
.sf-theme .sf-msg-visitor .sf-bubble { box-shadow: none; }
.sf-theme .sf-meta, .sf-theme .sf-sender, .sf-theme .sf-feedback-btn:first-child { padding-left: 0; }
.sf-theme :is(strong, .sf-title, .sf-card-title, .sf-chat-title, .sf-product-name, .sf-line-name, .sf-detail-name, .sf-option-name, .sf-total, .sf-sheet-head, .sf-page-title) { font-weight: 500; }
.sf-theme :is(.sf-price, .sf-detail .sf-price) { font-weight: 400; }
/* Küçük gri yazı ince yazıda silik kalır. */
.sf-theme :is(.sf-muted, .sf-meta, .sf-subtitle, .sf-chat-sub, .sf-feedback-btn, .sf-footnote, .sf-powered) { font-weight: 400; }
.sf-theme :is(.sf-btn, .sf-shortcut, .sf-chip, .sf-petal, .sf-teaser-body) { font-weight: 400; letter-spacing: .04em; }
.sf-theme .sf-thread > .sf-shortcuts { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; padding-left: 0; }
.sf-theme .sf-thread > .sf-shortcuts > :last-child:nth-child(odd) { grid-column: 1 / -1; }
.sf-theme .sf-shortcut {
  min-height: 48px; justify-content: center; padding: 8px 12px; border-color: var(--sf-border); background: var(--sf-bg); color: var(--sf-text);
  font-size: 13px; text-align: center;
}
.sf-theme .sf-shortcut:hover { border-color: var(--sf-accent); }
.sf-theme .sf-thread .sf-shortcut .sf-icon { display: none; }
.sf-theme .sf-composer { border-top-color: transparent; }
.sf-theme .sf-composer-box { padding: 8px 0 0; border: 0; border-top: 1px solid var(--sf-text); background: transparent; }
.sf-theme .sf-composer-box:focus-within { border-color: var(--sf-accent); background: transparent; box-shadow: none; }
.sf-theme .sf-send { width: 44px; height: 44px; }
.sf-theme .sf-send:not(:disabled):hover { transform: none; opacity: .85; }
.sf-theme .sf-attach { height: 44px; }
.sf-theme .sf-product:hover { transform: none; border-color: var(--sf-accent); }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 0; }

/* Butik Editoryal: kâğıt zemin, serif başlık ve cevaplar, numaralı yönlendirmeler, çizgi yazma alanı. Serif yazı tipi sitede
   yoksa Georgia kullanılır (tema dışarıdan yazı tipi yüklemez). */
.sf-theme {
  --sf-bg: #f7f5f1; --sf-soft: #efebe4; --sf-border: #d9d3c8; --sf-text: #1a1a1a; --sf-muted: #5f5a52;
  --sf-serif: "Cormorant Garamond", "Playfair Display", Georgia, "Times New Roman", serif;
}
.sf-theme .sf-chat-header { background: var(--sf-bg); color: var(--sf-text); border-bottom: 1px solid var(--sf-border); }
.sf-theme .sf-chat-header .sf-icon-btn:hover { background: var(--sf-soft); }
.sf-theme .sf-chat-header .sf-head-text { align-items: center; text-align: center; }
.sf-theme .sf-chat-header .sf-title { font-family: var(--sf-serif); font-size: 23px; font-weight: 500; line-height: 1.15; letter-spacing: 0; text-transform: none; }
.sf-theme.sf-has-subtitle .sf-chat-header .sf-subtitle { margin-top: 2px; font-size: 10px; font-weight: 500; letter-spacing: .2em; text-transform: uppercase; }
.sf-theme .sf-msg-assistant .sf-bubble { padding: 0; border: 0; background: transparent; font-family: var(--sf-serif); font-size: 17px; line-height: 1.45; }
.sf-theme .sf-typing { padding-left: 0; border: 0; background: transparent; }
.sf-theme .sf-msg-visitor .sf-bubble { padding: 10px 16px; }
.sf-theme .sf-thread > .sf-shortcuts { display: flex; flex-direction: column; gap: 0; border-top: 1px solid var(--sf-border); counter-reset: sf-shortcut; }
.sf-theme .sf-thread .sf-shortcut {
  min-height: 44px; justify-content: flex-start; gap: 14px; padding: 0; border: 0; border-bottom: 1px solid var(--sf-border); background: transparent;
  font-size: 13px; letter-spacing: .02em; text-align: left;
}
.sf-theme .sf-thread .sf-shortcut::before {
  counter-increment: sf-shortcut; content: counter(sf-shortcut, decimal-leading-zero); width: 22px; flex: none;
  color: var(--sf-muted); font-family: var(--sf-serif); font-size: 16px; font-style: italic;
}
.sf-theme .sf-thread .sf-shortcut:hover { border-color: var(--sf-border); color: var(--sf-accent); }
.sf-theme :is(.sf-product-name, .sf-hero-title) { font-family: var(--sf-serif); font-size: 17px; font-weight: 500; }
.sf-theme .sf-composer-box { padding: 0; border: 0; border-bottom: 1px solid var(--sf-text); background: transparent; }
.sf-theme .sf-composer-box:focus-within { border-color: var(--sf-accent); }
.sf-theme .sf-composer textarea { font-family: var(--sf-serif); font-size: 18px; font-style: italic; }
.sf-theme .sf-send { width: 38px; height: 38px; }
.sf-theme .sf-attach { height: 38px; }
',
         N'up', 1, NULL, 0, 9, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'soft-refined')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'soft-refined', N'Yumuşak Rafine', N'Beyaz başlık, kapsül yazma alanı', N'#0e7c7b',
         N'/* Yumuşak: açık renk başlık, çok yuvarlak hatlar */
.sf-theme { --sf-soft: #f7f8fa; --sf-border: #eaecf0; --sf-gradient: var(--sf-accent); }
.sf-theme .sf-chat-header { background: linear-gradient(var(--sf-accent-soft), var(--sf-accent-soft)), var(--sf-bg); color: var(--sf-text); }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-header .sf-avatar { border-radius: 50%; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px var(--sf-bg); }
.sf-theme .sf-chat-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme .sf-header .sf-icon-btn { border-radius: 50%; }
.sf-theme .sf-chat-header .sf-icon-btn:hover { background: var(--sf-accent-soft); }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme .sf-msg .sf-bubble { padding: 11px 16px; border-radius: 22px; }
.sf-theme .sf-msg-assistant .sf-bubble, .sf-theme .sf-typing { background: var(--sf-accent-soft); border-radius: 22px 22px 22px 6px; box-shadow: none; }
.sf-theme .sf-msg-operator .sf-bubble { background: var(--sf-soft); border-radius: 22px 22px 22px 6px; box-shadow: none; }
.sf-theme .sf-msg-visitor .sf-bubble { border-radius: 22px 22px 6px 22px; box-shadow: none; }
.sf-theme :is(.sf-btn, .sf-shortcut, .sf-chip) { border-radius: 999px; }
.sf-theme .sf-card { border-radius: 22px; }
.sf-theme :is(.sf-input, .sf-select, .sf-option) { border-radius: 16px; }
.sf-theme .sf-composer { border-top-color: transparent; }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 999px; }

/* Yumuşak Rafine: beyaz başlık, açık renk simge, kapsül yazma alanı */
@media (min-width: 481px) { .sf-theme .sf-panel { border-radius: 28px; } }
.sf-theme .sf-chat-header { background: var(--sf-bg); }
.sf-theme .sf-header .sf-avatar { width: 42px; height: 42px; background: var(--sf-accent-soft); color: var(--sf-accent); }
.sf-theme .sf-chat-header .sf-title { font-size: 15.5px; font-weight: 650; letter-spacing: -.01em; }
.sf-theme .sf-head-actions { gap: 6px; }
.sf-theme .sf-chat-header .sf-icon-btn:not(.sf-back) { background: #f2f4f5; color: #374151; }
.sf-theme .sf-chat-header .sf-icon-btn:not(.sf-back):hover { background: var(--sf-accent-soft); color: var(--sf-accent); }
.sf-theme .sf-shortcut { min-height: 38px; padding: 7px 16px; border: 1.5px solid var(--sf-accent-ring); background: var(--sf-bg); }
.sf-theme .sf-card { border-color: #e7eded; box-shadow: none; }
.sf-theme .sf-product { padding: 6px; }
.sf-theme .sf-product-media { border-bottom: 0; border-radius: 17px; }
.sf-theme .sf-product-body { padding: 10px 8px 6px; }
.sf-theme .sf-composer-box { padding: 6px 6px 6px 16px; border-color: transparent; border-radius: 999px; background: #f2f4f5; }
.sf-theme .sf-composer-box.sf-has-attach { padding-left: 6px; }
.sf-theme .sf-composer-box:focus-within { border-color: var(--sf-accent); background: var(--sf-bg); }
.sf-theme .sf-composer-box .sf-attach { background: #fff; box-shadow: 0 1px 3px rgba(16, 40, 40, .12); }
.sf-theme .sf-send { box-shadow: none; }
',
         N'send', 0, NULL, 0, 10, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'soft-pastel')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'soft-pastel', N'Yumuşak Pastel', N'Pastel zemin, yüzen beyaz kartlar', N'#0e7c7b',
         N'/* Yumuşak: açık renk başlık, çok yuvarlak hatlar */
.sf-theme { --sf-soft: #f7f8fa; --sf-border: #eaecf0; --sf-gradient: var(--sf-accent); }
.sf-theme .sf-chat-header { background: linear-gradient(var(--sf-accent-soft), var(--sf-accent-soft)), var(--sf-bg); color: var(--sf-text); }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-header .sf-avatar { border-radius: 50%; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px var(--sf-bg); }
.sf-theme .sf-chat-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme .sf-header .sf-icon-btn { border-radius: 50%; }
.sf-theme .sf-chat-header .sf-icon-btn:hover { background: var(--sf-accent-soft); }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme .sf-msg .sf-bubble { padding: 11px 16px; border-radius: 22px; }
.sf-theme .sf-msg-assistant .sf-bubble, .sf-theme .sf-typing { background: var(--sf-accent-soft); border-radius: 22px 22px 22px 6px; box-shadow: none; }
.sf-theme .sf-msg-operator .sf-bubble { background: var(--sf-soft); border-radius: 22px 22px 22px 6px; box-shadow: none; }
.sf-theme .sf-msg-visitor .sf-bubble { border-radius: 22px 22px 6px 22px; box-shadow: none; }
.sf-theme :is(.sf-btn, .sf-shortcut, .sf-chip) { border-radius: 999px; }
.sf-theme .sf-card { border-radius: 22px; }
.sf-theme :is(.sf-input, .sf-select, .sf-option) { border-radius: 16px; }
.sf-theme .sf-composer { border-top-color: transparent; }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 999px; }

/* Yumuşak Pastel: firmanın renginde açık zemin; balonlar, yönlendirmeler ve yazma alanı üstünde yüzen beyaz kartlar */
.sf-theme .sf-panel { background: linear-gradient(var(--sf-accent-soft), var(--sf-accent-soft)), var(--sf-bg); }
@media (min-width: 481px) { .sf-theme .sf-panel { border-radius: 28px; } }
.sf-theme :is(.sf-chat-header, .sf-list-header, .sf-messages, .sf-chats, .sf-composer, .sf-list-foot) { background: transparent; }
.sf-theme .sf-list-header { border-bottom-color: transparent; }
.sf-theme :is(.sf-composer, .sf-list-foot) { border-top-color: transparent; }
.sf-theme .sf-header .sf-avatar { width: 42px; height: 42px; background: var(--sf-bg); color: var(--sf-accent); box-shadow: 0 6px 16px -8px rgba(15, 60, 60, .35); }
.sf-theme .sf-chat-header .sf-title { font-size: 15.5px; font-weight: 650; letter-spacing: -.01em; }
.sf-theme .sf-head-actions { gap: 6px; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back) { background: var(--sf-bg); color: #374151; box-shadow: 0 2px 8px -2px rgba(15, 40, 40, .15); }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back):hover { background: var(--sf-bg); color: var(--sf-accent); }
.sf-theme .sf-header .sf-back:hover { background: rgba(255, 255, 255, .6); }
.sf-theme :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { display: none; }
.sf-theme .sf-msg-assistant .sf-bubble, .sf-theme .sf-msg-operator .sf-bubble, .sf-theme .sf-typing {
  background: var(--sf-bg); border-radius: 22px 22px 22px 8px; box-shadow: 0 4px 14px -8px rgba(15, 40, 40, .25);
}
.sf-theme .sf-msg-visitor .sf-bubble { border-radius: 22px 22px 8px 22px; }
.sf-theme .sf-thread > .sf-shortcuts { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px; padding-left: 0; }
.sf-theme .sf-thread > .sf-shortcuts > :last-child:nth-child(odd) { grid-column: 1 / -1; }
.sf-theme .sf-thread .sf-shortcut {
  min-height: 52px; padding: 8px 12px; border: 0; border-radius: 18px; background: var(--sf-bg); color: var(--sf-text); font-size: 13px;
  box-shadow: 0 4px 14px -8px rgba(15, 40, 40, .25);
}
.sf-theme .sf-thread .sf-shortcut .sf-icon { width: 30px; height: 30px; align-items: center; justify-content: center; border-radius: 50%; background: var(--sf-accent-soft); color: var(--sf-accent); }
.sf-theme .sf-thread .sf-shortcut:hover { box-shadow: 0 0 0 2px var(--sf-accent-ring); }
.sf-theme .sf-card { border-color: transparent; box-shadow: 0 6px 18px -10px rgba(15, 40, 40, .3); }
.sf-theme .sf-product { padding: 6px; }
.sf-theme .sf-product-media { border-bottom: 0; border-radius: 17px; }
.sf-theme .sf-composer-box { padding: 6px 6px 6px 16px; border-color: transparent; border-radius: 999px; background: var(--sf-bg); box-shadow: 0 10px 26px -14px rgba(16, 40, 40, .4); }
.sf-theme .sf-composer-box.sf-has-attach { padding-left: 6px; }
.sf-theme .sf-composer-box:focus-within { border-color: var(--sf-accent); background: var(--sf-bg); }
.sf-theme .sf-send { box-shadow: none; }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 18px; }
',
         N'send', 0, NULL, 0, 11, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'dark-refined')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'dark-refined', N'Koyu Rafine', N'Derin siyah, balonsuz cevaplar', N'#4f9cf0',
         N'/* Koyu Rafine: derin siyah zemin, balonsuz cevaplar, gri soru balonu; vurgu rengi zeminde okunacak kadar açılır */
.sf-theme {
  --sf-text: #e7e9ee; --sf-muted: #9aa1ad; --sf-border: #2a2d34; --sf-bg: #0f1013; --sf-soft: #17191d; --sf-gradient: var(--sf-accent);
  --sf-danger: #ff8f87; --sf-danger-soft: rgba(255, 110, 100, .14); --sf-success: #5dd39e; --sf-success-soft: rgba(93, 211, 158, .12);
  --sf-shadow-sm: none; --sf-shadow-md: 0 10px 24px -8px rgba(0, 0, 0, .6); color-scheme: dark;
}
.sf-theme .sf-panel { box-shadow: 0 30px 60px -20px rgba(0, 0, 0, .7), 0 0 0 1px rgba(255, 255, 255, .08); }
@media (min-width: 481px) { .sf-theme .sf-panel { border-radius: 24px; } }
.sf-theme .sf-chat-header { background: var(--sf-bg); color: var(--sf-text); border-bottom: 1px solid rgba(255, 255, 255, .06); }
.sf-theme .sf-list-header { border-bottom-color: rgba(255, 255, 255, .06); }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-header .sf-avatar { width: 36px; height: 36px; border-radius: 12px; background: var(--sf-accent-soft); color: var(--sf-accent); box-shadow: none; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px var(--sf-bg); }
.sf-theme .sf-chat-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme .sf-header .sf-icon-btn { border-radius: 50%; color: #c4c9d2; }
.sf-theme .sf-header .sf-icon-btn:hover { background: rgba(255, 255, 255, .08); color: var(--sf-text); }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme .sf-thread { gap: 16px; }
.sf-theme :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { width: 26px; height: 26px; border-radius: 9px; background: var(--sf-accent-soft); color: var(--sf-accent); box-shadow: none; }
.sf-theme .sf-msg-assistant .sf-bubble { max-width: 100%; padding: 2px 0 0; border-radius: 0; background: transparent; font-size: 14.5px; line-height: 1.55; }
.sf-theme .sf-typing { padding-left: 0; padding-right: 0; background: transparent; }
.sf-theme .sf-msg-operator .sf-bubble { background: var(--sf-soft); }
.sf-theme .sf-msg-visitor .sf-bubble { padding: 10px 15px; border-radius: 20px 20px 6px 20px; background: #26282f; color: #f5f6f8; box-shadow: none; }
.sf-theme .sf-thread > .sf-shortcuts { padding-left: 36px; }
.sf-theme .sf-shortcut { min-height: 36px; padding: 7px 14px; border-color: rgba(255, 255, 255, .12); border-radius: 999px; background: rgba(255, 255, 255, .03); color: var(--sf-text); font-weight: 500; }
.sf-theme .sf-shortcut .sf-icon { color: var(--sf-accent); }
.sf-theme .sf-shortcut:hover { border-color: var(--sf-accent); }
.sf-theme :is(.sf-btn-primary, .sf-send, .sf-avatar, .sf-teaser-icon) { box-shadow: none; }
.sf-theme :is(.sf-btn, .sf-chip) { border-radius: 999px; }
.sf-theme .sf-card { border-color: rgba(255, 255, 255, .07); border-radius: 18px; background: var(--sf-soft); }
.sf-theme .sf-product { padding: 6px; }
.sf-theme .sf-product-media { border-bottom: 0; border-radius: 13px; }
.sf-theme .sf-product-body { padding: 10px 6px 4px; }
.sf-theme .sf-composer { padding-top: 8px; border-top-color: transparent; }
.sf-theme .sf-composer-box { border-color: rgba(255, 255, 255, .1); background: var(--sf-soft); }
.sf-theme .sf-teaser { box-shadow: 0 18px 40px -12px rgba(0, 0, 0, .55), 0 0 0 1px rgba(255, 255, 255, .1); }
.sf-theme :is(.sf-btn-danger, .sf-tag:not(.sf-tag-muted)) { background: #c62828; color: #fff; }
.sf-theme .sf-gallery-nav { color: #111827; }
.sf-theme .sf-star:not(.sf-star-on) { color: #4b505b; }
.sf-theme .sf-sheet-head::before { background: #4b505b; }
.sf-theme :is(.sf-messages, .sf-chats, .sf-sheet-body, .sf-carousel) { scrollbar-color: rgba(255, 255, 255, .25) transparent; }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 999px; }
',
         N'up', 0, N'#0f1013', 0, 12, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'dark-cards')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'dark-cards', N'Koyu Kartlar', N'Yüzen başlık ve yazma kartları', N'#4f9cf0',
         N'/* Koyu Kartlar: siyah zemin, yüzen başlık ve yazma kartları, firmanın renginde soru balonu */
.sf-theme {
  --sf-text: #e7e9ee; --sf-muted: #9aa1ad; --sf-border: #24272d; --sf-bg: #0b0c0e; --sf-soft: #17191d; --sf-gradient: var(--sf-accent);
  --sf-danger: #ff8f87; --sf-danger-soft: rgba(255, 110, 100, .14); --sf-success: #5dd39e; --sf-success-soft: rgba(93, 211, 158, .12);
  --sf-shadow-sm: none; --sf-shadow-md: 0 10px 24px -8px rgba(0, 0, 0, .6); color-scheme: dark;
}
.sf-theme .sf-panel { box-shadow: 0 30px 60px -20px rgba(0, 0, 0, .7), 0 0 0 1px rgba(255, 255, 255, .08); }
@media (min-width: 481px) { .sf-theme .sf-panel { border-radius: 24px; } }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-chat-header {
  margin: 8px 8px 0; padding-left: 8px; padding-right: 8px; border: 1px solid rgba(255, 255, 255, .06); border-radius: 18px;
  background: var(--sf-soft); color: var(--sf-text);
}
.sf-theme .sf-list-header { background: var(--sf-bg); border-bottom-color: rgba(255, 255, 255, .06); }
.sf-theme .sf-header .sf-avatar { width: 38px; height: 38px; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px var(--sf-soft); }
.sf-theme .sf-chat-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme .sf-head-actions { gap: 6px; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back) { border-radius: 50%; background: rgba(255, 255, 255, .06); color: #d6dae1; }
.sf-theme .sf-header .sf-icon-btn:hover { background: rgba(255, 255, 255, .12); color: var(--sf-text); }
.sf-theme .sf-messages { background: var(--sf-bg); }
.sf-theme :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { display: none; }
.sf-theme .sf-thread > .sf-shortcuts { padding-left: 0; }
.sf-theme .sf-msg-assistant .sf-bubble, .sf-theme .sf-msg-operator .sf-bubble, .sf-theme .sf-typing {
  border: 1px solid rgba(255, 255, 255, .06); border-radius: 18px 18px 18px 6px; background: var(--sf-soft); box-shadow: none;
}
.sf-theme .sf-msg-visitor .sf-bubble { border-radius: 18px 18px 6px 18px; font-weight: 500; box-shadow: none; }
.sf-theme .sf-shortcut { min-height: 36px; padding: 7px 14px; border-color: transparent; border-radius: 999px; }
.sf-theme :is(.sf-btn-primary, .sf-send, .sf-avatar, .sf-teaser-icon) { box-shadow: none; }
.sf-theme .sf-card { border-color: rgba(255, 255, 255, .06); border-radius: 18px; background: var(--sf-soft); }
.sf-theme .sf-composer { padding-top: 0; padding-left: 8px; padding-right: 8px; border-top-color: transparent; }
.sf-theme .sf-composer-box { padding: 8px 8px 8px 14px; border-color: rgba(255, 255, 255, .06); border-radius: 18px; background: var(--sf-soft); }
.sf-theme .sf-composer-box.sf-has-attach { padding-left: 8px; }
.sf-theme .sf-composer-box .sf-attach { background: rgba(255, 255, 255, .06); }
.sf-theme .sf-send { border-radius: 12px; }
.sf-theme .sf-list-foot { border-top-color: transparent; }
.sf-theme .sf-teaser { box-shadow: 0 18px 40px -12px rgba(0, 0, 0, .55), 0 0 0 1px rgba(255, 255, 255, .1); }
.sf-theme :is(.sf-btn-danger, .sf-tag:not(.sf-tag-muted)) { background: #c62828; color: #fff; }
.sf-theme .sf-gallery-nav { color: #111827; }
.sf-theme .sf-star:not(.sf-star-on) { color: #4b505b; }
.sf-theme .sf-sheet-head::before { background: #4b505b; }
.sf-theme :is(.sf-messages, .sf-chats, .sf-sheet-body, .sf-carousel) { scrollbar-color: rgba(255, 255, 255, .25) transparent; }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 12px; }
',
         N'send', 0, N'#0b0c0e', 0, 13, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'glass-refined')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'glass-refined', N'Cam Rafine', N'Daha saydam cam, kapsül düğmeler', N'#111111',
         N'/* Cam: buzlu cam pencere (arkasındaki site bulanık görünür), renkli başlık yok, yuvarlak beyaz düğmeler, hap biçimli yazma
   alanı; açılışta ürün kartları (.sf-showcase). Düğme vurgu renginde yarı saydamdır; çubuk biçiminde simge yazının solundadır */
.sf-theme { --sf-gradient: var(--sf-accent); --sf-glass: rgba(255, 255, 255, .78); --sf-hero-ink: #5b5f66; }
.sf-theme .sf-launcher {
  background: var(--sf-accent); background: color-mix(in srgb, var(--sf-accent) 78%, transparent);
  -webkit-backdrop-filter: blur(12px); backdrop-filter: blur(12px);
  box-shadow: 0 2px 2px -1px rgba(0, 0, 0, .05), 0 4px 8px -2px rgba(0, 0, 0, .06), 0 5px 16px -2.5px rgba(0, 0, 0, .08), 0 0 0 1px rgba(0, 0, 0, .08);
}
.sf-theme .sf-launcher:hover { box-shadow: 0 12px 26px -10px rgba(0, 0, 0, .35), 0 0 0 1px rgba(0, 0, 0, .08); }
.sf-theme.sf-bar .sf-launcher, .sf-theme.sf-bar .sf-spot {
  min-width: 0; height: 50px; padding: 0 18px; border-radius: 12px; flex-direction: row-reverse; justify-content: center; gap: 8px;
}
.sf-theme.sf-bar .sf-launcher::after { border-radius: 12px; }
.sf-theme .sf-launcher-title { font-size: 15px; font-weight: 500; letter-spacing: 0; text-transform: none; }
@media (min-width: 481px) { .sf-theme .sf-panel { width: 440px; border-radius: 16px; } }
.sf-theme .sf-panel {
  background: radial-gradient(90% 60% at 50% 0%, rgba(255, 255, 255, .9), transparent), radial-gradient(90% 60% at 50% 100%, rgba(255, 255, 255, .9), transparent), var(--sf-glass);
  -webkit-backdrop-filter: blur(24px) saturate(1.6); backdrop-filter: blur(24px) saturate(1.6);
  box-shadow: 0 24px 56px -12px rgba(0, 0, 0, .3), inset 0 0 0 1px rgba(255, 255, 255, .7);
}
@supports not ((backdrop-filter: blur(1px)) or (-webkit-backdrop-filter: blur(1px))) { .sf-theme .sf-panel { --sf-glass: rgba(255, 255, 255, .97); } }
.sf-theme .sf-header { background: transparent; color: var(--sf-text); }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-list-header { border-bottom-color: rgba(0, 0, 0, .06); }
.sf-theme .sf-header .sf-avatar { width: 36px; height: 36px; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme .sf-header .sf-avatar .sf-icon svg { width: 18px; height: 18px; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px #fff; }
.sf-theme .sf-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme .sf-head-actions { gap: 8px; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back) {
  border-radius: 50%; background: #fff; color: #3b3b3b; box-shadow: 0 2px 6px rgba(0, 0, 0, .06), 0 0 0 1px rgba(0, 0, 0, .04);
}
.sf-theme .sf-header .sf-icon-btn:not(.sf-back):hover { background: #fff; color: var(--sf-text); box-shadow: 0 4px 12px rgba(0, 0, 0, .1), 0 0 0 1px rgba(0, 0, 0, .06); }
.sf-theme .sf-header .sf-back:hover { background: rgba(0, 0, 0, .05); }
.sf-theme .sf-header .sf-icon-btn .sf-icon svg { width: 16px; height: 16px; }
.sf-theme :is(.sf-messages, .sf-composer, .sf-list-foot) { background: transparent; }
.sf-theme :is(.sf-composer, .sf-list-foot) { border-top-color: transparent; }
.sf-theme :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { display: none; }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing {
  background: rgba(255, 255, 255, .92); box-shadow: 0 1px 2px rgba(0, 0, 0, .04), 0 0 0 1px rgba(0, 0, 0, .04);
}
.sf-theme .sf-msg-visitor .sf-bubble { box-shadow: none; }
.sf-theme .sf-thread > .sf-shortcuts { padding-left: 0; }
.sf-theme .sf-shortcut {
  min-height: 36px; padding: 7px 14px; border-color: rgba(0, 0, 0, .1); border-radius: 999px; background: rgba(255, 255, 255, .9);
  color: var(--sf-text); font-weight: 500; box-shadow: 0 1px 2px rgba(0, 0, 0, .04);
}
.sf-theme .sf-shortcut:hover { border-color: rgba(0, 0, 0, .3); }
.sf-theme .sf-shortcut .sf-icon { color: var(--sf-muted); }
.sf-theme .sf-composer-box {
  padding: 6px 6px 6px 18px; border-color: rgba(0, 0, 0, .08); border-radius: 26px; background: #fff;
  box-shadow: 0 6px 20px -8px rgba(0, 0, 0, .18), inset 0 -1px 2px rgba(0, 0, 0, .04);
}
.sf-theme .sf-composer-box:focus-within { border-color: rgba(0, 0, 0, .2); background: #fff; box-shadow: 0 6px 20px -8px rgba(0, 0, 0, .18), 0 0 0 4px var(--sf-accent-ring); }
.sf-theme .sf-send { box-shadow: none; }
.sf-theme .sf-hero { flex-direction: row; align-items: center; gap: 14px; padding: 6px 2px 4px; text-align: left; }
.sf-theme .sf-hero > .sf-avatar { display: none; }
.sf-theme .sf-hero-copy { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 6px; }
.sf-theme .sf-hero-title { color: var(--sf-hero-ink); font-size: 22px; line-height: 1.25; letter-spacing: -.01em; }
.sf-theme .sf-hero-text { max-width: none; color: var(--sf-text); font-size: 13.5px; }

/* Cam Rafine: daha saydam cam, başlık düğmeleri tek kapsülde, cam balonlar ve yönlendirmeler */
.sf-theme { --sf-glass: rgba(255, 255, 255, .55); }
.sf-theme .sf-panel {
  background: linear-gradient(rgba(255, 255, 255, .35), transparent 30%), var(--sf-glass);
  -webkit-backdrop-filter: blur(30px) saturate(1.8); backdrop-filter: blur(30px) saturate(1.8);
  box-shadow: 0 30px 60px -20px rgba(0, 0, 0, .35), inset 0 0 0 1px rgba(255, 255, 255, .7);
}
@media (min-width: 481px) { .sf-theme .sf-panel { border-radius: 26px; } }
.sf-theme .sf-header .sf-avatar { width: 34px; height: 34px; }
.sf-theme .sf-head-actions {
  gap: 0; padding: 3px; border-radius: 999px; background: rgba(255, 255, 255, .78);
  box-shadow: 0 2px 8px -2px rgba(0, 0, 0, .12), inset 0 0 0 1px rgba(255, 255, 255, .9);
}
.sf-theme .sf-header .sf-icon-btn:not(.sf-back) { background: transparent; color: #2b2b2b; box-shadow: none; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back):hover { background: rgba(0, 0, 0, .06); box-shadow: none; }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing {
  border: 1px solid rgba(255, 255, 255, .9); border-radius: 8px 20px 20px 20px; background: rgba(255, 255, 255, .72); box-shadow: 0 4px 14px -8px rgba(0, 0, 0, .2);
}
.sf-theme .sf-msg-visitor .sf-bubble { border-radius: 20px 20px 8px 20px; }
.sf-theme .sf-shortcut { border-color: rgba(255, 255, 255, .95); background: rgba(255, 255, 255, .62); box-shadow: none; }
.sf-theme .sf-shortcut:hover { border-color: rgba(0, 0, 0, .25); }
.sf-theme .sf-card { border-color: rgba(255, 255, 255, .95); border-radius: 20px; background: rgba(255, 255, 255, .72); box-shadow: none; }
.sf-theme .sf-product { padding: 6px; }
.sf-theme .sf-product-media { border-bottom: 0; border-radius: 15px; }
.sf-theme :is(.sf-btn, .sf-chip) { border-radius: 999px; }
.sf-theme .sf-composer-box { border-color: rgba(255, 255, 255, .95); background: rgba(255, 255, 255, .8); box-shadow: 0 10px 26px -12px rgba(0, 0, 0, .3); }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 999px; }
',
         N'up', 0, NULL, 1, 14, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM dbo.StorefrontWidgetThemes WHERE Code = N'glass-smoke')
    INSERT INTO dbo.StorefrontWidgetThemes
        (Id, Code, Name, Description, AccentColor, Css, SendIcon, HasNewChat, DarkSurface, ShowsFeaturedProducts, OrderIndex, IsActive, CreatedDate, UpdatedDate)
    VALUES
        (NEWID(), N'glass-smoke', N'Cam Dumanlı', N'Koyu buzlu cam, beyaz vurgular', N'#ffffff',
         N'/* Cam: buzlu cam pencere (arkasındaki site bulanık görünür), renkli başlık yok, yuvarlak beyaz düğmeler, hap biçimli yazma
   alanı; açılışta ürün kartları (.sf-showcase). Düğme vurgu renginde yarı saydamdır; çubuk biçiminde simge yazının solundadır */
.sf-theme { --sf-gradient: var(--sf-accent); --sf-glass: rgba(255, 255, 255, .78); --sf-hero-ink: #5b5f66; }
.sf-theme .sf-launcher {
  background: var(--sf-accent); background: color-mix(in srgb, var(--sf-accent) 78%, transparent);
  -webkit-backdrop-filter: blur(12px); backdrop-filter: blur(12px);
  box-shadow: 0 2px 2px -1px rgba(0, 0, 0, .05), 0 4px 8px -2px rgba(0, 0, 0, .06), 0 5px 16px -2.5px rgba(0, 0, 0, .08), 0 0 0 1px rgba(0, 0, 0, .08);
}
.sf-theme .sf-launcher:hover { box-shadow: 0 12px 26px -10px rgba(0, 0, 0, .35), 0 0 0 1px rgba(0, 0, 0, .08); }
.sf-theme.sf-bar .sf-launcher, .sf-theme.sf-bar .sf-spot {
  min-width: 0; height: 50px; padding: 0 18px; border-radius: 12px; flex-direction: row-reverse; justify-content: center; gap: 8px;
}
.sf-theme.sf-bar .sf-launcher::after { border-radius: 12px; }
.sf-theme .sf-launcher-title { font-size: 15px; font-weight: 500; letter-spacing: 0; text-transform: none; }
@media (min-width: 481px) { .sf-theme .sf-panel { width: 440px; border-radius: 16px; } }
.sf-theme .sf-panel {
  background: radial-gradient(90% 60% at 50% 0%, rgba(255, 255, 255, .9), transparent), radial-gradient(90% 60% at 50% 100%, rgba(255, 255, 255, .9), transparent), var(--sf-glass);
  -webkit-backdrop-filter: blur(24px) saturate(1.6); backdrop-filter: blur(24px) saturate(1.6);
  box-shadow: 0 24px 56px -12px rgba(0, 0, 0, .3), inset 0 0 0 1px rgba(255, 255, 255, .7);
}
@supports not ((backdrop-filter: blur(1px)) or (-webkit-backdrop-filter: blur(1px))) { .sf-theme .sf-panel { --sf-glass: rgba(255, 255, 255, .97); } }
.sf-theme .sf-header { background: transparent; color: var(--sf-text); }
.sf-theme .sf-header::before, .sf-theme .sf-header::after { content: none; }
.sf-theme .sf-list-header { border-bottom-color: rgba(0, 0, 0, .06); }
.sf-theme .sf-header .sf-avatar { width: 36px; height: 36px; background: var(--sf-accent); color: var(--sf-accent-text); box-shadow: none; }
.sf-theme .sf-header .sf-avatar .sf-icon svg { width: 18px; height: 18px; }
.sf-theme .sf-online { box-shadow: 0 0 0 2px #fff; }
.sf-theme .sf-header .sf-subtitle { color: var(--sf-muted); opacity: 1; }
.sf-theme .sf-head-actions { gap: 8px; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back) {
  border-radius: 50%; background: #fff; color: #3b3b3b; box-shadow: 0 2px 6px rgba(0, 0, 0, .06), 0 0 0 1px rgba(0, 0, 0, .04);
}
.sf-theme .sf-header .sf-icon-btn:not(.sf-back):hover { background: #fff; color: var(--sf-text); box-shadow: 0 4px 12px rgba(0, 0, 0, .1), 0 0 0 1px rgba(0, 0, 0, .06); }
.sf-theme .sf-header .sf-back:hover { background: rgba(0, 0, 0, .05); }
.sf-theme .sf-header .sf-icon-btn .sf-icon svg { width: 16px; height: 16px; }
.sf-theme :is(.sf-messages, .sf-composer, .sf-list-foot) { background: transparent; }
.sf-theme :is(.sf-composer, .sf-list-foot) { border-top-color: transparent; }
.sf-theme :is(.sf-msg > .sf-avatar, .sf-typing-row > .sf-avatar) { display: none; }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing {
  background: rgba(255, 255, 255, .92); box-shadow: 0 1px 2px rgba(0, 0, 0, .04), 0 0 0 1px rgba(0, 0, 0, .04);
}
.sf-theme .sf-msg-visitor .sf-bubble { box-shadow: none; }
.sf-theme .sf-thread > .sf-shortcuts { padding-left: 0; }
.sf-theme .sf-shortcut {
  min-height: 36px; padding: 7px 14px; border-color: rgba(0, 0, 0, .1); border-radius: 999px; background: rgba(255, 255, 255, .9);
  color: var(--sf-text); font-weight: 500; box-shadow: 0 1px 2px rgba(0, 0, 0, .04);
}
.sf-theme .sf-shortcut:hover { border-color: rgba(0, 0, 0, .3); }
.sf-theme .sf-shortcut .sf-icon { color: var(--sf-muted); }
.sf-theme .sf-composer-box {
  padding: 6px 6px 6px 18px; border-color: rgba(0, 0, 0, .08); border-radius: 26px; background: #fff;
  box-shadow: 0 6px 20px -8px rgba(0, 0, 0, .18), inset 0 -1px 2px rgba(0, 0, 0, .04);
}
.sf-theme .sf-composer-box:focus-within { border-color: rgba(0, 0, 0, .2); background: #fff; box-shadow: 0 6px 20px -8px rgba(0, 0, 0, .18), 0 0 0 4px var(--sf-accent-ring); }
.sf-theme .sf-send { box-shadow: none; }
.sf-theme .sf-hero { flex-direction: row; align-items: center; gap: 14px; padding: 6px 2px 4px; text-align: left; }
.sf-theme .sf-hero > .sf-avatar { display: none; }
.sf-theme .sf-hero-copy { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 6px; }
.sf-theme .sf-hero-title { color: var(--sf-hero-ink); font-size: 22px; line-height: 1.25; letter-spacing: -.01em; }
.sf-theme .sf-hero-text { max-width: none; color: var(--sf-text); font-size: 13.5px; }

/* Cam Dumanlı: koyu (dumanlı) buzlu cam, beyaz soru balonu ve düğmeler; vurgu rengi zeminde okunacak kadar açılır */
.sf-theme {
  --sf-glass: rgba(22, 22, 26, .62); --sf-hero-ink: rgba(255, 255, 255, .82);
  --sf-text: #f5f5f7; --sf-muted: rgba(255, 255, 255, .72); --sf-border: rgba(255, 255, 255, .14); --sf-bg: #1d1d22; --sf-soft: rgba(255, 255, 255, .08);
  --sf-danger: #ff8f87; --sf-danger-soft: rgba(255, 110, 100, .14); --sf-success: #5dd39e; --sf-success-soft: rgba(93, 211, 158, .12);
  --sf-shadow-sm: none; --sf-shadow-md: 0 10px 24px -8px rgba(0, 0, 0, .6); color-scheme: dark;
}
.sf-theme .sf-panel {
  background: linear-gradient(rgba(255, 255, 255, .06), transparent 40%), var(--sf-glass);
  -webkit-backdrop-filter: blur(28px) saturate(1.4); backdrop-filter: blur(28px) saturate(1.4);
  box-shadow: 0 30px 60px -20px rgba(0, 0, 0, .55), inset 0 0 0 1px rgba(255, 255, 255, .12);
}
@supports not ((backdrop-filter: blur(1px)) or (-webkit-backdrop-filter: blur(1px))) { .sf-theme .sf-panel { --sf-glass: rgba(22, 22, 26, .96); } }
@media (min-width: 481px) { .sf-theme .sf-panel { border-radius: 26px; } }
.sf-theme .sf-list-header { border-bottom-color: rgba(255, 255, 255, .08); }
.sf-theme .sf-online { box-shadow: 0 0 0 2px #26262b; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back) { background: rgba(255, 255, 255, .1); color: #fff; box-shadow: none; }
.sf-theme .sf-header .sf-icon-btn:not(.sf-back):hover { background: rgba(255, 255, 255, .18); color: #fff; box-shadow: none; }
.sf-theme .sf-header .sf-back:hover { background: rgba(255, 255, 255, .1); }
.sf-theme :is(.sf-msg-assistant, .sf-msg-operator) .sf-bubble, .sf-theme .sf-typing {
  border: 1px solid rgba(255, 255, 255, .1); border-radius: 8px 20px 20px 20px; background: rgba(255, 255, 255, .1); box-shadow: none;
}
.sf-theme .sf-msg-visitor .sf-bubble { border-radius: 20px 20px 8px 20px; }
.sf-theme .sf-shortcut { border-color: rgba(255, 255, 255, .16); background: rgba(255, 255, 255, .08); color: var(--sf-text); box-shadow: none; }
.sf-theme .sf-shortcut:hover { border-color: rgba(255, 255, 255, .4); }
.sf-theme .sf-shortcut .sf-icon { color: var(--sf-muted); }
.sf-theme .sf-card { border-color: rgba(255, 255, 255, .12); border-radius: 20px; background: rgba(255, 255, 255, .08); }
.sf-theme .sf-product { padding: 6px; }
.sf-theme .sf-product-media { border-bottom: 0; border-radius: 15px; }
.sf-theme :is(.sf-btn, .sf-chip) { border-radius: 999px; }
.sf-theme .sf-composer-box { border-color: rgba(255, 255, 255, .16); background: rgba(255, 255, 255, .1); box-shadow: none; }
.sf-theme .sf-composer-box:focus-within { border-color: rgba(255, 255, 255, .4); background: rgba(255, 255, 255, .14); box-shadow: 0 0 0 4px var(--sf-accent-ring); }
.sf-theme .sf-hero-text { color: var(--sf-muted); }
.sf-theme .sf-teaser { box-shadow: 0 18px 40px -12px rgba(0, 0, 0, .55), 0 0 0 1px rgba(255, 255, 255, .1); }
.sf-theme :is(.sf-btn-danger, .sf-tag:not(.sf-tag-muted)) { background: #c62828; color: #fff; }
.sf-theme .sf-gallery-nav { color: #111827; }
.sf-theme .sf-star:not(.sf-star-on) { color: #4b505b; }
.sf-theme .sf-sheet-head::before { background: #4b505b; }
.sf-theme :is(.sf-messages, .sf-chats, .sf-sheet-body, .sf-carousel) { scrollbar-color: rgba(255, 255, 255, .25) transparent; }

/* Ürün sayfasındaki düğmeler */
.sf-page-tool { border-radius: 999px; }
',
         N'up', 0, N'#1d1d22', 1, 15, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
