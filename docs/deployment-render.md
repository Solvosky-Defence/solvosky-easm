# Deployment – Render (production)

Production runs on Render and deploys from the **main** branch. Region: Singapore (Render has no India region –
check that customers accept their data being stored there).

```
Browser ──► https://solvosky-easm-web.onrender.com   (static site: React frontend)
               │  /api/*  is passed through (render.yaml routes)
               ▼
            https://solvosky-easm-api.onrender.com   (API, Docker)
               │ private network
               ├── solvosky-easm-worker   (scanner, Docker)
               ├── solvosky-easm-db       (Render Postgres, paid – daily backups)
               └── solvosky-easm-cache    (Render Key Value)
```

The browser only ever talks to the frontend address: sign-in cookies, the CSRF check and the frontend's Content
Security Policy (`connect-src 'self'`) all stay same-origin, exactly as in local development.
(`frontend/vercel.json` holds the same rules for Vercel, if the frontend ever moves there on a Pro plan.)

## Files

| File | Purpose |
|---|---|
| `backend/Dockerfile.api` | API image (.NET 10, non-root, HTTP on 8080 behind the platform's HTTPS) |
| `backend/Dockerfile.worker` | Worker (scanner) image |
| `render.yaml` | Render Blueprint: frontend, API, Worker, database and cache (branch `main`) |
| `scripts/db-remote.ps1` | Run migrations (and create the first Super Admin) against the Render database from your laptop |

## Plans (check current prices on render.com/pricing)

| Service | Plan | Why |
|---|---|---|
| Frontend | Free static site | |
| API | Starter | Always on; the free plan sleeps and pauses background e-mails |
| Worker | Starter (512 MB) | Workers have no free plan; one scan at a time – move up a size if it runs out of memory |
| Database | Smallest paid plan | Free databases are deleted after 30 days; paid plans have backups |
| Cache | Free | A cache only; losing it is harmless |

## Rules

1. Scan only identifiers whose owners authorised it in writing (Power of Attorney). Scans come from Render's
   shared addresses; abuse complaints could suspend the whole Render account.
2. Releases: merge `develop` into `main` only after the tests pass; every merge into `main` goes live.
3. Database changes: run the migration (step 3) for every release that adds one.

## One-time setup

### 1. Cloudflare Turnstile keys (sign-in CAPTCHA)
1. Cloudflare dashboard → Turnstile → Add widget. Hostname: `solvosky-easm-web.onrender.com`.
2. Keep the **site key** (public, for the frontend) and the **secret key** (for the API).

### 2. Render
1. Render dashboard → **New → Blueprint** → choose the `solvosky-easm` repository, branch `main`.
   Render reads `render.yaml` and lists five items (web, api, worker, db, cache).
2. Fill in the values it asks for:

   | Key | Value |
   |---|---|
   | `VITE_TURNSTILE_SITE_KEY` (web) | Turnstile site key |
   | `Turnstile__SecretKey` (api) | Turnstile secret key |
   | `ConnectionStrings__Postgres` (api, worker) | `temp` for now – set in step 3 |
   | `ConnectionStrings__Redis` (api, worker) | `temp` for now – set in step 3 |

3. Connection strings, for **both** the API and the Worker (Environment tab):
   - Database → *solvosky-easm-db* → **Connections**: take Hostname, Port, Database, Username, Password of the
     **internal** connection and set
     `ConnectionStrings__Postgres` = `Host=<hostname>;Port=5432;Database=<database>;Username=<username>;Password=<password>`
   - Key Value → *solvosky-easm-cache* → **Internal Key Value URL** is `redis://red-xxxx:6379`; set
     `ConnectionStrings__Redis` = `red-xxxx:6379`
4. Addresses: if Render gave a service another address than `solvosky-easm-web.onrender.com` /
   `solvosky-easm-api.onrender.com` (name already taken), update `render.yaml` (API `Cors__AllowedOrigins__0`,
   `App__PublicBaseUrl`, `Turnstile__AllowedHostnames__0`, `AllowedHosts`; the web `/api/*` route) and the
   Turnstile hostname to match.

### 3. Create the tables and the first Super Admin (from your laptop)
1. Render → database → **Access Control** → add your current public IP (search "what is my IP").
2. From the repository folder:
   ```powershell
   pwsh ./scripts/db-remote.ps1 -CreateSuperAdmin -Email you@solvosky.in -Name "Your Name"
   ```
   Paste the **External Database URL** when asked (it is not shown or saved).
3. Remove your IP from Access Control again, then restart the API and the Worker.
4. Run `pwsh ./scripts/db-remote.ps1` (without the Super Admin part) after every release that adds a migration.

### 4. Check
- `https://solvosky-easm-web.onrender.com/api/v1/catalog/modules` answers 401 (API reached, sign-in required).
- `/admin/login` → sign in as the Super Admin, set up the authenticator. If sign-in fails after a correct
  password, the static site's `/api` pass-through is not keeping the cookies – report it (fallback: serve the
  frontend from the API container).
- Create a test organisation, add `solvosky.in`, run *Scan now* for one module, watch the Worker logs.
- securityheaders.com on the frontend address.

## Watching deployments
- Every merge into `main` deploys the frontend, API and Worker on their own (`autoDeploy`).
- Each service → **Events**: every deploy with its commit, status (Live / Failed / Canceled) and time.
- Click a deploy → **build log** (Docker build or `npm run build`); service → **Logs**: live application logs
  (search and filter). API and Worker logs are structured JSON with a correlation ID per request.
- Service → **Metrics**: CPU, memory, requests.
- A failed deploy leaves the previous version running. **Rollback**: Events → an earlier deploy → *Rollback*.
- GitHub shows the Render deploy result as a check on the commit.
- Notifications (e-mail / Slack) for failed deploys: Workspace → Settings → Notifications.

## Updates
Merging into `main` redeploys the frontend, API and Worker. When a release adds a
migration, run `pwsh ./scripts/db-remote.ps1` (step 3) **before** the new API starts using the new columns.

## Known limits
- **Client IP for rate limits**: requests reach the API through the static site's proxy, so users may share a few addresses;
  the sign-in limit is raised to 20/min on Render for that reason. A VPS setup would see real client addresses.
- **Least-privilege database roles**: Render's database has one user, so the API and Worker use the owner account
  (the `easm_app` / `easm_owner` split of foundation 12 applies on a self-managed server). The append-only rules for the audit
  log and finding history are still enforced by the application.
- **Region**: Singapore, not India.
