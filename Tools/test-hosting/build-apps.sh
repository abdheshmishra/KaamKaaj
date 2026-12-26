#!/usr/bin/env bash
# Builds both Android apps for the trial server into out/apps. The address is built into the apps, so run it again when
# the address changes. Windows only; uses the short folder C:\wm (Frontend/mobile/maestro/README.md).
#   bash Tools/test-hosting/build-apps.sh https://<your-name>.runasp.net
# The signing key is made once in ~/KaamKaaj-keys (outside the project). It is for test apps only, never the Play Store.
set -euo pipefail
site="${1:?the server address, e.g. https://my-name.runasp.net}"
site="${site%/}"
[[ "$site" =~ ^https://[A-Za-z0-9.-]+$ ]] || { echo "The address must look like https://my-name.runasp.net" >&2; exit 1; }
root="$(cd "$(dirname "$0")/../.." && pwd)"
tools="$HOME/tools"
export PATH="$tools/node22:$PATH"
export JAVA_HOME="$(cygpath -w "$tools"/jdk-17*)" ANDROID_HOME="$(cygpath -w "$tools/android-sdk")"

keys="$HOME/KaamKaaj-keys"
mkdir -p "$keys"
if [ ! -f "$keys/test-apps.jks" ]; then
  openssl rand -hex 24 > "$keys/test-apps-password.txt"
  WM_KEY="$(cat "$keys/test-apps-password.txt")" "$JAVA_HOME/bin/keytool" -genkeypair -keystore "$(cygpath -w "$keys/test-apps.jks")" \
    -alias wmtest -keyalg RSA -keysize 2048 -validity 10000 -storepass:env WM_KEY -dname "CN=Worker Marketplace test"
fi
export WM_UPLOAD_STORE_FILE="$(cygpath -m "$keys/test-apps.jks")" WM_UPLOAD_KEY_ALIAS=wmtest
export WM_UPLOAD_STORE_PASSWORD="$(cat "$keys/test-apps-password.txt")"
export WM_UPLOAD_KEY_PASSWORD="$WM_UPLOAD_STORE_PASSWORD"
export WM_RELEASE=1 WM_VERSION_CODE="$(( $(date +%s) / 60 - 29000000 ))" # always higher than the last build
export EXPO_PUBLIC_API_URL="$site" EXPO_PUBLIC_WEB_URL="$site"

same_packages=true
cmp -s "$root/Frontend/mobile/package-lock.json" /c/wm/package-lock.json && [ -d /c/wm/node_modules ] || same_packages=false
MSYS_NO_PATHCONV=1 robocopy "$(cygpath -w "$root/Frontend/mobile")" 'C:\wm' /MIR /XD node_modules android .expo out /XF .env.local /NFL /NDL /NJH /NJS || [ $? -lt 8 ]
cd /c/wm
$same_packages || npm ci
mkdir -p "$root/out/apps"
for variant in customer provider; do
  export APP_VARIANT=$variant
  npx expo prebuild --platform android --clean --no-install
  # A shorter folder name for the C++ files (Windows path limit).
  sed -i '0,/^android {/s||android {\n    externalNativeBuild { cmake { buildStagingDirectory = file("C:/x") } }|' android/app/build.gradle
  (cd android && ./gradlew.bat app:assembleRelease -PreactNativeArchitectures=arm64-v8a --console=plain -q)
  name=worker-marketplace; [ $variant = provider ] && name=wm-provider
  cp android/app/build/outputs/apk/release/app-release.apk "$root/out/apps/$name.apk"
done
(cd android && ./gradlew.bat --stop > /dev/null)
echo "$site" > "$root/out/apps/address.txt"
ls -lh "$root/out/apps"
