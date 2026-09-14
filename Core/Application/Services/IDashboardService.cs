using System;
using System.Threading.Tasks;
using Application.DTOs.Dashboard;

namespace Application.Services
{
    /// <summary>
    /// Dashboard istatistik sorgularını sağlayan servis arayüzü.
    /// </summary>
    public interface IDashboardService
    {
        /// <summary>
        /// Bu ayki müşteri, ürün, sipariş sayısı ve ciro bilgisini döner.
        /// </summary>
        Task<MonthlySummaryResponse> GetMonthlySummaryAsync(Guid companyId);

        /// <summary>
        /// Son X günlük günlük satış istatistiklerini döner.
        /// </summary>
        Task<DailySalesResponse> GetDailySalesAsync(Guid companyId, int days = 7);

        /// <summary>
        /// Şirkete ait IntegrationUser ve UserSocialMediaAccount sayılarını döner.
        /// </summary>
        Task<IntegrationCountsResponse> GetIntegrationCountsAsync(Guid companyId);

        /// <summary>
        /// Son X günlük AI ile yanıtlanan mesaj sayısını döner (AiRequestLog tablosundan).
        /// </summary>
        Task<DailyAiRepliesResponse> GetDailyAiRepliesAsync(Guid companyId, int days = 7);

        /// <summary>
        /// Şirkete ait aktif abonelik bilgisini döner.
        /// </summary>
        Task<SubscriptionSummaryResponse> GetSubscriptionSummaryAsync(Guid companyId);

        /// <summary>
        /// Son X günlük tarih bazında sohbet sayılarını döner.
        /// </summary>
        Task<DailyConversationsResponse> GetDailyConversationsAsync(Guid companyId, int days = 7);

        /// <summary>
        /// Şirket ve tarih aralığına göre sohbet kullanım raporunu döner.
        /// </summary>
        Task<ConversationUsageReportResponse> GetConversationUsageReportAsync(Guid companyId, DateTime startDate, DateTime endDate);

        /// <summary>
        /// Şirket ve tarih aralığına göre cevaplanamayan işlemleri döner.
        /// </summary>
        Task<UnansweredOperationsReportResponse> GetUnansweredOperationsReportAsync(Guid companyId, DateTime startDate, DateTime endDate, int limit = 100);
    }
}
