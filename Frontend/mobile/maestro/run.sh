#!/usr/bin/env bash
# Runs the app checks on the Android emulator (step 7.7, D-086, D-092; Phase 8 flows: step 8.8) with Maestro. See README.md in this folder.
#
# Before: the API runs in Development on port 5080 (it writes sign-in codes to the dev SMS file), the emulator is
# started, both apps are installed, and each app's code server runs (customer on 8082, provider on 8083).
#
#   bash maestro/run.sh             # everything: sign in, book, the worker's job, photos, phone life and links
#   bash maestro/run.sh customer    # only signing in and booking as the customer
#
# Sign-in codes are limited to 5 per number per hour; a full run uses 2 for the customer and 1 for the worker.
set -euo pipefail
cd "$(dirname "$0")"

export JAVA_HOME="${JAVA_HOME:-$(cygpath -w "$HOME/tools/jdk-17.0.21.1+2")}"
export MAESTRO_CLI_NO_ANALYTICS=1         # no usage data to Maestro's makers
MAESTRO="${MAESTRO:-$HOME/tools/maestro/bin/maestro}"
ADB="${ADB:-$HOME/tools/android-sdk/platform-tools/adb.exe}"
API="${API:-http://localhost:5080/api/v1}"
SMS="${SMS:-$LOCALAPPDATA/Temp/WorkerMarketplace/dev-sms.txt}"
CUSTOMER_APP=np.workermarketplace.customer
PROVIDER_APP=np.workermarketplace.provider
CUSTOMER_PHONE=+9779800000151
# The sample workers by name, so the job is taken by whoever the customer chose.
declare -A WORKERS=([Sita]=+9779800000101 [Hari]=+9779800000102 [Maya]=+9779800000103)

lines() { [ -f "$SMS" ] && wc -l < "$SMS" || echo 0; }
# The newest code for a number written after line $2.
code_for() {
  for _ in $(seq 1 30); do
    local hit
    hit=$(tail -n +"$(( $2 + 1 ))" "$SMS" 2>/dev/null | grep "to $1:" | tail -1 | grep -o 'code is [0-9]\{6\}' | grep -o '[0-9]\{6\}' || true)
    [ -n "$hit" ] && { echo "$hit"; return; }
    sleep 1
  done
  echo "No sign-in code for $1 in $SMS" >&2; exit 1
}
flow() { echo "--- $*"; "$MAESTRO" test --test-output-dir out "$@"; }

# Signs in on the phone: part 1 asks for a code, the script reads it, part 2 types it.
sign_in() { # app-id phone
  local before; before=$(lines)
  flow -e APP_ID="$1" -e PHONE="${2#+977}" sign-in-phone.yaml
  flow -e APP_ID="$1" -e CODE="$(code_for "$2" "$before")" sign-in-code.yaml
}

# The API side, for what the phone can't tell the script (the new booking, the arrival code).
TOKEN=
api_sign_in() { # phone app
  local before; before=$(lines)
  curl -sf -X POST "$API/auth/send-otp" -H 'Content-Type: application/json' \
    -d "{\"purpose\":\"Login\",\"phone\":\"$1\",\"deviceId\":\"maestro-run\"}" -o /dev/null
  TOKEN=$(curl -sf -X POST "$API/auth/verify-otp" -H 'Content-Type: application/json' \
    -d "{\"purpose\":\"Login\",\"phone\":\"$1\",\"code\":\"$(code_for "$1" "$before")\",\"app\":\"$2\",\"deviceName\":\"Maestro run\",\"platform\":\"android\",\"deviceId\":\"maestro-run\"}" \
    | node -e "let s='';process.stdin.on('data',d=>s+=d).on('end',()=>console.log(JSON.parse(s).accessToken))")
}
get() { curl -sf "$API$1" -H "Authorization: Bearer $TOKEN"; }
json() { node -e "let s='';process.stdin.on('data',d=>s+=d).on('end',()=>{const j=JSON.parse(s);console.log($1)})"; }

# The emulator as a phone in Nepal: local time, no stylus tutorial over the keyboard, one picture in the gallery,
# and the code servers reachable from the phone. (MSYS_NO_PATHCONV keeps phone paths like /sdcard as they are.)
"$ADB" shell cmd alarm set-timezone Asia/Kathmandu
"$ADB" shell settings put secure stylus_handwriting_enabled 0
MSYS_NO_PATHCONV=1 "$ADB" push ../assets/icon.png /sdcard/Pictures/sample-tap.png > /dev/null
MSYS_NO_PATHCONV=1 "$ADB" shell am broadcast -a android.intent.action.MEDIA_SCANNER_SCAN_FILE -d file:///sdcard/Pictures/sample-tap.png > /dev/null
"$ADB" reverse tcp:8082 tcp:8082 > /dev/null
"$ADB" reverse tcp:8083 tcp:8083 > /dev/null
mkdir -p out

