#!/usr/bin/env bash
# Makes out/test-site, the folder to upload to the free trial server (D-132, D-133, TEST_HOSTING.md): the server, the
# customer website, the admin website under /admin, and the Android apps when build-apps.sh has made them.
#   bash Tools/test-hosting/build-packages.sh
# Nothing secret goes in: setup-server.sh adds the settings afterwards.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
[ -d "$HOME/tools/node22" ] && export PATH="$HOME/tools/node22:$PATH"

(cd "$root/Frontend/web" && npm run build) &
web=$!
(cd "$root/Frontend/admin" && MSYS2_ARG_CONV_EXCL='*' npm run build -- --base=/admin/ --outDir=../../out/admin-build --emptyOutDir) &
admin=$!
wait $web
wait $admin

rm -rf "${root:?}/out/test-site"
dotnet publish "$root/Backend/src/WorkerMarketplace.API" -c Release -o "$root/out/test-site"
site="$root/out/test-site/wwwroot"
mkdir -p "$site"
cp -r "$root/Frontend/web/dist/." "$site/"
cp -r "$root/out/admin-build" "$site/admin"
cp "$root/Tools/test-hosting/apps.html" "$site/apps.html"
if ls "$root"/out/apps/*.apk > /dev/null 2>&1; then cp "$root"/out/apps/*.apk "$site/"; else echo "Note: no Android apps yet (build-apps.sh)."; fi
echo "Ready: out/test-site ($(du -sh "$root/out/test-site" | cut -f1))."
