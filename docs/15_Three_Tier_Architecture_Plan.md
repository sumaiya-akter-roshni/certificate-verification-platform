# 3-Tier Architecture Plan

**Project:** Secure Digital Certificate Verification Platform
**Document:** 15 — Target architecture: Next.js, ASP.NET Core API and SQL Server, without a blockchain
**Based on:** original project proposal (version 1.0), [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md), [03_System_Architecture.md](03_System_Architecture.md), [14_Solution_Research.md](14_Solution_Research.md)
**Status:** Phase 3 (Next.js) is done: the pages are in `web/`, and the Blazor projects are deleted. The other phases are proposed. "Today" and "replaces" below mean the system before phase 3.

---

## 1. Summary

The platform gets three parts: **Next.js** pages that run in the browser, one **ASP.NET Core 10 API** that holds all rules, and a **SQL Server 2025** database. The course demo runs on MonsterASP.NET's free plan.

Most of the project stays as it is: the certificate rules, the signing code, the login and the addresses of the API. New are the pages and the database code.

```mermaid
flowchart TB
    subgraph t1["Tier 1: Presentation"]
        direction LR
        web["<b>Next.js pages</b> (new)<br/>public site and staff site,<br/>run in the browser"]
        api["<b>Api</b><br/>endpoints, login, roles,<br/>request limits"]
        web -- "HTTPS, JSON" --> api
    end

    subgraph t2["Tier 2: Business Logic"]
        direction LR
        app["<b>Application</b><br/>one handler for each use case"]
        domain["<b>Domain, Verification</b><br/>models, ledger rules,<br/>signature"]
        app -- "uses" --> domain
    end

    subgraph t3["Tier 3: Data Access"]
        infra["<b>Infrastructure</b><br/>EF Core, ledger, signing key,<br/>PDF, QR code, email"]
    end

    db[("SQL Server 2025 (new)")]

    t1 -- "the API calls a handler" --> t2
    t2 -- "a handler calls an interface" --> t3
    t3 -- "SQL" --> db
```

### Before the team starts

