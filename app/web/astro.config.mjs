import { defineConfig } from 'astro/config';

// Backend (Portfolio_Phong) khi chạy local — `dotnet run` mặc định ở http://localhost:5229.
// Dev server của Astro chuyển tiếp /api và /_storage sang đó → gọi API cùng origin, không cần CORS.
const apiProxyTarget = process.env.API_PROXY_TARGET || 'http://localhost:5229';

export default defineConfig({
  output: 'static',
  // Giữ nguyên URL cũ: /director.html, /editor.html… (link chia sẻ đã gửi đi vẫn chạy)
  build: { format: 'file' },
  trailingSlash: 'ignore',
  vite: {
    server: {
      proxy: {
        '/api': { target: apiProxyTarget, changeOrigin: true },
        '/_storage': { target: apiProxyTarget, changeOrigin: true },
      },
    },
  },
});
