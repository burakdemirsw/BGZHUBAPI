using System.Text;
using Api.Controllers;
using Api.Common;
using Api.Hubs;
using Api.Middlewares;
using Api.OpenApi;
using Api.Services;
using Application.Services;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Persistance;
using Scalar.AspNetCore;

using Ai.Persistance;
using Extension.Persistance;
using OrderTracking.Persistance;
using System.Security.Claims;
using Wms.Application.Services;
using Wms.Persistance;
using Storefront.Persistance;
using Inbox.Persistance;
using OrderSms.Persistance;
using SmartAlerts.Persistance;
using CartReminder.Persistance;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Api.Common.Models;
using Api.Controllers.OrderTracking;
using Api.Controllers.Storefront;

var builder = WebApplication.CreateBuilder(args);

// Bir arka plan servisinin yakalanmayan hatası API'yi kapatmaz (varsayılanı kapatmaktır; IIS her istekte yeniden açar,
// bütün istekler saniyelerce bekler). Hata loglanır; o servis API yeniden başlayana kadar durur.
builder.Services.Configure<HostOptions>(options =>
    options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);

// Add services to the container.

// CORS policy (SignalR için credentials gerekli) — izinli origin listesi appsettings → Cors:AllowedOrigins
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });

    // Site chatbotu: widget müşterilerin kendi alan adlarından çağrılır; her Origin'e izin verilir, çerez taşınmaz.
    // Hangi sitenin gerçekten izinli olduğu servis katmanında widget'ın alan adı listesiyle kontrol edilir.
    options.AddPolicy(StorefrontChatController.CorsPolicyName, policy =>
    {
        policy.SetIsOriginAllowed(_ => true)
              .WithMethods("POST")
              .WithHeaders("Content-Type");
    });
});

// Müşteriye açık uçlar: IP başına dakikada istek sınırı; her kural ayrı sayılır. Aynı IP'yi birden çok müşteri paylaşabilir
// (mobil operatör, mağaza / ofis ağı). İstemcinin IP'si görünmüyorsa bütün istemciler kuralın ortak sayacındadır
// (LimitPerClient); ortak sınır bugünkü en yoğun dakikanın yaklaşık 10 katıdır (2026-12-22 ölçümü).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        await context.HttpContext.Response.WriteAsJsonAsync(
            ApiResponse<object>.Fail("Çok fazla istek gönderildi; biraz sonra tekrar deneyin.", StatusCodes.Status429TooManyRequests),
            cancellationToken);
    };
    options.AddPolicy(StorefrontChatController.RateLimitPolicyName, httpContext => LimitPerClient(httpContext, 60, 1200));
    // Açık her sohbet dakikada en az 12 kez yoklar; ziyaretçinin mesajıyla aynı sayaçta olsaydı 5 açık sohbet sınırı doldururdu
    options.AddPolicy(StorefrontChatController.BackgroundRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 600, 6000));
    // Ortak sayaç 60 iken 15-17.12'de ~4.000 istek 429 aldı
    options.AddPolicy(StorefrontChatController.SizeAdviceRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 60, 600));
    options.AddPolicy(OrderTrackingController.UsageRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 60, 600));
    // Sipariş takipte doğrulama (SMS kodu ya da telefon numarası): kod / numara denemesi yapılamasın (sipariş başına sınır serviste)
    options.AddPolicy(OrderTrackingController.PhoneVerifyRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 10, 100));
    // Sipariş takipte sipariş arama: sipariş numarası taraması yapılamasın
    options.AddPolicy(OrderTrackingController.LookupRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 30, 300));
    // Sipariş takipte doğrulama SMS'i: SMS yağdırma / masraf (aynı siparişe tekrar gönderim aralığı serviste)
    options.AddPolicy(OrderTrackingController.SmsCodeRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 5, 30));
    // Sipariş takip sayfasının öteki herkese açık uçları (bir sayfa açılışı birkaç istek atar)
    options.AddPolicy(OrderTrackingController.PublicRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 120, 2000));
    options.AddPolicy(OrderTrackingPromotionController.RateLimitPolicyName, httpContext => LimitPerClient(httpContext, 60, 600));
    // API belgesinin girişi: şifre denemesi yapılamasın
    options.AddPolicy(ApiDocsAccess.RateLimitPolicyName, httpContext => LimitPerClient(httpContext, 10, 20));
    // Şifremi unuttum: kod denemesi ve mail yağdırma yapılamasın
    options.AddPolicy(AuthController.PasswordResetRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 10, 30));
    // Giriş: şifre denemesi (aynı ofisten giren birkaç kullanıcı sığar; hesap başına kademeli bekleme LoginAttemptGuard'da)
    options.AddPolicy(AuthController.LoginRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 20, 200));
    // İki adımlı giriş: kod denemesi ve kod maili (kod başına deneme sınırı serviste)
    options.AddPolicy(AuthController.TwoFactorRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 10, 100));
    // Kayıt: her kayıt şirket açar; saatlik sınır
    options.AddPolicy(AuthController.RegisterRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 10, 50, TimeSpan.FromHours(1)));
    options.AddPolicy(AuthController.RefreshTokenRateLimitPolicyName, httpContext => LimitPerClient(httpContext, 60, 1000));

    // İstemcinin gerçek IP'si görünüyorsa IP başına perIpLimit. Görünmüyorsa (adres iç ağdan: ağ geçidi / proxy X-Forwarded-For
    // yazmıyor; 2026-12-22'de bütün istekler 192.168.2.1'den geliyordu) bütün istemciler aynı adresten görünür; IP başına sınır
    // herkesi birlikte sayıp müşterileri engellerdi. O zaman tek ortak sayaç sharedLimit ile yalnız toplu saldırıyı keser.
    static RateLimitPartition<string> LimitPerClient(HttpContext httpContext, int perIpLimit, int sharedLimit, TimeSpan? window = null)
    {
        var ip = ClientIp.Get(httpContext);
        var isShared = ip is null || ClientIp.IsLocalNetwork(ip);
        return RateLimitPartition.GetFixedWindowLimiter(
            isShared ? "shared" : ip!.ToString(),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isShared ? sharedLimit : perIpLimit,
                Window = window ?? TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
    }
});

