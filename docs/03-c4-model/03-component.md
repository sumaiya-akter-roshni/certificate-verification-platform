# C4 Level 3: Component, Web API and the Staff and Public Site

The main parts inside each container. For developers. No component diagram for the Database: its
structure is in [Level 4](04-code.md) and `docs/02_Database_Design_ERD.md`.

## Web API

```mermaid
flowchart TB
    site["<b>Staff and Public Site</b><br/>[Container: Next.js]"]
    subgraph apiBoundary ["Web API [Container]"]
        authep["<b>Auth Endpoints</b><br/>[Component: minimal API]<br/>Invitation, login, 2FA, refresh, logout, me"]
        userep["<b>Staff Account Endpoints</b><br/>[Component: minimal API]<br/>Invite, change roles, switch on or off"]
        certep["<b>Certificate Endpoints</b><br/>[Component: minimal API]<br/>Drafts, approval, rejection, revocation, QR and PDF"]
        ledgerep["<b>Ledger and Audit Endpoints</b><br/>[Component: minimal API]<br/>Ledger health, Check now, audit log and CSV"]
        verifyep["<b>Public Verify Endpoints</b><br/>[Component: minimal API]<br/>Verification, published keys and ledger head"]
        authsvc["<b>Auth Service</b><br/>[Component: ASP.NET Core Identity]<br/>Passwords, TOTP, lockout, token rotation"]
        handlers["<b>Certificate Use Cases</b><br/>[Component: handlers]<br/>Create, edit, submit, approve, reject, revoke"]
        verifyuc["<b>Verify Use Case</b><br/>[Component: handler]<br/>Invalid, Tampered, Revoked, Authentic"]
        ledger["<b>Ledger</b><br/>[Component: writer and checks]<br/>Appends to and checks the hash chain"]
        nightly["<b>Nightly Ledger Check</b><br/>[Component: background service]<br/>Runs at 02:00 Dhaka time"]
        verif["<b>Verification Library</b><br/>[Component: .NET library]<br/>Canonical JSON, JWS, private digest"]
        signer["<b>Signing Service</b><br/>[Component: ECDSA P-256]<br/>Signs digests with the Board key"]
        persist["<b>Persistence</b><br/>[Component: EF Core]<br/>DbContext, repositories, audit log"]
    end
    db[("<b>Database</b><br/>[Container: SQL Server 2025]")]

    site -->|"Signs staff in<br/>[JSON/HTTPS]"| authep
    site -->|"Manages accounts<br/>[JSON/HTTPS]"| userep
    site -->|"Manages certificates<br/>[JSON/HTTPS]"| certep
    site -->|"Shows ledger and audit data<br/>[JSON/HTTPS]"| ledgerep
    site -->|"Verifies<br/>[JSON/HTTPS]"| verifyep
    authep -->|"Delegates to"| authsvc
    userep -->|"Changes accounts through"| persist
    certep -->|"Delegates to"| handlers
    ledgerep -->|"Runs checks in"| ledger
    nightly -->|"Runs the same check in"| ledger
    verifyep -->|"Delegates to"| verifyuc
    handlers -->|"Asks for a signature"| signer
    handlers -->|"Appends an entry"| ledger
    handlers -->|"Builds the payload with"| verif
    verifyuc -->|"Rebuilds and checks with"| verif
    authsvc -->|"Stores users and tokens in"| persist
    handlers -->|"Saves through"| persist
    verifyuc -->|"Reads records through"| persist
    ledger -->|"Reads and appends through"| persist
    persist -->|"Reads and writes<br/>[SQL]"| db

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class site,db c4container
    class authep,userep,certep,ledgerep,verifyep,authsvc,handlers,verifyuc,ledger,nightly,verif,signer,persist c4component
    style apiBoundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

### Elements

| Element | Type | Source path | Responsibility |
|---------|------|-------------|----------------|
| Auth Endpoints | Component | `src/CertVerify.Api/Auth/AuthEndpoints.cs` | Invitation, login, 2FA, 2FA setup, refresh, logout, current user |
| Staff Account Endpoints | Component | `src/CertVerify.Api/Users/UserEndpoints.cs` | Super Admin: list, invite, change roles, switch on or off, invite again |
| Certificate Endpoints | Component | `src/CertVerify.Api/Certificates/CertificateEndpoints.cs` | Drafts, approval, rejection, revocation, history, QR and PDF |
| Ledger and Audit Endpoints | Component | `src/CertVerify.Api/Ledger/LedgerEndpoints.cs`, `src/CertVerify.Api/Auditing/AuditLogEndpoints.cs` | Ledger health, "Check now", audit log and CSV export |
| Public Verify Endpoints | Component | `src/CertVerify.Api/PublicVerify/PublicVerifyEndpoints.cs` | Verify by token, number, exam details or QR payload; published keys |
| Auth Service | Component | `src/CertVerify.Infrastructure/Identity/` | Identity, lockout, TOTP, JWT and refresh tokens |
| Certificate Use Cases | Component | `src/CertVerify.Application/Certificates/` | One handler per action, with the maker–checker rule |
| Verify Use Case | Component | `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs` | Fixed check order, comparison with the ledger, verification log |
| Ledger | Component | `src/CertVerify.Infrastructure/Ledger/`, `src/CertVerify.Domain/Ledger/` | Hash chain, integrity check and alert |
| Nightly Ledger Check | Component | `src/CertVerify.Api/Ledger/DailyLedgerCheck.cs` | Background service: runs the check at 02:00 Dhaka time, or at start when a night was missed |
| Verification Library | Component | `src/CertVerify.Verification/` | RFC 8785 JSON, ES256 JWS, private digest |
| Signing Service | Component | `src/CertVerify.Infrastructure/Signing/` | Holds the private key in the process and signs |
| Persistence | Component | `src/CertVerify.Infrastructure/Persistence/` | DbContext, mappings, migrations, triggers, append-only tables |

Exam and institute lists and their Super Admin changes come from
`src/CertVerify.Api/MasterData/MasterDataEndpoints.cs`. The dashboard comes from
`src/CertVerify.Api/Dashboard/DashboardEndpoints.cs`, and the page files are sent by
`src/CertVerify.Api/Site/StaticSite.cs`. They are left out of the diagram to keep it readable.

### Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Certificate Use Cases | Signing Service | Signs the SHA-256 digest during approval | In-process call through `ISigningService` |
| Certificate Use Cases | Ledger | Appends an Issued or Revoked entry in the same transaction | In-process call through `ILedgerWriter` |
| Verify Use Case | Verification Library | Rebuilds the payload and checks the signature | In-process call |
| Persistence | Database | All SQL | EF Core and SQL Server |

## Staff and public site

```mermaid
flowchart TB
    browser(["<b>Board staff or Verifier</b><br/>[Person]"])
    subgraph siteBoundary ["Staff and Public Site [Container]"]
        pages["<b>Pages</b><br/>[Component: Next.js pages]<br/>Staff screens under /staff/, verification under / and /v/"]
        session["<b>Staff Session</b><br/>[Component: TypeScript module]<br/>Access token in memory, renewed once per tab"]
        client["<b>API Clients</b><br/>[Component: fetch functions]<br/>One function per staff and public endpoint"]
        result["<b>Result View</b><br/>[Component: React]<br/>Colour, icon and text for each answer"]
    end
    api["<b>Web API</b><br/>[Container: ASP.NET Core 10]"]

    browser -->|"Uses<br/>[HTTPS]"| pages
    pages -->|"Signs in and renews through"| session
    pages -->|"Calls through"| client
    pages -->|"Shows answers with"| result
    session -->|"Renews with the HttpOnly refresh cookie<br/>[JSON/HTTPS]"| api
    client -->|"Calls<br/>[JSON/HTTPS]"| api

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class browser c4person
    class api c4container
    class pages,session,client,result c4component
    style siteBoundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

