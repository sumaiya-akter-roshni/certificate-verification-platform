# 4. Solution Strategy

The main choices and why they fit the goals.

| Goal or problem | Approach | Decision |
|-----------------|----------|----------|
| Prove the Board issued a certificate | ES256 signature over a canonical payload, made at approval | [ADR-0001](../adr/0001-no-blockchain.md) |
| Show later changes to records | Rebuild and re-check the payload on every verification, compare it with the ledger; hash-chained ledger checked every night | [ADR-0001](../adr/0001-no-blockchain.md) |
| Issued records and the ledger cannot be changed | Triggers for issued certificates; SQL Server append-only ledger tables for the ledger and the audit log | [ADR-0009](../adr/0009-use-sql-server.md) |
| No single insider can issue a certificate | Maker–checker in code, for everyone including Super Admins | [§8 Authentication](08-crosscutting-concepts.md#authentication-and-authorisation) |
| Everything about an approval is saved, or nothing | One API, one database, one transaction | [ADR-0003](../adr/0003-three-tiers-clean-architecture.md) |
| Rules stay testable | Clean Architecture layers with dependency tests | [ADR-0003](../adr/0003-three-tiers-clean-architecture.md) |
| A stolen password is not enough | Mandatory authenticator code, lockout, single-use refresh tokens | [ADR-0013](../adr/0013-jwt-refresh-tokens-and-2fa.md) |
| Staff tokens stay out of browser scripts | The access token is kept only in memory; the refresh token is in an HttpOnly cookie | [ADR-0013](../adr/0013-jwt-refresh-tokens-and-2fa.md) |
| Private data stays private | The payload carries a salted digest of the private fields, not the fields | [ADR-0001](../adr/0001-no-blockchain.md) |
| One website for everything | Next.js built to static files that the API serves, for the public and the staff pages | [ADR-0010](../adr/0010-use-nextjs-static-files.md) |
| Run a free demo for the course | SQL Server in the code; the API on Render, the database on MonsterASP.NET, the pages on Vercel (online) | [ADR-0009](../adr/0009-use-sql-server.md), [ADR-0011](../adr/0011-host-demo-on-monsterasp.md), [ADR-0020](../adr/0020-api-on-render.md) |

**Evidence:** `src/CertVerify.Application/Certificates/ApproveCertificateHandler.cs`, `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs`, `src/CertVerify.Infrastructure/DependencyInjection.cs`, `web/lib/session.ts`
