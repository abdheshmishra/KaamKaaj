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

## 2. Set-up at Meta (owner)

1. Sign in at https://developers.facebook.com, create an **app** and add **WhatsApp** to it. Meta gives you a free
   **test phone number** to send from.
2. On *WhatsApp → API setup*, note the **Phone number ID** and the **WhatsApp Business Account ID** (both are ids, not
   phone numbers).
3. Under *To*, add the phones that will test. The test number can send to **at most 5** numbers, and only to these. You need at
   least three different ones: a customer, a worker and an admin.
4. Get an **access token**. The one on the page is temporary. For testing over several days make one under *Business settings →
   System users* (give it the app and the WhatsApp account, permissions `whatsapp_business_messaging` and
   `whatsapp_business_management`). Meta's guide shows a 60-day token: note the date, everything stops when it ends.

**The token is a password.** Never put it in a file in the project, in Git or in a chat.

## 3. Try it from this PC

```bash
cd /c/KaamKaaj/Backend/src/WorkerMarketplace.API
dotnet user-secrets set "WhatsApp:PhoneNumberId" "<phone number id>"
dotnet user-secrets set "WhatsApp:BusinessAccountId" "<business account id>"
dotnet user-secrets set "WhatsApp:AccessToken" "<token>"
dotnet user-secrets set "WhatsApp:Provider" "CloudApi"

cd /c/KaamKaaj/Backend
dotnet run --project src/WorkerMarketplace.API -- whatsapp create-templates          # once: sends the 10 texts for approval
dotnet run --project src/WorkerMarketplace.API -- whatsapp status                    # wait until they say APPROVED
dotnet run --project src/WorkerMarketplace.API -- whatsapp test-code 98XXXXXXXX      # a phone from your list
dotnet run --project src/WorkerMarketplace.API -- whatsapp test-message 98XXXXXXXX
```

When both arrive, start the server as usual: codes and booking messages now go to WhatsApp instead of `dev-sms.txt`.
**Back to the file:** `dotnet user-secrets remove "WhatsApp:Provider"` (in the API folder).

The sample accounts (`98000001…`) can't sign in while real WhatsApp is on. **Never use them with a real business
number:** those numbers may belong to strangers.

**Not known until you try:** Meta's pages don't say whether a *test* account may use the sign-in code template
(`wm_sign_in_code`). If `create-templates` or `status` refuses it, Meta probably wants the business verified first
(Business settings → Security centre). Booking messages are separate and may work before that.

## 4. If something fails

| Message | Meaning |
|---|---|
| `131030` | The phone is not on the test number's list (2.3) |
| `131026` | The phone can't receive it: usually no WhatsApp on that number |
| `190` | The access token ended or is wrong: make a new one |
| `132001` | The template does not exist in this language, or is not approved yet |

## 5. Before real users

- Your own phone number for the business (one not used in the WhatsApp app), a payment method, and probably business verification.
- Meta charges per delivered message; Nepal has had its own price since October 2026. Check Meta's rate card. One finished
  booking is at least 9 messages with one admin; **each extra admin adds 3**.
- People should agree to WhatsApp messages: put it in the terms of service (KI-059).
- To send codes by SMS instead, once there is an SMS company: `Otp__Channel=Sms`.
