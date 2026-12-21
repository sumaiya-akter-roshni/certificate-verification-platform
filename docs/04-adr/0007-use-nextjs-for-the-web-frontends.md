---
status: proposed
date: 2026-12-21
decision-makers: project maintainers
consulted: course supervisor (confirmation still needed)
---

# Use Next.js for the web frontends

## Context and Problem Statement

The project owner wants ASP.NET Core for the backend and Next.js for the frontend, which is also
what the client proposal named for the web portal. Today two Blazor portals exist
([ADR-0006](0006-use-blazor-server-rendered-portals-that-call-the-api-from-the-server.md)). They have
about ten screens, and most admin features are still to be built. How is Next.js introduced without
losing the security the portals have now?

## Decision Drivers

* Owner's decision: ASP.NET Core API, Next.js frontend
* The client proposal names Next.js and Tailwind CSS
* The browser must never hold an API token
* The admin site must be restrictable on the network
* Refresh tokens are single-use, and reuse ends every session of the user
* The SRS lists ".NET 10 and C#" as a course requirement

## Considered Options

* Two Next.js apps (public and admin) in one workspace, calling the API only from their servers
* One Next.js app with route groups for public and admin
* A Next.js or React browser app that calls the API directly
* Keep Blazor

## Decision Outcome

Chosen option: "Two Next.js apps (public and admin) in one workspace, calling the API only from
their servers", because it keeps the token handling and network separation of today's portals.

### Consequences

* Good, because the API keeps running unchanged and needs no CORS.
* Good, because the admin restriction is a separate host, not a check inside one app.
* Good, because the frontend matches the client proposal again.
* Bad, because the project now has two languages and two build chains.
* Bad, because the TypeScript types must be generated from the API contract, and the API does not
  describe its response types yet.
* Bad, because the token refresh, cookie, header and form protections must be built again and tested.
* Neutral, because forms are protected by an origin check and a `SameSite=Strict` cookie instead of the
  anti-forgery tokens that NFR-SEC-06 names. The SRS text must change.
* Neutral, because an installable web page loads its key list from the site instead of having the keys built in
  (FR-MOB-02). Someone who controls the web server could then deceive the offline check too.

### Confirmation

Each Blazor portal is deleted in the pull request in which its Next.js replacement passes the same
behaviour checks as `tests/CertVerify.Portals.Tests`. No browser request goes to the API.

## Pros and Cons of the Options

### One Next.js app with route groups

* Good, because there is one build and one deployment.
* Bad, because public visitors reach the same server that holds staff sessions.

### Browser app that calls the API directly

* Good, because there is no web server in between.
* Bad, because tokens reach the browser and the API needs CORS.

### Keep Blazor

* Good, because it works today and stays in one language.
* Good, because it meets the course requirement without a question.
* Bad, because it is not what the owner and the client proposal ask for.

## More Information

The status becomes `accepted` when the course supervisor confirms a TypeScript frontend. ADR-0006 is marked as
superseded when the last Blazor portal is deleted. The steps are in [plan.md](../../plan.md).
