<!-- Generated: 2026-12-21 | Files scanned: 142 | Token estimate: ~800 -->

# Backend codemap

ASP.NET Core minimal APIs, no controllers. Path of a call: endpoint (`Api`) -> handler (`Application`) -> interface (`Application`) -> class (`Infrastructure`).

## Request pipeline (`src/CertVerify.Api/Program.cs`)

security headers -> exception handler -> status code pages -> HTTPS redirect -> rate limits -> authentication -> authorization -> endpoint

## Routes (prefix `/api/v1`)

| Route | Who | Goes to |
|---|---|---|
| POST `/auth/login`, `/auth/2fa`, `/auth/2fa/setup`, `/auth/2fa/enable` | anyone, 10/min per IP | `AuthService` |
| POST `/auth/refresh`, `/auth/logout` | refresh cookie | `AuthService` |
| GET `/me` | any login | `AuthService` |
| GET `/exams`, `/institutions` | any login | `MasterDataReader` |
| GET `/certificates`, `/certificates/{id}` | any login | `CertificateReader` |
| POST `/certificates` | Issuer | `CreateDraftHandler` |
| PUT, DELETE `/certificates/{id}` | Issuer, own draft | `UpdateDraftHandler`, `DeleteDraftHandler` |
| POST `/certificates/{id}/submit` | Issuer | `SubmitDraftHandler` |
| POST `/certificates/{id}/approve`, `/reject` | Approver, not own | `ApproveCertificateHandler`, `RejectCertificateHandler` |
| GET `/certificates/{id}/qr.png`, `/certificate.pdf` | Issuer, Approver | `GetCertificateDocumentHandler` |
| GET `/ledger/health` | Auditor | `LedgerChecks` |
| POST `/ledger/check` | Super Admin | `CheckLedgerHandler` |
| GET `/public/verify/{token}`, GET `/public/verify?certificateNo=`, POST `/public/verify/search`, POST `/public/verify/qr` | anyone, 30/min per IP | `VerifyCertificateHandler` |

Super Admin passes every role check. `/health` (no prefix) does not test the database. `/swagger` exists in Development only.

## Interfaces and classes

| Interface | Class in `src/CertVerify.Infrastructure/` |
|---|---|
| `ICertificateRepository`, `ICertificateReader`, `ICertificateNumbers`, `IIssuedRecordReader` | `Certificates/` |
| `ILedgerWriter`, `ILedgerChecks`, `ILedgerAlert` | `Ledger/` |
| `ISigningService`, `IPublicKeys` | `Signing/` |
| `IAuthService` | `Identity/AuthService.cs` |
| `IAuditLog` | `Auditing/AuditLogWriter.cs` (its `WriteAsync` saves the whole change) |
| `IUnitOfWork` | `Persistence/EfUnitOfWork.cs` |
| `IQrCodeImages`, `ICertificatePdf` | `Documents/` |
| `IEmailSender`, `IMasterDataReader`, `IVerificationLog` | `Email/`, `MasterData/`, `PublicVerify/` |
| `ICurrentUser` | `Api/Services/HttpCurrentUser.cs`, `Worker/SystemUser.cs` |

## Key files

- `src/CertVerify.Infrastructure/Identity/AuthService.cs` (login, 2FA, refresh, 286 lines)
- `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs` (232 lines)
- `src/CertVerify.Api/Certificates/CertificateEndpoints.cs` (223 lines)
- `src/CertVerify.Verification/CertificateJws.cs` (signature format, 117 lines)
- `src/CertVerify.Domain/Ledger/LedgerChainVerifier.cs` (86 lines)

Request and response details: [document 05](../05_API_Design.md). It also describes endpoints that are not built yet; the table above has only those that exist.
