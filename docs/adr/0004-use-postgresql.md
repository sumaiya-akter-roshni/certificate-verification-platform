# ADR-0004: PostgreSQL as the database

**Date:** 2026-12-17 (written down on 2026-12-21)
**Status:** superseded by [ADR-0009](0009-use-sql-server.md). The code uses PostgreSQL until step 2 of the [plan](../../plan.md) is done.
**Deciders:** project team

## Context

The platform needs a relational database with transactions, unique rules and triggers. The proposal also named PostgreSQL.

## Decision

We use PostgreSQL 16 through EF Core 10.

## Alternatives considered

### SQL Server
- **Pros:** Microsoft's own database for .NET.
- **Cons:** none was written down at the time.
- **Why not:** PostgreSQL is free, runs well in Docker, has good EF Core support, and has the types `jsonb` and `inet`.

## Consequences

**Easier**
- Backup, restore and tests run with free tools in Docker.

**Harder**
- Some code works only on PostgreSQL: the triggers, the ledger lock, the certificate counter, the row version, and the `jsonb` and `inet` columns. The list is in the [data code map](../CODEMAPS/data.md).

**Risks**
- The ledger is protected by triggers and by the rights of the application user. The owner of the tables can switch the triggers off.
