# Runbook

**Project:** Secure Digital Certificate Verification Platform
**Document:** For the person who runs the platform: check it, update it, act when something is wrong

This page describes the Docker set-up that exists today. The start and the daily commands are in [12_Deployment.md](12_Deployment.md), and backup and restore are in [10_Backup_and_Restore.md](10_Backup_and_Restore.md). Section 8 covers the hosting: Render, MonsterASP.NET and Vercel.

---

## 1. Is everything well?

Look at these every morning:

<!-- AUTO-GENERATED: from deploy/docker-compose.yml and the pages of the admin portal -->

| Check | How | Good answer |
|---|---|---|
| All parts run | `docker compose -f deploy/docker-compose.yml ps -a` | `db` and `api` are healthy; `nginx` is up; `database-setup` and `database-user` show `Exited (0)` |
| Public check | Open the QR link of a certificate you know | **Authentic** |
| Ledger | Dashboard of the staff pages, signed in as Auditor or Super Admin | "Ledger healthy", checked last night after 02:00 |
| Backup | Newest file in the backup folder | Made last night |

<!-- /AUTO-GENERATED -->

The API also answers `GET /health` with `Healthy`. Docker asks it every 10 seconds. It also tests the database: when the database does not answer, it says `Unhealthy` with status 503. The address is not open to the internet.

## 2. Alarms

| Alarm | Sent to |
|---|---|
| The ledger is broken | An email to every active Super Admin, if `Email:Host` is set. The log says `LEDGER BROKEN at entry` |
| The nightly check did not run | No email. The dashboard shows the time of the last check, so look at it every morning |

Nothing else raises an alarm: not a stopped part, not a full disk, not a missing backup. That is why section 1 is a daily task.

---

## 3. Update to a new version

1. Make a backup: `docker compose -f deploy/docker-compose.yml run --rm backup`
2. Write down the version that runs now: `git rev-parse --short HEAD`
3. Get and start the new one:

   ```bash
   git pull
   docker compose -f deploy/docker-compose.yml up -d --build
   ```

   `database-setup` updates the tables before the API starts.
4. Do the checks of section 1.

## 4. Go back to the version before

1. Start the old program:

   ```bash
   git checkout <version from step 2>
   docker compose -f deploy/docker-compose.yml up -d --build
   ```

