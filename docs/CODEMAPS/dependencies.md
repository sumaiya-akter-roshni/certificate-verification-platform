<!-- Last updated: 2026-12-22, commit 46c0ed0 -->

# Dependencies codemap

## External services

| Service | Used for | Setting | If missing |
|---|---|---|---|
| SQL Server 2025 | all data | `ConnectionStrings:CertVerify` | the API does not start |
| SMTP server | email when the ledger check fails | `Email:*` | email is off, a warning is logged |

Nothing else: no cloud storage, cache, queue, outside login or payment. The signing key is a PEM in `Signing:PrivateKeyPem`, not in a key vault. The pages run on Vercel (`web/vercel.json`), and the API runs on Render ([ADR-0020](../adr/0020-api-on-render.md)).

## Packages that shape the code

| Package | Version | Project | For |
|---|---|---|---|
| `Microsoft.EntityFrameworkCore.SqlServer` | 10.0.16 | Infrastructure | database access |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | 10.0.16 | Infrastructure | accounts, lockout, 2FA |
| `Microsoft.IdentityModel.JsonWebTokens` | 8.19.2 | Infrastructure | login tokens |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.16 | Api | checks the access token |
| `Microsoft.AspNetCore.OpenApi` | 10.0.12 | Api | describes the API (`/openapi/v1.json`), with the comments in the code |
| `QuestPDF` | 2026.9.2 | Infrastructure | certificate PDF |
| `QRCoder` | 1.9.0 | Infrastructure | QR images |
| `ExcelDataReader` | 3.9.0 | Infrastructure | reads an uploaded .xlsx or .csv file. MIT. Its CSV rules are copied in `CsvShape`: check them again when it is updated |
| `MailKit` | 5.1.1 | Infrastructure | email |
| `AutoMapper` | 16.3.0 | Application | entity to DTO |
| `FluentValidation` | 12.2.0 | Application | input rules |
| `Swashbuckle.AspNetCore.SwaggerUI` | 11.0.1 | Api | the page `/swagger`; off on a server unless `Swagger:Enabled` is true |
| `next` | ^16.5.3 | web | the staff and public pages, built to static files |
| `react` | ^19.3.1 | web | page components |
| `tailwindcss` | ^4.3.5 | web | styles in `web/app/globals.css` |
| `qrcode.react` | ^4.2.0 | web | QR code for the authenticator app |
| `@playwright/test` | ^1.66.1 | web | browser tests |
| `Testcontainers.MsSql` | 4.17.0 | two test projects | real SQL Server in tests, needs Docker |
| `xunit` | 2.9.3 | all test projects | tests |
| `Bogus`, `ClosedXML`, `CsvHelper` | 35.6.5, 0.105.1, 34.1.0 | `tools/CertVerify.Tools.TestData` only | made-up students and the upload test files in `testdata/`. MIT, MIT, MS-PL or Apache-2.0. Not part of the API |

`Domain` and `Verification` use no package at all. Keep it that way: the mobile app will share `Verification`.

## Licences to watch

- **QuestPDF**: the Community licence is set in `Documents/CertificatePdf.cs`. English text uses its own font, Lato. Bangla text uses Noto Sans Bengali (SIL Open Font License), stored in `Documents/Fonts/`.
- **AutoMapper**: works without a key and logs a warning. A key goes into the environment variable `AUTOMAPPER_LICENSE_KEY`.
- Free use has conditions for both. See [document 14](../14_Solution_Research.md) before real use by the Board.

## Tools and images

- SDK 10.0.100 or a later 10.0 feature version (`global.json`), `dotnet-ef` 10.0.16 (`dotnet-tools.json`)
- `deploy/Dockerfile`: `node:24-alpine` builds the pages, `mcr.microsoft.com/dotnet/sdk:10.0` builds the API, `mcr.microsoft.com/dotnet/aspnet:10.0` runs it
- `deploy/docker-compose.yml`: `mcr.microsoft.com/mssql/server:2025-latest` (database and backup), `nginx:1.28-alpine`. `deploy/setup.yml`: `alpine:3.22`
- Node.js 24 for `web/` (`npm ci`, `npm run build`, `npm run typecheck`, `npm test`)

Which project references which: [architecture](architecture.md)
