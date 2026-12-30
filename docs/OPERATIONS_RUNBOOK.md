# MajiLedger Operations, Environments & Recovery Runbook

## 1. Test (Staging) vs Live (Production) Environments
| Layer | Test / Staging | Live / Production |
| --- | --- | --- |
| **Frontend** | Vercel Preview branches (`staging` / PRs), `NEXT_PUBLIC_APP_ENV=staging` pointing to Staging Fly app | Vercel Production (`main` -> `https://maji-ledger.vercel.app`), `NEXT_PUBLIC_APP_ENV=production` |
| **Backend API** | Fly.io Staging app (`ASPNETCORE_ENVIRONMENT=Staging`), Safaricom Sandbox & Advanta Sandbox | Fly.io Production (`majiledger-api`, `ASPNETCORE_ENVIRONMENT=Production`) |
| **Database** | Neon PostgreSQL `staging` branch (`DATABASE_URL`) | Neon PostgreSQL `production` branch (`neondb`) with Point-in-Time Recovery enabled |

## 2. Automated Testing on Every Release
- `.github/workflows/ci.yml` executes automatically on every push and pull request to `main` and `staging`:
  - `backend-tests`: restores, builds, and runs the full `MajiLedger.Tests` xUnit suite (`Phase1` core flows, permissions, sales pipeline, SMS wallet, meter register, Daraja, Advanta, and PostgreSQL schema generation checks).
  - `frontend-checks`: runs `npx tsc --noEmit` and `npm run build`.

## 3. Backups & Tested Restore Procedure
- **Neon PITR**: Neon retains continuous WAL history for instant branch restore.
- **Logical Dump + Verified Restore**: Run [`scripts/backup-and-verify-restore.sh`](../scripts/backup-and-verify-restore.sh) against a scratch Neon branch (`VERIFY_DATABASE_URL`) to verify both backup creation and full table restore + row count validation.
- Retain logical dumps in encrypted off-site storage alongside Neon branch snapshots.

## 4. Uptime & Error Monitoring with Alerts
- **Liveness Probe**: `GET /api/health`
- **Readiness Probe**: `GET /api/health/ready` (verifies PostgreSQL/SQL Server connectivity; returns `503` if degraded).
- **Error Webhook Alerts**: Configure `Monitoring:AlertWebhookUrl` (Slack / Discord / PagerDuty webhook) in Staging/Production secrets so `ExceptionHandlingMiddleware` dispatches instant 5xx error alerts with trace path and timestamp.
