# arc42: architecture of the Certificate Verification Platform

> **Written for commit `1daa6b2`, 22 December 2026.** Since then two things changed, and these pages still show them the old way:
> the database is **SQL Server 2025**, not PostgreSQL, and the staff pages are **Next.js in `web/`**, not the Blazor program
> `CertVerify.AdminPortal`, which is deleted. For today's state read [document 03](../03_System_Architecture.md) and the [code maps](../CODEMAPS/architecture.md).

The platform lets the Dhaka Education Board issue SSC and HSC certificates that carry a digital
signature, and lets anyone verify one in seconds. An ASP.NET Core API holds all rules. Two sites use it:
Blazor for the staff, Next.js for the public. A worker checks the ledger every night. These pages
describe the code at commit `1daa6b2`; what is planned next is in [plan.md](../../plan.md).

| § | Section | Summary |
|---|---------|---------|
| 1 | [Introduction and goals](01-introduction-and-goals.md) | Issue, sign and verify certificates; security comes first |
| 2 | [Constraints](02-architecture-constraints.md) | .NET 10, no blockchain, course project |
| 3 | [Context and scope](03-context-and-scope.md) | Four staff roles, public verifiers, one email server |
| 4 | [Solution strategy](04-solution-strategy.md) | Signatures plus a hash chain, one API for all clients |
| 5 | [Building block view](05-building-block-view.md) | The projects in `src/`, the pages in `web/`, and what each owns |
| 6 | [Runtime view](06-runtime-view.md) | Approval, verification, login and refresh, nightly check |
| 7 | [Deployment view](07-deployment-view.md) | Docker Compose on one machine; no server and no CI yet |
| 8 | [Crosscutting concepts](08-crosscutting-concepts.md) | Auth, transactions, errors, headers, testing |
| 9 | [Architecture decisions](09-architecture-decisions.md) | Thirteen records; three are decided but not built, one is half built |
| 10 | [Quality requirements](10-quality-requirements.md) | Eight scenarios with their measures |
| 11 | [Risks and technical debt](11-risks-and-technical-debt.md) | Ledger, audit and key gaps to close before new features |
| 12 | [Glossary](12-glossary.md) | Domain and technical terms |

**Quick tour (10 minutes):** §1, §3, §4 and §5.
