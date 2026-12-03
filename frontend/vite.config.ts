import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'
import type { Plugin } from 'vite'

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

/*
  Content Security Policy for the built app (not the dev server, whose hot reload needs inline scripts).
  Scripts only from our origin and Cloudflare Turnstile; API calls same-origin; no plugins, no foreign forms.
  The web server in front of the app should also send it as a header, with frame-ancestors 'none'.
*/
const CONTENT_SECURITY_POLICY = [
  "default-src 'self'",
  "script-src 'self' https://challenges.cloudflare.com",
  'frame-src https://challenges.cloudflare.com',
  "connect-src 'self'",
  "img-src 'self' data:",
  "style-src 'self' 'unsafe-inline'",
  "font-src 'self' data:",
  "object-src 'none'",
  "base-uri 'self'",
  "form-action 'self'",
].join('; ')

function contentSecurityPolicy(): Plugin {
  return {
    name: 'solvosky-csp',
    apply: 'build',
    transformIndexHtml: () => [
      {
        tag: 'meta',
        attrs: { 'http-equiv': 'Content-Security-Policy', content: CONTENT_SECURITY_POLICY },
        injectTo: 'head-prepend',
      },
    ],
  }
}

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss(), contentSecurityPolicy()],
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
