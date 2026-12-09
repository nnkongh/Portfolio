using Amazon.S3;
using Microsoft.EntityFrameworkCore;
using Portfolio_Phong.Data;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Models;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Services
{
    public class VideoService : IVideoService
    {
        /// <summary>URL upload sống 6 giờ — đủ cho file vài GB với mạng chậm.</summary>
        private static readonly TimeSpan UploadUrlLifetime = TimeSpan.FromHours(6);

        private readonly AppDbContext _db;
        private readonly IStorageService _storage;
        private readonly PreviewGenerator _previews;

        public VideoService(AppDbContext db, IStorageService storage, PreviewGenerator previews)
        {
            _db = db;
            _storage = storage;
            _previews = previews;
        }

        // =====================================================================
        //  PUBLIC
        // =====================================================================

        public async Task<PagedResult<VideoDto>> SearchPublicAsync(VideoQuery query, CancellationToken ct = default)
        {
            var source = Video.Search(Video.QueryPublic(_db.Videos.AsNoTracking()),
                query.Keyword, query.Category, query.Tag, query.Featured);

            return await ToPagedAsync(Video.OrderForDisplay(source), query,
                v => MapAsync<VideoDto>(v, includeVideoUrl: false, ct), ct);
        }

        public async Task<VideoDto> GetPublicAsync(int id, CancellationToken ct = default)
        {
            var video = await Video.QueryPublic(_db.Videos.AsNoTracking().Include(v => v.Images))
                            .FirstOrDefaultAsync(v => v.Id == id, ct)
                        ?? throw NotFound(id);

            return await MapAsync<VideoDto>(video, includeVideoUrl: true, ct);
        }

        public async Task<List<VideoDto>> GetAllPublicDetailedAsync(CancellationToken ct = default)
        {
            var videos = await Video.OrderForDisplay(Video.QueryPublic(_db.Videos.AsNoTracking().Include(v => v.Images)))
                .AsSplitQuery()
                .ToListAsync(ct);

            var result = new List<VideoDto>(videos.Count);
            foreach (var v in videos) result.Add(await MapAsync<VideoDto>(v, includeVideoUrl: true, ct));
            return result;
        }

        public Task<List<string>> GetCategoriesAsync(CancellationToken ct = default)
            => Video.QueryPublic(_db.Videos.AsNoTracking())
                    .Where(v => v.Category != null)
                    .Select(v => v.Category!)
                    .Distinct()
                    .OrderBy(c => c)
                    .ToListAsync(ct);

        public async Task IncrementViewAsync(int id, CancellationToken ct = default)
        {
            // Cập nhật nguyên tử ở DB để không mất lượt xem khi nhiều request đồng thời
            var affected = await Video.QueryPublic(_db.Videos)
                .Where(v => v.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.ViewCount, v => v.ViewCount + 1), ct);

            if (affected == 0) throw NotFound(id);
        }

        // =====================================================================
        //  ADMIN: TRUY VẤN
        // =====================================================================

        public async Task<PagedResult<AdminVideoDto>> SearchAdminAsync(AdminVideoQuery query, CancellationToken ct = default)
        {
            var source = _db.Videos.AsNoTracking().Include(v => v.Images).AsQueryable();
            if (!query.IncludeDeleted) source = source.Where(v => !v.IsDeleted);
            if (query.Status.HasValue) source = source.Where(v => v.Status == query.Status.Value);

            source = Video.Search(source, query.Keyword, query.Category, query.Tag, query.Featured);

            return await ToPagedAsync(source.OrderByDescending(v => v.CreatedAt), query,
                v => MapAsync<AdminVideoDto>(v, includeVideoUrl: true, ct), ct);
        }

        public async Task<AdminVideoDto> GetAdminAsync(int id, CancellationToken ct = default)
            => await MapAsync<AdminVideoDto>(await FindAsync(id, ct), includeVideoUrl: true, ct);

        // =====================================================================
        //  ADMIN: UPLOAD
        // =====================================================================

        public async Task<CreateVideoResponse> CreateAsync(CreateVideoRequest request, CancellationToken ct = default)
        {
            var video = Video.Create(request.Title, request.FileName, request.ContentType, request.SizeBytes,
                request.Description, request.Category, request.Tags, request.IsFeatured, request.YouTubeUrl,
                request.Genre, request.ProductionPeriod, request.Credits, request.PreviewStartSeconds,
                request.ProjectType, request.Client);

            _db.Videos.Add(video);
            await _db.SaveChangesAsync(ct);

            return await BuildCreateResponseAsync(video, ct);
        }

        public async Task<UploadUrlResponse> GetUploadUrlAsync(int id, CancellationToken ct = default)
            => BuildUploadUrl(await FindAsync(id, ct));

        public async Task<AdminVideoDto> ConfirmUploadAsync(int id, ConfirmUploadRequest request, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);

            var ok = await Video.ConfirmDirectUploadAsync(_storage, video, ct);
            if (ok)
            {
                Video.MarkReady(video, ToDuration(request.DurationSeconds));
                Video.RequestPreview(video);
            }
            await _db.SaveChangesAsync(ct);   // lưu cả trường hợp bị chuyển sang Failed
            if (ok) _previews.Enqueue(video.Id);

            if (!ok)
            {
                throw new InvalidOperationException(video.Status == VideoStatus.Failed
                    ? "File upload không hợp lệ (dung lượng vượt giới hạn), video đã chuyển sang Failed."
                    : "Chưa tìm thấy file trên R2. Hãy upload xong trước khi xác nhận.");
            }

            return await MapAsync<AdminVideoDto>(video, includeVideoUrl: true, ct);
        }

        public async Task<AdminVideoDto> UploadViaServerAsync(int id, Stream content, string fileName, string? contentType,
            long sizeBytes, double? durationSeconds, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);

            if (video.Status != VideoStatus.Pending)
                throw new InvalidOperationException("Chỉ video ở trạng thái Pending mới được upload.");

            if (!Video.ValidateVideoFile(fileName, contentType, sizeBytes, out var error))
                throw new ArgumentException(error, nameof(fileName));

            if (!string.Equals(Path.GetExtension(fileName), Path.GetExtension(video.BlobName), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"Định dạng file phải là {Path.GetExtension(video.BlobName)} như lúc tạo video.", nameof(fileName));

            video.SizeBytes = sizeBytes;
            video.OriginalFileName = Path.GetFileName(fileName);

            try
            {
                await Video.UploadAsync(_storage, video, content, ct);
            }
            catch (AmazonS3Exception)
            {
                Video.MarkFailed(video);
                await _db.SaveChangesAsync(CancellationToken.None);
                throw;
            }

            Video.MarkReady(video, ToDuration(durationSeconds));
            Video.RequestPreview(video);
            await _db.SaveChangesAsync(ct);
            _previews.Enqueue(video.Id);

            return await MapAsync<AdminVideoDto>(video, includeVideoUrl: true, ct);
        }

        public async Task<AdminVideoDto> UploadThumbnailAsync(int id, Stream content, string fileName, string? contentType,
            long sizeBytes, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);
            await Video.UploadThumbnailAsync(_storage, video, content, fileName, contentType, sizeBytes, ct);
            await _db.SaveChangesAsync(ct);
            return await MapAsync<AdminVideoDto>(video, includeVideoUrl: true, ct);
        }

        public async Task<CreateVideoResponse> ResetForReuploadAsync(int id, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);
            var oldBlobName = video.BlobName;
            var oldPreview = video.PreviewBlobName;

            Video.ResetForReupload(video);
            video.PreviewBlobName = null;              // preview thuộc file cũ → tạo lại khi upload xong
            video.PreviewStatus = PreviewStatus.None;
            video.PreviewError = null;
            await _db.SaveChangesAsync(ct);

            // Dọn file lỗi cũ (nếu có)
            await _storage.DeleteAsync(oldBlobName, ct);
            await _storage.DeleteAsync(oldPreview, ct);

            return await BuildCreateResponseAsync(video, ct);
        }

        // =====================================================================
        //  ADMIN: CẬP NHẬT / XOÁ
        // =====================================================================

        public async Task<AdminVideoDto> UpdateAsync(int id, UpdateVideoRequest request, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);

            Video.UpdateInfo(video, request.Title, request.Description, request.Category, request.Tags, video.IsFeatured, request.YouTubeUrl,
                request.Genre, request.ProductionPeriod, request.Credits, request.PreviewStartSeconds,
                request.ProjectType, request.Client);
            if (request.IsFeatured != video.IsFeatured)
                Video.SetFeatured(video, request.IsFeatured);

            // Đổi giây bắt đầu đoạn chiếu thử → preview cũ không còn đúng đoạn, tạo lại
            var needPreview = video.Status == VideoStatus.Ready && !Video.HasCurrentPreview(video)
                              && video.PreviewStatus is PreviewStatus.Ready or PreviewStatus.Failed;
            if (needPreview) Video.RequestPreview(video);

            await _db.SaveChangesAsync(ct);
            if (needPreview) _previews.Enqueue(video.Id);
            return await MapAsync<AdminVideoDto>(video, includeVideoUrl: true, ct);
        }

        public async Task<AdminVideoDto> RegeneratePreviewAsync(int id, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);
            if (video.Status != VideoStatus.Ready)
                throw new InvalidOperationException("Chỉ video đã sẵn sàng (Ready) mới tạo được preview.");
            if (!_previews.IsAvailable)
                throw new InvalidOperationException("Máy chủ chưa có ffmpeg nên chưa tạo được preview.");

            // Xoá key hiện tại để lần này chắc chắn chạy lại ffmpeg (vd đã sửa cấu hình chất lượng)
            var current = Video.PreviewKeyFor(video);
            await _storage.DeleteAsync(current, ct);
            if (video.PreviewBlobName == current)
            {
                video.PreviewBlobName = null;
            }
            Video.RequestPreview(video);
            await _db.SaveChangesAsync(ct);
            _previews.Enqueue(video.Id);
            return await MapAsync<AdminVideoDto>(video, includeVideoUrl: true, ct);
        }

        public async Task<AdminVideoDto> AddImageAsync(int id, Stream content, string fileName, string? contentType,
            long sizeBytes, string? caption, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);
            await VideoImage.UploadAsync(_storage, video, content, fileName, contentType, sizeBytes, caption, ct);
            await _db.SaveChangesAsync(ct);
            return await MapAsync<AdminVideoDto>(video, includeVideoUrl: true, ct);
        }

        public async Task<AdminVideoDto> DeleteImageAsync(int id, int imageId, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);
            var image = video.Images.FirstOrDefault(i => i.Id == imageId)
                        ?? throw new KeyNotFoundException($"Không tìm thấy ảnh #{imageId} của video #{id}.");

            video.Images.Remove(image);
            video.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await VideoImage.DeleteFileAsync(_storage, image, ct);
            return await MapAsync<AdminVideoDto>(video, includeVideoUrl: true, ct);
        }

        public Task<AdminVideoDto> SetFeaturedAsync(int id, bool isFeatured, CancellationToken ct = default)
            => ModifyAsync(id, v => Video.SetFeatured(v, isFeatured), ct);

        public Task<AdminVideoDto> SoftDeleteAsync(int id, CancellationToken ct = default)
            => ModifyAsync(id, Video.SoftDelete, ct);

        public Task<AdminVideoDto> RestoreAsync(int id, CancellationToken ct = default)
            => ModifyAsync(id, Video.Restore, ct);

        public async Task DeletePermanentAsync(int id, CancellationToken ct = default)
        {
            var video = await FindAsync(id, ct);
            await Video.DeleteFilesAsync(_storage, video, ct);
            _db.Videos.Remove(video);
            await _db.SaveChangesAsync(ct);
        }

        // =====================================================================
        //  PRIVATE
        // =====================================================================

        private async Task<Video> FindAsync(int id, CancellationToken ct)
            => await _db.Videos.Include(v => v.Images).FirstOrDefaultAsync(v => v.Id == id, ct) ?? throw NotFound(id);

        private static KeyNotFoundException NotFound(int id) => new($"Không tìm thấy video #{id}.");

        private async Task<AdminVideoDto> ModifyAsync(int id, Action<Video> action, CancellationToken ct)
        {
            var video = await FindAsync(id, ct);
            action(video);
            await _db.SaveChangesAsync(ct);
            return await MapAsync<AdminVideoDto>(video, includeVideoUrl: true, ct);
        }

        private async Task<CreateVideoResponse> BuildCreateResponseAsync(Video video, CancellationToken ct)
            => new()
            {
                Video = await MapAsync<AdminVideoDto>(video, includeVideoUrl: false, ct),
                Upload = BuildUploadUrl(video),
                CanUploadViaServer = video.SizeBytes <= Video.MaxServerUploadSizeBytes,
            };

        private UploadUrlResponse BuildUploadUrl(Video video)
        {
            var expiresAt = DateTimeOffset.UtcNow.Add(UploadUrlLifetime);
            var uri = Video.GetUploadUri(_storage, video, UploadUrlLifetime);

            // Presigned PUT của R2 ký kèm Content-Type → client phải gửi đúng header này
            var headers = new Dictionary<string, string>
            {
                ["Content-Type"] = video.ContentType ?? "application/octet-stream"
            };

            return new UploadUrlResponse { UploadUrl = uri, ExpiresAt = expiresAt, RequiredHeaders = headers };
        }

        private static async Task<PagedResult<TDto>> ToPagedAsync<TDto>(IQueryable<Video> ordered, VideoQuery query,
            Func<Video, Task<TDto>> map, CancellationToken ct)
        {
            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, 100);

            var total = await ordered.CountAsync(ct);
            var videos = await Video.Paginate(ordered, page, pageSize).ToListAsync(ct);

            var items = new List<TDto>(videos.Count);
            foreach (var v in videos) items.Add(await map(v));

            return new PagedResult<TDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
        }

        private async Task<T> MapAsync<T>(Video v, bool includeVideoUrl, CancellationToken ct) where T : VideoDto, new()
        {
            var dto = new T
            {
                Id = v.Id,
                Title = v.Title,
                Description = v.Description,
                Category = v.Category,
                Tags = Video.ParseTags(v.Tags),
                YouTubeUrl = v.YouTubeUrl,
                Genre = v.Genre,
                ProductionPeriod = v.ProductionPeriod,
                Credits = v.Credits,
                PreviewStartSeconds = v.PreviewStartSeconds,
                ProjectType = v.ProjectType,
                Client = v.Client,
                IsFeatured = v.IsFeatured,
                ViewCount = v.ViewCount,
                DurationSeconds = v.Duration?.TotalSeconds,
                DurationText = Video.FormatDuration(v.Duration),
                SizeBytes = v.SizeBytes,
                SizeText = Video.FormatSize(v.SizeBytes),
                ThumbnailUrl = Video.GetThumbnailUri(_storage, v),
                PreviewUrl = Video.GetPreviewUri(_storage, v),
                VideoUrl = includeVideoUrl && v.Status == VideoStatus.Ready
                    ? Video.GetVideoUri(_storage, v)
                    : null,
                CreatedAt = v.CreatedAt,
            };

            // Ảnh chỉ được nạp ở API chi tiết / admin; danh sách public để trống cho nhẹ
            foreach (var image in VideoImage.Sort(v.Images))
            {
                dto.Images.Add(new VideoImageDto
                {
                    Id = image.Id,
                    Url = VideoImage.GetUri(_storage, image),
                    Caption = image.Caption,
                    DisplayOrder = image.DisplayOrder,
                });
            }

            if (dto is AdminVideoDto admin)
            {
                admin.Status = v.Status;
                admin.BlobName = v.BlobName;
                admin.ThumbnailBlobName = v.ThumbnailBlobName;
                admin.PreviewStatus = v.PreviewStatus;
                admin.PreviewError = v.PreviewError;
                admin.OriginalFileName = v.OriginalFileName;
                admin.ContentType = v.ContentType;
                admin.IsDeleted = v.IsDeleted;
                admin.DeletedAt = v.DeletedAt;
                admin.UpdatedAt = v.UpdatedAt;
            }

            return dto;
        }

        private static TimeSpan? ToDuration(double? seconds)
            => seconds is > 0 ? TimeSpan.FromSeconds(seconds.Value) : null;
    }
}
