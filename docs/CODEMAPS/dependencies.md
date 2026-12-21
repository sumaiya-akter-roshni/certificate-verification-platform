<!-- Generated: 2026-12-21 | Files scanned: 27 | Token estimate: ~600 -->

# Dependencies codemap

## External services

| Service | Used for | Setting | If missing |
|---|---|---|---|
| SQL Server 2025 | all data | `ConnectionStrings:CertVerify` | the API does not start |
| SMTP server | email when the ledger check fails | `Email:*` | email is off, a warning is logged |

Nothing else: no cloud storage, cache, queue, outside login or payment. The signing key is a PEM in `Signing:PrivateKeyPem`, not in a key vault.

## Packages that shape the code

| Package | Version | Project | For |
|---|---|---|---|
| `Microsoft.EntityFrameworkCore.SqlServer` | 10.0.16 | Infrastructure | database access |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | 10.0.16 | Infrastructure | accounts, lockout, 2FA |
| `Microsoft.IdentityModel.JsonWebTokens` | 8.19.2 | Infrastructure | login tokens |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.16 | Api | checks the access token |
| `QuestPDF` | 2026.9.2 | Infrastructure | certificate PDF |
| `QRCoder` | 1.9.0 | Infrastructure | QR images |
| `qrcode.react` | see `web/package.json` | web | QR code for the authenticator app |
| `MailKit` | 5.1.1 | Infrastructure | email |
| `AutoMapper` | 16.3.0 | Application | entity to DTO |
| `FluentValidation` | 12.2.0 | Application | input rules |
| `Swashbuckle.AspNetCore.SwaggerUI` | 11.0.1 | Api | `/swagger` in Development |
| `Testcontainers.MsSql` | 4.17.0 | two test projects | real database in tests, needs Docker |
| `xunit` | 2.9.3 | all test projects | tests |

`Domain` and `Verification` use no package at all. Keep it that way: the mobile app will share `Verification`.

## Licences to watch

- **QuestPDF**: the Community licence is set in `Documents/CertificatePdf.cs`. English text uses its own font, Lato. Bangla text uses Noto Sans Bengali (SIL Open Font License), stored in `Documents/Fonts/`.
- **AutoMapper**: works without a key and logs a warning. A key goes into the environment variable `AUTOMAPPER_LICENSE_KEY`.
- Free use has conditions for both. See [document 14](../14_Solution_Research.md) before real use by the Board.

## Tools and images

- SDK 10.0.100 or a later 10.0 feature version (`global.json`), `dotnet-ef` 10.0.16 (`dotnet-tools.json`)
- `deploy/Dockerfile`: `dotnet/sdk:10.0` builds, `dotnet/aspnet:10.0` runs
- `deploy/docker-compose.yml`: `mcr.microsoft.com/mssql/server:2025-latest`, `nginx:1.28-alpine`. `deploy/setup.yml`: `alpine:3.22`
- Websites: Bootstrap 5.3.3, stored in the repository

Which project references which: [architecture](architecture.md)
