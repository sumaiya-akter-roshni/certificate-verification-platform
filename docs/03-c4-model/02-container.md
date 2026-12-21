# C4 Level 2: Container, Certificate Verification Platform

The parts that run separately and how they talk. For developers and operators.

```mermaid
flowchart TB
    staff(["<b>Board staff</b><br/>[Person]<br/>Issuer, Approver, Auditor, Super Admin"])
    verifier(["<b>Verifier</b><br/>[Person]"])
    subgraph boundary ["Certificate Verification Platform [Software System]"]
        adminportal["<b>Admin Portal</b><br/>[Container: Blazor static SSR, .NET 10]<br/>Staff login, drafts, approval, downloads"]
        publicsite["<b>Public Site</b><br/>[Container: Next.js static files, in the browser]<br/>Verify by QR link, number or exam details"]
        api["<b>Web API</b><br/>[Container: ASP.NET Core 10]<br/>All business rules, signing and verification"]
        worker["<b>Worker</b><br/>[Container: .NET 10 Worker Service]<br/>Checks the whole ledger every night"]
        db[("<b>Database</b><br/>[Container: PostgreSQL 16]<br/>Certificates, ledger, staff accounts, logs")]
    end
    mail["<b>Email Service</b><br/>[External System]"]

    staff -->|"Uses<br/>[HTTPS]"| adminportal
    verifier -->|"Uses<br/>[HTTPS]"| publicsite
    adminportal -->|"Calls with a bearer token<br/>[JSON over HTTPS]"| api
    publicsite -->|"Calls public endpoints<br/>[JSON over HTTPS]"| api
    api -.->|"Sends the page files<br/>[HTTPS]"| publicsite
    api -->|"Reads and writes<br/>[SQL via EF Core]"| db
    worker -->|"Reads the ledger, saves results<br/>[SQL via EF Core]"| db
    api -->|"Alerts from Check now<br/>[SMTP]"| mail
    worker -->|"Alerts from the nightly check<br/>[SMTP]"| mail

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class staff,verifier c4person
    class adminportal,publicsite,api,worker,db c4container
    class mail c4external
    style boundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

## Elements

| Element | Type | Technology | Responsibility |
|---------|------|------------|----------------|
| Admin Portal | Container | Blazor Web App, static server rendering | Staff screens; keeps the tokens in an encrypted cookie |
| Public Site | Container | Next.js 16, TypeScript, Tailwind CSS; static files | Verification pages without login. They run in the browser |
| Web API | Container | ASP.NET Core 10 minimal APIs | Rules, roles, signing, ledger writes, verification, PDF and QR. Sends the files of the Public Site |
| Worker | Container | .NET 10 Worker Service | Ledger check at 02:00 Dhaka time |
| Database | Container | PostgreSQL 16 | All data, plus triggers that protect issued rows and the ledger |
| Email Service | External System | SMTP | Delivers alerts |

Redis, MinIO, Hangfire, Seq, Azure Key Vault and the .NET MAUI app appear in
`docs/03_System_Architecture.md` as the target design. None of them is in the code yet, so they are
not drawn here. Nginx stands in front of the web apps when the platform runs in Docker; it is on the
[deployment diagram](05-deployment.md).

## Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Admin Portal | Web API | Every staff action, with the visitor's IP in `X-Forwarded-For` | JSON over HTTPS, JWT bearer |
| Public Site | Web API | Verification requests from the browser, same address | JSON over HTTPS |
| Web API | Database | Reads and writes in transactions | SQL via EF Core and Npgsql |
| Worker | Database | Reads the chain in a repeatable-read snapshot | SQL via EF Core and Npgsql |
| Web API, Worker | Email Service | Ledger alert | SMTP via MailKit |

**Evidence:** `CertVerify.sln`, `src/CertVerify.AdminPortal/Program.cs`, `web/next.config.ts`, `src/CertVerify.Api/Site/StaticSite.cs`, `src/CertVerify.Api/Program.cs`, `src/CertVerify.Worker/Program.cs`
