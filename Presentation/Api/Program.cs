using System.Text;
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
using Wms.Persistance;

var builder = WebApplication.CreateBuilder(args);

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
            }
        };
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
// Proxy basliklari her seyden once okunur; sonraki middleware'ler dogru sema/host gorur.
app.UseForwardedHeaders();

app.UseExceptionHandling();
app.UseRequestAudit();
app.UseRequestLogging();

// OpenAPI + Scalar UI (tüm ortamlarda aktif)
app.MapOpenApi();
app.MapScalarApiReference(options =>
{
    options.Title = "AIMessageAPI";
    options.Theme = ScalarTheme.BluePlanet;
    options.DefaultHttpClient = new(ScalarTarget.CSharp, ScalarClient.HttpClient);

    options.Authentication = new ScalarAuthenticationOptions
    {
        PreferredSecurityScheme = "Bearer"
    };
});

app.UseHttpsRedirection();

// Static files (uploads için)
app.UseStaticFiles();

var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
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

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// SignalR Hub endpoints
app.MapHub<PresenceHub>("/hubs/presence");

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
