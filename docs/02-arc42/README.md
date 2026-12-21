# arc42: architecture of the Certificate Verification Platform

The platform lets the Dhaka Education Board issue SSC and HSC certificates that carry a digital
signature, and lets anyone verify one in seconds. An ASP.NET Core API holds all rules. Two Blazor
sites use it: one for staff, one for the public. A worker checks the ledger every night. These pages
describe the code at commit `e35dbdd`; what is planned next is in [plan.md](../../plan.md).

| § | Section | Summary |
|---|---------|---------|
| 1 | [Introduction and goals](01-introduction-and-goals.md) | Issue, sign and verify certificates; security comes first |
| 2 | [Constraints](02-architecture-constraints.md) | .NET 10, no blockchain, course project |
| 3 | [Context and scope](03-context-and-scope.md) | Four staff roles, public verifiers, one email server |
| 4 | [Solution strategy](04-solution-strategy.md) | Signatures plus a hash chain, one API, server-side web clients |
| 5 | [Building block view](05-building-block-view.md) | Nine projects in `src/` and what each owns |
| 6 | [Runtime view](06-runtime-view.md) | Approval, verification, login and refresh, nightly check |
| 7 | [Deployment view](07-deployment-view.md) | Local setup only; no container or CI files yet |
| 8 | [Crosscutting concepts](08-crosscutting-concepts.md) | Auth, transactions, errors, headers, testing |
| 9 | [Architecture decisions](09-architecture-decisions.md) | Thirteen records; four are decided but not built |
| 10 | [Quality requirements](10-quality-requirements.md) | Eight scenarios with their measures |
| 11 | [Risks and technical debt](11-risks-and-technical-debt.md) | Ledger, audit and key gaps to close before new features |
| 12 | [Glossary](12-glossary.md) | Domain and technical terms |

**Quick tour (10 minutes):** §1, §3, §4 and §5.
