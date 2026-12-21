using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Application.Services.BackgroundJobs;
using Extension.Application.Services.Webhook;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Repositories;
using Wms.Application.Services;
using Wms.Persistance.Concretes.Repositories;
using Wms.Persistance.Concretes.Services;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Concretes.Services.Queries;
using Wms.Persistance.Concretes.Services.OrderImport.Adapters;
using Wms.Persistance.Concretes.Services.OrderImport.Webhook;
using Wms.Persistance.Context;

namespace Wms.Persistance
{
    /// <summary>
    /// WMS katmanının DI kayıt merkezi. Ana sistemin ServiceRegistration'ına dokunulmaz;
    /// Program.cs bu metodu ayrıca çağırır.
    /// </summary>
    public static partial class WmsServiceRegistration
    {
        public static void AddWmsServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

            // Şirketin verisi ve ortak tanımlar: şirketin firma veritabanına bağlanır (yoksa 409). Hangisi olduğu ilk sorguda
            // sorulur (WmsTenantConnectionInterceptor); kesici scope'a ait olduğu için bağlam havuzlanmaz.
            services.AddScoped<WmsTenantScope>();
            services.AddScoped<IWmsTenantScope>(provider => provider.GetRequiredService<WmsTenantScope>());
            services.AddScoped<WmsTenantConnectionInterceptor>();
            services.AddScoped<WmsCompanyCatalog>();
            services.AddDbContext<WmsDbContext>((provider, options) =>
                options.UseSqlServer(connectionString, sqlOptions =>
                    {
                        sqlOptions.CommandTimeout(300);
                        sqlOptions.EnableRetryOnFailure(3);
                    })
                    .AddInterceptors(provider.GetRequiredService<WmsTenantConnectionInterceptor>()));

