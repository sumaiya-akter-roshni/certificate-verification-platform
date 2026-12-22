# ADR-0012: Publish the end of the ledger every night, outside the database

**Date:** 2026-12-21, accepted 2026-12-22, for the course demo. The team confirms it by merging the pull request
**Status:** accepted and built: `.github/workflows/ledger-copy.yml`. It runs in a repository whose variable `API_URL` holds the address of the API
**Deciders:** project team

## Context

The nightly check compares the ledger with earlier checks, but those are stored in the same database. A person with full control of the database can rewrite the ledger, the certificates and the saved checks together, and nobody notices. SQL Server's ledger tables make this harder, not impossible ([ADR-0009](0009-use-sql-server.md)).

Every ledger row contains the hash of the row before it. So the last hash stands for the whole history. One copy of it in another place is enough to notice a rewrite.

## Decision

The API publishes the last ledger number and its hash at a public address. A scheduled GitHub Action reads it every night and saves it in the repository, on its own branch. It also asks again for the hash of the number it saved before. If that hash is different, the workflow fails and the team is told.

## Alternatives considered

### Daily Merkle root page ([US-26](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/26))
- **Pros:** a verifier can check one certificate against the published value.
- **Cons:** more code. Kept only in our own database, it has the same gap.
- **Why not:** not first. It can be added on top later. *Added later in S14: the roots are published at `GET /api/v1/public/ledger/roots`; the nightly copy of this decision still protects them.*

### SQL Server's own digest storage
- **Pros:** built in.
- **Cons:** on SQL Server it [works only with Azure Storage](https://learn.microsoft.com/en-us/sql/relational-databases/security/ledger/ledger-digest-management). In our test, the built-in check did not notice a replaced ledger table.
- **Why not:** one more account, and the gap stays.

### Do nothing
- **Pros:** no work.
- **Cons:** the gap stays.
- **Why not:** the case against a blockchain ([document 00](../00_Changes_From_Proposal.md), section 2) rests on a value that is published outside.

## Consequences

**Easier**
- A rewritten history is found the next night, even when the attacker controls the whole database.
- The same visit wakes the sleeping demo site, so the nightly check runs ([ADR-0011](0011-host-demo-on-monsterasp.md)).

**Harder**
- One more public endpoint, and one workflow to keep alive.

**Risks**
- Rows added after the last saved copy are not protected until the next one.
- A person who controls the API program, and not only the database, can publish false values.
- GitHub may [delay or drop](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows) a scheduled run. Look at the date of the last saved copy.
- The repository is private, so only the team sees the copies. For outsiders, the list must be public.
