# 3-Tier Architecture Plan

**Project:** Secure Digital Certificate Verification Platform
**Document:** 15 — Target architecture: Next.js, ASP.NET Core API and SQL Server, without a blockchain
**Based on:** original project proposal (version 1.0), [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md), [03_System_Architecture.md](03_System_Architecture.md), [14_Solution_Research.md](14_Solution_Research.md)
**Status:** Decided on 22 December 2026. **Built:** everything in sections 2 to 7. **Online since 22 December 2026:** the hosting (section 8). **Not built:** a phone app; phones scan on the website instead ([ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md)). "Before" and "replaces" below mean the system before these changes.

This document explains **how the finished system works**. What to do, in which order and by whom is in [plan.md](../plan.md).

---

## 1. Summary

The platform gets three parts: **Next.js** pages that run in the browser, one **ASP.NET Core 10 API** that holds all rules, and a **SQL Server 2025** database. For the course demo, the API goes to Render's free plan, the database to MonsterASP.NET's free plan, and the pages to Vercel.

Most of the project stays as it is: the certificate rules, the signing code, the login and the addresses of the API. New are the pages and the database code.

```mermaid
flowchart TB
    subgraph t1["Tier 1: Presentation"]
        direction LR
        web["<b>Next.js pages</b><br/>public site and staff site,<br/>run in the browser"]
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

    db[("SQL Server 2025")]

    t1 -- "the API calls a handler" --> t2
    t2 -- "a handler calls an interface" --> t3
    t3 -- "SQL" --> db
```

### What was decided