### Elements

| Element | Type | Source path | Responsibility |
|---------|------|-------------|----------------|
| Pages | Component | `web/app/staff/`, `web/app/(public)/` | Staff login, dashboard, certificates, new draft, approvals, revoke, audit log, accounts, exams and institutes, invitation; home page and the QR link page |
| Staff Session | Component | `web/lib/session.ts` | Sign-in, renewal with one lock across tabs, sign-out in every tab |
| API Clients | Component | `web/lib/staff-api.ts`, `web/lib/api.ts` | Typed calls to the Web API, with the API's messages per field |
| Result View | Component | `web/components/verify-result.tsx` | Shows one of the four answers with colour, icon and text |

The site is one Next.js build. `src/CertVerify.Api/Site/StaticSite.cs` sends its files from `wwwroot`, one
file for each page, and allows each page's inline scripts by hash.

## Nightly ledger check

No separate container: the check is the background service `src/CertVerify.Api/Ledger/DailyLedgerCheck.cs`
inside the Web API. It runs the same check as "Check now", at 02:00 Dhaka time or at start when a night was missed.

**Evidence:** `src/CertVerify.Api/`, `src/CertVerify.Application/`, `src/CertVerify.Infrastructure/DependencyInjection.cs`, `web/app/`, `web/lib/`
