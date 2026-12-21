---
status: accepted
date: 2026-12-17
decision-makers: project maintainers
---

# Use JWT access tokens with rotating refresh tokens and mandatory 2FA

## Context and Problem Statement

Only Board staff may create, approve and download certificates. A stolen password must not be
enough to enter, and a stolen session must stop working quickly. How do staff sign in to an API
that more than one client uses?

## Decision Drivers

* A stolen password alone must not open an account (US-02)
* The API serves more than one client
* Logout and theft detection must work on the server

## Considered Options

* ASP.NET Core Identity, authenticator-app 2FA, 15-minute JWT and single-use refresh tokens
* Cookie sessions issued by the API
* External identity provider (OpenID Connect)

## Decision Outcome

Chosen option: "ASP.NET Core Identity, authenticator-app 2FA, 15-minute JWT and single-use refresh
tokens", because it needs no other service, and rotation shows when a token was copied.

### Consequences

* Good, because every account must set up 2FA before it gets any token.
* Good, because only a hash of each refresh token is stored.
* Good, because reusing an old refresh token ends all sessions of that user.
* Bad, because a client that refreshes twice in parallel looks like a thief. Every client must
  make sure one refresh token is used only once.
* Bad, because a deactivated user keeps API access until the current JWT expires, at most
  15 minutes (inferred from the token check, which does not read the database).

### Confirmation

`LoginTests.cs`, `SessionTests.cs` and `TwoFactorSetupTests.cs` cover login, rotation, reuse and
setup.

## Pros and Cons of the Options

### Cookie sessions issued by the API

* Good, because revocation is immediate.
* Bad, because a mobile or separate web client handles bearer tokens more easily (inferred).

### External identity provider

* Good, because login security is run by specialists.
* Bad, because it adds an outside service and cost to a small system (inferred).

## More Information

Backfilled on 2026-12-21. Evidence: `src/CertVerify.Infrastructure/Identity/AuthService.cs`,
`src/CertVerify.Infrastructure/Identity/TokenService.cs`, `docs/05_API_Design.md` sections 1 and
2.1. The options not chosen were not recorded; points marked (inferred) are reconstructed.
