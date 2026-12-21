# 4. Solution Strategy

The main choices and why they fit the goals.

| Goal or problem | Approach | Decision |
|-----------------|----------|----------|
| Prove the Board issued a certificate | ES256 signature over a canonical payload, made at approval | [ADR-0001](../adr/0001-no-blockchain.md) |
| Show later changes to records | Rebuild and re-check the payload on every verification; hash-chained ledger checked every night | [ADR-0001](../adr/0001-no-blockchain.md) |
| No single insider can issue a certificate | Maker–checker in code and as a database check constraint | [ADR-0004](../adr/0004-use-postgresql.md) |
| Everything about an approval is saved, or nothing | One API, one database, one transaction | [ADR-0003](../adr/0003-three-tiers-clean-architecture.md) |
| Rules stay testable | Clean Architecture layers with dependency tests | [ADR-0003](../adr/0003-three-tiers-clean-architecture.md) |
| A stolen password is not enough | Mandatory authenticator code, lockout, single-use refresh tokens | [ADR-0013](../adr/0013-jwt-refresh-tokens-and-2fa.md) |
| Staff tokens stay out of browser scripts | The staff site renders on the server and calls the API from there | [ADR-0005](../adr/0005-use-blazor.md) |
| Private data stays private | The payload carries a salted digest of the private fields, not the fields | [ADR-0001](../adr/0001-no-blockchain.md) |
| Move the web frontends to Next.js | Static files that the API serves. Built for the public site; the staff site follows | [ADR-0010](../adr/0010-use-nextjs-static-files.md) |
| Run a free demo for the course | SQL Server and one website on MonsterASP.NET (decided, not built) | [ADR-0009](../adr/0009-use-sql-server.md), [ADR-0011](../adr/0011-host-demo-on-monsterasp.md) |

**Evidence:** `src/CertVerify.Application/Certificates/ApproveCertificateHandler.cs`, `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs`, `src/CertVerify.Infrastructure/DependencyInjection.cs`
