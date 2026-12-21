# ADR-0003: One API in three tiers, with Clean Architecture references

**Date:** 2026-12-17 (written down on 2026-12-21)
**Status:** accepted
**Deciders:** project team

## Context

The team is small, there is one database, and a few thousand checks a day fit on one server. The rules, for example "nobody approves their own draft", must be easy to test and hard to go around.

## Decision

One API holds all rules. The code has three tiers: Presentation, Business Logic and Data Access ([document 03, section 4.1](../03_System_Architecture.md#41-the-same-code-as-a-3-tier-architecture)). Business Logic owns the interfaces and Data Access implements them, so the rules never depend on the database.

## Alternatives considered

### Microservices
- **Pros:** each part can be deployed and scaled alone.
- **Cons:** calls over the network, several deployments, and transactions across services.
- **Why not:** no benefit for this size of team and load.

### Classic 3-tier references
- **Pros:** simpler to explain: Business Logic references Data Access.
- **Cons:** the rules cannot be tested without the database code.
- **Why not:** the turned-around reference costs little and keeps the rules free.

## Consequences

**Easier**
- The rules are tested in seconds, without a database.
- A database change stays mostly in one project. In a trial move to SQL Server, 11 of the 16 changed files were in `CertVerify.Infrastructure`.

**Harder**
- New developers must learn why the arrow between Infrastructure and Application points "up".

**Risks**
- A wrong project reference would break the tiers quietly. `LayerDependencyTests` fails when that happens.

**Note, 22 December 2026:** one exception is on purpose. The login rules (lockout, a refresh token that works once, how long an invitation lasts) are in `CertVerify.Infrastructure/Identity/AuthService.cs` and `StaffAccounts.cs`, next to ASP.NET Core Identity. They are built on Identity's `UserManager`, which belongs to Data Access, so moving them would mean a copy of Identity's interface in Business Logic. They are tested against a real database (`SessionTests`, `LoginTests`). Every other rule is in `CertVerify.Application`.
