# System Architecture

**Project:** Secure Digital Certificate Verification Platform
**Document:** 03 — System architecture
**Based on:** [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md), [02_Database_Design_ERD.md](02_Database_Design_ERD.md)
**Diagrams:** open [03_Architecture_Diagrams.html](03_Architecture_Diagrams.html) in any browser (works offline). Where it differs, this page is newer.
**Status:** this is the full design. *(planned)* marks technology that is not in the code yet. Which features are built is in [16](16_Proposal_Traceability.md). A move to Next.js and SQL Server is proposed in [15](15_Three_Tier_Architecture_Plan.md).

---

## 1. Summary

The platform is a **modular monolith**: one ASP.NET Core Web API holds all the business logic, and three apps use it: the admin portal, the public verification portal and the mobile app *(planned)*. A separate worker runs the nightly ledger check.

There is **no blockchain**. Trust comes from three things:

1. **Digital signature:** every issued certificate is signed with the Board's ECDSA P-256 private key. Anyone holding the public key can check that the data was not changed.
2. **Signed QR code:** the QR holds the public data and the signature, so the mobile app can verify a certificate even without internet.
3. **Hash-chained ledger:** every issue and revoke event is chained by SHA-256 hashes. Changing an old record breaks the chain, and a daily job detects it.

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
    email["Email service<br/>(SMTP)"]

    issuer -- "creates drafts, bulk upload" --> system
    approver -- "approves, rejects, revokes" --> system
    admin -- "users, keys, settings" --> system
    auditor -- "reads logs and ledger" --> system
    verifier -- "scans QR or searches" --> system
    holder -- "shares QR / link" --> verifier

    system -- "signs hashes" --> kv
    system -- "ledger alarm" --> email
```

- Staff (Issuer, Approver, Super Admin, Auditor) log in. Verifiers never log in.
- The certificate holder does not use the system directly. They show the paper certificate or share the QR/link with a verifier.
- Planned: the private signing key stays in Key Vault. The API sends a hash and gets a signature back. Today the API itself holds the key and reads it from a secret setting (`LocalSigningService`).

---

## 3. Containers (the running parts)

```mermaid
flowchart TB
    subgraph clients["Clients"]
        browser["Browser<br/>staff and public"]
        mobile["Mobile Verifier App<br/>.NET MAUI + ZXing (planned)"]
    end

    nginx["Nginx<br/>HTTPS, reverse proxy"]

    subgraph server["Server (Docker)"]
        adminui["Admin Portal<br/>Blazor static SSR<br/>(staff only)"]
        portal["Public site<br/>Next.js static files"]
        api["Web API<br/>ASP.NET Core 10<br/>REST + JWT"]
        worker["Worker<br/>nightly ledger check"]
    end

    subgraph data["Data"]
        pg[("PostgreSQL 16<br/>certificates, ledger, logs")]
        redis[("Redis (planned)<br/>shared counters, cache")]
        minio[("MinIO / Blob (planned)<br/>uploaded files")]
    end

    kv[("Key Vault (planned)<br/>private key")]
    seq["Seq (planned)<br/>logs and alerts"]

    browser --> nginx
    mobile -.-> nginx
    nginx --> adminui
    nginx -- "pages and public endpoints" --> api
    adminui --> api
    api -- "sends the files" --- portal
    api --> pg
    api -.-> redis
    api -.-> minio
    api -.-> kv
    worker --> pg
    worker -.-> minio
    api -. "logs" .-> seq
    worker -. "logs" .-> seq
