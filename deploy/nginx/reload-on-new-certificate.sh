#!/bin/sh
# Runs when the Nginx container starts: reloads Nginx within a minute after the certificate changes.
(
    file=/etc/nginx/certs/fullchain.pem
    seen=$(md5sum "$file")
    while sleep "${CERTIFICATE_CHECK_SECONDS:-60}"; do
        now=$(md5sum "$file")
        if [ "$now" != "$seen" ] && nginx -t -q; then
            nginx -s reload
            seen=$now
        fi
    done
) &
