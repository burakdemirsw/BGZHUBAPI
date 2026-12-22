using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Persistance.Context;

namespace Persistance.Concretes.Services.Settings
{
    /// <summary>
    /// API açılırken uygulamaların yeni kolon ve tablolarını yoksa kurar (<see cref="ScriptResources"/>; her birinin kaynağı
    /// script'in başındaki açıklamadadır). Script'ler projeye gömülüdür ve idempotenttir; elle çalıştırmak da güvenlidir.
    /// Menü ve rol eşleşmesi script'leri burada çalışmaz.
    /// </summary>
    /// <remarks>
    /// EF eşlemesindeki bir kolon veritabanında yoksa o tabloyu okuyan her istek hata verir: script'in yayından önce
    /// çalıştırılması unutulursa diye kurulum, istek kabul edilmeden önce yapılır. Script'ler birbirinden bağımsızdır:
    /// birinin hatası loglanır, diğerleri çalışır ve API açılır.
    /// </remarks>
    public sealed class AppSchemaInstaller(IServiceScopeFactory scopeFactory, ILogger<AppSchemaInstaller> logger) : IHostedService
    {
        private static readonly string[] ScriptResources =
        [
            "ReturnClaimReport.Fields.sql",
            "ReturnClaimPolicies.Tables.sql",
            "ReturnClaimOrderStatus.Tables.sql",
            "ReturnClaimSmsSwitches.Settings.sql",
            "OrderVerifyMethod.Settings.sql",
            "OrderTrackingPanelTheme.Settings.sql",
            "OrderTrackingPromotions.Tables.sql",
            "ReturnClaimExcludedProducts.Tables.sql",
            "StorefrontOrderCancel.Fields.sql",
            "StorefrontOrderCancellations.Tables.sql",
            "StorefrontOperatorRequest.Fields.sql",
            "StorefrontOperatorRequestSetting.Fields.sql",
            "StorefrontOperatorWait.Fields.sql",
            "StorefrontOrderSource.Fields.sql",
            "StorefrontCartReminders.Tables.sql",
            "StorefrontProductPairs.Tables.sql",
            "CannedAnswers.Tables.sql",
            "StorefrontPageTeasers.Fields.sql",
            "StorefrontCoupons.Tables.sql",
            "StorefrontChatTools.Fields.sql",
            "SmartAlerts.Tables.sql",
            "SmartAlertRuleProducts.Tables.sql",
            "SmartAlertBlacklist.Tables.sql",
            "SmartAlertOrderCancelledDate.Fields.sql",
            // SmartAlertBlacklist'ten sonra: müşteri listesi otomasyona bağlanır.
            "SmartAlertAutomations.Tables.sql",
            // SmartAlertAutomations'tan sonra: grup otomasyona bağlanır.
            "SmartAlertProductGroups.Tables.sql",
            "SmartAlertAutomationDates.Fields.sql",
            // SmartAlertProductGroups ve SmartAlertAutomations'tan sonra: seçimlere varyasyon kolonu eklenir.
            "SmartAlertProductVariants.Tables.sql",
            "StorefrontOrderReturn.Fields.sql",
            "StorefrontOrderEnabled.Fields.sql",
            "OrderSmsQuietHours.Fields.sql",
            "StorefrontPhoneAfterAnswer.Fields.sql",
            // StorefrontOrderReturn'den sonra: kolon iade ayarının değerini alır.
            "StorefrontOrderExchange.Fields.sql",
            "StorefrontShippingFee.Fields.sql",
            "StorefrontTeaserShortcuts.Fields.sql",
            "StorefrontPoweredBy.Fields.sql",
            "StorefrontTryOn.Tables.sql",
            "StorefrontOrderLookupFailCount.Fields.sql",
            "StorefrontOrderVerifyMethod.Fields.sql",
            "StorefrontMessageFooter.Fields.sql",
            "StorefrontReportSettings.Tables.sql",
            "StorefrontAttributedOrders.Tables.sql",
            // StorefrontAttributedOrders'tan sonra: eşleşme türleri genişler, var olan kayıtlar yeniden bakılmak üzere sıraya yazılır.
            "StorefrontOrderChecks.Tables.sql",
            // StorefrontOrderChecks'ten sonra: var olan kesin eşleşmeler sıraya yeniden yazılır.
            "StorefrontAttributedCart.Fields.sql",
            "StorefrontPrivacyConsent.Fields.sql",
            "StorefrontCombinations.Fields.sql",
            "StorefrontPageToolClicks.Fields.sql",
            "StorefrontOrderCancelStatuses.Fields.sql",
            "StorefrontSizeFinderInChat.Fields.sql",
            "StorefrontAssistantMode.Fields.sql",
            "StorefrontLeads.Tables.sql",
            "StorefrontPageToolsDeliveryCombine.Fields.sql",
            "StorefrontSizeFinderContact.Fields.sql",
            "StorefrontAdvertSmsConsentAsked.Fields.sql",
            "StorefrontPageToolButtons.Fields.sql",
            "StorefrontPageToolContact.Fields.sql",
            "StorefrontPageToolInChat.Fields.sql",
            "StorefrontSizeAdviceEnabled.Fields.sql",
            "StorefrontTestMode.Fields.sql",
            "StorefrontComplaintRecord.Fields.sql",
            "StorefrontProductAlertEmail.Fields.sql",
            "StorefrontOutOfStockImageSearch.Fields.sql",
            // Temaların kendisi elle yazılır (SeedStorefrontWidgetThemes.sql: CSS süslü ayraç içerir); yoksa widget Klasik'i çizer.
            "StorefrontWidgetThemes.Tables.sql",
            "UserSessions.Tables.sql",
            "PayTrSimulation.Fields.sql",
            "ProductCodes.Fields.sql",
            "AiCreditLoadUsd.Fields.sql",
            "MarketplaceQuestionAlwaysSend.Fields.sql",
            "MarketplaceQuestionAnswerFooter.Fields.sql",
            "MarketplaceQuestionSiteLookup.Fields.sql",
            "MarketplaceQuestionComplaintRecord.Fields.sql",
            "CartReminder.Tables.sql",
            // CartReminder.Tables'tan sonra: kolon tabloya eklenir.
            "CartReminderDisplayNumber.Fields.sql",
            "SocialAssistant.Tables.sql",
            // SocialAssistant.Tables'tan sonra: kolon tabloya eklenir.
            "SocialAssistantComplaintRecord.Fields.sql",
            // SocialAssistant.Tables'tan sonra: kolonlar tablolara eklenir (StorefrontChatSessions çok önceden vardır).
            "SocialAssistantOrdering.Fields.sql",
            // SocialAssistant.Tables'tan sonra: kolonlar tablolara eklenir.
            "SocialAssistantOrderButtons.Fields.sql",
            "SocialAssistantChannelPhone.Fields.sql",
        ];

        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);

            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AIMessageDbContext>();

            foreach (var resource in ScriptResources)
            {
                try
                {
                    await using var stream = typeof(AppSchemaInstaller).Assembly.GetManifestResourceStream(resource)
                        ?? throw new InvalidOperationException($"Gömülü script bulunamadı: {resource}");
                    using var reader = new StreamReader(stream);
                    var script = await reader.ReadToEndAsync(timeout.Token);

                    await context.Database.ExecuteSqlRawAsync(script, timeout.Token);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Uygulama tablosu / kolonu kurulamadı: {Script}. Script elle çalıştırılmalı.", resource);
                }
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
