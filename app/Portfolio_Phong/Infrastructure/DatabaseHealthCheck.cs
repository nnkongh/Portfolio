using Microsoft.Extensions.Diagnostics.HealthChecks;
using Portfolio_Phong.Data;

namespace Portfolio_Phong.Infrastructure
{
    /// <summary>DB kết nối được chưa. Gọi vào đây cũng đánh thức Azure SQL serverless đang auto-pause.</summary>
    public sealed class DatabaseHealthCheck : IHealthCheck
    {
        private readonly AppDbContext _db;

        public DatabaseHealthCheck(AppDbContext db) => _db = db;

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
            => await _db.Database.CanConnectAsync(ct)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Chưa kết nối được database.");
    }
}
