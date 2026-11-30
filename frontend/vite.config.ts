import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The API runs on https://localhost:7289 (dotnet run --launch-profile https).
// The dev server proxies /api and /health so the browser talks only to http://localhost:5173:
// requests are same-origin, so the refresh-token cookie works without cross-site settings (foundation 08).
const apiTarget = process.env.VITE_API_PROXY_TARGET ?? 'https://localhost:7289'

const apiProxy = {
  target: apiTarget,
  changeOrigin: false,
  // Local development certificate only. Production never uses this dev server.
  secure: false,
}

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      '/api': apiProxy,
      '/health': apiProxy,
    },
  },
  build: {
    sourcemap: false,
  },
})
