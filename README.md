# Secure Digital Certificate Verification Platform

[![Checks](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/actions/workflows/checks.yml/badge.svg?branch=main)](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/actions/workflows/checks.yml)

A platform for the Dhaka Education Board to issue tamper-proof digital certificates (SSC / HSC) and let anyone verify them in seconds, on the web or with a mobile app, even without internet.

Advanced .NET course project.

## How it works

- Every issued certificate is **digitally signed** (ECDSA P-256) with the Board's private key. Today the API reads that key from a secret setting; a key vault is planned.
- The certificate's **QR code** carries the public data and the signature, so a phone can verify it offline on the scan page, `/scan/`.
- Every issue and revoke event goes into a **hash-chained ledger**. Changing any old record breaks the chain, and a nightly job detects it.
- **Maker–checker:** one staff member creates a certificate, a different one approves it.

Verification gives exactly one result: **Authentic**, **Revoked**, **Tampered** or **Invalid**.

## Tech stack

| Part | Technology |
|---|---|
| API | ASP.NET Core 10, Clean Architecture |
| Database | SQL Server 2025 with append-only ledger tables, EF Core 10 |
| Public site and admin portal | Next.js, TypeScript, Tailwind CSS; static files, sent by the API or by Vercel |
| Auth | ASP.NET Core Identity, JWT, 2FA |
| Nightly ledger check | .NET `BackgroundService` inside the API |
| Rate limiting | ASP.NET Core rate limiter, in memory |
| PDF and QR code | QuestPDF, QRCoder |
| Tests | xUnit, Testcontainers, Playwright |
| Delivery | Docker, Nginx; GitHub Actions checks every pull request |
| Planned, not built yet | Key vault (a phone app was replaced by the scan page, ADR-0019) |

## Start here

| You want to | Read |
|---|---|
| See what the teacher asks for and where it is | [Assignment requirements](docs/17_Assignment_Requirements.md) |
| Try the platform online | [Live site summary](docs/18_Live_Site_Summary.md) |
| Know what to do next, and who does it | [plan.md](plan.md) |
| Understand the finished system | [Document 15](docs/15_Three_Tier_Architecture_Plan.md) |
| Find any other document | [Documentation index](docs/README.md) |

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
| 14 | [Solution research](docs/14_Solution_Research.md): the options that were compared, with sources |
| 15 | [3-tier architecture](docs/15_Three_Tier_Architecture_Plan.md): how the finished system works, with Next.js, ASP.NET Core API and SQL Server |
| 16 | [Proposal traceability](docs/16_Proposal_Traceability.md): every module of the proposal and its status |
| 17 | [Assignment requirements](docs/17_Assignment_Requirements.md): what the teacher asks for, with proof |
| 18 | [Live site summary](docs/18_Live_Site_Summary.md): where the platform runs, what was checked, how to try it |

Guides for daily work:

| Guide | For |
|---|---|
| [Contributing](docs/CONTRIBUTING.md) | Developers: set-up, commands, settings, tests |
| [Runbook](docs/RUNBOOK.md) | Whoever runs the platform: checks, updates, problems |
| [Code maps](docs/CODEMAPS/architecture.md) | A short map of the code, one page per part |
| [Decision records](docs/adr/README.md) | Why each big choice was made |

Download these and open them on your computer (GitHub cannot preview them):

| File | What it is |
|---|---|
| [SRS](docs/01_SRS_and_User_Stories.docx) (Word, download) | Formal version of document 01 |
| [ERD diagram](docs/02_ERD_Diagram.html) (HTML, download) | Document 02's diagram, opens offline in a browser |
| [Architecture diagrams](docs/03_Architecture_Diagrams.html) (HTML, download) | Document 03's diagrams, opens offline |
| [Wireframes](docs/04_Wireframes.html) (HTML, download) | Document 04: all 16 screens, opens offline |

To download: open the file on GitHub, then press the download button (↓) at the top right.

## Run everything with Docker

You only need Docker. The first command makes the secrets and shows the login accounts; run it once. Leave out `-e DEMO_ACCOUNTS=yes` on a real server. The second starts the whole platform:

```bash
docker compose -f deploy/setup.yml run --rm -e DEMO_ACCOUNTS=yes setup
docker compose -f deploy/docker-compose.yml up -d --build
```

Public site: https://localhost. Admin portal: https://admin.localhost. The browser warns about the self-made certificate. Accounts, demo steps and problems: [Deployment with Docker](docs/12_Deployment.md).

To test the API, import the two files in [postman](postman) into Postman: [guide](docs/13_Postman.md).

## Run locally for development

You need the .NET 10 SDK and Docker. Docker must be running for `dotnet test`: the database tests start their own SQL Server 2025. It needs about 2 GB of memory.

```bash
dotnet tool restore
dotnet build CertVerify.sln
dotnet test CertVerify.sln
```

