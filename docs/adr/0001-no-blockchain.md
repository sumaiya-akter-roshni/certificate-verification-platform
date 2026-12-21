# ADR-0001: Digital signatures and a hash-chained ledger, no blockchain

**Date:** 2026-12-17 (written down on 2026-12-21)
**Status:** accepted
**Deciders:** project team, after the course teacher's instruction

## Context

The proposal planned a private blockchain: Hyperledger Fabric with 4 peer nodes, 2–3 ordering nodes, chaincode and a certificate authority. The course teacher asked for a .NET system without a blockchain.

Only one organisation, the Board, issues certificates. A verifier needs to know two things: that the Board issued the certificate, and that nobody changed it afterwards.

## Decision

The Board's private key signs every certificate. Every issue and revoke event becomes a row in a ledger table that also holds the hash of the row before it. A nightly job checks the whole chain.

## Alternatives considered

### Hyperledger Fabric
- **Pros:** every organisation that takes part keeps its own copy of the record.
- **Cons:** 6 to 7 nodes and a certificate authority to run, for one issuer. Its [client libraries](https://hyperledger-fabric.readthedocs.io/en/latest/sdk_chaincode.html) are for Go, Node.js and Java, not for .NET.
- **Why not:** the teacher's instruction, and one issuer needs no agreement between several parties.

## Consequences

**Easier**
- Few parts to run, all in C# and SQL.
- A phone can check a signature without internet.

**Harder**
- There are no independent copies. Trust rests on one private key and one database.

**Risks**
- A person with full control of the database could rewrite the ledger and its saved checks together. [ADR-0012](0012-publish-ledger-head.md) proposes an answer.
- A stolen private key could sign fakes. A key vault and changing the key ([US-25](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/25)) are planned.
