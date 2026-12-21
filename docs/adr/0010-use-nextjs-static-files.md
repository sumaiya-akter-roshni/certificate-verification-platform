# ADR-0010: Next.js, built to static files that the API serves

**Date:** 2026-12-21, accepted 2026-12-22, for the course demo. The team confirms it by merging the pull request
**Status:** accepted. The public pages were built in [#56](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/56), the staff pages in [#57](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/57)
**Replaces:** [ADR-0005](0005-use-blazor.md)
**Deciders:** project team. The [assignment](../17_Assignment_Requirements.md) allows any frontend framework, so TypeScript is fine.

## Context

The proposal planned Next.js, and it is the wish for the next version. The planned free hosting allows one website with 256 MB of memory. A Node.js server next to the API does not fit there.

All pages of this project get their data from the API, so none of them needs a server of its own.

## Decision

The folder `web/` holds one Next.js app in TypeScript with Tailwind CSS, for the public and the staff. It is built to [static files](https://nextjs.org/docs/app/guides/static-exports) (`output: 'export'`). The API serves these files from its own address.

## Alternatives considered

### Keep Blazor
- **Pros:** built and tested; one language.
- **Cons:** two more server programs to host.
- **Why not:** Next.js is what the project wants, and what the proposal promised.

### Next.js with its own Node.js server
- **Pros:** every Next.js feature works, and the login tokens never reach the browser.
- **Cons:** a second program that needs memory and a second website.
- **Why not:** it does not fit in the free plan. On an own server with Docker, it is the safer choice.

### Next.js on another host, for example Vercel
- **Pros:** free, and made for Next.js.
- **Cons:** pages and API have different addresses. The browser would not send the login cookie (`SameSite=Strict`), so the cookie rule must be weakened and CORS switched on.
- **Why not:** more parts and less safety.

## Consequences

**Easier**
- One program to deploy, and the login cookie keeps working, because pages and API have the same address.
- The page behind a QR link can read the signed data after the `#` and have it checked. The old Blazor page could not, so a changed QR code was not noticed there.

**Harder**
- Two languages in the project.
- Some Next.js features do not work in static files: server actions, its own redirects and headers, and image optimisation. The address `/v/<token>` needs a rule in the API.
- The staff pages and their tests must be made again.

**Risks**
- The staff endpoints become reachable from the internet; today Nginx opens only the public ones. Login, 2FA, roles and rate limits then stand alone, so they need a review before the release.
