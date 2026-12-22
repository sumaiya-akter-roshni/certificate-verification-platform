# Postman Collection

**Project:** Secure Digital Certificate Verification Platform
**Document:** 13 — Test every API endpoint with Postman

---

## 1. What is in it

| File | What it is |
|---|---|
| `postman/CertVerify.postman_collection.json` | 88 requests in 10 folders, each with its own tests |
| `postman/CertVerify.postman_environment.json` | The address, the accounts, and empty places for the passwords and 2FA keys |

**Last run on this code:** 100 requests sent (the 88, plus the automatic logins and the repeated looks at an import and a batch approval) and 165 checks, 0 failures.

The collection covers every endpoint of the API under `/api` and `/.well-known` (56 endpoints in total; the list is in [05_API_Design.md](05_API_Design.md)).

| Folder | What it shows |
|---|---|
| 1. Login (Auth) | Password, 2FA, refresh and logout, step by step |
| 2. Master data | Exams and institutes |
| 3. Issue a certificate | Draft, edit, submit, approve, QR and PDF; the bulk upload template, a CSV upload, its mistakes, its valid rows, the list of uploads, the import (repeated every half second until it ends), the reasons as CSV, sending the drafts for approval, and approving the whole batch as the Approver (repeated every half second until it ends) |
| 4. Reject and delete | Send a draft back, delete it |
| 5. Public verify (no login) | What anybody can check, without login |
| 6. Revoke (cannot be undone) | Revoke an issued certificate for good |
| 7. Ledger | Is the history unchanged? |
| 8. Audit log | Who did what, and the CSV export |
| 9. Administration (Super Admin) | Staff accounts, roles and switching accounts on and off |
| 10. Refused requests | Wrong role, wrong fields, duplicate roll number, a batch approved by the wrong role or with nothing waiting, and other errors |

**You do not copy tokens.** Before each request the collection logs in with the right account, also with 2FA, and keeps the token until it expires.

---

## 2. Start the API for Postman

First do step 1 of [Deployment](12_Deployment.md) once, with the demo accounts; it makes `deploy/.env`. Then run this one line from the project folder:

```bash
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.postman.yml up -d --build
```

It starts the whole platform and also opens the API at `http://localhost:5283`, for this computer only (`127.0.0.1`). The second file also raises the login limit to 60 requests a minute, because the collection logs in often. Do not use the second file on a server.

---

## 3. Import and run

1. In Postman press **Import** and choose both files in the `postman` folder.
2. Choose the environment **CertVerify local** at the top right.
3. Open the environment and fill in two values from `deploy/.env`: `adminPassword` (`ADMIN_PASSWORD`) and `demoPassword` (`DEMO_PASSWORD`).
4. Press the three dots next to the collection, then **Run**, and start the run. Every test must be green.

You can also send one request at a time. Run folder 2 before 3, and folder 3 before 5 and 7, because they use the saved IDs. Folder 6 revokes a certificate for good, so afterwards that certificate is Revoked. Run the folders in number order to keep it simple.

**To see Authentic from a QR:** scan the QR image with a phone, and paste the whole text in the variable `qrText`. Without it, the two QR requests send made-up text and expect Invalid.

---

## 4. 2FA and the staff pages

The first run turns on 2FA for the four accounts and saves their keys in the environment: `adminTotpKey`, `issuerTotpKey`, `approverTotpKey` and `auditorTotpKey`. To sign in on the staff pages with the same account, add its key to your authenticator app ("Enter a setup key").

If you set up 2FA on the staff pages first, Postman does not know the key. Copy the key that the pages show under the QR code and paste it in the variable. If you no longer have it, type the code that your phone shows now in the variable `issuerCode` (or `adminCode`, and so on) and send a request at once; it works for one login.

The filled-in environment holds passwords and 2FA keys. **Do not export it to the project or share it.**

---

## 5. If something goes wrong

| What you see | What to do |
|---|---|
| `Could not send request` | The API is not running at `baseUrl`. Do section 2. |
| `Choose the CertVerify environment and fill in ...` | Do steps 2 and 3 of section 3. |
| `Login of ... failed at login: 401` | The password is not the one in `deploy/.env`. After 5 wrong tries the account is locked for 15 minutes. |
| `Login of ... failed at 2fa: 401` | The saved key belongs to an older database. Clear the four `TotpKey` variables, or paste the right key. |
| Status 429 | Too many requests in one minute. Wait a minute. |

When an endpoint is added or changed, change the collection in Postman, export it (Collection v2.1) over the old file, and check that no password is in it. An automated test (`PostmanCollectionTests`) compares the collection with the API.
