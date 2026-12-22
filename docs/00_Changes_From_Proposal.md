# Changes from the Original Proposal

**Project:** Secure Digital Certificate Verification Platform
**Document:** 00 — What changed from the proposal (v1.0, 02/06/2026) and why
**Proposal:** original project proposal, version 1.0

The goal of the project is unchanged: the Board issues certificates that cannot be faked or changed, and anyone can verify one in seconds by QR or by number. What changed is **how** trust is created and **which technologies** build it. The main reason is the course teacher's instruction to build the system **without blockchain**, on a **.NET** stack.

---

## 1. Summary of changes

| Area | Proposal | Now | Why |
|---|---|---|---|
| Trust layer | Private blockchain: Hyperledger Fabric, 4 peer nodes + 2–3 ordering nodes, chaincode, Fabric CA | ECDSA P-256 **digital signature** on every certificate + **hash-chained ledger** table + optional daily **Merkle root** published (not built yet) | Teacher's instruction. Also a better fit (section 2). |
| Backend | NestJS (Node.js) | **ASP.NET Core 10** Web API, Clean Architecture | Advanced .NET course; one language across the whole system. |
| Web portal | Next.js + Tailwind CSS | Next.js + Tailwind CSS, built to static files that the API sends | As proposed. Built in Blazor first, then moved: [ADR 0010](adr/0010-use-nextjs-static-files.md). |
| Mobile app | React Native / Flutter, "to be finalized" | **A scan page on the website** (`/scan/`), not an app ([ADR-0019](adr/0019-scan-page-instead-of-a-phone-app.md)); first .NET MAUI was chosen | No install, and it also checks offline: the page keeps the Board's public keys and checks the signature itself. |
| Database | PostgreSQL | **SQL Server 2025**, via EF Core 10 | Append-only ledger tables, and free hosting for .NET. Built on PostgreSQL first, then moved: [ADR 0009](adr/0009-use-sql-server.md). |
| Offline verification | Not possible (needs the blockchain network) | **Possible**: the QR carries a signed payload the app checks with the Board's public key. The app is not built yet | Verifiers in places with poor internet. |
| Approval | One issuer action | **Maker–checker**: one staff member creates, another approves | Stops a single insider from issuing a fake certificate. |
| Key management | Fabric identities (MSP / CA) | Planned: **Azure Key Vault** holds the private key; key rotation with key IDs. Today the API reads the key from a secret setting | In a vault, the private key can never be copied out. |

---

## 2. Why no blockchain is the better design here

| Question | Blockchain (Fabric) | Signature + hash chain |
|---|---|---|
| Who issues certificates? | One party: the Board | One party: the Board |
| Is consensus between several organisations needed? | That is what Fabric is for | Not needed: only the Board writes |
| Proof that a certificate is genuine | Record exists on the ledger | Board's digital signature verifies with its public key |
| Proof that nothing was changed later | Ledger is replicated on many nodes | Hash chain breaks if any old row changes; nightly check; daily root published publicly (not built yet) |
| Works offline in the app | No | Yes |
| Servers to run | 6–7 blockchain nodes + CA + API + DB | 1 API + 1 DB (the nightly check runs inside the API) |
| Skills needed | Go/Node chaincode, Fabric operations | C# and SQL only |

A blockchain solves the problem of **many parties who do not trust each other** writing to one shared record. Here only one party, the Board, writes. What verifiers need is proof that **the Board** issued the certificate and that **nobody changed it** afterwards. A digital signature proves the first, and the hash chain with a published daily root proves the second. The same guarantees with far less to build and run.

The daily root is not published yet ([issue #26](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/26)). Until something is published outside the database, a person with full control of the database could rewrite the ledger and its saved checks together.

---

## 3. Points in the proposal that were made consistent

The proposal had three statements that did not agree with each other. The SRS settles each one:

| Proposal said | But also said | Now (SRS) |
|---|---|---|
| Student name, roll, registration, GPA "stored on-chain" | "Sensitive student information will not be stored directly on the blockchain" | The ledger stores **no personal data**, only hashes and the certificate number. Private fields (date of birth, parents' names) are never shown publicly. |
| The mobile app is for verifiers | Certificate holders "access, share, scan" through the app | The app is for **verifiers only**. Holders share the QR or link; they do not log in. |
| QR code on the certificate | QR uses "a safe reference" instead of data | The QR holds a **link with a random token** plus the **signed public fields**. No private data in the QR. Whether it is printed on paper is open question 2 in the SRS. |

---

## 4. What stayed the same

- The four verification results: **Authentic, Revoked, Invalid, Tampered**.
- The users: Board staff (issue, approve, revoke, audit) and public verifiers.
- Single certificate issuing (built). Bulk issuing from Excel or CSV files is planned and not built yet.
- Revocation that cannot be undone, and a full audit trail.

---

## 5. Where each change is described

| Topic | Document |
|---|---|
| Requirements and user stories | [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md) |
| Tables, including the ledger | [02_Database_Design_ERD.md](02_Database_Design_ERD.md) |
| Containers, flows, security, technology choices | [03_System_Architecture.md](03_System_Architecture.md) |
| Screens | [04_Wireframes.html](04_Wireframes.html) |
| Endpoints and the signed QR format | [05_API_Design.md](05_API_Design.md) |
| How work is done and tested | [06_Development_Workflow.md](06_Development_Workflow.md) |
| The options that were compared | [14_Solution_Research.md](14_Solution_Research.md) |
| Every module of the proposal and its status | [16_Proposal_Traceability.md](16_Proposal_Traceability.md) |

---

## 6. Decided on 22 December 2026, and built

Two changes were decided on 22 December 2026, and both are in the code now:

- The web pages are **Next.js**, as in the original proposal. The public pages and the staff pages are built to static files, and the API sends them.
- The database is **SQL Server 2025**, through EF Core 10.

The hosting is **online since 22 December 2026**: the pages on Vercel, the API on Render ([ADR-0020](adr/0020-api-on-render.md)), and the database on MonsterASP.NET. [Document 15](15_Three_Tier_Architecture_Plan.md) describes it, and [document 18](18_Live_Site_Summary.md) gives the present state. The steps are in [plan.md](../plan.md).
