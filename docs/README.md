# Certificate Verification Platform: documentation

A platform for the Dhaka Education Board to issue digitally signed SSC and HSC certificates, and for
anyone to verify them by QR code or by typing details. It is built with ASP.NET Core 10 and
PostgreSQL. What comes next, including the move to Next.js, is in [plan.md](../plan.md).

## The five pillars

| # | Pillar | What it answers | Start here |
|---|--------|-----------------|------------|
| 1 | Docs as Code | How these docs are written, reviewed and kept current | [01-docs-as-code](01-docs-as-code/README.md) |
| 2 | arc42 | The whole architecture, in 12 standard sections | [02-arc42](02-arc42/README.md) |
| 3 | C4 model | Architecture diagrams: context → containers → components → code | [03-c4-model](03-c4-model/README.md) |
| 4 | ADR (MADR) | Why each significant technical decision was made | [04-adr](04-adr/README.md) |
| 5 | RTM | Requirement → design → code → test, and the gaps | [05-rtm](05-rtm/README.md) |

## Where to start

| You are… | Read |
|----------|------|
| New to the project | [arc42 §1 Introduction](02-arc42/01-introduction-and-goals.md), then [C4 Level 1](03-c4-model/01-system-context.md) and [Level 2](03-c4-model/02-container.md) |
| About to build the next feature | [plan.md](../plan.md) and [Risks](02-arc42/11-risks-and-technical-debt.md) |
| About to change the code | [Docs as Code guide](01-docs-as-code/README.md) and [ADR index](04-adr/README.md) |
| Reviewing or testing | [Traceability matrix](05-rtm/README.md) |
| Running or deploying it | [Deployment with Docker](12_Deployment.md) and [arc42 §7 Deployment view](02-arc42/07-deployment-view.md) |

## Other documentation

The formal course documents, written before the code:

- [Changes from the proposal](00_Changes_From_Proposal.md): what differs from the client proposal and why
- [SRS and user stories](01_SRS_and_User_Stories.md): the requirements ([Word version](01_SRS_and_User_Stories.docx))
- [Database design](02_Database_Design_ERD.md): tables, rules and indexes ([diagram](02_ERD_Diagram.html))
- [System architecture](03_System_Architecture.md): the target design ([diagrams](03_Architecture_Diagrams.html))
- [Wireframes](04_Wireframes.html): the planned screens
- [API design](05_API_Design.md): endpoints and the signed QR format
- [Development workflow](06_Development_Workflow.md): branches, Definition of Done, testing
- [Security checklist](09_Security_Checklist.md): what was checked on 20 December 2026

Guides, written with the code:

- [Backup and restore](10_Backup_and_Restore.md): the scripts, the nightly job and a tested restore
- [Deployment with Docker](12_Deployment.md): run the whole platform on one machine
- [Postman collection](13_Postman.md): try every endpoint of the API

## Status

| Generated | Commit | Scope |
|-----------|--------|-------|
| 2026-12-21 | `4aec440` | Whole repository |
| 2026-12-21 | `e35dbdd` | Deployment, backup, first accounts, API description, test count |
