#!/usr/bin/env bash
# Prepares the free trial server from this PC (D-133, TEST_HOSTING.md). Run it yourself: it asks for the database
# password (nothing is shown while you type). Safe to run again.
#   setup-server.sh           package + settings + database tables + sample services + zip to upload
#   setup-server.sh admin     makes your admin account on the trial server
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
[ -d "$HOME/tools/node22" ] && export PATH="$HOME/tools/node22:$PATH"
api="$(cygpath -m "$root/Backend/src/WorkerMarketplace.API")"
keys="$HOME/KaamKaaj-keys"
mkdir -p "$keys"
kept="$keys/trial-server.env" # the exported settings, for "admin"; outside the project

# Where to connect from this PC: the name, or its address from public DNS while the router doesn't know a new name yet.
reach() {
  case "$1" in *\\*|localhost|*[!A-Za-z0-9.-]*) printf '%s' "$1"; return ;; esac
  node -e 'const dns = require("dns"), name = process.argv[1]
    dns.lookup(name, (unknown) => {
      if (!unknown) return process.stdout.write(name)
      const open = new dns.Resolver({ timeout: 5000, tries: 2 }); open.setServers(["1.1.1.1", "8.8.8.8"])
      open.resolve4(name, (error, found) => process.stdout.write(error ? name : found[0]))
    })' "$1"
}

if [ "${1:-}" = admin ]; then
  [ -f "$kept" ] || { echo "Run setup-server.sh without 'admin' first." >&2; exit 1; }
  set -a; . "$kept"; set +a
  server="${ConnectionStrings__WorkerMarketplace#Server=}"; server="${server%%;*}"
  export ConnectionStrings__WorkerMarketplace="Server=$(reach "$server");${ConnectionStrings__WorkerMarketplace#*;}"
  read -r -p "Your name: " name
  read -r -p "Your e-mail (for signing in): " email
  read -r -p "Your phone, 98XXXXXXXX (booking messages go there): " phone
  cd "$root/out/test-site"
  dotnet WorkerMarketplace.API.dll create-first-admin --name "$name" --email "$email" --phone "$phone"
  echo "Now open  $Staff__AdminSiteUrl/password/  followed by the set-up token above (the line starting with pl_, not the user id),  and choose a password (a strong one: the code 123456 is no secret)."
  exit 0
fi

read -r -p "Site address (https://....runasp.net): " SITE
SITE="${SITE%/}"
[[ "$SITE" =~ ^https://[A-Za-z0-9.-]+$ ]] || { echo "It must look like https://my-name.runasp.net" >&2; exit 1; }
read -r -p "Database server: " DB_SERVER
read -r -p "Database name: " DB_NAME
read -r -p "Database user: " DB_USER
read -r -s -p "Database password (nothing is shown): " DB_PASSWORD; echo
export SITE DB_SERVER DB_NAME DB_USER DB_PASSWORD
if [ -f "$root/out/apps/address.txt" ] && [ "$(cat "$root/out/apps/address.txt")" != "$SITE" ]; then
  echo "The Android apps in out/apps were made for $(cat "$root/out/apps/address.txt"). First run:" >&2
  echo "  bash Tools/test-hosting/build-apps.sh $SITE" >&2
  exit 1
fi

login=(-E)
[ -n "$DB_USER" ] && { login=(-U "$DB_USER"); export SQLCMDPASSWORD="$DB_PASSWORD"; }
server="$(reach "$DB_SERVER")"
sql() { sqlcmd -S "$server" "${login[@]}" -d "$DB_NAME" -C -b -I -l 30 "$@"; }
echo "1/4 Database: connecting..."
sql -Q "SELECT 1" > /dev/null || {
  echo "Could not connect. Check the four answers. If they are right, the host may not allow connections from outside:" >&2
  echo "look for 'remote access' at the database in the control panel." >&2
  exit 1
}
for file in "$root"/Database/Scripts/[0-9][0-9][0-9]_*.sql; do
  echo "    $(basename "$file")"
  sql -i "$(cygpath -w "$file")" > /dev/null
done

echo "2/4 Package (about a minute)..."
bash "$root/Tools/test-hosting/build-packages.sh" > "$root/out/build-log.txt" 2>&1 || { tail -20 "$root/out/build-log.txt" >&2; exit 1; }

echo "3/4 Settings and sample services..."
( umask 077; dotnet user-secrets list --project "$api" | node "$(cygpath -m "$root/Tools/test-hosting/settings.mjs")" \
  "$(cygpath -m "$root/out/test-site/web.config")" "$(cygpath -m "$keys/trial-server-keys.json")" > "$kept" )
grep -q '^export WhatsApp__AccessToken=' "$kept" || echo "    WARNING: no WhatsApp token saved on this PC (whatsapp.sh save). The server will not start without it."
( set -a; . "$kept"; set +a
  export ConnectionStrings__WorkerMarketplace="Server=$server;${ConnectionStrings__WorkerMarketplace#*;}"
  cd "$root/out/test-site"; dotnet WorkerMarketplace.API.dll seed-dev-data | grep -v '^{' )
rm -rf "$root/out/test-site/logs"

echo "4/4 Zip..."
rm -f "$root/out/test-site.zip"
( cd "$root/out/test-site"; "$SYSTEMROOT/System32/tar.exe" -a -c -f "$(cygpath -w "$root/out/test-site.zip")" * )
echo "Ready to upload: $(cygpath -w "$root/out/test-site.zip") ($(du -h "$root/out/test-site.zip" | cut -f1))"
echo "It holds your settings and token: upload it only to your own site, never share it."
