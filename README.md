# Secure Digital Certificate Verification Platform

A platform for the Dhaka Education Board to issue tamper-proof digital certificates (SSC / HSC) and let anyone verify them in seconds, on the web or with a mobile app, even without internet.

Advanced .NET course project.

## How it works

- Every issued certificate is **digitally signed** (ECDSA P-256) with the Board's private key, kept in Azure Key Vault.
- The certificate's **QR code** carries the public data and the signature, so the mobile app can verify it offline.
- Every issue and revoke event goes into a **hash-chained ledger**. Changing any old record breaks the chain, and a nightly job detects it.
- **Maker–checker:** one staff member creates a certificate, a different one approves it.

Verification gives exactly one result: **Authentic**, **Revoked**, **Tampered** or **Invalid**.

## Tech stack

| Part | Technology |
|---|---|
| API | ASP.NET Core 10, Clean Architecture |
| Database | PostgreSQL 16, EF Core 10 |
| Public site | Next.js, TypeScript, Tailwind CSS; static files that the API sends |
| Admin portal | Blazor, moves to Next.js next |
| Mobile app | .NET MAUI, ZXing.Net.Maui |
| Auth | ASP.NET Core Identity, JWT, 2FA |
| Background jobs | Hangfire |
| Cache and rate limiting | Redis |
| File storage | MinIO / Azure Blob |
| Logging | Serilog, Seq |
| Tests | xUnit, Moq, FluentAssertions, Testcontainers, Playwright |
| Delivery | Docker, GitHub Actions, Nginx |

## Documents

Read these on GitHub (click to open):

