# System Architecture

**Project:** Secure Digital Certificate Verification Platform
**Document:** 03 — System architecture
**Based on:** [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md), [02_Database_Design_ERD.md](02_Database_Design_ERD.md)
**Diagrams:** open [03_Architecture_Diagrams.html](03_Architecture_Diagrams.html) in any browser (works offline). It shows the same diagrams as this file.
**Status:** this describes the system as it is built on 22 December 2026. *(planned)* marks technology or features that are not in the code yet. Which features are built is in [16](16_Proposal_Traceability.md). The hosting (the API on Render, the database on MonsterASP.NET, the pages on Vercel) is in [15](15_Three_Tier_Architecture_Plan.md), and its present state is in [18](18_Live_Site_Summary.md). It has been online since 22 December 2026.

---

## 1. Summary

The platform is a **modular monolith**: one ASP.NET Core Web API holds all the business logic. It also sends the web pages, which are built with Next.js into static files. Two kinds of page use the API: the **staff pages** (on the admin address) and the **public pages** (on the public address). The mobile app is *(planned)*.

There is **no separate worker program**. The nightly ledger check runs inside the API, as a background service of the same process ([section 6.5](#65-daily-background-jobs)).

There is **no blockchain**. Trust comes from three things:

1. **Digital signature:** every issued certificate is signed with the Board's ECDSA P-256 private key. Anyone holding the public key can check that the data was not changed.
2. **Signed QR code:** the QR holds the public data and the signature, so the verifier's app (planned) can check a certificate even without internet.
3. **Hash-chained ledger:** every issue and revoke event is chained by SHA-256 hashes. Changing an old record breaks the chain, and the nightly check detects it.

Why a modular monolith and not microservices: the team is small, there is one database, and the load (a few thousand verifications a day) fits on one server. Microservices would add network calls, separate deployments and distributed transactions with no benefit here. The code is still split into clean layers, so a part can be moved out later if needed.

---

## 2. System context (who uses the system)

```mermaid
flowchart LR
    issuer["Issuer<br/>(Board staff, maker)"]
    approver["Approver<br/>(Board staff, checker)"]
    admin["Super Admin"]
    auditor["Auditor"]
    verifier["Verifier<br/>(employer, university, embassy)"]
    holder["Certificate holder<br/>(student)"]

    system(["Certificate Verification Platform"])

    kv[("Azure Key Vault (planned)<br/>private signing key")]
    email["Mail server (SMTP)<br/>ledger alarm only"]

    issuer -- "creates and submits drafts" --> system
    approver -- "approves, rejects, revokes" --> system
    admin -- "users, institutes, exams, ledger check" --> system
    auditor -- "reads logs and ledger" --> system
    verifier -- "scans QR or searches" --> system
    holder -- "shares QR / link" --> verifier

    system -. "signs hashes (planned)" .-> kv
    system -- "ledger alarm" --> email
```

- Staff (Issuer, Approver, Super Admin, Auditor) log in. Verifiers never log in.
- The certificate holder does not use the system directly. They show the paper certificate or share the QR/link with a verifier.
- Today the private signing key is **not** in a key vault. The API reads it from the secret setting `Signing:PrivateKeyPem` (`LocalSigningKey`). The key vault is *(planned)*.

---

## 3. Containers (the running parts)

```mermaid
flowchart TB
    subgraph clients["Clients"]
        browser["Browser<br/>staff and public pages"]
        mobile["Scan page /scan/<br/>in the phone browser"]
    end

    nginx["Nginx<br/>HTTPS, two addresses"]

    subgraph server["Server (Docker)"]
        api["Web API<br/>ASP.NET Core 10<br/>REST, JWT, nightly ledger check"]
        pages["Next.js pages<br/>static files the API sends"]
    end

    db[("SQL Server 2025<br/>certificates, ledger, logs")]

    subgraph planned["Planned, not in the code yet"]
        redis[("Redis")]
        minio[("MinIO / Blob")]
        kv[("Key Vault")]
        seq["Seq"]
    end

    browser --> nginx
    mobile -.-> nginx
    nginx -- "public address: pages and /api/v1/public" --> api
    nginx -- "admin address: staff pages and staff API" --> api
    api -- "sends the files" --- pages
    api --> db
    api -.-> redis
    api -.-> minio
    api -.-> kv
    api -.-> seq
```

| Container | Technology | What it does |
|---|---|---|
| Staff pages | Next.js, built to static files that the API sends | Staff screens: login, dashboard, certificates and drafts, approval queue, master data, staff accounts, audit log. They are served on the admin address. |
| Public pages | Next.js, built to static files that the API sends | Landing page, verify by number, roll or QR link (`/v/<token>`). No login. QR image upload is *(planned)*. |
| Scan page `/scan/` | Next.js page, BarcodeDetector or jsQR, WebCrypto, a service worker | Scans the QR, checks revocation online, and checks the signature offline with the saved keys ([ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md); a .NET MAUI app was planned first). |
| Nginx | Nginx 1.28 | HTTPS (TLS 1.2 and 1.3), two addresses, the request body limit of the admin address (11 MB), and the rule that the admin address is the only one for staff pages ([09](09_Security_Checklist.md)). |
| Web API | ASP.NET Core 10 | All business rules, the staff and public endpoints ([05](05_API_Design.md)), the login, the nightly ledger check, and the static pages. Only the API reaches the database. |
| Database | SQL Server 2025 (Express, in Docker) | All tables of the ERD ([02](02_Database_Design_ERD.md)). |
| Redis *(planned)* | Redis | Shared request counters and a cache. Today the API counts requests in its own memory. |
| MinIO / Blob | Not needed | An uploaded file is checked as it arrives and not kept ([ADR-0015](adr/0015-check-uploads-without-keeping-the-file.md)). The PDF and QR code are made on request and not stored. |
| Key Vault *(planned)* | Azure Key Vault | Would hold the private key and do the signing. Today the key is a setting. |
| Seq *(planned)* | Seq + Serilog | Central structured logs and alerts. Today every part logs to the console. |

---

## 4. Inside the API: Clean Architecture

```mermaid
flowchart TB
    api["<b>Api</b><br/>endpoints, login, rate limit,<br/>error handling, Swagger in development"]
    infra["<b>Infrastructure</b><br/>EF Core, SQL Server, login (Identity),<br/>local signing key, QR, PDF, email"]
    app["<b>Application</b><br/>use cases (one handler each),<br/>validation, interfaces"]
    domain["<b>Domain</b><br/>Certificate entity, status rules,<br/>maker-checker rule, ledger chain"]
    verif["<b>Verification</b> (shared library)<br/>canonical JSON, SHA-256,<br/>signature check, QR payload"]

    api --> app
    api --> infra
    infra --> app
    app --> domain
    app --> verif
    infra --> verif
```

The arrows show "depends on". The rule: **inner layers never depend on outer layers.**

| Layer | Contains | Depends on |
|---|---|---|
| Domain | `Certificate`, `Revocation`, `LedgerEntry`, `LedgerChain` (the hash rule), enums, and the rules that never change: the approver cannot be the creator, an issued certificate cannot be edited. | Nothing |
| Application | One class per use case: `CreateDraftHandler`, `SubmitDraftHandler`, `ApproveCertificateHandler`, `RejectCertificateHandler`, `RevokeCertificateHandler`, `VerifyCertificateHandler`, `CheckLedgerHandler`, and so on. Interfaces such as `ISigningService`, `ICertificateRepository`, `ILedgerWriter`. FluentValidation validators. The DTOs and the AutoMapper profiles (`Mapping/`). | Domain, Verification |
| Infrastructure | The real implementations of those interfaces: the EF Core `DbContext` and migrations, staff login (ASP.NET Core Identity and JWT), the local signing key, QuestPDF and QR images, email. | Application |
| Api | HTTP endpoints, their request and response DTOs, the AutoMapper profile for them, JWT setup, role policies, the rate limiter, the error format (Problem Details), the nightly check (`Ledger/DailyLedgerCheck.cs`), and the static pages (`Site/StaticSite.cs`). | Application, Infrastructure |
| Verification | The code that builds the canonical JSON, hashes it and checks a signature. | Nothing |
| WebDefaults | Security headers, HSTS, the Content Security Policy and the proxy settings of the API and the pages it sends. | Nothing |

**DTO mapping:** the API never sends a model. AutoMapper builds the DTOs from the profiles in `CertVerify.Application/Mapping` and `CertVerify.Api/Mapping`. Two things are written by hand on purpose: the signed payload, and the public certificate that is read back from it, because every signed field must be chosen one by one.

**Why a separate Verification library:** the API, its tests and every verifier must build the canonical JSON in exactly the same way, or the hashes will differ and real certificates will show as Tampered. Putting this code in one shared library, used by both, removes that risk.

### 4.1 The same code as a 3-Tier Architecture

The project is built in three tiers. A request goes down through them and the answer comes back up:

```mermaid
flowchart TB
    user(["Staff and public, in a browser"])

    subgraph t1["Tier 1: Presentation"]
        direction LR
        portals["<b>web</b><br/>Next.js pages"]
        api["<b>Api</b><br/>endpoints, login, roles,<br/>request and response DTOs"]
        portals -- "HTTP, JSON" --> api
    end

    subgraph t2["Tier 2: Business Logic"]
        direction LR
        app["<b>Application</b><br/>use case handlers, validation,<br/>DTOs, AutoMapper, interfaces"]
        domain["<b>Domain, Verification</b><br/>models, ledger rules,<br/>signature check"]
        app -- "uses" --> domain
    end

    subgraph t3["Tier 3: Data Access"]
        infra["<b>Infrastructure</b><br/>repositories, EF Core<br/>DbContext, migrations"]
    end

    db[("SQL Server")]

    user -- "HTTPS" --> t1
    t1 -- "the API calls a handler" --> t2
    t2 -- "a handler calls an interface" --> t3
    t3 -- "SQL" --> db
```

| Tier | Projects | Its job | It never |
|---|---|---|---|
| 1. Presentation | `web/`, `CertVerify.Api` | Shows pages, receives requests, checks the login and the role, sends DTOs | decides a business rule, or reads a table |
| 2. Business Logic | `CertVerify.Application`, `CertVerify.Domain`, `CertVerify.Verification` | Checks fields, applies the rules (for example: nobody approves their own draft), signs, maps models to DTOs | knows about HTTP, SQL or EF Core |
| 3. Data Access | `CertVerify.Infrastructure` | Reads and writes SQL Server through EF Core. Also email, PDF and QR | decides who may do what with a certificate |

Two projects are outside the three tiers: `CertVerify.WebDefaults` holds the security headers, and `CertVerify.Api` also starts the nightly ledger check (it uses tiers 2 and 3).

When it runs, the parts are separate too: the pages run in the browser, the API and SQL Server run in different containers, and only the API reaches the database. The one-time set-up containers also reach it ([12](12_Deployment.md)).

**One request through all tiers: an Issuer creates a draft.**

```mermaid
sequenceDiagram
    actor I as Issuer
    participant P as web: staff pages
    participant E as Api: CertificateEndpoints
    participant H as Application: CreateDraftHandler
    participant R as Infrastructure: CertificateRepository
    participant D as SQL Server

    Note over P,E: Tier 1: Presentation
    Note over H: Tier 2: Business Logic
    Note over R: Tier 3: Data Access
    I->>P: Fills in the form
    P->>E: POST /api/v1/certificates (DTO: DraftFields)
    E->>E: Is this an Issuer?
    E->>H: HandleAsync(DraftFields)
    H->>H: Check the fields
    H->>R: Is this roll number used? (ICertificateRepository)
    R->>D: SELECT
    H->>H: AutoMapper: DTO to model Certificate
    H->>R: Add(Certificate), save with the audit entry
    R->>D: INSERT
    H-->>E: DraftResult
    E-->>P: 201 Created (DTO: StatusResponse)
    P-->>I: Shows the draft
```

**Where to find it in the code:**

| Step | File |
|---|---|
| Endpoint and role check | `src/CertVerify.Api/Certificates/CertificateEndpoints.cs` |
| Use case | `src/CertVerify.Application/Certificates/CreateDraftHandler.cs` |
| Field rules | `src/CertVerify.Application/Certificates/DraftFieldsValidator.cs` |
| DTO and model mapping | `src/CertVerify.Application/Mapping/CertificateProfile.cs` |
| Model | `src/CertVerify.Domain/Certificates/Certificate.cs` |
| Interface (tier 2) | `src/CertVerify.Application/Certificates/ICertificateRepository.cs` |
| Its implementation (tier 3) | `src/CertVerify.Infrastructure/Certificates/CertificateRepository.cs` |

**3-Tier and Clean Architecture together.** In a classic 3-Tier project the Business Logic project references the Data Access project. Here the calls go the same way, but the project reference is turned around: Business Logic owns the interface, and Data Access implements it. So the rules can be tested without a database, and the database can be changed without touching the rules.

Because of this, `CertVerify.Api` also references `CertVerify.Infrastructure`: at start-up it connects each interface to its implementation (`AddInfrastructure`), sets up the login and prepares the database. No endpoint uses Infrastructure.

**The tiers are checked by tests.** `LayerDependencyTests` (in the Application, Domain and Verification test projects) fail if a project references another one it should not. `EndpointLayerTests` (in `CertVerify.Domain.Tests`) fails if an endpoint file uses the Infrastructure project or Entity Framework directly.

---

## 5. Solution folder structure

```text
certificate-verification-platform/
├── docs/                                  documents (SRS, ERD, architecture, ...)
├── src/
│   ├── CertVerify.Domain/
│   ├── CertVerify.Application/
│   ├── CertVerify.Infrastructure/
│   ├── CertVerify.Verification/           the signed format; the scan page checks it the same way in web/lib/qr-check.ts
│   ├── CertVerify.Api/                    the API, and the nightly ledger check
│   └── CertVerify.WebDefaults/            security headers and proxy settings
├── web/                                   Next.js: public pages and staff pages
├── tests/
│   ├── CertVerify.Domain.Tests/           ledger rules, endpoint layer rule
│   ├── CertVerify.Application.Tests/      input rules, mapping
│   ├── CertVerify.Verification.Tests/     exact signed bytes, signatures
│   ├── CertVerify.Infrastructure.Tests/   database rules (real SQL Server)
│   └── CertVerify.Api.IntegrationTests/   the real API on a real database (Testcontainers)
├── deploy/
│   ├── docker-compose.yml                 the whole platform
│   ├── docker-compose.postman.yml         extra port for Postman, on this computer only
│   ├── setup.yml and setup.sh             makes the secrets and the HTTPS certificate, once
│   ├── Dockerfile                         builds the pages, then the API
│   ├── database/                          backup, restore, database user
│   └── nginx/                             the two HTTPS addresses
├── postman/                               API collection and environment
├── .github/workflows/checks.yml           the checks that run on each pull request
├── CertVerify.sln
└── README.md
```

No `src/CertVerify.Mobile/`: phones scan on the website (ADR-0019).

---

## 6. Main flows

### 6.1 Create, approve and sign a certificate

```mermaid
sequenceDiagram
    autonumber
    actor I as Issuer
    actor A as Approver
    participant UI as Staff pages
    participant API as Web API
    participant DB as SQL Server

    I->>UI: Fill certificate form
    UI->>API: POST /api/v1/certificates
    API->>API: Validate (GPA range, required fields)
    API->>DB: Check exam + roll not used, save Draft
    I->>UI: Submit
    UI->>API: POST /api/v1/certificates/{id}/submit
    API->>DB: Status = PendingApproval

    A->>UI: Open approval queue, check data
    UI->>API: POST /api/v1/certificates/{id}/approve
    API->>DB: BEGIN transaction, lock the certificate
    API->>API: Approver != creator? Status is PendingApproval?
    API->>DB: Next number from the year's counter (row lock)
    API->>API: Build canonical JSON, SHA-256 hash
    API->>API: Sign with the local ECDSA P-256 key (ES256)
    API->>DB: Save number, hash, signature, key ID, token, Status = Issued
    API->>DB: Append ledger entry (one at a time, application lock)
    API->>DB: Write audit log
    API->>DB: COMMIT
    API-->>UI: Issued, certificate number
```

If any step fails (for example the signing key is not available, or the ledger is busy), the whole transaction is rolled back and the certificate stays `PendingApproval`. Nothing is half-issued.

### 6.2 Verify online (public pages or QR link)

```mermaid
sequenceDiagram
    autonumber
    actor V as Verifier
    participant P as Public pages
    participant API as Web API
    participant DB as SQL Server

    V->>P: Scan QR (opens link) or enter number
    P->>API: POST /api/v1/public/verify/qr (the whole link)<br/>or /verify/number, /verify/search, GET /verify/{token}
    API->>API: Rate limit check (30 per minute per IP)
    API->>DB: Find certificate and its ledger entries
    alt Not found or not issued
        API-->>P: Invalid
    else Found
        API->>API: Rebuild canonical JSON from DB row, hash it
        API->>API: Check signature with public key (by key ID)
        API->>API: Compare with the ledger entries
        alt Hash, signature or ledger does not match
            API-->>P: Tampered
        else Status is Revoked
            API-->>P: Revoked (with date, never the reason)
        else
            API-->>P: Authentic (public fields only)
        end
    end
    API->>DB: Write verification log (keyed hash of the IP, result)
    P-->>V: Show result
```

The check order is always **Invalid → Tampered → Revoked → Authentic** (SRS section 5). Because the API re-checks the signature against the stored data on every request, even someone who edits the database directly will be caught: a changed name, GPA or other signed field shows as Tampered. The status is not signed, so it is compared with the ledger: a revoked certificate set back to Issued shows as Tampered too. If its ledger entry is also deleted, the nightly check of the whole chain finds the gap.

### 6.3 Verify offline (the scan page)

```mermaid
sequenceDiagram
    autonumber
    actor V as Verifier
    participant M as Scan page
    participant API as Web API

    Note over M: Each time it opens online,<br/>the page saves the public keys
    M->>API: GET /.well-known/certificate-keys
    API-->>M: Public keys by key ID

    V->>M: Scan the QR, or read a photo of it
    M->>M: Read the link: is it a certificate QR, is its signed data complete?
    alt Not from the platform, or damaged
        M-->>V: Its own message, and manual entry
    else Online
        M->>API: POST /api/v1/public/verify/qr
        API-->>M: Authentic, Revoked, Tampered or Invalid
        M-->>V: The server's answer
    else No answer from the server
        M->>M: Find the saved key by key ID, check the ES256 signature (WebCrypto)
        M-->>V: Authentic (revocation not checked) or Tampered
    end
```

The page always says when a result was checked on the phone, so the verifier knows revocation was not checked ([ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md)). A service worker keeps the page, so it also opens without internet after one visit.

### 6.4 Bulk upload (upload, preview, import and batch approval built)

An Issuer uploads a filled-in template. The API checks it in the same request, with no file storage and no background job ([ADR-0015](adr/0015-check-uploads-without-keeping-the-file.md)): the valid rows and the reasons are saved, and the file itself is not kept. The import (US-13) makes drafts of the valid rows in a background service inside the API, 500 rows a transaction, while the page shows its progress ([ADR-0016](adr/0016-import-in-a-background-service-inside-the-api.md)).

```mermaid
sequenceDiagram
    autonumber
    actor I as Issuer
    participant UI as Staff pages
    participant API as Web API
    participant W as Import worker
    participant DB as SQL Server

    I->>UI: Choose or drop an .xlsx / .csv file (max 10 MB)
    UI->>API: POST /api/v1/bulk-uploads?fileName=… (the file is the body)
    API->>API: Limits: 2 files at once, 30 an hour per person, 10 MB, 1 minute
    API->>API: Extension and first bytes agree, and the file's shape is checked before it is read
    API->>API: Read the first sheet and check every row like a typed draft
    API->>DB: Exams, institutes, saved rolls
    API->>DB: One transaction: BulkUpload (Previewed), audit entry, valid rows, reasons (bulk copy)
    API-->>UI: 201 with the counts
    UI->>API: GET /bulk-uploads/{id}/errors, /rows (pages of 20)
    I->>UI: Reads each reason by row and column
    I->>UI: Make N drafts
    UI->>API: POST /bulk-uploads/{id}/import
    API->>DB: Status Importing and an Import audit entry
    API-->>UI: 202 Accepted
    API->>W: Wake
    loop 500 rows a transaction
        W->>DB: Lock the upload, check institute and roll again
        W->>DB: Drafts, reasons of skipped rows, Create entries (bulk copy), delete the rows, add to the counts
    end
    W->>DB: Status Completed and an ImportCompleted entry
    UI->>API: GET /bulk-uploads/{id} every 1.5 s, for the progress bar
    I->>UI: Send the drafts for approval
    UI->>API: POST /bulk-uploads/{id}/submit
    API->>DB: Drafts become PendingApproval, one Submit entry each
```

If the API stops during an import, the worker goes on from the next batch when it starts again. A batch that fails three times in a row stops the import (`Failed`); the uploader can start it again. The reasons of the preview and of the import can be downloaded as `errors.csv`.

Bulk upload only ever creates **drafts**. They still go through submit and approval like any other certificate, so the maker–checker rule is never skipped.

An Approver can approve every waiting certificate of an upload with one action (US-14). A second background service does it one certificate a transaction, with the same code as one approval, so each certificate is numbered, signed and added to the ledger on its own ([ADR-0017](adr/0017-approve-a-batch-one-certificate-at-a-time.md)):

```mermaid
sequenceDiagram
    autonumber
    actor A as Approver
    participant UI as Staff pages
    participant API as Web API
    participant W as Approval worker
    participant DB as SQL Server

    UI->>API: GET /bulk-uploads/batches
    API-->>UI: Files with waiting certificates, and how many the Approver created
    A->>UI: Approve all N, then confirm
    UI->>API: POST /bulk-uploads/{id}/approve
    API->>DB: Lock the upload, count, BatchApprovals row (Approving), ApproveBatch entry
    API-->>UI: 202 Accepted
    API->>W: Wake
    loop One certificate a transaction
        W->>DB: Lock the run, is the Approver still active and an Approver?
        W->>DB: Next waiting certificate by roll, not the Approver's own, sent before the start
        W->>DB: Number, signature, ledger entry, Approve entry, approvedRows + 1
    end
    W->>DB: Status Completed and an ApproveBatchCompleted entry
    UI->>API: GET /bulk-uploads/{id}/approval every 1.5 s, for the progress bar
```

The Approver's own certificates are left and counted (`skippedRows`), for another Approver. A certificate that someone approved, rejected or changed meanwhile is left as it is. A certificate that fails three times in a row stops the run (`Failed`, with an `ApproveBatchFailed` entry); the ones approved so far stay issued, and an Approver can start it again.

### 6.5 Daily background jobs

| Job | When | What it does |
|---|---|---|
| Ledger integrity check | Every night at **02:00 Bangladesh time** | Re-computes every `EntryHash` from the first row, compares each entry with its certificate, looks for missing entries, and compares the chain with the last healthy check. The result is saved and shown on the dashboard. If anything does not match, it sends an email to every active Super Admin (if the mail server is set) and writes a critical log line. |
| Daily Merkle roots | Right after a healthy ledger check | Builds the Merkle root of every finished day that has none yet, saves it and publishes it at `GET /api/v1/public/ledger/roots`. A broken ledger publishes nothing. The public page is *(planned)*. |
| Cleanup *(planned)* | Weekly | Deletes expired refresh tokens and the rows of uploads that were never imported. |
| Bulk import | When an Issuer starts an import, and when the API starts | Makes drafts of the valid rows of each upload that is `Importing`, one batch at a time (`BulkImportWorker`, section 6.4). |
| Batch approval | When an Approver approves a whole file, and when the API starts | Approves the waiting certificates of each upload with a running approval, one certificate a transaction (`BatchApprovalWorker`, section 6.4). Both workers share one loop, `UploadWorker`. |

The nightly check is `CertVerify.Api/Ledger/DailyLedgerCheck.cs`, a plain .NET background service (`BackgroundService`) in the API process. It looks at the clock about every 30 minutes at most. If the last 02:00 was missed, for example because the API was off, it runs at the next start. If the check fails, it tries again after 5 minutes. The setting `Ledger:CheckEveryNight` (default `true`) turns the job off. Hosting reasons for this design are in [ADR 0011](adr/0011-host-demo-on-monsterasp.md).

---

## 7. Deployment

How to run it: [12_Deployment.md](12_Deployment.md). Redis, MinIO, Seq and Key Vault below are planned; no code uses them yet, so the Compose file does not start them.

```mermaid
flowchart TB
    internet(("Internet"))

    subgraph host["Linux server / VM (Docker Compose)"]
        nginx["nginx<br/>:443"]
        api["api<br/>the API, the pages and the nightly check"]
        db[("SQL Server<br/>volume sqlserver")]
    end

    kv[("Azure Key Vault (planned)")]
    backup[("Backup folder<br/>copy it off the server")]

    internet --> nginx
    nginx -- "public address: pages, /api/v1/public" --> api
    nginx -- "admin address: staff pages, staff API" --> api
    api --> db
    api -.-> kv
    db -. "backup.sh" .-> backup
```

| Environment | How it runs |
|---|---|
| Development | SQL Server runs in Docker. The API runs from Visual Studio or `dotnet run`; the pages run with `npm run dev` ([README](../README.md#run-locally-for-development)). The API makes its own development key, stored in the user's local application data folder. |
| Demo / production set-up on one machine | Every part is a Docker image, built on the machine by Docker Compose. The same `docker-compose.yml` runs on one Linux server. Only Nginx is open to the internet (ports 80 and 443). SQL Server is reachable only inside the Docker network. |
| Hosting on Render, MonsterASP.NET and Vercel | Online since 22 December 2026. See [15](15_Three_Tier_Architecture_Plan.md) and [18](18_Live_Site_Summary.md). |

**CI (GitHub Actions)**, in `.github/workflows/checks.yml`, runs on every pull request and on every push to `main`:

- the API job: a check for packages with known security problems, a Release build, all .NET tests (the database tests start their own SQL Server with Testcontainers), and a check that at least 80 % of the lines are tested;
- the website job: `npm audit` (high level), the build, the type check, and the browser tests (Playwright);
- the secrets job: gitleaks scans the repository.

Deploying is still done by hand.

The test levels (unit, integration, contract test vectors, end-to-end, tamper tests) are described in [06_Development_Workflow.md](06_Development_Workflow.md) section 6. The endpoints and the exact signed QR format are in [05_API_Design.md](05_API_Design.md).

---

## 8. Security design

| Threat | Protection |
|---|---|
| Fake certificate made from scratch | It has no valid signature. Only the Board's private key can sign, and only the approve flow uses it. |
| Someone edits a certificate in the database | The API re-checks the signature on every verification, so a changed name or GPA is Tampered. A changed status is Tampered too, because every public check compares it with the ledger. The database also refuses changes to an issued certificate (trigger R5). |
| Someone edits or deletes ledger history | The app's database user cannot `UPDATE` or `DELETE` the ledger tables (append-only, rule R6). The nightly check detects any broken hash. |
| One staff member issues a fake certificate alone | Maker–checker: two different people must act, checked in code and in the database (rule R2). |
| Stolen staff password | 2FA, account lockout after 5 failed logins for 15 minutes, a 15-minute access token, refresh tokens stored only as hashes, and each 2FA code works once. |
| Private key theft | Today the key is a secret setting of the API, so whoever controls that server can copy it. Planned: a key vault, which never gives the key out, and changing the key ([issue #25](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/25)). Old certificates keep verifying while their key's fingerprint is in the settings (`Signing:TrustedFingerprints`). |
| Bots scraping or guessing certificate numbers | Rate limit of 30 public requests a minute per IP, random 12-character verification tokens, only public fields returned. |
| Malicious upload file | Issuers only. 10 MB, extension and first bytes must agree, at most 2 files checked at once and 30 an hour per person. Before ExcelDataReader reads a file, its shape is checked: zip sizes, no XML stretch over 64 KB, UTF-8 only, CSV cells and rows within limits. The file is never run or kept ([ADR-0015](adr/0015-check-uploads-without-keeping-the-file.md)). |
| Leaking personal data | Verification logs store a keyed hash of the IP, not the IP. Public answers never include parents' names, date of birth or the registration number. The staff endpoint for a full record is open to every signed-in staff member, not only the Issuer and Approver; see the note in [05](05_API_Design.md), section 2.4. |
| Secrets in source code | Connection strings and keys come from environment variables or user secrets, never from the repository. |
| Common web attacks | HTTPS only, HSTS (not in development or on `localhost`), security headers and a strict content policy on every answer, no CORS (the pages and the API have the same address), EF Core and parameters in every query (no SQL injection), no unescaped HTML in the pages, and refresh and logout refused for other sites. |

---

## 9. Key technology decisions

| Decision | Chosen | Instead of | Why |
|---|---|---|---|
| Trust mechanism | ECDSA signature + hash-chained ledger | Blockchain (Hyperledger Fabric) | The teacher asked for no blockchain. One trusted issuer (the Board) does not need consensus between many parties; a signature proves who issued it, and the hash chain proves nothing was changed. Much simpler to run. |
| Signature algorithm | ECDSA P-256 (ES256) | RSA-2048 | A 64-byte signature instead of 256 bytes, so the QR stays small and easy to scan. Built into .NET and supported by Key Vault. |
| Architecture style | 3-Tier with Clean Architecture dependencies, in one modular monolith | Microservices | Small team, one database, modest load. Clean layers keep it testable and changeable. |
| Database | SQL Server 2025 | PostgreSQL | Append-only ledger tables that refuse changes even from the owner, and free hosting. The first version used PostgreSQL: [ADR 0009](adr/0009-use-sql-server.md). |
| Web UI | Next.js for all pages | Blazor | Named in the proposal, and static files need no server of their own: [ADR 0010](adr/0010-use-nextjs-static-files.md). The first version used Blazor. |
| Phone scanning | A scan page on the website ([ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md)) | .NET MAUI (first choice), Flutter / React Native | No install; the page checks the same signed format offline with WebCrypto. |
| Background jobs | Plain `BackgroundService` inside the API | Hangfire, or a separate worker program | One daily job does not need a job queue or a second program. The API is the only program that runs ([ADR 0008](adr/0008-plain-background-service.md)). The bulk import is a second `BackgroundService`, and the status of each upload is its job list ([ADR 0016](adr/0016-import-in-a-background-service-inside-the-api.md)). The approval of a whole batch is a third, on the same loop, with its runs in `BatchApprovals` ([ADR 0017](adr/0017-approve-a-batch-one-certificate-at-a-time.md)). |
| QR content | Compact signed payload + link token | Link only | Works offline on the scan page; the link still works for anyone using a normal phone camera. |
