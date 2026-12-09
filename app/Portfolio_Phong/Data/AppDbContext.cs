using Microsoft.EntityFrameworkCore;
using Portfolio_Phong.Models;

namespace Portfolio_Phong.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Video> Videos => Set<Video>();
        public DbSet<VideoImage> VideoImages => Set<VideoImage>();
        public DbSet<UpcomingProject> UpcomingProjects => Set<UpcomingProject>();
        public DbSet<PersonalProfile> PersonalProfiles => Set<PersonalProfile>();
        public DbSet<SocialLink> SocialLinks => Set<SocialLink>();
        public DbSet<SiteState> SiteStates => Set<SiteState>();

        // ---------------------------------------------------------------------
        //  "Last update": mỗi lần lưu có thay đổi nội dung → ghi lại thời điểm
        // ---------------------------------------------------------------------

        // Thay đổi chỉ gồm các cột này thì KHÔNG tính là cập nhật nội dung (vd: tăng lượt xem, trạng thái
        // tạo preview). PreviewBlobName đổi thì vẫn tính → snapshot.json được dựng lại với previewUrl mới.
        private static readonly HashSet<string> IgnoredProperties = new()
        {
            nameof(Video.ViewCount), nameof(Video.PreviewStatus), nameof(Video.PreviewError),
        };

        private bool HasContentChanges() => ChangeTracker.Entries().Any(e =>
            e.Entity is not SiteState &&
            (e.State is EntityState.Added or EntityState.Deleted ||
             (e.State == EntityState.Modified &&
              e.Properties.Any(p => p.IsModified && !IgnoredProperties.Contains(p.Metadata.Name)))));

        private async Task TouchSiteStateAsync(CancellationToken ct)
        {
            if (!HasContentChanges()) return;
            var state = await SiteStates.FindAsync(new object[] { SiteState.SingletonId }, ct);
            if (state is null)
                SiteStates.Add(new SiteState { Id = SiteState.SingletonId, LastUpdatedAt = DateTime.UtcNow });
            else
                state.LastUpdatedAt = DateTime.UtcNow;
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            await TouchSiteStateAsync(cancellationToken);
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            TouchSiteStateAsync(CancellationToken.None).GetAwaiter().GetResult();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        /// <summary>
        /// Thời điểm nội dung website thay đổi gần nhất. Lấy mốc mới nhất giữa SiteState (ghi tự động khi lưu,
        /// gồm cả xoá) và dấu thời gian của dữ liệu hiện có (cho dữ liệu tạo trước khi có SiteState). Null nếu chưa có gì.
        /// </summary>
        public async Task<DateTime?> GetLastUpdatedAsync(CancellationToken ct = default)
        {
            var candidates = new List<DateTime?>
            {
                await SiteStates.AsNoTracking().Where(s => s.Id == SiteState.SingletonId)
                    .Select(s => (DateTime?)s.LastUpdatedAt).FirstOrDefaultAsync(ct),
                await PersonalProfiles.AsNoTracking().MaxAsync(p => (DateTime?)(p.UpdatedAt ?? p.CreatedAt), ct),
                await Videos.AsNoTracking().MaxAsync(v => (DateTime?)(v.UpdatedAt ?? v.CreatedAt), ct),
                await VideoImages.AsNoTracking().MaxAsync(i => (DateTime?)i.CreatedAt, ct),
                await UpcomingProjects.AsNoTracking().MaxAsync(p => (DateTime?)(p.UpdatedAt ?? p.CreatedAt), ct),
            };

            var latest = candidates.Where(d => d.HasValue).Select(d => d!.Value).DefaultIfEmpty().Max();
            return latest == default ? null : DateTime.SpecifyKind(latest, DateTimeKind.Utc);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SiteState>(e =>
            {
                e.Property(s => s.Id).ValueGeneratedNever();
            });

            modelBuilder.Entity<Video>(e =>
            {
                // Phục vụ truy vấn trang public: Ready + chưa xoá, nổi bật trước, mới nhất
                e.HasIndex(v => new { v.Status, v.IsDeleted, v.IsFeatured, v.CreatedAt });
                e.HasIndex(v => v.Category);
                e.HasIndex(v => v.BlobName).IsUnique();

                e.HasMany(v => v.Images)
                 .WithOne()
                 .HasForeignKey(i => i.VideoId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<VideoImage>(e =>
            {
                e.HasIndex(i => new { i.VideoId, i.DisplayOrder });
            });

            modelBuilder.Entity<UpcomingProject>(e =>
            {
                e.HasIndex(p => new { p.IsPublished, p.DisplayOrder });
            });

            modelBuilder.Entity<PersonalProfile>(e =>
            {
                // Skills (List<string>) được EF Core 8 lưu dạng JSON trong cột nvarchar(max)
                e.Property(p => p.Skills);

                e.HasMany(p => p.SocialLinks)
                 .WithOne()
                 .HasForeignKey(l => l.PersonalProfileId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<SocialLink>(e =>
            {
                e.HasIndex(l => new { l.PersonalProfileId, l.DisplayOrder });
            });
        }
    }
}
