# syntax=docker/dockerfile:1
# =============================================================================
#  Portfolio_Phong — multi-stage build (.NET 8)
#  Build context: thư mục chứa file này (app/Portfolio_Phong)
#    docker build -t portfolio:local .
#     docker build -t ghcr.io/nnkongh/portfolio-web:1.0.0 .
# =============================================================================

ARG DOTNET_VERSION=8.0

# -----------------------------------------------------------------------------
#  Stage 1: restore + publish
# -----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src

# Chỉ copy csproj trước → layer restore được cache khi code thay đổi
COPY Portfolio_Phong.csproj ./
RUN dotnet restore Portfolio_Phong.csproj

COPY . .
# Xoá bin/obj lỡ bị copy từ máy Windows (chứa đường dẫn NuGet của Windows → lỗi ResolvePackageAssets),
# rồi publish (tự restore lại — package đã có trong cache từ layer restore ở trên nên rất nhanh)
RUN rm -rf bin obj \
    && dotnet publish Portfolio_Phong.csproj \
        -c Release \
        -o /app/publish \
        -p:UseAppHost=false

# -----------------------------------------------------------------------------
#  Stage 2: runtime (chỉ ASP.NET runtime, không có SDK)
# -----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080

# ffmpeg: tạo bản preview nhẹ cho video nền (Services/PreviewGenerator.cs). Thiếu thì app vẫn chạy, chỉ tắt preview.
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

# Chạy bằng user không phải root (APP_UID có sẵn trong image .NET 8+)
USER $APP_UID

ENTRYPOINT ["dotnet", "Portfolio_Phong.dll"]
