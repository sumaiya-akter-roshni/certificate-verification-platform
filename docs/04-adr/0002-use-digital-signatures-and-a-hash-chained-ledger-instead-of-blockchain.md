---
status: accepted
date: 2026-12-17
decision-makers: project maintainers
consulted: course supervisor
---

# Use digital signatures and a hash-chained ledger instead of blockchain

## Context and Problem Statement

Verifiers must be able to trust that the Board issued a certificate and that nobody changed it
afterwards. The project proposal (v1.0) planned a private Hyperledger Fabric network with 6–7
nodes for this. The course supervisor asked for a system without blockchain. What should create
the trust instead?

## Decision Drivers

* Supervisor instruction: no blockchain
* One issuer (the Board) writes all records
* Verification must also work offline in a mobile app
* A very small team has to build and run it

## Considered Options

* ECDSA P-256 signature per certificate plus a hash-chained ledger table in PostgreSQL
* Hyperledger Fabric private network, as in the proposal
* Hash stored in the database only, with no signature

## Decision Outcome

Chosen option: "ECDSA P-256 signature per certificate plus a hash-chained ledger table in
PostgreSQL", because it proves origin (signature) and shows later changes (hash chain) with one
API and one database, and the signed QR can be checked offline.

### Consequences

* Good, because a certificate row edited in the database fails verification as Tampered.
* Good, because the QR carries a compact JWS that a phone can check with only the public key.
* Good, because there are no blockchain nodes to run.
* Bad, because the ledger lives in one database, so its protection depends on database
  permissions, the nightly check and (later) a published daily Merkle root.
* Bad, because it differs from the proposal, so the client has to accept the change.

### Confirmation

`src/CertVerify.Verification` holds the signature format, `src/CertVerify.Domain/Ledger` the chain
rule. `CertificateJwsTests.cs`, `LedgerChainTests.cs` and `LedgerCheckTests.cs` cover them.

## Pros and Cons of the Options

### Hyperledger Fabric private network

* Good, because the ledger is copied to several nodes, so one administrator cannot rewrite it.
* Neutral, because consensus between organisations only helps when several organisations write.
* Bad, because it adds 6–7 nodes, a certificate authority and chaincode to operate.
* Bad, because verification does not work offline.
* Bad, because the supervisor ruled it out.

### Hash stored in the database only

* Good, because it is the simplest option.
* Bad, because someone who can edit the row can also recompute the hash (inferred).

## More Information

Backfilled on 2026-12-21. Evidence: `docs/00_Changes_From_Proposal.md`,
`docs/03_System_Architecture.md` section 9, `src/CertVerify.Verification/CertificateJws.cs`,
`src/CertVerify.Domain/Ledger/LedgerChain.cs`. The reasons are recorded in those documents; points
marked (inferred) are reconstructed.
