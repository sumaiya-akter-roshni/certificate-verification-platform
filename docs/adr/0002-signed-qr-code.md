# ADR-0002: ES256 signature inside the QR code

**Date:** 2026-12-17 (written down on 2026-12-21)
**Status:** accepted
**Deciders:** project team

## Context

Verifiers may have a poor internet connection. The QR code must prove the certificate by itself, and it must stay small enough to scan from paper or a screen.

## Decision

The public fields are written in one fixed form (canonical JSON, RFC 8785) and signed with ECDSA P-256 (ES256). The QR code holds a link with a random token, and after the `#` the signed data itself: `https://<site>/v/<token>#<signed data>`.

## Alternatives considered

### RSA-2048 signature
- **Pros:** very widely supported.
- **Cons:** 256 bytes for each signature instead of 64.
- **Why not:** the QR code becomes larger and harder to scan.

### A link only
- **Pros:** a very small QR code.
- **Cons:** needs the internet and our server for every check.
- **Why not:** no offline check.

## Consequences

**Easier**
- A normal phone camera opens the link, and the planned app can check the same code offline.
- Each certificate names its key (`kid`), so old certificates stay valid after the key is changed.

**Harder**
- The signed bytes can never change. A change in `CertVerify.Verification` would make every issued certificate show Tampered.
- The website receives only the token. A browser never sends the part after `#` to a server, so a page must read it and send it itself.

**Risks**
- The trusted public keys are a table in the same database. Who can write there can add an own key, and a certificate signed with it shows Authentic. [Document 15](../15_Three_Tier_Architecture_Plan.md), section 4, moves the list out of the database.
- Everyone who scans the code can read the name, exam and GPA in it. Whether GPA may be public is still open question 1 in the [requirements](../01_SRS_and_User_Stories.md).