// SignalR
builder.Services.AddSignalR();
builder.Services.AddHttpContextAccessor();

builder.Services.AddControllers();
builder.Services.Configure<OpenApiServerSettings>(builder.Configuration.GetSection("OpenApi"));
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddDocumentTransformer<PublicServerDocumentTransformer>();
});

// Reverse proxy arkasinda gercek istemci semasi/host'u okunur; aksi halde
// UseHttpsRedirection POST isteklerini 307 ile yonlendirip govdeyi dusurur.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
        | ForwardedHeaders.XForwardedProto
        | ForwardedHeaders.XForwardedHost;

    // Proxy ayni ic agda oldugu icin varsayilan kisitlar kaldirilir.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddPersistanceServices(connectionString, builder.Configuration);

// WMS: ayni veritabani, ayri DbContext ve ayri kayit merkezi.
builder.Services.AddWmsServices(connectionString, builder.Configuration);

// AI ve sohbet: ayni DbContext, ayri Domain/Application/Persistance projeleri.
builder.Services.AddAiServices(builder.Configuration);

// Extension: ayni DbContext, ayri Domain/Application/Persistance projeleri.
builder.Services.AddExtensionServices();
// Instagram doğrudan mesajları (webhook + cevap); Sohbetler'e Mesaj Merkezi adaptörüyle gelir.
builder.Services.AddInstagramServices();
builder.Services.AddWhatsAppServices();

// Sipariş Takip & İade: ayri Domain/Application/Persistance projeleri; baglanti tablolari AIMessageDbContext'te, iade ve
// ayar tablolari WmsHubDbContext'te (AddWmsServices'ten sonra).
builder.Services.AddOrderTrackingServices();

// Site chatbotu (Storefront): ayni veritabani, ayri DbContext ve ayri kayit merkezi.
builder.Services.AddStorefrontServices(connectionString, builder.Configuration);

// E-Ticaret SMS: e-ticaret sitesinden sipariş durumu okur, SMS terminaliyle bildirir; ayrı DbContext ve kayıt merkezi.
builder.Services.AddOrderSmsServices(connectionString, builder.Configuration);

// Akıllı Uyarılar: kanallardan sipariş, stok ve fiyat okuyup uyarı verir; okuyucuları WMS ve Storefront kayıtlarından gelir.
builder.Services.AddSmartAlertsServices(connectionString, builder.Configuration);

// Sepet Hatırlatma: sitedeki ödemesi bulunmayan siparişlere SMS ve hediye çeki gönderir; ayrı DbContext ve kayıt merkezi.
builder.Services.AddCartReminderServices(connectionString);

