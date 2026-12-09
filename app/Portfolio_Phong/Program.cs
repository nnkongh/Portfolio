using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Portfolio_Phong.Data;
using Portfolio_Phong.Infrastructure;
using Portfolio_Phong.Models;
using Portfolio_Phong.Options;
using Portfolio_Phong.Services;
using Portfolio_Phong.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
//  Upload: cấu hình từ appsettings ("VideoUpload")
// ---------------------------------------------------------------------------
Video.Options = builder.Configuration.GetSection(VideoUploadOptions.SectionName).Get<VideoUploadOptions>()
                ?? new VideoUploadOptions();

// Nới giới hạn request body cho upload qua server (file nhỏ). Video lớn upload thẳng lên R2 bằng presigned URL.
var maxRequestBodyBytes = new[]
{
    Video.MaxServerUploadSizeBytes, Video.MaxThumbnailSizeBytes,
    PersonalProfile.MaxAvatarSizeBytes, PersonalProfile.MaxCoverSizeBytes,
    UpcomingProject.MaxPdfSizeBytes
}.Max() + 10L * 1024 * 1024; // + 10MB cho các field khác
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = maxRequestBodyBytes);
builder.Services.Configure<IISServerOptions>(o => o.MaxRequestBodySize = maxRequestBodyBytes);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = maxRequestBodyBytes);

// ---------------------------------------------------------------------------
//  SQL Server
// ---------------------------------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:DefaultConnection.");

builder.Services.AddDbContext<AppDbContext>((sp, o) => o
    .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())      // retry lỗi tạm thời (Azure SQL)
    .AddInterceptors(sp.GetRequiredService<SiteSnapshotInterceptor>()));    // nội dung đổi → dựng lại snapshot.json

// ---------------------------------------------------------------------------
//  Cloudflare R2 (API tương thích S3)
// ---------------------------------------------------------------------------
builder.Services.Configure<R2Options>(builder.Configuration.GetSection(R2Options.SectionName));
var useLocalStorage = builder.Environment.IsDevelopment()
    && string.IsNullOrWhiteSpace(builder.Configuration[$"{R2Options.SectionName}:AccountId"]);
if (useLocalStorage)
{
    // Dev chưa có R2 → lưu file vào App_Data/storage trên máy
    builder.Services.AddSingleton<LocalStorageService>();
    builder.Services.AddSingleton<IStorageService>(sp => sp.GetRequiredService<LocalStorageService>());
}
else
{
    builder.Services.AddSingleton<IStorageService, R2StorageService>();
}

// ---------------------------------------------------------------------------
//  Business services
// ---------------------------------------------------------------------------
builder.Services.AddScoped<IVideoService, VideoService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IUpcomingService, UpcomingService>();

// Bản preview nhẹ cho video nền (ffmpeg, chạy nền). Không có ffmpeg → tự tắt, giao diện dùng file gốc.
builder.Services.Configure<PreviewOptions>(builder.Configuration.GetSection(PreviewOptions.SectionName));
builder.Services.AddSingleton<PreviewGenerator>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<PreviewGenerator>());

// Static JSON API: snapshot.json trên R2 cho giao diện đọc thẳng, không cần gọi API
builder.Services.AddSingleton<SiteSnapshotPublisher>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SiteSnapshotPublisher>());
builder.Services.AddSingleton<SiteSnapshotInterceptor>();

// /health = app đã chạy (không chạm DB) · /health/ready = DB đã sẵn sàng (đồng thời đánh thức Azure SQL serverless)
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" });

// ---------------------------------------------------------------------------
//  Web API
// ---------------------------------------------------------------------------
builder.Services.AddDataProtection();   // mã hoá cookie phiên của trang /admin
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BusinessExceptionHandler>();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Portfolio API", Version = "v1" });

    c.AddSecurityDefinition("AdminKey", new OpenApiSecurityScheme
    {
        Name = AdminApiKeyAttribute.HeaderName,
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Description = "Admin API key (Admin:ApiKey) cho các API /api/admin/*",
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "AdminKey" } },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// ---------------------------------------------------------------------------
//  Khởi tạo: migrate DB (dev)
// ---------------------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

// ---------------------------------------------------------------------------
//  Pipeline
// ---------------------------------------------------------------------------
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Trang quản trị /admin: khoá bằng code ở máy chủ (AdminGate) — đúng code mới phục vụ wwwroot/admin/index.html
app.UseAdminGate();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

if (useLocalStorage)
{
    LocalStorageService.MapEndpoints(app, app.Services.GetRequiredService<LocalStorageService>());
    app.Logger.LogWarning("Chưa cấu hình CloudflareR2 → dùng lưu trữ local (App_Data/storage). Chỉ dành cho dev.");
}

app.Run();
