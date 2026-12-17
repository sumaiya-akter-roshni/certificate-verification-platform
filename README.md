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

Read these on GitHub (click to open):

| # | Document |
|---|---|
| 00 | [Changes from the proposal](docs/00_Changes_From_Proposal.md) |
| 01 | [SRS and user stories](docs/01_SRS_and_User_Stories.md) |
| 02 | [Database design (ERD)](docs/02_Database_Design_ERD.md) |
| 03 | [System architecture](docs/03_System_Architecture.md) |
| 05 | [API design](docs/05_API_Design.md) |
| 06 | [Development workflow, Definition of Done, testing](docs/06_Development_Workflow.md) |

Download these and open them on your computer (GitHub cannot preview them):

| File | What it is |
|---|---|
| [SRS](docs/01_SRS_and_User_Stories.docx) (Word, download) | Formal version of document 01 |
| [ERD diagram](docs/02_ERD_Diagram.html) (HTML, download) | Document 02's diagram, opens offline in a browser |
| [Architecture diagrams](docs/03_Architecture_Diagrams.html) (HTML, download) | Document 03's diagrams, opens offline |
| [Wireframes](docs/04_Wireframes.html) (HTML, download) | Document 04: all 16 screens, opens offline |

To download: open the file on GitHub, then press the download button (↓) at the top right.

## Run locally

You need the .NET 10 SDK.

```bash
dotnet build CertVerify.sln
dotnet test CertVerify.sln
```

| Folder | Holds |
|---|---|
| `src/` | Domain, Application, Infrastructure, Verification, Api, Worker, AdminPortal, PublicPortal |
| `tests/` | One test project per layer, plus API integration tests |

The mobile app (`src/CertVerify.Mobile`) is added later; it needs the .NET MAUI workload.

## Status

Planning and design are done. Implementation has started with the solution structure.

Work is tracked on the [project board](https://github.com/users/sumaiya-akter-roshni/projects/1): 27 user stories and 4 setup tasks, split into 6 sprints. Each user story is an [issue](../../issues) with the same number (US-06 is issue #6).
