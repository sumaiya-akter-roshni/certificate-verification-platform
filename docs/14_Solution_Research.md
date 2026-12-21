# Solution Research

**Project:** Secure Digital Certificate Verification Platform
**Document:** 14 — Options compared: trust without a blockchain, web pages, database, hosting, licences and law
**Based on:** original project proposal (version 1.0), [00_Changes_From_Proposal.md](00_Changes_From_Proposal.md), documents 01 to 13 and the code on `main`
**Checked on:** 21 December 2026. Prices, limits and dates can change.

---

## 1. Short answer

| Question | Answer for this project | Main reason | Decision |
|---|---|---|---|
| How can anyone see that a certificate is genuine? | Digital signature, hash-chained ledger, and a copy of the ledger's end in another place | Only the Board issues certificates, so no agreement between several parties is needed | ADR [0001](adr/0001-no-blockchain.md), [0002](adr/0002-signed-qr-code.md), [0012](adr/0012-publish-ledger-head.md) |
| How to build the web pages? | Next.js, made into static files | The API can serve them, so one free website is enough | ADR [0010](adr/0010-use-nextjs-static-files.md) |
| Which database? | SQL Server 2025 | It is the project's wish, and it protects ledger rows better | ADR [0009](adr/0009-use-sql-server.md) |
| Where does the demo run? | MonsterASP.NET's free plan. If that fails: Azure's free services | It is the project's wish, and it costs nothing | ADR [0011](adr/0011-host-demo-on-monsterasp.md) |
| Where would a real installation run? | A server with Docker, or paid hosting | Free plans are not meant for real personal data | ADR [0007](adr/0007-run-with-docker-compose.md), [document 12](12_Deployment.md) |

**Next.js, SQL Server and MonsterASP.NET were given as the target.** The research asked if they fit, and what they cost. They fit. But two other options are as good or better on paper: PostgreSQL needs no work at all, and Azure's free services have more memory, backups and HTTPS from the start.

[Document 15](15_Three_Tier_Architecture_Plan.md) describes the system that follows from these answers, and [plan.md](../plan.md) the steps.

---

## 2. How this was done

1. Read the proposal, documents 00 to 13 and the code.
2. Read the official pages of each product. Every limit and price in this document has a link.
3. Tried the risky parts on a copy of the code, on a Windows computer with SQL Server 2025 (section 9).

---

## 3. Trust without a blockchain

### 3.1 Options compared

| Option | Shows who issued it | Shows a changed certificate | Shows a history that the administrator rewrote | A phone can check without internet | What must run |
|---|---|---|---|---|---|
| Hyperledger Fabric (proposal) | Yes | Yes | Yes, if other organisations hold copies | No | 6 to 7 nodes and a certificate authority |
| SQL Server ledger tables alone | No | Yes | Only with a copy in another place | No | The database |
| Signature alone | Yes | Yes | No | Yes | The API |
| Signature and hash chain (today) | Yes, with a gap (3.5) | Yes | Only partly | Yes | API and database |
| **Signature, hash chain and a copy outside (plan)** | **Yes** | **Yes** | **Yes, the next night** | **Yes** | API, database and one GitHub Action |

### 3.2 Why not Hyperledger Fabric