            // Ana veritabanında kalan WMS tabloları (yalnız Sipariş Takip & İade). Pool ana bağlamla paylaşılmaz;
            // yük testinde Max Pool Size bağlamların toplamına göre ayarlanmalıdır.
            services.AddDbContextPool<WmsHubDbContext>(options =>
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.CommandTimeout(300);
                    sqlOptions.EnableRetryOnFailure(3);
                }));

            // Tablo başına üretilmiş repository + service çiftleri.
            AddWmsGeneratedServices(services);

            // Kayıt sahibi çözümü (audit kolonları zorunlu): tüm WMS servisleri bunu kullanır.
            services.AddScoped<IWmsSystemUserProvider, WmsSystemUserProvider>();

            // Kaydın şirketi: uçlardaki şirket denetimi (WmsRecordAccessRequired) bunu kullanır.
            services.AddScoped<IWmsRecordCompanyResolver, WmsRecordCompanyResolver>();

            // 1-{tür}-{sıra} biçimindeki kodların (müşteri, sipariş, depo) ortak sıra üreteci.
            services.AddScoped<IWmsCodeSequenceService, WmsCodeSequenceService>();

            // El yazımı (iş mantığı eklenmiş) servisler.
            services.AddScoped<IWmsOfficeRepository, WmsOfficeRepository>();
            services.AddScoped<IWmsWarehouseRepository, WmsWarehouseRepository>();
            services.AddScoped<IWmsWarehouseService, WmsWarehouseService>();

            // Tüm modüllerin ortak işlem günlüğü (sipariş aktarımı, fatura, stok, iade).
            services.AddScoped<IWmsOperationLogRepository, WmsOperationLogRepository>();
            services.AddScoped<IWmsOperationLogService, WmsOperationLogService>();

            // WMS ayarları: kategori → tanım → şirket değeri.
            services.AddScoped<IWmsSettingService, WmsSettingService>();

            // Sipariş / müşteri / ürün ekranlarının liste + detay okuma servisleri (salt okunur, WmsDbContext).
            services.AddScoped<IWmsOrderService, WmsOrderService>();
            services.AddScoped<IWmsCurrAccService, WmsCurrAccService>();
            services.AddScoped<IWmsItemService, WmsItemService>();
            // Ürün kartı ve tanımları (RAFTAKİP → Ürünler): yeni ürün, sekmeler (varyant, barkod, fiyat, fotoğraf ...), fiyat tipi, hiyerarşi.
            services.AddScoped<IWmsItemCardService, Concretes.Services.Items.WmsItemCardService>();
            services.AddScoped<IWmsItemVariantService, Concretes.Services.Items.WmsItemVariantService>();
            services.AddScoped<IWmsItemGalleryService, Concretes.Services.Items.WmsItemGalleryService>();
            services.AddScoped<IWmsItemSimilarityService, Concretes.Services.Items.WmsItemSimilarityService>();
            services.AddScoped<IWmsItemTextileCareService, Concretes.Services.Items.WmsItemTextileCareService>();
            // Tanımların adları (XxxDesc, dillere göre): tanım servisleri adı ana kayıtla birlikte bununla okur / yazar.
            services.AddScoped<IWmsDescriptionService, Concretes.Services.Descriptions.WmsDescriptionService>();
            services.AddScoped<IWmsItemDefinitionService, Concretes.Services.Items.WmsItemDefinitionService>();
            // Sipariş Takip & İade'nin iade talepleri ve ayarları WMS tablolarını kullanır ama servisleri OrderTracking.Persistance'tadır
            // (AddOrderTrackingServices).

            // Sipariş aktarımı: pazaryeri/website → WMS. Adaptörler yalnızca Extension.Application sözleşmelerini kullanır.
            services.Configure<WmsOrderSyncOptions>(configuration.GetSection(WmsOrderSyncOptions.SectionName));
            services.AddScoped<IWmsOrderImportSettingRepository, WmsOrderImportSettingRepository>();
            services.AddScoped<IWmsOrderImportSettingService, WmsOrderImportSettingService>();
            services.AddScoped<IWmsOrderSourceAdapter, TrendyolOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, HepsiburadaOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, IkasOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, ShopifyOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, BoynerOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, BeymenOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, TicimaxOrderSourceAdapter>();
            services.AddScoped<IWmsOrderImportService, WmsOrderImportService>();
            services.AddScoped<IWmsOrderSyncService, WmsOrderSyncService>();
            // Zamanlanmış iş: çalışma/aralık dbo.BackgroundJobs (WMS_ORDER_SYNC) satırından yönetilir.
            services.AddScoped<IScheduledJob, WmsOrderSyncJob>();

            // Sitenin bildirimi (webhook) → WMS. Yalnız aktarım yöntemi Webhook seçilen mağazanınki alınır (RAFTAKİP → Ayarlar).
            services.AddScoped<Concretes.Services.Transfers.WmsTransferWebhookGate>();
            services.AddSingleton<WmsOrderWebhookQueue>();
            services.AddHostedService<WmsOrderWebhookWorker>();
            services.AddScoped<IExtensionWebhookHandler, TicimaxWmsOrderWebhookHandler>();
            services.AddScoped<IExtensionWebhookHandler, IkasWmsOrderWebhookHandler>();
            services.AddScoped<IExtensionWebhookHandler, ShopifyWmsOrderWebhookHandler>();
            services.AddSingleton<Concretes.Services.ItemImport.Webhook.WmsItemWebhookQueue>();
            services.AddHostedService<Concretes.Services.ItemImport.Webhook.WmsItemWebhookWorker>();
            services.AddScoped<IExtensionWebhookHandler, Concretes.Services.ItemImport.Webhook.TicimaxWmsItemWebhookHandler>();
            services.AddScoped<IExtensionWebhookHandler, Concretes.Services.ItemImport.Webhook.IkasWmsItemWebhookHandler>();

            // Veri çekilebilecek mağazalar ve şirketin aktarımı mağaza bazında açıp kapatması (RAFTAKİP → Ayarlar).
            services.AddScoped<Concretes.Services.Transfers.WmsSourceStoreReader>();
            services.AddScoped<IWmsTransferService, Concretes.Services.Transfers.WmsTransferService>();

            // Stok motoru: hareket kaydı + depo stoğu + raf stoğu tek işlemde (stok yalnız buradan değişir).
            services.AddScoped<IWmsStockService, Concretes.Services.Stock.WmsStockService>();

            // Depo işlemleri (okutma ekranları): raf, toplama emri / toplama, paketleme. Stoğu stok motoruyla değiştirir.
            services.AddScoped<Concretes.Services.Operations.WmsOperationLookup>();
            services.AddScoped<IWmsShelfOperationService, Concretes.Services.Operations.WmsShelfOperationService>();
            services.AddScoped<IWmsShelfProcessService, Concretes.Services.Operations.WmsShelfProcessService>();
            services.AddScoped<IWmsPickingOperationService, Concretes.Services.Operations.WmsPickingOperationService>();
            services.AddScoped<IWmsPackingService, Concretes.Services.Operations.WmsPackingService>();
            services.AddScoped<IWmsInnerDocumentService, Concretes.Services.Operations.WmsInnerDocumentService>();

            // Ürün aktarımı: website/pazaryeri ürün kartları → WMS katalog tabloları (fiyat SATIS / LISTE tiplerine yazılır, stok aktarılmaz).
            services.AddScoped<IWmsItemImportService, Concretes.Services.ItemImport.WmsItemImportService>();
            // Ürün Aktarımları: kartın sonucunu yazan sınıf (aktarım servisi kullanır) ve ekranın okuma servisi
            services.AddScoped<Concretes.Services.ItemImport.WmsItemTransferRecorder>();
            services.AddScoped<IWmsItemTransferService, Concretes.Services.ItemImport.WmsItemTransferService>();
            services.AddScoped<IWmsItemSyncService, Concretes.Services.ItemImport.WmsItemSyncService>();
            // Zamanlanmış ürün senkronu (WMS_ITEM_SYNC): ürün aktarımını açan mağazaların ürün kartları kataloğa.
            services.Configure<WmsItemSyncOptions>(configuration.GetSection(WmsItemSyncOptions.SectionName));
            services.AddScoped<IScheduledJob, Concretes.Services.ItemImport.WmsItemSyncJob>();
            services.AddScoped<IWmsItemSourceAdapter, Concretes.Services.ItemImport.Adapters.TicimaxItemSourceAdapter>();
            services.AddScoped<IWmsItemSourceAdapter, Concretes.Services.ItemImport.Adapters.IkasItemSourceAdapter>();
            services.AddScoped<IWmsItemSourceAdapter, Concretes.Services.ItemImport.Adapters.ShopifyItemSourceAdapter>();
            services.AddScoped<IWmsItemSourceAdapter, Concretes.Services.ItemImport.Adapters.BoynerItemSourceAdapter>();
            services.AddScoped<IWmsItemSourceAdapter, Concretes.Services.ItemImport.Adapters.TrendyolItemSourceAdapter>();
            services.AddScoped<IWmsItemSourceAdapter, Concretes.Services.ItemImport.Adapters.HepsiburadaItemSourceAdapter>();
            services.AddScoped<IWmsItemSourceAdapter, Concretes.Services.ItemImport.Adapters.BeymenItemSourceAdapter>();
        }
    }
}
