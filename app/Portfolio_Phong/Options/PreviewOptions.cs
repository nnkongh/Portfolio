namespace Portfolio_Phong.Options
{
    /// <summary>
    /// Section "Preview" trong appsettings: tạo bản preview nhẹ cho video nền bằng ffmpeg.
    /// Mặc định được chỉnh cho Container App nhỏ (0.25 vCPU / 0.5 GB): 1 luồng, preset nhanh.
    /// </summary>
    public class PreviewOptions
    {
        public const string SectionName = "Preview";

        /// <summary>Tắt hẳn việc tạo preview (giao diện dùng file gốc như cũ).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>"ffmpeg" (tìm trong PATH) hoặc đường dẫn đầy đủ tới ffmpeg / ffmpeg.exe.</summary>
        public string FfmpegPath { get; set; } = "ffmpeg";

        /// <summary>Độ dài đoạn preview (giây) tính từ PreviewStartSeconds — khớp teaser 15s của giao diện.</summary>
        public int Seconds { get; set; } = 15;

        /// <summary>Chiều cao tối đa; video thấp hơn giữ nguyên.</summary>
        public int MaxHeight { get; set; } = 1080;

        /// <summary>Chất lượng x264 (thấp = đẹp hơn, nặng hơn). 23 là mức cân bằng.</summary>
        public int Crf { get; set; } = 23;

        /// <summary>Trần bitrate (kbps) để file luôn nhẹ, kể cả cảnh nhiều chuyển động.</summary>
        public int MaxBitrateKbps { get; set; } = 5000;

        /// <summary>Preset x264: veryfast đỡ tốn CPU trên máy chủ nhỏ.</summary>
        public string Preset { get; set; } = "veryfast";

        /// <summary>Số luồng ffmpeg. 1 = ít RAM nhất (máy chủ 0.5 GB). 0 = tự chọn theo số nhân CPU.</summary>
        public int Threads { get; set; } = 1;

        /// <summary>Quá thời gian này thì dừng ffmpeg và đánh dấu Failed.</summary>
        public int TimeoutMinutes { get; set; } = 20;
    }
}
