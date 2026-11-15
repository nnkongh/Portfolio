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

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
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
