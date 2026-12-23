# arc42: architecture of the Certificate Verification Platform

> **Written for commit `39b5265`, 22 December 2026.** It describes the code at that commit. For the short overview read [document 03](../03_System_Architecture.md) and the [code maps](../CODEMAPS/architecture.md).

The platform lets the Dhaka Education Board issue SSC and HSC certificates that carry a digital
signature, and lets anyone verify one in seconds. An ASP.NET Core API holds all rules, sends the
Next.js pages for the staff and the public, and checks the ledger every night. The database is
SQL Server 2025. What is planned next is in [plan.md](../../plan.md).

| § | Section | Summary |
|---|---------|---------|
| 1 | [Introduction and goals](01-introduction-and-goals.md) | Issue, sign, revoke and verify certificates; security comes first |
| 2 | [Constraints](02-architecture-constraints.md) | .NET 10, SQL Server 2025, no blockchain, course project |
| 3 | [Context and scope](03-context-and-scope.md) | Four staff roles, public verifiers, one email server |
| 4 | [Solution strategy](04-solution-strategy.md) | Signatures plus a hash chain, one API for all clients |
| 5 | [Building block view](05-building-block-view.md) | The projects in `src/`, the pages in `web/`, and what each owns |
| 6 | [Runtime view](06-runtime-view.md) | Approval, revocation, verification, login and refresh, nightly check |
| 7 | [Deployment view](07-deployment-view.md) | Docker Compose on one machine; the demo is online on Render, MonsterASP.NET and Vercel |
| 8 | [Crosscutting concepts](08-crosscutting-concepts.md) | Auth, transactions, errors, headers, testing |
| 9 | [Architecture decisions](09-architecture-decisions.md) | Twenty-one records; three are superseded |
| 10 | [Quality requirements](10-quality-requirements.md) | Eight scenarios with their measures |
| 11 | [Risks and technical debt](11-risks-and-technical-debt.md) | Fixed faults, open risks and accepted risks |
| 12 | [Glossary](12-glossary.md) | Domain and technical terms |

**Quick tour (10 minutes):** §1, §3, §4 and §5.
