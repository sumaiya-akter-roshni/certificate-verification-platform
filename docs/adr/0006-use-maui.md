# ADR-0006: .NET MAUI for the mobile app

**Date:** 2026-12-17 (written down on 2026-12-21)
**Status:** superseded by [ADR-0019](0019-scan-page-instead-of-a-phone-app.md), never built ([US-19](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/19), [US-20](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/20))
**Deciders:** project team

## Context

The app must check a signature without internet. For that it must build exactly the same bytes as the API. One different byte, and a genuine certificate shows Tampered. The proposal left the choice open between React Native and Flutter.

## Decision

The app uses .NET MAUI and references `CertVerify.Verification`, the same library as the API.

## Alternatives considered

### Flutter or React Native
- **Pros:** larger communities, and many QR scanner packages.
- **Cons:** the signed bytes and the check must be written again in another language.
- **Why not:** two versions of the most sensitive code.

## Consequences

**Easier**
- Online and offline checks use the same code and the same tests.

**Harder**
- Developers need the MAUI workload. The app is built and tested apart from the rest.

**Risks**
- Microsoft supports each MAUI version for a shorter time than .NET itself: [MAUI 10 ends on 11 May 2027](https://dotnet.microsoft.com/en-us/platform/support/policy/maui). Plan one update a year.
