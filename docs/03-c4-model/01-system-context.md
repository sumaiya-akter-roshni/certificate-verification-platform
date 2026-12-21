# C4 Level 1: System Context, Certificate Verification Platform

Who uses the platform and which outside systems it needs. For everyone.

```mermaid
flowchart TB
    issuer(["<b>Issuer</b><br/>[Person]<br/>Board staff who create drafts"])
    approver(["<b>Approver</b><br/>[Person]<br/>Board staff who check, issue and revoke"])
    auditor(["<b>Auditor</b><br/>[Person]<br/>Reads the audit log and ledger health"])
    admin(["<b>Super Admin</b><br/>[Person]<br/>Board IT officer"])
    verifier(["<b>Verifier</b><br/>[Person]<br/>Employer, university or anyone"])
    platform["<b>Certificate Verification Platform</b><br/>[Software System]<br/>Issues signed certificates and verifies them"]
    mail["<b>Email Service</b><br/>[External System]<br/>SMTP server that delivers alerts"]

    issuer -->|"Creates and submits drafts using<br/>[HTTPS]"| platform
    approver -->|"Approves, rejects or revokes using<br/>[HTTPS]"| platform
    auditor -->|"Reads the audit log using<br/>[HTTPS]"| platform
    admin -->|"Manages accounts and checks the ledger using<br/>[HTTPS]"| platform
    verifier -->|"Verifies a certificate using<br/>[HTTPS]"| platform
    platform -->|"Sends ledger alerts using<br/>[SMTP with TLS]"| mail

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class issuer,approver,auditor,admin,verifier c4person
    class platform c4system
    class mail c4external
```

## Elements

| Element | Type | Technology | Responsibility |
|---------|------|------------|----------------|
| Issuer | Person | Browser | Creates, edits, submits drafts; downloads the QR and PDF |
| Approver | Person | Browser | Approves or rejects drafts made by someone else; revokes issued certificates |
| Auditor | Person | Browser | Reads the audit log, exports it, and reads ledger health |
| Super Admin | Person | Browser | Has every staff permission; manages staff accounts, exams and institutes; runs the ledger check |
| Verifier | Person | Browser | Checks a certificate without logging in |
| Certificate Verification Platform | Software System | ASP.NET Core 10, Next.js, SQL Server 2025 | Issues signed certificates and verifies them |
| Email Service | External System | SMTP | Delivers ledger alerts to active Super Admins |

The certificate holder (student) does not use the system. The holder receives the digital
certificate and passes the QR or link to a Verifier.

## Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Issuer, Approver, Auditor, Super Admin | Certificate Verification Platform | Staff work after password and 2FA login | HTTPS |
| Verifier | Certificate Verification Platform | Opens a QR link, or enters a number or exam details | HTTPS |
| Certificate Verification Platform | Email Service | Alert when the ledger check fails | SMTP with TLS |

**Evidence:** `src/CertVerify.Domain/Users/StaffRoles.cs`, `src/CertVerify.Infrastructure/Email/SmtpEmailSender.cs`, `src/CertVerify.Api/PublicVerify/PublicVerifyEndpoints.cs`
