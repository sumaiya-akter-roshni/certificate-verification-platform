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
| Admin and public portals | Blazor |
| Mobile app | .NET MAUI, ZXing.Net.Maui |
| Auth | ASP.NET Core Identity, JWT, 2FA |
| Background jobs | Hangfire |
| Cache and rate limiting | Redis |
| File storage | MinIO / Azure Blob |
| Logging | Serilog, Seq |
| Tests | xUnit, Moq, FluentAssertions, Testcontainers, Playwright |
| Delivery | Docker, GitHub Actions, Nginx |

## Documents

| # | Document |
|---|---|
| — | [Original proposal (PDF)](Secure_Digital_Certificate_Verification_Platform_Proposal.pdf) |
| 00 | [Changes from the proposal](docs/00_Changes_From_Proposal.md) |
| 01 | [SRS and user stories](docs/01_SRS_and_User_Stories.docx) |
| 02 | [Database design (ERD)](docs/02_Database_Design_ERD.md) · [diagram](docs/02_ERD_Diagram.html) |
| 03 | [System architecture](docs/03_System_Architecture.md) · [diagrams](docs/03_Architecture_Diagrams.html) |
| 04 | [Wireframes](docs/04_Wireframes.html) |
| 05 | [API design](docs/05_API_Design.md) |
| 06 | [Development workflow, Definition of Done, testing](docs/06_Development_Workflow.md) |

The `.html` files open in any browser and work offline. Download them and open locally (GitHub shows HTML as source code).

## Status

Planning and design are done. Implementation has not started yet.

Work is tracked on the [project board](https://github.com/users/sumaiya-akter-roshni/projects/1): 27 user stories and 4 setup tasks, split into 6 sprints. Each user story is an [issue](../../issues) with the same number (US-06 is issue #6).
