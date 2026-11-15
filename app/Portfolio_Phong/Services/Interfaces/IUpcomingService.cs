using Portfolio_Phong.Dtos;

namespace Portfolio_Phong.Services.Interfaces
{
    /// <summary>
    /// Nghiệp vụ dự án sắp ra mắt (trang Coming Soon).
    /// Lỗi: KeyNotFoundException (404), ArgumentException (400).
    /// </summary>
    public interface IUpcomingService
    {
        // ----- Public -----
        Task<List<UpcomingProjectDto>> GetPublishedAsync(CancellationToken ct = default);
        Task<UpcomingProjectDto> GetPublishedAsync(int id, CancellationToken ct = default);

        // ----- Admin -----
        Task<List<UpcomingProjectDto>> GetAllAsync(CancellationToken ct = default);
        Task<UpcomingProjectDto> CreateAsync(SaveUpcomingProjectRequest request, CancellationToken ct = default);
        Task<UpcomingProjectDto> UpdateAsync(int id, SaveUpcomingProjectRequest request, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);

        Task<UpcomingProjectDto> UploadCoverAsync(int id, Stream content, string fileName, string? contentType,
            long sizeBytes, CancellationToken ct = default);
        Task<UpcomingProjectDto> UploadPdfAsync(int id, Stream content, string fileName, long sizeBytes,
            CancellationToken ct = default);
        Task<UpcomingProjectDto> DeletePdfAsync(int id, CancellationToken ct = default);
    }
}
