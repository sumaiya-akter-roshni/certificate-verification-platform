# 4. Solution Strategy

The main choices and why they fit the goals.

| Goal or problem | Approach | Decision |
|-----------------|----------|----------|
| Prove the Board issued a certificate | ES256 signature over a canonical payload, made at approval | [ADR-0002](../04-adr/0002-use-digital-signatures-and-a-hash-chained-ledger-instead-of-blockchain.md) |
| Show later changes to records | Rebuild and re-check the payload on every verification; hash-chained ledger checked every night | [ADR-0002](../04-adr/0002-use-digital-signatures-and-a-hash-chained-ledger-instead-of-blockchain.md) |
| No single insider can issue a certificate | Maker–checker in code and as a database check constraint | [ADR-0004](../04-adr/0004-use-postgresql-with-ef-core-and-database-enforced-rules.md) |
| Everything about an approval is saved, or nothing | One API, one database, one transaction | [ADR-0003](../04-adr/0003-use-aspnet-core-with-a-clean-architecture-modular-monolith.md) |
| Rules stay testable | Clean Architecture layers with dependency tests | [ADR-0003](../04-adr/0003-use-aspnet-core-with-a-clean-architecture-modular-monolith.md) |
| A stolen password is not enough | Mandatory authenticator code, lockout, single-use refresh tokens | [ADR-0005](../04-adr/0005-use-jwt-access-tokens-with-rotating-refresh-tokens-and-mandatory-2fa.md) |
| Tokens stay out of browser scripts | Web clients render on the server and call the API from there | [ADR-0006](../04-adr/0006-use-blazor-server-rendered-portals-that-call-the-api-from-the-server.md) |
| Private data stays private | The payload carries a salted digest of the private fields, not the fields | [ADR-0002](../04-adr/0002-use-digital-signatures-and-a-hash-chained-ledger-instead-of-blockchain.md) |
| Move the web frontends to Next.js | Replace the Blazor portals, keep the API and the server-side calling pattern | [ADR-0007](../04-adr/0007-use-nextjs-for-the-web-frontends.md), proposed |

**Evidence:** `src/CertVerify.Application/Certificates/ApproveCertificateHandler.cs`, `src/CertVerify.Application/PublicVerify/VerifyCertificateHandler.cs`, `src/CertVerify.Infrastructure/DependencyInjection.cs`
