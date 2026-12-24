# Live Site Summary

**Project:** Secure Digital Certificate Verification Platform
**Document:** 18 — The platform on one page: what it does, where it runs, what was checked
**State:** 24 December 2026

---

## 1. In short

The platform is online: **https://certificate-verification-iota.vercel.app**

Its API explains every endpoint on the Swagger page: **https://deb-certverify-api.onrender.com/swagger**

It lets the Dhaka Education Board issue digitally signed SSC and HSC certificates, and lets anyone check one for free, without an account. It is a course project. Every student in it is made up, and the site says so at the top of each page.

| Who | What they can do |
|---|---|
| Everyone | Check a certificate by number, by exam and roll, or by its QR code, also without internet. See the daily ledger roots |
| Issuer | Enter certificates one at a time or upload a whole file |
| Approver | Check the drafts, then sign them or send them back. Revoke a certificate. Nobody can approve a draft they entered |
| Auditor | Read every certificate and the audit log |
| Super Admin | Everything above, and staff accounts, exams, institutes and signing keys |

All of it is in the branch `main`; no pull request is waiting. What is built, point by point: [17 Assignment requirements](17_Assignment_Requirements.md).

---

## 2. Where it runs

```mermaid
flowchart LR
    visitor["Browser or phone"] -->|HTTPS| pages["Vercel<br/>the pages"]
    pages -->|"/api, HTTPS"| api["Render, Frankfurt<br/>API and nightly ledger check"]
    api -->|"SQL over TLS"| db[("MonsterASP.NET<br/>SQL Server")]
```

| Part | Host | Plan | Address |
|---|---|---|---|
| Pages (Next.js) | Vercel | free | `certificate-verification-iota.vercel.app` |
| API (ASP.NET Core 10, Docker) | Render, Frankfurt | free | `deb-certverify-api.onrender.com` |
| Database (SQL Server) | MonsterASP.NET | free | not published |

The browser only talks to Vercel. Vercel passes `/api` on to the API and adds a secret header, so the API can trust the visitor's address that Vercel reports.

**Why Render?** MonsterASP.NET's free plan had no HTTPS for the API yet, so every call from Vercel failed and nobody could sign in. Render gives HTTPS at once and builds the `Dockerfile` that the project already had. The decision is [ADR-0020](adr/0020-api-on-render.md).

---

## 3. What was checked

On the live site, on 22 December 2026:

| Check | Result |
|---|---|
| The API answers on `/health` over HTTPS | Healthy |
| The public signing key is the same as before the move | Yes, `deb-2026-01` |
| A genuine certificate, checked on the site | Authentic |
| A revoked certificate | Revoked |
| A wrong registration number | Invalid, and it does not say which number is wrong |
| Sign-in with an account that does not exist | Refused: "Email or password is wrong." |
| Staff data without signing in | Refused (401) |
| A session call that comes from another website | Refused (403) |
| The database is read and written | A check on the site added exactly one row to the verification log |
| The scan page without internet | It opens, and a forged QR code is "Tampered" |
| The first answer after the API has slept | 29 seconds; after that, less than half a second |

The automatic tests run on GitHub for every change. For the version that is online:

| Tests | Result |
|---|---|
| API and unit tests, with a real SQL Server | 654 passed |
| Pages, in Chromium, Firefox and WebKit | 505 passed; the offline test runs only in Chromium |
| Search for secrets in the history | none found |

The staff pages were not part of the checks on the live site. The automatic tests check them against a stand-in API, and test the real API on its own.

---

## 4. Try it

| Certificate number | Registration number | Answer |
|---|---|---|
| `DEB-2026-0000001` | `2024000101` | Authentic |
| `DEB-2026-0000010` | `2024000103` | Revoked |

Staff sign in at `/staff/login/`. The first time, the site asks to set up an authenticator app. Five wrong passwords lock the account for 15 minutes. The passwords are not in this repository.

**Before a demo,** open the site two minutes early. The API sleeps after 15 minutes without a visitor, and its first answer then takes half a minute to a minute. The pages wait for it: they show grey shapes where the content will come, and after 5 seconds they say that the server is waking up.

---

## 5. Publish a new version

1. Merge the change into `main` when its checks are green.
2. If it adds a database migration, run `setup-database` as the owner of the database ([15, section 8.2](15_Three_Tier_Architecture_Plan.md#82-first-set-up-on-monsteraspnet)).
3. **API:** in Render, open `deb-certverify-api` and choose *Manual Deploy*. Render builds `deploy/Dockerfile` from the repository it is connected to, so its `main` must be up to date.
4. **Pages:** in the folder `web`, run `vercel deploy --prod`.
5. Check one certificate from section 4.

Automatic deploys are off, so nothing changes during a demo.

**Settings** are typed into each host and never into the repository. What each one means is in [15, section 8.3](15_Three_Tier_Architecture_Plan.md#83-settings) and in [Contributing, section 4](CONTRIBUTING.md#4-settings).

| Host | Settings |
|---|---|
| Render | `ConnectionStrings__CertVerify`, `Signing__PrivateKeyPem`, `Signing__Kid`, `Jwt__SigningKey`, `Verification__IpHashKey`, `Verification__PublicBaseUrl`, `ReverseProxy__Secret`, `AllowedHosts`, `NEXT_PUBLIC_DEMO` (1: the demo banner), `PORT` (8080: where Render sends the requests), `Swagger__Enabled` (true: everyone can open the Swagger page) |
| Vercel | `API_ORIGIN` (the API's address), `ORIGIN_SECRET` (the same value as `ReverseProxy__Secret`) |
| GitHub | The repository variable `API_URL` (the API's address), for the nightly copy of the ledger's end |

---

## 6. Limits, and what is left

- **Free plans, for a demo only.** No real student may be entered. A real installation runs with Docker on its own server ([12](12_Deployment.md)).
- **No alarm e-mail.** Render's free plan blocks outgoing mail, so a broken ledger shows on the dashboard and in the log, but no e-mail is sent.
- **The nightly ledger check** runs only while the API is awake. If it slept through the night, the check runs at the next start.
- **After a change of the signing key,** a phone that is offline and still has the old keys calls a newer genuine certificate "Tampered". Opening the scan page once online fixes it.
- **Before any real use:** give the API its own database account that may only read and write rows ([15, section 8.2](15_Three_Tier_Architecture_Plan.md#82-first-set-up-on-monsteraspnet)).
- **Everyone can open Swagger.** It shows which staff endpoints exist, but not their data: the password, the 6-digit code and the roles still protect them. To close the page, set `Swagger__Enabled` to `false` in Render.
- **To do:** set `API_URL` on GitHub to the address of the API, so that the nightly copy of the ledger's end runs ([ADR-0012](adr/0012-publish-ledger-head.md)).