```

| Container | Technology | What it does |
|---|---|---|
| Admin Portal | Blazor static server-side rendering | Staff screens: drafts, approval queue, bulk upload, revoke, users, audit logs, dashboard. Served on a separate address (for example `admin.verify.example`) so it can be restricted. |
| Public site | Next.js, built to static files that the API sends | Landing page, verify by number or roll, QR link result page. Planned: QR image upload. No login, fast first load. |
| Mobile Verifier App *(planned)* | .NET MAUI, ZXing.Net.Maui | Scans the QR, verifies the signature offline, checks revocation when online. |
| Nginx | Nginx | HTTPS termination, routes requests, request size limit. (The apps add the security headers themselves, [09](09_Security_Checklist.md).) |
| Web API | ASP.NET Core 10 | All business rules. Only the API and the worker talk to the database. |
| Worker | .NET Worker Service | Nightly ledger check. Planned: bulk import, daily Merkle root, cleanup. Runs apart so heavy jobs do not slow down verification. |
| PostgreSQL | PostgreSQL 16 | All tables from the ERD. |
| Redis *(planned)* | Redis | Shared request counters and a cache. Today the API counts requests in its own memory (30 a minute per IP on public endpoints). |
| MinIO / Blob *(planned)* | MinIO in development, Azure Blob in production | Uploaded Excel/CSV files. The PDF and QR code are made on request and not stored. |
| Key Vault *(planned)* | Azure Key Vault | Holds the private key. Signing happens inside it. |
| Seq *(planned)* | Seq + Serilog | Central structured logs, error alerts. Today every part logs to the console. |

---

## 4. Inside the API: Clean Architecture

```mermaid
flowchart TB
    api["<b>Api</b><br/>endpoints, auth, rate limit,<br/>error handling, Swagger"]
    infra["<b>Infrastructure</b><br/>EF Core, PostgreSQL, login,<br/>signing key, QR, PDF, email"]
    app["<b>Application</b><br/>use cases (one handler each),<br/>validation, interfaces"]
    domain["<b>Domain</b><br/>Certificate entity, status rules,<br/>maker-checker rule, enums"]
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
| Domain | `Certificate`, `Revocation`, `LedgerEntry`, enums, and the rules that never change: a draft can be submitted only by its creator, the approver cannot be the creator, an issued certificate cannot be edited. | Nothing |
| Application | One class per use case: `CreateDraftHandler`, `SubmitDraftHandler`, `ApproveCertificateHandler`, `RejectCertificateHandler`, `VerifyCertificateHandler`, `CheckLedgerHandler`, and so on. Interfaces such as `ISigningService`, `ICertificateRepository`, `ILedgerWriter`. FluentValidation validators. The DTOs and the AutoMapper profiles that turn models into DTOs (`Mapping/`). | Domain, Verification |
| Infrastructure | The real implementations of those interfaces: EF Core `DbContext` and migrations, staff login (ASP.NET Core Identity), `LocalSigningService`, QRCoder, QuestPDF, email. | Application |
| Api | HTTP endpoints, their request and response DTOs and AutoMapper profile, JWT setup, role policies, rate limiter, global error handler (ProblemDetails), Swagger. | Application, Infrastructure |
| Verification | The code that builds the canonical JSON, hashes it and checks a signature. | Nothing |
| WebDefaults | Security headers, HSTS and proxy settings shared by the API and both portals. | Nothing |

**DTO mapping:** the API never sends a model. AutoMapper builds the DTOs from the profiles in `CertVerify.Application/Mapping` and `CertVerify.Api/Mapping`; database reads use `ProjectTo`, so the SQL reads only the columns the DTO needs. Two things are still written by hand on purpose: the signed payload and the public certificate read back from it, because every signed field must be chosen one by one.

**Why a separate Verification library:** the API and the mobile app must build the canonical JSON in exactly the same way, or the hashes will differ and real certificates will show as Tampered. Putting this code in one shared library, used by both, removes that risk.

### 4.1 The same code as a 3-Tier Architecture

The project is built in three tiers. A request goes down through them and the answer comes back up:

```mermaid
flowchart TB
    user(["Staff and public, in a browser"])

    subgraph t1["Tier 1: Presentation"]
        direction LR
        portals["<b>AdminPortal, web</b><br/>Blazor and Next.js pages"]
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

    db[("PostgreSQL")]

    user -- "HTTPS" --> t1
    t1 -- "the API calls a handler" --> t2
    t2 -- "a handler calls an interface" --> t3
    t3 -- "SQL" --> db
```

| Tier | Projects | Its job | It never |
|---|---|---|---|
| 1. Presentation | `CertVerify.AdminPortal`, `web/`, `CertVerify.Api` | Shows pages, receives requests, checks the login and the role, sends DTOs | decides a business rule, or reads a table |
| 2. Business Logic | `CertVerify.Application`, `CertVerify.Domain`, `CertVerify.Verification` | Checks fields, applies the rules (for example: nobody approves their own draft), signs, maps models to DTOs | knows about HTTP, SQL or EF Core |
| 3. Data Access | `CertVerify.Infrastructure` | Reads and writes PostgreSQL through EF Core. Also email, PDF and QR | decides who may do what with a certificate |

