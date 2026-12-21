# Deployment

**Project:** Secure Digital Certificate Verification Platform
**Document:** 12 — Run the whole platform with Docker

---

## 1. What runs

Docker Compose starts everything on one machine, a laptop or a server. Only Nginx can be reached from outside.

| Part | What it does | Reached at |
|---|---|---|
| `nginx` | HTTPS, sends each address to the right site | ports 80 and 443 |
| `api` | The API and all web pages. It also checks the ledger every night. The public address opens only the public pages and `/api/v1/public/`; the staff pages and the staff API are on the admin address | `https://localhost` and `https://admin.localhost` |
| `database-setup` | Creates or updates the tables and the first accounts, then stops | inside only |
| `database-user` | Makes the limited database user of the API, then stops | inside only |
| `db` | SQL Server 2025 (Express, free), data in the volume `sqlserver` (Docker shows it as `certverify_sqlserver`) | inside only |

Redis, MinIO and Seq are in the design, but no code uses them yet, so they are not here.

The public address sends `/staff/login/` on to the admin address, so the link "Staff sign in" of the public pages works.

---

## 2. First start

You need Docker with Compose, about 6 GB of free disk space, at least 4 GB of memory for Docker, and ports 80 and 443 free. Run the commands from the project folder.

**Step 1. Make the secrets.** Once per machine:

```bash
docker compose -f deploy/setup.yml run --rm -e DEMO_ACCOUNTS=yes setup
```

Leave out `-e DEMO_ACCOUNTS=yes` on a real server: then only the Super Admin is made. The set-up accepts Microsoft's licence for SQL Server (`ACCEPT_EULA` in `deploy/docker-compose.yml`).

It writes new random passwords and keys to `deploy/.env` and an HTTPS certificate to `deploy/certs`, and shows the accounts. Git ignores both. If `deploy/.env` already exists, it changes nothing.

The `EMAIL_*` values in `deploy/.env` are used by the API for one thing: the email alarm when the ledger is broken. Without `EMAIL_HOST` no email is sent, and the log says so.

**Step 2. Start.** The first time takes several minutes:

```bash
docker compose -f deploy/docker-compose.yml up -d --build
```

**Coming from the version with PostgreSQL?** Its data does not move to SQL Server, and SQL Server cannot start on the old volume. So this is a new, empty installation. Stop the old one with `down`, rename `deploy/.env` to `deploy/.env.old`, and start again at step 1. The old data stays untouched in the volume `certverify_db`.

**Coming from an older version?** Add `--remove-orphans` once, so the old containers of the Blazor sites are removed. Everybody must sign in again.

**Step 3. Open the sites.** The browser warns about the certificate, because this machine made it itself. On your own computer choose "Advanced", then "Continue".

---

## 3. Accounts

| Account | Role | Password in `deploy/.env` |
|---|---|---|
| `admin@certverify.test`, or the address you gave as `ADMIN_EMAIL` | Super Admin | `ADMIN_PASSWORD` |
| `issuer@certverify.test` (demo) | Issuer | `DEMO_PASSWORD` |
| `approver@certverify.test` (demo) | Approver | `DEMO_PASSWORD` |
| `auditor@certverify.test` (demo) | Auditor | `DEMO_PASSWORD` |

At the first login each account must add a key to an authenticator app (Google Authenticator or similar). Do this soon after the start: until then, the password alone is enough to set it up.

**Demo:** the Issuer creates a draft and submits it. The Approver approves it. Then open the QR link or type the certificate number on the public site. Two accounts are needed because nobody can approve their own draft. Use two browsers, or one normal and one private window.

The QR link contains `PUBLIC_HOST`. With `localhost` it opens only on this computer; a phone can scan it only when the site has a real address.

---

## 4. Daily use

Every command starts with `docker compose -f deploy/docker-compose.yml`.

| To do | Command ends with |
|---|---|
| See what runs | `ps -a` |
| Read the logs of one part | `logs -f api` |
| Stop, keep the data | `down` |
| Start again | `up -d` |
| Update after `git pull` | `up -d --build --remove-orphans` |
| Back up now, to `deploy/backups` | `run --rm backup` |

**Never add `-v` to `down`** unless you want to lose every certificate: it deletes the database.

`database-setup` shows `Exited (0)`. That is correct; it has finished its work.

---

## 5. On a server

Not done yet: this needs the server and the domain name. What changes:

1. Point two names to the server, for example `verify.example.com` and `admin.verify.example.com`.
2. Give the names in step 1 of section 2:

   ```bash
   docker compose -f deploy/setup.yml run --rm -e PUBLIC_HOST=verify.example.com -e ADMIN_HOST=admin.verify.example.com -e ADMIN_EMAIL=you@example.com setup
   ```

3. Replace `deploy/certs/fullchain.pem` and `deploy/certs/privkey.pem` with a real certificate for both names, for example from Let's Encrypt. Then run `docker compose -f deploy/docker-compose.yml restart nginx`.
4. Open only ports 80, 443 and SSH in the firewall.
5. Run the backup every night with cron, and keep an encrypted copy on another machine ([10](10_Backup_and_Restore.md)). The platform does not set this up by itself.
6. Keep a copy of `deploy/.env` in a safe place. Without `SIGNING_PRIVATE_KEY` no new certificate can be signed with the same key.

---

## 6. If something goes wrong

| What you see | What to do |
|---|---|
| `run deploy/setup.yml first` | Do step 1 of section 2. |
| `port is already allocated` | Another program uses port 80 or 443. Stop it and start again. |
| `Pool overlaps with other one on this address space` | Another Docker network uses `172.30.50.0/24`. Change the subnet in `docker-compose.yml`. |
| `502 Bad Gateway` | The site is still starting. Wait a little, then look at `ps -a` and the logs. |
| `Login failed for user` in the logs | `deploy/.env` was made again but the old database is still there. Put the old `.env` back. |
| `Too many attempts` at login | More than 10 login requests in a minute from one address. Docker Desktop gives every visitor the same address, so all users share this limit there. Wait a minute. |
| The page opens but the login says the code is wrong | The clock of the phone or the computer is wrong. |
