#!/bin/sh
# Makes new random secrets and a self-signed HTTPS certificate. Runs inside deploy/setup.yml.
# Never overwrites: a lost signing key or database password cannot be made again.
set -eu
umask 077
cd /deploy

if [ -e .env ]; then
    echo "deploy/.env already exists, nothing was changed." >&2
    exit 1
fi

secret() { openssl rand -hex "$1"; }
password() { echo "Cv-1$(secret 8)"; } # upper, lower, digit and symbol, as the password rule asks

signing_key=$(openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 | tr '\n' ' ')
admin_password=$(password)
demo_password=""
[ "${DEMO_ACCOUNTS:-}" != yes ] || demo_password=$(password)

cat > .env.new <<EOF
# Secrets of this installation. Never commit or share this file. Keep a copy in a safe place.
PUBLIC_HOST=$PUBLIC_HOST
ADMIN_HOST=$ADMIN_HOST

DB_OWNER_PASSWORD=$(password)$(secret 12)
DB_APP_PASSWORD=$(password)$(secret 12)
JWT_SIGNING_KEY=$(secret 32)
IP_HASH_KEY=$(secret 32)
SIGNING_KID=deb-$(date -u +%Y-%m)
SIGNING_PRIVATE_KEY="$signing_key"

# First accounts. An empty DEMO_PASSWORD means: no demo accounts.
ADMIN_EMAIL=$ADMIN_EMAIL
ADMIN_PASSWORD=$admin_password
DEMO_PASSWORD=$demo_password

# Mail server for the alarm when the ledger is broken. Without EMAIL_HOST no email is sent.
EMAIL_HOST=
EMAIL_PORT=587
EMAIL_FROM=
EMAIL_USERNAME=
EMAIL_PASSWORD=
EOF

mkdir -p certs
if [ ! -e certs/privkey.pem ]; then
    openssl req -x509 -newkey ec -pkeyopt ec_paramgen_curve:P-256 -nodes -days 825 \
        -subj "/CN=$PUBLIC_HOST" -addext "subjectAltName=DNS:$PUBLIC_HOST,DNS:$ADMIN_HOST" \
        -keyout certs/privkey.pem -out certs/fullchain.pem 2>/dev/null
fi
mv .env.new .env
chown -R "$(stat -c %u:%g /deploy)" .env certs # the files belong to you, not to the container

cat <<EOF
Ready. The secrets are in deploy/.env.

  Public site   https://$PUBLIC_HOST
  Admin portal  https://$ADMIN_HOST

  $ADMIN_EMAIL           $admin_password
EOF
if [ -n "$demo_password" ]; then
    for role in issuer approver auditor; do echo "  $role@certverify.test    $demo_password"; done
fi
