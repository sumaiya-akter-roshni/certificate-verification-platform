# ADR-0018: Rotate the signing key to the key the server holds

**Date:** 2026-12-22. The team confirms it by merging the pull request
**Status:** accepted and built (US-25)
**Deciders:** project team

## Context

US-25 asks that a Super Admin can rotate the signing key and that the certificates signed with the old key still verify. Each certificate names its key (`SigningKeyId`), and the public list at `/.well-known/certificate-keys` holds every key that is not `Compromised`. The private key is not in the database: it comes from the host's settings (`Signing:PrivateKeyPem` and `Signing:Kid`), and there is no Key Vault ([R-06](../02-arc42/11-risks-and-technical-debt.md)). A server verifies a certificate only with a key it trusts: its own, and the fingerprints in `Signing:TrustedFingerprints`. A server whose key is not the active one answers `503 signing-unavailable` to every approval.

So the API cannot make a key. It can only change which key in the `SigningKeys` table is active.

## Decision

- A rotation makes **the key this server holds** the active key. The operator first gives the server the new key and names the old key's fingerprint as trusted, then starts it again ([runbook, section 6](../RUNBOOK.md#6-the-signing-key-may-be-in-the-wrong-hands)).
- `POST /api/v1/signing-keys/rotate` (Super Admin) takes the key ID typed again. In one transaction, under `UPDLOCK, HOLDLOCK` on `SigningKeys`, the active key becomes `Retired` with its time, the server's key is added as `Active`, and a `KeyRotation` audit entry records `{ from, to }`. The old row is saved first, because a filtered unique index allows one active key.
- It is refused (`409`) when the typed key ID is not the server's, when the server's key is active already, when the server's key was used before (a key is never made active again), and when **this server does not trust the active key**. The last rule is what keeps US-25's promise: without it the old certificates would show Tampered at once.
- `GET /api/v1/signing-keys` lists every key with its status, dates, how many certificates it signed and whether this server trusts it, and the server's key with its fingerprint. The private key is never sent.
- Marking a key `Compromised` stays a manual step in the database, decided with the Board, because it turns every certificate of that key Tampered.

## Alternatives considered

- **Generate the new key in the API and keep it in the database:** rejected, the private key would sit beside the data it protects.
- **Keep several private keys in the settings and pick one from the page:** more settings to get wrong, and the old private key would stay on the server after it is retired.
- **Leave rotation to a script:** no audit entry and no check that the old key is still trusted.

## Consequences

- Good: no private key passes through the API or the database. Old certificates keep verifying, and a rotation cannot break them by mistake.
- Good: the page `/staff/signing-keys/` shows a warning while the server's key is not active, so a key change half done is seen.
- Bad: a rotation needs a restart with new settings first; between the restart and the rotation, approvals fail.
- Bad: with more than one API instance, each must hold the same key, and an instance that still holds the old key fails every approval until it gets the new one. The registration at start-up does not take the rotation's lock, so two instances starting during a rotation could collide on the unique indexes (the start-up then tries again). The host runs one instance ([ADR-0011](0011-host-demo-on-monsterasp.md)).
- Bad: keys still have no validity period, and a compromised key still makes all its certificates Tampered (R-07).
