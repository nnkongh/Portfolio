using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Portfolio_Phong.Data;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Models;
using Portfolio_Phong.Options;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Services
{
    /// <summary>
    /// Static JSON API: toàn bộ nội dung public được dựng sẵn thành 1 file JSON trên R2.
    /// Giao diện đọc thẳng file này từ Cloudflare → người xem không cần gọi API / đánh thức máy chủ + DB.
    /// </summary>
    public sealed record SiteSnapshot(
        int Version,
        DateTime GeneratedAt,
        DateTime? LastUpdatedAt,
        ProfileDto? Profile,
        List<string> Categories,
        List<VideoDto> Videos,
        List<UpcomingProjectDto> Upcoming);

    /// <summary>
    /// Dựng lại snapshot.json mỗi khi nội dung thay đổi (gom các lần lưu liên tiếp trong vài giây thành 1 lần).
    /// Khi khởi động: nếu chưa có snapshot trên R2 thì dựng luôn.
    ///
    /// Hai lớp bảo vệ (sau sự cố 29/11/2026: DB local 1 video đè mất snapshot 27 video của production):
    ///  - Sao lưu: trước khi ghi đè, bản đang có được chép sang site/backups/snapshot-{UTC}.json.
    ///    Khôi phục = chép một bản backup đè lại site/snapshot.json.
    ///  - Chặn tụt bất thường: bản cũ có từ <see cref="ShrinkGuardMinVideos"/> video trở lên mà bản mới còn
    ///    dưới <see cref="ShrinkGuardMinRatio"/> số đó → KHÔNG ghi. Xoá thật nhiều video một lúc thì gọi
    ///    POST /api/admin/site/snapshot?force=true.
    /// </summary>
    public sealed class SiteSnapshotPublisher : BackgroundService
    {
        public const string SnapshotKey = "site/snapshot.json";
        public const string BackupPrefix = "site/backups/";
        private const int SchemaVersion = 1;

        /// <summary>Bản cũ ít hơn số này thì không chặn (site mới, đang nhập liệu).</summary>
        public const int ShrinkGuardMinVideos = 5;

        /// <summary>Bản mới phải còn ít nhất tỉ lệ này so với bản cũ (27 → 13 bị chặn, 27 → 14 cho qua).</summary>
        public const double ShrinkGuardMinRatio = 0.5;

        /// <summary>Chờ thêm sau lần lưu cuối để gom nhiều thao tác admin liên tiếp.</summary>
        private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(3);

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() },
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        private readonly Channel<bool> _requests = Channel.CreateBounded<bool>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

        private readonly IServiceScopeFactory _scopes;
        private readonly IStorageService _storage;
        private readonly ILogger<SiteSnapshotPublisher> _logger;
        private readonly bool _enabled;

        public SiteSnapshotPublisher(IServiceScopeFactory scopes, IStorageService storage,
            IOptions<R2Options> r2, IHostEnvironment env, IConfiguration config, ILogger<SiteSnapshotPublisher> logger)
        {
            _scopes = scopes;
            _storage = storage;
            _logger = logger;

            // Snapshot chứa URL file → phải là URL public cố định. Presigned URL hết hạn sau tối đa 7 ngày, không dùng được.
            _enabled = storage is LocalStorageService || !string.IsNullOrWhiteSpace(r2.Value.PublicBaseUrl);
            if (!_enabled)
                logger.LogWarning("Chưa cấu hình CloudflareR2:PublicBaseUrl → tắt snapshot.json (giao diện sẽ gọi API như cũ).");

            // Chạy local (Development) nhưng trỏ vào R2 THẬT: DB local khác DB production → nếu ghi snapshot.json
            // sẽ đè mất nội dung của website thật. Chỉ bật khi cố ý đặt Snapshot:PublishFromDevelopment = true.
            if (_enabled && env.IsDevelopment() && storage is not LocalStorageService
                && !config.GetValue<bool>("Snapshot:PublishFromDevelopment"))
            {
                _enabled = false;
                logger.LogWarning("Development + R2 thật → KHÔNG ghi {Key} (tránh đè dữ liệu production bằng DB local). " +
                                  "Đặt Snapshot:PublishFromDevelopment = true nếu thật sự muốn.", SnapshotKey);
            }
        }

        /// <summary>Yêu cầu dựng lại snapshot (không chặn, gọi nhiều lần chỉ dựng 1 lần).</summary>
        public void Request()
        {
            if (_enabled) _requests.Writer.TryWrite(true);
        }

        /// <summary>Dựng + upload ngay (dùng cho API admin).</summary>
        /// <param name="force">Bỏ qua chặn tụt bất thường (vẫn sao lưu bản cũ).</param>
        public async Task<SiteSnapshot> PublishNowAsync(bool force = false, CancellationToken ct = default)
        {
            if (!_enabled)
                throw new InvalidOperationException("Chưa cấu hình CloudflareR2:PublicBaseUrl nên không thể tạo snapshot.json.");

            using var scope = _scopes.CreateScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<AppDbContext>();
            var videos = sp.GetRequiredService<IVideoService>();
            var upcoming = sp.GetRequiredService<IUpcomingService>();

            ProfileDto? profile;
            try { profile = await sp.GetRequiredService<IProfileService>().GetPublicAsync(ct); }
            catch (KeyNotFoundException) { profile = null; }

            var snapshot = new SiteSnapshot(
                SchemaVersion,
                DateTime.UtcNow,
                await db.GetLastUpdatedAsync(ct),
                profile,
                await videos.GetCategoriesAsync(ct),
                await videos.GetAllPublicDetailedAsync(ct),
                await upcoming.GetPublishedAsync(ct));

            var current = await ReadCurrentAsync(ct);
            if (current is not null)
            {
                if (!force && IsSuspiciousShrink(current.Value.Videos, snapshot.Videos.Count))
                    throw new InvalidOperationException(
                        $"Không cập nhật {SnapshotKey}: số video tụt từ {current.Value.Videos} xuống {snapshot.Videos.Count}. " +
                        "Nếu đúng là đã xoá nhiều video, gọi lại với ?force=true.");

                // Sao lưu bản đang có trước khi ghi đè (tên theo thời điểm UTC, không bao giờ trùng/ghi đè nhau)
                using var backup = new MemoryStream(current.Value.Bytes);
                var backupKey = $"{BackupPrefix}snapshot-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.json";
                await _storage.UploadAsync(backupKey, backup, "application/json; charset=utf-8",
                    cacheControl: "no-store", ct: ct);
            }

            using var stream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(snapshot, JsonOptions));
            // Cache ngắn: nội dung mới hiện ra cho khách trong ~1 phút sau khi admin lưu
            await _storage.UploadAsync(SnapshotKey, stream, "application/json; charset=utf-8",
                cacheControl: "public, max-age=60", ct: ct);

            _logger.LogInformation("Đã cập nhật {Key}: {Videos} video, {Upcoming} dự án.",
                SnapshotKey, snapshot.Videos.Count, snapshot.Upcoming.Count);
            return snapshot;
        }

        /// <summary>True nếu bản mới ít video bất thường so với bản đang có (có thể do trỏ nhầm DB).</summary>
        public static bool IsSuspiciousShrink(int currentVideos, int newVideos)
            => currentVideos >= ShrinkGuardMinVideos && newVideos < currentVideos * ShrinkGuardMinRatio;

        /// <summary>Đọc snapshot đang có trên storage: nội dung gốc (để sao lưu) + số video. Null nếu chưa có.</summary>
        private async Task<(byte[] Bytes, int Videos)?> ReadCurrentAsync(CancellationToken ct)
        {
            if (await _storage.GetInfoAsync(SnapshotKey, ct) is null) return null;

            var tmp = Path.GetTempFileName();
            try
            {
                await _storage.DownloadToFileAsync(SnapshotKey, tmp, ct);
                var bytes = await File.ReadAllBytesAsync(tmp, ct);

                var videos = 0;
                try
                {
                    using var doc = JsonDocument.Parse(bytes);
                    if (doc.RootElement.TryGetProperty("videos", out var v) && v.ValueKind == JsonValueKind.Array)
                        videos = v.GetArrayLength();
                }
                catch (JsonException)
                {
                    // File hỏng → vẫn sao lưu nguyên trạng, không dùng để chặn
                    _logger.LogWarning("{Key} hiện tại không phải JSON hợp lệ, bỏ qua kiểm tra số video.", SnapshotKey);
                }
                return (bytes, videos);
            }
            finally
            {
                File.Delete(tmp);
            }
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_enabled) return;

            try
            {
                if (await _storage.GetInfoAsync(SnapshotKey, stoppingToken) is null) Request();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Không kiểm tra được {Key} trên storage.", SnapshotKey);
            }

            await foreach (var _ in _requests.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await Task.Delay(Debounce, stoppingToken);
                    _requests.Reader.TryRead(out var _);   // các yêu cầu tới trong lúc chờ đã được gộp vào lần này
                    await PublishNowAsync(ct: stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Tạo {Key} thất bại, sẽ thử lại ở lần lưu tiếp theo.", SnapshotKey);
                }
            }
        }
    }

    /// <summary>
    /// Bắt mọi lần lưu có thay đổi nội dung. AppDbContext đã đánh dấu SiteState khi có thay đổi thật
    /// (bỏ qua tăng lượt xem) → chỉ cần nhìn SiteState để biết có cần dựng lại snapshot không.
    /// </summary>
    public sealed class SiteSnapshotInterceptor : SaveChangesInterceptor
    {
        private readonly SiteSnapshotPublisher _publisher;

        public SiteSnapshotInterceptor(SiteSnapshotPublisher publisher) => _publisher = publisher;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Check(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Check(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        private void Check(DbContext? context)
        {
            // Snapshot được dựng sau vài giây (debounce) nên lúc đó giao dịch này đã ghi xong
            if (context?.ChangeTracker.Entries<SiteState>()
                    .Any(e => e.State is EntityState.Added or EntityState.Modified) == true)
                _publisher.Request();
        }
    }
}
