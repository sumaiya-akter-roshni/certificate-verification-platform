# Deployment

**Project:** Secure Digital Certificate Verification Platform
**Document:** 12 — Run the whole platform with Docker

---

## 1. What runs

Docker Compose starts everything on one machine, a laptop or a server. Only Nginx can be reached from outside.

| Part | What it does | Reached at |
|---|---|---|
| `nginx` | HTTPS, sends each address to the right site | ports 80 and 443 |
| `public` | Public verify site | `https://localhost` |
| `admin` | Staff site | `https://admin.localhost` |
| `api` | The API. From outside only `/api/v1/public/` is open, for the mobile app | inside only |
| `worker` | Checks the ledger every night | inside only |
| `database-setup` | Creates or updates the tables and the first accounts, then stops | inside only |
| `db` | PostgreSQL 16, data in the volume `certverify_db` | inside only |

Redis, MinIO and Seq are in the design, but no code uses them yet, so they are not here.

---

## 2. First start

You need Docker with Compose, about 4 GB of free disk space, and ports 80 and 443 free. Run the commands from the project folder.

**Step 1. Make the secrets.** Once per machine:

```bash
docker compose -f deploy/setup.yml run --rm setup
```

It writes new random passwords and keys to `deploy/.env` and an HTTPS certificate to `deploy/certs`, and shows the accounts. Git ignores both. If `deploy/.env` already exists, it changes nothing.

**Step 2. Start.** The first time takes several minutes:

```bash
docker compose -f deploy/docker-compose.yml up -d --build
```

**Step 3. Open the sites.** The browser warns about the certificate, because this machine made it itself. On your own computer choose "Advanced", then "Continue".

---

## 3. Accounts

| Account | Role | Password in `deploy/.env` |
|---|---|---|
| `admin@certverify.test` | Super Admin | `ADMIN_PASSWORD` |
| `issuer@certverify.test` | Issuer | `DEMO_PASSWORD` |
| `approver@certverify.test` | Approver | `DEMO_PASSWORD` |
| `auditor@certverify.test` | Auditor | `DEMO_PASSWORD` |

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
| Update after `git pull` | `up -d --build` |
| Back up now, to `deploy/backups` | `run --rm backup` |

**Never add `-v` to `down`** unless you want to lose every certificate: it deletes the database.

`database-setup` shows `Exited (0)`. That is correct; it has finished its work.

---

## 5. On a server

You need an Ubuntu 24.04 server with a public address, ports 80 and 443 open, and SSH. 2 GB of memory or more is best; with less, the first start is slow.

**Step 1. Two names.** Both sites need a name that points to the server's IP address. They can be free, for example two names from [duckdns.org](https://www.duckdns.org): one for the public site, one for the admin portal.

**Step 2. Copy the code.** On your own computer, in Git Bash, from the project folder. The repository is private, and this way the server needs no GitHub login:

```bash
git -c core.autocrlf=false archive main | ssh <user>@<server> "sudo mkdir -p /opt/certverify && sudo tar -x -C /opt/certverify"
```

**Step 3. Install and start.** On the server:

```bash
sudo /opt/certverify/deploy/server/install.sh <public name> <admin name>
```

It installs Docker, makes the secrets, sets up the nightly backup and starts everything. After a minute or two the `certificate` container has a real HTTPS certificate from Let's Encrypt, and it renews it by itself. Using it means that you accept the [Let's Encrypt terms](https://letsencrypt.org/repository/).

**Step 4. Sign in with every account at once** and set up 2FA (section 3). Until then, anybody who has the password can do it.

**Step 5. Keep a copy of `/opt/certverify/deploy/.env` in a safe place.** Without `SIGNING_PRIVATE_KEY` no new certificate can be signed with the same key. Copy the backups in `/opt/certverify/deploy/backups` to another machine too, encrypted ([10](10_Backup_and_Restore.md)).

**To update:** do steps 2 and 3 again. The data and the secrets stay.

**Before real use:** clear `DEMO_PASSWORD` before the first start, so there are no demo accounts.

On the server, add `-f deploy/docker-compose.server.yml` after the first file in the commands of section 4.

---

## 6. If something goes wrong

| What you see | What to do |
|---|---|
| `run deploy/setup.yml first` | Do step 1 of section 2. |
| `port is already allocated` | Another program uses port 80 or 443. Stop it and start again. |
| `Pool overlaps with other one on this address space` | Another Docker network uses `172.30.50.0/24`. Change the subnet in `docker-compose.yml`. |
| The browser still warns about the certificate on the server | Read `logs certificate`. Usually a name does not point to the server yet, or port 80 is closed. |
| `502 Bad Gateway` | The site is still starting. Wait a little, then look at `ps -a` and the logs. |
| `password authentication failed` | `deploy/.env` was made again but the old database is still there. Put the old `.env` back. |
| `Too many attempts` at login | More than 10 login requests in a minute from one address. Docker Desktop gives every visitor the same address, so all users share this limit there. Wait a minute. |
| The page opens but the login says the code is wrong | The clock of the phone or the computer is wrong. |
