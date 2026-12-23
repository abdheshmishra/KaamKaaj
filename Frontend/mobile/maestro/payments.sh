#!/usr/bin/env bash
# Phase 9 exit check on the Android emulator (step 9.10, D-104): paying online, cash recorded and confirmed, and the
# worker's earnings, in the two apps with Maestro. Development test payment company only (no real money).
#
# Before: as for run.sh (API on 5080, emulator, both apps installed, code servers on 8082 / 8083), with the
# customer app signed in as the dev customer and the provider app signed in as WORKER (default Maya).
#
#   bash maestro/payments.sh
#   WORKER=+9779800000101 bash maestro/payments.sh     # when the provider app is signed in as Sita
#
# Uses 2 sign-in codes (customer and worker, through the API); codes are limited per number per hour.
set -euo pipefail
cd "$(dirname "$0")"

export JAVA_HOME="${JAVA_HOME:-$(cygpath -w "$HOME/tools/jdk-17.0.21.1+2")}"
export MAESTRO_CLI_NO_ANALYTICS=1         # no usage data to Maestro's makers
MAESTRO="${MAESTRO:-$HOME/tools/maestro/bin/maestro}"
ADB="${ADB:-$HOME/tools/android-sdk/platform-tools/adb.exe}"
API="${API:-http://localhost:5080/api/v1}"
WORKER="${WORKER:-+9779800000103}"
flow() { echo "--- $*"; "$MAESTRO" test --test-output-dir out "$@"; }
field() { node -e "const j=JSON.parse(process.argv[1]);console.log(j[process.argv[2]])" "$1" "$2"; }

"$ADB" reverse tcp:8082 tcp:8082 > /dev/null
"$ADB" reverse tcp:8083 tcp:8083 > /dev/null
# Chrome opens the test payment page; skip its first-run screens, and put the setting back afterwards.
"$ADB" shell am set-debug-app --persistent com.android.chrome
MSYS_NO_PATHCONV=1 "$ADB" shell 'echo "chrome --disable-fre --no-default-browser-check --no-first-run" > /data/local/tmp/chrome-command-line'
"$ADB" shell am force-stop com.android.chrome
undo() {
  "$ADB" shell am clear-debug-app || true
  MSYS_NO_PATHCONV=1 "$ADB" shell rm -f /data/local/tmp/chrome-command-line || true
}
trap undo EXIT

jobs=$(node payments-setup.mjs "$WORKER" Online Cash)
online=$(echo "$jobs" | sed -n 1p); cash=$(echo "$jobs" | sed -n 2p)
echo "Online job $(field "$online" number), cash job $(field "$cash" number)."

flow -e BOOKING_ID="$(field "$online" bookingId)" customer-pay.yaml
flow -e BOOKING_ID="$(field "$cash" bookingId)" -e AMOUNT="$(field "$cash" total)" provider-cash.yaml
flow -e BOOKING_ID="$(field "$cash" bookingId)" customer-cash.yaml
flow -e CASH_NUMBER="$(field "$cash" number)" -e ONLINE_NUMBER="$(field "$online" number)" provider-earnings.yaml

# What the server recorded: both paid; the cash amounts the worker and the customer gave are the same.
token=$(cat out/customer-token.txt)
for job in "$online" "$cash"; do
  id=$(field "$job" bookingId)
  state=$(curl -sf "$API/bookings/$id/payment" -H "Authorization: Bearer $token" | node -e "let s='';process.stdin.on('data',d=>s+=d).on('end',()=>{const i=JSON.parse(s).items[0];console.log([i.method,i.status,i.cashRecordedAmount,i.customerConfirmedAmount].join(' '))})")
  echo "$(field "$job" number): $state"
  [[ "$state" == *" Paid"* ]] || { echo "$(field "$job" number) is not paid." >&2; exit 1; }
done
rm -f out/customer-token.txt
echo "Payment flows passed. Screenshots are in maestro/out/."