2. The database does **not** go back with it. See if the new version added a file to `src/CertVerify.Infrastructure/Persistence/Migrations/`:
   - **No new file:** you are done.
   - **A new file:** the old program may not fit the new tables. Restore the backup from step 1 of section 3, as in [document 10, section 3](10_Backup_and_Restore.md#3-restore). Certificates issued after that backup must be issued again.
3. Do the checks of section 1.

---

## 5. The ledger is broken

Treat this as a possible attack, not as a program error.

1. **Repair nothing.** Do not change or delete rows, and do not restore over the database.
2. Stop staff work, so nothing new is issued. Today there is no switch for staff work alone, and the platform has no service called `admin`. Stopping `api` stops the public check too:

   ```bash
   docker compose -f deploy/docker-compose.yml stop api
   ```

   Ask the developers for a switch that stops only staff work.

3. Save the evidence on another machine: a new backup, the last backup from before the alarm, and the logs (`logs api db`). Backups older than 30 days are deleted, so do this first.
4. Read what the check found:

   | Text in the email | Meaning |
   |---|---|
   | a ledger entry is missing | A number is missing in the sequence, or an issued certificate has no entry |
   | the entry does not link to the one before it | The entry before it was changed or replaced |
   | the entry was changed | The content of this entry was changed |
   | the entry does not agree with its certificate | The certificate was changed after it was issued |
   | the ledger is not the one seen by an earlier check | Someone wrote the whole chain again |

5. Restore the last good backup into a **new** database ([document 10, section 3](10_Backup_and_Restore.md#3-restore), step 2 only). Compare the entry and its certificate there.
6. Find out who had the database password and access to the server. Then change those passwords.
7. The Super Admin decides when to go back to the good backup and start staff work again.

## 6. The signing key may be in the wrong hands

1. Stop staff work, as in section 5, step 2.
2. Change the key ([US-25](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/25)): make a new P-256 key, put it in the host's settings (`Signing:PrivateKeyPem`, and a new `Signing:Kid` such as `deb-2027-01`), name the old key's fingerprint as below, and start the API again. From then on approvals fail, until a Super Admin opens **Signing keys** in the staff pages, presses **Rotate key…** and types the new key ID. Then the old key becomes `Retired` and the audit log says who rotated. The API refuses while it does not trust the old key, so no certificate turns Tampered by mistake.
3. Decide with the Board before the old key is marked `Compromised` in the table `SigningKeys`: from that moment **every** certificate signed with it shows **Tampered**. A key marked `Retired` signs nothing new, and its old certificates stay Authentic while its fingerprint is in the settings. Take the fingerprint of a stolen key out of the settings too.

**After a key change,** the API trusts only the new key by itself. Name each older key of the Board by its fingerprint, or its certificates show Tampered. Make the fingerprint from your own copy of the key, never from the database:

```bash
openssl pkey -in old-board-key.pem -pubout -outform DER | openssl dgst -sha256
```

Put the 64 characters in `deploy/.env`, with commas between more than one, and start the API again:

```text
SIGNING_TRUSTED_FINGERPRINTS=3f1c...,9a07...
```

---

## 7. Common problems

Problems at the first start are in [document 12, section 6](12_Deployment.md#6-if-something-goes-wrong).

| What you see | Reason | What to do |
|---|---|---|
| The API stops: `Signing:PrivateKeyPem is not set` | The key is missing | Put `SIGNING_PRIVATE_KEY` back into `deploy/.env` from your safe copy |
| The API stops: `Key ID ... is already used by a different public key` | The key was replaced, but its name was not | Put the old key back. For a new key, use a new `SIGNING_KID` |
| Approve says `The certificate could not be signed now` | This server does not hold the active key | Read the API log: `The active key is ...`. Put that key back |
| Login says the account is locked | 5 wrong passwords or codes | Wait 15 minutes |
| Many people see `Too many attempts` | The API sees one address for all visitors | Check `ReverseProxy:KnownNetworks` |
| Older certificates show Tampered after the key was changed, and the API log says `Signing key ... is in the database but not trusted` | The older key is not named in the settings | Section 6, "After a key change". If nobody knows that key, someone added it to the database: go to section 5 |
| A name in the certificate PDF does not show | The PDF uses only the English and Bangla fonts, so other letters may not show | Check the name. Write it in English or Bangla. (Not tested with other letters.) |
| A staff member lost the phone with the codes | The Super Admin gives a new invitation (`POST /api/v1/users/{id}/invite`). It ends the person's sessions and clears their 2FA | Give the new invitation link by hand. No developer is needed |
| `The ledger alert email could not be sent` | Wrong mail settings | Check the `Email:*` settings, then press **Check now** |

---

## 8. Hosting: Render, MonsterASP.NET and Vercel

The platform has been online since 22 December 2026. The API runs on Render ([ADR-0020](adr/0020-api-on-render.md)), the database on MonsterASP.NET, and the pages on Vercel. The present state is in [document 18](18_Live_Site_Summary.md). [Document 15](15_Three_Tier_Architecture_Plan.md), section 8, has the set-up, and its MonsterASP.NET steps are the way back. For the operator, these things differ from a Docker set-up:

- **The nightly check.** On Render the API sleeps after 15 minutes without a request. It runs the check itself while it is awake, or at the next start. The GitHub Action `ledger-copy.yml` wakes it once a night, in a repository whose variable `API_URL` holds the address of the API.
- **The alarm e-mail.** Render blocks outgoing mail ports, so no alarm e-mail is sent when the ledger is broken. Look at the dashboard or at the log of the service in Render.
- **Backups.** The MonsterASP.NET free plan makes none. Export the database by hand, before every update and at least once a week.

Install Microsoft's free tool once, and allow remote access for the database user in the control panel:

```bash
dotnet tool install --global microsoft.sqlpackage
```

Export:

```bash
sqlpackage /Action:Export /SourceConnectionString:"<connection string>" /TargetFile:certverify.bacpac
```

Restore into a new or empty database:

```bash
sqlpackage /Action:Import /TargetConnectionString:"<connection string>" /SourceFile:certverify.bacpac
```

Tried on 21 December 2026 with SQL Server 2025 on a local computer: the ledger tables stayed append-only, and the hashes, triggers and database role were the same after the import. It was not tried on MonsterASP.NET.

In Git Bash, put `MSYS_NO_PATHCONV=1` in front of `sqlpackage`. In PowerShell the commands work as they are.

---

## 9. Who decides what

| Question | Who |
|---|---|
| Stop or restart staff work, go back to a backup | Super Admin |
| A fault in the program | Developers, through a [GitHub issue](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues) |
| Mark a signing key as compromised | The Board |

Names and phone numbers are not decided yet. Write them here before real use.
