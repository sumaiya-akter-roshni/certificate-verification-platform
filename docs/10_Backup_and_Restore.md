# Backup and Restore

**Project:** Secure Digital Certificate Verification Platform
**Document:** 10 — Database backup and restore
**Requirement:** NFR-REL-02 in [01_SRS_and_User_Stories.md](01_SRS_and_User_Stories.md): "Automated daily database backup, kept 30 days, with a tested restore."

---

## 1. Summary

| Question | Answer |
|---|---|
| What is saved? | The whole PostgreSQL database: certificates, ledger, staff accounts, public signing keys, logs. |
| How often? | Every night at 03:00 Dhaka time. At most one day of work can be lost. |
| How long is it kept? | 30 days. Old files are deleted only after a new backup is good. |
| How do we know it works? | The script reads each new file once. The automated tests restore a backup on an empty server (section 5). |
| Scripts | `deploy/database/backup.sh` and `deploy/database/restore.sh` |

**Not in the backup. Keep a copy of these in a safe place, away from the server:**

- the Board's private signing key. Without it, new certificates need a new key, and the old ones verify only while the old key's fingerprint is in the settings ([runbook, section 6](RUNBOOK.md#6-the-signing-key-may-be-in-the-wrong-hands)). So keep the fingerprint too.
- the other secrets: `Jwt__SigningKey`, `Verification__IpHashKey`, passwords.
- the database login users. The role `certverify_app` is made again by the restore script; a login user in that role must be created by hand.

---

## 2. Backup

The commands below run on the server, in Bash, from the project folder. `certverify-db` is the name of the database container; with our Docker Compose setup ([12](12_Deployment.md)) it is `certverify-db-1`, and the password is `DB_OWNER_PASSWORD` in `deploy/.env`. The scripts run in a separate, short-lived container, so nothing is installed.

First put the database password in a file that only you can read, `/etc/certverify/backup.env`:

```bash
PGHOST=localhost
PGUSER=postgres
PGPASSWORD=<password>
```

Make one backup now:

```bash
docker run --rm --network container:certverify-db --env-file /etc/certverify/backup.env \
  -v "$PWD/deploy/database:/scripts:ro" -v /var/backups/certverify:/backups \
  postgres:16-alpine /scripts/backup.sh
```

It ends with `Backup saved: ...`. Each backup is two files, `certverify_<date>.dump` and its checksum `.sha256`. Always keep them together. The time in the name is UTC.

**Every night:** add this line with `sudo crontab -e` (one line; change `/opt/certverify` to the project folder). 21:00 UTC is 03:00 in Dhaka; the server's clock must be on UTC.

```text
0 21 * * * docker run --rm --network container:certverify-db --env-file /etc/certverify/backup.env -v /opt/certverify/deploy/database:/scripts:ro -v /var/backups/certverify:/backups postgres:16-alpine /scripts/backup.sh >> /var/log/certverify-backup.log 2>&1
```

| Setting | Default | Meaning |
|---|---|---|
| `PGDATABASE` | `certverify` | Database to save |
| `KEEP_DAYS` | `30` | Days to keep a backup |

**Protect the files.** They hold dates of birth, parents' names, password hashes and 2FA keys. Only the owner can read them on the server. They are not encrypted, so encrypt them before you copy them anywhere else.

**Copy them to another place.** A backup on the same disk is lost together with the server.

---

## 3. Restore

The script always restores into a **new** database. It cannot overwrite the one in use.

**1. Stop the API and the worker**, so nobody issues a certificate meanwhile.

**2. Restore:**

```bash
docker run --rm --network container:certverify-db --env-file /etc/certverify/backup.env \
  -v "$PWD/deploy/database:/scripts:ro" -v /var/backups/certverify:/backups \
  postgres:16-alpine /scripts/restore.sh /backups/<file>.dump certverify_restored
```

It checks the file, restores it, shows how many certificates and ledger entries it found, and checks the hash chain. Go on only if the last line is `Restored into database 'certverify_restored'. The ledger chain is complete.`

**3. Skip the certificate numbers that were used after the backup.** The number counter went back too. Without this step a new certificate gets a number that is already printed on another student's paper. Use a number larger than the certificates issued in one day:

```bash
docker exec certverify-db psql -U postgres -d certverify_restored \
  -c 'UPDATE "CertificateNumberCounters" SET "LastValue" = "LastValue" + 10000 WHERE "Year" = (SELECT max("Year") FROM "CertificateNumberCounters")'
```

**4. Swap the databases.** The old one is kept until you are sure:

```bash
docker exec certverify-db psql -U postgres \
  -c 'ALTER DATABASE certverify RENAME TO certverify_old' \
  -c 'ALTER DATABASE certverify_restored RENAME TO certverify'
```

On a new server there is no old database: leave out the first `ALTER` line.

**5. Start the API and the worker.** Sign in as Super Admin and press **Check now** on the dashboard; the ledger must be healthy. Then open the QR link of one certificate; it must be **Authentic**.

**6. Issue the lost certificates again.** A certificate issued after the backup is not in the database, so it now shows as Invalid. A certificate revoked after the backup shows as Authentic again: **revoke it again first.** If the old database still opens, compare with it; otherwise use the staff's own papers from after the backup time.

---

## 4. When something goes wrong

| Message | What to do |
|---|---|
| `STOP: the backup file is missing, or it is not the file that was saved` | The file is damaged, changed, or its `.sha256` file is missing. Use another backup. |
| `database "..." already exists` | Choose another name for the new database. |
| `STOP: the restore failed` | Read the line above it. The half-made database is already removed. |
| `WARNING: ... do not fit the hash chain` | The ledger was changed before the backup was made. Do not use it. Try an older backup and tell the Super Admin. |
| No new file in the morning | Read `/var/log/certverify-backup.log`. |

---

## 5. How the restore was tested

**Automated**, in `BackupRestoreTests`, with the real scripts on real PostgreSQL 16 servers:

- A certificate is issued and backed up. The backup is restored on a second, empty server. The API then runs on that database: the certificate is **Authentic** and the ledger is **healthy**.
- The restored database still refuses to change an issued certificate or a ledger entry.
- A changed file is refused, an existing database is not overwritten, and a broken ledger gives a warning.
- Files older than 30 days are deleted; if a backup fails, nothing is deleted.

**By hand**, on 21 December 2026: the backup, restore and swap commands of this guide on a test database.

**Still to do on the real server (deployment):** set up the nightly job, do one restore there, and choose the place for the second copy. Repeat a test restore every three months.
