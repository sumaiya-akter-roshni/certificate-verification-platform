# ADR-0019: A scan page on the website instead of a phone app

**Date:** 2026-12-22. The team confirms it by merging the pull request
**Status:** accepted and built ([US-19](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/19), [US-20](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/20)). Supersedes [ADR-0006](0006-use-maui.md)
**Deciders:** project team ([plan](../../plan.md) Q2)

## Context

A verifier must be able to scan a certificate's QR on a phone, also without internet, and see that revocation was not checked (US-19). Bad QR codes need their own messages, and manual entry must work (US-20). ADR-0006 chose a .NET MAUI app for this, but nobody started it, and the assignment asks for no phone app. Plan question Q2 proposed a scan page on the website instead.

## Decision

`/scan/` on the website does it:

- **Reading:** the camera, or a photo of the QR. The browser's own reader (`BarcodeDetector`) where there is one, otherwise jsQR (Safari, Firefox).
- **Online:** the API checks the QR, as for a QR link (`POST /api/v1/public/verify/qr`).
- **Offline:** the page checks the ES256 signature itself with WebCrypto, using the Board keys it saved from `/.well-known/certificate-keys`. It says that revocation was not checked.
- **Without internet:** a service worker (`web/public/sw.js`) keeps `/scan/` and `/v/` and the files they load, so both open after one visit online.
- **Messages:** each bad QR gets its own message, and manual entry is the form of the first page.

## Alternatives considered

### A .NET MAUI app (ADR-0006)
- **Pros:** the offline check would use the C# `CertVerify.Verification` library itself.
- **Cons:** a second program to build, sign and publish in two app stores, and a workload every developer needs.
- **Why not:** too much for the course, and a verifier would have to install it first.

### Flutter or React Native
- **Why not:** the same costs as MAUI, and the check would be written again in another language, as on the scan page.

## Consequences

**Easier**
- No install: any phone with a browser can scan. One build, one deployment, the same tests as the website.

**Harder**
- The signature check exists twice, in C# (`CertificateJws.Verify`) and in TypeScript (`web/lib/qr-check.ts`). The tests sign with a P-256 key in the same format, so the TypeScript check is held to the same rules.
- Offline works only after one visit online, and only on https (WebCrypto and the camera need a secure page).

**Risks**
- Browsers on some older phones may not have the camera API or service workers. Plan Q2 asked for a test on three phones; it is still open.
