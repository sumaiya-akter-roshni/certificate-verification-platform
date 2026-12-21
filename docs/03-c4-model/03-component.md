# C4 Level 3: Component, Web API, Admin Portal, Public Site and Worker

The main parts inside each container. For developers. No component diagram for the Database: its
structure is in [Level 4](04-code.md) and `docs/02_Database_Design_ERD.md`.

## Web API

```mermaid
flowchart TB
    adminportal["<b>Admin Portal</b><br/>[Container: Blazor]"]
    publicsite["<b>Public Site</b><br/>[Container: Next.js]"]
    subgraph apiBoundary ["Web API [Container]"]
        authep["<b>Auth Endpoints</b><br/>[Component: minimal API]<br/>Login, 2FA, refresh, logout, me"]
        certep["<b>Certificate Endpoints</b><br/>[Component: minimal API]<br/>Drafts, approval, QR and PDF"]
        ledgerep["<b>Ledger Endpoints</b><br/>[Component: minimal API]<br/>Ledger health and Check now"]
        verifyep["<b>Public Verify Endpoints</b><br/>[Component: minimal API]<br/>Verification without login"]
        authsvc["<b>Auth Service</b><br/>[Component: ASP.NET Core Identity]<br/>Passwords, TOTP, token rotation"]
        handlers["<b>Certificate Use Cases</b><br/>[Component: handlers]<br/>Create, edit, submit, approve, reject"]
        verifyuc["<b>Verify Use Case</b><br/>[Component: handler]<br/>Invalid, Tampered, Revoked, Authentic"]
        ledger["<b>Ledger</b><br/>[Component: writer and checks]<br/>Appends to and checks the hash chain"]
        verif["<b>Verification Library</b><br/>[Component: .NET library]<br/>Canonical JSON, JWS, private digest"]
        signer["<b>Signing Service</b><br/>[Component: ECDSA P-256]<br/>Signs digests with the Board key"]
        persist["<b>Persistence</b><br/>[Component: EF Core]<br/>DbContext, repositories, audit log"]
    end
    db[("<b>Database</b><br/>[Container: PostgreSQL 16]")]

    adminportal -->|"Signs staff in<br/>[JSON/HTTPS]"| authep
    adminportal -->|"Manages certificates<br/>[JSON/HTTPS]"| certep
    adminportal -->|"Shows ledger state<br/>[JSON/HTTPS]"| ledgerep
    publicsite -->|"Verifies<br/>[JSON/HTTPS]"| verifyep
    authep -->|"Delegates to"| authsvc
    certep -->|"Delegates to"| handlers
    ledgerep -->|"Runs checks in"| ledger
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
    class adminportal,publicsite,db c4container
    class authep,certep,ledgerep,verifyep,authsvc,handlers,verifyuc,ledger,verif,signer,persist c4component
    style apiBoundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

### Elements

| Element | Type | Source path | Responsibility |
|---------|------|-------------|----------------|
| Auth Endpoints | Component | `src/CertVerify.Api/Auth/AuthEndpoints.cs` | Login, 2FA, 2FA setup, refresh, logout, current user |
| Certificate Endpoints | Component | `src/CertVerify.Api/Certificates/CertificateEndpoints.cs` | Drafts, approval, rejection, QR and PDF |
| Ledger Endpoints | Component | `src/CertVerify.Api/Ledger/LedgerEndpoints.cs` | Ledger health and "Check now" |
| Public Verify Endpoints | Component | `src/CertVerify.Api/PublicVerify/PublicVerifyEndpoints.cs` | Verify by token, number, exam details or QR payload |
| Auth Service | Component | `src/CertVerify.Infrastructure/Identity/` | Identity, lockout, TOTP, JWT and refresh tokens |
| Certificate Use Cases | Component | `src/CertVerify.Application/Certificates/` | One handler per action, with the maker–checker rule |
| Verify Use Case | Component | `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs` | Fixed check order and verification log |
| Ledger | Component | `src/CertVerify.Infrastructure/Ledger/`, `src/CertVerify.Domain/Ledger/` | Hash chain, integrity check and alert |
| Verification Library | Component | `src/CertVerify.Verification/` | RFC 8785 JSON, ES256 JWS, private digest |
| Signing Service | Component | `src/CertVerify.Infrastructure/Signing/` | Holds the private key in the process and signs |
| Persistence | Component | `src/CertVerify.Infrastructure/Persistence/` | DbContext, mappings, migrations, triggers |

Exam and institution lists come from `src/CertVerify.Api/MasterData/MasterDataEndpoints.cs`, and the files
of the Public Site are sent by `src/CertVerify.Api/Site/StaticSite.cs`. Both are left out of the diagram
to keep it readable.

### Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Certificate Use Cases | Signing Service | Signs the SHA-256 digest during approval | In-process call through `ISigningService` |
| Certificate Use Cases | Ledger | Appends an Issued entry in the same transaction | In-process call through `ILedgerWriter` |
| Verify Use Case | Verification Library | Rebuilds the payload and checks the signature | In-process call |
| Persistence | Database | All SQL | EF Core and Npgsql |

## Admin Portal

```mermaid
flowchart TB
    staff(["<b>Board staff</b><br/>[Person]"])
    subgraph adminBoundary ["Admin Portal [Container]"]
        pages["<b>Staff Pages</b><br/>[Component: Razor components]<br/>Login, list, draft, approval, detail"]
        session["<b>Portal Session</b><br/>[Component: cookie authentication]<br/>Keeps tokens in an encrypted cookie"]
        refresher["<b>Token Refresher</b><br/>[Component: C# service]<br/>Refreshes once per token"]
        client["<b>Staff API Client</b><br/>[Component: typed HttpClient]<br/>Adds the bearer token and visitor IP"]
        downloads["<b>Download Endpoints</b><br/>[Component: minimal API]<br/>Passes on the QR and PDF"]
    end
    api["<b>Web API</b><br/>[Container: ASP.NET Core 10]"]

    staff -->|"Submits forms<br/>[HTTPS]"| pages
    staff -->|"Downloads files<br/>[HTTPS]"| downloads
    pages -->|"Signs in through"| session
    session -->|"Renews tokens with"| refresher
    pages -->|"Loads and changes data with"| client
    downloads -->|"Fetches files with"| client
    client -->|"Calls<br/>[JSON/HTTPS]"| api
    refresher -->|"Swaps the refresh token<br/>[JSON/HTTPS]"| api

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class staff c4person
    class api c4container
    class pages,session,refresher,client,downloads c4component
    style adminBoundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

