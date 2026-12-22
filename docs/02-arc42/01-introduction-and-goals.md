# 1. Introduction and Goals

What the platform must do, and which qualities matter most.

## Requirements overview

Paper certificates are easy to forge, and checking one with the Board takes days. The platform
gives every certificate a signature that anyone can check at once.

- Staff log in with a password and an authenticator code.
- An Issuer creates, edits and submits certificate drafts.
- A different person, the Approver, approves or rejects each draft.
- Approval assigns a number, signs the certificate and writes a ledger entry in one transaction.
- An Approver can revoke an issued certificate, with a reason and the certificate number typed again.
- Staff download a QR code and a PDF certificate.
- Anyone verifies by QR link, by certificate number, or by exam, year, roll and registration number.
- The answer is always one of Authentic, Revoked, Tampered or Invalid.
- A nightly job checks the whole ledger and emails Super Admins when it is broken.
- An Auditor reads the audit log and exports it as CSV. Every staff member sees the history of a certificate.

Not built yet: the bulk import and batch approval (the template, the upload and its preview are built), key rotation, the daily ledger roots page and the mobile app. The
hosting on MonsterASP.NET is decided but not done. The full list with its state is in the
[RTM](../05-rtm/README.md); the requirements come from `docs/01_SRS_and_User_Stories.md`.

## Quality goals

| Priority | Quality goal | Motivation |
|----------|--------------|------------|
| 1 | Security (integrity, authenticity) | A forged or edited certificate must never show as Authentic. NFR-01, NFR-03 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| 2 | Security (confidentiality) | Parents' names and dates of birth must never reach the public. NFR-05 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| 3 | Performance efficiency | A verifier expects an answer in about a second. NFR-07 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| 4 | Usability | Verifying takes at most three steps on a phone. NFR-09 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| 5 | Maintainability | A very small team changes the code; layers and tests keep that safe. NFR-08 ([RTM](../05-rtm/README.md#non-functional-requirements)) |

## Stakeholders

| Role | Expectation |
|------|-------------|
| Issuer, Approver | Fast, clear screens; mistakes are caught before a certificate is issued |
| Super Admin | Control over accounts, exams and institutes; an alert when something is wrong |
| Auditor | A complete record of who did what |
| Verifier | A clear answer in seconds, without an account |
| Certificate holder | A digital certificate that others accept |
| Education board (client) | The scope of the project proposal v1.0, delivered and handed over |
| Course supervisor | An advanced .NET project without blockchain |
| Developer | Code that can be changed safely |

**Evidence:** `docs/01_SRS_and_User_Stories.md`, `docs/00_Changes_From_Proposal.md`, `README.md`, `src/CertVerify.Api/`
