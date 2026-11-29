namespace Portfolio_Phong.Models
{
    /// <summary>
    /// Trạng thái chung của website (1 dòng duy nhất, Id = 1).
    /// LastUpdatedAt được AppDbContext tự cập nhật mỗi khi nội dung thay đổi
    /// (thêm / sửa / xoá profile, video, ảnh, dự án…) — dùng cho dòng "Last update" ở trang chủ.
    /// </summary>
    public class SiteState
    {
        public const int SingletonId = 1;

        public int Id { get; set; }

        public DateTime LastUpdatedAt { get; set; }
    }
}