Two more projects are outside the three tiers: `CertVerify.Worker` starts the nightly ledger check (it uses tiers 2 and 3), and `CertVerify.WebDefaults` holds the security headers.

When it runs, the parts are separate too: the portals, the API and PostgreSQL are different containers, and only the API and the worker can reach the database ([12](12_Deployment.md)).

**One request through all tiers: an Issuer creates a draft.**

```mermaid
sequenceDiagram
    actor I as Issuer
    participant P as AdminPortal
    participant E as Api: CertificateEndpoints
    participant H as Application: CreateDraftHandler
    participant R as Infrastructure: CertificateRepository
    participant D as PostgreSQL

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

**3-Tier and Clean Architecture together.** In a classic 3-Tier project the Business Logic project references the Data Access project. Here the calls go the same way, but the project reference is turned around: Business Logic owns the interface, and Data Access implements it. So the rules can be tested without a database, and the database can be changed without touching the rules. That is why the arrow between Infrastructure and Application points the other way in the diagram at the start of section 4.

Because of this, `CertVerify.Api` also references `CertVerify.Infrastructure`: at start-up it connects each interface to its implementation (`AddInfrastructure`), sets up the login and prepares the database. No endpoint uses Infrastructure.

**The tiers are checked by tests.** `LayerDependencyTests` fails if Domain, Application, Infrastructure, Verification or a portal references a project it should not.

---

## 5. Solution folder structure

```text
certificate-verification-platform/
├── docs/                                  documents (SRS, ERD, architecture, ...)
├── src/
│   ├── CertVerify.Domain/
│   ├── CertVerify.Application/
│   ├── CertVerify.Infrastructure/
│   ├── CertVerify.Verification/           shared with the mobile app
│   ├── CertVerify.Api/
│   ├── CertVerify.Worker/
│   ├── CertVerify.AdminPortal/            Blazor, staff
│   ├── CertVerify.PublicPortal/           Blazor, public; replaced by web/, not deployed
│   └── CertVerify.WebDefaults/            security headers for the API and both portals
├── web/                                   Next.js, public site
├── tests/
│   ├── CertVerify.Domain.Tests/           ledger rules
│   ├── CertVerify.Application.Tests/      input rules, mapping
│   ├── CertVerify.Verification.Tests/     exact signed bytes, signatures
│   ├── CertVerify.Portals.Tests/          both portals, with a stand-in API
│   ├── CertVerify.Infrastructure.Tests/   database rules (real PostgreSQL)
│   └── CertVerify.Api.IntegrationTests/   WebApplicationFactory + Testcontainers (real PostgreSQL)
├── deploy/
│   ├── docker-compose.yml
│   ├── setup.yml                          makes the secrets, once
│   ├── database/                          backup, restore, database user
│   └── nginx/
├── postman/                               API collection
├── CertVerify.sln
└── README.md
```

Planned: `src/CertVerify.Mobile/` (.NET MAUI), browser tests with Playwright, and `.github/workflows/` ([issue #30](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/30)).

---

## 6. Main flows

### 6.1 Create, approve and sign a certificate

```mermaid
sequenceDiagram
    autonumber
    actor I as Issuer
    actor A as Approver
    participant UI as Admin Portal
    participant API as Web API
    participant DB as PostgreSQL
    participant KV as Signing service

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
    API->>API: Approver != creator? Status is Pending?
    API->>DB: Next number from counter (row lock)
    API->>API: Build canonical JSON, SHA-256 hash
    API->>KV: Sign hash (ES256)
    KV-->>API: Signature
    API->>DB: Save number, hash, signature, key ID, token, Status = Issued
    API->>DB: Append ledger entry (hash chain)
    API->>DB: Write audit log
    API->>DB: COMMIT
    API-->>UI: Issued, certificate number
```

If any step fails (for example the signing key is not available), the whole transaction is rolled back and the certificate stays Pending. Nothing is half-issued.

### 6.2 Verify online (web portal or QR link)

```mermaid
sequenceDiagram
    autonumber
    actor V as Verifier
    participant P as Public site
    participant API as Web API
    participant DB as PostgreSQL

    V->>P: Scan QR (opens link) or enter number
    P->>API: POST /api/v1/public/verify/qr (the whole link)<br/>or GET ?certificateNo={number}
    API->>API: Rate limit check (30 per minute per IP)
    API->>DB: Find certificate
    alt Not found or not issued
        API-->>P: Invalid
    else Found
        API->>API: Rebuild canonical JSON from DB row, hash it
        API->>API: Check signature with public key (by key ID)
        alt Hash or signature does not match
            API-->>P: Tampered
        else Status is Revoked
            API-->>P: Revoked (with date, never the reason)
        else
            API-->>P: Authentic (public fields only)
        end
    end
    API->>DB: Write verification log (IP hash, result)
    P-->>V: Show result
