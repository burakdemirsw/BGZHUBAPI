using System.Threading.Tasks;

namespace Application.Services
{
    public interface ILogService
    {
        Task LogErrorAsync(string message, string stackTrace, string source,
            string requestPath, string requestMethod, string queryString,
            int? statusCode, string userIp);

        Task LogWarningAsync(string message, string source,
            string requestPath, string requestMethod, string queryString,
            string userIp, int? statusCode = null);

        Task LogInfoAsync(string message, string source,
            string requestPath, string requestMethod);

        /// <summary>
        /// HTTP isteğini veritabanına kaydeder.
        /// </summary>
        Task LogRequestAsync(string requestPath, string requestMethod, string queryString,
            int statusCode, long durationMs, string userIp);
    }
}
