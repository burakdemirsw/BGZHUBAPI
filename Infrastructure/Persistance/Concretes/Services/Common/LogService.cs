using System;
using System.Threading.Tasks;
using Application.DTOs.Logging;
using Application.Services;
using Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    // Her kayıt kendi scope'undaki context ile yazılır: isteğin context'i kullanılsaydı hata alan işlemin yarım kalan
    // değişiklikleri de log yazılırken veritabanına kaydedilirdi.
    public class LogService : ILogService
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public LogService(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public Task LogErrorAsync(string message, string stackTrace, string source,
            string requestPath, string requestMethod, string queryString,
            int? statusCode, string userIp) =>
            SaveAsync(new AppLog
            {
                Level = AppLogLevels.Error,
                Message = message,
                StackTrace = stackTrace,
                Source = source,
                RequestPath = requestPath,
                RequestMethod = requestMethod,
                QueryString = queryString,
                StatusCode = statusCode,
                UserIp = userIp
            });

        public Task LogWarningAsync(string message, string source,
            string requestPath, string requestMethod, string queryString,
            string userIp, int? statusCode = null) =>
            SaveAsync(new AppLog
            {
                Level = AppLogLevels.Warning,
                Message = message,
                Source = source,
                RequestPath = requestPath,
                RequestMethod = requestMethod,
                QueryString = queryString,
                StatusCode = statusCode,
                UserIp = userIp
            });

        public Task LogInfoAsync(string message, string source,
            string requestPath, string requestMethod) =>
            SaveAsync(new AppLog
            {
                Level = AppLogLevels.Information,
                Message = message,
                Source = source,
                RequestPath = requestPath,
                RequestMethod = requestMethod
            });

        public Task LogRequestAsync(string requestPath, string requestMethod, string queryString,
            int statusCode, long durationMs, string userIp) =>
            SaveAsync(new AppLog
            {
                Level = AppLogLevels.Request,
                Message = $"{requestMethod} {requestPath} - {statusCode} ({durationMs}ms)",
                StackTrace = string.Empty,
                Source = "RequestAudit",
                RequestPath = requestPath,
                RequestMethod = requestMethod,
                QueryString = queryString,
                StatusCode = statusCode,
                UserIp = userIp
            });

        private async Task SaveAsync(AppLog log)
        {
            log.Id = Guid.NewGuid();
            log.CreatedDate = DateTime.Now;

            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AIMessageDbContext>();
            context.AppLogs.Add(log);
            await context.SaveChangesAsync();
        }
    }
}
