namespace Portfolio_Phong.Options
{
    /// <summary>Section "CloudflareR2" trong appsettings.</summary>
    public class R2Options
    {
        public const string SectionName = "CloudflareR2";

        public string AccountId { get; set; } = string.Empty;
        public string AccessKey { get; set; } = string.Empty;
        public string SecretKey { get; set; } = string.Empty;
        public string BucketName { get; set; } = string.Empty;

        /// <summary>
        /// (Tuỳ chọn) Domain public của bucket, vd: https://media.example.com hoặc https://pub-xxx.r2.dev.
        /// Có → URL xem file là URL public (cache được). Không có → dùng URL ký sẵn (presigned) có hạn.
        /// </summary>
        public string? PublicBaseUrl { get; set; }
    }
}
