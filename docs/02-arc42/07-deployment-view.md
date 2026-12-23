# 7. Deployment View

Where and how the platform runs.

## Infrastructure

Docker Compose runs the whole platform on one machine: Nginx, the Web API and SQL Server 2025. The Web API
also sends the staff and public pages and runs the nightly ledger check, so there is no separate worker
or admin container. Only Nginx has open ports. Nginx sends both host names to the API. On the public host
the API answers the pages and `/api/v1/public/`; other `/api`, `/staff` and `/health` paths answer 404, except
that `/staff/login/` redirects to the admin host. A one-time container, `database-setup`, updates the
tables as the database owner and creates the first accounts. `database-user` makes the login that the API
uses: it can read and write rows, but it cannot change tables or triggers. The `backup` container runs only
on request. Diagrams: [C4 deployment](../03-c4-model/05-deployment.md).

No own server is set up. The demo is online: the pages on Vercel (`web/vercel.json`,
`web/scripts/vercel-csp.mjs`), with `/api` passed on to the API on Render ([ADR-0020](../adr/0020-api-on-render.md)), and the database on MonsterASP.NET.
CI runs on every pull request (`.github/workflows/checks.yml`): API tests with an 80 % line-coverage
gate, the website build, typecheck and browser tests, and a secret scan.

## Environments

| Environment | State | How it is reached |
|-------------|-------|-------------------|
| Development | Works from the README | Web API on `https://localhost:7071` (`http://localhost:5283` without HTTPS); the pages on port 7171 with `npm run dev`, which passes `/api` calls to the API |
| Whole platform in Docker | One Compose file, for a laptop or a server | `https://localhost` and `https://admin.localhost`, with a self-signed certificate |
| Test | Created by the tests | Testcontainers starts SQL Server |
| Own server | Not set up | `docs/12_Deployment.md` section 5 and `docs/09_Security_Checklist.md` section 4 list what is left |
| Vercel (pages) | Online, deployed by hand | `web/vercel.json` |
| Render (API) | Online, free plan | `deploy/Dockerfile`, [ADR-0020](../adr/0020-api-on-render.md) |

## Build and run

From `README.md`:

```bash
dotnet tool restore
dotnet build CertVerify.sln
dotnet test CertVerify.sln
dotnet run --project src/CertVerify.Api --launch-profile https
```

The pages, with Node.js 24. Start the API with `--launch-profile http` first, so that the `/api` calls
reach it:

```bash
cd web
npm ci
npm run dev
```

Or everything in Docker, from `docs/12_Deployment.md`:

```bash
docker compose -f deploy/setup.yml run --rm setup
docker compose -f deploy/docker-compose.yml up -d --build
```

## Backup

`deploy/database/backup.sh` makes a SQL Server backup file with a checksum, reads it once to prove that it
is readable, copies it to the backup folder with a SHA-256 file beside it, and deletes backups older than
30 days. It removes its own unfinished copy when something fails, and keeps the old backups. `deploy/database/restore.sh`
restores into a new database and checks the ledger chain; it warns when an entry does not fit the chain.
Nothing starts the backup by itself: the nightly job and the encrypted copy on another machine are set up
by hand on the server (`docs/10_Backup_and_Restore.md`).

## Configuration

Names use `:` in user-secrets and `__` in environment variables. In Docker, `deploy/setup.sh` writes new
random secrets to `deploy/.env`, which Git ignores.

| Environment variable | Purpose | Required |
|----------------------|---------|----------|
| `ConnectionStrings__CertVerify` | SQL Server connection (Web API) | Yes |
| `Jwt__SigningKey` | Signs login tokens | Yes |
| `Signing__PrivateKeyPem` | Board's private signing key | Yes outside development |
| `Signing__Kid` | Key ID written in each signature | No |
| `Signing__TrustedFingerprints` | Extra public keys that are trusted, comma-separated; they are kept outside the database | No |
| `Verification__PublicBaseUrl` | Address used in QR links | Yes in production; it has a placeholder default |
| `Verification__IpHashKey` | Key for hashing visitor IPs | No; without it no hash is stored |
| `ReverseProxy__KnownNetworks__0` | Network whose forwarded headers are trusted | Yes behind a proxy |
| `ReverseProxy__Secret` | Secret that a proxy in front of the API must send as `X-Origin-Secret` | Yes when the API is behind a proxy on another machine |
| `RateLimits__LoginPerMinute`, `RateLimits__PublicPerMinute` | Request limits per visitor IP | No; defaults are 10 and 30 |
| `Email__Host`, `Email__Port`, `Email__From`, `Email__Username`, `Email__Password` | Alert emails | No; without a host only a log is written |
| `Email__RequireTls` | TLS for SMTP | No, on by default |
| `Seed__AdminEmail`, `Seed__AdminPassword` | First Super Admin, created by `setup-database` or at start in development | For the first start |
| `Seed__DemoPassword` | One demo account each for Issuer, Approver and Auditor | No; leave it empty on a real server |
| `Seed__DemoCertificates` | `true`: `setup-database` adds 12 made-up certificates, signed with the server's key | No; only for a test site |
| `Swagger__Enabled` | `true`: everyone can open the API documentation at `/swagger` | No; off outside development |
| `AllowedHosts` | Host names the API answers to | Yes in production; the default is any host |
| `AUTOMAPPER_LICENSE_KEY` | Licence of the AutoMapper library | No; without it a warning is logged |

Until the first login, the password alone is enough to set up an account's authenticator app.

**Evidence:** `README.md`, `src/CertVerify.Api/Program.cs`, `src/CertVerify.Api/Setup/DatabaseSetup.cs`, `src/CertVerify.Api/Setup/StaffSeeder.cs`, `src/CertVerify.WebDefaults/WebSecurity.cs`, `src/CertVerify.Infrastructure/Signing/SigningOptions.cs`, `deploy/docker-compose.yml`, `deploy/nginx/default.conf.template`, `deploy/database/backup.sh`, `web/vercel.json`
