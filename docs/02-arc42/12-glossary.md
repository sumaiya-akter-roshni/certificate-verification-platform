# 12. Glossary

| Term | Definition |
|------|------------|
| ADR | Architecture Decision Record: one file per technical decision |
| Approver | Staff member who checks and issues certificates; the "checker" |
| Append-only table | A SQL Server ledger table: rows can be added, never changed or deleted, not even by the owner of the database |
| arc42 | Template with 12 sections for describing an architecture |
| BFF | Backend for frontend: a web app's own server that calls the API for the browser |
| C4 | Model for architecture diagrams at four zoom levels |
| Canonical JSON | JSON written in exactly one way (RFC 8785), so equal data gives equal bytes |
| Certificate number | Public number in the form DEB-YYYY-NNNNNNN, given at approval |
| EIIN | The code that identifies a school or college |
| ES256 | ECDSA signature with curve P-256 and SHA-256 |
| GPA | Grade point average from 0.00 to 5.00 |
| Hash chain | Entries where each one includes the hash of the one before |
| HSC, SSC | Higher Secondary and Secondary School Certificate exams |
| Invitation | A link that lets a new staff member set a password and an authenticator code; valid for 3 days |
| Issuer | Staff member who enters certificate data; the "maker" |
| JWK Set | A list of public keys in JSON Web Key form, published at `/.well-known/certificate-keys` |
| JWS | JSON Web Signature: header, payload and signature as compact text |
| Key ID (kid) | Name of the key that signed a certificate |
| Ledger | Append-only table with one entry per Issued or Revoked event |
| MADR | Markdown format used for the ADRs |
| Maker–checker | Two different people must act before a certificate is issued |
| Merkle root | One hash that stands for a whole set of entries |
| Private digest | Salted hash of the private fields inside the signed payload |
| PWA | Progressive web app: a website that can be installed and work offline |
| RTM | Requirements traceability matrix |
| Tampered | Result when stored or QR data does not match what was signed |
| TOTP | Time-based one-time code from an authenticator app |
| Verification token | Random text in the QR link that finds one certificate |
| Verifier | Anyone who checks a certificate; never logs in |

**Evidence:** `docs/01_SRS_and_User_Stories.md` section 1.4, `src/CertVerify.Verification/`
