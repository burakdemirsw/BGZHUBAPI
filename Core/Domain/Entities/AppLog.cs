using System;

namespace Domain.Entities
{
    public class AppLog
    {
        public Guid Id { get; set; }
        public string Level { get; set; }
        public string Message { get; set; }
        public string StackTrace { get; set; }
        public string Source { get; set; }
        public string RequestPath { get; set; }
        public string RequestMethod { get; set; }
        public string QueryString { get; set; }
        public int? StatusCode { get; set; }
        public string UserIp { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