part="${1:-all}"

# The customer's bookings before, so the new one can be told apart afterwards.
api_sign_in "$CUSTOMER_PHONE" CustomerApp
ids() { get "/bookings?group=upcoming&limit=50" | json 'j.items.map((i) => i.publicId).join(" ")'; }
before_ids=" $(ids) "
# The server sends one code a minute per number; a standalone app reaches its sign-in screen in seconds.
sleep 65

sign_in "$CUSTOMER_APP" "$CUSTOMER_PHONE"
flow -e APP_ID="$CUSTOMER_APP" customer-booking.yaml
[ "$part" = customer ] && { echo "Customer part passed."; exit 0; }

booking=
for id in $(ids); do [[ "$before_ids" == *" $id "* ]] || booking=$id; done
[ -n "$booking" ] || { echo "The new booking was not found." >&2; exit 1; }
worker=$(get "/bookings/$booking" | json '(j.provider?.displayName ?? "").split(" ")[0]')
phone="${WORKERS[$worker]:-}"
[ -n "$phone" ] || { echo "The booking went to '$worker', not a sample worker." >&2; exit 1; }
echo "Booking $booking went to $worker ($phone)."

sign_in "$PROVIDER_APP" "$phone"
flow -e APP_ID="$PROVIDER_APP" -e BOOKING_ID="$booking" provider-job.yaml
arrival=$(get "/bookings/$booking/otp/arrival" | json 'j.code')
flow -e APP_ID="$PROVIDER_APP" -e ARRIVAL_CODE="$arrival" provider-job-finish.yaml

# Camera permission not decided yet, so Android asks (a refusal is otherwise remembered).
"$ADB" shell pm revoke "$CUSTOMER_APP" android.permission.CAMERA || true
"$ADB" shell pm clear-permission-flags "$CUSTOMER_APP" android.permission.CAMERA user-set user-fixed
flow -e APP_ID="$CUSTOMER_APP" photo-permissions.yaml
flow -e APP_ID="$CUSTOMER_APP" -e BOOKING_ID="$booking" lifecycle.yaml

# Phase 8 (step 8.8): chat both ways, the notification list, and the address pin with location refused / allowed.
flow -e APP_ID="$CUSTOMER_APP" -e BOOKING_ID="$booking" chat-customer.yaml
flow -e APP_ID="$PROVIDER_APP" -e BOOKING_ID="$booking" chat-provider.yaml
flow -e APP_ID="$CUSTOMER_APP" -e BOOKING_ID="$booking" notifications-chat-reply.yaml
chat=$(get "/bookings/$booking/messages" | json 'j.items.map((m) => m.body).join("|")')
[[ "$chat" == *"Hello from the customer app (Maestro)"* && "$chat" == *"Reply from the provider app (Maestro)"* ]] \
  || { echo "The chat messages were not both stored (got: $chat)." >&2; exit 1; }
address=$(get "/me/addresses" | json "j.items[0].addressId")   # the first address, the one the flow edits
"$ADB" shell pm revoke "$CUSTOMER_APP" android.permission.ACCESS_FINE_LOCATION || true
"$ADB" shell pm revoke "$CUSTOMER_APP" android.permission.ACCESS_COARSE_LOCATION || true
"$ADB" shell pm clear-permission-flags "$CUSTOMER_APP" android.permission.ACCESS_FINE_LOCATION user-set user-fixed
"$ADB" shell pm clear-permission-flags "$CUSTOMER_APP" android.permission.ACCESS_COARSE_LOCATION user-set user-fixed
"$ADB" emu geo fix 85.3188 27.7008 > /dev/null   # a spot in Kathmandu (longitude first)
flow -e APP_ID="$CUSTOMER_APP" location-pin.yaml
pin=$(get "/me/addresses/$address" | json "[j.latitude, j.longitude].join(',')")
[[ "$pin" == 27.70* ]] || { echo "The pin was not saved from the phone location (got $pin)." >&2; exit 1; }
echo "Pin saved from the phone: $pin"

# A link to a screen the app doesn't have gets the app's own "not found" screen, not the developer page.
"$ADB" shell am start -a android.intent.action.VIEW -d "workermarketplace://no-such-screen" "$CUSTOMER_APP" > /dev/null
sleep 10
"$ADB" exec-out uiautomator dump /dev/tty | grep -q "We couldn't find this" \
  || { echo "Unknown link: the not-found screen did not show." >&2; exit 1; }

echo "All flows passed. Screenshots are in maestro/out/."
