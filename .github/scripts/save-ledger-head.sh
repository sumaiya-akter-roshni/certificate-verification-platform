#!/usr/bin/env bash
# Keeps a copy of the end of the ledger outside its database, one line for each night (ADR-0012).
# If the entry that was saved before is different now, the ledger was rewritten, and this fails.
# Use: save-ledger-head.sh https://address-of-the-api file
set -euo pipefail
url=${1%/} file=$2

fail() { echo "::error::$1"; exit 1; }
# The answer on the first line, its status on the second.
get() { curl -sS --max-time 60 -w '\n%{http_code}\n' "$url/api/v1/public/ledger/$1"; }

# The free host sleeps. The first request wakes it.
curl -fsS --retry 10 --retry-delay 15 --retry-all-errors --max-time 60 -o /dev/null "$url/health" || fail "The API does not answer."

saved=0
if [ -s "$file" ]; then
  read -r _ saved hash < <(tail -n 1 "$file")
  { read -r answer; read -r status; } < <(get "entries/$saved")
  [ "$status" = 200 ] || fail "Entry $saved was saved earlier. Now the ledger answers $status for it."
  [ "$(jq -r .entryHash <<< "$answer")" = "$hash" ] || fail "Entry $saved has another hash than in the saved copy: the ledger was rewritten."
fi

# A night that the site slept through is checked when it starts, so the new result can take a moment.
for attempt in 1 2 3 4 5 6; do
  { read -r answer; read -r status; } < <(get head)
  if [ "$status" = 404 ] && [ "$saved" = 0 ]; then
    echo "The ledger is still empty. Nothing to save."
    exit 0
  fi
  [ "$status" = 200 ] || fail "The ledger has no healthy check (answer $status)."
  if jq -e '(.checkedAt | sub("\\.[0-9]+"; "") | sub("\\+00:00$"; "Z") | fromdate) > now - 26 * 3600' <<< "$answer" > /dev/null; then
    line=$(jq -r '"\(.checkedAt) \(.sequence) \(.entryHash)"' <<< "$answer")
    [[ $line =~ ^[0-9TZ:.+-]+\ [0-9]+\ [0-9a-f]{64}$ ]] || fail "The answer of the ledger has a wrong format."
    [ "$(cut -d' ' -f2 <<< "$line")" -ge "$saved" ] || fail "The ledger is shorter than in the saved copy."
    grep -qxF -- "$line" "$file" 2> /dev/null || echo "$line" >> "$file"
    echo "Saved: $line"
    exit 0
  fi
  sleep "${WAIT:-20}"
done
fail "The last healthy check of the ledger is older than a day."
