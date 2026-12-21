#!/bin/sh
# Gets the HTTPS certificate and renews it. Runs in the "certificate" container of docker-compose.server.yml.
# Until the first one arrives, Nginx uses the self-signed certificate.
# CERTBOT_ARGS: extra options, only for tests.
set -u

while true; do
    # Does nothing while the certificate is still valid for more than 30 days.
    # shellcheck disable=SC2086
    if certbot certonly --webroot --webroot-path /var/www/acme --cert-name certverify \
        --domain "$PUBLIC_HOST" --domain "$ADMIN_HOST" \
        --non-interactive --agree-tos --register-unsafely-without-email --keep-until-expiring ${CERTBOT_ARGS:-}
    then
        new=/etc/letsencrypt/live/certverify
        if ! cmp -s "$new/fullchain.pem" /certs/fullchain.pem; then
            # Nginx reloads when fullchain.pem changes, so the key goes first.
            cp "$new/privkey.pem" /certs/privkey.pem
            cp "$new/fullchain.pem" /certs/fullchain.pem
            echo "New certificate installed."
        fi
        sleep 12h
    else
        echo "No certificate yet. Do both names point to this server, and is port 80 open? Next try in 1 hour." >&2
        sleep 1h # Let's Encrypt allows only 5 failed tries per hour.
    fi
done
