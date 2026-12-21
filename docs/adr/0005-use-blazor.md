# ADR-0005: Blazor for both websites

**Date:** 2026-12-17 (written down on 2026-12-21)
**Status:** superseded by [ADR-0010](0010-use-nextjs-static-files.md). The public site is Next.js already; the staff site uses Blazor until step 10 of the [plan](../../plan.md) is done.
**Deciders:** project team

## Context

The platform needs two websites: one for the public and one for Board staff. The proposal planned Next.js with Tailwind CSS. The course is about .NET.

## Decision

Both websites are Blazor apps that make their pages on the server. They call the API over HTTP and never touch the database.

## Alternatives considered

### Next.js (React)
- **Pros:** named in the proposal; a large community.
- **Cons:** a second language, TypeScript.
- **Why not:** one language for the whole system, which fits an Advanced .NET course.

## Consequences

**Easier**
- The staff login tokens stay on the server. The browser only holds an encrypted cookie.
- The staff endpoints of the API are not open to the internet.

**Harder**
- Each website is its own server program, with its own memory and its own place to run.
- The websites were meant to share C# classes with the API. In practice they reference only `CertVerify.WebDefaults` and keep their own copies of the API's answers.

**Risks**
- None that is special to this choice.
