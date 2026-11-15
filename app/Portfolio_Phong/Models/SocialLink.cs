using System.ComponentModel.DataAnnotations;

namespace Portfolio_Phong.Models
{
    public class SocialLink
    {
        public int Id { get; set; }

        public int PersonalProfileId { get; set; }

        [Required, MaxLength(100)]
        public string Platform { get; set; } = string.Empty;   // youtube, behance, facebook...

        [Required, MaxLength(500)]
        public string Url { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Icon { get; set; }

        public int DisplayOrder { get; set; }

        // =====================================================================
        //  CẤU HÌNH NỀN TẢNG
        // =====================================================================

        public const string WebsitePlatform = "website";

        /// <summary>Nền tảng đã biết: key → (các domain nhận diện, icon mặc định).</summary>
        public static readonly IReadOnlyDictionary<string, (string[] Domains, string Icon)> KnownPlatforms =
            new Dictionary<string, (string[], string)>(StringComparer.OrdinalIgnoreCase)
            {
                ["youtube"] = (new[] { "youtube.com", "youtu.be" }, "youtube"),
                ["vimeo"] = (new[] { "vimeo.com" }, "vimeo"),
                ["behance"] = (new[] { "behance.net" }, "behance"),
                ["dribbble"] = (new[] { "dribbble.com" }, "dribbble"),
                ["facebook"] = (new[] { "facebook.com", "fb.com", "fb.me" }, "facebook"),
                ["instagram"] = (new[] { "instagram.com" }, "instagram"),
                ["threads"] = (new[] { "threads.net", "threads.com" }, "threads"),
                ["tiktok"] = (new[] { "tiktok.com" }, "tiktok"),
                ["linkedin"] = (new[] { "linkedin.com" }, "linkedin"),
                ["x"] = (new[] { "x.com", "twitter.com" }, "x"),
                ["github"] = (new[] { "github.com" }, "github"),
                ["zalo"] = (new[] { "zalo.me" }, "zalo"),
                [WebsitePlatform] = (Array.Empty<string>(), "globe"),
            };

        // =====================================================================
        //  URL & NỀN TẢNG
        // =====================================================================

        /// <summary>Chuẩn hoá URL: thêm https:// nếu thiếu, bỏ khoảng trắng. Trả về null nếu không hợp lệ.</summary>
        public static string? NormalizeUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            url = url.Trim();

            if (!url.Contains("://", StringComparison.Ordinal))
                url = "https://" + url;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || !uri.Host.Contains('.'))
                return null;

            var result = uri.GetComponents(UriComponents.HttpRequestUrl, UriFormat.UriEscaped).TrimEnd('/');
            return result.Length > 500 ? null : result;
        }

        public static bool IsValidUrl(string? url) => NormalizeUrl(url) is not null;

        /// <summary>Nhận diện nền tảng từ URL (vd: https://youtu.be/... → "youtube"). Mặc định "website".</summary>
        public static string DetectPlatform(string url)
        {
            var normalized = NormalizeUrl(url);
            if (normalized is null) return WebsitePlatform;

            var host = new Uri(normalized).Host.ToLowerInvariant();
            foreach (var (platform, info) in KnownPlatforms)
            {
                if (info.Domains.Any(d => host == d || host.EndsWith("." + d)))
                    return platform;
            }
            return WebsitePlatform;
        }

        /// <summary>Chuẩn hoá tên nền tảng về dạng chữ thường, không khoảng trắng.</summary>
        public static string NormalizePlatform(string? platform)
        {
            if (string.IsNullOrWhiteSpace(platform)) return WebsitePlatform;
            var p = platform.Trim().ToLowerInvariant().Replace(" ", "");
            if (p == "twitter") p = "x";
            return p.Length > 100 ? p[..100] : p;
        }

        /// <summary>Icon mặc định của nền tảng.</summary>
        public static string GetDefaultIcon(string platform)
            => KnownPlatforms.TryGetValue(NormalizePlatform(platform), out var info) ? info.Icon : "link";

        // =====================================================================
        //  TẠO / CẬP NHẬT
        // =====================================================================

        /// <summary>
        /// Tạo SocialLink mới. Nếu không truyền platform thì tự nhận diện từ URL.
        /// Ném ArgumentException nếu URL không hợp lệ.
        /// </summary>
        public static SocialLink Create(int personalProfileId, string url, string? platform = null,
            string? icon = null, int displayOrder = 0)
        {
            var normalizedUrl = NormalizeUrl(url)
                ?? throw new ArgumentException("URL không hợp lệ.", nameof(url));

            var p = string.IsNullOrWhiteSpace(platform) ? DetectPlatform(normalizedUrl) : NormalizePlatform(platform);

            return new SocialLink
            {
                PersonalProfileId = personalProfileId,
                Url = normalizedUrl,
                Platform = p,
                Icon = string.IsNullOrWhiteSpace(icon) ? GetDefaultIcon(p) : icon.Trim(),
                DisplayOrder = displayOrder,
            };
        }

        /// <summary>Cập nhật link. Ném ArgumentException nếu URL không hợp lệ.</summary>
        public static void Update(SocialLink link, string url, string? platform = null, string? icon = null)
        {
            var normalizedUrl = NormalizeUrl(url)
                ?? throw new ArgumentException("URL không hợp lệ.", nameof(url));

            link.Url = normalizedUrl;
            link.Platform = string.IsNullOrWhiteSpace(platform) ? DetectPlatform(normalizedUrl) : NormalizePlatform(platform);
            link.Icon = string.IsNullOrWhiteSpace(icon) ? GetDefaultIcon(link.Platform) : icon.Trim();
        }

        // =====================================================================
        //  SẮP XẾP
        // =====================================================================

        /// <summary>Sắp xếp theo DisplayOrder, rồi theo Id.</summary>
        public static List<SocialLink> Sort(IEnumerable<SocialLink> links)
            => links.OrderBy(l => l.DisplayOrder).ThenBy(l => l.Id).ToList();

        /// <summary>
        /// Sắp xếp lại theo danh sách Id truyền vào (vd: kéo thả trên UI).
        /// Link không có trong danh sách sẽ được đặt cuối, giữ thứ tự cũ.
        /// </summary>
        public static void Reorder(IList<SocialLink> links, IReadOnlyList<int> orderedIds)
        {
            var order = 0;
            foreach (var id in orderedIds.Distinct())
            {
                var link = links.FirstOrDefault(l => l.Id == id);
                if (link is not null) link.DisplayOrder = order++;
            }

            var idSet = orderedIds.ToHashSet();
            foreach (var link in Sort(links.Where(l => !idSet.Contains(l.Id))))
                link.DisplayOrder = order++;
        }

        /// <summary>Đánh lại DisplayOrder liên tục 0..n-1 theo thứ tự hiện tại.</summary>
        public static void NormalizeOrder(IEnumerable<SocialLink> links)
        {
            var order = 0;
            foreach (var link in Sort(links)) link.DisplayOrder = order++;
        }

        /// <summary>DisplayOrder tiếp theo khi thêm link mới.</summary>
        public static int NextDisplayOrder(IEnumerable<SocialLink> links)
            => links.Any() ? links.Max(l => l.DisplayOrder) + 1 : 0;
    }
}
