# 10. Quality Requirements

How the quality goals of [§1](01-introduction-and-goals.md) can be checked.

## Quality tree

```mermaid
flowchart LR
    q["Quality"]
    sec["Security"]
    perf["Performance efficiency"]
    use["Usability"]
    main["Maintainability"]
    rel["Reliability"]
    q --> sec
    q --> perf
    q --> use
    q --> main
    q --> rel
    sec --> q1["QS-1 Edited record"]
    sec --> q2["QS-2 Insider alone"]
    sec --> q3["QS-3 Private data"]
    sec --> q4["QS-4 Abuse"]
    perf --> q5["QS-5 Fast answer"]
    use --> q6["QS-6 Clear result"]
    main --> q7["QS-7 Layer rule"]
    rel --> q8["QS-8 Failed signing"]
```

## Quality scenarios

NFR IDs are in the [RTM](../05-rtm/README.md#non-functional-requirements), FR IDs in its
[functional table](../05-rtm/README.md#functional-requirements).

| ID | Quality | Scenario | Measure | Related requirement |
|----|---------|----------|---------|---------------------|
| QS-1 | Security | Someone changes an issued row in the database; a Verifier checks it; the answer is Tampered without student data | Every changed field is caught (tested for public and private fields) | FR-17, NFR-01 |
| QS-2 | Security | An Issuer tries to approve their own draft; the API refuses; nothing is saved | `403`, plus a database check constraint | FR-06 |
| QS-3 | Security | Anyone calls a public endpoint; the answer holds public fields only | No private field in any public answer | NFR-05 |
| QS-4 | Security | One visitor sends many verifications; the API slows them down | 30 a minute per IP, then `429` | NFR-06 |
| QS-5 | Performance efficiency | 100 people verify at the same time; each gets an answer | Under 500 ms at the 95th percentile; not measured yet | NFR-07 |
| QS-6 | Usability | A Verifier on a phone sees the result; it uses colour, icon and text | At most 3 steps, 360 px width; the width is tested for the public and the staff pages | NFR-09 |
| QS-7 | Maintainability | A developer adds a wrong project reference; a test fails | Layer dependency tests in four projects | NFR-08 |
| QS-8 | Reliability | The signer does not answer during approval; nothing is half-issued | `503`, no number used, status still pending | FR-06 |

**Evidence:** `docs/01_SRS_and_User_Stories.md` section 4, `tests/CertVerify.Api.IntegrationTests/`
