# ADR-0021: Describe the API in the code, next to what it describes

**Date:** 2026-12-23. The team confirms it by merging the pull request
**Status:** accepted and built
**Deciders:** project team

## Context

Swagger listed all 56 endpoints, but it explained little: none of the 62 parameters and none of the 288 fields had a word about it, no body had an example, and an error was one general sentence without its code. A reader needed [document 05](../05_API_Design.md) beside it. That document is written by hand, and it was no longer right: 8 error codes were missing, and two built features stood under "not built yet". The risk was known as [R-14](../02-arc42/11-risks-and-technical-debt.md).

## Decision

The words live in the code, next to what they describe. .NET 10 copies them into the API description (OpenAPI) when it builds.

- **By hand:** the `///` comments on the method of an endpoint, and on the types it takes and answers. Where the endpoint is mapped, `Takes`, `Answers` and `MayAnswer` name an example and every error.
- **From the program:** who may call an endpoint comes from its role policy, and the request limits come from the settings. An error answer and its description come from one object (`ProblemType`). The examples are objects of the real types. So these cannot say something else than the API does.
- **Tests:** everything has an explanation and an example. The API tests compare every answer that they get with the description: status, headers, error code and fields. The examples are sent as they are and must work.
- **A file:** [openapi.json](../openapi.json) holds the whole description. A test writes it again when it changed, so a pull request shows what changes for the callers.
- **On a server** the page is off. The setting `Swagger:Enabled` switches it on. On the live demo it is on, because every student there is made up.

## Alternatives considered

### Write the OpenAPI file by hand, before the code
- **Pros:** the callers can agree on it before anything is built.
- **Cons:** it is thousands of lines, and the code can differ from it.
- **Why not:** the API is built already.

### Attributes or a chain of `WithDescription(...)` on every endpoint
- **Pros:** no build setting is needed.
- **Cons:** long texts between the routes, and nothing for the fields without one more package.
- **Why not:** a comment does the same, and a programmer reads it in the editor too.

### Keep the details in document 05 only
- **Pros:** nothing to build.
- **Cons:** nobody can try a request there, and nothing fails when it is out of date.
- **Why not:** that is how it came to be wrong.

## Consequences

**Easier**
- One place to change. A new endpoint or field without a text fails a test that names it.
- Everyone can try the API with working examples, also without a login. The examples use the demo certificates.

**Harder**
- The comments on an endpoint and on its types are read by people outside the project. They must be simple and must not name our stories or files; a test looks for that.
- Changing such a comment also changes `docs/openapi.json`: run the tests, look at the file, and commit it.

**Risks**
- The page shows every staff endpoint to whoever can open it. It tells them what exists, not how to get in: login, 2FA, roles and limits protect each one. That is why it is off on a server until someone decides otherwise.
