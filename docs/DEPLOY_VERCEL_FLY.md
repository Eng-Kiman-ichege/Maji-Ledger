# Deploying MajiLedger (Vercel + Fly.io + Neon / Azure SQL)

This guide covers deploying MajiLedger with:
- **Frontend (Next.js 16):** Vercel (Hobby Free tier)
- **Backend API (.NET 10 Docker):** Fly.io (`Free` plan with $5/month usage credit)
- **Database:** **Neon PostgreSQL Free** (recommended, no credit card, never expires) **or** **Azure SQL Database Free** (keeps SQL Server)

> **Important note on Fly.io's "1 user" / "Up to 3 users" label:**
> That limit refers only to **Fly.io cloud console team seats** (people logging into `fly.io` to manage servers), **not** MajiLedger application users. Unlimited landlords, tenants, and administrators can sign into MajiLedger even on Fly.io's **Free ($0/mo)** plan.

---

## Step 1: Provision Your Free Database

Choose either **Option A (Neon PostgreSQL)** or **Option B (Azure SQL Database)**. MajiLedger automatically detects which provider you are using from the connection string.

### Option A — Neon PostgreSQL (Recommended, No Card Required)
1. Sign up at [neon.tech](https://neon.tech) and create a project (select region **Europe / Frankfurt** to match `fra` in `Backend/fly.toml`).
2. Copy the PostgreSQL connection string (it starts with `postgresql://...` or `postgres://...`).
3. Keep this URL for Step 2 (`ConnectionStrings__MajiLedgerDb`). On first boot, the backend automatically creates all tables and seeds the default admin account.

### Option B — Azure SQL Database Free Offer (Keeps SQL Server)
1. Create a Free Offer SQL Database in the Azure Portal (`32 GB` storage + `100,000 vCore-seconds/month` free serverless).
2. Under **Networking / Firewall**, allow Azure services and external access over port `1433`.
3. Copy the ADO.NET SQL Server connection string (`Server=tcp:...database.windows.net,1433;Initial Catalog=...;User ID=...;Password=...;Encrypt=True;`). On first boot, the backend automatically applies all EF Core SQL Server migrations.

---

## Step 2: Deploy the Backend API to Fly.io

1. Choose **Free ($0/mo, includes $5 of usage)** on the Fly.io plan screen (your `$5` monthly credit covers a `512 MB` `shared-cpu-1x` API machine running 24/7, which keeps M-Pesa Daraja webhooks reliable).
2. Install Fly CLI on macOS:
   ```bash
   brew install flyctl
   fly auth login
   ```
3. Launch the backend from the `Backend/` folder using [fly.toml](Backend/fly.toml):
   ```bash
   cd Backend
   fly launch --copy-config --no-deploy
   ```
   *(If `majiledger-api` is already taken globally on `fly.dev`, choose your own unique app name such as `majiledger-api-ke` when prompted.)*
4. Set all required runtime secrets on Fly.io (replace placeholders with your real credentials):
   ```bash
   # Database (Neon postgresql://... URI or Azure SQL Server connection string)
   fly secrets set ConnectionStrings__MajiLedgerDb="<YOUR_DATABASE_CONNECTION_STRING>"

   # Production JWT signing key (generate a 32+ character random string)
   fly secrets set Jwt__Secret="$(openssl rand -base64 48)"

   # Advanta Africa SMS
   fly secrets set \
     SmsGateway__Enabled="true" \
     SmsGateway__Provider="AdvantaAfrica" \
     SmsGateway__Environment="Production" \
     SmsGateway__PartnerId="18082" \
     SmsGateway__SenderId="SpaceKc" \
     SmsGateway__ApiKey="<YOUR_ADVANTA_API_KEY>"

   # Live STS Meter Vending Server
   fly secrets set \
     StsVending__Enabled="true" \
     StsVending__BaseUrl="http://120.26.4.119:9094" \
     StsVending__UserId="majiledger" \
     StsVending__Password="<YOUR_STS_PASSWORD>"

   # M-Pesa Daraja (update CallbackUrl once Vercel URL is created in Step 3)
   fly secrets set \
     MpesaDaraja__Enabled="true" \
     MpesaDaraja__Environment="Sandbox" \
     MpesaDaraja__ConsumerKey="<YOUR_DARAJA_KEY>" \
     MpesaDaraja__ConsumerSecret="<YOUR_DARAJA_SECRET>" \
     MpesaDaraja__BusinessShortCode="<YOUR_SHORTCODE>" \
     MpesaDaraja__Passkey="<YOUR_DARAJA_PASSKEY>"
   ```
5. Deploy the backend Docker container:
   ```bash
   fly deploy
   ```
6. Verify health check:
   ```bash
   curl https://<your-fly-app>.fly.dev/health
   ```

---

## Step 3: Deploy the Frontend to Vercel

1. Push your latest commits to GitHub (`git push origin main`).
2. In the [Vercel Dashboard](https://vercel.com), click **Add New → Project** and import your GitHub repository (`Maji-Ledger`).
3. Set **Root Directory** to `Frontend`.
4. Add these **Environment Variables** in Vercel:
   - `BACKEND_INTERNAL_URL` = `https://<your-fly-app>.fly.dev` *(used by `/api/[...path]` runtime proxy)*
   - `NEXT_PUBLIC_APP_URL` = `https://<your-vercel-app>.vercel.app`
5. Click **Deploy**.

---

## Step 4: Final Post-Deploy Wiring

Once Vercel gives you `https://<your-vercel-app>.vercel.app`, run these two Fly secret updates so CORS and M-Pesa callbacks point to your live site:

```bash
cd Backend
fly secrets set \
  Cors__AllowedOrigins="https://<your-vercel-app>.vercel.app" \
  MpesaDaraja__CallbackUrl="https://<your-vercel-app>.vercel.app/api/v1/payments/daraja/stk-callback"
```

### Security & Connectivity Checks
- **Change default admin password immediately:** Log into your live site with the initial seeded administrator (`admin@majiledger.com` / `Admin@123456`) and update the password right away.
- **STS firewall check:** Make sure your STS vending server (`120.26.4.119:9094`) is reachable from Fly.io's cloud IPs (no private VPN/IP block rejecting requests from your Fly region).
