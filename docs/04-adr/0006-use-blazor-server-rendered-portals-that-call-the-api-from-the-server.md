---
status: accepted
date: 2026-12-17
decision-makers: project maintainers
---

# Use Blazor server-rendered portals that call the API from the server

## Context and Problem Statement

Staff need an admin portal and verifiers need a public site. Both use the API. Which web
technology is used, and does the browser talk to the API directly?

## Decision Drivers

* One language across the stack, matching the course
* Tokens must not be readable by scripts in the browser
* The public result page must load fast and work without a login

## Considered Options

* Two Blazor Web Apps, statically rendered, that call the API from their own server
* Next.js with Tailwind CSS, as in the proposal
* A browser single-page app that calls the API directly

## Decision Outcome

Chosen option: "Two Blazor Web Apps, statically rendered, that call the API from their own
server", because the C# code stays in one language and the browser never holds an API token.

### Consequences

* Good, because access and refresh tokens stay inside an encrypted, HttpOnly cookie.
* Good, because the API needs no CORS.
* Good, because admin and public sites can run on different hosts.
* Bad, because the portal must pass the visitor's IP on, or all visitors share one rate limit.
* Bad, because the refresh lock and cache are in memory, so more than one admin portal instance
  needs extra work.

### Confirmation

No page sets a render mode, and `StaffApi.cs` and `VerifyApi.cs` are the only places that call the
API. `PortalSecurityTests.cs` and `AdminPortalTests.cs` check headers, cookies and forms.

## Pros and Cons of the Options

### Next.js with Tailwind CSS

* Good, because it was the choice in the proposal.
* Bad, because it adds a second language and build chain.

### Browser single-page app

* Good, because the portal needs no server of its own.
* Bad, because tokens or cookies would be exposed to browser scripts and CORS would be needed.

## More Information

Backfilled on 2026-12-21. Evidence: `src/CertVerify.AdminPortal/Program.cs`,
`src/CertVerify.AdminPortal/Auth/PortalSession.cs`, `src/CertVerify.PublicPortal/Program.cs`,
`docs/03_System_Architecture.md` section 9. A replacement is proposed in
[ADR-0007](0007-use-nextjs-for-the-web-frontends.md).
