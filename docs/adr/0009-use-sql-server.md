# ADR-0009: SQL Server with append-only ledger tables

**Date:** 2026-12-21, accepted 2026-12-22, for the course demo. The team confirms it by merging the pull request
**Status:** accepted and built
**Replaces:** [ADR-0004](0004-use-postgresql.md)
**Deciders:** project team

## Context

SQL Server is the wish for the next version of the project. The planned hosting does not force it: the free plan also offers PostgreSQL 18.

The main technical gain is a better protected ledger. Before, triggers guarded it, and the owner of the tables could switch them off.

## Decision

The database moves to SQL Server 2025. `LedgerEntries`, `LedgerChecks` and `AuditLogs` become [append-only ledger tables](https://learn.microsoft.com/en-us/sql/relational-databases/security/ledger/ledger-append-only-ledger-tables), a built-in feature. The column with the QR token becomes case-sensitive.

## Alternatives considered

### Stay on PostgreSQL
- **Pros:** no work; the tests and backup scripts stay as they are.
- **Cons:** the owner of the tables can switch off the ledger triggers.
- **Why not:** SQL Server is what the project wants. Staying would have saved step 2 of the [plan](../../plan.md).

## Consequences

**Easier**
- `UPDATE`, `DELETE` and `TRUNCATE` on the ledger are refused for everyone, also for the administrator (tested on SQL Server 2025).

**Harder**
- 16 source files change, and the migrations start again from the first one. In a trial copy, all 141 API tests that do not concern PostgreSQL backups passed.
- The backup scripts and their 8 tests work only with PostgreSQL. They must be replaced.
- EF Core cannot create ledger tables, so the migration contains plain SQL. A ledger table can never become a normal table again.

**Risks**
- The owner of the database can still drop the ledger table and make a new one with the same name and other rows. SQL Server keeps the old table and lists it in `sys.ledger_table_history`, but in our test its own check against an older digest did not notice the change. [ADR-0012](0012-publish-ledger-head.md) closes this gap.
