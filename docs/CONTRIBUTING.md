# Contributing

**Project:** Secure Digital Certificate Verification Platform
**Document:** Developer guide: set-up, commands, settings, tests

How work is planned, named, reviewed and merged is in [06_Development_Workflow.md](06_Development_Workflow.md). This guide is the practical part. A one-page map of the code is in [CODEMAPS/architecture.md](CODEMAPS/architecture.md).

---

## 1. What you need

| Tool | For |
|---|---|
| **.NET 10 SDK** | Everything. `global.json` accepts 10.0.100 or a later 10.0 version. With only another version installed, for example .NET 11, every `dotnet` command in this folder fails. |
| **Docker Desktop** | SQL Server 2025, and two of the six test projects. Give Docker at least 4 GB of memory |
| **An authenticator app** | Every staff login needs a 6-digit code |
| **Postman** (optional) | Calling the API by hand: [13_Postman.md](13_Postman.md) |

## 2. First start

```bash
git clone https://github.com/sumaiya-akter-roshni/certificate-verification-platform.git
cd certificate-verification-platform
dotnet tool restore
dotnet build CertVerify.sln
```

Trust the local HTTPS certificate, once per computer: `dotnet dev-certs https --trust`.

Then follow [Run locally for development](../README.md#run-locally-for-development) in the README: database, secrets, and starting each part.

---

## 3. Commands

<!-- AUTO-GENERATED: from CertVerify.sln, dotnet-tools.json, launchSettings.json and deploy/ -->

| Command | What it does |
|---|---|
| `dotnet tool restore` | Installs `dotnet-ef` 10.0.16 for this repository |
| `dotnet build CertVerify.sln` | Builds everything. A warning stops the build |
| `dotnet test CertVerify.sln` | Runs all six test projects. Docker must run |
| `dotnet test tests/CertVerify.Domain.Tests` | Runs one test project |
| `dotnet test <project> --collect:"XPlat Code Coverage"` | Also writes a coverage file into `TestResults/` |
| `dotnet format CertVerify.sln --verify-no-changes` | Checks the formatting. Without the option it repairs it |
| `dotnet list CertVerify.sln package --vulnerable --include-transitive` | Lists packages with known security problems |
| `dotnet run --project src/CertVerify.Api --launch-profile https` | API, https://localhost:7071 (`/swagger`) |
| `npm run dev` in `web/`, once after `npm ci` | Public website, http://localhost:7171, and staff website, http://localhost:7171/staff/. Start the API with `--launch-profile http` |
| `npm run build`, then `npm test` in `web/` | Browser tests of all pages, in Chrome. With `ALL_BROWSERS=1` in Chromium, Firefox and WebKit, after `npx playwright install` |
| `docker compose -f deploy/docker-compose.yml up -d --build` | The whole platform in Docker: [12_Deployment.md](12_Deployment.md) |

Database changes, from the project folder:

```bash
dotnet ef migrations add <Name> --project src/CertVerify.Infrastructure --startup-project src/CertVerify.Infrastructure --output-dir Persistence/Migrations
dotnet ef database update --project src/CertVerify.Infrastructure --startup-project src/CertVerify.Infrastructure --connection "<connection string>"
```

<!-- /AUTO-GENERATED -->

---

## 4. Settings

On your own computer, keep them in user secrets:

```bash
dotnet user-secrets set "Section:Key" "<value>" --project src/CertVerify.Api
```

On a server, use environment variables with two underscores: `Section__Key`. A value marked **secret** never goes into `appsettings.json` or a commit.

<!-- AUTO-GENERATED: from the option classes and configuration calls in src/ -->

### API

| Setting | Needed | Default | Meaning |
|---|---|---|---|
| `ConnectionStrings:CertVerify` | yes, **secret** | none | The database |
| `Jwt:SigningKey` | yes, **secret** | none | Signs login tokens, at least 32 bytes |
| `Jwt:Issuer`, `Jwt:Audience` | no | `certverify`, `certverify-api` | Names inside a login token |
| `Jwt:AccessTokenMinutes` | no | 15 | Life of an access token |
| `Jwt:RefreshTokenDays` | no | 7 | Life of a session without a new login |
| `Jwt:StepTokenMinutes` | no | 5 | Time between the password and the code |
| `Signing:PrivateKeyPem` | outside Development, **secret** | Development makes its own key, in the user's local application data folder | The Board's ECDSA P-256 key |
| `Signing:Kid` | no | `deb-local-` and 8 hex characters from the public key | Name of that key (the Compose file sets `deb-YYYY-MM`) |
| `Signing:TrustedFingerprints` | after a key change | empty: only the API's own key is trusted | SHA-256 fingerprints of the Board's older keys, separated by commas ([runbook, section 6](RUNBOOK.md#6-the-signing-key-may-be-in-the-wrong-hands)) |
| `Verification:PublicBaseUrl` | when deployed | `https://verify.example` | Start of every QR link |
| `Verification:IpHashKey` | no, **secret** | none: no IP hash is stored | Key for hashing visitors' addresses |
| `Email:Host` | no | empty: email is off | Mail server for the ledger alarm |
| `Email:Port`, `Email:RequireTls`, `Email:From` | no | 587, `true`, a placeholder sender address | Mail settings |
| `Email:Username`, `Email:Password` | no, **secret** | none | Mail login |
| `Seed:AdminEmail`, `Seed:AdminPassword` | first start, **secret** | none | First Super Admin |
| `Seed:DemoPassword` | no, **secret** | none | Also makes a demo Issuer, Approver and Auditor |
| `Seed:DemoCertificates` | no | false | The command `setup-database` also adds 12 made-up certificates; it needs `Seed:DemoPassword` |
| `RateLimits:LoginPerMinute` | no | 10 | Login requests per address |
| `RateLimits:PublicPerMinute` | no | 30 | Public checks per address |
| `RateLimits:SessionPerMinute` | no | 60 | Refresh and logout requests per address |
| `RateLimits:TotalPerMinute` | no | 600 | All requests per address |
| `Ledger:CheckEveryNight` | no | true | Run the nightly ledger check inside the API |
| `Swagger:Enabled` | no | true in Development, else false | Shows the API documentation at `/swagger` and `/openapi/v1.json` |
| `Database:StartupRetries` | no | 3 | How often the start tries the database again, after 2, 4 and 8 seconds, before it goes on without it |
| `ReverseProxy:KnownNetworks` | behind a proxy on another machine | only this machine | Networks whose `X-Forwarded-For` is believed |
| `ReverseProxy:Secret` | behind Vercel, **secret** | none | The visitor's address is believed from a proxy that sends this text along |
| `AUTOMAPPER_LICENSE_KEY` (environment only) | no | a warning in the log | Licence key of AutoMapper |

### Other parts

| Part | Setting |
|---|---|
| Pages (`web/`) | `API_URL` (environment variable, default `http://localhost:5283`): the address of the API that the pages call |
| Pages for a demo | `NEXT_PUBLIC_DEMO` = 1 while they are built: a banner on every page, and no search engines |
| Pages on Vercel | `API_ORIGIN` and `ORIGIN_SECRET`, see [document 15, section 8.3](15_Three_Tier_Architecture_Plan.md#83-settings) |

<!-- /AUTO-GENERATED -->

The names in `deploy/.env` are different. `deploy/docker-compose.yml` turns them into the settings above.

---

## 5. Tests

| Project in `tests/` | Checks | Needs Docker |
|---|---|---|
| `CertVerify.Domain.Tests` | The ledger hash chain, and every way to break it | no |
| `CertVerify.Application.Tests` | Input rules, mapping, schedule of the nightly check | no |
| `CertVerify.Verification.Tests` | Exact bytes of the signed data, signatures | no |
| `CertVerify.Infrastructure.Tests` | Rules inside the database (R1 to R8) | yes |
| `CertVerify.Api.IntegrationTests` | The real API on a real database, from login to verification | yes |
| `CertVerify.Tools.TestData.Tests` | The test data generator: valid rows, the planned mistakes, the upload columns | no |

**Test files for bulk upload.** `testdata/` holds upload files made by `tools/CertVerify.Tools.TestData`: 500 valid rows, 50 rows with planned mistakes and the list of those mistakes, a file without the GPA column, and 10,000 rows. The seed is fixed, so the files come out the same within one calendar year (the exam years run up to the current year). To make them again:

```bash
dotnet run --project tools/CertVerify.Tools.TestData -- --out testdata
```

The files are written with Windows line ends (`\r\n`); the copies in the repository use `\n`. An upload must accept both.

**Where a new test goes**

- A rule without a database: `Domain.Tests` or `Application.Tests`.
- An endpoint: `Api.IntegrationTests/<Feature>/`. `Support/ApiFactory.cs` starts the real API, and `Support/StaffClient.cs` calls it as a staff member.
- A database rule: `Infrastructure.Tests/Persistence/`. `Support/TestData.cs` makes valid rows.

**How to write it**

- The name is a full sentence: `The_creator_cannot_approve_their_own_certificate`.
- Plain xUnit `Assert`. The project uses no mocking or assertion library.
- Never weaken a tamper test. They prove that a changed certificate or ledger is caught.

---

## 6. Common changes

**Add an endpoint**

1. Write a handler in `src/CertVerify.Application/<Feature>/`. It returns a result record with a status, not an exception.
2. Register it in `src/CertVerify.Application/DependencyInjection.cs`.
3. If it needs new data, put the interface in `Application` and the class in `Infrastructure`.
4. Add the route in `src/CertVerify.Api/<Feature>/`, with its role.
5. Describe it for Swagger ([ADR-0021](adr/0021-describe-the-api-in-the-code.md)): a `///` comment on its method and on each new field, an example from `Documentation/Examples.cs` (`Takes`, `Answers`), and its errors (`MayAnswer`). `SwaggerTests` names everything that is missing. Write for people outside the project.
6. Write an integration test. Each answer in it is compared with the description.
7. Update [05_API_Design.md](05_API_Design.md) and the collection in `postman/`; `PostmanCollectionTests` fails when the collection and the API differ. `SwaggerTests` writes `docs/openapi.json` again: commit it too.

**Change a table**

1. Change the entity in `Domain` and its configuration in `src/CertVerify.Infrastructure/Persistence/Configurations/`.
2. Add a migration (section 3) and read the file it makes.
3. If a new column belongs to an issued certificate, add it to the guard in `Persistence/DatabaseScripts.cs`.
4. Update [02_Database_Design_ERD.md](02_Database_Design_ERD.md).

**Add a page**

Read [document 15, section 3.4](15_Three_Tier_Architecture_Plan.md#34-rules-for-the-pages) first. All pages, public and staff, are in `web/`.

---

## 7. Code style

The build stops on a warning, on a possible null value, and on a reference between projects that is not allowed (`LayerDependencyTests`). There is no `.editorconfig` yet, so `dotnet format` uses the standard .NET rules.

People check the rest:

- One folder per feature, `sealed` classes, file-scoped namespaces.
- Comments say why, and name the rule or story: `US-06`, `R5`.
- Time comes from `TimeProvider`, and dates the Board sees come from `BoardCalendar`.
- `IAuditLog.WriteAsync` saves the change and its audit row together. Call it last.

## 8. Before you open a pull request

- [ ] `dotnet build` and `dotnet test` pass on your computer. The CI workflow (`.github/workflows/checks.yml`) builds and tests the pull request too, so run them first.
- [ ] Endpoint changed: document 05 and `postman/` are updated.
- [ ] Table changed: migration and document 02 are included.
- [ ] No password, key or connection string in the changes.
- [ ] The title follows [Conventional Commits](https://www.conventionalcommits.org/), for example `feat: revoke a certificate`. It becomes the commit message on `main`.
- [ ] The Definition of Done in the template is filled in honestly.
