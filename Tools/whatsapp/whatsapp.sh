#!/usr/bin/env bash
# Sets WhatsApp up on this PC and tries it (D-131, WHATSAPP_SETUP.md).
#   save            asks for the two ids and the token, keeps them outside the project (dotnet user-secrets)
#   send-texts      sends the message texts to Meta for approval (once)
#   status          shows what Meta says about them
#   test 98XXXXXXXX sends one sign-in code and one booking message to a phone on Meta's test list
#   number          shows the number and company name we send from
#   register        connects your own number (once, after adding it at Meta); asks for a 6-digit PIN
#   off | on        messages go to the file dev-sms.txt again | to WhatsApp again
# Stop the server first: it keeps the program files open.
set -euo pipefail
api="$(cd "$(dirname "$0")/../../Backend/src/WorkerMarketplace.API" && pwd)"
[ "${OSTYPE:-}" = msys ] && api="$(cygpath -m "$api")"
run() { dotnet run --project "$api" -- whatsapp "$@"; }
secrets() { dotnet user-secrets "$@" --project "$api"; }
number() { # the question, the setting: Enter keeps the saved value
  local value saved
  saved="$(secrets list 2>/dev/null | tr -d '\r' | sed -n "s/^$2 = //p")"
  read -r -p "$1${saved:+ [Enter = $saved]}: " value
  value="${value//[[:space:]]/}"
  value="${value:-$saved}"
  [[ "$value" =~ ^[0-9]{8,25}$ ]] || { echo "That must be digits only. Nothing was saved." >&2; exit 1; }
  printf '%s' "$value"
}

case "${1:-}" in
  save)
    phone_id="$(number 'Phone number ID (an id, not a phone number)' 'WhatsApp:PhoneNumberId')"
    account_id="$(number 'WhatsApp Business Account ID (Meta: Messaging account ID)' 'WhatsApp:BusinessAccountId')"
    read -r -s -p "Access token (paste it ONCE; nothing is shown), then Enter: " token; echo
    token="${token//[[:space:]]/}"
    [[ "$token" =~ ^[A-Za-z0-9_|.-]{20,}$ ]] || { echo "That doesn't look like a token. Nothing was saved." >&2; exit 1; }
    # Meta's tokens start with EAA: a second one inside means it was pasted more than once.
    [[ "${token:3}" != *EAA* ]] || { echo "It was pasted more than once. Nothing was saved. Run this again and paste it one time." >&2; exit 1; }
    echo "Received ${#token} characters."
    # Through standard input, so the token never shows in the list of running programs.
    printf '{"WhatsApp:PhoneNumberId":"%s","WhatsApp:BusinessAccountId":"%s","WhatsApp:AccessToken":"%s","WhatsApp:Provider":"CloudApi"}' \
      "$phone_id" "$account_id" "$token" | secrets set > /dev/null
    echo "Saved on this PC, outside the project. Next: send-texts" ;;
  send-texts) run create-templates ;;
  status) run status ;;
  number) run number ;;
  register)
    read -r -s -p "Choose a 6-digit PIN and write it down (nothing is shown), then Enter: " pin; echo
    [[ "$pin" =~ ^[0-9]{6}$ ]] || { echo "The PIN must be 6 digits. Nothing was sent." >&2; exit 1; }
    printf '%s\n' "$pin" | run register ;;
  test)
    [ -n "${2:-}" ] || { echo "Add the phone number: test 98XXXXXXXX" >&2; exit 2; }
    failed=0
    echo "Sign-in code:"; run test-code "$2" || failed=1
    echo "Booking message:"; run test-message "$2" || failed=1
    exit $failed ;;
  off) secrets remove "WhatsApp:Provider" > /dev/null; echo "Messages go to dev-sms.txt again. Restart the server." ;;
  on) secrets set "WhatsApp:Provider" "CloudApi" > /dev/null; echo "Messages go to WhatsApp. Restart the server." ;;
  *) sed -n '3,10p' "$0"; exit 2 ;;
esac
