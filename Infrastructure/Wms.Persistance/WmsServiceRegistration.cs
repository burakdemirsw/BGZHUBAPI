using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Application.Services.BackgroundJobs;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Repositories;
using Wms.Application.Services;
using Wms.Persistance.Concretes.Repositories;
using Wms.Persistance.Concretes.Services;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Concretes.Services.Queries;
using Wms.Persistance.Concretes.Services.Return;
using Wms.Persistance.Concretes.Services.OrderImport.Adapters;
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

            // Ana sistemle aynı veritabanı, ayrı bağlam. Pool ana bağlamla paylaşılmaz;
            // yük testinde Max Pool Size iki bağlamın toplamına göre ayarlanmalıdır.
            services.AddDbContextPool<WmsDbContext>(options =>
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
            services.AddScoped<IWmsCustomerService, WmsCustomerService>();
            services.AddScoped<IWmsItemService, WmsItemService>();
            services.AddScoped<IWmsReturnCatalogService, WmsReturnCatalogService>();
            services.AddScoped<IWmsOrderTrackingSettingResolver, WmsOrderTrackingSettingResolver>();
            services.AddScoped<IWmsOrderTrackingPanelSettingService, WmsOrderTrackingPanelSettingService>();
            // Müşterinin sipariş sayfasındaki kampanya şeridi ve önerilen ürünler (varsayılan kapalı).
            services.AddScoped<IWmsOrderTrackingPromotionService, WmsOrderTrackingPromotionService>();
            // İade talebinde sitedeki siparişin geçeceği durum (şirket + site): ayar ekranı ve Extension'ın okuduğu kural.
            services.AddScoped<IWmsReturnClaimOrderStatusSettingService, WmsReturnClaimOrderStatusSettingService>();
            services.AddScoped<Extension.Application.Services.IOrderReturnStatusRuleReader, WmsOrderReturnStatusRuleReader>();
            // Uygulamada kullanılan e-ticaret siteleri: sözleşme Extension'da, sipariş bağlantısı servisi de kullanır.
            services.AddScoped<Extension.Application.Services.IOrderTrackingSiteSelectionService, WmsOrderTrackingSiteSelectionService>();
            services.AddScoped<IWmsReturnClaimService, WmsReturnClaimService>();
            services.AddScoped<IWmsReturnClaimReportService, WmsReturnClaimReportService>();
            // İade kuralları (şirket bazında, varsayılan kapalı): değişim, fotoğraf, hediye çeki, otomatik onay.
            services.AddScoped<IWmsReturnClaimPolicyService, WmsReturnClaimPolicyService>();
            services.AddScoped<IWmsReturnClaimPhotoService, WmsReturnClaimPhotoService>();
            services.AddScoped<IWmsReturnClaimExchangeService, WmsReturnClaimExchangeService>();
            services.AddScoped<IWmsReturnClaimGiftVoucherService, WmsReturnClaimGiftVoucherService>();
            services.AddScoped<IWmsReturnClaimResolutionService, WmsReturnClaimResolutionService>();
            // Talep açma akışının başka uygulamalara (E-Ticaret AI Asistanı) açılan yüzü; sözleşme Extension'da.
            services.AddScoped<Extension.Application.Services.IOrderReturnRequestService, WmsOrderReturnRequestService>();
            // Telefon bildirimleri (Sipariş Takip & İade): tipler API açılırken yazılır, yeni talep bildirimi.
            services.AddSingleton<global::Application.Services.IPushNotificationTypeProvider, OrderTrackingPushNotificationTypeProvider>();
            services.AddScoped<IWmsReturnClaimPushNotifier, WmsReturnClaimPushNotifier>();
            // Sipariş satırlarının talep edilmiş adedi: sözleşme Extension'da, sipariş takip servisi kullanır.
            services.AddScoped<Extension.Application.Services.IOrderReturnClaimQuantityService, WmsOrderReturnClaimQuantityService>();
            // İade paketinin kargo gönderisi: firma ICargoSenderService (Extension) ile seçilir.
            services.AddScoped<IWmsReturnClaimCargoService, WmsReturnClaimCargoService>();
            // Siparişin iade talebinden bağımsız kargo gönderisi (dbo.WmsOrderShipments).
            services.AddScoped<IWmsOrderShipmentService, Concretes.Services.OrderShipment.WmsOrderShipmentService>();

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

            // Ürün aktarımı: website/pazaryeri ürün kartları → WMS katalog tabloları (stok/fiyat aktarılmaz).
            services.AddScoped<IWmsItemImportService, Concretes.Services.ItemImport.WmsItemImportService>();
            services.AddScoped<IWmsItemSyncService, Concretes.Services.ItemImport.WmsItemSyncService>();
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
