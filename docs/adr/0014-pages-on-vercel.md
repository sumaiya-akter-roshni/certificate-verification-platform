# ADR-0014: Vercel sends the pages and passes the API calls on

**Date:** 2026-12-22, for the course demo. The team confirms it by merging the pull request
**Status:** accepted and online
**Changes:** [ADR-0010](0010-use-nextjs-static-files.md) and [ADR-0011](0011-host-demo-on-monsterasp.md), for the demo only. With Docker, the API still sends the pages itself
**Deciders:** project team

## Context

The pages are static files, and the API runs on a free host with 256 MB of memory that sleeps after three hours. The pages should be on Vercel, the API and the database on MonsterASP.NET. These are two addresses, but the staff login keeps its refresh token in a cookie with `SameSite=Strict`, which a browser sends only to the address of the page.

## Decision

Vercel sends the files of `web/` and passes every call to `/api/…` and `/.well-known/certificate-keys` on to the API. For the browser there is one address. The rules are in `web/vercel.json`; the address of the API is the variable `API_ORIGIN`.

Two things need care, because the API now sees Vercel instead of the visitor:

- **Address of the visitor.** Request limits and the log need it. Vercel sends it in `X-Vercel-Forwarded-For`, but anybody could send that header straight to the API. So Vercel also adds a secret (`ORIGIN_SECRET`), and the API believes the address only when its own setting `ReverseProxy:Secret` is the same.
- **Origin check.** `refresh` and `logout` refuse requests from other websites. They accept the API's own address and `Verification:PublicBaseUrl`, which is the address on Vercel.

Vercel cannot make the content policy that the API makes for each page. `web/scripts/vercel-csp.mjs` writes it into the pages when they are built.

## Alternatives considered

### The API sends the pages too (ADR-0010)
- **Pros:** one address, one host, nothing to pass on.
- **Cons:** the first visitor waits until the sleeping program has started before any page appears.
- **Why not:** the project wants the frontend on Vercel. It stays the way with Docker.

### Pages on Vercel that call the API directly
- **Pros:** no request goes through Vercel.
- **Cons:** needs CORS, and a cookie that is sent across websites. Browsers block such cookies more and more, and it opens the door for forged requests.
- **Why not:** weaker login.

## Consequences

**Easier**
- The pages appear at once, also when the API sleeps. HTTPS for the pages needs no ticket.

**Harder**
- Two hosts, two sets of settings, and a secret that must be the same on both.
- Every API call takes one more step.

**Risks**
- The QR codes contain the address on Vercel. It must be final before the first certificate.
- Vercel's free plan is for personal, non-commercial projects. A real installation uses Docker or an own plan.
- If `ORIGIN_SECRET` is missing, all visitors share one request limit.
- Checked on Vercel on 22 December 2026: the `Origin` header arrives unchanged, so a session call from another website is refused (403). The login cookie and the visitor's address were not part of that check.
