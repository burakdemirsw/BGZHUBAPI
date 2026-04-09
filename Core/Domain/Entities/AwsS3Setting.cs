using Domain.Entities.Common;

namespace Domain.Entities
{
    public class AwsS3Setting : BaseEntity
    {
        public string Region { get; set; }
        public string BucketName { get; set; }
        public string AccessKey { get; set; }
        public string SecretKey { get; set; }
        public bool IsActive { get; set; }
        public bool IsBlocked { get; set; }
    }
}
