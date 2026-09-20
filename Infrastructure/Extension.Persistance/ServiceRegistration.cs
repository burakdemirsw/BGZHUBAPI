using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Application.Services.InvoiceIntegrator;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Persistance.Concretes.Repositories;
using Extension.Persistance.Concretes.Services;
using Extension.Persistance.Concretes.Services.Cargo;
using Extension.Persistance.Concretes.Services.Erp.Nebim;
using Extension.Persistance.Concretes.Services.InvoiceIntegrator;
using Extension.Persistance.Concretes.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website;
using Microsoft.Extensions.DependencyInjection;

namespace Extension.Persistance
{
    public static class ServiceRegistration
    {
        /// <summary>
        /// Extension (pazaryeri, website, kargo, ERP, e-fatura) repository ve servislerini DI'a kaydeder.
        /// AIMessageDbContext ve Repository&lt;T&gt; tabanı Persistance katmanından geldiği için
        /// <c>AddPersistanceServices</c> çağrısından sonra çağrılmalıdır.
        /// </summary>
        public static void AddExtensionServices(this IServiceCollection services)
        {
            // Extension HTTP çağrıları ExtensionRequestLogs'a yazılsın diye ayrı adlandırılmış istemciden geçer.
            services.AddScoped<IExtensionRequestLogContextAccessor, ExtensionRequestLogContextAccessor>();
            services.AddTransient<ExtensionHttpRequestLoggingHandler>();
            services.AddHttpClient("extension-http-logger")
                .AddHttpMessageHandler<ExtensionHttpRequestLoggingHandler>();

            // Extension tanımları ve şirket bazlı ayarlar
            services.AddScoped<IExtensionCategoryRepository, ExtensionCategoryRepository>();
            services.AddScoped<IExtensionDefinitionRepository, ExtensionDefinitionRepository>();
            services.AddScoped<IExtensionSettingDefinitionRepository, ExtensionSettingDefinitionRepository>();
            services.AddScoped<ICompanyExtensionRepository, CompanyExtensionRepository>();
            services.AddScoped<ICompanyExtensionSettingRepository, CompanyExtensionSettingRepository>();
            services.AddScoped<ICompanyExtensionService, CompanyExtensionService>();
            services.AddScoped<IExtensionFunctionToolRepository, ExtensionFunctionToolRepository>();
            services.AddScoped<IExtensionFunctionToolService, ExtensionFunctionToolService>();

            // Nebim ERP
            services.AddScoped<INebimQueryRepository, NebimQueryRepository>();
            services.AddScoped<INebimQueryCategoryRepository, NebimQueryCategoryRepository>();
            services.AddScoped<INebimQueryCategoryMapRepository, NebimQueryCategoryMapRepository>();
            services.AddScoped<INebimQueryParameterRepository, NebimQueryParameterRepository>();
            services.AddScoped<INebimQueryExecutionLogRepository, NebimQueryExecutionLogRepository>();
            services.AddScoped<INebimIntegratorService, NebimIntegratorService>();
            services.AddScoped<INebimToolRouter, NebimToolRouter>();
            services.AddScoped<INebimQueryCatalogService, NebimQueryCatalogService>();

            // Pazaryeri / website sağlayıcıları
            services.AddScoped<IMarketplaceCredentialProvider, MarketplaceCredentialProvider>();
            services.AddScoped<ITrendyolService, TrendyolService>();
            services.AddScoped<IBeymenService, BeymenService>();
            services.AddScoped<IBoynerService, BoynerService>();
            services.AddScoped<ITicimaxService, TicimaxService>();
            services.AddScoped<IIdeasoftService, IdeasoftService>();
            services.AddScoped<IIkasService, IkasService>();
            services.AddScoped<IShopifyService, ShopifyService>();
            services.AddScoped<IHepsiburadaService, HepsiburadaService>();

            // Kargo sağlayıcıları
            services.AddScoped<IMngCargoService, MngCargoService>();
            services.AddScoped<IHepsijetCargoService, HepsijetCargoService>();
            services.AddScoped<IYurticiCargoService, YurticiCargoService>();
            services.AddScoped<IArasCargoService, ArasCargoService>();
            services.AddScoped<ISuratCargoService, SuratCargoService>();

            // E-fatura entegratörü
            services.AddScoped<ITrendyolEFaturamService, TrendyolEFaturamService>();

            // Extension istek logları ve tool yönlendirici
            services.AddScoped<IExtensionRequestLogRepository, ExtensionRequestLogRepository>();
            services.AddScoped<IExtensionRequestLogService, ExtensionRequestLogService>();
            services.AddScoped<IMarketplaceToolRouter, MarketplaceToolRouter>();
        }
    }
}
