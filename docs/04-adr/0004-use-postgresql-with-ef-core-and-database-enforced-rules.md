---
status: accepted
date: 2026-12-17
decision-makers: project maintainers
---

# Use PostgreSQL with EF Core and database-enforced rules

## Context and Problem Statement

Certificates, the ledger, audit logs and staff accounts are relational data with strict rules. A
bug in the application, or a person with a database connection, must not be able to break the most
important rules silently. Which database and access layer should be used, and where are the rules
enforced?

## Decision Drivers

* Relational data with foreign keys and unique constraints
* The ledger must be append-only
* Schema changes tracked in the repository
* PostgreSQL is named in the proposal

## Considered Options

* PostgreSQL 16 with EF Core 10, critical rules repeated as constraints, triggers and a limited role
* PostgreSQL 16 with EF Core 10, rules in C# only
* SQL Server with EF Core

## Decision Outcome

Chosen option: "PostgreSQL 16 with EF Core 10, critical rules repeated as constraints, triggers
and a limited role", because the database is then the last line of defence when the code is wrong.

### Consequences

* Good, because an issued certificate and a ledger row cannot be updated or deleted, even by
  buggy code.
* Good, because the `certverify_app` role has no update or delete right on ledger tables.
* Good, because the `xmin` column gives optimistic concurrency without an extra column.
* Bad, because triggers and roles live in raw SQL that EF Core does not check.
* Bad, because tests need a real PostgreSQL, so Docker must be running.

### Confirmation

`CertificateRulesTests.cs` and `LedgerAndKeyRulesTests.cs` test each rule against a real
PostgreSQL. `MigrationTests.cs` fails when the model and the migrations differ.

## Pros and Cons of the Options

### Rules in C# only

* Good, because there is one place to read the rules.
* Bad, because any other database client can bypass them.

### SQL Server with EF Core

* Good, because it is common in .NET projects (inferred).
* Bad, because licensing and container size are worse for a small self-hosted setup (inferred).

## More Information

Backfilled on 2026-12-21. Evidence: `src/CertVerify.Infrastructure/Persistence/DatabaseScripts.cs`,
`src/CertVerify.Infrastructure/Persistence/Configurations/CertificateConfiguration.cs`,
`docs/02_Database_Design_ERD.md` section 5.
