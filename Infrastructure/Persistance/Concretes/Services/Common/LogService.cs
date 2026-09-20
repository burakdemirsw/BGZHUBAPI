using System;
using System.Threading.Tasks;
using Application.Services;
using Domain.Entities;
using Ai.Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    public class LogService : ILogService
    {
        private readonly AIMessageDbContext _context;

        public LogService(AIMessageDbContext context)
        {
            _context = context;
        }

        public async Task LogErrorAsync(string message, string stackTrace, string source,
            string requestPath, string requestMethod, string queryString,
            int? statusCode, string userIp)
        {
            var log = new AppLog
            {
                Id = Guid.NewGuid(),
                Level = "Error",
                Message = message,
                StackTrace = stackTrace,
                Source = source,
                RequestPath = requestPath,
                RequestMethod = requestMethod,
                QueryString = queryString,
                StatusCode = statusCode,
                UserIp = userIp,
                CreatedDate = DateTime.Now
            };

            _context.AppLogs.Add(log);
            await _context.SaveChangesAsync();
        }

        public async Task LogWarningAsync(string message, string source,
            string requestPath, string requestMethod, string queryString,
            string userIp)
        {
            var log = new AppLog
            {
                Id = Guid.NewGuid(),
                Level = "Warning",
                Message = message,
                StackTrace = null,
                Source = source,
                RequestPath = requestPath,
                RequestMethod = requestMethod,
                QueryString = queryString,
                StatusCode = null,
                UserIp = userIp,
                CreatedDate = DateTime.Now
            };

            _context.AppLogs.Add(log);
            await _context.SaveChangesAsync();
        }

        public async Task LogInfoAsync(string message, string source,
            string requestPath, string requestMethod)
        {
            var log = new AppLog
            {
                Id = Guid.NewGuid(),
                Level = "Information",
                Message = message,
                StackTrace = null,
                Source = source,
                RequestPath = requestPath,
                RequestMethod = requestMethod,
                QueryString = null,
                StatusCode = null,
                UserIp = null,
                CreatedDate = DateTime.Now
            };

            _context.AppLogs.Add(log);
            await _context.SaveChangesAsync();
        }

        public async Task LogRequestAsync(string requestPath, string requestMethod, string queryString,
            int statusCode, long durationMs, string userIp)
        {
            var log = new AppLog
            {
                Id = Guid.NewGuid(),
                Level = "Request",
                Message = $"{requestMethod} {requestPath} - {statusCode} ({durationMs}ms)",
                StackTrace = string.Empty,
                Source = "RequestAudit",
                RequestPath = requestPath,
                RequestMethod = requestMethod,
                QueryString = queryString,
                StatusCode = statusCode,
                UserIp = userIp,
                CreatedDate = DateTime.Now
            };

            _context.AppLogs.Add(log);
            await _context.SaveChangesAsync();
        }
    }
}