```

The check order is always **Invalid → Tampered → Revoked → Authentic** (SRS section 5). Because the API re-checks the signature against the stored data on every request, even someone who edits the database directly will be caught: a changed name, GPA or other signed field shows as Tampered. The status is not signed, so a changed status is found by the nightly ledger check, not at once.

### 6.3 Verify offline (mobile app, planned)

```mermaid
sequenceDiagram
    autonumber
    actor V as Verifier
    participant M as Mobile App
    participant API as Web API

    Note over M: On first start (and daily when online)<br/>the app downloads the public keys
    M->>API: GET /.well-known/certificate-keys
    API-->>M: Public keys by key ID

    V->>M: Scan QR
    M->>M: Read payload: data + key ID + signature
    M->>M: Find public key by key ID, check signature
    alt Signature invalid or unknown key
        M-->>V: Tampered / Invalid
    else Signature valid and phone is offline
        M-->>V: Authentic (offline). Revocation not checked.
    else Signature valid and phone is online
        M->>API: GET /api/v1/public/certificates/{number}/status
        API-->>M: Issued or Revoked
        M-->>V: Authentic or Revoked
    end
```

The app always tells the user when the result is offline, so they know revocation was not checked.

### 6.4 Bulk upload (planned)

```mermaid
sequenceDiagram
    autonumber
    actor I as Issuer
    participant UI as Admin Portal
    participant API as Web API
    participant S as MinIO
    participant W as Worker
    participant DB as PostgreSQL

    I->>UI: Upload .xlsx / .csv (max 10 MB)
    UI->>API: POST /api/v1/bulk-uploads
    API->>API: Check size, extension, file signature
    API->>S: Store file
    API->>DB: BulkUpload (Validating)
    API->>W: Queue validation job
    W->>S: Read file
    W->>DB: Check every row, duplicates, save row errors
    W->>DB: BulkUpload (Previewed)
    UI->>API: Poll status, show preview
    I->>UI: Confirm import of valid rows
    UI->>API: POST /api/v1/bulk-uploads/{id}/import
    API->>W: Queue import job
    W->>DB: Insert valid rows as Drafts, one transaction per 500 rows
    W->>DB: BulkUpload (Completed, counts)
```

Bulk upload only creates **drafts**. They still go through submit and approval like any other certificate, so the maker–checker rule is never skipped.

### 6.5 Daily background jobs

| Job | When | What it does |
|---|---|---|
| Ledger integrity check | Every night, 02:00 | Re-computes every `EntryHash` from the first row, compares each entry with its certificate, and looks for missing entries. It also compares the chain with the last healthy check. If anything does not match, it emails every active Super Admin, writes a critical log, and the dashboard turns red. A plain .NET background service runs it; if the worker was off at 02:00, it runs at the next start. |
| Merkle root *(planned)* | Every night, 02:30 | Builds a Merkle root of that day's ledger entries, saves it and publishes it on a public page. |
| Cleanup *(planned)* | Weekly | Deletes expired refresh tokens and old uploaded files that were never imported. |

---

## 7. Deployment

How to run it: [12_Deployment.md](12_Deployment.md). Redis, MinIO, Seq and Key Vault below are planned; no code uses them yet, so the Compose file does not start them.

```mermaid
flowchart TB
    internet(("Internet"))

    subgraph host["Linux server / VM (Docker Compose)"]
        nginx["nginx<br/>:443"]
        admin["admin-portal"]
        api["api"]
        worker["worker"]
        pg[("postgres<br/>volume")]
        redis[("redis")]
        minio[("minio<br/>volume")]
        seq["seq"]
    end

    kv[("Azure Key Vault")]
    backup[("Nightly DB backup<br/>off-site")]

    internet --> nginx
    nginx -- "verify.example (pages, /api/v1/public)" --> api
    nginx -- "admin.verify.example" --> admin
    admin --> api
    api --> pg
    api -.-> redis
    api -.-> minio
    api -.-> kv
    worker --> pg
    worker -.-> minio
    pg -. "pg_dump" .-> backup
