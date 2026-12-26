#!/usr/bin/env bash
# Makes the two folders to upload for the free trial server (D-132, TEST_HOSTING.md):
#   out/test-site   the server with the customer website inside   → MonsterASP.NET
#   out/test-admin  the admin website                             → Netlify
#
#   bash Tools/test-hosting/build-packages.sh https://<your-name>.runasp.net
#
# Nothing secret goes in: keys and tokens are set in the host's control panel.
set -euo pipefail
site="${1:?the server address, e.g. https://my-name.runasp.net}"
site="${site%/}"
[[ "$site" =~ ^https://[A-Za-z0-9.-]+$ ]] || { echo "The address must look like https://my-name.runasp.net" >&2; exit 1; }
root="$(cd "$(dirname "$0")/../.." && pwd)"
[ -d "$HOME/tools/node22" ] && export PATH="$HOME/tools/node22:$PATH"

(cd "$root/Frontend/web" && npm run build) &
web=$!
(cd "$root/Frontend/admin" && npm run build) &
admin=$!
wait $web
wait $admin

rm -rf "${root:?}/out/test-site" "${root:?}/out/test-admin"
dotnet publish "$root/Backend/src/WorkerMarketplace.API" -c Release -o "$root/out/test-site"
mkdir -p "$root/out/test-site/wwwroot"
cp -r "$root/Frontend/web/dist/." "$root/out/test-site/wwwroot/"
cp -r "$root/Frontend/admin/dist" "$root/out/test-admin"

# Netlify: /api goes to the server (so the sign-in cookie belongs to the admin site); any other address is the page.
cat > "$root/out/test-admin/_redirects" <<RULES
/api/*  $site/api/:splat  200!
/*      /index.html       200
RULES
cat > "$root/out/test-admin/_headers" <<'RULES'
/*
  X-Content-Type-Options: nosniff
  X-Frame-Options: DENY
  Referrer-Policy: no-referrer
  Strict-Transport-Security: max-age=31536000
RULES
echo "Ready: out/test-site ($(du -sh "$root/out/test-site" | cut -f1)) and out/test-admin ($(du -sh "$root/out/test-admin" | cut -f1))."