// Mesaj Merkezi (Inbox): bütün kanalların ortak gelen kutusu; pazaryeri soruları ve site sohbetini adaptörlerle okur.
builder.Services.AddInboxServices(connectionString, builder.Configuration);



// Client app settings (frontend URL resolution)
builder.Services.Configure<Application.DTOs.Common.ClientAppSettings>(
    builder.Configuration.GetSection("ClientApp"));
// Müşteriye giden adresler isteği yapan panelden (CORS listesindeki Origin) üretilir; yoksa ClientApp ayarı.
builder.Services.AddScoped<IClientAppUrlResolver, ClientAppUrlResolver>();

// Terminalden yayın (DeployController): yayın anahtarı ve client klasörü yalnız sunucunun appsettings.json'unda yazılır
builder.Services.Configure<Application.DTOs.Common.DeploySettings>(
    builder.Configuration.GetSection(Application.DTOs.Common.DeploySettings.SectionName));

// Auth services
builder.Services.AddScoped<ITokenService, TokenService>();

// Real-time chat notifications (SignalR) — arka plan AI işleyicisi tarafından kullanılır
builder.Services.AddScoped<IChatNotificationService, ChatNotificationService>();
// Web Sitesi AI Asistanı Sohbetler ekranının canlı bildirimi (StorefrontChatHub)
builder.Services.AddScoped<Storefront.Application.Services.IStorefrontChatNotifier, StorefrontChatNotifier>();
// Zil simgesinin canlı yenilenmesi (PresenceHub, kullanıcı grubu)
builder.Services.AddScoped<INotificationInboxNotifier, NotificationInboxNotifier>();
// Hesaba başka cihazdan girilince açık sayfaların kapanması (PresenceHub, kullanıcı grubu)
builder.Services.AddScoped<IUserSessionNotifier, UserSessionNotifier>();
// Mesaj Merkezi ekranının canlı bildirimi (InboxHub)
builder.Services.AddScoped<Inbox.Application.Services.IInboxNotifier, InboxNotifier>();
// AI Sohbet'ten uygulama işleri: [AiAction] ile işaretli uçlar, soranın adına ve ucun yetki filtreleriyle
builder.Services.AddSingleton<Api.Services.AiActions.AiAppActionCatalog>();
builder.Services.AddSingleton<Api.Services.AiActions.AiActionInvoker>();
builder.Services.AddScoped<IAiAppActionGateway, Api.Services.AiActions.AiAppActionGateway>();

// JWT Authentication
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "Admin";
        options.DefaultChallengeScheme = "Admin";
    })
    .AddJwtBearer("Admin", options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateAudience = true,
            ValidateIssuer = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidAudience = builder.Configuration["Token:Audience"],
            ValidIssuer = builder.Configuration["Token:Issuer"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Token:SecurityKey"]!)),
            LifetimeValidator = (notBefore, expires, securityToken, validationParameters) =>
                expires != null && expires > DateTime.Now,
            NameClaimType = System.Security.Claims.ClaimTypes.Name
        };

        // SignalR için JWT'yi query string'den al
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            },
            // Hesap aynı anda tek cihazda açık olur: yeni girişten sonra önceki cihazın token'ı geçersizdir
            OnTokenValidated = SingleSessionValidation.ValidateAsync,
            OnChallenge = SingleSessionValidation.WriteReasonAsync
        };
    })
    .AddApiDocsCookie();

var app = builder.Build();

// Yayın koruma tabloları (DeployAllowedIps, DeployNotifyEmails, BlockedIps) yoksa kurulur; açılışı bekletmesin diye
// arka planda, hata fırlatmaz
_ = Task.Run(async () =>
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<IDeployAccessService>().EnsureTablesAsync();
});

// Configure the HTTP request pipeline.
// Bağlantının asıl adresi X-Forwarded-For okunmadan saklanır: başlığa yalnız iç ağdaki proxy'den gelindiyse güvenilir (ClientIp)
app.CaptureConnectionIp();
// Proxy basliklari her seyden once okunur; sonraki middleware'ler dogru sema/host gorur.
app.UseForwardedHeaders();

app.UseExceptionHandling();
// Engellenen IP'ler (yayın uçlarına izinsiz istek atanlar, dbo.BlockedIps) loglanmadan kesilir
app.UseBlockedIpFilter();
app.UseRequestAudit();
app.UseRequestLogging();

