# C4 Level 2: Container, Certificate Verification Platform

The parts that run separately and how they talk. For developers and operators.

```mermaid
flowchart TB
    staff(["<b>Board staff</b><br/>[Person]<br/>Issuer, Approver, Auditor, Super Admin"])
    verifier(["<b>Verifier</b><br/>[Person]"])
    subgraph boundary ["Certificate Verification Platform [Software System]"]
        site["<b>Staff and Public Site</b><br/>[Container: Next.js 16 static files, run in the browser]<br/>Staff screens, and verification without login"]
        api["<b>Web API</b><br/>[Container: ASP.NET Core 10]<br/>All business rules, signing, verification, the nightly ledger check, and the page files"]
        db[("<b>Database</b><br/>[Container: SQL Server 2025]<br/>Certificates, ledger, staff accounts, logs")]
    end
    mail["<b>Email Service</b><br/>[External System]"]

    staff -->|"Uses<br/>[HTTPS]"| site
    verifier -->|"Uses<br/>[HTTPS]"| site
    site -->|"Calls with a bearer token, or public calls<br/>[JSON over HTTPS]"| api
    api -.->|"Sends the page files<br/>[HTTPS]"| site
    api -->|"Reads and writes<br/>[SQL via EF Core]"| db
    api -->|"Ledger alerts from the nightly check and Check now<br/>[SMTP]"| mail

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class staff,verifier c4person
    class site,api,db c4container
    class mail c4external
    style boundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

## Elements

| Element | Type | Technology | Responsibility |
|---------|------|------------|----------------|
| Staff and Public Site | Container | Next.js 16, TypeScript, Tailwind CSS; static files | Staff screens and verification pages. They run in the browser and call the API. The staff access token stays in memory |
| Web API | Container | ASP.NET Core 10 minimal APIs, with a background service | Rules, roles, signing, ledger writes, verification, PDF and QR. Sends the page files. Runs the ledger check at 02:00 Dhaka time |
| Database | Container | SQL Server 2025, through EF Core 10 | All data, plus a trigger for issued certificates and SQL Server ledger tables that cannot be changed |
| Email Service | External System | SMTP | Delivers alerts |

Redis, MinIO, Hangfire, Seq and Azure Key Vault appear in
`docs/03_System_Architecture.md` as the target design. A .NET MAUI app was planned too; the scan page of the
website replaced it ([ADR-0019](../adr/0019-scan-page-instead-of-a-phone-app.md)). None of them is in the code yet, so they are
not drawn here. Nginx stands in front of the Web API when the platform runs in Docker; it is on the
[deployment diagram](05-deployment.md).

## Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Staff and Public Site | Web API | Staff calls with a bearer token; public checks without login | JSON over HTTPS |
| Web API | Staff and Public Site | Sends the page files, one page for each address | HTTPS |
| Web API | Database | Reads and writes in transactions | SQL via EF Core and SQL Server |
| Web API (nightly check) | Database | Reads the chain in a snapshot and saves the result | SQL via EF Core |
| Web API | Email Service | Ledger alert | SMTP via MailKit |

**Evidence:** `CertVerify.sln`, `web/next.config.ts`, `src/CertVerify.Api/Site/StaticSite.cs`, `src/CertVerify.Api/Program.cs`, `src/CertVerify.Api/Ledger/DailyLedgerCheck.cs`, `deploy/docker-compose.yml`
