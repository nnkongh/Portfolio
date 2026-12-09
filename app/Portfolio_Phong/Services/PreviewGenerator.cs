using System.Diagnostics;
using System.Globalization;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Portfolio_Phong.Data;
using Portfolio_Phong.Models;
using Portfolio_Phong.Options;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Services
{
    /// <summary>
    /// Tạo bản preview nhẹ cho video nền (Editor / 1st AD / Director) bằng ffmpeg.
    ///
    /// File gốc upload lên thường là bản master (~100 Mbps, 4K, HEVC, không faststart) — phát làm nền thì giật
    /// và hay đen màn hình. Với mỗi video, service này: tải file gốc về thư mục tạm → ffmpeg cắt đoạn chiếu thử
    /// (PreviewStartSeconds, dài Preview:Seconds) thành H.264 ≤1080p, không tiếng, faststart → upload lên R2
    /// → ghi PreviewBlobName. Chưa có ảnh bìa thì lấy luôn 1 khung hình làm thumbnail.
    ///
    /// Xử lý lần lượt từng video (ffmpeg tốn CPU/RAM). Khi khởi động, tự đưa vào hàng đợi các video chưa có
    /// preview hoặc đang làm dở (app bị tắt giữa chừng) → video cũ cũng tự có preview, không mất việc.
    /// Không có ffmpeg → chỉ ghi cảnh báo, giao diện dùng file gốc như cũ.
    /// </summary>
    public sealed class PreviewGenerator : BackgroundService
    {
        private const int MinPreviewBytes = 10 * 1024;   // nhỏ hơn mức này coi như ffmpeg không ra hình

        private readonly Channel<int> _queue = Channel.CreateUnbounded<int>();
        private readonly HashSet<int> _queued = new();
        private readonly IServiceScopeFactory _scopes;
        private readonly IStorageService _storage;
        private readonly PreviewOptions _options;
        private readonly ILogger<PreviewGenerator> _logger;
        private volatile bool _available;

        public PreviewGenerator(IServiceScopeFactory scopes, IStorageService storage,
            IOptions<PreviewOptions> options, ILogger<PreviewGenerator> logger)
        {
            _scopes = scopes;
            _storage = storage;
            _options = options.Value;
            _logger = logger;
        }

        /// <summary>Có ffmpeg và đang bật (sau khi khởi động xong).</summary>
        public bool IsAvailable => _available;

        /// <summary>Đưa video vào hàng đợi (không chặn; đã có trong hàng đợi thì bỏ qua).</summary>
        public void Enqueue(int videoId)
        {
            if (!_options.Enabled) return;
            lock (_queued)
            {
                if (!_queued.Add(videoId)) return;
            }
            _queue.Writer.TryWrite(videoId);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled)
            {
                _logger.LogInformation("Preview:Enabled = false → không tạo preview, giao diện dùng file video gốc.");
                return;
            }

            await Task.Yield();   // không chặn app khởi động

            var version = await CheckFfmpegAsync(stoppingToken);
            if (version is null)
            {
                _logger.LogWarning("Không chạy được ffmpeg ({Path}) → tắt tạo preview, giao diện dùng file video gốc. " +
                                   "Cài ffmpeg hoặc đặt Preview:FfmpegPath.", _options.FfmpegPath);
                return;
            }
            _available = true;
            _logger.LogInformation("Tạo preview bằng {Version}.", version);

            await EnqueueBacklogAsync(stoppingToken);

            await foreach (var id in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                lock (_queued) _queued.Remove(id);
                try
                {
                    await ProcessAsync(id, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;   // app đang tắt: video ở trạng thái Processing → lần khởi động sau làm tiếp
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Tạo preview cho video #{Id} thất bại.", id);
                    await MarkFailedAsync(id, ex.Message);
                }
            }
        }

        // ---------------------------------------------------------------------
        //  Khởi động: tìm video cần preview
        // ---------------------------------------------------------------------

        private async Task EnqueueBacklogAsync(CancellationToken ct)
        {
            // DB serverless có thể đang ngủ khi app vừa khởi động → thử lại vài lần
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var ids = await db.Videos.AsNoTracking()
                        .Where(v => v.Status == VideoStatus.Ready && !v.IsDeleted
                                    && v.PreviewStatus != PreviewStatus.Ready && v.PreviewStatus != PreviewStatus.Failed)
                        .OrderByDescending(v => v.IsFeatured).ThenByDescending(v => v.CreatedAt)
                        .Select(v => v.Id)
                        .ToListAsync(ct);

                    foreach (var id in ids) Enqueue(id);
                    if (ids.Count > 0) _logger.LogInformation("Có {Count} video chưa có preview → đã đưa vào hàng đợi.", ids.Count);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException && attempt < 5)
                {
                    _logger.LogWarning(ex, "Chưa đọc được DB để tìm video cần preview (lần {Attempt}), thử lại sau 30 giây.", attempt);
                    await Task.Delay(TimeSpan.FromSeconds(30), ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Bỏ qua việc tạo preview cho video cũ: không đọc được DB.");
                    return;
                }
            }
        }

        // ---------------------------------------------------------------------
        //  Xử lý 1 video
        // ---------------------------------------------------------------------

        private async Task ProcessAsync(int id, CancellationToken ct)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var video = await db.Videos.FirstOrDefaultAsync(v => v.Id == id, ct);
            if (video is null || video.IsDeleted || video.Status != VideoStatus.Ready) return;
            if (Video.HasCurrentPreview(video)) return;

            var previewKey = Video.PreviewKeyFor(video);
            var thumbKey = string.IsNullOrEmpty(video.ThumbnailBlobName) ? Video.AutoThumbnailKeyFor(video) : null;

            video.PreviewStatus = PreviewStatus.Processing;
            video.PreviewError = null;
            await db.SaveChangesAsync(ct);

            var sw = Stopwatch.StartNew();
            var madeThumb = false;

            // Lần chạy trước (hoặc máy khác) đã upload xong nhưng chưa kịp ghi DB → dùng luôn, khỏi chạy ffmpeg
            var previewExists = await _storage.GetInfoAsync(previewKey, ct) is { SizeBytes: >= MinPreviewBytes };
            var thumbExists = thumbKey is not null && await _storage.GetInfoAsync(thumbKey, ct) is not null;

            if (!previewExists || (thumbKey is not null && !thumbExists))
            {
                var dir = Directory.CreateTempSubdirectory("preview-").FullName;
                try
                {
                    var preview = Path.Combine(dir, "preview.mp4");
                    if (previewExists)
                    {
                        await _storage.DownloadToFileAsync(previewKey, preview, ct);
                    }
                    else
                    {
                        var source = Path.Combine(dir, "source" + Path.GetExtension(video.BlobName));
                        await _storage.DownloadToFileAsync(video.BlobName, source, ct);

                        await EncodePreviewAsync(source, preview, video.PreviewStartSeconds ?? 0, ct);
                        File.Delete(source);   // giải phóng ổ đĩa sớm

                        await using var fs = File.OpenRead(preview);
                        await _storage.UploadAsync(previewKey, fs, "video/mp4", Video.ImmutableCacheControl, ct: ct);
                    }

                    if (thumbKey is not null && !thumbExists)
                    {
                        var thumb = Path.Combine(dir, "thumb.jpg");
                        if (await TryExtractThumbnailAsync(preview, thumb, ct))
                        {
                            await using var ts = File.OpenRead(thumb);
                            await _storage.UploadAsync(thumbKey, ts, "image/jpeg", Video.ImmutableCacheControl, ct: ct);
                            madeThumb = true;
                        }
                    }
                }
                finally
                {
                    TryDeleteDirectory(dir);
                }
            }
            else
            {
                madeThumb = thumbKey is not null;
            }

            // Trong lúc ffmpeg chạy admin có thể đã đổi giây bắt đầu / thay file / xoá video
            await db.Entry(video).ReloadAsync(ct);
            if (video.IsDeleted || video.Status != VideoStatus.Ready || Video.PreviewKeyFor(video) != previewKey)
            {
                _logger.LogInformation("Video #{Id} đã thay đổi trong lúc tạo preview → bỏ kết quả này.", id);
                await _storage.DeleteAsync(previewKey, ct);
                if (madeThumb && video.ThumbnailBlobName != thumbKey) await _storage.DeleteAsync(thumbKey, ct);
                if (!video.IsDeleted && video.Status == VideoStatus.Ready) Enqueue(id);
                return;
            }

            var oldPreview = video.PreviewBlobName;
            video.PreviewBlobName = previewKey;
            video.PreviewStatus = PreviewStatus.Ready;
            video.PreviewError = null;
            if (madeThumb && string.IsNullOrEmpty(video.ThumbnailBlobName)) video.ThumbnailBlobName = thumbKey;
            await db.SaveChangesAsync(ct);   // → snapshot.json tự dựng lại (SiteSnapshotInterceptor)

            if (!string.IsNullOrEmpty(oldPreview) && oldPreview != previewKey)
                await _storage.DeleteAsync(oldPreview, ct);

            var size = (await _storage.GetInfoAsync(previewKey, ct))?.SizeBytes ?? 0;
            _logger.LogInformation("Preview video #{Id}: {Key} ({Size}, gốc {Original}) trong {Seconds:0.0}s.",
                id, previewKey, Video.FormatSize(size), Video.FormatSize(video.SizeBytes), sw.Elapsed.TotalSeconds);
        }

        private async Task MarkFailedAsync(int id, string error)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var video = await db.Videos.FirstOrDefaultAsync(v => v.Id == id);
                if (video is null) return;
                video.PreviewStatus = PreviewStatus.Failed;
                video.PreviewError = error.Length > 1000 ? error[..1000] : error;
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Không ghi được trạng thái Failed cho preview video #{Id}.", id);
            }
        }

        // ---------------------------------------------------------------------
        //  ffmpeg
        // ---------------------------------------------------------------------

        private async Task EncodePreviewAsync(string source, string output, double start, CancellationToken ct)
        {
            await RunFfmpegAsync(PreviewArgs(source, output, start), ct);

            // Giây bắt đầu vượt quá độ dài video → ffmpeg ra file rỗng; làm lại từ đầu video (giống giao diện)
            if (start > 0 && (!File.Exists(output) || new FileInfo(output).Length < MinPreviewBytes))
            {
                _logger.LogInformation("Giây bắt đầu {Start}s vượt quá độ dài video → tạo preview từ đầu.", start);
                await RunFfmpegAsync(PreviewArgs(source, output, 0), ct);
            }

            if (!File.Exists(output) || new FileInfo(output).Length < MinPreviewBytes)
                throw new InvalidOperationException("ffmpeg không tạo ra được hình (file gốc lỗi hoặc không có luồng video).");
        }

        private List<string> PreviewArgs(string source, string output, double start)
        {
            var t = _options.Threads.ToString(CultureInfo.InvariantCulture);
            var args = new List<string> { "-hide_banner", "-loglevel", "error", "-nostdin", "-y", "-threads", t };
            if (start > 0) args.AddRange(new[] { "-ss", start.ToString("0.###", CultureInfo.InvariantCulture) });
            args.AddRange(new[]
            {
                "-i", source,
                "-t", _options.Seconds.ToString(CultureInfo.InvariantCulture),
                "-map", "0:v:0", "-an", "-sn", "-dn",
                // Thu nhỏ trước để mọi bước sau nhẹ; 8-bit 4:2:0 để trình duyệt nào cũng phát được
                "-vf", $"scale=-2:'min({_options.MaxHeight},ih)',format=yuv420p",
                "-c:v", "libx264", "-preset", _options.Preset, "-profile:v", "high",
                "-crf", _options.Crf.ToString(CultureInfo.InvariantCulture),
                "-maxrate", $"{_options.MaxBitrateKbps}k", "-bufsize", $"{_options.MaxBitrateKbps * 2}k",
                "-threads", t,
                "-movflags", "+faststart",
                "-write_tmcd", "0", "-map_metadata", "-1",   // bỏ track timecode / metadata thừa của file gốc
                output,
            });
            return args;
        }

        /// <summary>Lấy 1 khung hình từ bản preview (đã nhỏ → rất nhanh). Lỗi thì bỏ qua, không làm hỏng preview.</summary>
        private async Task<bool> TryExtractThumbnailAsync(string preview, string output, CancellationToken ct)
        {
            foreach (var at in new[] { "1", "0" })   // clip ngắn hơn 1 giây → lấy khung đầu
            {
                try
                {
                    await RunFfmpegAsync(new List<string>
                    {
                        "-hide_banner", "-loglevel", "error", "-nostdin", "-y",
                        "-ss", at, "-i", preview, "-frames:v", "1",
                        "-vf", "scale=-2:'min(720,ih)'", "-q:v", "3", output,
                    }, ct);
                    if (File.Exists(output) && new FileInfo(output).Length > 0) return true;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Không lấy được thumbnail từ preview.");
                }
            }
            return false;
        }

        private async Task RunFfmpegAsync(List<string> args, CancellationToken ct)
        {
            var psi = new ProcessStartInfo(_options.FfmpegPath)
            {
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var a in args) psi.ArgumentList.Add(a);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(_options.TimeoutMinutes));

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Không khởi động được ffmpeg.");
            var stderr = proc.StandardError.ReadToEndAsync(CancellationToken.None);
            _ = proc.StandardOutput.ReadToEndAsync(CancellationToken.None);
            try
            {
                await proc.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                try { proc.Kill(entireProcessTree: true); } catch { /* đã thoát */ }
                if (ct.IsCancellationRequested) throw;
                throw new TimeoutException($"ffmpeg chạy quá {_options.TimeoutMinutes} phút nên đã bị dừng.");
            }

            if (proc.ExitCode != 0)
            {
                var log = (await stderr).Trim();
                if (log.Length > 600) log = "…" + log[^600..];
                throw new InvalidOperationException($"ffmpeg lỗi (exit {proc.ExitCode}): {log}");
            }
        }

        private async Task<string?> CheckFfmpegAsync(CancellationToken ct)
        {
            try
            {
                var psi = new ProcessStartInfo(_options.FfmpegPath, "-hide_banner -version")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using var proc = Process.Start(psi);
                if (proc is null) return null;
                var output = await proc.StandardOutput.ReadToEndAsync(ct);
                await proc.WaitForExitAsync(ct);
                return proc.ExitCode == 0 ? output.Split('\n', 2)[0].Trim() : null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return null;
            }
        }

        private void TryDeleteDirectory(string dir)
        {
            try { Directory.Delete(dir, recursive: true); }
            catch (Exception ex) { _logger.LogWarning(ex, "Không xoá được thư mục tạm {Dir}.", dir); }
        }
    }
}
