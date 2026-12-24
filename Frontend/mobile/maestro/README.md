# App checks on an Android emulator (steps 7.7, 8.8 and 9.10)

Maestro taps through the real apps on an Android emulator: sign-in, a booking, the worker's job from the link to
hand-in, the camera refused and allowed, a photo from the gallery, the app sent to the background / closed /
reopened, no internet, and links into screens. Phase 8 (step 8.8) adds: chat both ways between the customer and the
worker app (checked as stored on the server too), the customer's notification list, and the address pin from the
phone's location — refused first, then allowed once (the emulator's GPS is set to Kathmandu). `run.sh` does it all
in one go.

Phase 9 (step 9.10) adds payments, run by `payments.sh`: the customer pays a job online (the development test
payment company's page opens in Chrome and sends the phone back into the app, then the receipt), the worker records
cash and the customer confirms the amount, and the worker's earnings and payout details. `payments-setup.mjs`
prepares the two jobs through the API (customer and worker sign-in codes from the dev SMS file).

Things that tripped the flows up (kept in mind in them):
- Maestro's `launchApp` allows every permission unless told otherwise: flows that check Android's own permission
  dialog launch with that permission `unset`.
- Development builds can show React Native's warning bar ("Open debugger to view warnings") over the bottom of the
  screen; `dismiss-dev-warning.yaml` closes it before a bottom button is tapped.
- A text that was typed also matches the input box itself: the chat flows check that the box empties after Send.
- A link sent while a development build is still loading its code is lost: wait for a screen first.
- Chrome on a fresh emulator shows first-run and notification screens; `payments.sh` turns the first-run screens off
  while it runs (and back on after), and `customer-pay.yaml` answers "No thanks" to the notification question.
- A screen that the app opened from a link has nothing "behind" it: after confirming, the app now goes to the
  booking or job itself (`router.dismissTo`), not "back".

## One-time setup on this PC (D-093)

Portable copies under `C:\Users\ACER\tools` (no admin rights needed):

| Tool | Where | Notes |
|---|---|---|
| Java 17 (Microsoft OpenJDK) | `tools\jdk-17.0.21.1+2` | for Gradle and Maestro |
| Android SDK | `tools\android-sdk` | platform-tools, emulator, platform 37, build-tools 37, NDK 27.1, system image Android 16 (Google APIs, x86_64); Google's licence accepted by the owner on 22 Dec 2026; usage data off |
| Maestro 2.14 | `tools\maestro` | usage data off (`MAESTRO_CLI_NO_ANALYTICS=1`, `~/.maestro/analytics.json`) |

Emulator: `wm_pixel` (Pixel 7, Android 16), started with
`emulator -avd wm_pixel -no-snapshot-save -no-boot-anim -memory 4096 -cores 4 -gpu host`.
With less memory or cores, adb lost the emulator now and then in the middle of a flow.

## Building the apps — from a short folder

Windows limits file paths to 260 characters, and one C++ file of the gesture library goes past it when built from
`C:\KaamKaaj\Frontend\mobile`. Long paths can only be turned on by an administrator, so the apps are built from a copy
at `C:\wm` (same code, its own `node_modules`):

```bash
robocopy C:\KaamKaaj\Frontend\mobile C:\wm /MIR /XD node_modules android .expo maestro\out   # then: npm ci in C:\wm
cd /c/wm && APP_VARIANT=customer npx expo prebuild --platform android --clean --no-install
cd android && ./gradlew.bat app:installDebug -PreactNativeDevServerPort=8082 -PreactNativeArchitectures=x86_64
# the same with APP_VARIANT=provider and port 8083
```

Each app loads its code from its own code server, started in `C:\wm`:
`APP_VARIANT=customer npx expo start --port 8082` and `APP_VARIANT=provider npx expo start --port 8083`.
After copying a changed file to `C:\wm`, restart that code server.

**A standalone build** (the app's code inside, no code server; used for the Phase 7 exit check). Two local-only
changes go into the generated `C:\wm\android` folder after `expo prebuild`, because the release build's C++ folder
name is longer and the development API is plain `http`:

```bash
# in android/app/build.gradle, first line inside "android {":
#   externalNativeBuild { cmake { buildStagingDirectory = file("C:/x") } }
# android/app/src/release/AndroidManifest.xml:
#   <application android:usesCleartextTraffic="true" tools:replace="android:usesCleartextTraffic" />
cd android && APP_VARIANT=customer ./gradlew.bat app:assembleRelease -PreactNativeArchitectures=x86_64
adb uninstall np.workermarketplace.customer && adb install app/build/outputs/apk/release/app-release.apk
```

Real store builds will use the https API and Expo's cloud build, so neither change is needed there.

## Running

The API runs in Development (port 5080). Then, from `Frontend/mobile`:

```bash
bash maestro/run.sh
```

For payments, with the customer app signed in as the dev customer and the provider app signed in as a sample worker
(Maya by default, `WORKER=+977…` for another):

```bash
bash maestro/payments.sh
```

For the restriction notice and case status (step 10.9, D-123): restrict the dev customer from the admin site first
(reason "Repeated cash mismatches"), then run the flow on its own and lift the restriction afterwards:

```bash
"$HOME/tools/maestro/bin/maestro" test --test-output-dir maestro/out -e APP_ID=np.workermarketplace.customer maestro/account-status.yaml
```

Screenshots and logs go to `maestro/out/` (not kept in Git).

## What the emulator can't show

- **The "Please wait" dialog.** It appears only when the server takes longer than about a third of a second. On this
  PC it answers faster, and the emulator's network-delay setting did not slow the app's requests, so the dialog is
  checked by the app tests (`src/test/loading.test.tsx`) instead.
- **Real push notifications.** These need the owner's Expo account and Firebase project (KI-034).
- **iPhone.** That needs the owner's Apple account and a cloud build (KI-034).
