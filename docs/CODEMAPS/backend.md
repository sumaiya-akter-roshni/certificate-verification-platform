<!-- Last updated: 2026-12-23, commit efd5ad3 -->

# Backend codemap

ASP.NET Core minimal APIs, no controllers. Path of a call: endpoint (`Api`) -> handler (`Application`) -> interface (`Application`) -> class (`Infrastructure`).

## Request pipeline (`src/CertVerify.Api/Program.cs`)

security headers (`UseWebSecurity`) -> exception handler (not in Development) -> status code pages -> HTTPS redirect -> static pages -> rate limits -> authentication -> authorization -> endpoint

`setup-database` on the command line runs the migrations, creates the first accounts and stops, without starting the server.

## Routes (prefix `/api/v1` unless noted)

| Route | Who | Goes to |
|---|---|---|
| POST `/auth/invite/accept` | invited person, 10/min per IP | `AuthService` |
| POST `/auth/login`, `/auth/2fa`, `/auth/2fa/setup`, `/auth/2fa/enable` | anyone, 10/min per IP | `AuthService` |
| POST `/auth/refresh`, `/auth/logout` | refresh cookie, same site only, 60/min per IP | `AuthService` |
| GET `/me` | any login | `AuthService` |
| GET `/exams`, `/institutions` | any login | `MasterDataReader` |
| POST `/exams`, POST `/institutions`, PATCH `/institutions/{id}` | Super Admin | `ManageMasterDataHandler` |
| GET `/dashboard/summary` | any login | `GetDashboardHandler` |
| GET `/certificates`, `/certificates/{id}`, `/certificates/{id}/history` | any login | `CertificateReader`; history: `IAuditLogReader` |
| POST `/certificates` | Issuer | `CreateDraftHandler` |
| PUT, DELETE `/certificates/{id}` | Issuer, own draft | `UpdateDraftHandler`, `DeleteDraftHandler` |
| POST `/certificates/{id}/submit` | Issuer | `SubmitDraftHandler` |
| POST `/certificates/{id}/approve`, `/reject` | Approver, not own | `ApproveCertificateHandler`, `RejectCertificateHandler` |
| POST `/certificates/{id}/revoke` | Approver | `RevokeCertificateHandler` |
| GET `/certificates/{id}/qr.png`, `/certificate.pdf` | Issuer, Approver | `GetCertificateDocumentHandler` |
| GET `/audit-logs` | Auditor | `IAuditLogReader` |
| GET `/audit-logs.csv` | Auditor | `ExportAuditLogHandler` (writes the export to the audit log first) |
| GET `/ledger/health` | Auditor | `ILedgerChecks` |
| POST `/ledger/check` | Super Admin | `CheckLedgerHandler` |
| GET `/users`, POST `/users`, PATCH `/users/{id}`, POST `/users/{id}/invite` | Super Admin | `ManageStaffHandler` (`IStaffAccounts`) |
| GET `/bulk-uploads/template` | Issuer | `UploadTemplate` (the columns come from `UploadColumns` in Application) |
| POST `/bulk-uploads?fileName=` | Issuer; 2 files at once, 30 an hour per person (`UploadGate`) | `UploadFileHandler` -> `IUploadFileReader`, `BulkRowChecks`, `IBulkUploadRepository` |
| GET `/bulk-uploads`, `/bulk-uploads/{id}`, `/{id}/errors`, `/{id}/rows`, `/{id}/errors.csv` | Issuer | `IBulkUploadReader` |
| POST `/bulk-uploads/{id}/import` | Issuer, the uploader; `202` | `StartImportHandler` -> `IBulkUploadRepository`, then `IImportQueue` wakes `BulkImportWorker` |
| POST `/bulk-uploads/{id}/submit` | Issuer, the uploader | `SubmitUploadHandler` -> `IBulkUploadRepository.SubmitDraftsAsync` |
| GET `/bulk-uploads/batches`, `/bulk-uploads/{id}/approval` | Approver | `IBatchApprovalReader` (the files with waiting certificates; the newest approval of one) |
| POST `/bulk-uploads/{id}/approve` | Approver; `202` | `StartBatchApprovalHandler` -> `IBatchApprovalRepository`, then `IApprovalQueue` wakes `BatchApprovalWorker`, whose steps are `BatchApprovalStepHandler` -> `CertificateIssuer` |
| GET `/public/verify/{token}`, POST `/public/verify/number`, POST `/public/verify/search`, POST `/public/verify/qr` | anyone, 30/min per IP | `VerifyCertificateHandler` |
| GET `/public/ledger/head`, GET `/public/ledger/entries/{sequence}` | anyone, 30/min per IP | `LedgerEndpoints` (last healthy entry, one entry's hash) |
| GET `/.well-known/certificate-keys` (no prefix) | anyone, 30/min per IP | `IPublicKeys` (JWK Set) |
| GET `/health` (no prefix) | anyone | health checks, including the database |

Super Admin passes every role check. `/swagger` and `/openapi` exist in Development, and elsewhere only with `Swagger:Enabled`. The
rate limits are per visitor IP: login 10/min, public 30/min, refresh and logout 60/min, all together 600/min.

## Interfaces and classes

| Interface | Class in `src/CertVerify.Infrastructure/` |
|---|---|
| `ICertificateRepository`, `ICertificateReader`, `ICertificateNumbers`, `IIssuedRecordReader` | `Certificates/` |
| `ILedgerWriter`, `ILedgerChecks`, `ILedgerAlert` | `Ledger/` |
| `ISigningService`, `IPublicKeys` | `Signing/` |
| `IAuthService` | `Identity/AuthService.cs` |
| `IStaffAccounts` | `Identity/StaffAccounts.cs` |
| `IAuditLog`, `IAuditLogReader` | `Auditing/AuditLogWriter.cs`, `Auditing/AuditLogReader.cs` |
| `IMasterDataReader`, `IMasterDataRepository` | `MasterData/` |
| `IDashboardReader` | `Dashboard/DashboardReader.cs` |
| `IUnitOfWork` | `Persistence/EfUnitOfWork.cs` |
| `ICertificatePdf`, `IQrCodeImages` | `Documents/` |
| `IEmailSender` | `Email/SmtpEmailSender.cs` (only the ledger alert uses it) |
| `IVerificationLog` | `PublicVerify/VerificationLogWriter.cs` |
| `IUploadFileReader` | `BulkUploads/UploadFileReader.cs`, after `CsvShape` or `WorkbookParts` has checked the file |
| `IBulkUploadRepository`, `IBulkUploadReader` | `BulkUploads/BulkUploadRepository.cs` (rows, reasons and drafts by SQL bulk copy), `BulkUploads/BulkUploadReader.cs` |
| `IBatchApprovalRepository`, `IBatchApprovalReader` | `BulkUploads/BatchApprovalRepository.cs` (the run and the upload read with `UPDLOCK`), `BulkUploads/BatchApprovalReader.cs` |
| `IImportQueue`, `IApprovalQueue` | `Api/BulkUploads/UploadWorker.cs` (`ImportQueue` and `ApprovalQueue`, one instance each) |
| `ICurrentUser` | `Api/Services/HttpCurrentUser.cs` (the nightly check runs with no user) |

## Key files

- `src/CertVerify.Infrastructure/Identity/AuthService.cs` (login, 2FA, lockout, refresh)
- `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs` (the verification order)
- `src/CertVerify.Api/Certificates/CertificateEndpoints.cs` (drafts, approval, revocation, documents)
- `src/CertVerify.Application/BulkUploads/UploadColumns.cs` (the columns of an upload file, used by the template, the upload and the test data tool)
- `src/CertVerify.Application/BulkUploads/UploadFileHandler.cs` (an upload: read, check every row, save; its messages)
- `src/CertVerify.Infrastructure/BulkUploads/CsvShape.cs`, `WorkbookParts.cs` (the limits checked before ExcelDataReader reads a file, [ADR-0015](../adr/0015-check-uploads-without-keeping-the-file.md))
- `src/CertVerify.Application/BulkUploads/ImportBatchHandler.cs` (one batch of the import in one transaction) and `src/CertVerify.Api/BulkUploads/UploadWorker.cs` (the background service that runs the batches, [ADR-0016](../adr/0016-import-in-a-background-service-inside-the-api.md))
- `src/CertVerify.Application/Certificates/CertificateIssuer.cs` (numbers, signs and records one certificate; used by one approval and by each step of a batch approval) and `src/CertVerify.Application/BulkUploads/BatchApprovalStepHandler.cs` (one certificate of a batch approval in one transaction, [ADR-0017](../adr/0017-approve-a-batch-one-certificate-at-a-time.md))
- `src/CertVerify.Api/Setup/ApiAuthentication.cs` (role policies; roles read from the database per request)
- `src/CertVerify.Api/Documentation/` (the API description: the introduction, the examples, and what is added to the comments of the endpoints, [ADR-0021](../adr/0021-describe-the-api-in-the-code.md))
- `src/CertVerify.Api/Auth/ProblemType.cs` (every error code, with its status and its words)
- `src/CertVerify.Verification/CertificateJws.cs` (signature format)
- `src/CertVerify.Domain/Ledger/LedgerChainVerifier.cs` (the chain check)

Request and response details: Swagger or [openapi.json](../openapi.json). The rules behind them: [document 05](../05_API_Design.md).
