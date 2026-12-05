# Deployment – Vercel (frontend) + Render (API, Worker, database)

The frontend runs on Vercel, everything else on Render; both deploy from the **main** branch. Region: Singapore (Render has no India region –
check that customers accept their data being stored there).

```
Browser ──► https://<project>.vercel.app            (Vercel: React frontend)
               │  /api/*  is passed through (frontend/vercel.json)
               ▼
            https://solvosky-easm-api.onrender.com   (API, Docker)
               │ private network
               ├── solvosky-easm-worker   (scanner, Docker)
               ├── solvosky-easm-db       (Render Postgres, paid – daily backups)
               └── solvosky-easm-cache    (Render Key Value)
```

The browser only ever talks to the frontend address: sign-in cookies, the CSRF check and the frontend's Content
Security Policy (`connect-src 'self'`) all stay same-origin, exactly as in local development.

## Files

| File | Purpose |
|---|---|
| `backend/Dockerfile.api` | API image (.NET 10, non-root, HTTP on 8080 behind the platform's HTTPS) |
| `backend/Dockerfile.worker` | Worker (scanner) image |
| `render.yaml` | Render Blueprint: API, Worker, database and cache (branch `main`) |
| `frontend/vercel.json` | Vercel: `/api/*` → Render API, page routes → `index.html`, security headers |
| `scripts/db-remote.ps1` | Run migrations (and create the first Super Admin) against the Render database from your laptop |

## Plans (check current prices on render.com/pricing)

| Service | Plan | Why |
|---|---|---|
| Frontend | Vercel Hobby (free) | Free only while the repository is public; Vercel's Hobby plan is for non-commercial use – check its terms / move to Pro for the commercial launch |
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

### 1. Vercel (frontend) – first, to get its address
1. vercel.com → Sign up with GitHub → **Add New → Project** → **Import** `Solvosky-Defence/solvosky-easm`
   (use *Import*, not the *Clone* screen).
2. Root Directory `frontend`, Framework Vite, Build `npm run build`, Output `dist`. Deploy.
3. Note the address, e.g. `https://solvosky-easm.vercel.app` (Project → Domains). Settings → Git → Production
   Branch: `main`.
4. If Render gives the API another address than `solvosky-easm-api.onrender.com`, change it in
   `frontend/vercel.json` and redeploy.

### 2. Cloudflare Turnstile keys (sign-in CAPTCHA)
1. Cloudflare dashboard → Turnstile → Add widget. Hostname: your Vercel host (e.g. `solvosky-easm.vercel.app`).
2. Site key → Vercel: Settings → Environment Variables → `VITE_TURNSTILE_SITE_KEY`, then redeploy.
   Secret key → Render (next step).

### 3. Render (API, Worker, database, cache)
1. Render dashboard → **New → Blueprint** → repository `solvosky-easm`, branch `main`. Render lists four items
   (api, worker, db, cache).
2. Fill in the values it asks for:

   | Key | Value |
   |---|---|
   | `Cors__AllowedOrigins__0` (api) | `https://<project>.vercel.app` (no slash at the end) |
   | `App__PublicBaseUrl` (api) | `https://<project>.vercel.app` |
   | `Turnstile__SecretKey` (api) | Turnstile secret key |
   | `Turnstile__AllowedHostnames__0` (api) | `<project>.vercel.app` |
   | `ConnectionStrings__Postgres` (api, worker) | `temp` for now – set in step 3 |
   | `ConnectionStrings__Redis` (api, worker) | `temp` for now – set in step 3 |

3. Connection strings, for **both** the API and the Worker (Environment tab):
   - Database → *solvosky-easm-db* → **Connections**: take Hostname, Port, Database, Username, Password of the
     **internal** connection and set
     `ConnectionStrings__Postgres` = `Host=<hostname>;Port=5432;Database=<database>;Username=<username>;Password=<password>`
   - Key Value → *solvosky-easm-cache* → **Internal Key Value URL** is `redis://red-xxxx:6379`; set
     `ConnectionStrings__Redis` = `red-xxxx:6379`
4. If the API address is not `solvosky-easm-api.onrender.com`, change `AllowedHosts` on the API to match (and
   `frontend/vercel.json`, step 1.4).

### 4. Create the tables and the first Super Admin (from your laptop)
1. Render → database → **Access Control** → add your current public IP (search "what is my IP").
2. From the repository folder:
   ```powershell
   pwsh ./scripts/db-remote.ps1 -CreateSuperAdmin -Email you@solvosky.in -Name "Your Name"
   ```
   Paste the **External Database URL** when asked (it is not shown or saved).
3. Remove your IP from Access Control again, then restart the API and the Worker.
4. Run `pwsh ./scripts/db-remote.ps1` (without the Super Admin part) after every release that adds a migration.

### 5. Check
- `https://<project>.vercel.app/api/v1/catalog/modules` answers 401 (API reached, sign-in required).
- `/admin/login` → sign in as the Super Admin, set up the authenticator. If sign-in fails after a correct
  password, Vercel's `/api` pass-through is not keeping the cookies – report it (fallback: serve the
  frontend from the API container).
- Create a test organisation, add `solvosky.in`, run *Scan now* for one module, watch the Worker logs.
- securityheaders.com on the Vercel address.

## Watching deployments
- Every merge into `main` deploys the frontend (Vercel) and the API and Worker (Render) on their own.
- Each service → **Events**: every deploy with its commit, status (Live / Failed / Canceled) and time.
- Click a deploy → **build log** (Docker build or `npm run build`); service → **Logs**: live application logs
  (search and filter). API and Worker logs are structured JSON with a correlation ID per request.
- Service → **Metrics**: CPU, memory, requests.
- A failed deploy leaves the previous version running. **Rollback**: Events → an earlier deploy → *Rollback*.
- GitHub shows the Render deploy result as a check on the commit.
- Notifications (e-mail / Slack) for failed deploys: Workspace → Settings → Notifications.

## Updates
Merging into `main` redeploys the frontend, API and Worker. When a release adds a
migration, run `pwsh ./scripts/db-remote.ps1` (step 4) **before** the new API starts using the new columns.

## Known limits
- **Client IP for rate limits**: requests reach the API through Vercel's servers, so users may share a few addresses;
  the sign-in limit is raised to 20/min on Render for that reason. A VPS setup would see real client addresses.
- **Least-privilege database roles**: Render's database has one user, so the API and Worker use the owner account
  (the `easm_app` / `easm_owner` split of foundation 12 applies on a self-managed server). The append-only rules for the audit
  log and finding history are still enforced by the application.
- **Region**: Singapore, not India.
