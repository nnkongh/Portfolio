using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Models
{
    public class Video
    {
        public int Id { get; set; }

        [Required, MaxLength(300)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Description { get; set; }

        // Key file trên R2 (giữ tên cột BlobName để không phải migrate DB)
        [Required, MaxLength(500)]
        public string BlobName { get; set; } = string.Empty;      // vd: videos/2026/11/{guid}.mp4

        [MaxLength(500)]
        public string? ThumbnailBlobName { get; set; }

        /// <summary>
        /// Bản preview nhẹ (H.264 ≤1080p, không tiếng, faststart) của đoạn chiếu thử — dùng làm video nền
        /// ở trang Editor / 1st AD / Director. Backend tự tạo bằng ffmpeg (xem PreviewGenerator).
        /// </summary>
        [MaxLength(500)]
        public string? PreviewBlobName { get; set; }

        public PreviewStatus PreviewStatus { get; set; } = PreviewStatus.None;

        /// <summary>Lý do tạo preview thất bại (hiện cho admin).</summary>
        [MaxLength(1000)]
        public string? PreviewError { get; set; }

        [MaxLength(255)]
        public string? OriginalFileName { get; set; }

        [MaxLength(100)]
        public string? ContentType { get; set; }

        public long SizeBytes { get; set; }
        public TimeSpan? Duration { get; set; }

        // Phân loại / hiển thị
        [MaxLength(100)]
        public string? Category { get; set; }

        [MaxLength(500)]
        public string? Tags { get; set; }

        /// <summary>Thể loại phim, vd: "Drama, Short film".</summary>
        [MaxLength(200)]
        public string? Genre { get; set; }

        /// <summary>Thời gian thực hiện phim (nhập tự do), vd: "03/2025 – 06/2025".</summary>
        [MaxLength(100)]
        public string? ProductionPeriod { get; set; }

        /// <summary>Loại dự án ở trang Editor: "Film", "Music Video" hoặc "Commercial / Social Media".</summary>
        [MaxLength(50)]
        public string? ProjectType { get; set; }

        /// <summary>Đạo diễn (Film, Music Video) hoặc nhãn hàng (Commercial / Social Media).</summary>
        [MaxLength(200)]
        public string? Client { get; set; }

        /// <summary>Ê-kíp / credits, mỗi dòng một người, vd: "Quay phim: Trần B".</summary>
        [MaxLength(2000)]
        public string? Credits { get; set; }

        /// <summary>Giây bắt đầu của đoạn chiếu thử ~15 giây trên trang Director. Null = từ đầu.</summary>
        public double? PreviewStartSeconds { get; set; }

        /// <summary>Ảnh của phim, hiển thị trong popup thông tin chi tiết.</summary>
        public List<VideoImage> Images { get; set; } = new();

        /// <summary>Link video đầy đủ trên YouTube, đã chuẩn hoá dạng https://www.youtube.com/watch?v={id}.</summary>
        [MaxLength(100)]
        public string? YouTubeUrl { get; set; }

        public bool IsFeatured { get; set; }
        public int ViewCount { get; set; }

        // Trạng thái
        public VideoStatus Status { get; set; } = VideoStatus.Pending;
        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        // =====================================================================
        //  CẤU HÌNH
        // =====================================================================

        /// <summary>
        /// Cấu hình upload, nạp từ section "VideoUpload" trong appsettings lúc khởi động (xem Program.cs).
        /// Nếu chưa nạp thì dùng giá trị mặc định của <see cref="VideoUploadOptions"/>.
        /// </summary>
        public static VideoUploadOptions Options { get; set; } = new();

        public static long MaxVideoSizeBytes => Options.MaxVideoSizeMB * 1024L * 1024;
        public static long MaxThumbnailSizeBytes => Options.MaxThumbnailSizeMB * 1024L * 1024;
        public static long MaxServerUploadSizeBytes => Options.MaxServerUploadSizeMB * 1024L * 1024;
        public const int MaxTagLength = 50;

        /// <summary>Đuôi file video được phép → content type tương ứng.</summary>
        public static readonly IReadOnlyDictionary<string, string> AllowedVideoTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [".mp4"] = "video/mp4",
                [".mov"] = "video/quicktime",
                [".webm"] = "video/webm",
                [".m4v"] = "video/x-m4v",
                [".avi"] = "video/x-msvideo",
                [".mkv"] = "video/x-matroska",
            };

        /// <summary>Đuôi file ảnh thumbnail được phép → content type tương ứng.</summary>
        public static readonly IReadOnlyDictionary<string, string> AllowedThumbnailTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [".jpg"] = "image/jpeg",
                [".jpeg"] = "image/jpeg",
                [".png"] = "image/png",
                [".webp"] = "image/webp",
            };

        // =====================================================================
        //  VALIDATE & TẠO MỚI
        // =====================================================================

        /// <summary>Kiểm tra file video trước khi upload (đuôi file, content type, dung lượng).</summary>
        public static bool ValidateVideoFile(string fileName, string? contentType, long sizeBytes, out string? error)
            => ValidateFile(fileName, contentType, sizeBytes, AllowedVideoTypes, MaxVideoSizeBytes, out error);

        /// <summary>Kiểm tra file ảnh thumbnail trước khi upload.</summary>
        public static bool ValidateThumbnailFile(string fileName, string? contentType, long sizeBytes, out string? error)
            => ValidateFile(fileName, contentType, sizeBytes, AllowedThumbnailTypes, MaxThumbnailSizeBytes, out error);

        /// <summary>
        /// Tạo record Video mới ở trạng thái Pending, kèm BlobName đã sinh sẵn.
        /// Ném ArgumentException nếu dữ liệu không hợp lệ.
        /// </summary>
        public static Video Create(
            string title,
            string originalFileName,
            string? contentType,
            long sizeBytes,
            string? description = null,
            string? category = null,
            IEnumerable<string>? tags = null,
            bool isFeatured = false,
            string? youTubeUrl = null,
            string? genre = null,
            string? productionPeriod = null,
            string? credits = null,
            double? previewStartSeconds = null,
            string? projectType = null,
            string? client = null)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Tiêu đề không được để trống.", nameof(title));

            if (!ValidateVideoFile(originalFileName, contentType, sizeBytes, out var error))
                throw new ArgumentException(error, nameof(originalFileName));

            var ext = Path.GetExtension(originalFileName);

            return new Video
            {
                Title = title.Trim(),
                Description = NullIfEmpty(description),
                OriginalFileName = Path.GetFileName(originalFileName),
                ContentType = AllowedVideoTypes[ext],
                SizeBytes = sizeBytes,
                Category = NullIfEmpty(category),
                Tags = tags is null ? null : JoinTags(tags),
                YouTubeUrl = NormalizeYouTubeUrl(youTubeUrl),
                Genre = NullIfEmpty(genre),
                ProductionPeriod = NullIfEmpty(productionPeriod),
                Credits = NullIfEmpty(credits),
                PreviewStartSeconds = NormalizePreviewStart(previewStartSeconds),
                ProjectType = NullIfEmpty(projectType),
                Client = NullIfEmpty(client),
                IsFeatured = isFeatured,
                BlobName = GenerateBlobName("videos", ext),
                Status = VideoStatus.Pending,
                CreatedAt = DateTime.UtcNow,
            };
        }

        /// <summary>Cập nhật thông tin hiển thị của video.</summary>
        public static void UpdateInfo(Video video, string title, string? description, string? category,
            IEnumerable<string>? tags, bool isFeatured, string? youTubeUrl,
            string? genre = null, string? productionPeriod = null,
            string? credits = null, double? previewStartSeconds = null,
            string? projectType = null, string? client = null)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Tiêu đề không được để trống.", nameof(title));

            var normalizedYouTubeUrl = NormalizeYouTubeUrl(youTubeUrl);

            video.Title = title.Trim();
            video.Description = NullIfEmpty(description);
            video.Category = NullIfEmpty(category);
            video.Tags = tags is null ? null : JoinTags(tags);
            video.YouTubeUrl = normalizedYouTubeUrl;
            video.Genre = NullIfEmpty(genre);
            video.ProductionPeriod = NullIfEmpty(productionPeriod);
            video.Credits = NullIfEmpty(credits);
            video.PreviewStartSeconds = NormalizePreviewStart(previewStartSeconds);
            video.ProjectType = NullIfEmpty(projectType);
            video.Client = NullIfEmpty(client);
            video.IsFeatured = isFeatured;
            video.UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>Giây bắt đầu đoạn chiếu thử: âm hoặc 0 → null (chiếu từ đầu).</summary>
        public static double? NormalizePreviewStart(double? seconds)
            => seconds is > 0 ? Math.Round(seconds.Value, 1) : null;

        /// <summary>Sinh tên blob dạng {prefix}/yyyy/MM/{guid}{ext}.</summary>
        public static string GenerateBlobName(string prefix, string extension)
        {
            var now = DateTime.UtcNow;
            extension = extension.StartsWith('.') ? extension : "." + extension;
            return $"{prefix.Trim('/')}/{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        }

        // =====================================================================
        //  TRẠNG THÁI
        // =====================================================================

        /// <summary>Các bước chuyển trạng thái hợp lệ.</summary>
        public static bool CanTransition(VideoStatus from, VideoStatus to) => (from, to) switch
        {
            (VideoStatus.Pending, VideoStatus.Processing) => true,
            (VideoStatus.Pending, VideoStatus.Failed) => true,
            (VideoStatus.Processing, VideoStatus.Ready) => true,
            (VideoStatus.Processing, VideoStatus.Failed) => true,
            (VideoStatus.Failed, VideoStatus.Pending) => true,   // cho phép upload lại
            _ => false,
        };

        public static void MarkProcessing(Video video) => ChangeStatus(video, VideoStatus.Processing);

        public static void MarkReady(Video video, TimeSpan? duration = null, string? thumbnailBlobName = null)
        {
            ChangeStatus(video, VideoStatus.Ready);
            if (duration.HasValue) video.Duration = duration;
            if (!string.IsNullOrWhiteSpace(thumbnailBlobName)) video.ThumbnailBlobName = thumbnailBlobName;
        }

        public static void MarkFailed(Video video) => ChangeStatus(video, VideoStatus.Failed);

        /// <summary>Đưa video Failed về Pending với BlobName mới để upload lại.</summary>
        public static void ResetForReupload(Video video)
        {
            ChangeStatus(video, VideoStatus.Pending);
            var ext = Path.GetExtension(video.BlobName);
            video.BlobName = GenerateBlobName("videos", string.IsNullOrEmpty(ext) ? ".mp4" : ext);
        }

        public static void SoftDelete(Video video)
        {
            if (video.IsDeleted) return;
            video.IsDeleted = true;
            video.IsFeatured = false;
            video.DeletedAt = DateTime.UtcNow;
            video.UpdatedAt = DateTime.UtcNow;
        }

        public static void Restore(Video video)
        {
            if (!video.IsDeleted) return;
            video.IsDeleted = false;
            video.DeletedAt = null;
            video.UpdatedAt = DateTime.UtcNow;
        }

        public static void SetFeatured(Video video, bool isFeatured)
        {
            if (isFeatured && !IsPubliclyVisible(video))
                throw new InvalidOperationException("Chỉ video đã sẵn sàng mới được đặt nổi bật.");
            video.IsFeatured = isFeatured;
            video.UpdatedAt = DateTime.UtcNow;
        }

        public static void IncrementViewCount(Video video)
        {
            if (IsPubliclyVisible(video)) video.ViewCount++;
        }

        /// <summary>Video có được hiển thị ra trang public không.</summary>
        public static bool IsPubliclyVisible(Video video)
            => video.Status == VideoStatus.Ready && !video.IsDeleted;

        // =====================================================================
        //  TAGS & FORMAT
        // =====================================================================

        /// <summary>Tách chuỗi tags ("a, b, c") thành danh sách.</summary>
        public static List<string> ParseTags(string? tags)
            => string.IsNullOrWhiteSpace(tags)
                ? new List<string>()
                : tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                      .Distinct(StringComparer.OrdinalIgnoreCase)
                      .ToList();

        /// <summary>Chuẩn hoá và nối danh sách tags thành chuỗi (bỏ trùng, cắt độ dài, tối đa 500 ký tự).</summary>
        public static string? JoinTags(IEnumerable<string> tags)
        {
            var result = new List<string>();
            var total = 0;
            foreach (var raw in tags)
            {
                var tag = raw?.Trim().Replace(",", " ");
                if (string.IsNullOrEmpty(tag)) continue;
                if (tag.Length > MaxTagLength) tag = tag[..MaxTagLength];
                if (result.Contains(tag, StringComparer.OrdinalIgnoreCase)) continue;

                var added = tag.Length + (result.Count > 0 ? 2 : 0);
                if (total + added > 500) break;
                result.Add(tag);
                total += added;
            }
            return result.Count == 0 ? null : string.Join(", ", result);
        }

        /// <summary>
        /// Chuẩn hoá link YouTube (watch, youtu.be, shorts, embed, live) về dạng watch?v={id}.
        /// Trả về null nếu để trống; ném ArgumentException nếu không phải link video YouTube.
        /// </summary>
        public static string? NormalizeYouTubeUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;

            var normalized = SocialLink.NormalizeUrl(url);
            var id = normalized is null ? null : ExtractYouTubeId(new Uri(normalized));
            if (id is null)
                throw new ArgumentException("Link YouTube không hợp lệ. Hãy dán link của video, ví dụ https://youtu.be/abc123XYZ_0.", nameof(url));

            return $"https://www.youtube.com/watch?v={id}";
        }

        private static string? ExtractYouTubeId(Uri uri)
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            string? id = null;

            switch (uri.Host.ToLowerInvariant())
            {
                case "youtu.be" when segments.Length == 1:
                    id = segments[0];
                    break;
                case "youtube.com" or "www.youtube.com" or "m.youtube.com":
                    if (segments is ["watch"])
                        id = QueryHelpers.ParseQuery(uri.Query).TryGetValue("v", out var v) ? v.ToString() : null;
                    else if (segments is ["shorts" or "embed" or "live", var pathId])
                        id = pathId;
                    break;
            }

            return id is not null && YouTubeIdPattern.IsMatch(id) ? id : null;
        }

        private static readonly Regex YouTubeIdPattern = new("^[A-Za-z0-9_-]{11}$", RegexOptions.Compiled);

        /// <summary>Hiển thị thời lượng: 1:05 hoặc 1:02:05.</summary>
        public static string FormatDuration(TimeSpan? duration)
        {
            if (duration is null) return "--:--";
            var d = duration.Value;
            return d.TotalHours >= 1
                ? $"{(int)d.TotalHours}:{d.Minutes:D2}:{d.Seconds:D2}"
                : $"{d.Minutes}:{d.Seconds:D2}";
        }

        /// <summary>Hiển thị dung lượng: 12.3 MB.</summary>
        public static string FormatSize(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double size = bytes;
            var i = 0;
            while (size >= 1024 && i < units.Length - 1) { size /= 1024; i++; }
            return $"{size:0.#} {units[i]}";
        }

        // =====================================================================
        //  TRUY VẤN (dùng được với EF Core IQueryable)
        // =====================================================================

        /// <summary>Chỉ lấy video hiển thị public.</summary>
        public static IQueryable<Video> QueryPublic(IQueryable<Video> source)
            => source.Where(v => v.Status == VideoStatus.Ready && !v.IsDeleted);

        /// <summary>Lọc theo từ khoá (tiêu đề/mô tả/tags), category, tag.</summary>
        public static IQueryable<Video> Search(IQueryable<Video> source, string? keyword = null,
            string? category = null, string? tag = null, bool? featuredOnly = null)
        {
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim();
                source = source.Where(v => v.Title.Contains(k)
                                        || (v.Description != null && v.Description.Contains(k))
                                        || (v.Tags != null && v.Tags.Contains(k)));
            }
            if (!string.IsNullOrWhiteSpace(category))
            {
                var c = category.Trim();
                source = source.Where(v => v.Category == c);
            }
            if (!string.IsNullOrWhiteSpace(tag))
            {
                var t = tag.Trim();
                source = source.Where(v => v.Tags != null && v.Tags.Contains(t));
            }
            if (featuredOnly == true)
                source = source.Where(v => v.IsFeatured);

            return source;
        }

        /// <summary>Sắp xếp hiển thị: nổi bật trước, sau đó mới nhất.</summary>
        public static IOrderedQueryable<Video> OrderForDisplay(IQueryable<Video> source)
            => source.OrderByDescending(v => v.IsFeatured).ThenByDescending(v => v.CreatedAt);

        /// <summary>Phân trang (page bắt đầu từ 1, pageSize giới hạn 1..100).</summary>
        public static IQueryable<Video> Paginate(IQueryable<Video> source, int page, int pageSize)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            return source.Skip((page - 1) * pageSize).Take(pageSize);
        }

        // =====================================================================
        //  LƯU TRỮ (CLOUDFLARE R2)
        // =====================================================================

        /// <summary>
        /// Upload video qua server — chỉ dành cho file nhỏ (≤ MaxServerUploadSizeMB).
        /// Video lớn hơn phải upload thẳng lên R2 qua <see cref="GetUploadUri"/>.
        /// Upload xong chuyển sang Processing.
        /// </summary>
        public static async Task UploadAsync(IStorageService storage, Video video, Stream content,
            CancellationToken ct = default)
        {
            if (video.SizeBytes > MaxServerUploadSizeBytes)
                throw new InvalidOperationException(
                    $"Video lớn hơn {FormatSize(MaxServerUploadSizeBytes)} phải upload trực tiếp lên R2 (GetUploadUri).");

            await storage.UploadAsync(video.BlobName, content, video.ContentType ?? "application/octet-stream", ct: ct);
            MarkProcessing(video);
        }

        /// <summary>Upload thumbnail cho video, xoá thumbnail cũ (nếu có).</summary>
        public static async Task UploadThumbnailAsync(IStorageService storage, Video video, Stream content,
            string fileName, string? contentType, long sizeBytes, CancellationToken ct = default)
        {
            if (!ValidateThumbnailFile(fileName, contentType, sizeBytes, out var error))
                throw new ArgumentException(error, nameof(fileName));

            var ext = Path.GetExtension(fileName);
            var newKey = GenerateBlobName("thumbnails", ext);
            await storage.UploadAsync(newKey, content, AllowedThumbnailTypes[ext], ImmutableCacheControl, ct: ct);

            var oldKey = video.ThumbnailBlobName;
            video.ThumbnailBlobName = newKey;
            video.UpdatedAt = DateTime.UtcNow;

            await storage.DeleteAsync(oldKey, ct);
        }

        /// <summary>
        /// URL presigned PUT cho client upload trực tiếp lên R2 (khuyên dùng cho video lớn).
        /// Client PUT file kèm header Content-Type đúng với video.ContentType,
        /// sau đó gọi <see cref="ConfirmDirectUploadAsync"/>.
        /// </summary>
        public static Uri GetUploadUri(IStorageService storage, Video video, TimeSpan? validFor = null)
        {
            if (video.Status != VideoStatus.Pending)
                throw new InvalidOperationException("Chỉ video ở trạng thái Pending mới được upload.");

            return storage.GetUploadUrl(video.BlobName, video.ContentType ?? "application/octet-stream",
                validFor ?? TimeSpan.FromHours(2));
        }

        /// <summary>
        /// Xác nhận client đã upload trực tiếp xong: kiểm tra file tồn tại, dung lượng.
        /// Trả về false (và MarkFailed nếu file sai) khi không hợp lệ.
        /// </summary>
        public static async Task<bool> ConfirmDirectUploadAsync(IStorageService storage, Video video,
            CancellationToken ct = default)
        {
            var info = await storage.GetInfoAsync(video.BlobName, ct);
            if (info is null) return false;

            if (info.SizeBytes <= 0 || info.SizeBytes > MaxVideoSizeBytes)
            {
                await storage.DeleteAsync(video.BlobName, ct);
                MarkFailed(video);
                return false;
            }

            video.SizeBytes = info.SizeBytes;
            MarkProcessing(video);
            return true;
        }

        /// <summary>URL xem video (mặc định 1 giờ nếu dùng presigned).</summary>
        public static Uri GetVideoUri(IStorageService storage, Video video, TimeSpan? validFor = null)
            => storage.GetReadUrl(video.BlobName, validFor ?? TimeSpan.FromHours(1));

        /// <summary>URL thumbnail, null nếu chưa có thumbnail.</summary>
        public static Uri? GetThumbnailUri(IStorageService storage, Video video, TimeSpan? validFor = null)
            => string.IsNullOrEmpty(video.ThumbnailBlobName)
                ? null
                : storage.GetReadUrl(video.ThumbnailBlobName, validFor ?? TimeSpan.FromHours(1));

        /// <summary>
        /// URL bản preview, null nếu chưa có. Trong lúc đang tạo lại (vd vừa đổi giây bắt đầu) vẫn trả bản cũ
        /// cho tới khi bản mới xong — PreviewBlobName chỉ được ghi khi file đã upload thành công.
        /// </summary>
        public static Uri? GetPreviewUri(IStorageService storage, Video video, TimeSpan? validFor = null)
            => !string.IsNullOrEmpty(video.PreviewBlobName)
                ? storage.GetReadUrl(video.PreviewBlobName, validFor ?? TimeSpan.FromHours(1))
                : null;

        // =====================================================================
        //  PREVIEW (bản nhẹ cho video nền)
        // =====================================================================

        /// <summary>
        /// Key cố định của bản preview, suy ra từ file gốc + giây bắt đầu đoạn chiếu thử:
        /// videos/2026/11/abc.mp4 (bắt đầu 12.5s) → previews/2026/11/abc-s12.5.mp4.
        /// Cố định nên chạy lại / nhiều máy cùng làm cũng không sinh file rác, và đổi giây bắt đầu là ra key mới.
        /// </summary>
        public static string PreviewKeyFor(Video video)
        {
            var start = (video.PreviewStartSeconds ?? 0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return $"previews/{StripPrefixAndExtension(video.BlobName)}-s{start}.mp4";
        }

        /// <summary>Key cố định của thumbnail tự tạo (chỉ dùng khi admin chưa upload ảnh bìa).</summary>
        public static string AutoThumbnailKeyFor(Video video)
            => $"thumbnails/auto/{StripPrefixAndExtension(video.BlobName)}.jpg";

        /// <summary>Cần (tạo lại) preview: file mới, đổi giây bắt đầu, hoặc admin bấm tạo lại.</summary>
        public static void RequestPreview(Video video)
        {
            video.PreviewStatus = PreviewStatus.Pending;
            video.PreviewError = null;
        }

        /// <summary>Preview hiện có có khớp file gốc + giây bắt đầu hiện tại không.</summary>
        public static bool HasCurrentPreview(Video video)
            => video.PreviewStatus == PreviewStatus.Ready && video.PreviewBlobName == PreviewKeyFor(video);

        private static string StripPrefixAndExtension(string blobName)
        {
            var slash = blobName.IndexOf('/');
            var rest = slash >= 0 ? blobName[(slash + 1)..] : blobName;
            var dot = rest.LastIndexOf('.');
            return dot > rest.LastIndexOf('/') ? rest[..dot] : rest;
        }

        /// <summary>Xoá vĩnh viễn file video + thumbnail + preview + ảnh phim trên R2 (dùng khi hard delete).</summary>
        public static async Task DeleteFilesAsync(IStorageService storage, Video video, CancellationToken ct = default)
        {
            await storage.DeleteAsync(video.BlobName, ct);
            await storage.DeleteAsync(video.ThumbnailBlobName, ct);
            await storage.DeleteAsync(video.PreviewBlobName, ct);
            foreach (var image in video.Images)
                await storage.DeleteAsync(image.BlobName, ct);
        }

        /// <summary>Key file luôn mới (có GUID) nên cho trình duyệt/CDN cache lâu được.</summary>
        public const string ImmutableCacheControl = "public, max-age=31536000, immutable";

        // =====================================================================
        //  PRIVATE
        // =====================================================================

        private static void ChangeStatus(Video video, VideoStatus to)
        {
            if (video.Status == to) return;
            if (!CanTransition(video.Status, to))
                throw new InvalidOperationException($"Không thể chuyển trạng thái từ {video.Status} sang {to}.");
            video.Status = to;
            video.UpdatedAt = DateTime.UtcNow;
        }

        private static bool ValidateFile(string fileName, string? contentType, long sizeBytes,
            IReadOnlyDictionary<string, string> allowed, long maxSize, out string? error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(fileName))
                error = "Tên file không hợp lệ.";
            else if (!allowed.TryGetValue(Path.GetExtension(fileName), out var expectedType))
                error = $"Chỉ chấp nhận các định dạng: {string.Join(", ", allowed.Keys)}.";
            else if (!string.IsNullOrWhiteSpace(contentType)
                     && !contentType.Equals(expectedType, StringComparison.OrdinalIgnoreCase)
                     && !contentType.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase)
                     && !allowed.Values.Contains(contentType, StringComparer.OrdinalIgnoreCase))
                error = $"Content type '{contentType}' không hợp lệ.";
            else if (sizeBytes <= 0)
                error = "File rỗng.";
            else if (sizeBytes > maxSize)
                error = $"File vượt quá dung lượng cho phép ({FormatSize(maxSize)}).";

            return error is null;
        }

        private static string? NullIfEmpty(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>Cấu hình upload video — map với section "VideoUpload" trong appsettings.json.</summary>
    public class VideoUploadOptions
    {
        public const string SectionName = "VideoUpload";

        /// <summary>Dung lượng video tối đa (MB). Web chỉ lưu clip ngắn, video đầy đủ đặt trên YouTube.</summary>
        public long MaxVideoSizeMB { get; set; } = 130;

        /// <summary>Dung lượng thumbnail tối đa (MB).</summary>
        public long MaxThumbnailSizeMB { get; set; } = 5;

        /// <summary>Video lớn hơn mức này không được upload qua server, phải upload thẳng lên R2 (MB).</summary>
        public long MaxServerUploadSizeMB { get; set; } = 130;
    }

    public enum VideoStatus
    {
        Pending = 0,     // đã tạo record, chờ upload
        Processing = 1,  // đã upload, đang tạo thumbnail/đọc metadata
        Ready = 2,       // sẵn sàng hiển thị
        Failed = 3       // lỗi upload/xử lý
    }

    /// <summary>Trạng thái bản preview nhẹ cho video nền.</summary>
    public enum PreviewStatus
    {
        None = 0,        // chưa có (video cũ trước khi có tính năng này → backend tự tạo khi khởi động)
        Pending = 1,     // đang chờ trong hàng đợi
        Processing = 2,  // ffmpeg đang chạy
        Ready = 3,       // đã có, giao diện dùng PreviewBlobName
        Failed = 4       // lỗi — giao diện dùng file gốc, admin có thể bấm tạo lại
    }
}