| # | Document |
|---|---|
| 00 | [Changes from the proposal](docs/00_Changes_From_Proposal.md) |
| 01 | [SRS and user stories](docs/01_SRS_and_User_Stories.md) |
| 02 | [Database design (ERD)](docs/02_Database_Design_ERD.md) |
| 03 | [System architecture](docs/03_System_Architecture.md), with the [3-Tier diagram](docs/03_System_Architecture.md#41-the-same-code-as-a-3-tier-architecture) |
| 05 | [API design](docs/05_API_Design.md) |
| 06 | [Development workflow, Definition of Done, testing](docs/06_Development_Workflow.md) |
| 09 | [Security checklist](docs/09_Security_Checklist.md) |
| 10 | [Backup and restore](docs/10_Backup_and_Restore.md) |
| 12 | [Deployment with Docker](docs/12_Deployment.md) |
| 13 | [Postman collection](docs/13_Postman.md) |

Download these and open them on your computer (GitHub cannot preview them):

| File | What it is |
|---|---|
| [SRS](docs/01_SRS_and_User_Stories.docx) (Word, download) | Formal version of document 01 |
| [ERD diagram](docs/02_ERD_Diagram.html) (HTML, download) | Document 02's diagram, opens offline in a browser |
| [Architecture diagrams](docs/03_Architecture_Diagrams.html) (HTML, download) | Document 03's diagrams, opens offline |
| [Wireframes](docs/04_Wireframes.html) (HTML, download) | Document 04: all 16 screens, opens offline |

To download: open the file on GitHub, then press the download button (↓) at the top right.

## Run everything with Docker

You only need Docker. The first command makes the secrets and shows the login accounts; run it once. The second starts the whole platform:

```bash
docker compose -f deploy/setup.yml run --rm setup
docker compose -f deploy/docker-compose.yml up -d --build
```

Public site: https://localhost. Admin portal: https://admin.localhost. The browser warns about the self-made certificate. Accounts, demo steps and problems: [Deployment with Docker](docs/12_Deployment.md).

To test the API, import the two files in [postman](postman) into Postman: [guide](docs/13_Postman.md).

## Run locally for development

You need the .NET 10 SDK and Docker. Docker must be running for `dotnet test`: the database tests start their own PostgreSQL 16.

```bash
dotnet tool restore
dotnet build CertVerify.sln
dotnet test CertVerify.sln
```

### Database

Start PostgreSQL 16 and choose your own password:

```bash
docker run -d --name certverify-db -e POSTGRES_PASSWORD=<password> -p 5432:5432 postgres:16-alpine
```

Give the API the connection string (kept in user-secrets, never in the repo), then create the tables:

```bash
dotnet user-secrets set "ConnectionStrings:CertVerify" "Host=localhost;Port=5432;Database=certverify;Username=postgres;Password=<password>" --project src/CertVerify.Api
dotnet ef database update --project src/CertVerify.Infrastructure --startup-project src/CertVerify.Infrastructure --connection "Host=localhost;Port=5432;Database=certverify;Username=postgres;Password=<password>"
```

The API also needs a key for signing login tokens (at least 32 characters, your own random value). In development it can create the first Super Admin, and with `Seed:DemoPassword` also a demo Issuer, Approver and Auditor (`issuer@certverify.test` and so on). Each sets up 2FA at the first sign-in:

```bash
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>" --project src/CertVerify.Api
dotnet user-secrets set "Seed:AdminEmail" "<your email>" --project src/CertVerify.Api
dotnet user-secrets set "Seed:AdminPassword" "<a password of 10+ characters with upper, lower, digit and symbol>" --project src/CertVerify.Api
dotnet user-secrets set "Seed:DemoPassword" "<another such password>" --project src/CertVerify.Api
```

Certificates are signed with the Board's ECDSA P-256 key. In development you can skip this: the API makes a key once in `%LOCALAPPDATA%\CertVerify\dev-signing-key.pem` and registers its public half in `SigningKeys`. To use your own key instead:

```bash
openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt -out board-key.pem
dotnet user-secrets set "Signing:Kid" "deb-2026-01" --project src/CertVerify.Api
dotnet user-secrets set "Signing:PrivateKeyPem" "$(cat board-key.pem)" --project src/CertVerify.Api
```

Outside development the API will not start without `Signing:PrivateKeyPem`. Never commit the key file.

The QR link points to the public verify site, `https://verify.example` by default. Set `Verification:PublicBaseUrl` to the real address when it is deployed.

Verification logs store a keyed hash of the visitor's IP, never the IP. Give the key as a secret; without it no IP hash is stored:

```bash
dotnet user-secrets set "Verification:IpHashKey" "<at least 32 random characters>" --project src/CertVerify.Api
```

Then start the API, the admin portal and the public verify site, each in its own terminal. The admin portal is https://localhost:7039, the public site http://localhost:7171 (a QR link opens http://localhost:7171/v/{token} there):

```bash
dotnet run --project src/CertVerify.Api --launch-profile https
dotnet run --project src/CertVerify.AdminPortal --launch-profile https
```

The public site needs Node.js 24. It passes its API calls to `http://localhost:5283`, so start the API with `--launch-profile http` when you work on it:

```bash
cd web
npm ci
npm run dev
```

Swagger opens at https://localhost:7071/swagger when the API runs in development; it is off in production. The steps to log in there are at the top of the page.

The worker checks the whole ledger every night at 02:00 Dhaka time, or at start-up if a night was missed. It needs only the connection string. If the ledger is broken, it emails every active Super Admin; without `Email:Host` it only writes a critical log:

```bash
dotnet user-secrets set "ConnectionStrings:CertVerify" "<the same connection string>" --project src/CertVerify.Worker
dotnet run --project src/CertVerify.Worker
```

Email settings, for both the API ("Check now") and the worker: `Email:Host`, `Email:Port` (587), `Email:From`, `Email:Username` and `Email:Password` (a secret). TLS is required unless `Email:RequireTls` is `false`, which is only for a local test mail server.

The public site passes each visitor's IP to the API in `X-Forwarded-For`. The API believes that header only from known proxies (loopback by default); when the two run on different machines, add the portal's network to `ReverseProxy:KnownNetworks` (for example `172.18.0.0/16`).

AutoMapper runs without a license key but logs a warning. To remove it, get a key from [automapper.io](https://automapper.io) and set it in the `AUTOMAPPER_LICENSE_KEY` environment variable, never in the code.

To change the schema, edit the entity or its configuration, then add a migration:

```bash
dotnet ef migrations add <Name> --project src/CertVerify.Infrastructure --startup-project src/CertVerify.Infrastructure --output-dir Persistence/Migrations
```

The migration also creates the `certverify_app` database role. It can read and add ledger rows and ledger checks but never change or delete them. In production the API logs in as a user in that role, not as the table owner.

| Folder | Holds |
|---|---|
| `src/` | Domain, Application, Infrastructure, Verification, WebDefaults, Api, Worker, AdminPortal, and the old Blazor PublicPortal |
| `web/` | The public site in Next.js |
| `tests/` | One test project per layer, plus API integration tests |
| `deploy/` | Database backup and restore scripts |

The mobile app (`src/CertVerify.Mobile`) is added later; it needs the .NET MAUI workload.

## Status

Planning and design are done. Implementation has started with the solution structure.

Work is tracked on the [project board](https://github.com/users/sumaiya-akter-roshni/projects/1): 27 user stories and 4 setup tasks, split into 6 sprints. Each user story is an [issue](../../issues) with the same number (US-06 is issue #6).