### Database

Start SQL Server 2025 and choose your own password: 8 or more characters with upper, lower, digit and symbol. `ACCEPT_EULA=Y` accepts Microsoft's licence; the Developer edition that starts here is free for development only.

```bash
docker run -d --name certverify-db --platform linux/amd64 -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=<password>" -p 127.0.0.1:1433:1433 mcr.microsoft.com/mssql/server:2025-latest
```

Give the API the connection string (kept in user-secrets, never in the repo), then create the tables:

```bash
dotnet user-secrets set "ConnectionStrings:CertVerify" "Server=localhost;Database=certverify;User Id=sa;Password=<password>;TrustServerCertificate=True" --project src/CertVerify.Api
dotnet ef database update --project src/CertVerify.Infrastructure --startup-project src/CertVerify.Infrastructure --connection "Server=localhost;Database=certverify;User Id=sa;Password=<password>;TrustServerCertificate=True"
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

Then start the API and the pages, each in its own terminal. The pages need Node.js 24, and pass their API calls to `http://localhost:5283`:

```bash
dotnet run --project src/CertVerify.Api --launch-profile http
```

```bash
cd web
npm ci
npm run dev
```

The public site is http://localhost:7171 (a QR link opens http://localhost:7171/v/{token} there), the admin portal http://localhost:7171/staff/.

**API documentation.** Swagger explains every endpoint, field and error, and says at the top how to log in. The live API has it at https://deb-certverify-api.onrender.com/swagger (the free server sleeps, so the first answer can take half a minute). On your own computer it opens at http://localhost:5283/swagger when the API runs in development. To read it without starting the API, open [docs/openapi.json](docs/openapi.json) in the [Swagger Editor](https://editor.swagger.io) (**File → Import File**). On any other server the page is off, unless `Swagger__Enabled` is `true`.

The examples in Swagger use the demo certificates. Add them to your database once (12 made-up certificates; this needs the `Seed:DemoPassword` from above). Without them, a public check answers `Invalid`:

```bash
dotnet user-secrets set "Seed:DemoCertificates" "true" --project src/CertVerify.Api
dotnet run --project src/CertVerify.Api --launch-profile http -- setup-database
```

The API checks the whole ledger every night at 02:00 Dhaka time, or at start-up if a night was missed. If the ledger is broken, it emails every active Super Admin; without `Email:Host` it only writes a critical log. The settings are `Email:Host`, `Email:Port` (587), `Email:From`, `Email:Username` and `Email:Password` (a secret). TLS is required unless `Email:RequireTls` is `false`, which is only for a local test mail server.

Nginx passes each visitor's IP to the API in `X-Forwarded-For`. The API believes that header only from known proxies (loopback by default); add the network of Nginx to `ReverseProxy:KnownNetworks` (for example `172.18.0.0/16`).

AutoMapper runs without a license key but logs a warning. To remove it, get a key from [automapper.io](https://automapper.io) and set it in the `AUTOMAPPER_LICENSE_KEY` environment variable, never in the code.

To change the schema, edit the entity or its configuration, then add a migration:

```bash
dotnet ef migrations add <Name> --project src/CertVerify.Infrastructure --startup-project src/CertVerify.Infrastructure --output-dir Persistence/Migrations
```

The migration also creates the `certverify_app` database role. It can read and add ledger rows and ledger checks but never change or delete them. In production the API logs in as a user in that role, not as the table owner.

| Folder | Holds |
|---|---|
| `src/` | Domain, Application, Infrastructure, Verification, WebDefaults and Api |
| `web/` | The public site and the admin portal in Next.js |
| `tests/` | One test project per layer, plus API integration tests |
| `deploy/` | Docker Compose files, Nginx, first set-up, database backup and restore |
| `postman/` | Postman collection for the API |

There is no separate phone app: phones scan on the website (`/scan/`, ADR-0019).

## Status

Built and tested: log in with 2FA, staff accounts by invitation, drafts, approval with signature, PDF and QR code, search, revoking with history, the audit log, the bulk upload of an Excel or CSV file with a preview of every row and an import that makes the drafts in the background, the approval of a whole uploaded file (each certificate still signed on its own), the public check, the scan page that also works offline, the change of the signing key, and the nightly check of the ledger with a public page of its daily roots.

The platform is online since 22 December 2026: the pages on Vercel, the API on Render, and the database on MonsterASP.NET. [The live site summary](docs/18_Live_Site_Summary.md) gives the present state. [Document 16](docs/16_Proposal_Traceability.md) lists every part and its status.

Work is tracked on the [project board](https://github.com/users/sumaiya-akter-roshni/projects/1): 27 user stories and 4 setup tasks, split into 6 sprints. Each user story is an [issue](../../issues) with the same number (US-06 is issue #6).
