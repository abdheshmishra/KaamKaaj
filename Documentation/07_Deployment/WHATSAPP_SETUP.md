# WHATSAPP_SETUP — sign-in codes and booking messages on WhatsApp

Decision D-131. The code is ready; this page is what the owner does once at Meta (Facebook), then how to try it from
this PC **before** any hosting. The steps on Meta's site may be named slightly differently.

## 1. What is sent

| When | Customer | Worker / company | Admins |
|---|---|---|---|
| Sign-in | code | code | code (after the password) |
| Booking made | "Booking WM-10001 is sent…" | "New booking request…" | "New booking…" |
| Booking accepted | yes | yes (confirmation) | yes |
| Worker presses "work finished" | "Please check the work and confirm" | yes (confirmation) | yes |

- "Admins" = every **active** staff member with the Admin role, on the phone number of their staff account.
- A company booking goes to the company's admins and the member who has the job.
- Texts hold the booking number, service, first names and time. Never an address, phone number, price or code.
- English only: Nepali is not on Meta's list of template languages. The apps and the website stay in both languages.
- To see all texts: `cd /c/KaamKaaj/Backend && dotnet run --project src/WorkerMarketplace.API -- whatsapp texts`

## 2. Set-up at Meta, step by step (owner)

Checked in the owner's account on 26 Dec 2026: the app **AbdheshMishra** exists, belongs to the business portfolio
"Abdhesh Mishra", and already has "Connect with customers through WhatsApp". So no new app is needed. Steps marked (*) are from Meta's
guide or general knowledge and not yet seen on this account: a button may have a slightly different name.

### Step A — Accept and get the test number
1. Open https://developers.facebook.com/apps → **AbdheshMishra** → **Use cases** (left).
2. Scroll to **Connect with customers through WhatsApp** → **Customise**.
3. Left menu: **Basic setup → Step 1. Try it out**.
4. The portfolio "Abdhesh Mishra" is already chosen. Read Meta's terms, then press **Continue**. This accepts the terms, so
   only you can do it. You get a WhatsApp **test phone number** that can message at most 5 phones.

### Step B — The two ids
On the same page (*Step 1. Try it out*), in the grey **Test number** box:
- **Phone Number ID** (an id, not the phone number itself)
- **Messaging account ID** (our script calls it "WhatsApp Business Account ID")

They are not secret. On 26 Dec 2026 both were already saved on this PC, so in section 3 you only press Enter for them.

### Step C — Add the phones that will test
1. Lower on the same page, under **Send a message from your test number**, open the **Recipient** box →
   **Manage phone number list**. Country **Nepal +977**, then the number.
2. Meta sends a code to that phone; type it on the page (*).
3. Repeat for at least three different phones: customer, worker, admin (at most 5). All need WhatsApp.
4. Press **Generate token** next to *Access token* (only for this one test; it ends after some hours), choose a recipient, then **Send
   message**. Meta's sample order message should arrive. If it doesn't, stop here: our app can't work either.

### Step D — Make a token that lasts 60 days (*)
The token on the API setup page ends after some hours. Make a longer one:
1. Open https://business.facebook.com/latest/settings and choose the portfolio "Abdhesh Mishra".
2. **System users → Add**. Name: `kaamkaaj-server`. Role: **Admin**.
3. Click the new user → **Assign assets**: choose the app **AbdheshMishra** → *Manage app* (Full control); then the WhatsApp account →
   *Manage WhatsApp Business accounts* (Full control) → **Assign assets**. Reload the page; it can take a few minutes.
4. **Generate token** → app **AbdheshMishra** → expiry **60 days** → tick `business_management`,
   `whatsapp_business_management`, `whatsapp_business_messaging` → **Generate token**.
5. Copy it and go straight to section 3: Meta may not show it again. Note the end date; everything stops that day.

**The token is a password.** Never put it in a chat, an e-mail, a screenshot, Git or a file in the project.

## 3. Connect the app and test it (this PC)

**Stop the server first** (Visual Studio: Shift+F5). Run these in PowerShell, one by one.

1. Save the two ids and the token. For the ids press Enter if they are already shown. The token stays invisible while you paste it. Everything is kept
   in your Windows user folder, outside the project.
```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/whatsapp/whatsapp.sh save
```
2. Send our 10 message texts to Meta for approval. Once only: a second time says they already exist.
```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/whatsapp/whatsapp.sh send-texts
```
3. Ask until `wm_sign_in_code` and the others say **APPROVED**. It can take minutes or longer.
```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/whatsapp/whatsapp.sh status
```
4. Send a sign-in code and a booking message to a phone from step C (put in your number).
```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/whatsapp/whatsapp.sh test 98XXXXXXXX
```
5. When both arrive, start the server and the website as usual. Sign in with a phone from your list: the code comes on WhatsApp.
6. Full test: customer books → worker accepts → worker presses "work finished". Each time all three phones get a message. The
   admin's phone is the number of the admin's staff account: create that admin with a phone from your list.

Back to codes in the file `dev-sms.txt` (and `on` for WhatsApp again); restart the server after it:
```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/whatsapp/whatsapp.sh off
```

The sample accounts (`98000001…`) can't sign in while WhatsApp is on. **Never use them with a real business
number:** those numbers may belong to strangers.

**Not known until you try:** Meta's pages don't say whether a *test* account may use the sign-in code text
(`wm_sign_in_code`). If `send-texts` or `status` refuses it, Meta probably wants the business verified first (in the app: *Basic setup →
Step 3. Business verification*). Booking messages are separate and may work before that.

## 4. If something fails

| Message | Meaning |
|---|---|
| `131030` | The phone is not on the test number's list (step C) |
| `131026` | The phone can't receive it: usually no WhatsApp on that number |
| `190` | The access token ended or is wrong: make a new one (step D), then `save` again |
| `132001` | The template does not exist in this language, or is not approved yet |

## 5. Before real users

- Your own phone number for the business (one not used in the WhatsApp app), a payment method, and probably business verification.
- Meta charges per delivered message; Nepal has had its own price since October 2026. Check Meta's rate card. One finished
  booking is at least 9 messages with one admin; **each extra admin adds 3**.
- People should agree to WhatsApp messages: put it in the terms of service (KI-059).
- To send codes by SMS instead, once there is an SMS company: `Otp__Channel=Sms`.
