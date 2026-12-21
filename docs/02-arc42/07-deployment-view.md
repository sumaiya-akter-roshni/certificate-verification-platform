# 7. Deployment View

Where and how the platform runs.

## Infrastructure

Docker Compose runs the whole platform on one machine: Nginx, the Admin Portal, the Web API, the Worker
and PostgreSQL 16. Only Nginx has open ports. It sends the admin host to the Admin Portal and the public
host to the Web API, which sends the public pages and answers `/api/v1/public/`. Nginx answers 404 for
every other API address. A
one-time container, `database-setup`, updates the tables as the database owner and creates the first
accounts; the apps then connect as a user that cannot change tables. For development, the three .NET
processes and the Next.js pages can also run directly. Diagrams: [C4 deployment](../03-c4-model/05-deployment.md).

No server is set up yet, and there is no CI workflow.

## Environments

| Environment | State | How it is reached |
|-------------|-------|-------------------|
| Development | Works from the README | Admin Portal on port 7039, Public Site on 7171, Web API on 7071 (5283 without HTTPS) |
| Whole platform in Docker | One Compose file, for a laptop or a server | `https://localhost` and `https://admin.localhost`, with a self-signed certificate |
| Test | Created by the tests | Testcontainers starts PostgreSQL |
| Production server | Not set up | `docs/12_Deployment.md` section 5 and `docs/09_Security_Checklist.md` section 4 list what is left |

## Build and run

From `README.md`:

```bash
dotnet tool restore
dotnet build CertVerify.sln
dotnet test CertVerify.sln
dotnet run --project src/CertVerify.Api --launch-profile https
dotnet run --project src/CertVerify.AdminPortal --launch-profile https
dotnet run --project src/CertVerify.Worker
```

The public pages, with Node.js 24. For them, start the API with `--launch-profile http`:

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

`deploy/database/backup.sh` saves the database to a compressed file, reads it once to prove that it is
complete, and deletes files older than 30 days. `deploy/database/restore.sh` restores into a new
database and checks the ledger chain. Nothing starts the backup by itself: the nightly job and the
encrypted copy on another machine are set up by hand on the server (`docs/10_Backup_and_Restore.md`).

## Configuration

Names use `:` in user-secrets and `__` in environment variables. In Docker, `deploy/setup.sh` writes new
random secrets to `deploy/.env`, which Git ignores.

| Environment variable | Purpose | Required |
|----------------------|---------|----------|
| `ConnectionStrings__CertVerify` | Database connection (Web API, Worker) | Yes |
| `Jwt__SigningKey` | Signs login tokens | Yes, Web API |
| `Signing__PrivateKeyPem` | Board's private signing key | Yes outside development |
| `Signing__Kid` | Key ID written in each signature | No |
| `Verification__PublicBaseUrl` | Address used in QR links | Yes in production; it has a placeholder default |
| `Verification__IpHashKey` | Key for hashing visitor IPs | No; without it no hash is stored |
| `Api__BaseUrl` | Address of the Web API (Admin Portal) | Yes |
| `ReverseProxy__KnownNetworks__0` | Network whose forwarded headers are trusted | Yes behind a proxy |
| `Email__Host`, `Email__Port`, `Email__From`, `Email__Username`, `Email__Password` | Alert emails | No; without a host only a log is written |
| `Email__RequireTls` | TLS for SMTP | No, on by default |
| `Seed__AdminEmail`, `Seed__AdminPassword` | First Super Admin, created by `setup-database` or at start in development | For the first start |
| `Seed__DemoPassword` | One demo account each for Issuer, Approver and Auditor | No; leave it empty on a real server |
| `AllowedHosts` | Host names each app answers to | Yes in production; the default is any host |
| `AUTOMAPPER_LICENSE_KEY` | Licence of the AutoMapper library | No; without it a warning is logged |

Until the first login, the password alone is enough to set up an account's authenticator app.

**Evidence:** `README.md`, `src/CertVerify.Api/Program.cs`, `src/CertVerify.Api/Setup/DatabaseSetup.cs`, `src/CertVerify.Api/Setup/StaffSeeder.cs`, `src/CertVerify.WebDefaults/WebSecurity.cs`, `deploy/docker-compose.yml`, `deploy/nginx/default.conf.template`
