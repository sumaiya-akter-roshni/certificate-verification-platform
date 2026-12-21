#!/bin/bash
# Puts the platform on a new Ubuntu 24.04 server. Guide: docs/12_Deployment.md, section 5. Safe to run again.
# sudo deploy/server/install.sh <public name> <admin name>
set -euo pipefail

if [ "$(id -u)" -ne 0 ] || [ $# -ne 2 ]; then
    echo "Usage: sudo $0 verify.example.com admin.example.com" >&2
    exit 2
fi
export PUBLIC_HOST=$1 ADMIN_HOST=$2
project=$(cd "$(dirname "$0")/../.." && pwd)
cd "$project"

echo "== Docker"
apt-get update -qq
DEBIAN_FRONTEND=noninteractive apt-get install -y -qq docker.io docker-compose-v2 docker-buildx cron unattended-upgrades > /dev/null
systemctl enable --now docker cron

# Building the apps needs more memory than a small server has.
if [ -z "$(swapon --show)" ]; then
    echo "== Swap file"
    fallocate -l 3G /swapfile
    chmod 600 /swapfile
    mkswap /swapfile > /dev/null
    swapon /swapfile
    echo "/swapfile none swap sw 0 0" >> /etc/fstab
fi

if [ ! -e deploy/.env ]; then
    echo "== Secrets"
    docker compose -f deploy/setup.yml run --rm setup
elif ! grep -qx "PUBLIC_HOST=$PUBLIC_HOST" deploy/.env || ! grep -qx "ADMIN_HOST=$ADMIN_HOST" deploy/.env; then
    echo "deploy/.env has other names. Change PUBLIC_HOST and ADMIN_HOST there first." >&2
    exit 1
fi

echo "== Nightly backup at 21:00 UTC, which is 03:00 in Dhaka"
timedatectl set-timezone UTC
cat > /etc/cron.d/certverify-backup <<EOF
0 21 * * * root cd '$project' && docker compose -f deploy/docker-compose.yml run --rm -T backup >> /var/log/certverify-backup.log 2>&1
EOF

echo "== Start (the first time takes several minutes)"
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.server.yml up -d --build

echo "Done. In a minute or two: https://$PUBLIC_HOST and https://$ADMIN_HOST"
echo "The passwords are in $project/deploy/.env"