- **One owner.** A blockchain helps when several organisations do not trust each other and each keeps a copy. Here the Board would run every node, so it could still change every copy.
- **No .NET.** The official [client libraries](https://hyperledger-fabric.readthedocs.io/en/latest/sdk_chaincode.html) are for Go, Node.js and Java.
- **Many parts.** The proposal plans 4 peer nodes and 2–3 ordering nodes. Ordering needs a [majority](https://hyperledger-fabric.readthedocs.io/en/latest/orderer/ordering_service.html), so with two nodes the network stops when one fails. Three would be the minimum.
- The course teacher asked for a system without a blockchain ([document 00](00_Changes_From_Proposal.md)).

### 3.3 Others do the same

- [SMART Health Cards](https://hl7.org/fhir/uv/smart-health-cards-and-links/cards-specification.html), used for health records, also put an ES256 signature in compact form into a QR code.
- Amazon offered a ready-made ledger database, QLDB. Its support [ended on 31 July 2025](https://www.infoq.com/news/2024/07/aws-kill-qldb). Our hash chain is a few lines of our own C# (`LedgerChain.cs`), so it can move to any database.

### 3.4 SQL Server's ledger tables

An [append-only ledger table](https://learn.microsoft.com/en-us/sql/relational-databases/security/ledger/ledger-append-only-ledger-tables) refuses `UPDATE` and `DELETE`, also from the administrator. Our trial confirmed this.

They are not enough alone. In the trial, the owner of the database dropped the ledger table and made a new one with the same name and changed rows. SQL Server's own check then still said that all was well. Microsoft says the control value must be kept in [storage that the attacker cannot reach](https://learn.microsoft.com/en-us/sql/relational-databases/security/ledger/ledger-digest-management). That is why the plan copies the end of our own chain to another place every night.

### 3.5 What every option needs

- **A safe list of trusted keys.** A signature proves only that some key made it. Today the list of trusted public keys is a table in the same database. In a trial, a forged key, certificate and ledger row, added with the website's own database rights, gave Authentic. With the list outside the database, the answer was Tampered. The plan contains this change.
- **A safe private key.** Who holds it can sign false certificates. A real installation needs a key vault, and the change of keys ([US-25](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/25)).
- **Right data from the start.** A signature shows that the data is unchanged, not that it was right when staff typed it. Approval by a second person helps here, and is already built.

---

## 4. Web pages

| Option | Fits the free plan | Login cookie | Languages | Work |
|---|---|---|---|---|
| Keep Blazor (today) | Not as it is: two more programs | Not needed in the browser | C# | None |
| **Next.js, static files (plan)** | **Yes.** The API serves the files | Works, same address | C#, TypeScript | 8 pages and 40 tests again |
| Next.js with a Node.js server | No, a second program | Works behind one address | C#, TypeScript | The same, and one more program |
| Next.js on [Vercel's free plan](https://vercel.com/docs/plans/hobby) | Yes, on a second host | Not sent between two addresses, unless its protection is lowered | C#, TypeScript | The same, and two hosts |

Static files have [limits](https://nextjs.org/docs/app/guides/static-exports): no server actions, no redirects or headers from Next.js, no image optimisation. This project needs none of them, because every page gets its data from the API.

**What a Node.js server does better:** it can keep the login tokens away from the browser completely. With static files, the short access token is in the memory of the page. So on an own server with Docker, Next.js with a Node.js server is the safer choice. The free plan has no room for it.

One limit needs an answer: a static page [cannot carry a nonce](https://nextjs.org/docs/app/guides/content-security-policy), the usual way to allow only known scripts. In the trial, the API allowed the scripts by their hash instead. Chrome then ran the pages and blocked an injected script.

**TypeScript is allowed.** The [requirements](01_SRS_and_User_Stories.md) (section 2.4) name .NET 10 and C#, but the [assignment](17_Assignment_Requirements.md) lets the team choose any frontend framework.

---

## 5. Database

| | PostgreSQL (today) | SQL Server 2025 (plan) |
|---|---|---|
| Work | None | 16 source files, a new first migration, database tests, backup scripts |
| On the free plan | Yes, version 18 | Yes |
| Changing a ledger row | Refused by triggers. The owner can switch them off | Refused by the database, for everyone |
| Replacing the whole ledger table | Possible for the owner | Possible for the owner |
| Free edition | All of it | [Express](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-2025): 50 GB for each database, 1,410 MB of memory for data, 4 processor cores |
| Upper and lower case | Different | Equal, unless a column says otherwise. The plan changes the token column |
| Support ends | [Version 16: 9 November 2028. Version 18: 14 November 2030](https://www.postgresql.org/support/versioning/) | [6 January 2031, security updates until 6 January 2036](https://learn.microsoft.com/en-us/lifecycle/products/sql-server-2025) |

Both are good enough. With the copy outside (3.4), the difference in safety is small. PostgreSQL would save step 2 of the [plan](../plan.md). The project chose SQL Server on 22 December 2026.

---

## 6. Hosting

| | [MonsterASP.NET free](https://www.monsterasp.net/ASP.NET-Freehosting/) | Azure, free services | Own server with Docker |
|---|---|---|---|
| Price | $0 | $0. [Students](https://azure.microsoft.com/en-us/free/students) need no credit card | Rent, or an own computer |
| Websites | 1 | [10 apps](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/azure-subscription-service-limits) in one plan | No limit |
| Memory | [256 MB](https://help.monsterasp.net/websites/configuration/memory-limit) | 1,024 MB for the plan | Your choice |
| Processor time | Not stated | 60 minutes a day, 3 minutes in every 5 | No limit |
| Database | 1 GB, SQL Server 2025 or PostgreSQL 18 | [32 GB, and 100,000 vCore seconds a month](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer). It pauses when they are used up | Your choice |
| Backups | None | 32 GB of backup storage | Scripts in [document 10](10_Backup_and_Restore.md) |
| HTTPS | After a support ticket | From the start | Own certificate. Open pull request [#52](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/52) adds free ones from Let's Encrypt |
| Sleeps | After [3 hours](https://help.monsterasp.net/websites/configuration/always-running) without visitors | Yes, "Always On" is not in the free plan | No |
| Allowed use | Its [terms](https://www.monsterasp.net/Terms/) forbid production use and real personal data | Microsoft recommends the free database mainly for development and trials | Real use |

- **For the demo,** MonsterASP.NET is enough, and it needs no cloud account. The first step is the support ticket for HTTPS, because nobody should enter a password without it.
- **If HTTPS, memory or backups become a problem,** Azure is the next choice. The same program should run there, but that was not tried. Its limit is 60 minutes of processor time a day.
- **For real certificates,** neither free plan is right.

---

## 7. Licences and end of support

| Part | Licence | Support ends |
|---|---|---|
| .NET 10, ASP.NET Core, EF Core | MIT | [14 November 2028](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) |
| Next.js 16 (new) | MIT | [Two years after its release](https://nextjs.org/support-policy), so October 2027 |
| SQL Server 2025 (new) | Microsoft. Express is free. The Developer edition is [not for production](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-2025) | Section 5 |
| .NET MAUI 10 (planned) | MIT | [11 May 2027](https://dotnet.microsoft.com/en-us/platform/support/policy/maui) |
| QuestPDF (PDF files) | [Own licence](https://www.questpdf.com/license/guide.html): free for learning, **not for government bodies** | |
| AutoMapper (copies fields) | [Own licence](https://luckypennysoftware.com/faq): free for coursework, **not for government bodies** | |
| MinIO (named in document 03) | AGPL 3.0 | The [project](https://github.com/minio/minio) was archived on 25 April 2026. Do not add it |

For the course, everything is free. **Before the Board uses the platform,** it must buy licences for QuestPDF and AutoMapper, or the team must replace them.

---

## 8. Law and personal data

This is not legal advice. A lawyer must check it before real use.

**Digital signature.** The [Information and Communication Technology Act, 2006](https://sherloc.unodc.org/cld/uploads/res/document/information-and-telecommunication-act_html/Bangladesh_Information_and_Telecommunication_Act_2006.pdf) (English copy in a United Nations library) says:

- Section 7: where a law asks for a signature, a digital signature made in the prescribed way is accepted.
- Section 11: no government body can be forced to accept electronic documents.
- Section 22: who issues digital signature certificates needs a licence.

This platform signs with a key that it made itself. No licensed authority has confirmed that the key belongs to the Board. A [law firm](https://legalseba.com/bd-articles/?p=1555) writes that only signatures with such a certificate are recognised. So the signature proves that a certificate is unchanged, but it may not count as a signature before a court.

**Personal data.** A certificate holds names, parents' names and a date of birth. Bangladesh passed the Personal Data Protection Act in April 2026. [Two](https://securiti.ai/bangladesh-personal-data-protection-act-overview/) [summaries](https://bdadvocacy.com/legal-updates/personal-data-protection-act-2026-in-force/) do not agree since when it applies, and the official text was not read for this document. MonsterASP.NET keeps the data in Germany. With made-up students this is no problem; with real ones, ask first.

---

## 9. What was tried

Everything ran on a copy of the code, on one Windows computer. Nothing of it is in the repository.

| Trial | Result |
|---|---|
| Database code changed to SQL Server | 141 API tests passed: all except the 8 for PostgreSQL backups. The same with a user who can only read and write |
| 40 certificates approved at the same moment | Numbers 1 to 40, no gap, no double, ledger healthy |
| Set-up with the rights of a database owner, not of a server administrator | Works, with ledger tables and trigger |
| Pages and API as one website, in Chrome and inside IIS Express | Works, also the address `/v/{token}` and `PUT` and `DELETE` |
| QR code with a changed GPA | Tampered |
| Forged key, certificate and ledger row added to the database | Today: Authentic, ledger Healthy. With trusted keys outside the database: Tampered |
| Four browser tabs renew the login together | Signed out in the second round. With one lock for all tabs, 25 of 25 rounds worked |
| Memory | 40 to 44 MB after the start, 95 to 123 MB after 400 checks and 9 PDF files |
| Start of a sleeping site | 2 to 12 seconds |
| Export and import with `sqlpackage` | Ledger tables, hashes and trigger unchanged |
| Certificate with a Bangla name | Today its PDF fails. With a free Bangla font it is printed correctly |

**Not tried:**

- Anything on MonsterASP.NET or Azure.
- Phones, and browsers other than Chrome.
- Building the pages on Linux.
- Today's database and API tests against PostgreSQL, because Docker was not running. The 105 tests that need no Docker passed.

---

## 10. Open questions

| # | Question | Who answers |
|---|---|---|
| 1 | Are pages in TypeScript allowed in this course? | **Answered:** yes, the [assignment](17_Assignment_Requirements.md) allows any frontend framework |
| 2 | SQL Server, or stay with PostgreSQL? | **Answered:** SQL Server, [ADR-0009](adr/0009-use-sql-server.md) |
| 3 | Should the ledger hash also cover event type, number and time? | **Answered:** yes, step 3 of the [plan](../plan.md) |
| 4 | Is a signature without a licensed authority enough? | A lawyer, before real use |
| 5 | Who keeps the real signing key, and where? | The Board, before real use |
