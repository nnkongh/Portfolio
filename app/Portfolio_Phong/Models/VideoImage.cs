using System.ComponentModel.DataAnnotations;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Models
{
    /// <summary>Ảnh của phim (still, hậu trường...) hiển thị trong popup thông tin chi tiết.</summary>
    public class VideoImage
    {
        public int Id { get; set; }

        public int VideoId { get; set; }

        [Required, MaxLength(500)]
        public string BlobName { get; set; } = string.Empty;    // vd: stills/2026/11/{guid}.jpg

        [MaxLength(200)]
        public string? Caption { get; set; }

        public int DisplayOrder { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Số ảnh tối đa cho mỗi phim.</summary>
        public const int MaxPerVideo = 30;

        /// <summary>
        /// Upload ảnh lên R2 và tạo record (chưa lưu DB).
        /// Dùng chung giới hạn đuôi file / dung lượng với ảnh bìa.
        /// </summary>
        public static async Task<VideoImage> UploadAsync(IStorageService storage, Video video, Stream content,
            string fileName, string? contentType, long sizeBytes, string? caption, CancellationToken ct = default)
        {
            if (!Video.ValidateThumbnailFile(fileName, contentType, sizeBytes, out var error))
                throw new ArgumentException(error, nameof(fileName));

            if (video.Images.Count >= MaxPerVideo)
                throw new InvalidOperationException($"Mỗi phim chỉ được tối đa {MaxPerVideo} ảnh.");

            var ext = Path.GetExtension(fileName);
            var blobName = Video.GenerateBlobName("stills", ext);
            await storage.UploadAsync(blobName, content, Video.AllowedThumbnailTypes[ext], Video.ImmutableCacheControl, ct: ct);

            var image = new VideoImage
            {
                VideoId = video.Id,
                BlobName = blobName,
                Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim(),
                DisplayOrder = video.Images.Count == 0 ? 0 : video.Images.Max(i => i.DisplayOrder) + 1,
                CreatedAt = DateTime.UtcNow,
            };
            video.Images.Add(image);
            video.UpdatedAt = DateTime.UtcNow;
            return image;
        }

        public static Uri GetUri(IStorageService storage, VideoImage image, TimeSpan? validFor = null)
            => storage.GetReadUrl(image.BlobName, validFor ?? TimeSpan.FromHours(1));

        public static Task DeleteFileAsync(IStorageService storage, VideoImage image, CancellationToken ct = default)
            => storage.DeleteAsync(image.BlobName, ct);

        public static List<VideoImage> Sort(IEnumerable<VideoImage> images)
            => images.OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id).ToList();
    }
}