1. **Next.js is allowed.** The [assignment](17_Assignment_Requirements.md) says "any frontend framework". The older rule in the [requirements](01_SRS_and_User_Stories.md) (section 2.4), ".NET 10 and C#", still holds for the API.
2. **SQL Server and MonsterASP.NET are the project's choice.** PostgreSQL would also run there, without the work of section 6.
3. **The free plan is only for a demo** with made-up students. Its [terms](https://www.monsterasp.net/Terms/) forbid production use and real personal data.
4. **No more Blazor pages.** The public site in Next.js is merged ([#56]). The open pull requests [#53] and [#54] add pages to the old Blazor site, so their content was written again in `web/`, see the [plan, section 7](../plan.md#7-open-pull-requests).

---

## 2. The three tiers

### 2.1 In the code

| Tier | Where | Its job | It never |
|---|---|---|---|
| 1. Presentation | `web/` and `src/CertVerify.Api` | Shows pages, receives requests, checks the login and the role | decides a business rule, or reads a table |
| 2. Business Logic | `src/CertVerify.Application`, `src/CertVerify.Domain`, `src/CertVerify.Verification` | Checks fields, applies the rules, signs | knows about HTTP, SQL or EF Core |
| 3. Data Access | `src/CertVerify.Infrastructure` | Reads and writes SQL Server. Also email, PDF and QR code | decides who may do what with a certificate |

These are the same tiers as in [document 03, section 4.1](03_System_Architecture.md#41-the-same-code-as-a-3-tier-architecture). The list of projects changes only in tier 1: `web/` replaces `AdminPortal` and `PublicPortal`. `LayerDependencyTests` keeps checking the C# projects.

### 2.2 When it runs

| Where | What runs there |
|---|---|
| Browser | The pages: HTML, CSS and JavaScript made by Next.js |
| Web server | One program, `CertVerify.Api`. It answers the API calls and runs the nightly ledger check. With Docker it also sends the page files |
| Vercel (demo only) | The page files. It passes every API call on to the web server |
| Database server | SQL Server 2025 |

The browser never reaches the database. Only the web server knows the database password.

### 2.3 Before and now

| Part | Before | Now |
|---|---|---|
| Websites | Two Blazor programs | One Next.js app for both, made into static files |
| API | `CertVerify.Api` | The same. With Docker it also sends all pages |
| Rules and signing | `Application`, `Domain`, `Verification` | The same, with a comparison with the ledger in every check |
| Database | PostgreSQL | SQL Server 2025, with append-only ledger tables |
| Nightly check | Its own program, `Worker` | Runs inside the API (`DailyLedgerCheck`) |
| Outside copy of the ledger's end | None | One copy every night, on the branch `ledger-copy`. It starts when `API_URL` is set on GitHub |
| Hosting | Docker Compose with Nginx | Docker stays for a real installation. The demo is online: the API on Render, the database on MonsterASP.NET, the pages on Vercel |
| Phone scanning | The scan page `/scan/`, not a .NET MAUI app ([ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md)) | **Built** |

The reasons for each change are in the [decision records](adr/README.md) 0009 to 0014.

---

## 3. Tier 1: the Next.js pages

### 3.1 Pages

| Page | Address | State |
|---|---|---|
| Home page: check a certificate, "How it works" | `/` | **Built** |
| Result of a QR link | `/v/{token}` | **Built** |
| Daily ledger roots | `/ledger/` | **Built** (US-26) |
| Scan a QR, also offline | `/scan/` | **Built** (US-19, US-20) |
| Staff login with 2FA | `/staff/login/` | **Built.** Replaced `Login.razor` of `AdminPortal` |
| Dashboard | `/staff/` | **Built.** Replaced `Home.razor` of `AdminPortal` |
| Certificates | `/staff/certificates/` | **Built.** Replaced `CertificateList.razor` of `AdminPortal` |
| New draft | `/staff/certificates/new/` | **Built.** Replaced `NewDraft.razor` of `AdminPortal` |
| One certificate | `/staff/certificate/?id={id}` | **Built.** Replaced `CertificateDetail.razor` of `AdminPortal` |
| Approval queue | `/staff/approvals/` | **Built.** Replaced `ApprovalQueue.razor` of `AdminPortal` |

The new features added more:

| Page | Address | State |
|---|---|---|
| Revoke, history | on the page of one certificate | **Built** |
| Audit log with filters and export | `/staff/audit-log/` | **Built** |
| Staff accounts, invitation | `/staff/accounts/`, `/staff/invite/` | **Built** |
| Exams and institutes | `/staff/master-data/` | **Built** |
| Bulk upload | `/staff/bulk-uploads/`, `/staff/bulk-uploads/?id={id}` | **Built**: upload and preview (US-12). The import is step 6 of the [plan](../plan.md) |

Static files cannot have one page for each certificate, so the certificate page reads the ID from `?id=`. The address `/v/{token}` must stay as it is, because it is printed in every QR code. The API sends the same file for every token (section 4).

Pull request [#54] planned to move the check to `/verify`. The merged site has it on the first page, `/`, and it stays there.

### 3.2 Folder

```text
web/
├── app/
│   ├── layout.tsx                 frame and colours; new: "Demo" banner
│   ├── page.tsx                   check a certificate
│   ├── v/page.tsx                 result of a QR link
│   ├── not-found.tsx
│   ├── how-it-works/page.tsx      new
│   └── staff/                     new
│       ├── layout.tsx             asks for the login, menu by role
│       ├── page.tsx               dashboard
│       ├── login/page.tsx
│       ├── approvals/page.tsx
│       ├── certificate/page.tsx   one certificate
│       ├── certificates/
│       │   ├── page.tsx           list
│       │   └── new/page.tsx
│       ├── audit/page.tsx
│       ├── uploads/page.tsx       list of uploads
│       └── upload/page.tsx        one upload
├── components/                    forms, result; new: certificate form, table
├── lib/
│   ├── api.ts                     every call to the API
│   └── session.ts                 new: access token and silent renewal
├── tests/                         browser tests (Playwright)
├── next.config.ts
└── package.json
```

If the public pages get Bangla texts (open question Q3), collect all texts in one file, `lib/text.ts`.

### 3.3 Build and development

The settings are in `web/next.config.ts`. `npm run build` makes static files in `web/out`. `npm run dev` starts the pages at `http://localhost:7171` and passes the API calls to a local API, so start that one with `dotnet run --project src/CertVerify.Api --launch-profile http`.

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

Rules 1, 4, 5 and 6 are kept by the public pages today. Rules 2 and 3 are for the staff pages.

---

## 4. Tiers 1 and 2: changes in the API

**All built.** Existing addresses and answers stayed the same, with one exception: the search by certificate number now also needs the registration number, because numbers can be guessed.

| Change | Why | Where |
|---|---|---|
| Serve the page files, and one file for every `/v/{token}` | One website for everything | **Built:** `src/CertVerify.Api/Site/StaticSite.cs`. A new address that is not a page and not under `/api` must be added to its list `NotPages` |
| Content policy for each page | A static page cannot carry a nonce. At the start, the API reads the pages and allows each inline script by its hash | **Built:** the same class, and `ContentPolicies.cs` |
| Run the nightly check inside the API | The free plan runs only one program | `src/CertVerify.Api/Ledger/DailyLedgerCheck.cs` |
| `/health` also asks the database | Before, it said `Healthy` when the database was down (NFR-REL-03) | `src/CertVerify.Api/Program.cs` |
| **Done:** compare with the ledger in every public check | The requirements ask for it (section 5.2, rule 2). Before, only the nightly check did it. An owner of the database who switched the trigger off could set a revoked certificate back to Issued, and it showed Authentic until the night | `VerifyCertificateHandler.cs`, `IssuedRecordReader.cs` |
| **Done:** trust only keys that are named outside the database | Before, the trusted public keys were only a table. In a trial, a forged key, certificate and ledger row, added with the website's own database rights, gave **Authentic**. With this change the answer was **Tampered** | `PublicKeys.cs`. The API trusts its own key, and older keys named in a new setting, `Signing:TrustedFingerprints` |
| Check where `refresh` and `logout` come from | On the free host, strangers have addresses next to ours (section 7) | `AuthEndpoints.cs`, `RefreshCookie.cs` |
| Publish the end of the ledger | So a copy can be kept outside the database ([ADR-0012](adr/0012-publish-ledger-head.md)) | `GET /api/v1/public/ledger/head` and `GET /api/v1/public/ledger/entries/{sequence}` |
| Set the request limit for IIS too | Inside IIS, the limit of 1 MB for Kestrel has no effect | `src/CertVerify.Api/Program.cs` |
| Believe the visitor's address from Vercel | The request limits count by address, and the API sees only Vercel | Only together with a shared secret, `ReverseProxy:Secret` ([ADR-0014](adr/0014-pages-on-vercel.md)) |

`GET /public/ledger/head` answers with the last **healthy** check:

```json
{ "checkedAt": "2026-12-21T20:00:04Z", "sequence": 128, "entryHash": "936972f0…" }
```

`GET /public/ledger/entries/120` answers with the hash of that one row. Both hold no personal data.

---

## 5. Main flows

Create, approve and sign stays as in [document 03, section 6.1](03_System_Architecture.md#61-create-approve-and-sign-a-certificate). These three flows are new or changed.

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

If the ledger is broken, the API also sends the email alarm that exists today. On Render that e-mail cannot leave the host, because outgoing mail ports are blocked (section 8).

---

## 6. Tier 3: from PostgreSQL to SQL Server

**Built on 22 December 2026.** First it was tried on a copy of the code. 16 source files changed, 11 of them in `src/CertVerify.Infrastructure`. 141 API tests passed, which is all except the 8 for PostgreSQL backups. 40 certificates that were approved at the same moment got the numbers 1 to 40, without a gap or a double.

### 6.1 What replaces what

| Before (PostgreSQL) | Now (SQL Server) | File |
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

EF Core must be told about the trigger (`HasTrigger`), or saving fails. The tests get a SQL Server container instead of PostgreSQL. In Docker, backup and restore still use the scripts in `deploy/database/`; on MonsterASP.NET an export with `sqlpackage` replaces them ([Runbook, section 8](RUNBOOK.md#8-hosting-render-monsteraspnet-and-vercel)). In Docker, the image is `mcr.microsoft.com/mssql/server:2025-latest`, which needs 2 GB of memory. It starts the Developer edition, which is not allowed in production; set `MSSQL_PID=Express` there.

### 6.2 The ledger tables

`LedgerEntries` and `LedgerChecks` are created with `WITH (LEDGER = ON (APPEND_ONLY = ON))`. `AuditLogs` is the third one, because nothing protected its rows before. EF Core has no command for this, so the migration contains the SQL. A ledger table can never become a normal table again.

| Attack | What happens |
|---|---|
| Change or delete a row, also as administrator | Refused by SQL Server |
| Change an issued certificate, or set Revoked back to Issued | Refused by the trigger. If the owner switches it off, the public check still finds the change: Tampered |
| Add a forged key, certificate and ledger row | Tampered (Authentic before section 4), because the key is not named outside the database |
| Drop the ledger table and make a new one with other rows | Possible for the owner of the database. The outside copy finds it the next night, if a row that was already saved outside has changed |
| Rewrite rows that are newer than the last outside copy | Not found. The nightly copy keeps this time short |

### 6.3 Space

Measured with indexes: one certificate 1.2 KB, one ledger row 0.4 KB, one audit row 0.6 KB, one public check 0.2 KB. So 10,000 certificates with 100,000 checks need about 51 MB of the 1 GB. Old rows of `VerificationLogs` can be deleted after 12 months; ledger and audit rows are kept.

---

## 7. Security

What document 03 says about signing, roles, 2FA and public data stays. These points are new:

| Topic | What changes | Answer |
|---|---|---|
| Staff endpoints | With Docker, Nginx opens only `/api/v1/public/` to the internet. In the demo every endpoint can be reached | Login, 2FA, roles and limits are checked by the API itself. The [security checklist](09_Security_Checklist.md) was checked again |
| Login in the browser | Before, the tokens stayed on the server | Access token in memory, 15 minutes. Refresh cookie: `HttpOnly`, `Secure`, `SameSite=Strict`, path `/`, because its name starts with `__Host-` |
| Forged requests (CSRF) | Forms no longer use an anti-forgery token | Every call needs the access token in a header, which another website cannot add. Only `refresh` and `logout` work with the cookie alone, see the next row |
| Neighbours on the same host | Addresses like `other.runasp.net` belong to strangers. `runasp.net` is not on the [public suffix list](https://publicsuffix.org/list/public_suffix_list.dat), so a browser counts them as the same site, and `SameSite=Strict` does not stop them. `vercel.app` and `onrender.com`, where the platform runs now, are on the list | `refresh` and `logout` refuse a request whose `Origin` is another address. Browsers always send it with such a request; Postman sends none and still works. The cookie has a name that starts with `__Host-`, which a neighbour cannot set |
| Injected scripts (XSS) | Pages are static | The content policy allows only our own files and known inline scripts. In a test, Chrome blocked an injected script |
| Signing key | It is an environment variable at a shared hosting company | Make a key only for the demo. **The Board's real key must never be put there.** A real installation uses a key vault behind `ISigningService` |
| Database password | The website needs it | A second database user with "Read+Write" only. The owner's password stays with the person who updates the tables |
| Visitor's address | The request limits count by address | Vercel sends it, together with a secret that only the two hosts know. Without the right secret the API ignores it. Check on the first day that two visitors have separate limits |
| Camera | `Permissions-Policy` allows it for our own pages only (`camera=(self)`), for the scan page | Other sites in a frame cannot use it; `frame-ancestors 'none'` blocks frames anyway |

---

## 8. Hosting on Render, MonsterASP.NET and Vercel

The platform is online since 22 December 2026. [Document 18](18_Live_Site_Summary.md) gives the present state. This section gives the set-up. The database runs on MonsterASP.NET (8.1 and 8.2). The steps there for the API are the way back, if it ever leaves Render.

| Part | Host | Address |
|---|---|---|
| Pages (`web/`) | Vercel | The address that everybody uses, also in the QR codes. Deployed by hand with `vercel deploy --prod` from `web/`; Vercel is not connected to GitHub |
| API and nightly check | Render, free plan, Frankfurt | Its address goes into `API_ORIGIN` on Vercel and `API_URL` on GitHub. Each version is started by hand, from `deploy/Dockerfile` |
| Database | MonsterASP.NET | Reached by the API over TLS from outside. The owner uses it while the tables are made |

Why two hosts: [ADR-0014](adr/0014-pages-on-vercel.md). Why the API moved from MonsterASP.NET to Render: [ADR-0020](adr/0020-api-on-render.md). The steps for the API on MonsterASP.NET were tried on 22 December 2026; only HTTPS was missing there.

### 8.0 Render (the API now)

- **Service:** `deb-certverify-api`, free plan, region Frankfurt. The health check is `/health`.
- **Limits:** it sleeps after 15 minutes without a request, and the first answer after that takes half a minute to a minute. It has 512 MB of memory. Outgoing mail ports are blocked, so the ledger alarm e-mail cannot be sent from there. Its disk is temporary; this is fine, because the API keeps nothing on disk in production.
- **Settings:** those of 8.3, and `PORT` = 8080, where Render sends the requests. Render passes settings on to the build, so `NEXT_PUBLIC_DEMO` = 1 puts the demo banner on the pages of the image too.
- **Deploys:** automatic deploys are off. A new version is started by hand in Render.

### 8.1 Limits of the MonsterASP.NET free plan

| Limit | Answer |
|---|---|
| Demo only, no real personal data | Made-up students, and a "Demo" banner on every page of the Vercel version |
| [One website, one database with 1 GB](https://www.monsterasp.net/ASP.NET-Freehosting/) | API and nightly check are one program. The pages are on Vercel |
| [256 MB of memory](https://help.monsterasp.net/websites/configuration/memory-limit); above it the program restarts | The trial used 95 to 123 MB, with the garbage collector for small programs (8.4) |
| HTTPS only after a support ticket | First step. Without it, passwords travel unprotected and the browser does not keep the login cookie |
| [Sleeps after 3 hours](https://help.monsterasp.net/websites/configuration/always-running) without visitors | The GitHub Action wakes it every night. The first visitor waits for the start; 2 to 12 seconds in the trial |
| [No scheduled tasks](https://help.monsterasp.net/websites/configuration/scheduled-tasks) | The check runs inside the API, and at the next start if a night was missed |
| No backups | Export by hand, once a week and before every update |
| [Upper and lower case are equal](https://help.monsterasp.net/databases/mssql/create-database) in the database | Token column with a binary collation |
| May be changed or stopped at any time | Everything needed for a new start is in the repository and in the last export |

### 8.2 First set-up on MonsterASP.NET

1. Create the free website and the SQL Server 2025 database in the control panel.
2. Write the support ticket for HTTPS. Do not wait with the next steps.
3. Create a second database user with ["Read+Write"](https://help.monsterasp.net/databases/mssql/users).
4. Switch on [remote access](https://help.monsterasp.net/databases/mssql/remote-access) for the owner of the database.
5. Make the tables with the owner's connection string: the command `setup-database` of `CertVerify.Api` does it, from your own computer or from the workflow `Deploy API` with "setup-database" ticked (8.4). It also makes the first accounts, from `Seed__AdminEmail` and `Seed__AdminPassword`. With `Seed__DemoPassword` it adds a demo Issuer, Approver and Auditor.
6. Enter the settings as [environment variables](https://help.monsterasp.net/websites/configuration/environment-variables) (8.3).
7. Publish (8.4) and open `https://` and the address of the API, then `/health`. It must say `Healthy` without sending the browser in a circle. If the page keeps reloading, the host ends HTTPS on another machine: set `ReverseProxy__KnownNetworks` to that machine's network. If it says nothing at all, read `logs\stdout_*.log` in the site's folder.
8. Deploy the folder `web` on Vercel, with the settings of 8.3. Then open the pages at the Vercel address.
9. On Vercel, open the staff sign-in, reload a page right after signing in, and check a certificate: this shows whether Vercel passes the cookie on and how long it waits for a sleeping API.
10. Log in to every account once and set up 2FA. Until then the password alone opens the account.
11. Set the repository variable `API_URL` on GitHub. The nightly copy starts with it.
12. Issue one certificate, scan its QR code with a phone, and run the Postman collection.

Tried on SQL Server 2025 on a local computer: the set-up needs only the rights of the database owner, and the site then works with read and write rights.

### 8.3 Settings

**On the API's host (Render now, MonsterASP.NET as the way back):**

| Variable | Value |
|---|---|
| `ConnectionStrings__CertVerify` | The second database user, not the owner |
| `Jwt__SigningKey` | New random text, at least 32 bytes |
| `Signing__PrivateKeyPem`, `Signing__Kid` | A P-256 key made for the demo, and its name |
| `Verification__PublicBaseUrl` | The address **on Vercel**. It is printed in every QR code, so it must be final before the first certificate |
| `Verification__IpHashKey` | New random text |
| `ReverseProxy__Secret` | New random text. The same value as `ORIGIN_SECRET` on Vercel |
| `AllowedHosts` | The host name of the API |
| `NEXT_PUBLIC_DEMO` | Only on Render: 1. It is read when the image is built |
| `Email__Host` and the other `Email__…` | An outside mail server, for the ledger alarm. Not on Render: its free plan blocks mail ports |

**On Vercel:**

| Variable | Value |
|---|---|
| `API_ORIGIN` | `https://` and the host name of the API, without a slash at the end |
| `ORIGIN_SECRET` | The same value as `ReverseProxy__Secret` |

**On GitHub:** the repository variable `API_URL`, the address of the API. It is not a secret.

All settings are explained in [Contributing, section 4](CONTRIBUTING.md#4-settings).

### 8.4 Publish

On Render, the API is started by hand in Render, from `deploy/Dockerfile`. The way back to MonsterASP.NET: start the workflow **Deploy API** (`.github/workflows/deploy-api.yml`) on GitHub, by hand. Web Deploy runs only on Windows, so the workflow does it on a Windows runner, as MonsterASP.NET's [command-line guide](https://help.monsterasp.net/websites/deploy/command-line) shows:

- It publishes without a runtime identifier and starts the API through `dotnet`. The same files then run in a 32-bit and in a 64-bit application pool; the host does not say which one a site gets. The native files of other systems are left out (57 MB instead of 175 MB).
- With "setup-database" ticked it first runs `setup-database` as the database owner (step 5 of 8.2).
- With "demo-data" ticked it also adds 12 made-up certificates for a test site (10 issued, 1 of them revoked, 1 waiting for approval, 1 draft), made by the demo Issuer and Approver and signed with the site's own key, so they verify on the site. It needs the demo accounts (`SEED_DEMO_PASSWORD`), adds nothing when they are there already, and is not for a real server.
- It copies with the rule `AppOffline`: `app_offline.htm` stops the API while its files are replaced. The application pool is never stopped, because a stopped pool stays stopped.
- With the variable `API_URL` set it asks `/health` until the API answers.

It runs only in a repository with these, set under Settings → Secrets and variables → Actions:

| Name | Kind | Value |
|---|---|---|
| `MONSTERASP_SITE` | variable | the site id, `siteXXXXX` (control panel → Deploy → "Visual Studio access") |
| `MONSTERASP_DEPLOY_PASSWORD` | secret | the Web Deploy password from the same card; without commas or quotes |
| `DB_OWNER_CONNECTION_STRING` | secret | only for "setup-database": the owner's connection string |
| `SEED_ADMIN_EMAIL`, `SEED_ADMIN_PASSWORD`, `SEED_DEMO_PASSWORD` | secrets | only for "setup-database": the first accounts (8.2, step 5) |
| `SIGNING_PRIVATE_KEY_PEM`, `SIGNING_KID` | secret, variable | only for "demo-data": the site's own `Signing__PrivateKeyPem` and `Signing__Kid` |
| `API_URL` | variable | the API's `https://` address, without a `/` at the end |

A secret can be typed in without showing it on the screen: `gh secret set MONSTERASP_DEPLOY_PASSWORD -R <owner>/<repository>` asks for the value.

On Windows the same can be done from your own computer:

```bash
dotnet publish src/CertVerify.Api -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=true -o publish
```

Then upload the folder `publish`. `PublishReadyToRun` makes the start faster, but only fits a 64-bit pool. For IIS, these points are already in the code:

- **Memory:** `CertVerify.Api.csproj` turns off the server garbage collector, which keeps a heap for each processor core. The free plan gives 256 MB.
- **Logs:** `web.config` writes start-up errors, warnings and `LEDGER BROKEN` to `logs\stdout_*.log` in the site's folder, because the host keeps no other logs. Request logs are off, so the file grows slowly; delete old files now and then.
- **A slow database at the start:** the API tries again three times (`Database:StartupRetries`), then starts anyway and answers 503 on `/health` until the database is back. A key that does not match the registered one still stops it.
- **Waking up:** the pages wait up to 100 seconds for a check. They show the shape of what is coming, and after 5 seconds they say that the server is waking up. A reload while it wakes up does not sign anyone out.

- **Request limit:** `Program.cs` sets it for IIS too. Without it, IIS accepted a request of 2 MB.
- **Server names:** `src/CertVerify.Api/web.config` removes the headers `Server` and `X-Powered-By`.
- **`PUT` and `DELETE`** reached the API in IIS Express. Some servers block them, so test "edit draft" and "delete draft" on the host.

The pages: Vercel builds them from the folder `web`, with the rules in `web/vercel.json`. Each new version of the repository's `main` branch can be deployed the same way.

---

## 9. Steps

The steps, their owners and their tests are in [plan.md](../plan.md). 
| Part of this document | Step in the plan |
|---|---|
| Section 6: SQL Server | 2, **built** |
| Section 4: ledger comparison, trusted keys | 3, **built** |
| Section 4: all other changes in the API; section 7 | 7, **built** |
| Section 8: hosting; section 5.3: the nightly copy | 8, online. The nightly copy waits for `API_URL` on GitHub |
| Section 3: public pages | 9, **built** |
| Section 3: staff pages | 10 and 11, **built**, except bulk upload |

Redis, MinIO and Seq from document 03 are not needed for one server, so issue [#29] can be closed without them.

---

## 10. Conflicts with the requirements

The [requirements document](01_SRS_and_User_Stories.md) is not changed here, because its Word file is the formal version. These points need a new text:

| Requirement | It says | This plan |
|---|---|---|
| 2.4 | .NET 10 and C# are a course requirement | The API stays .NET 10 and C#. The pages are in TypeScript, which the assignment allows |
| 2.2 | Blazor websites, PostgreSQL | Next.js, SQL Server |
| 2.2, 2.4 | Azure Key Vault; the key never leaves it | Demo: an environment variable with a demo key. Real use: a key vault |
| 2.3 | Linux containers behind Nginx | Demo: the API in a Docker container on Render, the database at MonsterASP.NET, pages on Vercel. Real use: Docker |
| 2.4 | PDFs are kept in file storage | PDFs are made on request and not kept, as today |
| FR-LED-02 | Rights and a trigger protect the ledger | Rights and append-only ledger tables |
| NFR-SEC-06 | Anti-forgery tokens on web forms | Not needed: no form is sent with a cookie alone |
| NFR-PERF-01, 03 | 100 users at once; lists with 1 million records | Cannot be shown on the free plan: 1 million certificates need more than 1 GB |
| NFR-REL-01, 02 | 99.5% availability; daily backups for 30 days | Not promised for the demo |
| NFR-REL-03 | Health check for API, database and key store | `/health` asks the API and the database. The key store is still open |
| NFR-OBS-01 | Serilog with a number for each request | Not built today and not in this plan. The team decides |

---

## 11. Risks

| Risk | What we do |
|---|---|
| HTTPS comes late or not at all | Met for the API: Render gives HTTPS at once ([ADR-0020](adr/0020-api-on-render.md)). If MonsterASP.NET is used again, ask for HTTPS on the first day. Nobody enters a password before it works. Second choice: Azure, which has HTTPS from the start, or the own server that pull request [#52] prepares |
| The program needs more than 256 MB | Look at the memory after bulk upload is built, and read files in small parts. Second choice: Azure, with 1,024 MB |
| The free plan changes or ends | Weekly export; the set-up in 8.2 works for any host with IIS and SQL Server |
| The secret of the two hosts is missing or different | All visitors share one request limit. Check it on the first day (section 7) |
| Someone enters a real student | "Demo" banner, made-up start data, and one sentence in the staff login |
| The GitHub Action stops without notice | Add the date of the last saved copy to the daily tasks in the [Runbook](RUNBOOK.md) |

---

## 12. Faults that were found, and repaired

Found while preparing this document. The numbers R-01 to R-20 are the full list in [arc42, section 11](02-arc42/11-risks-and-technical-debt.md).

| Risk | Fault | Effect | Step |
|---|---|---|---|
| R-01 | The trusted public keys were only a table in the same database | Who can write to the database could add an own key and a certificate signed with it. Tried: the result is Authentic, and the ledger check says Healthy | **Repaired** |
| R-17 | The public check did not compare with the ledger | If the owner of the database switches the trigger off and sets a revoked certificate back to Issued, it showed Authentic until the nightly check | **Repaired** |
| R-16 | The page behind a QR link ignored the signed data | A changed QR code with a genuine token showed Authentic | **Repaired** in [#56] |
| R-19 | The PDF font had no Bangla letters | A certificate with a Bangla name could be issued and was then locked, but its PDF failed with error 500 | **Repaired** with [Noto Sans Bengali](https://github.com/notofonts/bengali) |
| R-02 | The ledger hash did not cover event type, certificate number and time | The nightly check compares type and number with the certificate, but a changed time was never found | **Repaired** |
| R-03 | The audit log was not protected | The website's database user could change and delete its rows | **Repaired** |
| R-18 | `/health` did not test the database | It said `Healthy` while nothing worked | **Repaired** |
| R-15 | Four links of the staff menu led to pages that did not exist | Bulk upload, audit log, users, signing keys | **Repaired**: the Next.js menu shows only pages that exist |

[#29]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/29
[#52]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/52
[#53]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/53
[#54]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/54
[#56]: https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/56