// OpenAPI + Scalar UI: geliştirme ortamında açık, canlıda Sistem Yöneticisi girişi + e-posta kodu ister (ApiDocsAccess)
app.MapOpenApi().RequireApiDocsLogin(app.Environment);
app.MapScalarApiReference(options =>
{
    options.Title = "AIMessageAPI";
    options.Theme = ScalarTheme.BluePlanet;
    options.DefaultHttpClient = new(ScalarTarget.CSharp, ScalarClient.HttpClient);

    options.Authentication = new ScalarAuthenticationOptions
    {
        PreferredSecurityScheme = "Bearer"
    };
}).RequireApiDocsLogin(app.Environment);

app.UseHttpsRedirection();

var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");

// Site chatbotu script'i (wwwroot/storefront/widget.js): müşterilerin sitelerine gömülür. Genel static files'tan önce
// gelir ki başlıkları uygulansın: UTF-8 (Türkçe metin site kodlamasından bağımsız okunsun) ve güncellemeler en geç
// bir saatte yayılsın diye kısa önbellek.
var storefrontRoot = Path.Combine(webRoot, "storefront");
if (Directory.Exists(storefrontRoot))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(storefrontRoot),
        RequestPath = "/storefront",
        ServeUnknownFileTypes = false,
        OnPrepareResponse = ctx =>
        {
            if (ctx.File.Name.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "text/javascript; charset=utf-8";
            ctx.Context.Response.Headers.CacheControl = "public, max-age=3600";
        }
    });
}

// Static files (uploads için)
app.UseStaticFiles();

var publicRoot = Path.Combine(webRoot, "public");

if (!Directory.Exists(publicRoot))
    Directory.CreateDirectory(publicRoot);

var publicContentTypeProvider = new FileExtensionContentTypeProvider();
publicContentTypeProvider.Mappings[".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
publicContentTypeProvider.Mappings[".xls"] = "application/vnd.ms-excel";
publicContentTypeProvider.Mappings[".csv"] = "text/csv";

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(publicRoot),
    RequestPath = "/public",
    ContentTypeProvider = publicContentTypeProvider,
    ServeUnknownFileTypes = false,
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "public, max-age=604800";
    }
});

// Uploads klasörü için özel static file konfigürasyonu
// LocalStorage provider kullanıldığında dosyalar bu yoldan sunulur
var uploadBasePath = app.Configuration["FileStorage:LocalStorage:BasePath"];
var uploadRoot = string.IsNullOrWhiteSpace(uploadBasePath)
    ? Path.Combine(webRoot, "uploads")
    : uploadBasePath;

if (!Directory.Exists(uploadRoot))
    Directory.CreateDirectory(uploadRoot);

var uploadProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = uploadProvider,
    RequestPath = "/uploads",
    ServeUnknownFileTypes = false,
    OnPrepareResponse = ctx =>
    {
        // Cache-Control: public dosyalar için 7 gün cache
        ctx.Context.Response.Headers.CacheControl = "public, max-age=604800";
    }
});

app.UseCors("AllowAll");

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// WMS verisi firmanın kendi veritabanındaysa istek oraya bağlanır: varsayılan, token'daki kullanıcının şirketidir
// (başka şirket adına gelen isteği erişim filtreleri seçer). Bkz. IWmsTenantScope.
app.Use(async (context, next) =>
{
    if (Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        context.RequestServices.GetRequiredService<IWmsTenantScope>().UseUser(userId);

    await next();
});

app.MapControllers();

// SignalR Hub endpoints
app.MapHub<PresenceHub>("/hubs/presence");
app.MapHub<StorefrontChatHub>("/hubs/storefront-chat");
app.MapHub<InboxHub>("/hubs/inbox");

// Root (/) yönlendirmesi -> Scalar UI
app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();

app.Run();

internal sealed class BearerSecuritySchemeTransformer(
    Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider authenticationSchemeProvider)
    : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        var authenticationSchemes = await authenticationSchemeProvider.GetAllSchemesAsync();
        if (authenticationSchemes.Any(s => s.Name == "Admin"))
        {
            var securitySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    In = ParameterLocation.Header,
                    BearerFormat = "Json Web Token"
                }
            };
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = securitySchemes;

            foreach (var operation in document.Paths.Values.SelectMany(path => path.Operations))
            {
                operation.Value.Security ??= [];
                operation.Value.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", document)] = []
                });
            }
        }
    }
}
