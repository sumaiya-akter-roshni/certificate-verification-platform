# Documentation

The Certificate Verification Platform lets the Dhaka Education Board issue digitally signed SSC and HSC certificates, and
lets anyone check one by QR code or by typing details. It is an ASP.NET Core 10 Web API in three tiers.

## Start here

| Question | Read |
|----------|------|
| What does the teacher ask for, and is it done? | [17 Assignment requirements](17_Assignment_Requirements.md) |
| What do we do next, and who does it? | [plan.md](../plan.md) |
| How does the system work **today**? | [03 System architecture](03_System_Architecture.md) and the [code maps](CODEMAPS/architecture.md) |
| How does it fit together, and how is it hosted? | [15 Three-tier architecture](15_Three_Tier_Architecture_Plan.md) |
| Why was it decided this way? | [Decision records](adr/README.md) |
| Where is it online, and how do I try it? | [18 Live site summary](18_Live_Site_Summary.md) |
| How do I call the API? | Swagger, on the [live API](https://deb-certverify-api.onrender.com/swagger), at `/swagger` on your own computer, or as the file [openapi.json](openapi.json). The rules behind it: [05 API design](05_API_Design.md) |
| How do I start it on my computer? | [Contributing](CONTRIBUTING.md) or [12 Deployment with Docker](12_Deployment.md) |

**Two ways to run it.** With Docker everything runs on one computer or server; this works today. The course demo is online: the pages on Vercel, the API on Render, and the database on MonsterASP.NET. [Document 18](18_Live_Site_Summary.md) gives the present state. Each page says which one it describes.

## The five pillars

| # | Pillar | What it answers | Start here |
|---|--------|-----------------|------------|
| 1 | Docs as Code | How these docs are written, reviewed and kept current | [01-docs-as-code](01-docs-as-code/README.md) |
| 2 | arc42 | The whole architecture as it is today, in 12 sections | [02-arc42](02-arc42/README.md) |
| 3 | C4 model | Diagrams: context → containers → components → code | [03-c4-model](03-c4-model/README.md) |
| 4 | ADR | Why each big decision was made | [adr](adr/README.md) |
| 5 | RTM | Requirement → design → code → test, and the gaps | [05-rtm](05-rtm/README.md) |

## All numbered documents

| # | Document | Kind |
|---|----------|------|
| 00 | [Changes from the proposal](00_Changes_From_Proposal.md) | Course document |
| 01 | [SRS and user stories](01_SRS_and_User_Stories.md) ([Word version](01_SRS_and_User_Stories.docx)) | Course document |
| 02 | [Database design](02_Database_Design_ERD.md) ([diagram](02_ERD_Diagram.html)) | Course document |
| 03 | [System architecture](03_System_Architecture.md) ([diagrams](03_Architecture_Diagrams.html)) | Course document |
| 04 | [Wireframes](04_Wireframes.html) | Course document |
| 05 | [API design](05_API_Design.md) | Course document |
| 06 | [Development workflow](06_Development_Workflow.md) | Course document |
| 09 | [Security checklist](09_Security_Checklist.md) | Guide |
| 10 | [Backup and restore](10_Backup_and_Restore.md) | Guide |
| 12 | [Deployment with Docker](12_Deployment.md) | Guide |
| 13 | [Postman collection](13_Postman.md) | Guide |
| 14 | [Solution research](14_Solution_Research.md): the options that were compared | Background |
| 15 | [Three-tier architecture](15_Three_Tier_Architecture_Plan.md): how the finished system works | Design |
| 16 | [Proposal traceability](16_Proposal_Traceability.md): every module of the proposal | Background |
| 17 | [Assignment requirements](17_Assignment_Requirements.md): every point of the assignment | Proof |
| 18 | [Live site summary](18_Live_Site_Summary.md): where it runs, what was checked, how to publish a new version | Guide |

For daily work: [Contributing](CONTRIBUTING.md), [Runbook](RUNBOOK.md) and the short [code maps](CODEMAPS/architecture.md).

## Status

| Generated | Commit | Scope |
|-----------|--------|-------|
| 2026-12-21 | `4aec440` | Whole repository |
| 2026-12-21 | `e35dbdd` | Deployment, backup, first accounts, API description, test count |
| 2026-12-22 | `1daa6b2` | Two sets of documents merged into one; decisions, assignment requirements and plan; Next.js public site |
| 2026-12-22 | `3e464ec` | All documents checked again: SQL Server, staff administration, revocation, audit log, Vercel |
| 2026-12-22 | `b408a72` | Bulk upload and preview (US-12): API design, ERD, ADR-0015, RTM, codemaps, plan |
| 2026-12-22 | `46c0ed0` | Bulk import (US-13): API design, ADR-0016, architecture §6.4, ERD, RTM, codemaps, plan, test counts |
| 2026-12-22 | `4eca3d9` | Batch approval (US-14): API design, ADR-0017, architecture §6.4 and §6.5, ERD, RTM, codemaps, plan, test counts |
| 2026-12-22 | `6751995` | The live site: document 18, ADR-0020 and every page about hosting; proposal traceability, plan, test counts |
| 2026-12-23 | `efd5ad3` | The API in Swagger: every endpoint, field, example and error; openapi.json, ADR-0021, API design, risk R-14 closed, Notion pages, test counts |
