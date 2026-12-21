---
status: accepted
date: 2026-12-17
decision-makers: project maintainers
---

# Use ASP.NET Core with a Clean Architecture modular monolith

## Context and Problem Statement

The platform needs one place for its business rules: drafts, maker–checker approval, signing, the
ledger and public verification. Several clients (admin portal, public portal, later a mobile app)
use the same rules. The proposal named NestJS; the course is about advanced .NET. How should the
backend be built and divided?

## Decision Drivers

* Course requirement: .NET and C#
* Approval must save the number, signature, ledger entry and audit row in one transaction
* Small team, one database, modest load
* Rules must be testable without a web server

## Considered Options

* One ASP.NET Core 10 API with Clean Architecture layers, plus a separate worker process
* Microservices
* NestJS, as in the proposal

## Decision Outcome

Chosen option: "One ASP.NET Core 10 API with Clean Architecture layers, plus a separate worker
process", because everything that must be saved together stays in one process and one database
transaction, and the layers keep the rules testable.

### Consequences

* Good, because approval is one local transaction (`ApproveCertificateHandler.cs`).
* Good, because `CertVerify.Verification` has no dependencies and can be shared with other clients.
* Good, because slow jobs can run in `CertVerify.Worker` without slowing verification.
* Bad, because all business features scale and deploy together.

### Confirmation

A `LayerDependencyTests.cs` test in each layer's test project fails when a layer references a
layer it should not know.

## Pros and Cons of the Options

### Microservices

* Good, because parts can be deployed on their own.
* Bad, because approval would become a distributed transaction.
* Bad, because the load does not need it.

### NestJS

* Good, because it was named in the proposal and shares a language with a Next.js frontend.
* Bad, because it does not meet the course requirement.

## More Information

Backfilled on 2026-12-21. Evidence: `CertVerify.sln`, `global.json`,
`docs/03_System_Architecture.md` sections 1, 4 and 9.
