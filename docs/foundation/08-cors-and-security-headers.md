# 08 – CORS & Security Headers

## Development setup (no CORS needed)
The Vite dev server **proxies** `/api` and `/hubs` to the API (`https://localhost:7289`). The browser only talks to `http://localhost:5173`, so requests are same-origin and the refresh-token cookie works without cross-site settings.

## CORS (for other environments / direct calls)
- Named policy `Frontend`; origins from `Cors:AllowedOrigins` (exact origins, no wildcards).
- `AllowCredentials()` (refresh cookie), methods `GET, POST, PUT, PATCH, DELETE`, headers `Content-Type, Authorization, X-Organization-Id, X-Correlation-Id`.
- Exposed headers: `X-Correlation-Id`, `Retry-After`, `Location`, `Content-Disposition` (exports).
- Preflight cache: 10 minutes.

## HTTPS
- `UseHttpsRedirection()` everywhere; local dev certificate trusted (done in setup).
- **HSTS** (`max-age=31536000; includeSubDomains`) in Staging/Production only.
- Behind a reverse proxy: `ForwardedHeaders` configured with the proxy's IPs only (needed for correct client IP in rate limiting and audit logs). Platforms whose load-balancer addresses change (Render) use `ForwardedHeaders:KnownNetworks` with a private CIDR (e.g. `10.0.0.0/8`); public ranges are refused at startup.

## Security headers (API responses)
| Header | Value |
|---|---|
| `X-Content-Type-Options` | `nosniff` |
| `X-Frame-Options` | `DENY` |
| `Referrer-Policy` | `no-referrer` |
| `Content-Security-Policy` | `default-src 'none'; frame-ancestors 'none'` (API returns JSON only; Swagger UI page has no CSP from the API in Development only) |
| `Permissions-Policy` | `camera=(), microphone=(), geolocation=()` |
| `Cache-Control` | `no-store` on authenticated responses |
The frontend host (production web server) sets its own CSP – defined in the deployment phase.

## Cookies
Refresh token cookie: `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/api/v1/auth`.

## Acceptance criteria
- A request from a non-allowed origin gets no `Access-Control-Allow-Origin` header.
- Every API response contains the headers above.

## Change History
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-28 | Initial draft |
