using Microsoft.EntityFrameworkCore;
using Portfolio_Phong.Data;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Models;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Services
{
    public class UpcomingService : IUpcomingService
    {
        private readonly AppDbContext _db;
        private readonly IStorageService _storage;

        public UpcomingService(AppDbContext db, IStorageService storage)
        {
            _db = db;
            _storage = storage;
        }

        // ----- Public -----

        public async Task<List<UpcomingProjectDto>> GetPublishedAsync(CancellationToken ct = default)
        {
            var list = await UpcomingProject.OrderForDisplay(_db.UpcomingProjects.AsNoTracking().Where(p => p.IsPublished))
                .ToListAsync(ct);
            return await MapAllAsync(list, ct);
        }

        public async Task<UpcomingProjectDto> GetPublishedAsync(int id, CancellationToken ct = default)
        {
            var p = await _db.UpcomingProjects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.IsPublished, ct)
                    ?? throw NotFound(id);
            return await MapAsync(p, ct);
        }

        // ----- Admin -----

        public async Task<List<UpcomingProjectDto>> GetAllAsync(CancellationToken ct = default)
        {
            var list = await UpcomingProject.OrderForDisplay(_db.UpcomingProjects.AsNoTracking()).ToListAsync(ct);
            return await MapAllAsync(list, ct);
        }

        public async Task<UpcomingProjectDto> CreateAsync(SaveUpcomingProjectRequest r, CancellationToken ct = default)
        {
            var p = UpcomingProject.Create(r.Title, r.ProjectType, r.Role, r.Expected, r.Description, r.Credits,
                r.DisplayOrder, r.IsPublished);
            _db.UpcomingProjects.Add(p);
            await _db.SaveChangesAsync(ct);
            return await MapAsync(p, ct);
        }

        public async Task<UpcomingProjectDto> UpdateAsync(int id, SaveUpcomingProjectRequest r, CancellationToken ct = default)
        {
            var p = await FindAsync(id, ct);
            UpcomingProject.Update(p, r.Title, r.ProjectType, r.Role, r.Expected, r.Description, r.Credits,
                r.DisplayOrder, r.IsPublished);
            await _db.SaveChangesAsync(ct);
            return await MapAsync(p, ct);
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            var p = await FindAsync(id, ct);
            _db.UpcomingProjects.Remove(p);
            await _db.SaveChangesAsync(ct);
            await UpcomingProject.DeleteFilesAsync(_storage, p, ct);
        }

        public async Task<UpcomingProjectDto> UploadCoverAsync(int id, Stream content, string fileName, string? contentType,
            long sizeBytes, CancellationToken ct = default)
        {
            var p = await FindAsync(id, ct);
            await UpcomingProject.UploadCoverAsync(_storage, p, content, fileName, contentType, sizeBytes, ct);
            await _db.SaveChangesAsync(ct);
            return await MapAsync(p, ct);
        }

        public async Task<UpcomingProjectDto> UploadPdfAsync(int id, Stream content, string fileName, long sizeBytes,
            CancellationToken ct = default)
        {
            var p = await FindAsync(id, ct);
            await UpcomingProject.UploadPdfAsync(_storage, p, content, fileName, sizeBytes, ct);
            await _db.SaveChangesAsync(ct);
            return await MapAsync(p, ct);
        }

        public async Task<UpcomingProjectDto> DeletePdfAsync(int id, CancellationToken ct = default)
        {
            var p = await FindAsync(id, ct);
            await UpcomingProject.DeletePdfAsync(_storage, p, ct);
            await _db.SaveChangesAsync(ct);
            return await MapAsync(p, ct);
        }

        // ----- Private -----

        private async Task<UpcomingProject> FindAsync(int id, CancellationToken ct)
            => await _db.UpcomingProjects.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw NotFound(id);

        private static KeyNotFoundException NotFound(int id) => new($"Không tìm thấy dự án #{id}.");

        private async Task<List<UpcomingProjectDto>> MapAllAsync(List<UpcomingProject> list, CancellationToken ct)
        {
            var result = new List<UpcomingProjectDto>(list.Count);
            foreach (var p in list) result.Add(await MapAsync(p, ct));
            return result;
        }

        private async Task<UpcomingProjectDto> MapAsync(UpcomingProject p, CancellationToken ct) => new()
        {
            Id = p.Id,
            Title = p.Title,
            ProjectType = p.ProjectType,
            Role = p.Role,
            Expected = p.Expected,
            Description = p.Description,
            Credits = p.Credits,
            CoverUrl = UpcomingProject.GetReadUri(_storage, p.CoverBlobName),
            PdfUrl = UpcomingProject.GetReadUri(_storage, p.PdfBlobName),
            PdfFileName = p.PdfFileName,
            PdfSizeText = p.PdfBlobName is null ? null : Video.FormatSize(p.PdfSizeBytes),
            DisplayOrder = p.DisplayOrder,
            IsPublished = p.IsPublished,
            CreatedAt = p.CreatedAt,
            UpdatedAt = p.UpdatedAt,
        };
    }
}