### Elements

| Element | Type | Source path | Responsibility |
|---------|------|-------------|----------------|
| Staff Pages | Component | `src/CertVerify.AdminPortal/Components/` | All staff screens, server-rendered |
| Portal Session | Component | `src/CertVerify.AdminPortal/Auth/PortalSession.cs` | Sign-in, claims and token storage |
| Token Refresher | Component | `src/CertVerify.AdminPortal/Auth/TokenRefresher.cs` | Silent refresh with a lock and a 30-second cache |
| Staff API Client | Component | `src/CertVerify.AdminPortal/Api/StaffApi.cs` | Typed calls to the Web API |
| Download Endpoints | Component | `src/CertVerify.AdminPortal/Downloads/DownloadEndpoints.cs` | QR and PDF download with `no-store` |

### Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Board staff | Staff Pages | Form posts with an antiforgery token | HTTPS |
| Token Refresher | Web API | `POST /api/v1/auth/refresh` when under one minute is left | JSON over HTTPS |
| Staff API Client | Web API | Staff endpoints with a bearer token | JSON over HTTPS |

## Public Site

No diagram: it has two pages and one client. `web/app/page.tsx` shows the search forms, `web/app/v/page.tsx`
answers the QR link, and `web/lib/api.ts` calls the Web API. Both pages show the answer with
`web/components/verify-result.tsx`.

## Worker

No diagram: it has one background service. `src/CertVerify.Worker/DailyLedgerCheck.cs` runs the same
check as "Check now", at 02:00 Dhaka time or at start when a night was missed.

**Evidence:** `src/CertVerify.Api/`, `src/CertVerify.Application/`, `src/CertVerify.Infrastructure/DependencyInjection.cs`, `src/CertVerify.AdminPortal/Program.cs`