1. **Ask the course teacher about Next.js.** The [requirements](01_SRS_and_User_Stories.md) (section 2.4) name ".NET 10 and C#" as a course requirement, and Next.js is TypeScript. If the answer is no, keep Blazor; section 11 says how.
2. **SQL Server is a choice, not a need.** The free plan also offers PostgreSQL 18. Staying with PostgreSQL would save phase 1.
3. **The free plan is only for a demo** with made-up students. Its [terms](https://www.monsterasp.net/Terms/) forbid production use and real personal data.
4. **Decide before more Blazor pages are built.** The open pull requests [#53] and [#54] add a layout, error pages, a landing page and "How it works" in Blazor. With this plan, they are built again in phase 3.

---

## 2. The three tiers

### 2.1 In the code

| Tier | Where | Its job | It never |
|---|---|---|---|
| 1. Presentation | `web/` (new) and `src/CertVerify.Api` | Shows pages, receives requests, checks the login and the role | decides a business rule, or reads a table |
| 2. Business Logic | `src/CertVerify.Application`, `src/CertVerify.Domain`, `src/CertVerify.Verification` | Checks fields, applies the rules, signs | knows about HTTP, SQL or EF Core |
| 3. Data Access | `src/CertVerify.Infrastructure` | Reads and writes SQL Server. Also email, PDF and QR code | decides who may do what with a certificate |

These are the same tiers as in [document 03, section 4.1](03_System_Architecture.md#41-the-same-code-as-a-3-tier-architecture). The list of projects changes only in tier 1: `web/` replaces `AdminPortal` and `PublicPortal`. `LayerDependencyTests` keeps checking the C# projects.

### 2.2 When it runs

| Where | What runs there |
|---|---|
| Browser | The pages: HTML, CSS and JavaScript made by Next.js |
| Web server | One program, `CertVerify.Api`. It sends the page files, answers the API calls and runs the nightly ledger check |
| Database server | SQL Server 2025 |

The browser never reaches the database. Only the web server knows the database password.

### 2.3 Today and target

| Part | Today | Target |
|---|---|---|
| Websites | Two Blazor programs | One Next.js app, made into static files |
| API | `CertVerify.Api` | The same addresses, and it also serves the page files |
| Rules and signing | `Application`, `Domain`, `Verification` | The same, plus a comparison with the ledger in every check |
| Database | PostgreSQL 16 | SQL Server 2025, with append-only ledger tables |
| Nightly check | Its own program, `Worker` | Runs inside the API |
| Outside copy of the ledger's end | None | One copy every night, in the GitHub repository |
| Hosting | Docker Compose with Nginx | MonsterASP.NET for the demo; Docker stays for a real installation |
| Mobile app | Planned: .NET MAUI | The same, as the last part |

The reasons for each change are in the [decision records](adr/README.md) 0009 to 0012.

---

## 3. Tier 1: the Next.js pages

### 3.1 Pages

| Page | Address | Replaces |
|---|---|---|
| Check a certificate | `/` | `PublicPortal`: `Home.razor` |
| Result of a QR link | `/v/{token}` | `PublicPortal`: `VerifyResultPage.razor` |
| Staff login with 2FA | `/staff/login/` | `AdminPortal`: `Login.razor` |
| Dashboard | `/staff/` | `AdminPortal`: `Home.razor` |
| Certificates | `/staff/certificates/` | `AdminPortal`: `CertificateList.razor` |
| New draft | `/staff/certificates/new/` | `AdminPortal`: `NewDraft.razor` |
| One certificate | `/staff/certificate/?id={id}` | `AdminPortal`: `CertificateDetail.razor` |
| Approval queue | `/staff/approvals/` | `AdminPortal`: `ApprovalQueue.razor` |

Static files cannot have one page for each certificate, so the certificate page reads the ID from `?id=`. The address `/v/{token}` must stay as it is, because it is printed in every QR code. The API sends the same file for every token (section 4).

Pull request [#54] makes `/` a landing page, moves the check to `/verify` and adds `/how-it-works`. If it is merged first, the Next.js app takes over these addresses.

### 3.2 Folder

```text
web/
├── app/
│   ├── layout.tsx                 fonts, colours, "Demo" banner
│   ├── page.tsx                   check a certificate
│   ├── v/page.tsx                 result of a QR link
│   └── staff/
│       ├── layout.tsx             asks for the login, menu by role
│       ├── page.tsx               dashboard
│       ├── login/page.tsx
│       ├── approvals/page.tsx
│       ├── certificate/page.tsx   one certificate
│       └── certificates/
│           ├── page.tsx           list
│           └── new/page.tsx
├── components/                    result, certificate form, table
├── lib/
│   ├── api.ts                     every call to the API
│   ├── session.ts                 access token and silent renewal
│   └── text.ts                    all texts, so Bangla can be added
├── next.config.ts
└── package.json
```

### 3.3 `next.config.ts`

Tried with Next.js 16.5: the build makes static files, and `next dev` passes the API calls to a local API.

```ts
import type { NextConfig } from 'next';

const api = process.env.API_URL ?? 'http://localhost:5283';
const shared: NextConfig = { trailingSlash: true, images: { unoptimized: true } };

const config: NextConfig = process.env.NODE_ENV === 'development'
  ? {
      ...shared,
      skipTrailingSlashRedirect: true,
      rewrites: async () => [
        { source: '/api/:path*', destination: `${api}/api/:path*` },
        { source: '/v/:token', destination: '/v/' },
      ],
    }
  : { ...shared, output: 'export' };

export default config;
```

For development, start the API with `dotnet run --project src/CertVerify.Api --launch-profile http`, and the pages with `npx next dev` in `web/`.

### 3.4 Rules for the pages

1. **Pages decide nothing.** They hide a button to be helpful; the API checks every call.
2. **The access token lives in memory only,** never in `localStorage`. After a reload, `POST /api/v1/auth/refresh` gives a new one.
3. **Only one renewal at a time.** A refresh token works once. In a test, four tabs that renewed together were signed out in the second round. With one browser lock for all tabs, 25 of 25 rounds worked. The lock needs HTTPS, or `localhost`:

   ```ts
   navigator.locks.request('refresh', () => fetch('/api/v1/auth/refresh', { method: 'POST' }));
   ```

4. **The page behind a QR link sends the whole link,** with the signed part after the `#`, to `POST /api/v1/public/verify/qr`. Without that part it calls `GET /api/v1/public/verify/{token}`.
5. **Only static features.** No server actions, no redirects or headers from Next.js ([full list](https://nextjs.org/docs/app/guides/static-exports)).
6. **Results use colour, icon and text** together, and every page works from 360 px width (NFR-USE-01, 02).

---

## 4. Tiers 1 and 2: changes in the API

Existing addresses and answers stay the same, so the Postman collection and most API tests stay valid.

| Change | Why | Where |
|---|---|---|
| Serve the page files, and one file for every `/v/{token}` | One website for everything | `src/CertVerify.Api/Program.cs` |
| Content policy for each page | A static page cannot carry a nonce. At the start, the API reads the pages and allows each inline script by its hash | New class in `src/CertVerify.Api/` |
| Run the nightly check inside the API | The free plan runs only one program | Move `DailyLedgerCheck` from `src/CertVerify.Worker/` |
| `/health` also asks the database | Today it says `Healthy` when the database is down (NFR-REL-03) | `src/CertVerify.Api/Program.cs` |
| Compare with the ledger in every public check | The requirements ask for it (section 5.2, rule 2). Today only the nightly check does it. An owner of the database who switches the trigger off can set a revoked certificate back to Issued, and it shows Authentic until the night | `VerifyCertificateHandler.cs`, `IssuedRecordReader.cs` |
| Trust only keys that are named outside the database | Today the trusted public keys are only a table. In a trial, a forged key, certificate and ledger row, added with the website's own database rights, gave **Authentic**. With this change the answer was **Tampered** | `PublicKeys.cs`. The API trusts its own key, and older keys named in a new setting, `Signing:TrustedFingerprints` |
| Check where `refresh` and `logout` come from | On the free host, strangers have addresses next to ours (section 7) | `AuthEndpoints.cs`, `RefreshCookie.cs` |
| Publish the end of the ledger | So a copy can be kept outside the database ([ADR-0012](adr/0012-publish-ledger-head.md)) | New: `GET /api/v1/public/ledger/head` and `GET /api/v1/public/ledger/entries/{sequence}` |
| Set the request limit for IIS too | Inside IIS, the limit of 1 MB in `Program.cs` has no effect | `src/CertVerify.Api/Program.cs`, section 8.4 |

`GET /public/ledger/head` answers with the last **healthy** check:

```json
{ "checkedAt": "2026-12-21T20:00:04Z", "sequence": 128, "entryHash": "936972f0…" }
```

`GET /public/ledger/entries/120` answers with the hash of that one row. Both hold no personal data.

---

## 5. Main flows

Create, approve and sign stays as in [document 03, section 6.1](03_System_Architecture.md#61-create-approve-and-sign-a-certificate). These three flows change.

### 5.1 Check a certificate through its QR code

```mermaid
sequenceDiagram
    autonumber
    actor V as Verifier
    participant B as Browser (Next.js page)
    participant A as API
    participant D as SQL Server

    V->>B: Scans the QR code, the phone opens /v/{token}#35;{signed data}
    B->>A: GET /v/{token}
    A-->>B: Page file (the browser keeps the part after #35; for itself)
    B->>A: POST /api/v1/public/verify/qr (the whole link)
    A->>A: Signature of the QR data correct?
    A->>D: Certificate, revocation and ledger rows
    A->>A: Same data as signed? Same as in the ledger?
    A->>D: Save the check (time, result, hashed address)
    A-->>B: Authentic, Revoked, Tampered or Invalid
    B-->>V: Result in colour, icon and text
```

### 5.2 Staff login in the browser

```mermaid
sequenceDiagram
    autonumber
    actor S as Staff
    participant B as Browser (Next.js page)
    participant A as API

    S->>B: Email and password
    B->>A: POST /api/v1/auth/login
    A-->>B: Challenge token (5 minutes)
    S->>B: 6-digit code
    B->>A: POST /api/v1/auth/2fa
    A-->>B: Access token (15 minutes) and refresh cookie (7 days)
    Note over B: Token: in memory.<br/>Cookie: scripts cannot read it.
    B->>A: GET /api/v1/certificates with the access token
    A-->>B: List
    Note over B,A: After 15 minutes or a reload
    B->>A: POST /api/v1/auth/refresh (one tab at a time)
    A-->>B: New access token and new cookie
```

### 5.3 Every night

```mermaid
sequenceDiagram
    autonumber
    participant G as GitHub Action
    participant A as API
    participant D as SQL Server

    Note over A: 02:00 in Dhaka. The site may be asleep.
    G->>A: 02:30: GET /api/v1/public/ledger/head
    Note over A: Wakes up and sees that tonight's check is missing
    A->>D: Reads the whole ledger
    A->>D: Saves the result
    A-->>G: Time, last number, hash
    G->>G: Not from tonight? Ask again after a minute
    G->>A: GET /api/v1/public/ledger/entries/{number saved last night}
    A-->>G: Hash
    G->>G: Same as in the saved copy? If not, the workflow fails
    G->>G: Saves tonight's number and hash
```

If the ledger is broken, the API also sends the email alarm that exists today.

---

## 6. Tier 3: from PostgreSQL to SQL Server

This part was tried on a copy of the code. 16 source files changed, 11 of them in `src/CertVerify.Infrastructure`. 141 API tests passed, which is all except the 8 for PostgreSQL backups. 40 certificates that were approved at the same moment got the numbers 1 to 40, without a gap or a double.

### 6.1 What replaces what

| Today (PostgreSQL) | Target (SQL Server) | File |
|---|---|---|
| `Npgsql.EntityFrameworkCore.PostgreSQL`, `UseNpgsql` | `Microsoft.EntityFrameworkCore.SqlServer`, `UseSqlServer` | Project file, `DependencyInjection.cs`, `DesignTimeDbContextFactory.cs` |
| Trigger for rule R5, written in `plpgsql` | `AFTER UPDATE, DELETE` trigger. It compares text as bytes, because SQL Server says that "Rahim" and "RAHIM" are equal | `DatabaseScripts.cs` |
| Triggers that keep the ledger append-only (R6) | Append-only ledger tables (6.2) | `DatabaseScripts.cs`, first migration |
| `pg_advisory_xact_lock` for the next ledger row | `sp_getapplock`. Its return value must be checked | `LedgerWriter.cs` |
| `INSERT … ON CONFLICT … RETURNING` for the certificate number | `MERGE … WITH (HOLDLOCK) … OUTPUT` | `CertificateNumbers.cs` |
| Error code 23505 for a double value | Error numbers 2601 and 2627 | `SaveChangesExtensions.cs` |
| `RepeatableRead` for the nightly check | `Snapshot`, switched on for the database | `LedgerChecks.cs`, own migration |
| `ILike` for search | `Like`; the sign `[` must be escaped too | `MasterDataReader.cs` |
| `xmin` as row version (`uint`) | `rowversion` (`ulong`) | `CertificateConfiguration.cs`, and five files that pass the version on |
| `jsonb`, `inet` | Text columns | `OperationsConfiguration.cs` |
| Token compared exactly | Column with a binary collation. Without it, `aB3…` and `Ab3…` would be the same token | `CertificateConfiguration.cs` |

All rules R1 to R8 of [document 02](02_Database_Design_ERD.md) stay in the database.

EF Core must be told about the trigger (`HasTrigger`), or saving fails. The tests get a SQL Server container instead of PostgreSQL. Backup and restore change from the scripts in `deploy/database/` to an export with `sqlpackage` ([Runbook, section 8](RUNBOOK.md#8-planned-monsteraspnet)). In Docker, the image is `mcr.microsoft.com/mssql/server:2025-latest`, which needs 2 GB of memory. It starts the Developer edition, which is not allowed in production; set `MSSQL_PID=Express` there.

### 6.2 The ledger tables

`LedgerEntries` and `LedgerChecks` are created with `WITH (LEDGER = ON (APPEND_ONLY = ON))`. `AuditLogs` becomes the third one, because nothing protects its rows today; the API worked with it in a trial. EF Core has no command for this, so the migration contains the SQL. A ledger table can never become a normal table again.

| Attack | What happens |
|---|---|
| Change or delete a row, also as administrator | Refused by SQL Server |
| Change an issued certificate, or set Revoked back to Issued | Refused by the trigger. If the owner switches it off, the public check still finds the change: Tampered |
| Add a forged key, certificate and ledger row | Today: Authentic. With section 4: Tampered, because the key is not named outside the database |
| Drop the ledger table and make a new one with other rows | Possible for the owner of the database. The outside copy finds it the next night, if a row that was already saved outside has changed |
| Rewrite rows that are newer than the last outside copy | Not found. The nightly copy keeps this time short |

### 6.3 Space

Measured with indexes: one certificate 1.2 KB, one ledger row 0.4 KB, one audit row 0.6 KB, one public check 0.2 KB. So 10,000 certificates with 100,000 checks need about 51 MB of the 1 GB. Old rows of `VerificationLogs` can be deleted after 12 months; ledger and audit rows are kept.

---

## 7. Security

What document 03 says about signing, roles, 2FA and public data stays. These points are new:

| Topic | What changes | Answer |
|---|---|---|
| Staff endpoints | Today Nginx opens only `/api/v1/public/` to the internet. Now every endpoint can be reached | Login, 2FA, roles and limits are already checked by the API. Go through the [security checklist](09_Security_Checklist.md) again before phase 4 ends |
| Login in the browser | Today the tokens stay on the server | Access token in memory, 15 minutes. Refresh cookie: `HttpOnly`, `Secure`, `SameSite=Strict`, only sent to `/api/v1/auth` |
| Forged requests (CSRF) | Forms no longer use an anti-forgery token | Every call needs the access token in a header, which another website cannot add. Only `refresh` and `logout` work with the cookie alone, see the next row |
| Neighbours on the same host | Addresses like `other.runasp.net` belong to strangers. `runasp.net` is not on the [public suffix list](https://publicsuffix.org/list/public_suffix_list.dat), so a browser counts them as the same site, and `SameSite=Strict` does not stop them | `refresh` and `logout` accept only requests whose `Origin` is our own address. The cookie gets a name that starts with `__Host-`, which a neighbour cannot set |
| Injected scripts (XSS) | Pages are static | The content policy allows only our own files and known inline scripts. In a test, Chrome blocked an injected script |
| Signing key | It is an environment variable at a shared hosting company | Make a key only for the demo. **The Board's real key must never be put there.** A real installation uses a key vault behind `ISigningService` |
| Database password | The website needs it | A second database user with "Read+Write" only. The owner's password stays with the person who updates the tables |
| Visitor's address | The request limits count by address | The hosting may put a proxy in front. Check the address that the API sees; if needed, set `ReverseProxy:KnownNetworks` |
| Camera | `Permissions-Policy` blocks it | Allow it only when a scanner is built into the website (FR-VER-05) |

---

## 8. Hosting on MonsterASP.NET

Nothing in this section was tried on the host itself. The same program was tried inside IIS Express on Windows.

### 8.1 Limits of the free plan

| Limit | Answer |
|---|---|
| Demo only, no real personal data | Made-up students, and a "Demo" banner on every page |
| [One website, one database with 1 GB](https://www.monsterasp.net/ASP.NET-Freehosting/) | Pages, API and nightly check are one program |
| [256 MB of memory](https://help.monsterasp.net/websites/configuration/memory-limit); above it the program restarts | The trial used 95 to 123 MB, with the garbage collector for small programs (8.4) |
| HTTPS only after a support ticket | First step. Without it, passwords travel unprotected and the browser does not keep the login cookie |
| [Sleeps after 3 hours](https://help.monsterasp.net/websites/configuration/always-running) without visitors | The GitHub Action wakes it every night. The first visitor waits for the start; 2 to 12 seconds in the trial |
| [No scheduled tasks](https://help.monsterasp.net/websites/configuration/scheduled-tasks) | The check runs inside the API, and at the next start if a night was missed |
| No backups | Export by hand, once a week and before every update |
| [Upper and lower case are equal](https://help.monsterasp.net/databases/mssql/create-database) in the database | Token column with a binary collation |
| May be changed or stopped at any time | Everything needed for a new start is in the repository and in the last export |

### 8.2 First set-up

1. Create the free website and the SQL Server 2025 database in the control panel.
2. Write the support ticket for HTTPS. Do not wait with the next steps.
3. Create a second database user with ["Read+Write"](https://help.monsterasp.net/databases/mssql/users).
4. Switch on [remote access](https://help.monsterasp.net/databases/mssql/remote-access) for the owner of the database.
5. Make the tables from your own computer, with the owner's connection string: the command `setup-database` of `CertVerify.Api` does it. It also makes the first accounts, from `Seed__AdminEmail` and `Seed__AdminPassword`. With `Seed__DemoPassword` it adds a demo Issuer, Approver and Auditor.
6. Enter the settings as [environment variables](https://help.monsterasp.net/websites/configuration/environment-variables) (8.3).
7. Publish (8.4) and open the site.
8. Issue one certificate, scan its QR code with a phone, and run the Postman collection.

Tried on SQL Server 2025 on a local computer: the set-up needs only the rights of the database owner, and the site then works with read and write rights.

### 8.3 Settings

| Variable | Value |
|---|---|
| `ConnectionStrings__CertVerify` | The second database user, not the owner |
| `Jwt__SigningKey` | New random text, at least 32 bytes |
| `Signing__PrivateKeyPem`, `Signing__Kid` | A P-256 key made for the demo, and its name |
| `Verification__PublicBaseUrl` | The address of the site. It is printed in every QR code, so it must be final before the first certificate |
| `Verification__IpHashKey` | New random text |
| `Email__Host` and the other `Email__…` | An outside mail server, for the ledger alarm |

All settings are explained in [Contributing, section 4](CONTRIBUTING.md#4-settings).

### 8.4 Publish

In Git Bash:

```bash
cd web && npm ci && npx next build && cd ..
dotnet publish src/CertVerify.Api -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=true -p:ServerGarbageCollection=false -o publish
cp -r web/out/. publish/wwwroot/
```

Then upload the folder `publish` (65 MB in the trial). `PublishReadyToRun` makes the start faster, `ServerGarbageCollection=false` keeps the memory small. Three details for IIS, tried in IIS Express:

- **Request limit.** Add this line in `Program.cs`, next to the limit for Kestrel. Without it, IIS accepted a request of 2 MB. An endpoint for files can still set its own, higher limit.

  ```csharp
  builder.Services.Configure<IISServerOptions>(iis => iis.MaxRequestBodySize = MaxRequestBytes);
  ```

- **Server names.** IIS adds the headers `Server` and `X-Powered-By`. This part of `web.config`, inside `<system.webServer>`, removes them:

  ```xml
  <security>
    <requestFiltering removeServerHeader="true" />
  </security>
  <httpProtocol>
    <customHeaders>
      <remove name="X-Powered-By" />
    </customHeaders>
  </httpProtocol>
  ```

- **`PUT` and `DELETE`** reached the API in IIS Express. Some servers block them, so test "edit draft" and "delete draft" on the host.

---

## 9. Phases

Each phase ends with a working `main`. Every point becomes a normal pull request ([document 06](06_Development_Workflow.md)).

### Phase 1: SQL Server

- Start with the automatic build ([#30]), so every later change is tested.
- Change the database code (section 6), make a new first migration, move the tests to SQL Server.
- Decide what the ledger hash covers (section 12, point 5). After real data exists, it cannot be changed.
- Protect the audit log like the ledger (section 12, point 6).
- Change the Docker files and the backup guide.

**Done when** all tests pass on SQL Server, a change of a ledger row is refused for the administrator too, and the Docker set-up starts.

### Phase 2: the API is ready for one website

- All changes of section 4.
- Repair the PDF for names in Bangla (section 12, point 4): put a free Bangla font into the program. Tried with [Noto Sans Bengali](https://github.com/notofonts/bengali), and the names were printed correctly.

**Done when** `/health` fails while the database is stopped, a changed status and a forged key both show Tampered at once, a certificate with a Bangla name gives a PDF, and the API shows a test page with the right content policy.

### Phase 3: Next.js

- Make `web/` and the 8 pages of section 3. Add no new features here. Add `web/.next/` and `web/out/` to `.gitignore`.
- Add browser tests with Playwright: log in, create, approve, check; a changed QR code shows Tampered.
- Then delete `AdminPortal`, `PublicPortal` and `CertVerify.Portals.Tests` in one pull request.

**Done when** the browser tests pass, the pages work in Chrome, Edge, Firefox and Safari from 360 px width, and the browser reports nothing blocked by the content policy.

### Phase 4: MonsterASP.NET

- Section 8, and the GitHub Action of section 5.3.

**Done when** the teacher can open the site, staff can log in over HTTPS, a phone shows Authentic for a scanned code, the Postman collection passes, and the first outside copy is saved.

### Phase 5: remaining features, only in Next.js

| Order | Feature | Issues |
|---|---|---|
| 1 | Revoke, and show Revoked. Without it, a wrong certificate cannot be stopped | [#22], [#18] |
| 2 | Landing page: introduction, "How it works", staff login link | none yet. In Blazor: pull requests [#53], [#54] |
| 3 | Search, filters, history of a certificate | [#8], [#9] |
| 4 | Bulk upload and batch approval | [#11], [#12], [#13], [#14] |
| 5 | Staff accounts, audit log page, dashboard | [#1], [#24], [#27] |
| 6 | Change of the signing key, daily root page, receipt | [#25], [#26], [#21] |
| 7 | Pages for exams and schools. Today a new exam year needs SQL | none yet |
| 8 | Mobile app with .NET MAUI | [#19], [#20] |

Redis, MinIO and Seq from document 03 are not needed for one server. Issue [#29] still asks for them, so the team should change or close it.

---

## 10. Conflicts with the requirements

The [requirements document](01_SRS_and_User_Stories.md) is not changed here, because its Word file is the formal version. If the team accepts this plan, these points need a new text:

| Requirement | It says | This plan |
|---|---|---|
| 2.4 | .NET 10 and C# are a course requirement | Pages in TypeScript. **Ask the teacher** |
| 2.2 | Blazor websites, PostgreSQL | Next.js, SQL Server |
| 2.2, 2.4 | Azure Key Vault; the key never leaves it | Demo: an environment variable with a demo key. Real use: a key vault |
| 2.3 | Linux containers behind Nginx | Demo: IIS at MonsterASP.NET. Real use: Docker |
| 2.4 | PDFs are kept in file storage | PDFs are made on request and not kept, as today |
| FR-LED-02 | Rights and a trigger protect the ledger | Rights and append-only ledger tables |
| NFR-SEC-06 | Anti-forgery tokens on web forms | Not needed: no form is sent with a cookie alone |
| NFR-PERF-01, 03 | 100 users at once; lists with 1 million records | Cannot be shown on the free plan: 1 million certificates need more than 1 GB |
| NFR-REL-01, 02 | 99.5% availability; daily backups for 30 days | Not promised for the demo |
| NFR-REL-03 | Health check for API, database and key store | Phase 2 adds the database. The key store is still open |
| NFR-OBS-01 | Serilog with a number for each request | Not built today and not in this plan. The team decides |

---

## 11. Risks

| Risk | What we do |
|---|---|
| The teacher does not allow Next.js | Keep Blazor and skip phase 3. Three programs do not fit into one website, so use [Azure's free App Service](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/azure-subscription-service-limits), which takes up to 10 apps |
| HTTPS comes late or not at all | Ask on the first day. Nobody enters a password before it works. Second choice: Azure, which has HTTPS from the start, or the own server that pull request [#52] prepares |
| The program needs more than 256 MB | Look at the memory after bulk upload is built, and read files in small parts. Second choice: Azure, with 1,024 MB |
| The free plan changes or ends | Weekly export; the set-up in 8.2 works for any host with IIS and SQL Server |
| Two websites live side by side for months | Phase 3 has no new features, and ends with deleting the Blazor projects |
| Someone enters a real student | "Demo" banner, made-up start data, and one sentence in the staff login |
| The GitHub Action stops without notice | Add the date of the last saved copy to the daily tasks in the [Runbook](RUNBOOK.md) |

---

## 12. Faults found in today's code

Found while preparing this plan. None of them was repaired here, because this change contains documents only.

| # | Fault | Effect | Repair in |
|---|---|---|---|
| 1 | The trusted public keys are only a table in the same database | Who can write to the database can add an own key and a certificate signed with it. Tried: the result is Authentic, and the ledger check says Healthy | Phase 2 |
| 2 | The public check does not compare with the ledger | If the owner of the database switches the trigger off and sets a revoked certificate back to Issued, it shows Authentic until the nightly check | Phase 2 |
| 3 | The page behind a QR link ignores the signed data | A changed QR code with a genuine token shows Authentic | Phase 3 |
| 4 | The PDF font has no Bangla letters | A certificate with a Bangla name can be issued and is then locked, but its PDF fails with error 500 | Phase 2 |
| 5 | The ledger hash does not cover event type, certificate number and time | The nightly check compares type and number with the certificate, but a changed time is never found | Phase 1 |
| 6 | The audit log is not protected | The website's database user can change and delete its rows | Phase 1 |
| 7 | `/health` does not test the database | It says `Healthy` while nothing works | Phase 2 |
| 8 | Four links of the staff menu lead to pages that do not exist | Bulk upload, audit log, users, signing keys | Phase 3 |

[#1]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/1
[#8]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/8
[#9]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/9
[#11]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/11
[#12]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/12
[#13]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/13
[#14]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/14
[#18]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/18
[#19]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/19
[#20]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/20
[#21]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/21
[#22]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/22
[#24]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/24
[#25]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/25
[#26]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/26
[#27]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/27
[#29]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/29
[#30]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/30
[#52]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/52
[#53]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/53
[#54]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/54