```

| Environment | How it runs |
|---|---|
| Development | PostgreSQL runs in Docker. The API, the portals and the worker run from Visual Studio or `dotnet run` ([README](../README.md#run-locally-for-development)). The API makes its own development key. |
| Demo / production | Every part is a Docker image, built on the server by Docker Compose. The same `docker-compose.yml` runs on one Linux VM. Only Nginx is open to the internet (ports 80 and 443). PostgreSQL is reachable only inside the Docker network. |

**CI/CD (GitHub Actions)** is planned ([issue #30](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/30)). On every pull request: restore → build → unit tests → integration tests (Testcontainers) → coverage check (80% minimum) → build Docker images. On merge to `main`: push images and deploy.

The test levels (unit, integration, contract test vectors, end-to-end, tamper tests) are described in [06_Development_Workflow.md](06_Development_Workflow.md) section 6. The endpoints and the exact signed QR format are in [05_API_Design.md](05_API_Design.md).

---

## 8. Security design

| Threat | Protection |
|---|---|
| Fake certificate made from scratch | It has no valid signature. Only the Board's private key can sign, and only the approve flow uses it. |
| Someone edits a certificate in the database | The API re-checks the signature on every verification, so a changed name or GPA is Tampered. A changed status is found by the nightly check. |
| Someone edits or deletes ledger history | The app's database user cannot `UPDATE` or `DELETE` ledger rows. The nightly check detects any broken hash. |
| One staff member issues a fake certificate alone | Maker–checker: two different people must act, checked in code and in the database. |
| Stolen staff password | 2FA, account lockout after 5 failed logins, 15-minute JWT, refresh tokens stored as hashes. |
| Private key theft | Today the key is a secret setting of the API, so whoever controls that server can copy it. Planned: a key vault, which never gives the key out, and changing the key ([issue #25](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/25)). Old certificates keep verifying with their old key ID. |
| Bots scraping or guessing certificate numbers | Rate limit of 30 requests/min/IP, random verification tokens, only public fields returned. |
| Malicious upload file *(planned)* | Size limit, extension and file-signature check, files parsed in the worker, never executed. |
| Leaking personal data | Date of birth and parents' names never leave the admin side. Verification logs store a hash of the IP, not the IP. |
| Secrets in source code | Connection strings and keys come from environment variables or user secrets, never from the repository. |
| Common web attacks | HTTPS only, HSTS, security headers, CORS off (the public pages and the API have the same address), EF Core parameterized queries (no SQL injection), Blazor output encoding (no XSS), antiforgery tokens on the admin portal. |

---

## 9. Key technology decisions

| Decision | Chosen | Instead of | Why |
|---|---|---|---|
| Trust mechanism | ECDSA signature + hash-chained ledger | Blockchain (Hyperledger Fabric) | The teacher asked for no blockchain. One trusted issuer (the Board) does not need consensus between many parties; a signature proves who issued it, and the hash chain proves nothing was changed. Much simpler to run. |
| Signature algorithm | ECDSA P-256 (ES256) | RSA-2048 | A 64-byte signature instead of 256 bytes, so the QR stays small and easy to scan. Built into .NET and supported by Key Vault. |
| Architecture style | 3-Tier with Clean Architecture dependencies, in one modular monolith | Microservices | Small team, one database, modest load. Clean layers keep it testable and changeable. |
| Database | PostgreSQL | SQL Server | Free, runs well in Docker, good EF Core support, `jsonb` and `inet` types. Will change to SQL Server: [ADR-0009](adr/0009-use-sql-server.md). |
| Web UI | Next.js for the public site; Blazor for the staff until its pages move too | Blazor only | Named in the proposal, and static files need no server of their own: [ADR 0010](adr/0010-use-nextjs-static-files.md). |
| Mobile | .NET MAUI | Flutter / React Native | Shares the C# Verification library with the API, so offline verification uses exactly the same code. |
| Background jobs | Plain `BackgroundService` | Hangfire | One daily job does not need a job queue. Look at it again for bulk import. |
| QR content | Compact signed payload + link token | Link only | Works offline in the mobile app; the link still works for anyone using a normal phone camera. |
